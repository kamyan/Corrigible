using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Tesis odalarının üreticisi (Docs/TESIS-BASKINLARI-TASARIMI.md): harekâtın 36 odası (sürüm 16, Ek 5: 12 bölge × 3 kanat × tek
    /// saldırı odası; oda tipi hedef odası, dizin <see cref="AttackIndex"/>). Oda, <see cref="RaidMaps.Generate(string, Rng)"/>'in
    /// çıktısının giydirilmesidir (<see cref="Dress"/>): robotlar kalkar, batı girişi 2 kareye iner. Plan tahtası, bölge özelliği, kepenk, menfez ve şart <see cref="Baskin.BuildRoom"/>'dadır.
    /// Kendi akışlarını kullanır (harekât tohumundan <see cref="Rng.Mix"/> ile): <c>S.Rng</c>'den tüketmez, kayda yazılmaz.
    /// Türün bütün denemeleri tükenirse yedek türlere geçilir.
    /// Sürüm 16: hedef odasında kanadın hazırlık donanımı da durur (Ek5-S9 (a); <see cref="Dress"/>; pano / anten / vana eşit, Ek5-S69);
    /// ağır kepenk ve menfez çifti hedefin erişimine göre (Ek5-S71 (b); <see cref="Baskin.BuildRoom"/>).
    /// <para>Satır sözlüğü (taslak ve <see cref="FacilityRoom.Rows"/>): '.' zemin, '#' duvar, '~' kablo, 'E' batı girişi, 'o' menfez ucu, '=' ağır kepenk, 'C' hedef dolap, 'P' sigorta panosu, 'R' çağrı anteni, 'V' soğutma vanası, 'S' sivil,
    /// 'K' soğutma ünitesi, 'U' kopya dolabı. Robot harfi yoktur.</para>
    /// Üretim değişirse (RaidMaps kurucuları, giydirme, tuzlar, şart kurulumu) <see cref="GeneratorVersion"/> artar.
    /// </summary>
    public static class FacilityMaps
    {
        /// <summary>Tesis planının ve tesis kurallarının sürümü (kayıttaki iz "f" + sürüm). 2 (aşama 6): plan büyük sandığın nişini
        /// taşır; oda raporu ve baskın sonucu düşen kişiyi (gövde, çıkarılma) taşır ve sonucu değiştirir. 3 (aşama 8): ekipman, sunucu
        /// ödülü (server_reward; bekleyen ödülde baskın emri reddedilir) ve tesis kipinde üretim kuralları (açılan tarifler, erzak bedeli,
        /// emir açıkken eksik kit); plan üretimi aynı (Digest değişmedi). 4 (aşama 10): önlem defteri (oda raporunda sayaç kuyruğu ve sökük
        /// makine parçası, baskın sonunda sayım ve öğrenme, önlemli tahtalar, cevap tarifinin sayfası ve taslak emrin iptali); plan üretimi
        /// aynı (Digest değişmedi, kaplama oda üretimine girmez). 5 (aşama 11): kalıcı tahta (izler, YZ onarımı, izli tahtalar ve plan),
        /// eşikte bekleyen karşı saldırı (kuşatma; siege_defend, siege_yield), üç odalı savunma ve yeniden alınan bölgenin fonu ve güveninin
        /// bir kez verilmesi; plan üretimi aynı (Digest değişmedi). 6 (aşama 12): na ve oc tesis şartı Katar ve Yalpa (iki alt bayrakla;
        /// ikisi kapalıyken plan aşama 11'inki), Katar'da ileri geçit doğu sütununda; oda raporu kenardan düşen kişiyi ("k"), takibi ve AYIR'ı,
        /// baskın sonucu kenardan düşenleri taşır. 7: imza makineleri. 8: kişisel işler ve kazanılan unvanlar. 9: sahadaki sızmacı.
        /// 10: ileri geçit her tesiste doğu sütununda, A ve H'nin batı girişi kanadın önceki odasının ileri geçidiyle aynı satırlarda
        /// (geçit ile giriş simetrik); giriş ya da ara odada süre dolarken kapıdakiler geçer, kapıya varamayan geri çekilir ("w");
        /// ikmal kasasını her uzman açar. 11 (bina şartları ilk aşama, KAPI-BELGELERI §B.9): cn Robot kol ("robotkol"; kola darbe dönüşü
        /// değiştirmez; oda geometrisi aynı) ve sea Yürüyen yol ("yuruyenyol"; okun yönüne atılan adım sayılmaz; ara odada bir, hedefte iki
        /// bant), iki alt bayrakla (<see cref="FacilityRules"/>); EDDY'nin bina ve kanat adları (Havalimanı terminali). 12 (§B.9 ikinci
        /// aşama): in Asansör ("kabin"; durak yük asansörünün, yolculuksuz) ve me Varil ("varil"; üç varil), iki alt bayrakla; SOLACE'ın adları
        /// (Gökdelen). 13 (üçüncü aşama): af Döküm oluğu ("oluk") ve eeu Su basmış bölme ("bolme"), iki alt bayrakla; CAIRN ve QUORUM'un
        /// adları (Bakır izabe tesisi, Denizaltı). 14 (dördüncü aşama): sa Kereste ("kereste"; ara odada 3, hedefte 4 yığın) ve ru Soğuk
        /// koridor ("koridor"; ara odada bir, hedefte iki şerit), iki alt bayrakla; HEADWATER'ın adları (Kereste fabrikası) ve BOREALIS'in
        /// kanat adları. 15 (beşinci aşama): jk İstif ("istif"; konteyner Shelf bayraklı duvar, iki iniş yeri, çift turlarda taşıma), tek
        /// alt bayrakla; TESSEL'in adları (Konteyner limanı). 16 (Ek 5): kanat başına tek oda, saldırı odası (hedef odası, dizin 3; giriş
        /// ve ara oda üretilmez, geri izleme kalktı); kapı kuzey kenarında D8/E8 ((3,0)(4,0), oda kuzeye dönük: Turn 3; Yalpa dahil), Katar'da
        /// doğuda H5/H4 ((7,3)(7,4), Turn 2); hazırlık donanımı hedef odasında; tema adları kanat başına bir. Sürüm 16 yayımlanmadan
        /// (Ek5-A1c): donanım pano / anten / vana'dan eşit çekilir (<see cref="Devices"/>, Ek5-S69; çekim sayısı aynı) ve saldırı odasında
        /// bir ağır kepenk ve bir menfez çifti (Ek5-S71 (b)).</summary>
        public const int GeneratorVersion = 16;
        /// <summary>
        /// Sürüm 16 (Ek 5): saldırı odasının (kanadın tek odası) dizini: hedef odası (<see cref="RoomType.Target"/>). Kimlik
        /// <c>RoomId(sektör, 3)</c>, oda tohumu ve taslağın dizini bugünkü hedef odasınınki (<see cref="TryKind"/>).
        /// </summary>
        public const int AttackIndex = (int)RoomType.Target;
        /// <summary>Sürüm 16: saldırı odasının kanonik girişinin üst satırı (ham girişin üç karesi 3–5, giydirme 5'i kapatır: kanonik
        /// (0,3)(0,4)). Kuzeye dönük odada (<see cref="AttackTurn"/> 3) gerçek kareler (4,0)(3,0) = E8/D8; Katar'da (2) (7,4)(7,3) = H4/H5.</summary>
        const int AttackEntryTop = 3;
        /// <summary>Sürüm 15'in ileri geçidinin girişe en çok yürüyüş uzaklığı; bugün yalnız <see cref="GateClosedMaxSteps"/> ile farkı
        /// okunur (bölme kepenginin payı).</summary>
        public const int GateMaxSteps = 8;
        /// <summary>
        /// Bölme kepenginin payı (geliştirici onayladı, 2026-11-18; Ek5-S71 (b), Ek5-V63): hedefin en yakın erişimi kepenk açıkken en çok
        /// türün yol sınırı (<see cref="RaidMaps.PathRange"/>'in üst ucu), kapalıyken <see cref="GateMaxSteps"/>'tan farkı kadar fazlası.
        /// </summary>
        public const int GateClosedMaxSteps = GateMaxSteps + 2;
        /// <summary>Kepenk açılınca hedefin en yakın erişimine yolun en az kısalması.</summary>
        public const int ShutterSaving = 2;
        /// <summary>Menfezin iki ucu arasındaki en az yürüyüş uzaklığı.</summary>
        public const int VentMinWalk = 5;
        /// <summary>Tür başına yerleşim denemesi.</summary>
        public const int AttemptsPerKind = 120;
        /// <summary>Planda en az bakım robotu ve dron yeri (başlangıç makineleri yer bulsun).</summary>
        public const int MinMaintSpots = 1, MinDroneSpots = 3;

        const int N = Baskin.N;

        // Akışların tuzları (ASCII etiketleri): kök "TESI", ad "NAM", kanat "WI", kanat seçimi "KIND", oda "ROO", yerleşim "L",
        // serpiştirme "T", yapı "S"
        const uint SaltRoot = 0x54455349u, SaltNames = 0x4E414D00u, SaltWing = 0x57490000u, SaltWingPick = 0x4B494E44u,
            SaltRoom = 0x524F4F00u, SaltLayout = 0x4C000000u, SaltTraits = 0x54000000u, SaltStructure = 0x53000000u;

        /// <summary>
        /// Kanadın hazırlık donanımı (sürüm 16, Ek5-S69): saldırı odasının donanımı bu üçünden kanat başına tek çekimle, eşit olasılıkla
        /// (her biri 1/3) gelir. Çekim sürüm 10–15'in giriş ve ara oda çiftleri dizisinin (<c>DeviceTriples</c>; Ek5-A1c'de kalktı)
        /// çekiminin yerinde ve tek sayıdır: kanat akışının öbür çekimleri (tür sırası) değişmez.
        /// </summary>
        public static readonly string[] Devices = { "pano", "anten", "vana" };

        /// <summary>Kareye oturan şart parçaları (makine ve kadro bu karelerde başlamaz).</summary>
        static readonly HashSet<string> PhysicalKinds = new HashSet<string> { "meme", "raf", "sizinti", "catlak", "durak", "kol", "suzgec", "tup", "hortum", "varil", "su", "kereste", "konteyner", "vinc_yeri" };

        public static bool IsPhysicalPart(string kind) => kind != null && PhysicalKinds.Contains(kind);

        // ---------- Kimlik ----------
        /// <summary>Oda kimliği: "{sektör}.{sıra}" ("weu_2.1"); nokta yüzünden sektör kimliği gibi çözülmez.</summary>
        public static string RoomId(string sectorId, int index) => sectorId + "." + index.ToString(CultureInfo.InvariantCulture);

        /// <summary>Oda kimliğini son noktadan böler; sıra 1..3 değilse false.</summary>
        public static bool ParseRoomId(string id, out string sectorId, out int index)
        {
            sectorId = null; index = 0;
            int cut = id?.LastIndexOf('.') ?? -1;
            if (cut <= 0 || !int.TryParse(id.Substring(cut + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1 || n > 3) return false;
            sectorId = id.Substring(0, cut); index = n;
            return true;
        }

        /// <summary>32 bit FNV-1a (UTF-16 kod birimleri): bölge akışının tuzu ve testlerin özeti (string.GetHashCode değil).</summary>
        internal static uint Fnv1a32(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char ch in s) { h ^= ch; h *= 16777619u; }
                return h;
            }
        }

        internal static uint Root(uint campaignSeed) => Rng.Mix(campaignSeed, SaltRoot);

        // ---------- Önbellek ----------
        static readonly object cacheLock = new object();
        static FacilityPlan cached;

        /// <summary>
        /// Harekâtın planı: son istenen planı önbellekte tutulur (bölgeler istendikçe üretilir). Anahtar tohum ve tesis şartlarının alt
        /// bayraklarıdır (<see cref="FacilityRules"/>; <see cref="EventFor"/>): hepsi kapalıyken plan aşama 11'inkidir. Varsayılan
        /// (<see cref="FacilityRules.All"/>) yeni şartlardır.
        /// </summary>
        public static FacilityPlan For(uint campaignSeed) => For(campaignSeed, FacilityRules.All);

        /// <inheritdoc cref="For(uint)"/>
        public static FacilityPlan For(uint campaignSeed, FacilityRules rules)
        {
            lock (cacheLock)
            {
                if (cached == null || cached.Seed != campaignSeed || !cached.Rules.Equals(rules))
                    cached = new FacilityPlan(campaignSeed, rules);
                return cached;
            }
        }

        /// <summary>
        /// Bölgenin tesis şartı (tek okuyucu: plan, baskın emri ve sunum): <see cref="RegionDef.FacilityEvent"/> varsa ve
        /// <paramref name="rules"/>'ta açıksa o (aşama 12: "katar", "yalpa"; §B.9: "robotkol", "yuruyenyol" … beşinci: "istif"); öbür hâllerde
        /// <see cref="RegionDef.Event"/>. Saf.
        /// </summary>
        public static string EventFor(RegionDef def, FacilityRules rules)
        {
            if (def == null) return null;
            return def.FacilityEvent != null && rules.Allows(def.FacilityEvent) ? def.FacilityEvent : def.Event;
        }

        /// <summary>Yalnız testler: önbelleği boşaltır.</summary>
        internal static void ClearCache() { lock (cacheLock) cached = null; }

        /// <summary>Yalnız ölçüm: her reddedilen denemede (oda, tür, ret kodu) çağrılır.</summary>
        internal static Action<string, string, string> RejectHook;

        /// <summary>Sürüm 16: saldırı odasının dönüşü (<see cref="FacilityRoom.Turn"/>): kapı kuzeyde (3); Katar'da doğuda (2), açık kenar
        /// kuzey ve güneyde kalır.</summary>
        static int AttackTurn(string ev) => ev == "katar" ? 2 : 3;

        // ---------- Bölge ve kanat ----------
        sealed class WingPick
        {
            public RegionDef Def;
            public int Wing;
            public uint Seed;
            public string SectorId;
            public string[] Order;
            public string H, G, A, Device;
        }

        static WingPick PickWing(uint region, RegionDef def, int w)
        {
            uint wing = Rng.Mix(region, SaltWing + (uint)w);
            var pick = new Rng(Rng.Mix(wing, SaltWingPick));
            var order = RaidMaps.Kinds.ToArray();
            for (int i = order.Length - 1; i > 0; i--) { int j = (int)Math.Floor(pick.Next() * (i + 1)); (order[i], order[j]) = (order[j], order[i]); }
            // Sürüm 16 (Ek5-S69): tek çekim, üç donanımdan biri (eski çift dizisinin çekimiyle aynı yerde ve sayıda)
            string device = Devices[(int)Math.Floor(pick.Next() * Devices.Length)];
            string h = order[0];
            string g = order.First(k => k != h && k != RaidMaps.Hostage);
            string a = order.First(k => k != h && k != g && k != RaidMaps.Hostage);
            return new WingPick
            {
                Def = def, Wing = w, Seed = wing, SectorId = def.Id + "_" + w.ToString(CultureInfo.InvariantCulture), Order = order,
                H = h, G = g, A = a, Device = device,
            };
        }

        // Sürüm 16 (Ek 5): kanat başına bir oda, tema adı bugünkü hedef odasınınki
        static readonly string[] trainRooms = { Loc.N("Ön ikmal vagonu"), Loc.N("Arka ikmal vagonu"), Loc.N("Kumanda vagonu") };

        static readonly string[] platformRooms = { Loc.N("İskele ambarı"), Loc.N("Güverte ambarı"), Loc.N("Platform kumanda odası") };

        // Mars finali: yörünge istasyonunun üç odası (kanat başına bir; Yaşam halkası, Reaktör modülü, Çekirdek modülü)
        static readonly string[] orbitRooms = { Loc.N("Kumanya bölmesi"), Loc.N("Reaktör denetimi"), Loc.N("Çekirdek odası") };

        /// <summary>Bölgenin 3 odası (kanat sırasıyla; sürüm 16'da kanat başına saldırı odası) ve adları. Bölgenin akışı yalnız kampanya
        /// tohumuna ve bölge kimliğine bağlı.</summary>
        /// <remarks>Aşama 12: şart <see cref="EventFor"/>'dan (<paramref name="rules"/>). Robot kol odası
        /// bugünkü kaynak kolu odasıyla aynı üretilir (kurulum aynı; yalnız olay kimliği farklı); yürüyen yol odasında bantlar şart
        /// kurulumunda (<c>Baskin.SetupBelts</c>) yerleşir.</remarks>
        internal static List<FacilityRoom> GenerateRegion(uint root, RegionDef def, FacilityRules rules)
        {
            uint region = Rng.Mix(root, Fnv1a32(def.Id));
            string ev = EventFor(def, rules);
            var rooms = new List<FacilityRoom>();
            for (int w = 1; w <= 3; w++)
            {
                var wp = PickWing(region, def, w);
                // Sürüm 16 (Ek 5): kanadın tek odası saldırı odasıdır (hedef odası, dizin 3; oda tohumu ve kimlik bugünkü hedefinki).
                // Oda kanonik düzende (giriş batıda, üst satır 3) üretilir ve kapı kuzeye (Katar'da doğuya) gelecek biçimde döndürülür
                // (FacilityRoom.Turn). Önceki oda yok: geri izleme kalktı, oda üretilemezse istisna
                int turn = AttackTurn(ev);
                var whys = new Dictionary<string, int>();
                var room = GenerateRoom(wp, ev, whys, turn);
                if (room == null)
                    throw new InvalidOperationException("Tesis odası üretilemedi: " + RoomId(wp.SectorId, AttackIndex) + " (dönüş "
                        + turn.ToString(CultureInfo.InvariantCulture) + "; "
                        + string.Join(",", whys.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + ":" + kv.Value.ToString(CultureInfo.InvariantCulture))) + ")");
                rooms.Add(room);
            }
            var themedNames = ev == "katar" ? trainRooms : ev == "yalpa" ? platformRooms : def.Id == GameData.MarsId ? orbitRooms : null;
            if (themedNames != null)
            {
                for (int i = 0; i < rooms.Count; i++) rooms[i].NameKey = themedNames[i];
                return rooms;
            }
            // Adlar: her türün beş adı bölgenin kendi karışımıyla; oda adı gerçek türden gelir, bölgede tekrar etmez
            var names = new Dictionary<string, string[]>();
            for (int k = 0; k < RaidMaps.Kinds.Length; k++)
            {
                var list = RaidMaps.Names[RaidMaps.Kinds[k]].ToArray();
                var r = new Rng(Rng.Mix(region, SaltNames + (uint)k));
                for (int i = list.Length - 1; i > 0; i--) { int j = (int)Math.Floor(r.Next() * (i + 1)); (list[i], list[j]) = (list[j], list[i]); }
                names[RaidMaps.Kinds[k]] = list;
            }
            var used = RaidMaps.Kinds.ToDictionary(k => k, k => 0);
            foreach (var room in rooms)
            {
                var list = names[room.MapKind];
                room.NameKey = list[used[room.MapKind]++ % list.Length];
            }
            return rooms;
        }

        /// <summary>Odanın şartı: bölgenin tesis şartı (<paramref name="ev"/>, <see cref="EventFor"/>; olay tablosunda varsa).</summary>
        static string RoomEvent(string ev) =>
            string.IsNullOrEmpty(ev) || !Baskin.RegionEvents.ContainsKey(ev) ? null : ev;

        /// <summary>Atanan tür, sonra yedek türler (kanadın sırasıyla); her türde <see cref="AttemptsPerKind"/> deneme (deneme tohumu türler
        /// boyunca süren sayaçtan gelir). Tükenirse null (<paramref name="whys"/> ret kodlarını sayar).</summary>
        static FacilityRoom GenerateRoom(WingPick wp, string ev, Dictionary<string, int> whys, int turn)
        {
            var kinds = new List<string> { wp.H };
            kinds.AddRange(wp.Order.Where(k => k != wp.H && k != wp.G && k != wp.A));
            int a = 0;
            foreach (var kind in kinds)
            {
                var fr = TryKind(wp, kind, RoomEvent(ev), ref a, whys, turn);
                if (fr != null) return fr;
            }
            return null;
        }

        /// <summary>Bir türün <see cref="AttemptsPerKind"/> denemesi; <paramref name="a"/> türler boyunca süren deneme sayacı (her denemenin tohumu).</summary>
        static FacilityRoom TryKind(WingPick wp, string kind, string ev, ref int a, Dictionary<string, int> whys, int turn)
        {
            uint room = Rng.Mix(wp.Seed, SaltRoom + (uint)AttackIndex);
            string id = RoomId(wp.SectorId, AttackIndex);
            // Sürüm 16 (Ek5-S9 (a), Ek5-S69): hedef odasında kanadın donanımı ("pano", "anten" ya da "vana")
            string device = wp.Device;
            for (int n = 0; n < AttemptsPerKind; n++, a++)
            {
                var r = new Rng(Rng.Mix(room, SaltLayout + (uint)a));
                var inner = new HashSet<(int x, int y)>();
                string why;
                var raw = RaidMaps.Generate(kind, r, inner, AttackEntryTop);
                if (raw == null) { Reject(whys, id, kind, "uretim"); continue; }
                var g = Dress(raw, device, inner, r, out why);
                if (g == null) { Reject(whys, id, kind, why); continue; }
                why = CheckDraft(g, kind);
                if (why != null) { Reject(whys, id, kind, why); continue; }
                // Sürüm 10: denetlenen kanonik taslak kapının kenarına göre döndürülür; oda döndürülmüş kareler üstünde kurulur
                if (turn != 0)
                {
                    var rg = new char[N, N];
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++) { var q = FacilityRoom.FromCanon(turn, new Baskin.Pt(x, y)); rg[q.Y, q.X] = g[y, x]; }
                    g = rg;
                    inner = new HashSet<(int x, int y)>(inner.Select(t => { var q = FacilityRoom.FromCanon(turn, new Baskin.Pt(t.x, t.y)); return (q.X, q.Y); }));
                }
                var draft = new Baskin.RoomDraft
                {
                    Id = id, Region = wp.Def.Id, SectorId = wp.SectorId, Wing = wp.Wing, Index = AttackIndex, MapKind = kind,
                    Device = device, Event = ev, Mission = wp.Wing <= 2 ? "loot" : "server", Traits = new List<string> { wp.Def.Trait },
                    Rows = Rows(g), Inner = new HashSet<int>(inner.Select(t => t.y * N + t.x)), Turn = turn,
                };
                var fr = Baskin.BuildRoom(draft, unchecked((int)Rng.Mix(room, SaltTraits + (uint)a)), new Rng(Rng.Mix(room, SaltStructure + (uint)a)), out why);
                if (fr == null) { Reject(whys, id, kind, why); continue; }
                fr.Attempt = a;
                fr.KindFallback = kind != wp.H;
                return fr;
            }
            return null;
        }

        static void Reject(Dictionary<string, int> whys, string id, string kind, string why)
        {
            why = why ?? "?";
            if (whys != null) whys[why] = (whys.TryGetValue(why, out int n) ? n : 0) + 1;
            RejectHook?.Invoke(id, kind, why);
        }

        static string[] Rows(char[,] g) => Enumerable.Range(0, N).Select(y => new string(Enumerable.Range(0, N).Select(x => g[y, x]).ToArray())).ToArray();

        // ---------- Giydirme ----------
        static char DeviceLetter(string device) => device == "pano" ? 'P' : device == "anten" ? 'R' : device == "vana" ? 'V' : '?';
        static bool IsDeviceLetter(char ch) => ch == 'P' || ch == 'R' || ch == 'V';
        static bool In(int x, int y) => x >= 0 && y >= 0 && x < N && y < N;
        static int Man((int x, int y) a, (int x, int y) b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
        static bool Edge((int x, int y) t) => t.x == 0 || t.x == N - 1 || t.y == 0 || t.y == N - 1;

        static List<(int x, int y)> All(char[,] g, Func<char, bool> pick)
        {
            var o = new List<(int x, int y)>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (pick(g[y, x])) o.Add((x, y));
            return o;
        }

        /// <summary>Harf düzeyinde girişten yürüyüş uzaklığı (yürünür: '.', '~', 'E'; ulaşılamayan −1).</summary>
        static int[,] LetterSteps(char[,] g)
        {
            var dist = new int[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) dist[y, x] = -1;
            var q = new Queue<(int x, int y)>();
            foreach (var e in All(g, ch => ch == 'E')) { dist[e.y, e.x] = 0; q.Enqueue(e); }
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    int nx = x + d[0], ny = y + d[1];
                    if (!In(nx, ny) || dist[ny, nx] >= 0 || !Walk(g[ny, nx])) continue;
                    dist[ny, nx] = dist[y, x] + 1; q.Enqueue((nx, ny));
                }
            }
            return dist;
        }

        static bool Walk(char ch) => ch == '.' || ch == '~' || ch == 'E';

        /// <summary>
        /// Harita türünün geçerli satırlarını saldırı odasına giydirir (bütün çekimler <paramref name="r"/>'den, sırayla): robotlar kalkar,
        /// batı girişinin bir ucu kapanır (iki kare <see cref="AttackEntryTop"/> satırından; ham girişin üç karesi bunu kapsamıyorsa
        /// "ayna"), siviller 3'e iner (önce kenardakiler), donanım yerleşir (<see cref="PlaceTargetDevice"/>; 1 çekim; yer yoksa
        /// "donanim"). Olmazsa null ve <paramref name="why"/>.
        /// </summary>
        internal static char[,] Dress(string[] raw, string device, HashSet<(int x, int y)> inner, Rng r, out string why)
        {
            why = null;
            var g = new char[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) g[y, x] = raw[y][x];
            // 1) Robotlar
            foreach (var t in All(g, ch => ch == 'd' || ch == 'm')) g[t.y, t.x] = '.';
            // 2) Batı girişi: iki bitişik kare (çekim yapılır, sonucu okunmaz: giriş hep AttackEntryTop'tan)
            int ey = All(g, ch => ch == 'E').Min(t => t.y);
            r.Next();
            if (ey == AttackEntryTop) g[ey + 2, 0] = '.';
            else if (ey + 1 == AttackEntryTop) g[ey, 0] = '.';
            else { why = "ayna"; return null; }
            // 3) Siviller: 3 (fazlası önce kenardan; rehinede ortadaki üçü kalır)
            for (var civ = All(g, ch => ch == 'S'); civ.Count > 3; civ = All(g, ch => ch == 'S'))
            {
                var pool = civ.Where(Edge).ToList();
                if (pool.Count == 0) pool = civ;
                var k = pool[(int)Math.Floor(r.Next() * pool.Count)];
                g[k.y, k.x] = '.';
            }
            // 4) Sürüm 16: odanın donanımı
            if (!PlaceTargetDevice(g, device, inner, r)) { why = "donanim"; return null; }
            return g;
        }

        /// <summary>
        /// Sürüm 16 (Ek5-S9 (a)): hedef odasında donanımın karesi (kanonik düzende, 1 çekim): boş zemin ('.'; kablo, giriş ve nesne
        /// değil), girişin önünden uzak (x ≥ 2: RaidMaps'in giriş önü kuralı), kasa odasının dışında, hedef dolabın 3×3'ünün dışında;
        /// girişe bağlı bir komşusu olur ve kimsenin tek yolunu kesmez (konunca girişe
        /// bağlı her kare bağlı kalır). Adaylar y, x sırasıyla; aday yoksa false (çekim yapılmaz). Tek geçilebilir komşusu odanın planında
        /// ayrılır (<see cref="FacilityRoom.DeviceAccess"/>, <c>Baskin.BuildRoom</c>).
        /// </summary>
        static bool PlaceTargetDevice(char[,] g, string device, HashSet<(int x, int y)> inner, Rng r)
        {
            var c = All(g, ch => ch == 'C').FirstOrDefault();
            var before = LetterSteps(g);
            var cands = new List<(int x, int y)>();
            for (int y = 0; y < N; y++)
                for (int x = 2; x < N; x++)
                {
                    if (g[y, x] != '.' || (inner != null && inner.Contains((x, y))) || Math.Max(Math.Abs(x - c.x), Math.Abs(y - c.y)) < 2) continue;
                    if (before[y, x] < 0) continue;
                    g[y, x] = DeviceLetter(device);
                    var after = LetterSteps(g);
                    g[y, x] = '.';
                    bool keeps = true;
                    for (int yy = 0; yy < N && keeps; yy++)
                        for (int xx = 0; xx < N && keeps; xx++)
                            if ((xx != x || yy != y) && before[yy, xx] >= 0 && after[yy, xx] < 0) keeps = false;
                    if (!keeps) continue;
                    if (!Baskin.Dirs.Any(d => In(x + d[0], y + d[1]) && after[y + d[1], x + d[0]] >= 0)) continue;
                    cands.Add((x, y));
                }
            if (cands.Count == 0) return false;
            var pick = cands[(int)Math.Floor(r.Next() * cands.Count)];
            g[pick.y, pick.x] = DeviceLetter(device);
            return true;
        }

        /// <summary>
        /// Giydirilmiş taslağın harf düzeyinde denetimi: giriş ("giris"), sayılar ("sayi"), hedef dolabın girişe bağlı komşuları
        /// ("odak"), türün yol aralığı ("yol"), kapalı cep ("cep"), kopya dolabının ("dolap") ve donanımın ("donanim") girişe bağlı
        /// komşusu. Geçerse null.
        /// </summary>
        internal static string CheckDraft(char[,] g, string kind)
        {
            int Count(char c) { int n = 0; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (g[y, x] == c) n++; return n; }
            var es = Enumerable.Range(0, N).Where(y => g[y, 0] == 'E').ToList();
            if (es.Count != 2 || Count('E') != 2 || es[1] - es[0] != 1) return "giris";
            if (Count('C') != 1 || Count('P') + Count('R') + Count('V') != 1) return "sayi";
            if (Count('S') != 3 || Count('K') != 2 || Count('U') != 2) return "sayi";
            if (Count('d') + Count('m') + Count('Y') != 0) return "sayi";
            if (Count('#') < 5 || Count('#') > 13 || Count('~') < 2 || Count('~') > 8) return "sayi";
            var dist = LetterSteps(g);
            var focus = All(g, ch => ch == 'C').First();
            var near = Baskin.Dirs.Select(d => (x: focus.x + d[0], y: focus.y + d[1])).Where(t => In(t.x, t.y) && dist[t.y, t.x] >= 0).ToList();
            if (near.Count < 2) return "odak";
            if (!Baskin.Dirs.Any(d => In(focus.x + d[0], focus.y + d[1]) && g[focus.y + d[1], focus.x + d[0]] == '#')) return "odak";
            int p = near.Min(t => dist[t.y, t.x]);
            var (min, max) = RaidMaps.PathRange(kind);
            if (p < min || p > max) return "yol";
            int pockets = 0;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (Walk(g[y, x]) && dist[y, x] < 0) pockets++;
            if (pockets > 2) return "cep";
            foreach (var u in All(g, ch => ch == 'U'))
                if (!Baskin.Dirs.Any(d => In(u.x + d[0], u.y + d[1]) && dist[u.y + d[1], u.x + d[0]] >= 0)) return "dolap";
            foreach (var dv in All(g, IsDeviceLetter))
                if (!Baskin.Dirs.Any(d => In(dv.x + d[0], dv.y + d[1]) && dist[dv.y + d[1], dv.x + d[0]] >= 0)) return "donanim";
            return null;
        }

        /// <summary>Tesis odalarının kayıttaki üretici izi (<see cref="GameRecord.facility"/>): saha kuralıyla
        /// (<see cref="Balance.infiltratorFieldEnabled"/>) f16, saha kapalıyken f8s16 (sürüm 10–16'da ikisi de değişti). Tesis kapalı ('') yok; boş iz yükleme süzgecinden geçmez
        /// (<c>b == null</c> yalnız savunma amaçlı ''). İçerik özeti değil sürümdür (<see cref="Digest"/> 36 odayı üretir; her yüklemede ödenmez).</summary>
        /// <remarks>Rehberli harekâtta (<see cref="Balance.guidedCampaign"/>) öğretici odanın sürümü eklenir ("f16t1", <see cref="TutorialRoom.Fingerprint"/>):
        /// oda değişince eski rehberli kayıt yüklenmez; rehbersiz ve eski kayıtların izi aynı kalır.</remarks>
        public static string FingerprintFor(Balance b) =>
            b == null ? "" : (b.infiltratorFieldEnabled ? "f" + GeneratorVersion.ToString(CultureInfo.InvariantCulture) : "f8s" + GeneratorVersion.ToString(CultureInfo.InvariantCulture))
                + (b.guidedCampaign == 1 ? TutorialRoom.Fingerprint : "");

        // ---------- Oda değerleri ----------
        /// <summary>Odanın baskın değerleri (dengeden) ve oda tohumu.</summary>
        public static RoomSetup Setup(Balance b, FacilityRoom r, int seed) => new RoomSetup
        {
            Seed = seed,
            Machines = b.facilityTargetMachines,
            DeviceHp = r.Device == "pano" ? b.facilityPanelHp : r.Device == "anten" ? b.facilityAntennaHp : r.Device == "vana" ? b.facilityValveHp : 0,
            Moves = MoveRules.From(b),
        };

        // ---------- Test kancaları ve özet ----------
        /// <summary>Planın bütün hâllerini yeniden sınar (şartsız, kademe 1–2, kademe 3, rafın öbür konumu); geçerse null.</summary>
        internal static string Recheck(FacilityRoom r) => Baskin.RecheckRoom(r);

        /// <summary>Odanın dökümü (kimlik, tür, ad, donanım, şart, satırlar, parçalar); dile bağlı değil.</summary>
        public static string Dump(FacilityRoom r) => FormattableString.Invariant($"{r.Id}|{r.MapKind}|{r.NameKey}|{r.Device}|{r.Event}|")
            + string.Join("/", r.Rows) + "|"
            + string.Join(",", r.Parts.Select(p => FormattableString.Invariant($"{p.Kind}{p.At.X}{p.At.Y}{(p.To is Baskin.Pt t ? ">" + t.X.ToString(CultureInfo.InvariantCulture) + t.Y.ToString(CultureInfo.InvariantCulture) : "")}d{p.Dir}t{p.MinTier}")));

        /// <summary>Planın özeti: 36 odanın dökümünün FNV-1a'sı (Golden_Seed79 testi; Mars'ın odaları girmez).</summary>
        public static uint Digest(FacilityPlan plan) => Fnv1a32(string.Join("\n", plan.Rooms.Select(Dump)));
    }
}
