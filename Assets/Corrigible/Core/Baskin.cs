using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Baskın: hücre tabanlı taktik savaş (Into the Breach esinli).
    /// Durum (BState) kopyalanabilir: geri alma ve önizleme kopya üzerinde çalışır. Rastgelelik yalnızca durumdaki
    /// mulberry32 (Rs) ile; aynı parametreler + aynı hamleler = aynı savaş.
    ///
    /// Tur yapısı: oyuncu turu (düşman niyetleri önceden görünür) → düşman evresi: niyetler sırayla uygulanır,
    /// işaretli karelerden yeni robotlar uyanır, düşmanlar yer değiştirip yeni niyet seçer, yeni uyanma kareleri işaretlenir.
    /// </summary>
    public static partial class Baskin
    {
        public const int N = 8;
        const int MaxEnemies = 7;
        public static readonly int[][] Dirs = { new[] { 0, -1 }, new[] { 1, 0 }, new[] { 0, 1 }, new[] { -1, 0 } };

        // '.' zemin, '#' duvar, '~' elektrikli kablo kanalı, 'C' hedef dolap, 'Y' ve 'S' telsiz istasyonu,
        // 'K' soğutma ünitesi, 'U' kopya dolabı, 'E' ekip girişi, 'd' dron, 'm' bakım robotu
        public static readonly (string Name, string[] Rows)[] Layouts =
        {
            (Loc.N("Ana sunucu salonu"), new[] { "S.~...U.", "..~.#..S", "E.#.K#..", "E.#..#C.", "E..~~...", "..#..#dm", ".S#.d.Y.", "....K..U" }),
            (Loc.N("Soğutma koridoru"), new[] { "E..S#..U", "E...#.d.", "E.K.~..S", "..#.~##.", "..#.~.C.", ".S..#.mK", "....#..d", "S.~~.Y.U" }),
            (Loc.N("Yedekli veri kasası"), new[] { ".S..U..S", "..#.d...", "E.#K..#.", "E.~.##C.", "E.#....m", "..#.Y#.d", "..S.K.#.", ".~..U..S" }),
        };

        public sealed class UnitType
        {
            public string Id, Short, Ability; public char Side; public int Hp, Move;
            /// <summary>Makine: başlangıç zırhı, niyet türleri (shoot, melee, repair, lob, blast, lock, shield, clone) ve uzaktan mı vurur.</summary>
            public int Armor; public string[] Kinds = Array.Empty<string>(); public bool Ranged;
            string name, desc;
            /// <summary>Gösterim adı (geçerli dilde).</summary>
            public string Name { get => Loc.T(name); set => name = value; }
            /// <summary>Makinenin ne yaptığı (ipucu kartı); oyuncu birimlerinde boş.</summary>
            public string Desc { get => string.IsNullOrEmpty(desc) ? "" : Loc.T(desc); set => desc = value; }
        }

        public static readonly Dictionary<string, UnitType> UnitTypes = new Dictionary<string, UnitType>
        {
            ["tek"] = new UnitType { Id = "tek", Side = 'p', Name = Loc.N("Teknisyen"), Short = "T", Hp = 3, Move = 3, Ability = "sabotaj" },
            ["emp"] = new UnitType { Id = "emp", Side = 'p', Name = Loc.N("EMP uzmanı"), Short = "E", Hp = 3, Move = 3, Ability = "emp" },
            ["ana"] = new UnitType { Id = "ana", Side = 'p', Name = Loc.N("Analist"), Short = "A", Hp = 2, Move = 4, Ability = "kanca" },
            ["maden"] = new UnitType { Id = "maden", Side = 'p', Name = Loc.N("Madenci"), Short = "M", Hp = 3, Move = 3, Ability = "dinamit" },
            ["duman"] = new UnitType { Id = "duman", Side = 'p', Name = Loc.N("Sis uzmanı"), Short = "S", Hp = 2, Move = 3, Ability = "duman" },
            // Kayıt 28: panodan gelen kadronun türü (roller kalktı); yetenekleri kişinin kitlerinden gelir (Unit.Abilities)
            [FieldType] = new UnitType { Id = FieldType, Side = 'p', Name = Loc.N("Ekip üyesi"), Short = "K", Hp = 3, Move = 3 },
            ["dron"] = new UnitType { Id = "dron", Side = 'e', Name = Loc.N("Güvenlik dronu"), Short = "D", Hp = 2, Move = 3, Kinds = new[] { "shoot" }, Ranged = true,
                Desc = Loc.N("Düz hatta ekibe ya da istasyona ateş eder: 1 hasar.") },
            ["bakim"] = new UnitType { Id = "bakim", Side = 'e', Name = Loc.N("Bakım robotu"), Short = "B", Hp = 2, Move = 2, Kinds = new[] { "melee", "repair" },
                Desc = Loc.N("Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır.") },
            // Bölgelerin imza düşmanları (her biri iki bölgede)
            ["zdron"] = new UnitType { Id = "zdron", Side = 'e', Name = Loc.N("Zırhlı dron"), Short = "Z", Hp = 2, Move = 3, Armor = 1, Kinds = new[] { "shoot" }, Ranged = true,
                Desc = Loc.N("Dron gibi düz hatta ateş eder; zırhı ilk hasarı karşılar.") },
            ["havan"] = new UnitType { Id = "havan", Side = 'e', Name = Loc.N("Havan robotu"), Short = "H", Hp = 2, Move = 1, Kinds = new[] { "lob" }, Ranged = true,
                Desc = Loc.N("Üç kare öteye, engellerin üstünden atar: 1 hasar.") },
            ["bomba"] = new UnitType { Id = "bomba", Side = 'e', Name = Loc.N("Patlayan robot"), Short = "P", Hp = 1, Move = 3, Kinds = new[] { "blast" },
                Desc = Loc.N("Yanına sokulur ve patlar: çevresindeki dört kareye 1 hasar.") },
            ["kilit"] = new UnitType { Id = "kilit", Side = 'e', Name = Loc.N("Kilitleyici"), Short = "K", Hp = 2, Move = 2, Kinds = new[] { "lock" }, Ranged = true,
                Desc = Loc.N("Düz hatta dört kareye kadar kilit atar: vurulan uzman bir tur yürüyemez.") },
            ["kalkan"] = new UnitType { Id = "kalkan", Side = 'e', Name = Loc.N("Kalkan dronu"), Short = "Q", Hp = 2, Move = 3, Kinds = new[] { "shield", "shoot" }, Ranged = true,
                Desc = Loc.N("Yanındaki makineye zırh verir; verecek kimse yoksa ateş eder.") },
            ["cogalt"] = new UnitType { Id = "cogalt", Side = 'e', Name = Loc.N("Çoğaltıcı"), Short = "Ç", Hp = 2, Move = 2, Kinds = new[] { "clone" },
                Desc = Loc.N("Yanındaki boş kareye yeni bir dron uyandırır.") },
            ["alev"] = new UnitType { Id = "alev", Side = 'e', Name = Loc.N("Alev robotu"), Short = "A", Hp = 2, Move = 2,
                Kinds = new[] { "flame" }, Desc = Loc.N("Önündeki kareleri yakar; alev nesnede kesilmez. Tüpü ve kereste yığınını tutuşturur.") },
            ["muhur"] = new UnitType { Id = "muhur", Side = 'e', Name = Loc.N("Mühürleyici"), Short = "Ü", Hp = 2, Move = 2,
                Kinds = new[] { "seal" }, Desc = Loc.N("Bitişik zemine kırılabilir kalas kurar. Geçişleri kapatamaz.") },
            ["tampon"] = new UnitType { Id = "tampon", Side = 'e', Name = Loc.N("Tampon"), Short = "T", Hp = 2, Move = 2,
                Kinds = new[] { "ram" }, Desc = Loc.N("Düz hatta koşup karşısına çıkan birimi iter.") },
            ["montaj"] = new UnitType { Id = "montaj", Side = 'e', Name = Loc.N("Montajcı"), Short = "M", Hp = 2, Move = 2,
                Kinds = new[] { "build", "melee" }, Desc = Loc.N("Hurdadan dron kurar, yanında hurda yoksa vurur.") },
            ["kirag"] = new UnitType { Id = "kirag", Side = 'e', Name = Loc.N("Kırağı dronu"), Short = "I", Hp = 2, Move = 3, Ranged = true,
                Kinds = new[] { "frost" }, Desc = Loc.N("Buzlu alana giren birimin yürüyüşü orada biter.") },
            ["capa"] = new UnitType { Id = "capa", Side = 'e', Name = Loc.N("Çapa robotu"), Short = "Ç", Hp = 2, Move = 2, Ranged = true,
                Kinds = new[] { "pull" }, Desc = Loc.N("Hattındaki ilk birimi kendine çeker. Platform yatınca kaymaz.") },
            // Mars finali (Docs/MARS-FINALI-TASARIMI.md §5): son YZ'nin imza makinesi
            ["itki"] = new UnitType { Id = "itki", Side = 'e', Name = Loc.N("İtki dronu"), Short = "İ", Hp = 2, Move = 2, Ranged = true,
                Kinds = new[] { "thrust" }, Desc = Loc.N("Hattındaki ilk birimi bir kare iter. Ağırlıksızlıkta kendisi de geri teper.") },
            // Tesis aşama 8: ekibin uzman olmayan birimleri (Unit.Class ile; can ve yürüyüş MoveRules'tan yazılır). Aygıtlar yürümez.
            ["taret"] = new UnitType { Id = "taret", Side = 'p', Name = Loc.N("Yaylı taret"), Short = "R", Hp = 2, Move = 0 },
            ["yem"] = new UnitType { Id = "yem", Side = 'p', Name = Loc.N("Yürüyen yem"), Short = "Y", Hp = 2, Move = 0 },
            ["vinc"] = new UnitType { Id = "vinc", Side = 'p', Name = Loc.N("Makaralı vinç"), Short = "V", Hp = 2, Move = 0 },
            ["kopek"] = new UnitType { Id = "kopek", Side = 'p', Name = Loc.N("Köpek"), Short = "Ö", Hp = 2, Move = 5 },
        };

        /// <summary>
        /// Bölge özellikleri (<see cref="RegionDef.Trait"/>): taktik tahtayı değiştirir. Baskın parametresinin Traits listesinde
        /// kimlikle gelir; "kopya" ve "guclu" bölgeye değil zorluk kademesine bağlıdır.
        /// </summary>
        public static readonly Dictionary<string, (string Name, string Desc)> RegionTraits = new Dictionary<string, (string, string)>
        {
            ["guvenli"] = (Loc.N("Güvenli giriş"), Loc.N("İlk tur hiçbir robot uyanmaz.")),
            ["dar"] = (Loc.N("Dar koridor"), Loc.N("Fazladan duvarlar: atış hatları kısa, yollar uzun.")),
            ["kisa"] = (Loc.N("Eski direkler"), Loc.N("Telsiz istasyonlarının canı 1 eksik.")),
            ["takviye"] = (Loc.N("Takviye"), Loc.N("Başta bir robot fazla.")),
            ["acik"] = (Loc.N("Açık arazi"), Loc.N("Duvarların bir kısmı yıkık: atış hatları uzun.")),
            ["sis"] = (Loc.N("Kum fırtınası"), Loc.N("Uyanacak robotların yeri görünmez.")),
            ["sogutma"] = (Loc.N("Soğutma ağı"), Loc.N("İki soğutma ünitesi fazla; kırılan ünite çevresine patlar.")),
            ["kalabalik"] = (Loc.N("Kalabalık şehir"), Loc.N("Yıkılan her telsiz istasyonu GÜVEN'i 1 fazla düşürür.")),
            ["zirhli"] = (Loc.N("Zırhlı dolap"), Loc.N("Hedef dolapların bir canı fazla.")),
            ["sebeke"] = (Loc.N("Elektrik şebekesi"), Loc.N("Fazladan elektrikli kanal: üstüne düşen 1 hasar alır.")),
            ["fabrika"] = (Loc.N("Kopya fabrikası"), Loc.N("Bir kopya dolabı fazla.")),
            ["devriye"] = (Loc.N("Hızlı devriye"), Loc.N("Robotlar bir kare fazla yürür.")),
        };

        public static readonly Dictionary<string, (string Name, string Desc)> Abilities = new Dictionary<string, (string, string)>
        {
            ["sabotaj"] = (Loc.N("Sabotaj"), Loc.N("Bitişik kare. Dolaba 2 hasar; robota 1 hasar ve 1 kare itme.")),
            ["emp"] = (Loc.N("EMP atışı"), Loc.N("Düz hatta 2–5 kare uzağa, engellerin üstünden. Hedefteki robota ya da sıradan dolaba 1 hasar (zırhlı hedef dolaplara işlemez); çevresindeki 4 karedeki robotları dışarı iter.")),
            ["kanca"] = (Loc.N("Kanca"), Loc.N("Düz hatta 5 kare. Çarptığı robota 1 hasar verir ve onu kullananın yanına kadar çeker (dostu hasarsız çeker); duvara, nesneye ya da tahta kenarına çarparsa kullanan oraya atılır.")),
            ["dinamit"] = (Loc.N("Dinamit"), Loc.N("Bitişik kare. Duvarı kalıcı olarak yıkar ve bir dinamit harcar: moloz aynı yönde bir kare öteye sıçrar, oradaki robota ya da sıradan nesneye 1 hasar verir. Robota ya da sıradan nesneye atılırsa 1 hasar (dinamit harcamaz). Hedef dolaba, ikmal kasasına ve dost uzmana atılmaz.")),
            ["duman"] = (Loc.N("Sis bombası"), Loc.N("Düz hatta 1–4 kare, engellerin üstünden; bir sis bombası harcar. Sis bu turun makine evresi boyunca nişanlı ateşi keser: atış ve kilit sise girince kaybolur (sisli kare ve arkası vurulmaz), bakım robotu ve havan sisli kareye vuramaz. Patlamayı, uyanmayı ve hareketi kesmez.")),
        };

        public static readonly Dictionary<string, string> ObjNames = new Dictionary<string, string>
        {
            ["core"] = Loc.N("Çekirdek dolabı"), ["node"] = Loc.N("YZ düğüm dolabı"),
            [StationKind] = Loc.N("Telsiz istasyonu"), ["cool"] = Loc.N("Soğutma ünitesi"), ["spawner"] = Loc.N("Kopya dolabı"),
            // Bölge olaylarının nesneleri (Baskin.Events.cs)
            ["enkaz"] = Loc.N("Enkaz yığını"), ["tup"] = Loc.N("Basınçlı tüp"), ["varil"] = Loc.N("Akaryakıt varili"), ["kereste"] = Loc.N("Kereste yığını"), ["kol"] = Loc.N("Kaynak kolu"),
            // Tesis odasının donanımları (Baskin.Rooms.cs)
            ["pano"] = Loc.N("Sigorta panosu"), ["anten"] = Loc.N("Çağrı anteni"), ["vana"] = Loc.N("Soğutma vanası"),
            // Tesis aşama 8: örme setinin engelleri ve aygıt hurdası (Baskin.Gear.cs)
            ["tel"] = Loc.N("Tel örgü"), ["kalas"] = Loc.N("Kalas duvar"), ["hurda"] = Loc.N("Hurda"),
            // Tesis aşama 10: köpek önleminin nesnesi (Baskin.Counters.cs; olay nesnesi, engel ve donanım değil)
            ["yayici"] = Loc.N("Koku yayıcı"),
                    };

        public static bool IsTarget(string k) => k == "core" || k == "node";
        /// <summary>İkmal görevi (kasa, taşıyıcı, kaçış kuralları). Aşama 11: savunmada hiçbir görev kuralı yoktur (kip "defense").</summary>
        public static bool IsLoot(BState state) => state.Params?.MissionKind == "loot" && state.Params.Mode != "defense";

        // ---------- Durum ----------
        public sealed class Obj { public string K; public int Hp, Max; public bool MachineBuilt; public Obj Clone() => (Obj)MemberwiseClone(); }

        public sealed class Cell
        {
            public string T; // floor, wall, cable
            public Obj O;
            /// <summary>Sis bombası: bu turun makine evresinde nişanlı ateşi keser, evrenin sonunda dağılır.</summary>
            public bool Smoke;
            /// <summary>Bölge olaylarının kare bayrakları (Baskin.Events.cs): söndürme bulutu, yanıcı gaz, tavan çatlağı, hidrolik
            /// yağ, arşiv rafının rayı (§B.9 istif'in iniş yerleri de; konteyner Shelf bayraklı duvar). Phase: şebeke olayında kablonun fazı (1 A, 2 B; 0 faz yok).</summary>
            public bool Cloud, Gas, Crack, Oil, Shelf;
            public int Phase;
            /// <summary>Yürüyen yol (EDDY tesisi, §B.9 "yuruyenyol"): 0 bant yok, 1..4 okun yönü (<see cref="Dirs"/> dizini + 1).
            /// Şart kurulumunda yazılır; örnek tahtada hep 0.</summary>
            public int Belt;
            /// <summary>Döküm oluğu (CAIRN tesisi, §B.9 "oluk"): olay adımında karede duran birim 1 hasar alır. Su basmış kare (QUORUM
            /// tesisi, "bolme"): karede duran birim eylem yapamaz (<see cref="InFlood"/>). Soğuk koridor (BOREALIS tesisi, "koridor"): karede
            /// duran birim darbeden 1 fazla hasar alır (<see cref="InCold"/>; tek kural yeri Hurt). Siper (Mars, "yorunge"): güneş fırtınası
            /// siperde durana vurmaz (<see cref="EndStorm"/>). Şart kurulumunda yazılır; örnek tahtada hep false.</summary>
            public bool Melt, Flood, Cold, Shelter;
            public int FrostUntil;
            /// <summary>Tesis odası: Door 1 batı girişi, odanın kapısı (zemin; 0 kapı değil); Vent menfez çiftinin numarası
            /// (zemin, 0 yok); Shutter ağır kepenk (T = "wall"; aşama 6'da kalkınca T = "floor", bayrak kalır). Bugünkü tahtada hep 0/false.</summary>
            public int Door, Vent;
            public bool Shutter;
            /// <summary>Tesis odası: büyük sandığın duvar nişi (ikmal hedef odası; T = "wall" kalır, iki kişilik iş açar). Plan bayrağıdır,
            /// açılınca <see cref="BState.CrateOpen"/>. Örnek tahtada hep false.</summary>
            public bool Crate;
            /// <summary>Tesis aşama 10: çift cidarlı duvar (yıkım önlemi; T = "wall" kalır, lokum tek hamlede birden çok hak ister). Plan
            /// kaplamasıdır (<see cref="ApplyCounterCells"/>), yıkılınca false. Örnek tahtada hep false.</summary>
            public bool Double;
            /// <summary>Duvarın aldığı vuruş (21 Aralık 2026, Baskin.WallHits.cs): itilen makinenin saldırısı ve (23 Aralık 2026) duvara
            /// çarpan robot vurur; 1 çatlak, <see cref="MoveRules.WallHits"/>'te yıkılır (zemin olur, sayaç sıfırlanır). Can çubuğu yoktur; yalnız
            /// bu baskında tutulur. <see cref="Crack"/> tavan olayının çatlağıdır, bununla ilgisi yok.</summary>
            public int WallHits;
            public Cell Clone() { var c = (Cell)MemberwiseClone(); c.O = O?.Clone(); return c; }
        }

        public sealed class Intent { public string Kind; public int Dir, Range; public Intent Clone() => (Intent)MemberwiseClone(); }

        public sealed class Unit
        {
            /// <summary>Armor: zırh plakası, ilk hasarı karşılar ve kırılır (yalnız ekip).</summary>
            public int Id, X, Y, Hp, Max, Order, Armor;
            public int MoveRange, Power;
            internal bool PulseContact;
            public int EmpBoosts, EmpBoostDamage;
            public string PersonId, PersonName;
            public string Type; public char Side;
            /// <summary>Kayıt 28: <see cref="FieldType"/> biriminin yetenekleri (kişinin saha kitleri, eşya sırasıyla; boş kitsiz). Öteki
            /// türlerde okunmaz (yetenek türden gelir; <see cref="AbilitiesOf"/>). Kurulduktan sonra değişmez, kopyalarda paylaşılır.</summary>
            public List<string> Abilities;
            /// <summary>Locked: kilitleyici vurdu, bu oyuncu turu yürüyemez (yeteneğini kullanabilir). Out: kaçışta bir çıkıştan
            /// tahliye edildi, tahtada değil.</summary>
            public bool Moved, Acted, Dead, Locked, Out;
            /// <summary>Bölge olayları: Frozen kriyo hattında dondu (sonraki sırasında yürüyemez, eylemini yapar), Ice buz kabuğu
            /// (hasarı plakadan önce karşılar), Cab yük asansörünün kabininde (tahtada değil, hedef alınmaz, eylem yapmaz).</summary>
            public bool Frozen, Cab;
            public int Ice;
            /// <summary>Kadro sırası (<see cref="RaidParams.Squad"/> dizini); makinede ve örnek tahtada −1. Oda raporu kişiyi bununla izler.</summary>
            public int Slot = -1;
            /// <summary>Sınırlı yeteneğin kalan hakkı (Madenci: duvar yıkan dinamit, Sis uzmanı: sis bombası); −1 sınırsız.</summary>
            public int Charges = -1;
            /// <summary>Pusu (tesis hamlesi): hattın yönü (<see cref="Dirs"/> dizini; −1 yok) ve kurulduğu kare. Makine evresinde
            /// ateşlenir, sonra bütün birimlerde silinir. Örnek tahtada hep −1.</summary>
            public int AmbushDir = -1, AmbushX = -1, AmbushY = -1;
            /// <summary>Tesis odası, "son nefes" (<see cref="LastBreath"/>): oyuncunun hamle sırası dışında (makine evresi, tur sonu
            /// olay ya da hasar) düştü ve oda oyuncu bir daha hamle yapamadan bitti; ayakta çıkan ekip gövdeyi götürür (oda raporu:
            /// Body 2). Yalnız oda biterken yazılır. Örnek tahtada hep false.</summary>
            public bool Breath;
            /// <summary>
            /// Tesis aşama 8 (Baskin.Gear.cs): birimin sınıfı; null uzman (örnek tahta ve kadro), <see cref="ClassDog"/>,
            /// <see cref="ClassGadget"/>, <see cref="ClassCaptive"/>. Köpek, aygıt ve tutsak Side 'p' ve Slot −1'dir. Gear/GearLeft:
            /// uzmanın taşıdığı ekipman (<see cref="SquadSlot.Gear"/>) ve kalan baskın hakkı (köpekte −1). Owner: köpeğin sahibi, aygıtı
            /// kuranın, tutsağı kelepçeleyenin kadro sırası. Dir: aygıtın yönü (<see cref="Dirs"/> dizini). Turns: aygıtın kalan çalışma
            /// turu, tutsağın kalan oyuncu turu. Bark: köpek bu tur havladı (planda okunur, sonra silinir). Idle: bir sonraki planı atlanan
            /// makine. Örnek tahtada hepsi varsayılanda.
            /// </summary>
            public string Class, Gear;
            public int GearLeft = -1, Owner = -1, Dir = -1, Turns;
            public bool Bark, Idle;
            /// <summary>Tesis aşama 10: Söküm anahtarlı sabotaj makinenin cıvatasını söktü (<see cref="Bolted"/> artık tutmaz).
            /// Örnek tahtada hep false.</summary>
            public bool Unbolted;
            /// <summary>Tesis aşama 12 (Katar): ekip üyesi açık kenardan düştü (<see cref="FallOff"/>); her zaman Dead ile birlikte (Hp 0, Out
            /// false): tahtada değil, gövde değil, sürüklenmez, son nefes almaz; oda raporunda "k", ölmez, yatar. Örnek tahtada hep false.</summary>
            public bool Overboard;
            public bool Assembled;
            public FacilityTitle Titles, Work;
            public int Dragged, DogCommands;
            /// <summary>İtildi (21 Aralık 2026, <see cref="Shove"/>): makine saldırısı bir hedefe dönükken yerinden oynatıldı; bu tur
            /// saldırısını yeni yerinden aynı yöne, önünde ne varsa ona yapar (duvar, boş kare, nesne; ateşini tutmaz). Plan siler.</summary>
            public bool Pushed;
            /// <summary>Menfez ucunda (22 Aralık 2026): bu oyuncu turu kendi yürüyüşüyle (<see cref="DoMove"/>) bir menfez ucuna bastı; yeteneğini
            /// kullanmadıkça aynı tur o uçtan menfeze girebilir (<see cref="CanAction"/>). Tur başında ve menfezden geçince silinir. Örnek tahtada hep false.</summary>
            public bool VentStep;
            /// <summary>Kapıya sürüklenen gövde (22 Aralık 2026): bu uzmanın kaçışta kapı karesine sürüklediği gövdenin kimliği; gövde onun
            /// karesinde yatarken Çık (<see cref="EnterGate"/>) ikisini birlikte çıkarır; turlar arası kalır. Kendi yürüyüşü ve onu yerinden oynatan
            /// hamlesi siler (yerinde yapılan hamle silmez); kapıda kendiliğinden düşmüş ya da başkasının bıraktığı gövde çıkanla gitmez (sürükleme
            /// şart). 0: yok.</summary>
            public int GateBody;
            public Intent Intent;
            public Unit Clone() { var u = (Unit)MemberwiseClone(); u.Intent = Intent?.Clone(); return u; }
        }

        public struct Pt { public int X, Y; public Pt(int x, int y) { X = x; Y = y; } }

        /// <summary>Oynanış efekti: arayüz önizleme ve canlandırma için okur.</summary>
        public sealed class Fx
        {
            public string K; public int X, Y, N, Unit, Dx, Dy;
            public string Obj;
        }

        public sealed class LogLine { public int Turn; public string Text, Kind; }

        public sealed class BState
        {
            public RaidParams Params;
            public int Rs, Turn = 1, SpawnPerTurn, Collateral, NextId = 1;
            public string Phase = "player", Layout, OutcomeReason;
            public bool IsCore, OutcomeSuccess, Retreated;
            /// <summary>Kaçış: görevin hedefi tamam (ikmal kasası açıldı ya da hedef dolapların hepsi kırıldı). Tahtadaki her uzman
            /// bir çıkıştan çıkmalı; baskın tahtada uzman kalmayınca biter, geri çekilme yoktur.</summary>
            public bool Escape;
            /// <summary>Bölge ve kademe: imza düşmanı, makinelerin ek canı ve yürüyüşü, uyanma yerlerinin gizli olması (kum fırtınası).</summary>
            public string Signature;
            public int EnemyHp, EnemyMove;
            public bool Fog;
            /// <summary>Gelişmiş makine aklı (<see cref="RaidParams.Tactics"/>).</summary>
            public bool Smart;
            /// <summary>İkmal görevi: kasayı açan uzman (her uzman açabilir) malzemeyi taşır (birim kimliği; 0 ise kasa açılmadı). Malzeme ancak
            /// taşıyıcı bir çıkıştan çıkarsa alınır; taşıyıcı düşerse ya da tahtada kalırsa görev kaybedilir.</summary>
            public int Carrier;
            /// <summary>Çıkışlar: ekibin giriş kareleri (her görevde); kaçışta üstüne basan uzman tahliye edilir.</summary>
            public List<Pt> Exits = new List<Pt>();
            public Cell[,] Cells = new Cell[N, N]; // [y, x]
            public List<Unit> Units = new List<Unit>();
            public List<Pt> Spawns = new List<Pt>();
            /// <summary>Yıkılan duvarlar (sunumun moloz izi): Madenci'nin dinamiti, lokum ve itilen makinenin ikinci vuruşu (<see cref="HitWall"/>).</summary>
            public List<Pt> Rubble = new List<Pt>();
            public List<LogLine> Log = new List<LogLine>();
            public List<Fx> FxList = new List<Fx>();
            public List<BState> Hist = new List<BState>();
            /// <summary>Bölge olayı (<see cref="RaidParams.Event"/>; yoksa null). InEvent: olay adımı ya da zinciri sürüyor (hasar
            /// tavanı, nesne muafiyeti). EvDamageTeam/EvDamageMachines: olayların ekibe ve makinelere verdiği hasar (bot ölçümü).</summary>
            public EvState Ev;
            public bool InEvent;
            public int EvDamageTeam, EvDamageMachines;
            /// <summary>Tesis hazırlığı: bu tura kadar (dahil) uyanma yeri seçilmez (sigorta panosu); bu tura kadar makine planı yürüyüş
            /// içermez (soğutma vanası, ikmal). Örnek tahtada 0.</summary>
            public int QuietTurns, StillTurns;
            /// <summary>Ek 5 (Ek5-A3c, Ek5-S9 a): saldırı odasında kırılan çağrı antenin sonraki uyanma yeri seçiminden eksilteceği makine
            /// (<see cref="PlaceSpawns"/> tüketir). Örnek tahtada ve kırılmamışken 0.</summary>
            public int WakeLess;
            /// <summary>Tesis odası (salt okunur plan; paylaşılır); örnek tahtada (<see cref="Create"/>) null.</summary>
            public FacilityRoom Room;
            /// <summary>Sürüm 10: plan tahtasının (oda kurulurken; <see cref="Room"/> henüz null) odası; yalnız kanonik x için okunur
            /// (<see cref="CanonX(BState, Pt)"/>: döndürülmüş odada olay ve bölge sezgileri giriş batıdaymış gibi çalışır). Oyun tahtasında null.</summary>
            internal FacilityRoom PlanRoom;
            /// <summary>Tesis hamlelerinin değerleri (salt okunur, paylaşılır; Baskin.Actions.cs). Örnek tahtada null: yeni hamle yok.</summary>
            public MoveRules Moves;
            /// <summary>Tesis odası: yerdeki yük (taşıyıcı düştü; −1 yok). Kareye kendi hareketiyle giren ilk ekip üyesi alır.</summary>
            public int CargoX = -1, CargoY = -1;
            /// <summary>İki kişilik iş: işi tutan uzman (0 yok) ve işin karesi (kepenk ya da büyük sandık). Tur sonunda boşa gider.</summary>
            public int HoldId, HoldX = -1, HoldY = -1;
            /// <summary>Büyük sandık bu ziyarette açıldı (oda raporunun Crate'i).</summary>
            public bool CrateOpen;
            /// <summary>Tesis aşama 10: bu ziyaretin sınıf sayaçları (<see cref="FacilityCounters.Classes"/> sırası; oda raporunun Tally'si).
            /// Yalnız <see cref="MoveRules.Tally"/> iken ve sınıfın kademesi 2'den küçükken artar (<see cref="CountTally"/>). Örnek tahtada 0.</summary>
            public int TallyPush, TallyBreach, TallyBuild, TallyCapture, TallyDog, TallyGadget;
            /// <summary>
            /// Tesis aşama 11, savunma (Baskin.Defense.cs): savunma tahtası mı (ilk tur barikat turudur,
            /// makine yok); yerleşmeyi bekleyen makineler (dalgalar,
            /// geliş turuyla; yer ya da makine sınırı yoksa kuyrukta kalır); dalga takvimi (salt okunur, kurulumda yazılır).
            /// Eski ve saldırı tahtasında false/boş.
            /// </summary>
            public bool Defense;
            public List<Incoming> Incoming = new List<Incoming>();
            public List<DefenseWave> Waves = new List<DefenseWave>();

            /// <summary>Sayaçlar, sınıf sırasıyla (yeni dizi).</summary>
            public int[] TallyArray() => new[] { TallyPush, TallyBreach, TallyBuild, TallyCapture, TallyDog, TallyGadget };

            /// <summary>Derin kopya (geçmiş hariç).</summary>
            public BState Clone()
            {
                var c = (BState)MemberwiseClone();
                c.Cells = new Cell[N, N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) c.Cells[y, x] = Cells[y, x].Clone();
                c.Units = Units.Select(u => u.Clone()).ToList();
                c.Spawns = new List<Pt>(Spawns);
                c.Exits = new List<Pt>(Exits);
                c.Rubble = new List<Pt>(Rubble);
                c.Log = new List<LogLine>(Log);
                c.FxList = new List<Fx>(FxList);
                c.Ev = Ev?.Clone();
                c.Incoming = Incoming.Select(i => i.Clone()).ToList();
                c.Waves = new List<DefenseWave>(Waves);
                c.Hist = new List<BState>();
                return c;
            }
        }

        // ---------- Yardımcılar ----------
        static double Rnd(BState B)
        {
            unchecked
            {
                B.Rs = B.Rs + 0x6D2B79F5;
                int t = (B.Rs ^ (int)((uint)B.Rs >> 15)) * (1 | B.Rs);
                t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        }

        static bool Inb(int x, int y) => x >= 0 && y >= 0 && x < N && y < N;
        public static Cell CellAt(BState B, int x, int y) => B.Cells[y, x];
        /// <summary>Tahtadaki birim (düşen ve tahliye edilen sayılmaz).</summary>
        public static Unit UnitAt(BState B, int x, int y) => B.Units.FirstOrDefault(u => OnBoard(u) && u.X == x && u.Y == y);
        static int Man(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by);
        /// <summary>Tahtadaki birimler (düşen ve tahliye edilen sayılmaz).</summary>
        public static List<Unit> Alive(BState B, char side) => B.Units.Where(u => OnBoard(u) && u.Side == side).ToList();
        /// <summary>Tahtada: düşmedi, tahliye edilmedi, asansör kabininde değil.</summary>
        public static bool OnBoard(Unit u) => !u.Dead && !u.Out && !u.Cab;
        /// <summary>Baskındaki makineler (asansör kabinindeki dahil): makine sınırı (<see cref="MaxEnemies"/>) bunu sayar. Ele geçirilen
        /// makine (tutsak, aşama 8) de sayılır.</summary>
        static int Machines(BState B) => B.Units.Count(u => (u.Side == 'e' && !IsTurncoat(u) || IsCaptive(u)) && !u.Dead && !u.Out);
        static void AddFx(BState B, Fx f) => B.FxList.Add(f);
        static void Say(BState B, string text, string kind = "sys") => B.Log.Add(new LogLine { Turn = B.Turn, Text = text, Kind = kind });
        static Obj NewObj(string k, int hp) => new Obj { K = k, Hp = hp, Max = hp };
        public static int Sign(int v) => v > 0 ? 1 : v < 0 ? -1 : 0;

        static Unit NewUnit(BState B, string type, int x, int y)
        {
            var T = UnitTypes[type];
            int hp = T.Hp + (T.Side == 'e' ? B.EnemyHp : 0);
            return new Unit { Id = B.NextId++, Type = type, Side = T.Side, X = x, Y = y, Hp = hp, Max = hp, Armor = T.Armor };
        }

        /// <summary>Uyanan ya da başta eklenen makine: bölgenin imza düşmanı varsa üçte biri o (tek zar, sıra korunur).</summary>
        static string WakeType(BState B, double r) =>
            B.Signature == null ? (r < 0.6 ? "dron" : "bakim") : r < 0.4 ? "dron" : r < 0.7 ? "bakim" : B.Signature;

        /// <summary>Ekip girişinden bütün hedef dolaplara yol var mı (duvar ve nesne eklerken tahta kapanmasın).</summary>
        static bool Connected(BState B, List<Pt> entries)
        {
            var seen = new bool[N, N];
            var q = new Queue<Pt>();
            foreach (var e in entries) { seen[e.Y, e.X] = true; q.Enqueue(e); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in Dirs)
                {
                    int x = p.X + d[0], y = p.Y + d[1];
                    if (!Inb(x, y) || seen[y, x] || CellAt(B, x, y).T == "wall" || CellAt(B, x, y).O != null) continue;
                    seen[y, x] = true; q.Enqueue(new Pt(x, y));
                }
            }
            return TargetsLeft(B).All(t => Dirs.Any(d => Inb(t.X + d[0], t.Y + d[1]) && seen[t.Y + d[1], t.X + d[0]]));
        }

        /// <summary>Bölge özelliği tahtaya ekler: girişin yanı boş kalır, yol kapanmaz; olmazsa o parça eklenmez. <paramref name="ok"/>
        /// (tesis odası) verilirse parça ayrıca o yüklemi bozmamalı; verilmezse bugünkü baskınla aynı.</summary>
        static void Scatter(BState B, List<Pt> entries, int count, Action<Cell> place, Func<Pt, bool> where = null, Func<BState, bool> ok = null)
        {
            var spots = FreeTiles(B).Where(t => CellAt(B, t.X, t.Y).T == "floor" && !entries.Any(e => Man(e.X, e.Y, t.X, t.Y) <= 1) && (where == null || where(t))).ToList();
            for (int placed = 0; placed < count && spots.Count > 0;)
            {
                int k = (int)Math.Floor(Rnd(B) * spots.Count);
                var t = spots[k]; spots.RemoveAt(k);
                var cell = CellAt(B, t.X, t.Y);
                var before = cell.Clone();
                place(cell);
                if (Connected(B, entries) && (ok == null || ok(B))) placed++;
                else B.Cells[t.Y, t.X] = before;
            }
        }

        /// <summary>
        /// Bölge özellikleri tahtaya serpiştirilir. Tesis odası için: <paramref name="allow"/> serpiştirmenin kare süzgecidir (geçit
        /// ve menfez yerleri), <paramref name="ok"/> her parçadan sonra tahtanın yapısını sınar. "acik" dalı bunları kullanmaz (duvar
        /// yıkmak yolu yalnız açar). İkisi de verilmezse bugünkü baskınla aynı çekimler.
        /// </summary>
        static void ApplyRegionTraits(BState B, RaidParams p, List<Pt> entries, Func<Pt, bool> allow = null, Func<BState, bool> ok = null)
        {
            var t = p.Traits;
            Func<Pt, bool> Allowed(Func<Pt, bool> w) => allow == null ? w : w == null ? allow : pt => w(pt) && allow(pt);
            if (t.Contains("dar")) Scatter(B, entries, 3, c => c.T = "wall", Allowed(null), ok);
            if (t.Contains("acik"))
            {
                var walls = new List<Pt>();
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (CellAt(B, x, y).T == "wall") walls.Add(new Pt(x, y));
                for (int i = 0; i < 3 && walls.Count > 0; i++)
                {
                    int k = (int)Math.Floor(Rnd(B) * walls.Count);
                    CellAt(B, walls[k].X, walls[k].Y).T = "floor"; walls.RemoveAt(k);
                }
            }
            if (t.Contains("sebeke")) Scatter(B, entries, 3, c => c.T = "cable", Allowed(null), ok);
            if (t.Contains("sogutma")) Scatter(B, entries, 2, c => c.O = NewObj("cool", 1), Allowed(null), ok);
            if (t.Contains("fabrika")) Scatter(B, entries, 1, c => c.O = NewObj("spawner", 2), Allowed(pt => CanonX(B, pt) >= 4), ok);
        }

        static List<Pt> FreeTiles(BState B)
        {
            var o = new List<Pt>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                if (CellAt(B, x, y).T != "wall" && CellAt(B, x, y).O == null && UnitAt(B, x, y) == null) o.Add(new Pt(x, y));
            return o;
        }

        // ---------- Kurulum ----------
        /// <summary>
        /// Örnek/test tahtası: elle çizilmiş üç haritadan (<see cref="Layouts"/>) biri, kademe, bölge ve baskın tohumuyla. Kampanyada
        /// kullanılmaz (harekât baskını tesis odalarında oynanır, <see cref="CreateRoom"/>); örnek baskın, editör önizlemesi ve motor
        /// testleri içindir. <see cref="RaidParams.MapSeed"/> ve <see cref="RaidParams.Rooms"/> okunmaz; oda kuralları
        /// (<see cref="BState.Room"/>, <see cref="BState.Moves"/>) null kalır.
        /// </summary>
        public static BState Create(RaidParams p)
        {
            var B = new BState
            {
                Params = p, Rs = p.Seed,
                SpawnPerTurn = p.Traits.Contains("kopya") ? 2 : 1,
                IsCore = p.IsCore && p.MissionKind != "loot",
                Signature = string.IsNullOrEmpty(p.Signature) ? null : p.Signature,
                EnemyHp = p.Traits.Contains("guclu") ? 1 : 0,
                EnemyMove = p.Traits.Contains("devriye") ? 1 : 0,
                Fog = p.Traits.Contains("sis"),
                Smart = p.Tactics > 0,
            };
            Rnd(B);
            int cabinet = p.Traits.Contains("zirhli") ? 1 : 0;
            // Örnek/test tahtası: elle çizilmiş üç harita, kademe, bölge ve baskın tohumuyla
            var L = Layouts[(p.Compute + p.RaidNumber + (p.Seed & 7)) % Layouts.Length];
            B.Layout = L.Name;
            var entries = new List<Pt>();
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    char ch = L.Rows[y][x];
                    var c = new Cell { T = ch == '#' ? "wall" : ch == '~' ? "cable" : "floor" };
                    if (ch == 'C') c.O = NewObj(B.IsCore ? "core" : "node", (B.IsCore ? 5 : 4) + cabinet + (IsLoot(B) || B.IsCore ? 0 : p.TargetHpBonus));
                    else if (ch == 'Y' || ch == 'S') c.O = NewObj(StationKind, StationHp(p));
                    else if (ch == 'K') c.O = NewObj("cool", 1);
                    else if (ch == 'U') c.O = NewObj("spawner", 2);
                    B.Cells[y, x] = c;
                    if (ch == 'E') entries.Add(new Pt(x, y));
                    if (ch == 'd') B.Units.Add(NewUnit(B, "dron", x, y));
                    if (ch == 'm') B.Units.Add(NewUnit(B, "bakim", x, y));
                }
            ApplyRegionTraits(B, p, entries);
            B.Exits = new List<Pt>(entries);
            var squad = SquadOf(p);
            for (int i = 0; i < squad.Count && i < entries.Count; i++) B.Units.Add(SquadUnit(B, p, squad[i], entries[i].X, entries[i].Y));
            AddTierMachines(B, p);
            if (B.Signature != null) ApplySignature(B, p, p.Tier >= 3 ? 2 : 1);
            // Bölge olayı: bütün RNG çekimlerinden sonra kurulur ve RNG çekmez (olaysız baskın aynı kalır); saha raporu telsize düşer
            if (!string.IsNullOrEmpty(p.Event) && RegionEvents.ContainsKey(p.Event)) EventSetup(B, p, L.Rows);
            SayOpening(B, p);
            PlanEnemies(B);
            // Güvenli giriş: ilk tur uyanma yok
            if (!p.Traits.Contains("guvenli")) PlaceSpawns(B);
            B.FxList.Clear();
            return B;
        }

        /// <summary>Baskının açılış satırı: ikmal görevinde kural, sunucu görevinde YZ'nin sözü (tesis odasında yalnız hedef oda).</summary>
        static void SayOpening(BState B, RaidParams p)
        {
            string tgt = B.IsCore ? Loc.T("çekirdeğimin") : Loc.T("sunucularımın");
            Say(B, IsLoot(B) ? Loc.T("İkmal kasasını herhangi bir uzmanla bitişik kareden aç; sonra bütün ekip girişten çıkmalı.") : p.Tier > 1 ? Loc.T("Yine sen. Bu sefer kapıda daha çok makine var.") : Loc.F("Demek {0} yerini buldun. Bakalım içeri girebilecek misin.", tgt), IsLoot(B) ? "sys" : "ai");
        }

        /// <summary>Kadro sığınaktan gelir (yaralı uzman eksik canla, yedek acemi, takılı plaka); verilmezse tam ve sağlam üç uzman.</summary>
        internal static List<SquadSlot> SquadOf(RaidParams p) => p.Squad != null && p.Squad.Count > 0 ? p.Squad
            : new[] { "tek", "emp", "ana" }.Select(t => new SquadSlot { Type = t, Hp = UnitTypes[t].Hp }).ToList();

        /// <summary>Kadro üyesinin birimi (can kırpılır, yürüyüş, güç, kişi, EMP, plaka, yetenek hakkı); tahtaya eklenmez.</summary>
        static Unit SquadUnit(BState B, RaidParams p, SquadSlot s, int x, int y)
        {
            var u = NewUnit(B, s.Type, x, y);
            if (s.MaxHp > 0) u.Max = s.MaxHp;
            u.Hp = Math.Max(1, Math.Min(u.Max, s.Hp));
            u.MoveRange = s.Move;
            u.Power = s.Power;
            u.PersonId = s.PersonId;
            u.PersonName = s.PersonName;
            u.EmpBoosts = s.EmpBoosts;
            u.EmpBoostDamage = s.EmpBoostDamage;
            u.Armor = Math.Max(0, s.Armor);
            u.Charges = StartCharges(p, u.Type);
            if (u.Type == FieldType) u.Abilities = s.Abilities != null ? s.Abilities.ToList() : new List<string>();
            if (B.Moves?.Titles == true) u.Titles = s.Titles;
            // Tesis aşama 8: yardımcı yuvadaki ekipman ve baskın hakkı (yalnız tesis odasında; örnek tahtada ekipman yok)
            if (B.Room != null && !string.IsNullOrEmpty(s.Gear)) { u.Gear = s.Gear; u.GearLeft = s.GearCharges; }
            return u;
        }

        /// <summary>
        /// Zorluk kademesi: kademe başına bir makine fazla (takviye bölgesinde ve sertleştirilmiş sunucu görevinde fazladan), uzak
        /// yarıda (<see cref="TierExtra"/>). <paramref name="allow"/> (tesis odası) aday kareleri süzer; verilmezse bugünkü baskınla aynı.
        /// </summary>
        /// <paramref name="less"/>: tesis hazırlığı (çağrı anteni kırık) eki bu kadar azaltır; örnek tahtada 0.
        static void AddTierMachines(BState B, RaidParams p, Func<Pt, bool> allow = null, int less = 0)
        {
            int extra = Math.Max(0, TierExtra(p) - less);
            for (int i = 0; i < extra && Machines(B) < MaxEnemies; i++)
            {
                var spot = FreeTiles(B).Where(t => CanonX(B, t) >= 4 && (allow == null || allow(t))).OrderByDescending(t => CanonX(B, t)).ToList();
                if (spot.Count > 0)
                {
                    var t = spot[(int)Math.Floor(Rnd(B) * Math.Min(6, spot.Count))];
                    B.Units.Add(NewUnit(B, WakeType(B, Rnd(B)), t.X, t.Y));
                }
            }
        }

        /// <summary>İmza düşmanı: tahtada en az <paramref name="want"/> bölge makinesi olur; eksikse son eklenen makineler döner.</summary>
        static void ApplySignature(BState B, RaidParams p, int want)
        {
            var foes = Alive(B, 'e').Where(u => u.Type != B.Signature).ToList();
            int have = Alive(B, 'e').Count(u => u.Type == B.Signature);
            int convert = Math.Min(foes.Count, Math.Max(0, want - have));
            for (int i = 0; i < convert; i++)
            {
                var u = foes[foes.Count - 1 - i];
                var T = UnitTypes[B.Signature];
                u.Type = B.Signature; u.Hp = u.Max = T.Hp + B.EnemyHp; u.Armor = T.Armor;
            }
        }

        /// <summary>Sınırlı yeteneğin baskın başına hakkı (kampanya dengeden verir); öteki uzmanlarda sınırsız.</summary>
        static int StartCharges(RaidParams p, string type) =>
            type == "maden" ? Math.Max(0, p.DynamiteCharges) : type == "duman" ? Math.Max(0, p.SmokeCharges) : -1;

        /// <summary>
        /// Kadro raporunun satırı: baskına giren uzman (canı tahtadaki gibi kırpılmış), yatan uzmanın yerine giren yedek
        /// (<see cref="Rookie"/>) ya da yedeği olmadığı için boş kalan rol (<see cref="Missing"/>).
        /// </summary>
        public sealed class SquadEntry
        {
            public string Type; public int Hp, Max, Armor; public bool Rookie, Missing;
            /// <summary>Kayıt 28: panodan gelen kadroda kişinin adı (eski kadroda boş).</summary>
            public string PersonName;
            /// <summary>Asıl uzman tam iyileşmeden girdi (yedeğin eksik canı yara değildir).</summary>
            public bool Wounded => !Missing && !Rookie && Hp < Max;
        }

        /// <summary>
        /// Baskına giren kadronun durumu, kadro sırasıyla: seçilen roller (<see cref="RaidParams.Roles"/>; yoksa kadronun
        /// türleri, üçten azsa ekip kartları gibi Teknisyen, EMP uzmanı ve Analist'le tamamlanır; kadro da yoksa tam ve sağlam
        /// üç uzman). RNG kullanmaz; görev fişinin kadro raporu (baskın emrinden önce) okur.
        /// </summary>
        public static List<SquadEntry> SquadReport(RaidParams p)
        {
            // Kayıt 28: panodan gelen kadro (roller yok) cep sırasıyla
            if (p.Squad != null && p.Squad.Count > 0 && p.Squad.Any(s => s.Type == FieldType))
                return p.Squad.Select(s =>
                {
                    int top = s.MaxHp > 0 ? s.MaxHp : UnitTypes[s.Type].Hp;
                    return new SquadEntry { Type = s.Type, PersonName = s.PersonName, Hp = Math.Max(1, Math.Min(top, s.Hp)), Max = top, Armor = Math.Max(0, s.Armor), Rookie = s.Rookie };
                }).ToList();
            var squad = p.Squad != null && p.Squad.Count > 0 ? p.Squad
                : new[] { "tek", "emp", "ana" }.Select(t => new SquadSlot { Type = t, Hp = UnitTypes[t].Hp }).ToList();
            var roles = p.Roles != null && p.Roles.Count > 0 ? p.Roles : squad.Select(s => s.Type).ToList();
            if (p.Roles == null || p.Roles.Count == 0)
                foreach (var r in new[] { "tek", "emp", "ana" }) if (roles.Count < 3 && !roles.Contains(r)) roles.Add(r);
            var list = new List<SquadEntry>();
            foreach (var role in Simulation.Roles.Where(roles.Contains))
            {
                var slot = squad.FirstOrDefault(s => s.Type == role);
                int max = slot != null && slot.MaxHp > 0 ? slot.MaxHp : UnitTypes[role].Hp;
                list.Add(slot == null
                    ? new SquadEntry { Type = role, Max = max, Missing = true }
                    : new SquadEntry { Type = role, Hp = Math.Max(1, Math.Min(max, slot.Hp)), Max = max, Armor = Math.Max(0, slot.Armor), Rookie = slot.Rookie });
            }
            return list;
        }

        // ---------- Hasar, itme ----------
        static void Hurt(BState B, Unit u, int n, string why)
        {
            if (u.Dead || n <= 0) return;
            // Hasar tavanı: olaylardan (zinciri dahil) birim son olay adımından beri en çok 1 hasar alır
            if (B.InEvent && B.Ev != null)
            {
                if (B.Ev.Hurt.Contains(u.Id)) return;
                B.Ev.Hurt.Add(u.Id);
                n = 1;
            }
            // §B.9 soğuk koridor: fazla hasar olay hasarıdır, tavanı B.Ev.Hurt (liste EventEnd sonunda temizlenir): birim oyuncu turu ile
            // makine evresi boyunca en çok 1 fazla alır. Buz ve plaka fazlayı da emer.
            int baseN = n;
            bool cold = false;
            if (!B.InEvent && InCold(B, u.X, u.Y) && !B.Ev.Hurt.Contains(u.Id))
            {
                B.Ev.Hurt.Add(u.Id);
                n += 1;
                cold = true;
                AddFx(B, new Fx { K = "brittle", X = u.X, Y = u.Y, Unit = u.Id });
                Say(B, Loc.F("{0}: soğuk koridorda darbe 1 fazla.", UnitName(u)), "sys");
            }
            if (u.Ice > 0)
            {
                // Buz kabuğu (kriyo hattı) hasarı plakadan önce karşılar
                int a = Math.Min(u.Ice, n);
                u.Ice -= a; n -= a;
                AddFx(B, new Fx { K = "ice", X = u.X, Y = u.Y, Unit = u.Id });
                Say(B, Loc.F("{0}: buz kabuğu darbeyi karşıladı.", UnitName(u)), "sys");
                if (n <= 0) return;
            }
            if (u.Armor > 0)
            {
                // Zırh plakası ilk hasarı karşılar ve kırılır
                int a = Math.Min(u.Armor, n);
                u.Armor -= a; n -= a;
                AddFx(B, new Fx { K = "plate", X = u.X, Y = u.Y, Unit = u.Id });
                Say(B, Loc.F("{0}: zırh plakası darbeyi karşıladı ve kırıldı.", UnitName(u)), "sys");
                if (n <= 0) return;
            }
            u.Hp -= n;
            AddFx(B, new Fx { K = "dmg", X = u.X, Y = u.Y, N = n, Unit = u.Id });
            if (B.InEvent) { if (IsSpecialist(u)) B.EvDamageTeam += n; else if (u.Side == 'e') B.EvDamageMachines += n; }
            else if (cold)
            {
                // Koridorun fazlası: plaka ya da buz önce fazlayı emmiş sayılır; sayaç yalnız gerçekten kaybedilen fazla canı yazar
                int extra = Math.Max(0, n - baseN);
                if (IsSpecialist(u)) B.EvDamageTeam += extra; else if (u.Side == 'e') B.EvDamageMachines += extra;
            }
            if (u.Hp > 0) return;
            u.Dead = true; u.Hp = 0;
            // Tesis aşama 8: kırılan aygıt hurdaya döner, köpek tahtadan çekilir (gövde değildir); tutsak makine gibi devre dışı
            if (IsGadget(u)) { GadgetDown(B, u, true); return; }
            AddFx(B, new Fx { K = IsDog(u) ? "dog-down" : "die", X = u.X, Y = u.Y, Unit = u.Id });
            string w = why != null ? " (" + why + ")" : "";
            if (IsDog(u)) Say(B, Loc.T("Köpek yaralandı: tahtadan çekildi."), "bad");
            else if (IsSpecialist(u)) Say(B, Loc.F("{0} yere düştü{1}.", UnitName(u), w), "bad");
            else Say(B, Loc.F("{0} devre dışı{1}.", UnitName(u), w), "good");
            MachineScrap(B, u);
            if (DropCargo(B, u)) return;
            // Kaçışta taşıyıcı düştü: malzeme gitti, tahtada kalanlar yine de çıkmalı (baskın tahtada uzman kalmayınca biter)
            if (u.Id == B.Carrier && B.Phase == "player")
                Say(B, Alive(B, 'p').Any(IsSpecialist) ? Loc.F("{0} düştü: ikmal malzemeleri kaybedildi. Ekibin geri kalanı yine de çıkmalı.", UnitName(u)) : Loc.F("{0} düştü: ikmal malzemeleri kaybedildi.", UnitName(u)), "bad");
        }

        /// <summary>
        /// Tesis odası: taşıyıcı düşünce yük düştüğü kareye düşer; kareye kendi hareketiyle giren ilk ekip üyesi alır (aşama 6). Kare
        /// geçilemiyorsa (raf kaymasının duvarı) yük en yakın açık kareye düşer (çekimsiz). Aşama 12: Katar
        /// kenarından düşen taşıyıcının yükü son karesinde kalır (<see cref="FallOff"/>). Taşıyıcı değilse ya da tesis ikmali değilse false.
        /// </summary>
        static bool DropCargo(BState B, Unit u)
        {
            if (u.Id != B.Carrier || B.Room == null || !IsLoot(B)) return false;
            B.Carrier = 0;
            var at = new Pt(u.X, u.Y);
            if (!Passable(B, at.X, at.Y)) at = NearestOpen(B, at, new HashSet<int>(), new HashSet<int>()) ?? at;
            B.CargoX = at.X; B.CargoY = at.Y;
            AddFx(B, new Fx { K = "cargo-drop", X = at.X, Y = at.Y, Unit = u.Id });
            Say(B, Loc.F("{0} düştü: yük yere düştü. Kareye giren ilk ekip üyesi alır.", UnitName(u)), "bad");
            return true;
        }

        /// <param name="tech">Levye'nin sabotajı: soğutma vanasını yalnız o kapatır (tesis odası).</param>
        static void HurtObj(BState B, int x, int y, int n, bool tech = false)
        {
            var c = CellAt(B, x, y);
            if (c.O == null || n <= 0) return;
            // Olay ve zinciri nesnelere işlemez; basınçlı tüp ve kaynak kolu darbeyi kendi kuralıyla karşılar
            if (B.Ev != null && (B.InEvent || EventObjectHit(B, x, y, c.O))) return;
            var o = c.O;
            // Soğutma vanasını yalnız Levye'nin sabotajı kapatır (örnek tahtada vana yok)
            if (o.K == "vana" && !tech)
            {
                AddFx(B, new Fx { K = "armor", X = x, Y = y });
                Say(B, Loc.T("Soğutma vanasını yalnız Levye kapatabilir."), "sys");
                return;
            }
            // Baskın yalnız istasyonlar ya da ekip bitince kaybedilir: ikmal kasası darbe almaz
            if (IsTarget(o.K) && IsLoot(B))
            {
                AddFx(B, new Fx { K = "armor", X = x, Y = y });
                Say(B, Loc.T("İkmal kasası zırhlı: darbe işlemez."), "sys");
                return;
            }
            o.Hp -= n;
            AddFx(B, new Fx { K = "dmg", X = x, Y = y, N = n, Obj = o.K });
            if (o.Hp > 0) return;
            c.O = null;
            AddFx(B, new Fx { K = "break", X = x, Y = y, Obj = o.K });
            if (o.K == StationKind) StationDown(B);
            else if (o.K == "spawner") Say(B, Loc.T("Kopya dolabı kırıldı: oradan robot uyanmayacak."), "good");
            else if (o.K == "cool")
            {
                Say(B, Loc.T("Soğutma ünitesi patladı."), "sys");
                foreach (var d in Dirs) { Blasted(B, x + d[0], y + d[1]); DamageAt(B, x + d[0], y + d[1], 1, Loc.T("patlama")); }
            }
            else if (IsTarget(o.K)) { Say(B, Loc.F("{0} kırıldı.", Loc.T(ObjNames[o.K])), "good"); CheckWin(B); }
            else if (IsDevice(o.K))
            {
                // Ek5-A3c (Ek5-S9 a): saldırı odasında etkisi aynı baskında sonraki turdan; Ek5-A5: satırı bunu söyler (eski "etkisi hedef
                // odasında görülecek" satırı yalnız tesis saldırı odası dışındaki yolda kalır)
                bool down = B.Room != null && !B.Defense && B.Moves != null && IsAttackRoom(B);
                Say(B, B.Defense ? Loc.F("{0} kırıldı.", Loc.T(ObjNames[o.K]))
                    : down ? Loc.F("{0} devre dışı: etkisi sonraki turdan başlar.", Loc.T(ObjNames[o.K]))
                    : Loc.F("{0} devre dışı: etkisi hedef odasında görülecek.", Loc.T(ObjNames[o.K])), "good");
                if (down) DeviceDown(B, o.K);
            }
            else if (o.K == "yayici") Say(B, Loc.F("{0} kırıldı.", Loc.T(ObjNames[o.K])), "good");
        }

        /// <summary>
        /// Ek 5 (Ek5-A3c, Ek5-S9 a; geliştiricinin 11 Aralık cevabı): saldırı odasında kırılan donanımın etkisi aynı baskında sonraki turdan
        /// başlar; satırlar odanın kurulumundaki hazırlık satırlarının kırılma anındaki sözüdür ("ilk {0} tur" yerine "sonraki {0} tur";
        /// Ek5-A5, yeni anahtarlar; <see cref="RoomBoard"/>'un hazırlık satırları aynı kalır). Sigorta panosu: sonraki
        /// <see cref="MoveRules.PanelQuietTurns"/> turun planında uyanma yeri seçilmez (bu turun işaretli uyanmaları sürer). Soğutma vanası:
        /// sonraki <see cref="MoveRules.ValveStillTurns"/> turun makine planı yürüyüşsüz (her görevde). Çağrı anteni: sonraki uyanma yeri
        /// seçiminde <see cref="MoveRules.AntennaMachines"/> makine eksik (<see cref="BState.WakeLess"/>; satırı <see cref="PlaceSpawns"/> yazar).
        /// Plan ve uyanma yeri yalnız tur başında seçildiği için kırıldığı turu etkilemez. RNG çekmez; geri alma ve önizleme durumla taşır.
        /// </summary>
        static void DeviceDown(BState B, string kind)
        {
            var m = B.Moves;
            if (kind == "pano" && m.PanelQuietTurns > 0)
            {
                B.QuietTurns = Math.Max(B.QuietTurns, B.Turn + m.PanelQuietTurns);
                Say(B, Loc.F("Sigorta panosu kırık: kopya dolapları sonraki {0} tur makine uyandırmaz.", m.PanelQuietTurns), "good");
            }
            else if (kind == "vana" && m.ValveStillTurns > 0)
            {
                B.StillTurns = Math.Max(B.StillTurns, B.Turn + m.ValveStillTurns);
                Say(B, Loc.F("Soğutma vanası kapalı: makineler sonraki {0} tur yürüyemez.", m.ValveStillTurns), "good");
            }
            else if (kind == "anten") B.WakeLess += m.AntennaMachines;
        }

        static void DamageAt(BState B, int x, int y, int n, string why)
        {
            if (!Inb(x, y)) return;
            var u = UnitAt(B, x, y);
            if (u != null) Hurt(B, u, n, why);
            else if (CellAt(B, x, y).O != null) HurtObj(B, x, y, n);
        }

        /// <summary>
        /// Birimi bir kare iter (sabotaj, EMP, koşu darbesi, tüp; aşama 13'te tampon): cıvatalı makine tutar; Katar'da kuzey ya da güney
        /// dışına itilen düşer (<see cref="FallOff"/>; o itme için "push" Fx'i yazılmaz); turnike, duvar ve tahta kenarı, nesne ve birim
        /// çarpması 1 hasar; sonra kablo ve yağ. <paramref name="slide"/> (aşama 12, Yalpa'nın yatışı, <see cref="EndTilt"/>): cıvatalı
        /// makine sessizce tutar (Fx ve telsiz yok), "push" yerine "slide" Fx'i (N: 0 çarptı, 1 kaydı) yazılır; kural öbür hâllerde aynı.
        /// Mars (<see cref="Weightless"/>; <paramref name="drift"/> false değilse): birim çarpana dek süzülür (her adım bir "push" Fx'i);
        /// itilen bu itmede en çok 1 hasar alır (yoldaki kablo vurduysa çarpma ona vurmaz; çarpılan birim yine 1 alır). Çekmeler
        /// (Çapa) <paramref name="drift"/> = false ile çağırır. Yerinden oynayan makine <see cref="Shove"/> ile işaretlenir (saldırısı hedefe
        /// dönükse önündekine vurur). Düz duvara çarpan robot duvara bir vuruş işletir (<see cref="SlamWall"/>, 23 Aralık 2026; Yalpa'nın
        /// yatışı da sayılır); tahta kenarı ve dayanıklı duvar sayılmaz.
        /// </summary>
        static void Push(BState B, Unit u, int[] d, bool slide = false, bool drift = true, bool judged = false)
        {
            if (u.Dead) return;
            // Tesis aşama 10: cıvatalı ayaklı makine yerinden oynamaz (çarpma hasarı da yok); Yalpa'nın kaymasında sessizce tutar
            if (Bolted(B, u)) { if (!slide) BoltHold(B, u); return; }
            bool zeroG = drift && Weightless(B), hurt = false;
            // 21 Aralık 2026: makinenin nişanı itilmeden önceki karesinde bir kez okunur (ilk adım olursa işaretlenir; Displace okudu: judged)
            bool live = !judged && AimLive(B, u);
            for (int step = 0; step < N; step++)
            {
                int nx = u.X + d[0], ny = u.Y + d[1];
                // Aşama 12: Katar'ın açık kenarı (kuzey ve güney; cıvatadan sonra, turnike ve duvardan önce)
                if (!Inb(nx, ny) && IsOpenEdgeRow(B, ny)) { FallOff(B, u, d); return; }
                var fx = new Fx { K = slide ? "slide" : "push", X = u.X, Y = u.Y, Dx = d[0], Dy = d[1], Unit = u.Id };
                AddFx(B, fx);
                // Turnike: ters yönde itilen kenara çarpar ve yerinde kalır (olay hasarı)
                if (B.Ev != null && Inb(nx, ny) && !CanStep(B, u.X, u.Y, nx, ny)) { if (!hurt) EventHurt(B, u, Loc.T("turnike")); return; }
                if (!Inb(nx, ny) || CellAt(B, nx, ny).T == "wall") { if (!hurt) Hurt(B, u, 1, Loc.T("duvara çarptı")); SlamWall(B, u, nx, ny, d); Struck(B, u.X, u.Y, nx, ny); return; }
                if (CellAt(B, nx, ny).O != null) { if (!hurt) Hurt(B, u, 1, IsBarrier(CellAt(B, nx, ny).O.K) ? Loc.T("engele çarptı") : Loc.T("dolaba çarptı")); HurtObj(B, nx, ny, 1); Struck(B, u.X, u.Y, nx, ny); return; }
                var o = UnitAt(B, nx, ny);
                if (o != null) { if (!hurt) Hurt(B, u, 1, Loc.T("çarpışma")); Hurt(B, o, 1, Loc.T("çarpışma")); Struck(B, u.X, u.Y, nx, ny); return; }
                if (live) { u.Pushed = true; live = false; }
                u.X = nx; u.Y = ny;
                if (slide) fx.N = 1;
                if (!zeroG) { CableHurt(B, u); Slide(B, u, d, judged: true); return; }
                // Mars: süzülme sürer; kablo bir itmede bir kez vurur
                if (!hurt && CellAt(B, u.X, u.Y).T == "cable") { hurt = true; CableHurt(B, u); }
                if (u.Dead) return;
            }
        }

        /// <summary>Yalnız testler: gerçek hasar yolu (buz, plaka, düşüş, yükün düşmesi).</summary>
        internal static void TestHurt(BState B, Unit u, int n) => Hurt(B, u, n, null);

        /// <summary>Yalnız testler: karedeki nesneye gerçek hasar yoluyla vurur.</summary>
        internal static void TestHurtObj(BState B, int x, int y, int n) => HurtObj(B, x, y, n);

        /// <summary>Uzman bir çıkıştan tahliye edildi: tahtadan kalkar (Out).</summary>
        static void Evacuate(BState B, Unit u)
        {
            u.Out = true;
            AddFx(B, new Fx { K = "evac", X = u.X, Y = u.Y, Unit = u.Id });
            Say(B, Loc.F("{0} tahliye edildi.", UnitName(u)), "good");
        }

        /// <summary>
        /// Her hamleden sonra: kaçışta bir çıkışta duran uzman tahliye edilir (yürüyerek, itilerek ya da kaçış başlarken orada
        /// durarak; tesis odasında bunun yerine kapı kuralı: kapıda duran kartın Çık satırıyla çıkar, <see cref="EnterGate"/>). Tahtada uzman kalmadıysa
        /// (kabindeki baskında sayılır) kaçışta baskın biter (<see cref="FinishEscape"/>), kaçıştan önce kaybedilir.
        /// </summary>
        static void CheckEscape(BState B)
        {
            if (B.Phase != "player") return;
            if (B.Escape && B.Room == null)
                foreach (var u in Alive(B, 'p').Where(IsSpecialist))
                {
                    if (!B.Exits.Any(p => p.X == u.X && p.Y == u.Y)) continue;
                    Evacuate(B, u);
                }
            // Asansör kabinindeki uzman tahtada değil ama baskında. Köpek, aygıt ve tutsak sayılmaz (aşama 8)
            if (Alive(B, 'p').Any(IsSpecialist) || B.Units.Any(u => IsSpecialist(u) && !u.Dead && u.Cab))
            {
                if (B.Defense && DefenseCleared(B)) DefenseHeld(B);
                return;
            }
            if (B.Escape) FinishEscape(B);
            else Lose(B, Loc.T("Ekibin tamamı yere düştü."));
        }

        /// <summary>Hedef dolapların hepsi kırıldı: sunucu görevinde kaçış başlar (ikmal görevinde kasa açılınca başlar).</summary>
        static void CheckWin(BState B)
        {
            // Aşama 11: savunmada hedef ve kaçış yoktur
            if (B.Defense) return;
            if (TargetsLeft(B).Count > 0 || IsLoot(B) || B.Escape) return;
            BeginEscape(B);
            Say(B, Loc.T("Hedef kırıldı. Şimdi bütün ekip girişten çıkmalı."), "good");
        }

        /// <summary>
        /// Kaçışın sonu (tahtada uzman kalmadı): ayakta çıkan uzman yoksa baskın kaybedilir (kayıt 27). Varsa sunucu görevi hedef kırıldığı için
        /// kazanılır, ikmal görevi malzemeyi taşıyan çıktıysa.
        /// </summary>
        static void FinishEscape(BState B)
        {
            if (!B.Units.Any(u => IsSpecialist(u) && u.Out && !u.Dead)) { Lose(B, Loc.T("Ekibin tamamı yere düştü.")); return; }
            var carrier = B.Carrier != 0 ? ById(B, B.Carrier) : null;
            bool won = !IsLoot(B) || carrier != null && carrier.Out;
            // Tesis odasının tahtası önceki odalarda düşenleri taşımaz: kadro sayılır
            // Tesisin girişinden sürüklenerek çıkarılan düşen (Dead + Out) çıkan uzman sayılmaz (örnek tahtada Dead + Out yok)
            int all = B.Room != null ? SquadOf(B.Params).Count : B.Units.Count(IsSpecialist), gone = B.Units.Count(u => IsSpecialist(u) && u.Out && !u.Dead);
            bool full = gone == all;
            B.Phase = won ? "won" : "lost";
            B.OutcomeSuccess = won;
            B.OutcomeReason = !won
                ? IsDog(carrier) && !carrier.Dead ? Loc.T("Köpek yükle tahtada kaldı: ikmal malzemeleri kaybedildi.")
                : carrier == null && B.Room != null ? Loc.T("Yük odada kaldı: ikmal malzemeleri kaybedildi.")
                : carrier != null ? Loc.F("{0} düştü: ikmal malzemeleri kaybedildi.", UnitName(carrier)) : Loc.T("Yük kayboldu: ikmal malzemeleri kaybedildi.")
                : IsLoot(B) ? full ? Loc.T("İkmal malzemeleri alındı. Ekip tahliye edildi.") : Loc.F("İkmal malzemeleri alındı. Ekipten {0}/{1} uzman çıktı.", gone, all)
                : B.IsCore ? full ? Loc.T("Çekirdek yok edildi. Ekip tahliye edildi.") : Loc.F("Çekirdek yok edildi. Ekipten {0}/{1} uzman çıktı.", gone, all)
                : full ? Loc.T("YZ düğümü kırıldı. Ekip tahliye edildi.") : Loc.F("YZ düğümü kırıldı. Ekipten {0}/{1} uzman çıktı.", gone, all);
        }

        public static List<(int X, int Y, Obj O)> TargetsLeft(BState B)
        {
            var o = new List<(int, int, Obj)>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var ob = CellAt(B, x, y).O; if (ob != null && IsTarget(ob.K)) o.Add((x, y, ob)); }
            return o;
        }

        // ---------- Hareket ----------
        /// <summary>Dost birimlerin içinden geçilebilir ama üstünde durulamaz; düşman, dolap ve duvar geçilmez.</summary>
        public static List<Pt> Reachable(BState B, Unit u)
        {
            var T = UnitTypes[u.Type];
            int move = (u.Side == 'p' && u.MoveRange > 0 ? u.MoveRange : T.Move) + (u.Side == 'e' ? B.EnemyMove : 0);
            // §B.9: yürüyen yol odasında bant adımları bedava (0-1 BFS); öbür tahtalar aşağıdaki BFS'le bayt aynı
            if (Is(B, "yuruyenyol")) return BeltWalk(B, u, move, null, null);
            var seen = new Dictionary<int, int> { [u.Y * N + u.X] = 0 };
            var q = new Queue<Pt>();
            q.Enqueue(new Pt(u.X, u.Y));
            var o = new List<Pt>();
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                int d = seen[p.Y * N + p.X];
                if (d >= move) continue;
                foreach (var dd in Dirs)
                {
                    int nx = p.X + dd[0], ny = p.Y + dd[1];
                    if (!Inb(nx, ny) || seen.ContainsKey(ny * N + nx)) continue;
                    var c = CellAt(B, nx, ny);
                    if (c.T == "wall" || c.O != null) continue;
                    if (B.Ev != null && !CanStep(B, p.X, p.Y, nx, ny)) continue;
                    var other = UnitAt(B, nx, ny);
                    if (other != null && other.Side != u.Side) continue;
                    seen[ny * N + nx] = d + 1;
                    if (!Frosted(B, nx, ny)) q.Enqueue(new Pt(nx, ny));
                    if (other == null) o.Add(new Pt(nx, ny));
                }
            }
            return o;
        }

        // ---------- Oyuncu yetenekleri ----------
        /// <summary>
        /// Yeteneğin hedef kareleri. <paramref name="ability"/> birimin yeteneklerinden biri (verilmezse ilki; <see cref="AbilitiesOf"/>)
        /// ya da <see cref="CrateAbility"/> (yalnız bitişik ikmal kasası). Birimin taşımadığı yetenekte boş. Bitişik ikmal kasası her
        /// yeteneğin de hedefidir (kitsiz uzmanınki dahil).
        /// </summary>
        public static List<Pt> Targets(BState B, Unit u, string ability = null)
        {
            var o = new List<Pt>();
            // §B.9 su basmış bölme: suda duran eylem yapamaz
            if (InFlood(B, u.X, u.Y)) return o;
            if (ability != null && ability != CrateAbility && !HasAbility(u, ability)) return o;
            var ab = ability == CrateAbility ? null : ability ?? FirstAbility(u);
            // Söndürme bulutu: buluta ve buluttan nişan alınmaz; bitişik nesneye iş (sabotaj) serbest
            bool clouded = InCloud(B, u.X, u.Y);
            if (ab == "sabotaj")
            {
                foreach (var d in Dirs)
                {
                    int x = u.X + d[0], y = u.Y + d[1];
                    if (!Inb(x, y)) continue;
                    if (UnitAt(B, x, y) != null ? !clouded && !InCloud(B, x, y) : CellAt(B, x, y).O != null) o.Add(new Pt(x, y));
                }
            }
            else if (ab == "emp")
            {
                if (!clouded)
                    foreach (var d in Dirs) for (int k = 2; k <= 5; k++) { int x = u.X + d[0] * k, y = u.Y + d[1] * k; if (Inb(x, y) && !InCloud(B, x, y)) o.Add(new Pt(x, y)); }
            }
            else if (ab == "kanca")
            {
                foreach (var d in Dirs) { var h = HookTrace(B, u, d); if (h != null) o.Add(new Pt(h.X, h.Y)); }
            }
            else if (ab == "dinamit")
            {
                if (!clouded)
                    foreach (var d in Dirs) { int x = u.X + d[0], y = u.Y + d[1]; if (Inb(x, y) && DynamiteTarget(B, u, x, y) && !InCloud(B, x, y)) o.Add(new Pt(x, y)); }
            }
            else if (ab == "duman" && u.Charges != 0)
            {
                foreach (var d in Dirs)
                    for (int k = 1; k <= SmokeRange; k++)
                    {
                        int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                        if (Inb(x, y) && CellAt(B, x, y).T != "wall" && !CellAt(B, x, y).Smoke) o.Add(new Pt(x, y));
                    }
            }
            // İkmal kasası her uzmanın işidir: bitişik kasa yeteneğin hedefidir (sıra korunur, sona eklenir; buluttaki iş serbest)
            foreach (var d in Dirs)
            {
                int x = u.X + d[0], y = u.Y + d[1];
                if (CabinetAt(B, u, x, y) && !o.Any(t => t.X == x && t.Y == y)) o.Add(new Pt(x, y));
            }
            return o;
        }

        /// <summary>İkmal görevinde uzmanın bitişiğindeki kapalı ikmal kasası (köpek, tutsak, aygıt ve sızmacı açamaz).</summary>
        static bool CabinetAt(BState B, Unit u, int x, int y) =>
            IsLoot(B) && IsSpecialist(u) && Inb(x, y) && Man(u.X, u.Y, x, y) == 1 && UnitAt(B, x, y) == null
            && CellAt(B, x, y).O is Obj o && IsTarget(o.K);

        /// <summary>Kasayı açan uzman malzemeleri alır ve taşıyıcı olur; kaçış başlar. Yeteneğin hakkını harcar, şarj harcamaz.</summary>
        static void OpenCabinet(BState B, Unit u, int x, int y)
        {
            var cargo = CellAt(B, x, y).O;
            CellAt(B, x, y).O = null;
            B.Carrier = u.Id;
            BeginEscape(B);
            AddFx(B, new Fx { K = "loot", X = x, Y = y, Obj = cargo.K });
            Say(B, Loc.F("{0} malzemeleri aldı. Şimdi bütün ekip girişten çıkmalı: tahtada kalan uzman baskında düşmüş sayılır.", UnitName(u)), "good");
        }

        /// <summary>Sis bombasının menzili (düz hat, engellerin üstünden).</summary>
        const int SmokeRange = 4;

        /// <summary>Dinamit: bitişik duvar (hak kaldıysa), robot ya da sıradan nesne; hedef dolap, ikmal kasası ve dost uzman değil.
        /// Tesis odasının ağır kepengi ve büyük sandığın nişi iki kişilik iştir, dinamitle açılmaz (örnek tahtada bayraklar hep false); §B.9 istif'in
        /// konteyneri de yıkılmaz (savunmada da; <see cref="IsContainer"/>).</summary>
        static bool DynamiteTarget(BState B, Unit u, int x, int y)
        {
            var wc = CellAt(B, x, y);
            if (wc.T == "wall") return u.Charges != 0 && !wc.Shutter && !wc.Crate && !wc.Double && !IsContainer(B, x, y);
            var t = UnitAt(B, x, y);
            if (t != null) return t.Side == 'e';
            var o = CellAt(B, x, y).O;
            return o != null && !IsTarget(o.K);
        }

        sealed class Hit { public int X, Y, K; public bool Edge, None; }

        static Hit HookTrace(BState B, Unit u, int[] d)
        {
            // Kanca buluttan atılmaz, buluta girince kesilir
            if (InCloud(B, u.X, u.Y)) return null;
            for (int k = 1; k <= 5; k++)
            {
                int x = u.X + d[0] * k, y = u.Y + d[1] * k;
                if (!Inb(x, y)) return k > 1 ? new Hit { X = x - d[0], Y = y - d[1], K = k - 1, Edge = true } : null;
                if (InCloud(B, x, y)) return null;
                if (CellAt(B, x, y).T == "wall" || CellAt(B, x, y).O != null || UnitAt(B, x, y) != null) return new Hit { X = x, Y = y, K = k };
            }
            return null;
        }

        static void ApplyAbility(BState B, Unit u, int x, int y, string ability = null)
        {
            var ab = ability == CrateAbility ? null : ability ?? FirstAbility(u);
            var d = new[] { Sign(x - u.X), Sign(y - u.Y) };
            // Aynı yetenek komutu ve önizleme yolu kullanılır; ikmal görevinde bitişik kasa kırılmaz, açılır (her uzman)
            if (CabinetAt(B, u, x, y)) { OpenCabinet(B, u, x, y); return; }
            if (ab == "sabotaj")
            {
                var t = UnitAt(B, x, y);
                if (t != null) { Hurt(B, t, Math.Max(1, u.Power), Loc.T("sabotaj")); Unbolt(B, t); Push(B, t, d); }
                else if (CellAt(B, x, y).O != null) HurtObj(B, x, y, 2, tech: true);
            }
            else if (ab == "emp")
            {
                MarkPulse(B, x, y);
                int empDamage = 1 + ApplyPlanningEmpBoost(B, u);
                AddFx(B, new Fx { K = "emp", X = x, Y = y });
                // Kereste (§B.9): EMP ateş sayılmaz; gazı yine tutuşturur
                Fire(B, x, y, emp: true);
                var o = CellAt(B, x, y).O;
                if (o != null && IsTarget(o.K) && UnitAt(B, x, y) == null) AddFx(B, new Fx { K = "armor", X = x, Y = y });
                // Tesis aşama 8: oyuncunun EMP'si aygıta işlemez (hasar ve itme yok)
                else if (!IsGadget(UnitAt(B, x, y))) DamageAt(B, x, y, empDamage, Loc.T("EMP"));
                foreach (var dd in Dirs) { var t = UnitAt(B, x + dd[0], y + dd[1]); if (t != null && !IsGadget(t)) Push(B, t, dd); }
            }
            else if (ab == "kanca")
            {
                var h = HookTrace(B, u, d);
                if (h == null) return;
                AddFx(B, new Fx { K = "hook", X = h.X, Y = h.Y });
                var t = !h.Edge ? UnitAt(B, h.X, h.Y) : null;
                if (t != null)
                {
                    // Kanca robota 1 hasar verir; sağ kalan robot ve dost uzman çekilir
                    if (t.Side != u.Side) Hurt(B, t, 1, Loc.T("kanca"));
                    // Tesis aşama 10: cıvatalı makine çekilmez (hasar yine 1)
                    if (!t.Dead && h.K > 1 && Bolted(B, t)) BoltHold(B, t);
                    else if (!t.Dead && h.K > 1)
                    {
                        // Kayıt 28: kanca çarptığını kullananın yanına kadar çeker, kare kare (kablo her karede, yağ her adımda); turnikede
                        // ters yönde çekilen kenara çarpıp durur, önüne çıkan engelde ya da birimde de durur
                        var back = new[] { -d[0], -d[1] };
                        bool moved = false;
                        while (!t.Dead && Man(t.X, t.Y, u.X, u.Y) > 1)
                        {
                            int nx = t.X + back[0], ny = t.Y + back[1];
                            if (B.Ev != null && !CanStep(B, t.X, t.Y, nx, ny)) { EventHurt(B, t, Loc.T("turnike")); break; }
                            if (!Passable(B, nx, ny) || UnitAt(B, nx, ny) != null) break;
                            if (!moved) { Shove(B, t); AddFx(B, new Fx { K = "pull", Unit = t.Id }); }
                            t.X = nx; t.Y = ny;
                            moved = true;
                            CableHurt(B, t);
                            Slide(B, t, back, judged: true);
                        }
                    }
                }
                else if (h.K > 1 || h.Edge)
                {
                    int tx = h.Edge ? h.X : h.X - d[0], ty = h.Edge ? h.Y : h.Y - d[1];
                    // Atılma turnikenin kapalı kenarında durur
                    bool gate = false;
                    if (B.Ev != null)
                        for (int cx = u.X, cy = u.Y; !(cx == tx && cy == ty); cx += d[0], cy += d[1])
                            if (!CanStep(B, cx, cy, cx + d[0], cy + d[1])) { tx = cx; ty = cy; gate = true; break; }
                    if (!(tx == u.X && ty == u.Y)) { u.X = tx; u.Y = ty; CableHurt(B, u); Slide(B, u, d); }
                    if (gate) EventHurt(B, u, Loc.T("turnike"));
                }
            }
            else if (ab == "dinamit")
            {
                AddFx(B, new Fx { K = "dynamite", X = x, Y = y, Unit = u.Id });
                var cell = CellAt(B, x, y);
                if (cell.T != "wall") { DamageAt(B, x, y, 1, Loc.T("dinamit")); return; }
                // §B.9 istif: konteyner dinamitle açılmaz (dönek Madenci'nin yeniden nişanı da)
                if (IsContainer(B, x, y)) return;
                if (u.Charges > 0) u.Charges--;
                Breach(B, x, y, d, Loc.T("Madenci duvarı yıktı."));
            }
            else if (ab == "duman")
            {
                CellAt(B, x, y).Smoke = true;
                if (u.Charges > 0) u.Charges--;
                AddFx(B, new Fx { K = "smoke", X = x, Y = y, Unit = u.Id });
            }
        }

        /// <summary>
        /// Duvar yıkılır (dinamit ve aşama 8'in dinamit lokumu; hak sayacı çağıranda): kalıcı zemin, moloz izi, telsiz satırı
        /// (<paramref name="say"/>), raf ve tavan, moloz bir kare öteye sıçrar (duvarda ve tahta kenarında durur, hedef dolaba ve ikmal
        /// kasasına işlemez). RNG çekmez.
        /// </summary>
        static void Breach(BState B, int x, int y, int[] d, string say)
        {
            CellAt(B, x, y).T = "floor";
            CellAt(B, x, y).WallHits = 0;
            B.Rubble.Add(new Pt(x, y));
            AddFx(B, new Fx { K = "breach", X = x, Y = y, Dx = d[0], Dy = d[1] });
            Say(B, say, "good");
            ShelfBroken(B, x, y);
            Struck(B, x, y, x, y);
            int rx = x + d[0], ry = y + d[1];
            if (!Inb(rx, ry) || CellAt(B, rx, ry).T == "wall") return;
            Struck(B, rx, ry, rx, ry);
            AddFx(B, new Fx { K = "debris", X = rx, Y = ry, Dx = d[0], Dy = d[1] });
            var v = UnitAt(B, rx, ry);
            var ro = CellAt(B, rx, ry).O;
            if (v != null) Hurt(B, v, 1, Loc.T("moloz"));
            else if (ro != null && !IsTarget(ro.K)) HurtObj(B, rx, ry, 1);
        }

        static void Snapshot(BState B) => B.Hist.Add(B.Clone());

        /// <summary>Ekip birimi yürüyebilir / eylem yapabilir mi (aygıt hiçbirini yapamaz, aşama 8).</summary>
        public static bool CanMove(BState B, Unit u) => B.Phase == "player" && OnBoard(u) && u.Side == 'p' && !IsGadget(u) && !u.Moved && !u.Acted;
        public static bool CanAct(BState B, Unit u) => B.Phase == "player" && OnBoard(u) && u.Side == 'p' && !IsGadget(u) && !u.Acted && !InFlood(B, u.X, u.Y);
        static Unit ById(BState B, int id) => B.Units.FirstOrDefault(v => v.Id == id);

        public static bool DoMove(BState B, int uid, int x, int y)
        {
            var u = ById(B, uid);
            if (u == null || !CanMove(B, u)) return false;
            if (!Reachable(B, u).Any(t => t.X == x && t.Y == y)) return false;
            Snapshot(B);
            u.X = x; u.Y = y; u.Moved = true; u.GateBody = 0;
            // 22 Aralık 2026: menfez ucuna yürüyen aynı tur menfezden geçebilir (yürüyüş bitse de)
            u.VentStep = B.Room != null && CellAt(B, x, y).Vent != 0;
            // Tesis odası: yerdeki yükün karesine yürüyen alır
            PickCargo(B, u);
            // 22 Aralık 2026: kapı karesine yürüyen çıkmaz, kapıda durur; çıkışı kartın Çık satırıdır (EnterGate). Eskiden uzman ve köpek basınca çıkardı
            CheckEscape(B);
            return true;
        }

        /// <summary>Yetenek: <paramref name="ability"/> birimin yeteneklerinden biri (verilmezse ilki) ya da <see cref="CrateAbility"/>.</summary>
        public static bool DoAct(BState B, int uid, int x, int y, string ability = null)
        {
            var u = ById(B, uid);
            if (u == null || !CanAct(B, u)) return false;
            if (!Targets(B, u, ability).Any(t => t.X == x && t.Y == y)) return false;
            Snapshot(B);
            B.FxList.Clear();
            ApplyAbility(B, u, x, y, ability);
            u.Acted = true; u.Moved = true;
            CheckEscape(B);
            return true;
        }

        /// <summary>Turdaki son hamleyi geri alır. Durum yerinde değiştirilir.</summary>
        public static bool Undo(BState B)
        {
            if (B.Hist.Count == 0 || B.Phase != "player") return false;
            var prev = B.Hist[B.Hist.Count - 1];
            var hist = B.Hist;
            hist.RemoveAt(hist.Count - 1);
            CopyInto(prev, B);
            B.Hist = hist;
            return true;
        }

        static void CopyInto(BState src, BState dst)
        {
            var c = src.Clone();
            dst.Params = c.Params; dst.Rs = c.Rs; dst.Turn = c.Turn; dst.SpawnPerTurn = c.SpawnPerTurn;
            dst.Collateral = c.Collateral; dst.NextId = c.NextId; dst.Phase = c.Phase; dst.Layout = c.Layout; dst.OutcomeReason = c.OutcomeReason;
            dst.IsCore = c.IsCore; dst.OutcomeSuccess = c.OutcomeSuccess; dst.Retreated = c.Retreated; dst.Escape = c.Escape;
            dst.Signature = c.Signature; dst.EnemyHp = c.EnemyHp; dst.EnemyMove = c.EnemyMove; dst.Fog = c.Fog;
            dst.Carrier = c.Carrier; dst.Exits = c.Exits; dst.Smart = c.Smart; dst.Rubble = c.Rubble;
            dst.Cells = c.Cells; dst.Units = c.Units; dst.Spawns = c.Spawns; dst.Log = c.Log; dst.FxList = c.FxList;
            dst.Ev = c.Ev; dst.InEvent = c.InEvent; dst.EvDamageTeam = c.EvDamageTeam; dst.EvDamageMachines = c.EvDamageMachines;
            dst.Room = c.Room; dst.PlanRoom = c.PlanRoom; dst.QuietTurns = c.QuietTurns; dst.StillTurns = c.StillTurns;
            dst.WakeLess = c.WakeLess;
            dst.Moves = c.Moves; dst.CargoX = c.CargoX; dst.CargoY = c.CargoY; dst.HoldId = c.HoldId; dst.HoldX = c.HoldX; dst.HoldY = c.HoldY;
            dst.CrateOpen = c.CrateOpen;
            dst.TallyPush = c.TallyPush; dst.TallyBreach = c.TallyBreach; dst.TallyBuild = c.TallyBuild; dst.TallyCapture = c.TallyCapture;
            dst.TallyDog = c.TallyDog; dst.TallyGadget = c.TallyGadget;
            dst.Defense = c.Defense; dst.Incoming = c.Incoming; dst.Waves = c.Waves;
        }

        public sealed class PreviewResult
        {
            public List<Fx> Fx;
            public List<(int Unit, Pt From, Pt To)> Moves;
            public int Collateral;
            /// <summary>Won: hamle baskını bitirir (son uzman çıkar); Escape: hamle kaçışı başlatır (kasa açılır, son hedef kırılır).</summary>
            public bool Won, Escape;
            /// <summary>Hamleden sonra makinelerin niyetleri (sise kesilen atış, dinamitin açtığı hat).</summary>
            public List<IntentView> Intents;
            /// <summary>Hamleden sonra bölge olayının işaretleri ve birim uyarıları (olay yoksa boş).</summary>
            public HazardView Hazards;
            /// <summary>Tesis hamleleri (<see cref="PreviewAction"/>): pusu hattının kareleri (yoksa boş), iki kişilik iş bu hamlede
            /// açılıyor mu, hamleden sonraki taşıyıcı (birim kimliği; 0 yok).</summary>
            public List<Pt> Line = new List<Pt>();
            public bool Opens;
            public int Carrier;
        }

        /// <summary>Bir yeteneğin sonucu: durumun kopyasında uygulanır, değişen her şey listelenir.</summary>
        public static PreviewResult Preview(BState B, int uid, int x, int y, string ability = null)
        {
            var C = B.Clone();
            C.FxList.Clear();
            var u = ById(C, uid);
            ApplyAbility(C, u, x, y, ability);
            CheckEscape(C);
            return Diff(B, C);
        }

        /// <summary>Hamleden önceki (<paramref name="B"/>) ve sonraki (<paramref name="C"/>, kopya) durumun farkı: önizlemenin gövdesi.</summary>
        static PreviewResult Diff(BState B, BState C)
        {
            var moves = new List<(int, Pt, Pt)>();
            foreach (var cu in C.Units)
            {
                var ou = ById(B, cu.Id);
                if (ou != null && (ou.X != cu.X || ou.Y != cu.Y)) moves.Add((cu.Id, new Pt(ou.X, ou.Y), new Pt(cu.X, cu.Y)));
            }
            return new PreviewResult { Fx = C.FxList, Moves = moves, Collateral = C.Collateral - B.Collateral, Won = C.Phase == "won", Escape = C.Escape && !B.Escape, Intents = Baskin.Intents(C), Hazards = Hazards(C), Carrier = C.Carrier };
        }

        // ---------- Düşman ----------
        /// <summary>Smoked: niyet sise kesildi (None ile birlikte; X, Y sisli kare). Cloud: söndürme bulutuna kesildi ya da
        /// makine buluttan nişan alamıyor.</summary>
        /// <summary>Flood: makine su basmış karede, niyeti söndü (§B.9 "bolme"). Held: hattında birim ya da istasyon kalmadı, makine ateşini
        /// tutar (<see cref="AimNow"/>; None ile birlikte). Wall: itilen makinenin saldırısı yalnız önündeki duvara varıyor (X, Y duvar;
        /// None ile birlikte, ateş eder, <see cref="WallTarget"/>).</summary>
        sealed class ITarget { public int X, Y, K; public bool None, Smoked, Cloud, Flood, Held, Wall; }

        /// <summary>Kilitleyicinin ve havanın menzili.</summary>
        const int LockRange = 4, LobRange = 3;

        /// <summary>
        /// Niyetin vuracağı kare: ateş ve kilit düz hatta ilk engele (kilit en çok 4 kare), havan 3 kare öteye engellerin
        /// üstünden, patlama makinenin kendi karesine (çevresi <see cref="BlastArea"/>), öteki niyetler bitişik kareye.
        /// Sis nişanlı ateşi keser: atış ve kilit sise girince, yakın vuruş ve havan sisli kareye kesilir (Smoked). Sis yalnız
        /// makine evresinde durur, plan onu görmez.
        /// </summary>
        static ITarget IntentTarget(BState B, Unit e, string kind, int dir, int px, int py)
        {
            int dx = Dirs[dir][0], dy = Dirs[dir][1];
            // §B.9 su basmış bölme: suda duran makine (ve sızmacı) eylem yapamaz; niyeti söner
            if (InFlood(B, px, py)) return new ITarget { X = px, Y = py, K = 0, None = true, Flood = true };
            if (IsTurncoat(e) && e.Intent?.Kind == kind) return FieldTarget(B, e, dir);
            if (IsSignatureIntent(kind)) return SignatureTarget(B, e, kind, dir, px, py);
            if (kind == "shoot" || kind == "lock")
            {
                int range = kind == "lock" ? LockRange : N;
                // Söndürme bulutundan nişan alınmaz
                if (InCloud(B, px, py)) return Inb(px + dx, py + dy) ? new ITarget { X = px + dx, Y = py + dy, K = 1, None = true, Cloud = true } : null;
                for (int k = 1; k < N; k++)
                {
                    int x = px + dx * k, y = py + dy * k;
                    if (!Inb(x, y) || k > range) return new ITarget { X = x - dx, Y = y - dy, K = k - 1, None = true };
                    if (CellAt(B, x, y).Smoke) return new ITarget { X = x, Y = y, K = k, None = true, Smoked = true };
                    if (InCloud(B, x, y)) return new ITarget { X = x, Y = y, K = k, None = true, Cloud = true };
                    if (CellAt(B, x, y).T == "wall" || StopsShot(CellAt(B, x, y).O)) return new ITarget { X = x, Y = y, K = k };
                    var u = UnitAt(B, x, y);
                    if (u != null && u.Id != e.Id) return new ITarget { X = x, Y = y, K = k };
                }
                return null;
            }
            if (kind == "lob")
            {
                int lx = px + dx * LobRange, ly = py + dy * LobRange;
                if (!Inb(lx, ly)) return null;
                if (InCloud(B, px, py) || InCloud(B, lx, ly)) return new ITarget { X = lx, Y = ly, K = LobRange, None = true, Cloud = true };
                bool hidden = CellAt(B, lx, ly).Smoke;
                return new ITarget { X = lx, Y = ly, K = LobRange, None = hidden, Smoked = hidden };
            }
            if (kind == "blast") return new ITarget { X = px, Y = py, K = 0 };
            int tx = px + dx, ty = py + dy;
            if (!Inb(tx, ty)) return null;
            // Onarım, kalkan ve çoğaltma saldırı değil: sis ve bulut yalnız yakın vuruşu keser
            if (kind == "melee" && (InCloud(B, px, py) || InCloud(B, tx, ty))) return new ITarget { X = tx, Y = ty, K = 1, None = true, Cloud = true };
            bool smoked = kind == "melee" && CellAt(B, tx, ty).Smoke;
            return new ITarget { X = tx, Y = ty, K = 1, None = smoked, Smoked = smoked };
        }

        /// <summary>Patlamanın vurduğu kareler: makinenin çevresindeki dört kare.</summary>
        public static List<Pt> BlastArea(int x, int y) =>
            Dirs.Select(d => new Pt(x + d[0], y + d[1])).Where(p => Inb(p.X, p.Y)).ToList();

        static void PlaceSpawns(BState B)
        {
            B.Spawns = new List<Pt>();
            if (B.Phase != "player") return;
            // Tesis hazırlığı (sigorta panosu kırık): ilk QuietTurns tur uyanma yeri seçilmez, çekim de yok
            if (B.Turn <= B.QuietTurns) return;
            int room = MaxEnemies - Machines(B);
            var cand = new List<Pt>();
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var o = CellAt(B, x, y).O;
                    if (o == null || o.K != "spawner") continue;
                    foreach (var d in Dirs)
                    {
                        int nx = x + d[0], ny = y + d[1];
                        // §B.9 istif: vincin iniş yerleri (Shelf zemin) uyanma yeri olmaz; orada uyanan vinçle itilir ya da sabitlenir
                        if (Inb(nx, ny) && CellAt(B, nx, ny).T != "wall" && CellAt(B, nx, ny).O == null && UnitAt(B, nx, ny) == null && !(Is(B, "istif") && CellAt(B, nx, ny).Shelf) && !cand.Any(c => c.X == nx && c.Y == ny))
                            cand.Add(new Pt(nx, ny));
                    }
                }
            // Ek5-A3c (Ek5-S9 a): kırılan çağrı anteni sonraki uyanma yeri seçiminden makine eksiltir; seçilecek yer yoksa sonrakine kalır
            int cut = 0;
            if (B.Room != null && B.WakeLess > 0)
            {
                int want = Math.Min(Math.Min(B.SpawnPerTurn, room), cand.Count);
                if (want > 0)
                {
                    cut = Math.Min(B.WakeLess, want);
                    B.WakeLess -= cut;
                    Say(B, Loc.F("Çağrı anteni kırık: {0} makine eksik geldi.", cut), "good");
                }
            }
            for (int i = 0; i < Math.Min(B.SpawnPerTurn, room) - cut && cand.Count > 0; i++)
            {
                int k = (int)Math.Floor(Rnd(B) * cand.Count);
                B.Spawns.Add(cand[k]);
                cand.RemoveAt(k);
            }
        }

        public sealed class IntentView
        {
            public int Unit, Order, Dir, FromX, FromY, TargetX, TargetY;
            public string Kind;
            public bool HasTarget, TargetNone;
            /// <summary>Makine su basmış karede: niyet söndü (§B.9).</summary>
            public bool Flood;
            /// <summary>Niyet sise kesildi: hedef sisli kare, kimse vurulmaz.</summary>
            public bool Smoked;
            /// <summary>Hedef hattan çekildi: makine ateşini tutar, hiçbir şeye vurmaz (TargetNone ile birlikte).</summary>
            public bool Held;
            /// <summary>Niyet söndürme bulutuna kesildi ya da makine buluttan nişan alamıyor (TargetNone ile birlikte).</summary>
            public bool Cloud;
            /// <summary>Patlamanın vuracağı kareler (öteki niyetlerde boş).</summary>
            public List<Pt> Area = new List<Pt>();
            /// <summary>Makine itildi (<see cref="Unit.Pushed"/>): saldırısını önündekine yapar, ateşini tutmaz.</summary>
            public bool Pushed;
            /// <summary>İtilen makinenin saldırısının vuracağı duvarlar (yalnız itilende; çatlar ya da yıkılır, <see cref="HitWall"/>).</summary>
            public List<Pt> Walls = new List<Pt>();
        }

        /// <summary>Arayüz için: her düşmanın gösterilen niyeti (yalan olabilir).</summary>
        public static List<IntentView> Intents(BState B)
        {
            var list = new List<IntentView>();
            foreach (var e in Alive(B, 'e').Where(u => u.Intent != null).OrderBy(u => u.Order))
            {
                int dir = e.Intent.Dir;
                var t = AimNow(B, e);
                bool held = HoldsFire(e, t);
                list.Add(new IntentView
                {
                    Unit = e.Id, Order = e.Order, Kind = e.Intent.Kind, Dir = dir,
                    // İtilen makinenin yalnız duvara varan saldırısı hedefli gösterilir (ok duvara)
                    FromX = e.X, FromY = e.Y, HasTarget = t != null, TargetNone = t != null && t.None && !t.Wall, Held = held, Smoked = t != null && t.Smoked, Cloud = t != null && t.Cloud, TargetX = t?.X ?? 0, TargetY = t?.Y ?? 0,
                    Flood = t != null && t.Flood,
                    Pushed = e.Pushed, Walls = e.Pushed && !held ? ReachedWalls(B, e, t) : new List<Pt>(),
                    Area = e.Intent.Kind == "emp" && t != null && !t.None ? BlastArea(t.X, t.Y).Concat(new[] { new Pt(t.X, t.Y) }).ToList() :
                        e.Intent.Kind == "blast" ? (t != null && (t.Flood || held) ? new List<Pt>() : BlastArea(e.X, e.Y)) : SignatureArea(e.Intent.Kind, dir, e.X, e.Y, t),
                });
            }
            return list;
        }

        static void Lose(BState B, string reason) { B.Phase = "lost"; B.OutcomeSuccess = false; B.OutcomeReason = reason; }

        /// <summary>Bir makinenin niyeti (düşman evresinde, sırası gelince).</summary>
        static void ApplyIntent(BState B, Unit e, ITarget t)
        {
            if (IsTurncoat(e))
            {
                if (e.Intent.Kind != "sabotaj" || UnitAt(B, t.X, t.Y) != null) ApplyAbility(B, e, t.X, t.Y, e.Intent.Kind);
                return;
            }
            if (IsSignatureIntent(e.Intent.Kind)) { ApplySignatureIntent(B, e, t); return; }
            switch (e.Intent.Kind)
            {
                case "repair":
                {
                    var o = CellAt(B, t.X, t.Y).O;
                    if (o != null && IsTarget(o.K) && o.Hp < o.Max) { o.Hp++; AddFx(B, new Fx { K = "heal", X = t.X, Y = t.Y }); Say(B, Loc.F("Bakım robotu {0} onardı.", LowerName(Loc.T(ObjNames[o.K]))), "bad"); }
                    break;
                }
                case "melee":
                {
                    var v = UnitAt(B, t.X, t.Y);
                    MachineDamageAt(B, t.X, t.Y, e.Type == "montaj" ? SignatureRules(B).BuildDamage : 2,
                        e.Type == "montaj" ? UnitName(e) : Loc.T("bakım robotu"));
                    HitSlide(B, v, e.Intent.Dir);
                    break;
                }
                case "lob":
                {
                    var v = UnitAt(B, t.X, t.Y);
                    Blasted(B, t.X, t.Y);
                    MachineDamageAt(B, t.X, t.Y, 1, Loc.T("havan"));
                    HitSlide(B, v, e.Intent.Dir);
                    break;
                }
                case "lock":
                {
                    var v = UnitAt(B, t.X, t.Y);
                    // Aşama 8: kilit aygıta işlemez
                    if (v == null || v.Side != 'p' || IsGadget(v)) break;
                    v.Locked = true;
                    AddFx(B, new Fx { K = "lock", X = v.X, Y = v.Y, Unit = v.Id });
                    Say(B, Loc.F("{0} kilitlendi: bu tur yürüyemez.", UnitName(v)), "bad");
                    break;
                }
                case "shield":
                {
                    var v = UnitAt(B, t.X, t.Y);
                    if (v == null || v.Side != 'e' || v.Armor > 0) break;
                    v.Armor = 1;
                    AddFx(B, new Fx { K = "shield", X = v.X, Y = v.Y, Unit = v.Id });
                    Say(B, Loc.F("Kalkan dronu {0} zırhladı.", LowerUnitName(v)), "bad");
                    break;
                }
                case "clone":
                {
                    // Uyanma gibi: karede biri varsa uyanma engellenir ama duran 1 hasar alır
                    var v = UnitAt(B, t.X, t.Y);
                    if (v != null) { Hurt(B, v, 1, Loc.T("uyanmayı engelledi")); break; }
                    if (CellAt(B, t.X, t.Y).T == "wall" || CellAt(B, t.X, t.Y).O != null || Machines(B) >= MaxEnemies) break;
                    B.Units.Add(NewUnit(B, "dron", t.X, t.Y));
                    AddFx(B, new Fx { K = "spawn", X = t.X, Y = t.Y });
                    Say(B, Loc.T("Çoğaltıcı yeni bir dron uyandırdı."), "bad");
                    break;
                }
                case "blast":
                {
                    AddFx(B, new Fx { K = "blast", X = e.X, Y = e.Y, Unit = e.Id });
                    Say(B, Loc.T("Patlayan robot infilak etti."), "bad");
                    foreach (var a in BlastArea(e.X, e.Y)) { Blasted(B, a.X, a.Y); MachineDamageAt(B, a.X, a.Y, 1, Loc.T("patlama")); }
                    if (!e.Dead) { e.Dead = true; e.Hp = 0; AddFx(B, new Fx { K = "die", X = e.X, Y = e.Y, Unit = e.Id }); MachineScrap(B, e); }
                    break;
                }
                default:
                {
                    // Atış geçtiği ve vurduğu kareleri ateşler (yanıcı gaz); yağdaki hedef isabet yönünde kayar
                    if (B.Ev != null) for (int k = 1; k <= t.K; k++) Fire(B, e.X + Dirs[e.Intent.Dir][0] * k, e.Y + Dirs[e.Intent.Dir][1] * k);
                    var v = UnitAt(B, t.X, t.Y);
                    MachineDamageAt(B, t.X, t.Y, 1, Loc.T("dron ateşi"));
                    HitSlide(B, v, e.Intent.Dir);
                    break;
                }
            }
        }

        public static bool EndTurn(BState B) => EndTurn(B, true);

        // Plan puanındaki ileri bakışta henüz görülmeyen saha belirtileri ve kimlik kullanılmaz.
        internal static bool ForecastTurn(BState B) => EndTurn(B, false);

        static bool EndTurn(BState B, bool fieldEvents)
        {
            // Tesis odası, son nefes: turun başında düşmüş olanlar (oyuncunun hamle sırasında ya da önceki turlarda düşen) kurala girmez
            var down = B.Phase == "player" && B.Room != null && B.Moves != null && B.Moves.LastBreath
                ? new HashSet<int>(B.Units.Where(u => IsSpecialist(u) && u.Dead).Select(u => u.Id)) : null;
            bool done = EndTurnCore(B, fieldEvents);
            if (done && down != null && B.Phase != "player") LastBreath(B, down);
            return done;
        }

        /// <summary>
        /// Son nefes (belge §4.3): bu makine evresinde düşen gövde, tesisin girişinde (<see cref="IsFinalExit"/>) oda oyuncu bir daha
        /// hamle yapamadan bittiyse (kaçış) ve ekipten biri ayakta çıktıysa (tahliye) ekiple gider. Geri çekilme ve
        /// kaçıştan önce kaybedilen oda değişmez (yerde yatan ölür). Oyuncuya bir tur kalan gövde turun başında <paramref name="down"/>
        /// içindedir: eski kural. RNG çekmez.
        /// </summary>
        static void LastBreath(BState B, HashSet<int> down)
        {
            if (!IsFinalExit(B)) return;
            bool standing = B.Units.Any(u => IsSpecialist(u) && !u.Dead && u.Out);
            if (!standing) return;
            foreach (var u in B.Units)
            {
                if (!LyingBody(u) || down.Contains(u.Id)) continue;
                u.Breath = true;
                Say(B, Loc.F("{0} son nefeste düştü; ekip onu da götürdü.", UnitName(u)), "good");
            }
        }

        static bool EndTurnCore(BState B, bool fieldEvents)
        {
            if (B.Phase != "player") return false;
            B.FxList.Clear(); B.Hist.Clear();
            // Tesis odası: bu tur ikinci uzman gelmeyen iki kişilik iş boşa gider (örnek tahtada hiçbir şey yapmaz)
            ClearHold(B);
            // Geçen turun kilidi çözülür; bu evrede vurulan uzman gelecek tur yürüyemez
            foreach (var u in B.Units) if (u.Side == 'p') u.Locked = false;
            if (fieldEvents)
            {
                ApplyPulseContacts(B);
                FieldMachinePhase(B);
            }
            Say(B, Loc.F("— Tur {0}: makineler hareket ediyor —", B.Turn), "turn");
            // 1) Niyetler sırayla (itilen robot niyetini yeni yerinden uygular; saldırısı hedefe dönükken itilen önündekine vurur, duvar da
            // olsa: Baskin.WallHits.cs)
            foreach (var e in Alive(B, 'e').OrderBy(u => u.Order).ToList())
            {
                if (e.Dead || e.Intent == null || B.Phase != "player") continue;
                var t = AimNow(B, e);
                // §B.9 su basmış bölme: suda duran makinenin niyeti söner
                if (t != null && t.Flood)
                {
                    AddFx(B, new Fx { K = "flooded", Unit = e.Id, X = e.X, Y = e.Y });
                    Say(B, Loc.F("{0} suda: eylem yok.", UnitName(e)), "good");
                    continue;
                }
                // Hedefi hattan çekilen makine ateş etmez: duvara, boş kareye ve öbür nesnelere vurulmaz (itilen makine tutmaz)
                if (HoldsFire(e, t))
                {
                    Say(B, Loc.F("{0} hedefini kaybetti: ateş etmedi.", UnitName(e)), "good");
                    continue;
                }
                AddFx(B, new Fx { K = "attack", Unit = e.Id, X = t?.X ?? e.X, Y = t?.Y ?? e.Y });
                if (t != null && t.Smoked)
                {
                    AddFx(B, new Fx { K = "smoked", Unit = e.Id, X = t.X, Y = t.Y });
                    Say(B, Loc.F("{0} sisli kareye saldırdı: isabet yok.", UnitName(e)), "good");
                }
                if (t != null && t.Cloud)
                {
                    AddFx(B, new Fx { K = "clouded", Unit = e.Id, X = t.X, Y = t.Y });
                    Say(B, Loc.F("{0} bulutta nişan alamadı.", UnitName(e)), "sys");
                }
                ResolveIntent(B, e, t);
            }
            if (fieldEvents) ApplyPulseContacts(B);
            // Sis makine evresinin sonunda dağılır: yeni plan onu görmez
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) B.Cells[y, x].Smoke = false;
            // Tesis aşama 8 (K3): aygıtlar niyetlerden ve sisin dağılmasından sonra, kaçış denetiminden ve uyanmadan önce çalışır
            RunDevices(B);
            // Kaçışta makinelerin itmesi uzmanı çıkışa atabilir (tahliye edilir); tahtada uzman kalmadıysa baskın biter. Kaçıştan
            // önce ekibin düşmesi uyanmadan sonra sayılır (eski baskınlar aynı kalır).
            if (B.Escape) CheckEscape(B);
            if (B.Phase != "player") return true;
            // 2) Uyanma: işaretli karede biri duruyorsa uyanma engellenir ama duran hasar alır
            foreach (var s in B.Spawns)
            {
                var u = UnitAt(B, s.X, s.Y);
                if (u != null) { Hurt(B, u, 1, Loc.T("uyanmayı engelledi")); Say(B, Loc.T("Uyanan kopya engellendi."), u.Side == 'p' ? "good" : "sys"); continue; }
                if (CellAt(B, s.X, s.Y).O != null) continue;
                var tp = WakeType(B, Rnd(B));
                B.Units.Add(NewUnit(B, tp, s.X, s.Y));
                AddFx(B, new Fx { K = "spawn", X = s.X, Y = s.Y });
                Say(B, Loc.F("Yeni bir {0} uyandı.", LowerName(UnitTypes[tp].Name)), "bad");
            }
            B.Spawns = new List<Pt>();
            // 3) Bölge olayı: takvimli adımlar ve olgunlaşan fitiller; plan olaydan sonraki tahtayı görür
            if (B.Ev != null) EventEnd(B);
            CheckEscape(B);
            if (B.Phase != "player") return true;
            B.Turn++;
            // 4) Yeni plan
            // Kilitli ya da donmuş uzman bu tur yürüyemez (yeteneği serbest)
            foreach (var u in B.Units) if (u.Side == 'p') { u.Moved = u.Locked || u.Frozen; u.Acted = false; u.DogCommands = 0; u.VentStep = false; }
            // Aşama 11: savunmada gelen makineler (dalgalar) yerleşir; aynı tur planlanır
            if (B.Defense) PlaceIncoming(B);
            // Tesis aşama 8: tutsakların süresi (planlamadan önce; bırakılan makine bu planı niyetsiz geçirir)
            AdvanceCaptives(B);
            PlanEnemies(B);
            // Tesis odası: pusu hatları makineler yeni yerlerine geçtikten sonra, uyanmadan önce ateşlenir (örnek tahtada hiçbir şey)
            FireAmbush(B);
            // Savunmanın son makinesini pusu düşürdüyse kanat bu anda tutulur
            if (B.Defense) CheckEscape(B);
            if (fieldEvents) FieldDogReport(B);
            PlaceSpawns(B);
            return true;
        }

        static readonly System.Globalization.CultureInfo UiCulture = new System.Globalization.CultureInfo("tr-TR");

        /// <summary>Cümle içi ad: oyun dilinin küçük harfi (Türkçede “İ → i”); kısaltmalar (YZ, AI) korunur.</summary>
        static string LowerName(string name)
        {
            var culture = Loc.IsSource ? UiCulture : System.Globalization.CultureInfo.InvariantCulture;
            return string.Join(" ", name.Split(' ').Select(w => w.Length > 1 && w.ToUpper(culture) == w ? w : w.ToLower(culture)));
        }

        /// <summary>Kayıt 28: panodan gelen kadronun birim türü (<see cref="UnitTypes"/>; roller kalktı).</summary>
        public const string FieldType = "saha";
        /// <summary>Yetenek yerine verilen sözde yetenek: yalnız bitişik ikmal kasasını açar (<see cref="Targets"/>, <see cref="DoAct"/>).</summary>
        public const string CrateAbility = "ikmal";

        /// <summary>Birimin yetenekleri: <see cref="FieldType"/>'ta kişinin kitlerinden (<see cref="Unit.Abilities"/>), öteki türlerde
        /// türün tek yeteneği; yoksa boş.</summary>
        public static IReadOnlyList<string> AbilitiesOf(Unit u)
        {
            if (u == null) return Array.Empty<string>();
            if (u.Type == FieldType) return (IReadOnlyList<string>)u.Abilities ?? Array.Empty<string>();
            string ab = UnitTypes.TryGetValue(u.Type, out var t) ? t.Ability : null;
            return ab == null ? Array.Empty<string>() : new[] { ab };
        }

        public static bool HasAbility(Unit u, string ability) => ability != null && AbilitiesOf(u).Contains(ability);

        /// <summary>Birimin ilk yeteneği (Q ve dönek niyeti); yoksa null.</summary>
        public static string FirstAbility(Unit u)
        {
            var list = AbilitiesOf(u);
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>Telsiz satırındaki ad: kişi birimde kişinin adı (kayıt 28), yoksa türün adı.</summary>
        public static string UnitName(Unit u) =>
            u.Class == null && !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : UnitTypes[u.Type].Name;

        /// <summary>Uzmanın bitişiğinde açılabilir ikmal kasası var (ikmal görevi; <see cref="CrateAbility"/> satırı yalnız o zaman görünür).</summary>
        public static bool CrateNear(BState B, Unit u) => u != null && Dirs.Any(d => CabinetAt(B, u, u.X + d[0], u.Y + d[1]));

        /// <summary>
        /// Uzmanın seçim anahtarı (kayıt 28): panodan gelen kadroda (<see cref="FieldType"/>) cep sırası '1'–'3', eski türlerde türün kısa
        /// harfi (T, E, A, M, S). Görünen harf değildir (<see cref="UnitInitial"/>): aynı baş harfli iki kişi karışmaz.
        /// </summary>
        public static char UnitKey(BState B, Unit u)
        {
            if (u == null) return '\0';
            if (u.Type != FieldType) return UnitTypes[u.Type].Short[0];
            int slot = u.Slot >= 0 ? u.Slot : B == null ? 0 : B.Units.Where(v => v.Type == FieldType && IsSpecialist(v)).ToList().IndexOf(u);
            return (char)('1' + Math.Max(0, slot));
        }

        /// <summary>Taşın ve kartın harfi (kayıt 28): kişinin adının baş harfi (Türkçe büyük harf), adsızda türün kısa harfi.</summary>
        public static string UnitInitial(Unit u)
        {
            if (u == null) return "";
            if (u.Class != null || string.IsNullOrEmpty(u.PersonName?.Trim())) return UnitTypes[u.Type].Short;
            return NameInitial(u.PersonName);
        }

        /// <summary>Adın baş harfi, Türkçe büyük harfle (i → İ, ı → I); boş adda boş dizgi.</summary>
        public static string NameInitial(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) return "";
            char c = name[0];
            return c == 'i' ? "İ" : c == 'ı' ? "I" : char.ToUpperInvariant(c).ToString();
        }

        /// <summary>Cümle içi ad: kişinin adı olduğu gibi, türün adı küçük harfle (<see cref="LowerName"/>).</summary>
        static string LowerUnitName(Unit u) =>
            u.Class == null && !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : LowerName(UnitTypes[u.Type].Name);

        /// <summary>Geri çekilme: kaçıştan önce ekip olduğu gibi döner, baskın kaybedilir. Kaçışta yoktur: ekip çıkışa yürür.</summary>
        public static bool Retreat(BState B)
        {
            if (B.Phase != "player" || B.Escape) return false;
            Lose(B, Loc.T("Ekip geri çekildi."));
            B.Retreated = true;
            return true;
        }

        public static RaidResult Result(BState B)
        {
            var team = B.Units.Where(u => IsSpecialist(u) || IsTurncoat(u)).ToList();
            return new RaidResult
            {
                Success = B.Phase == "won", Retreat = B.Retreated, Collateral = B.Collateral,
                Down = team.Count(u => u.Dead || IsTurncoat(u)), Turns = B.Turn,
                Reason = B.OutcomeReason ?? "",
                CiviliansLeft = Enumerable.Range(0, N * N).Count(i => CellAt(B, i % N, i / N).O?.K == StationKind),
                Hp = team.Select(u => u.Dead || IsTurncoat(u) ? 0 : u.Hp).ToList(),
                Armor = team.Select(u => u.Armor).ToList(),
                Turned = team.Where(IsTurncoat).Select(u => u.Slot).ToList(),
                Subdued = team.Where(u => IsTurncoat(u) && u.Dead && !u.Overboard && !u.Out).Select(u => u.Slot).ToList(),
                Left = team.Select((u, i) => (u, i)).Where(x => IsTurncoat(x.u) && (!x.u.Dead || x.u.Overboard || x.u.Out)).Select(x => x.i).ToList(),
            };
        }

        /// <summary>Gerileme testleri için durumun özeti (RaidEngineTests).</summary>
        public static string Signature(BState B)
        {
            var objs = new List<string>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var o = CellAt(B, x, y).O; if (o != null) objs.Add($"{o.K}{x}{y}:{o.Hp}{(o.MachineBuilt ? "M" : "")}"); }
            // Yıkılan duvar, sis, sınırlı yetenek hakkı ve tahliye ("o") yalnız varsa eklenir
            // (eski imzalar değişmez)
            var smoke = new List<string>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (CellAt(B, x, y).Smoke) smoke.Add($"{x}{y}");
            var opened = new List<string>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (CellAt(B, x, y).Shutter && CellAt(B, x, y).T != "wall") opened.Add($"{x}{y}");
            var doubles = new List<string>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (CellAt(B, x, y).Double) doubles.Add($"{x}{y}");
            return $"{B.Phase}|t{B.Turn}|c{B.Collateral}|rs{B.Rs}|" + (B.Carrier != 0 ? $"k{B.Carrier}|" : "") + (B.Escape && B.Carrier == 0 ? "e|" : "")
                + string.Join(",", B.Units.Select(u => $"{u.Type}{u.X}{u.Y}:{u.Hp}{(u.Dead ? "x" : "")}{(u.Out ? "o" : "")}{(u.Charges >= 0 ? "c" + u.Charges : "")}"
                    + $"{(u.Cab ? "b" : "")}{(u.Frozen ? "f" : "")}{(u.Ice > 0 ? "i" : "")}{(u.AmbushDir >= 0 ? $"a{u.AmbushDir}{u.AmbushX}{u.AmbushY}" : "")}{(u.Breath ? "n" : "")}"
                    // Aşama 8 birim ekleri yalnız varsa: sınıf, ekipman ve hakkı, sahip, yön, kalan tur, havlama, niyetsiz
                    + $"{(u.Class != null ? "C" + u.Class[0] : "")}{(u.Gear != null ? $"q{u.Gear}{u.GearLeft}" : "")}{(u.Owner >= 0 ? "w" + u.Owner : "")}{(u.Dir >= 0 ? "d" + u.Dir : "")}"
                    + $"{(u.Turns != 0 ? "u" + u.Turns : "")}{(u.Bark ? "v" : "")}{(u.Idle ? "z" : "")}"
                    // Aşama 10: sökülen cıvata yalnız varsa ("u" kalan tur olduğu için büyük harf)
                    + $"{(u.Unbolted ? "U" : "")}"
                    // Aşama 12: kenardan düşen (Katar) yalnız varsa
                    + $"{(u.Overboard ? "K" : "")}{(u.Assembled ? "M" : "")}"
                    + (u.Titles != FacilityTitle.None || u.Work != FacilityTitle.None || u.Dragged != 0 || u.DogCommands != 0
                        ? $"J{(int)u.Titles}.{(int)u.Work}.{u.Dragged}.{u.DogCommands}" : ""))) + "|" + string.Join(",", objs)
                + (B.Rubble.Count > 0 ? "|r" + string.Join(",", B.Rubble.Select(p => $"{p.X}{p.Y}")) : "") + (smoke.Count > 0 ? "|s" + string.Join(",", smoke) : "")
                // Bölge olayı yalnız varsa (eski imzalar değişmez)
                + (B.Ev != null ? "|v" + EventSignature(B) : "")
                // Tesis hazırlığı yalnız varsa; oda eki sonda kalır (eski ve aşama 1 imzaları değişmez)
                // Ek5-A3c: antenin bekleyen eksiltmesi yalnız varsa (eski imzalar değişmez)
                + (B.QuietTurns > 0 || B.StillTurns > 0 || B.WakeLess > 0 ? "|p" + B.QuietTurns + "." + B.StillTurns + (B.WakeLess > 0 ? "." + B.WakeLess : "") : "")
                // Tesis hamleleri yalnız varsa: yerdeki yük, iki kişilik işin tutuşu, kalkan kepenkler, açılan büyük sandık
                + (B.CargoX >= 0 ? $"|y{B.CargoX}{B.CargoY}" : "") + (B.HoldId != 0 ? $"|h{B.HoldId}.{B.HoldX}{B.HoldY}" : "")
                + (opened.Count > 0 ? "|k" + string.Join(",", opened) : "") + (B.CrateOpen ? "|B" : "")
                // Aşama 10: sınıf sayaçları ve çift cidar yalnız varsa
                + (B.TallyArray().Any(v => v != 0) ? "|T" + string.Join(".", B.TallyArray()) : "") + (doubles.Count > 0 ? "|D" + string.Join(",", doubles) : "")
                // Aşama 11: savunma yalnız varsa (bekleyen makineler; oda ekinden önce)
                + (B.Defense ? "|V" + DefenseSignature(B) : "")
                + FrostSignature(B)
                // Çatlak duvarlar yalnız varsa (21 Aralık 2026; eski imzalar değişmez)
                + WallHitSignature(B)
                // Tesis odası yalnız varsa (eski imzalar değişmez)
                + (B.Room != null ? "|R" + B.Room.Id : "");
        }
    }
}
