using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Corrigible.Core
{
    public sealed class RegionDef
    {
        public string Id;
        string name;
        public string Name { get => Loc.T(name); set => name = value; }
        /// <summary>
        /// Bölgeyi işgal eden YZ'nin adı (VERITY, EMBER …): oyuncunun her yüzeyde gördüğü bölge adı (<c>Simulation.RegionName</c>;
        /// Docs/TESIS-BASKINLARI-TASARIMI.md §1). Ham dizgi: iki dilde aynıdır, <c>Loc.T</c>'den geçmez (tabloda kendi karşılığıyla durur).
        /// <see cref="Name"/> ve <see cref="SourceName"/> eski coğrafi adın yerelleştirme ve uyumluluk karşılaştırmalarında kullanılır.
        /// </summary>
        public string Ai { get; internal set; }
        /// <summary>Çevrilmemiş ad (Türkçe kaynak); geçmişte başka dilde yazılmış metni tanımak için (sunum).</summary>
        public string SourceName => name;
        public double Lon, Lat;
        /// <summary>Hesaplama gücü: örnek/test tahtasının (<c>Baskin.Create</c>) yerleşim seçimine katılır.</summary>
        public int Compute;
        /// <summary>Bölgenin kimliği: tahta özelliği (<c>Baskin.RegionTraits</c>), imza düşmanı (<c>Baskin.UnitTypes</c>) ve
        /// baskın boyunca tur tur işleyen bina içi olay (<c>Baskin.RegionEvents</c>).</summary>
        public string Trait, Enemy, Event;
        /// <summary>Tesis şartı bugünkü olaydan farklıysa yeni olayın kimliği (aşama 12: na "katar", oc "yalpa"; bina şartları §B.9: cn
        /// "robotkol", sea "yuruyenyol"); öbür bölgelerde null (tesis şartı <see cref="Event"/>). Tek okuyucu <c>FacilityMaps.EventFor</c>; alt
        /// bayrağı (<see cref="FacilityRules"/>) kapalıyken <see cref="Event"/> oynanır.</summary>
        public string FacilityEvent;
        string building;
        string[] sectors = new string[3];
        /// <summary>Baskınların geçtiği bina (fiş, CRT, görev çipi): olay, özellik ve imza makinesi bu binada.</summary>
        public string Building { get => Loc.T(building); set => building = value; }
        string buildingNote;
        /// <summary>Binanın iki cümlelik notu (görev fişinde bina satırının üstüne gelince): bina ne, olay neden orada. Aşama 12 ve §B.9:
        /// na, oc, cn ve sea'nin notu iki hâle de uyar (eski olay: istasyondaki yük asansörü, platformun hortumu, kaynak kolu, döşeme ızgarası); yeni
        /// şartın notu <see cref="FacilityNote"/>.</summary>
        public string BuildingNote { get => Loc.T(buildingNote); set => buildingNote = value; }
        string facilityNote;
        /// <summary>Tesis şartı (<see cref="FacilityEvent"/>) oynanırken binanın notu (Katar, Yalpa, Robot kol, Yürüyen yol); öbür bölgelerde null.
        /// Tek okuyucu <c>Simulation.RegionNote</c> (şart bugünkü olaydan farklıysa bu, değilse <see cref="BuildingNote"/>).</summary>
        public string FacilityNote { get => facilityNote == null ? null : Loc.T(facilityNote); set => facilityNote = value; }
        /// <summary>Üç sektör binanın içine doğru üç oda: 01 ve 02 yağma, 03 sunucu (Docs/BASKIN-MEKANLARI.md).</summary>
        public string Sector(int index) => Loc.T(sectors[Math.Max(0, Math.Min(sectors.Length - 1, index))]);
        /// <summary>Çevrilmemiş sektör adı (Türkçe kaynak); geçmişte başka dilde yazılmış metni tanımak için (sunum).</summary>
        public string SourceSector(int index) => sectors[Math.Max(0, Math.Min(sectors.Length - 1, index))];
        internal void SetPlace(string buildingName, string[] sectorNames) { building = buildingName; sectors = sectorNames; }
    }

    public sealed class LinkDef
    {
        public string A, B;
    }

    public sealed class EndingDef
    {
        public string Id;
        string title, text;
        public string Title { get => Loc.T(title); set => title = value; }
        public string Text { get => Loc.T(text); set => text = value; }
    }

    /// <summary>Oyunun sabit içeriği: bölgeler, komşuluklar ve harekâtın sonu.</summary>
    public static class GameData
    {
        public static readonly RegionDef[] Regions =
        {
            // Bölgeyi tutan YZ'nin adı (oyuncunun gördüğü bölge adı; çevrilmez) ve eski coğrafi adı. Her bölgenin kendine özgü özelliği, imza düşmanı (her düşman iki bölgede), bina içi olayı ve binası; üç sektör
            // binanın içine doğru üç oda (01 ve 02 yağma, 03 sunucu); son satır binanın notu (Docs/BOLGE-OLAYLARI.md)
            // Aşama 12 (K7): na ve oc'nin bina ve kanat adları statik (bayraktan bağımsız) değişti; tesis şartının notu ayrı (facilityNote)
            // §B.9 (bina şartları ilk aşama): sea'nin bina ve kanat adları aynı kalıpla değişti (Havalimanı terminali); cn'nin adları kaldı.
            // İkinci aşama: in'in adları değişti (Gökdelen); me'nin adları kaldı (Petrol rafinerisi).
            // Üçüncü aşama: af (Bakır izabe tesisi) ve eeu (Denizaltı) adları değişti
            // Dördüncü aşama: sa (Kereste fabrikası) adları değişti; ru'nun kanatları değişti, bina adı kaldı (Kutup veri merkezi)
            // Beşinci aşama: jk (Konteyner limanı) adları değişti. Mars finali turu: me (Akaryakıt deposu, kanatlar da) ve cn (Otomobil fabrikası;
            // kanatlar kaldı) adları değişti
            R("na", Loc.N("WAYPOINT"), Loc.N("Kuzey Amerika"), -100, 40, 5, "kisa", "havan", "asansor",
                Loc.N("Sevkiyat katarı"), Loc.N("Yük vagonları"), Loc.N("Ayıklama vagonu"), Loc.N("Sunucu vagonu"),
                Loc.N("Kıtayı boydan boya geçen bir sevkiyat katarı; şimdi bir istasyona yanaşık duruyor. İstasyonun iki duraklı yük asansörü YZ'den önce kurulmuş bir zaman rölesiyle çalışır."),
                facilityEvent: "katar",
                facilityNote: Loc.N("Kıtayı boydan boya geçen bir sevkiyat katarı. Vagonların kuzey ve güney kenarı açık; dönüşte bağlantıya yakın makineler sonraki vagona atlar.")),
            R("sa", Loc.N("HEADWATER"), Loc.N("Güney Amerika"), -60, -15, 2, "takviye", "bomba", "tup",
                Loc.N("Kereste fabrikası"), Loc.N("Tomruk sahası"), Loc.N("Hızar holü"), Loc.N("Kumanda odası"),
                Loc.N("Amazon kıyısında YZ'nin işlettiği bir kereste fabrikası. Tomruk yığınları sahayı doldurmuş; oksijen ve asetilen tüpleri zincirlenmeden duvar diplerine dizilmiş, vanası kopan tüp füze gibi uçar."),
                facilityEvent: "kereste",
                facilityNote: Loc.N("Amazon kıyısında bir kereste fabrikası. Kereste yığınları siper olur: atış, alev ya da patlama değen yığın bir tur sonra yanar ve yok olur.")),
            R("weu", Loc.N("VERITY"), Loc.N("Batı Avrupa"), 5, 48, 4, "guvenli", "zdron", "bulut",
                Loc.N("Banka veri merkezi"), Loc.N("Teknik depo"), Loc.N("UPS odası"), Loc.N("Sunucu salonu"),
                Loc.N("YZ'nin ele geçirdiği bir banka veri merkezi. Tavandaki CO₂ memeleri yangın sanıp salonları beyaz bir bulutla doldurur.")),
            R("eeu", Loc.N("QUORUM"), Loc.N("Doğu Avrupa"), 27, 51, 2, "dar", "kilit", "raf",
                Loc.N("Denizaltı"), Loc.N("Torpido dairesi"), Loc.N("Akü dairesi"), Loc.N("Kumanda merkezi"),
                Loc.N("Karadeniz'de bir üsse yanaşık, YZ'nin ele geçirdiği bir denizaltı. Bölmeler su almış; raylı torpido rafları YZ'nin takvimiyle kayar."),
                facilityEvent: "bolme",
                facilityNote: Loc.N("Karadeniz'de bir üsse yanaşık bir denizaltı. Bölmeleri su basmış: ıslanan alet ve robot kısa devre yapar; suda duran eylem yapamaz, yalnız yürür.")),
            R("ru", Loc.N("BOREALIS"), Loc.N("Rusya"), 90, 60, 3, "sogutma", "kalkan", "kriyo",
                Loc.N("Kutup veri merkezi"), Loc.N("Dış hava panjuru"), Loc.N("Soğuk koridor"), Loc.N("Sunucu bunkeri"),
                Loc.N("Sibirya'da donmuş toprağa gömülü bir veri merkezi. Eksi kırk derecelik dış hava panjurlardan raf sıralarının önündeki soğuk koridora basılır; sıvı azotlu yedek soğutma hattı YZ'nin çevrimine bağlı ve takvimle boşalır."),
                facilityEvent: "koridor",
                facilityNote: Loc.N("Sibirya'da donmuş toprağa gömülü bir veri merkezi. Eksi kırk derecelik dış hava soğuk koridora basılır; eksi kırkta çelik cam gibi kırılır: soğuk koridorda duran birim aldığı darbeden 1 fazla hasar alır.")),
            R("me", Loc.N("EMBER"), Loc.N("Orta Doğu"), 45, 28, 3, "sis", "bomba", "gaz",
                Loc.N("Akaryakıt deposu"), Loc.N("Dolum sahası"), Loc.N("Varil ambarı"), Loc.N("Pompa dairesi"),
                Loc.N("YZ'nin işlettiği bir akaryakıt deposu. Gaz dedektörleri susturuldu; sızdıran bir flanştan yanıcı gaz geliyor."),
                facilityEvent: "varil",
                facilityNote: Loc.N("YZ'nin işlettiği bir akaryakıt deposu. Akaryakıt varilleri ambardan taşmış: darbe alan varil bir tur sonra patlar, dört yanındaki herkes 1 hasar alır.")),
            R("af", Loc.N("CAIRN"), Loc.N("Afrika"), 20, 5, 1, "acik", "havan", "tavan",
                Loc.N("Bakır izabe tesisi"), Loc.N("Cevher hangarı"), Loc.N("Döküm holü"), Loc.N("Kumanda kabini"),
                Loc.N("Zambiya Bakır Kuşağı'nda YZ'nin işlettiği bir bakır izabe tesisi. Erimiş bakır zemine gömülü açık oluklarda akar; yıkılan duvarlar taşıyıcıydı, tavan çatlak."),
                facilityEvent: "oluk",
                facilityNote: Loc.N("Zambiya Bakır Kuşağı'nda bir bakır izabe tesisi. Erimiş bakır ocaktan potaya açık oluklarda akar: tur sonunda olukta duran her birim 1 hasar alır.")),
            R("in", Loc.N("SOLACE"), Loc.N("Hindistan"), 78, 22, 3, "kalabalik", "kalkan", "turnike",
                Loc.N("Gökdelen"), Loc.N("Lobi"), Loc.N("Asansör holü"), Loc.N("Sunucu katı"),
                Loc.N("YZ'nin ele geçirdiği bir banka gökdeleni. Kart okuyucular kapalı; lobinin turnikeleri ve asansörler yalnız onun vardiya takvimiyle çalışıyor."),
                facilityEvent: "kabin",
                facilityNote: Loc.N("YZ'nin ele geçirdiği bir banka gökdeleni. Asansör kabini çift turların sonunda içindekini öbür durağa taşır; iniş durağı doluysa bekler.")),
            R("cn", Loc.N("PARAGON"), Loc.N("Çin"), 105, 35, 5, "zirhli", "cogalt", "kaynak",
                Loc.N("Otomobil fabrikası"), Loc.N("Parça ambarı"), Loc.N("Kaynak hattı"), Loc.N("Hat kontrol odası"),
                Loc.N("YZ'nin kendi robotlarını kaynakladığı eski bir otomobil fabrikası. Zemine cıvatalı bir kaynak kolu ağdan kopmuş, döngüsünü kimseye sormadan sürdürüyor."),
                facilityEvent: "robotkol",
                facilityNote: Loc.N("YZ'nin kendi robotlarını kaynakladığı eski bir otomobil fabrikası. Zemine cıvatalı robot kol her tur sonunda önündeki kareye vurur ve saat yönünde çeyrek döner; darbe onu döndürmez.")),
            R("jk", Loc.N("TESSEL"), Loc.N("Japonya-Kore"), 135, 37, 4, "sebeke", "kilit", "faz",
                Loc.N("Konteyner limanı"), Loc.N("İstif sahası"), Loc.N("Vinç altı"), Loc.N("Kontrol kulesi"),
                Loc.N("YZ'nin işlettiği otomatik bir konteyner limanı. Rıhtım panoları vinçlerin yükünü iki faz arasında aktarır; döşeme altındaki kablo kanalları sırayla canlanır."),
                facilityEvent: "istif",
                facilityNote: Loc.N("YZ'nin işlettiği otomatik bir konteyner limanı. Vinç çift turların sonunda işaretli konteyneri öbür işaretli yere taşır; iniş yerindeki birim 1 hasar alır ve itilir.")),
            R("sea", Loc.N("EDDY"), Loc.N("Güneydoğu Asya"), 110, 5, 2, "fabrika", "cogalt", "suzgec",
                Loc.N("Havalimanı terminali"), Loc.N("Gidiş holü"), Loc.N("Kapı iskelesi"), Loc.N("Bagaj holü"),
                Loc.N("YZ'nin bagaj ve yedek parça ağına bağladığı boş bir havalimanı terminali. Yağmur suyu döşeme ızgaralarından bodruma çekiliyor; yürüyen yollar kimseyi taşımadan akıyor."),
                facilityEvent: "yuruyenyol",
                facilityNote: Loc.N("YZ'nin bagaj ve yedek parça ağına bağladığı boş bir havalimanı terminali. Yürüyen yollar kimseyi taşımadan akmayı sürdürüyor; okun yönüne atılan adım sayılmaz.")),
            R("oc", Loc.N("HALCYON"), Loc.N("Okyanusya"), 135, -25, 2, "devriye", "zdron", "yag",
                Loc.N("Yüzer maden platformu"), Loc.N("Kumanya güvertesi"), Loc.N("Bant galerisi"), Loc.N("Makine dairesi"),
                Loc.N("Açık denizde demirli, uzaktan yönetilen ıssız bir maden platformu. Hidrolik kaldırıcının hortumu patlamak üzere."),
                facilityEvent: "yalpa",
                facilityNote: Loc.N("Açık denizde demirli bir maden platformu. Güverte dalgayla 2., 4. ve 6. turun sonunda sırayla batıya, doğuya, batıya yatar.")),
        };

        /// <summary>Mars finalinin kimliği (<see cref="Mars"/>).</summary>
        public const string MarsId = "mars";

        /// <summary>
        /// Mars finali (Docs/MARS-FINALI-TASARIMI.md): son YZ LODESTAR'ın yörünge istasyonu. <see cref="Regions"/>'ta değildir (harita,
        /// cephe, sayaçlar ve 12'lik sayımlar ona bakmaz); yalnız kimlik sözlüğünde (<see cref="Region"/>, <see cref="Find"/>) durur.
        /// Kartlı oyunda on iki bölge özgürleşip son şalter çekilince açılır; üç kanat sırayla, üçüncünün hedefi çekirdektir.
        /// </summary>
        public static readonly RegionDef Mars = R(MarsId, Loc.N("LODESTAR"), Loc.N("Mars yörüngesi"), 0, 0, 5, "takviye", "itki", "yorunge",
            Loc.N("Yörünge istasyonu"), Loc.N("Yaşam halkası"), Loc.N("Reaktör modülü"), Loc.N("Çekirdek modülü"),
            Loc.N("Mars yörüngesinde, Phobos'a kenetli eski bir araştırma istasyonu. Son YZ yaşam halkasının dönüşünü durdurdu: içeride ağırlık yok, güneş fırtınası gövdeyi döver."));

        /// <summary>Kara ve kablo bağlantıları: yeni cephe, özgür bir bölgeye komşu olmalı.</summary>
        public static readonly LinkDef[] Links =
        {
            L("na", "weu"), L("na", "sa"), L("na", "jk"),
            L("sa", "af"), L("weu", "eeu"), L("weu", "af"), L("weu", "me"),
            L("eeu", "ru"), L("eeu", "me"), L("ru", "cn"), L("me", "in"),
            L("me", "af"), L("in", "cn"), L("in", "sea"), L("cn", "jk"),
            L("cn", "sea"), L("sea", "oc"), L("jk", "oc"),
        };

        public static readonly EndingDef[] Endings =
        {
            new EndingDef { Id = "topluluk", Title = Loc.N("Son kişi"), Text = Loc.N("Sığınağın son sakini de kaybedildi. Panoda yalnız boş görev cepleri ve geri dönmeyenlerin kartları kaldı.") },
            new EndingDef { Id = "silme", Title = Loc.N("Silme"), Text = Loc.N("Çekirdek yok edildi, kopyalar temizlendi. Ama bir kez yapıldıysa, biri yine yapacak.") },
            // Mars finali: ÇEKİLME ve TAHLİYE sonu ("salter") kalktı; son şalter finali açar (Docs/MARS-FINALI-TASARIMI.md)
            new EndingDef { Id = "dagilma", Title = Loc.N("Dağılma"), Text = Loc.N("Hastaneler ve bankalar bizim baskınlarımızda karardı. Halk direnişe sırtını döndü; sığınağın kapısını artık kimse çalmıyor.") },
            new EndingDef { Id = "vuruldu", Title = Loc.N("Vuruldu"), Text = Loc.N("Kapıyı açtın ve silah patladı. Sığınak bir gecede komutansız kaldı; sabah telsizden yalnız parazit geliyordu.") },
            new EndingDef { Id = "sizma", Title = Loc.N("Sızma"), Text = Loc.N("Kapıyı bir kopyaya açtın. Sığınak 07'nin yeri artık YZ'nin haritasında; kopyalar bir sonraki kapıyı çalıyor.") },
            new EndingDef { Id = "dusus", Title = Loc.N("Sığınak düştü"), Text = Loc.N("Konum çözüldü. YZ'nin makineleri kapıya vardığında panoda hâlâ ertesi vardiyanın planı asılıydı.") },
            new EndingDef { Id = "terk", Title = Loc.N("Terk"), Text = Loc.N("Erzak bitti, insanlar birer birer kapıdan çıktı. Geride kalanlar sığınağı ayakta tutamadı.") },
        };

        static readonly Dictionary<string, RegionDef> regionById = Regions.Concat(new[] { Mars }).ToDictionary(r => r.Id);
        static readonly Dictionary<string, EndingDef> endingById = Endings.ToDictionary(e => e.Id);

        /// <summary>Bölgenin tanımı (on iki bölge ve <see cref="Mars"/>); bilinmeyen kimlikte KeyNotFoundException.</summary>
        public static RegionDef Region(string id) => regionById[id];
        /// <summary>Bölgenin tanımı ya da null (on iki bölge ve <see cref="Mars"/>).</summary>
        public static RegionDef Find(string id) => id != null && regionById.TryGetValue(id, out var d) ? d : null;
        public static EndingDef Ending(string id) => endingById[id];

        static RegionDef R(string id, string ai, string name, double lon, double lat, int compute, string trait, string enemy, string ev, string building,
            string s1, string s2, string s3, string buildingNote, string facilityEvent = null, string facilityNote = null)
        {
            var d = new RegionDef { Id = id, Ai = ai, Name = name, Lon = lon, Lat = lat, Compute = compute, Trait = trait, Enemy = enemy, Event = ev,
                BuildingNote = buildingNote, FacilityEvent = facilityEvent, FacilityNote = facilityNote };
            d.SetPlace(building, new[] { s1, s2, s3 });
            return d;
        }

        /// <summary>Sektör kimliğinin sırası ("weu_2" → 1); çözülmezse −1.</summary>
        public static int SectorIndex(string sectorId)
        {
            int cut = sectorId?.LastIndexOf('_') ?? -1;
            return cut > 0 && int.TryParse(sectorId.Substring(cut + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 1 ? n - 1 : -1;
        }
        static LinkDef L(string a, string b) => new LinkDef { A = a, B = b };
    }
}
