using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 kart dizini (<see cref="Rev6Paths.CardIndexPath"/>, 84 kart) → bugün ulaşılan oyun durumu. Her kartın tek kaydı vardır:
    /// <list type="bullet">
    /// <item><b>Rev3Step</b>: Revizyon 3 · A10 yakalama setinin adımı (<see cref="Rev3CaptureSet"/>; kare adı <c>A10_&lt;adım&gt;_&lt;TR|EN&gt;</c>);
    /// Rev6/Kareler'in “rev3” oturumu var olan kareyi kopyalar, canlı kare <see cref="Rev6Captures.CaptureNow"/> ile alınır;</item>
    /// <item><b>RoomPose</b>: sığınak rig pozu, Edit modda 3B (Overlay'siz; <see cref="SiginakCapture"/>);</item>
    /// <item><b>KitPage</b>: kit sayfası, Edit modda: Ek 5'in kit sayfaları (AK1, AK2, TK, EK) <see cref="Rev6Ek5KitPages"/>'ın kurucusundan
    /// (Ek5-H3c), Baskin-ortamlari <see cref="Rev6Ek4KitDesignPage"/>'ten, öbürleri <see cref="RaidKitPreview.PageKits"/>'ten (geliştirici aracı);</item>
    /// <item><b>Missing</b>: bugün ulaşılamıyor; dizinde “henüz yok · Aşama n”;</item>
    /// <item><b>Component</b>: bileşen sayfası, doğrudan oyun karesi yok; dizinde ilgili adımlara bağlantı;</item>
    /// <item><b>Place</b> (Ek5-G8b): yer kartı, Edit modda Baskin sahnesinde <see cref="Rev6Ek4RaidScenes.Apply"/> ile (kartın kamerası; Play zinciri
    /// çekmez). <see cref="Source.Alias"/> doluysa kart başka bir yer kartının takma adıdır (A6 → E2: aynı durum, aynı hedef kare).</item>
    /// <item><b>Removed</b>: kartın gösterdiği özellik oyundan kaldırıldı (K1-rehber: öğretici, 22 Aralık 2026); çekilmez, eksik sayılmaz; dizinde “kaldırıldı”.</item>
    /// </list>
    /// Eşleme Docs/UI_Rev6/rapor/asama1_plan.md › Rev6 araçları §2'den. Ek5-A8b: baskın kartları (R01–R10, R02-EN) Ek 5'in tek odasıyla,
    /// kareleri Ek 5'in klasörüne (<see cref="Source.Ek5"/>, <see cref="FramesDirOf"/>).
    /// </summary>
    public static class Rev6CardMap
    {
        public enum Kind { Rev3Step, RoomPose, KitPage, Missing, Component, Place, Removed }

        public sealed class Source
        {
            public string Card;
            public Kind Kind;
            /// <summary>Rev3 adımı (Rev3Step) ya da rig pozu (RoomPose).</summary>
            public string Step, Pose;
            /// <summary>Rev3 adımının dili: "tr" ya da "en".</summary>
            public string Lang = "tr";
            public string[] Kits;
            /// <summary>Durumun geleceği aşama (Missing) ya da kaynağın değişeceği aşama (0: yok).</summary>
            public int Stage;
            public string Note;
            /// <summary>Bileşen sayfasının ilgili adımları (Component).</summary>
            public string[] Links;
            /// <summary>Ek5-A8b: kartın karesi Ek 5'in klasörüne (<see cref="Rev6Paths.Ek5FramesDir"/>) gider; false ise Ek 4'ünkine
            /// (<see cref="Rev6Paths.Ek4FramesDir"/>). <see cref="FramesDirOf"/>.</summary>
            public bool Ek5;
            /// <summary>Ek5-G8b: yer kartının takma adı olduğu kart (A6 → E2; PROMPT_rev6_ek5 §7 "E2 (= A6)"); null: kendi kartı.</summary>
            public string Alias;
            /// <summary>Ek5-H3c: kartın Rev6 kart dizinindeki (<see cref="Rev6Paths.CardIndexPath"/>) adı, <see cref="Card"/>'tan farklıysa
            /// (EK ← "E-kit": kart Ek 5'in paketindeki adıyla, <c>hedef/EK.png</c>, <c>capalar/EK.json</c>); null: aynı ad. <see cref="For"/>
            /// iki adı da bulur.</summary>
            public string IndexCard;
        }

        static Source Rev3(string card, string step, string lang = "tr", string pose = null, string note = null, int stage = 0) =>
            new Source { Card = card, Kind = Kind.Rev3Step, Step = step, Lang = lang, Pose = pose, Note = note, Stage = stage };
        /// <summary>Ek5-A8b: Ek 5'in baskın kartı (R01–R10, R02-EN): Rev3 adımı aynı (S01–S10), kare Ek 5'in klasörüne.</summary>
        static Source Ek5Raid(string card, string step, string lang = "tr", string note = null) =>
            new Source { Card = card, Kind = Kind.Rev3Step, Step = step, Lang = lang, Note = note, Ek5 = true };
        static Source Room(string card, string pose, int stage, string note) => new Source { Card = card, Kind = Kind.RoomPose, Pose = pose, Stage = stage, Note = note };
        static Source Kit(string card, string note, params string[] kits) => new Source { Card = card, Kind = Kind.KitPage, Kits = kits, Note = note };
        /// <summary>Ek5-H3c: Ek 5'in kit sayfası (<see cref="Rev6Ek5KitPages.Cards"/>); <paramref name="indexCard"/> dizindeki adı farklıysa.</summary>
        static Source Ek5Kit(string card, string note, string indexCard, params string[] kits) =>
            new Source { Card = card, Kind = Kind.KitPage, Kits = kits, Note = note, IndexCard = indexCard };
        static Source Missing(string card, int stage, string note) => new Source { Card = card, Kind = Kind.Missing, Stage = stage, Note = note };
        /// <summary>Oyundan kaldırılan özelliğin kartı: çekilmez, eksik sayılmaz, dizinde “kaldırıldı”.</summary>
        static Source Removed(string card, string note) => new Source { Card = card, Kind = Kind.Removed, Note = note };
        /// <summary>Ek5-G8b: yer kartı (<see cref="Rev6Ek4RaidScenes.PlaceIds"/>); kare Ek 5'in klasörüne.</summary>
        static Source Place(string card, string note, string alias = null) => new Source { Card = card, Kind = Kind.Place, Note = note, Alias = alias, Ek5 = true };
        static Source Component(string card, string note, params string[] links) => new Source { Card = card, Kind = Kind.Component, Links = links, Note = note };

        /// <summary>Bütün kartların kaynağı (kart dizininin sırasıyla).</summary>
        public static readonly Source[] Table =
        {
            // Menü
            Rev3("M0", "M0b", note: "kartlı; M0a kayıt yok (kepenk inik)"),
            Rev3("M0-EN", "M0b", "en"),
            Rev3("M1", "M1"),
            Rev3("M2", "M2", note: "M2c: kurulu yeni harekât"),
            Rev3("MS", "MS", note: "kilit dili kalkık, üç satırlı etiket"),
            Rev3("M3", "M3", note: "kapısız dizi: M3 damga, M3b lambalar, M3c kararma; 4. kare DeskGame K1"),
            // Oda
            Rev3("K1", "K1e", pose: "Desk", note: "Ek 4 · E2: fikstür 14. gün, daktiloda devir fişi (yalnız sunum); K1a V.001, K1b, K1c, K1d varyant"),
            Removed("K1-rehber", "öğretici 22 Aralık 2026'da kaldırıldı (geliştiricinin kararı); oyunda karşılığı yok"),
            Rev3("K1-EN", "K1e", "en", pose: "Desk"),
            Rev3("K23", "K3t", pose: "Map", note: "Ek 4 · E3 0b: tasarımın 13. günü (K3t; fiş solda, paftalar çizili); K3b V.001, K3a üzerine gelme, K3c kadro raporu, K2a harita pozu"),
            Rev3("K23-EN", "K3t", "en", pose: "Map"),
            Rev3("K4", "K4t", pose: "Shelf", note: "Ek 4 · E3 0b: tasarımın 13. günü (K4t; Ek5-F0: kayıpsız harekât, gerçek komutlarla); K4j İŞ EMRİ en uzun hâl (stres), K4f–K4l, K4a boş pano"),
            Rev3("K6", "S6t", pose: "ShiftClose", note: "Ek 4 · E3 0b: fiş elde, tasarımın V.014 satır yapısı (S6t, yalnız sunum); S6 V031, S5 V001, S7 en kötü, S6r gerçek fiş (bilgi)"),
            Rev3("K8-amber", "D3", pose: "Door", note: "Rev6 3.15; belge çekmecesi paketi (25 Aralık 2026): tutanak çekmecede, cam amber"),
            Rev3("K8-yesil", "D4", pose: "Door", note: "Rev6 3.15; belge çekmecesi paketi: karar tablada, oklar yeşil"),
            Rev3("K8A", "A1t", pose: "Admission", note: "Ek 4 · E3 0b: canlı ilk grup (A1t); A1 sunum, A3 damgalı, A7 damga etiketi"),
            Rev3("K8A-oku", "AR3", pose: "Admission", note: "S28 ekran kartı (kamera K8A'da); AR1 eski K8R okuması"),
            Rev3("K8R", "ER2", pose: "DocRead", note: "Ek 4 · E3 0b: 13. gün, kabul satırı seçili (ER2); ER1/ER1k kabul YZ nedenli KAPALI"),
            Rev3("K9", "K9t", pose: "Cabinet", note: "Ek 4 · E4 0b: 13. gün (K9t, K1e'nin günü), dolap açık, MENÜYE DÖN kapağı 1. tıkla kalkık; ses tercihleri E1 değerlerinde; K9a V.001, K9b"),
            Rev3("KLS", "KLSt", pose: "LastSwitch", note: "Ek 4 · E4 0b: FR3'ün gerçek komutlarıyla 7/12 (KLSt), mühürlü tık, teleks ve etiket (oyuncunun ulaşamadığı kurulum); KLS1 V.001 0/12, KLSa 12/12 amber, KLSp bekleyen ödül"),
            Rev3("OP", "O1t", note: "Ek 4 · E3 0b: iki baskın, ikincide yaralı (O1t); O1 Z10 kazanç dönüşü, O2 geri çekilme dönüşü"),
            Rev3("FIN", "FR3", note: "Ek 4 · E3 0b: uzun harekât, Mars 3/3, n = 46 (FR3); FR1 silme, FR2 dağılma"),
            // Baskın (Ek 4 · E5 adım B1: senaryo adımları S01–S10, Rev6Ek4RaidScenes; Z1, Z2, Z4, Z8, Z10 Rev3 adımı olarak yerinde).
            // Ek5-A8b: tek oda (Ek 5 states7.js :63–118, PROMPT_rev6_ek5 §3.9); adımlar aynı, kareler Ek 5'in klasörüne (Rev6Paths.Ek5FramesDir)
            Ek5Raid("R01", "S01", note: "tek oda, tur 1/8, robotun (F4) üstünde; tasarımdaki rehber notu oyunda yok (öğretici 22 Aralık 2026'da kaldırıldı)"),
            Ek5Raid("R02", "S02", note: "köpek C8, Agnes seçili, F5 üstünde (yol E7 → E6 → E5 → F5)"),
            Ek5Raid("R02-EN", "S02", "en"),
            Ek5Raid("R03", "S03", note: "Walter'ın EMP'si kurulu, robotun (F4) üstünde, robotun niyeti iptal; Agnes ve Quinn oynadı"),
            Ek5Raid("R04", "S04", note: "makine evresi (EMRİ İLET), saha günlüğü açık, dron #2 Walter'ı vuruyor (hasar −1)"),
            Ek5Raid("R05", "S05", note: "tur 3, telsiz istasyonu G7'nin üstünde; Alt basılı (bütün sıra kutuları; Ek5-D1a)"),
            Ek5Raid("R06", "S06", note: "kasa açık ve boş, kaçış (kapı ÇIKIŞ), Walter seçili ve yüklü, 4 MAKİNE UYANDI; tasarımdaki İLK KEZ notu oyunda yok (22 Aralık 2026'da kaldırıldı)"),
            Ek5Raid("R07", "S07", note: "kaçış, Walter seçili ve yüklü, E6 üstünde (yol E5 → E6); Agnes ve Quinn oynadı"),
            Ek5Raid("R08", "S08", note: "tur 8, Walter ve Agnes kapı karesinde (Ek5-V42), Quinn seçili, emrin onayı"),
            Ek5Raid("R09", "S09", note: "kapıdaki ekip çıkar (Ek5-S7 c), sonuç kartı (RAPORA GEÇ tıklanmaz)"),
            Ek5Raid("R10", "S10", note: "HEADWATER savunması (DefendSector), tek oda (Ek5-S8 a), robot H4'ün (GELDİ) üstünde"),
            Kit("Baskin-ortamlari", "varsayılan ve bütün bölge kitleri, şebeke giriş odası", "*"),
            Missing("MDL-makine", 4, "eski modeller Ek 4 · E6'da silindi; bugünkü parçalar yer ve kit kartlarında"),
            Missing("MDL-nesne", 4, "eski modeller Ek 4 · E6'da silindi; bugünkü parçalar yer ve kit kartlarında"),
            Missing("MDL-ek3", 5, "Ek 3 modelleri"),
            // On iki yer (Ek 1, Ek 3). Ek5-G8a/G8b: yer fikstürü ve yükleyici (Rev6Ek4RaidScenes, astates8.js); A6 E2'nin takma adı
            Place("A1", "TESSEL (jk) · VİNÇ, tur 4; F3 (konteynerin altındaki Walter) üstünde"),
            Place("A2", "HEADWATER (sa) · KERESTE, tur 5; E5 üstünde"),
            Place("A3", "CAIRN (af) · DÖKÜM OLUĞU, tur 3; D5 (robot) üstünde"),
            Place("A4", "EMBER (me) · VARİL, tur 6; G4 üstünde"),
            Place("A5", "SOLACE (in) · ASANSÖR, tur 4; B8 (kabin, kalkan dronu) üstünde"),
            Place("A6", "EDDY yürüyen yol: E2'nin takma adı (PROMPT_rev6_ek5 §7 \"E2 (= A6)\")", alias: "E2"),
            Place("A7", "QUORUM (eeu) · SU, tur 5; D5 (kilitli Walter) üstünde"),
            Place("A8", "BOREALIS (ru) · SOĞUK KORİDOR, tur 6; D4 (Quinn) üstünde"),
            Place("A9", "VERITY (weu) · BULUT, tur 4; G7 (zırhlı dron) üstünde"),
            Place("A10", "WAYPOINT (na) · AÇIK KENAR, tur 3; F1 (Tampon) üstünde"),
            Place("A10B", "WAYPOINT (na) · AÇIK KENAR, tur 6, kaçış; F2 (Tampon) üstünde"),
            Place("A11", "HALCYON (oc) · YALPA, tur 4; F6 (Çapa robotu) üstünde"),
            Place("A12", "PARAGON (cn) · ROBOT KOL, tur 5; D5 üstünde"),
            Ek5Kit("AK1", "VERITY (weu), WAYPOINT (na); Ek 5'in kit sayfası (Rev6Ek5KitPages, Ek5-H3a)", null, "weu", "na"),
            Ek5Kit("AK2", "HALCYON (oc), PARAGON (cn); Ek 5'in kit sayfası (Rev6Ek5KitPages, Ek5-H3b)", null, "oc", "cn"),
            Ek5Kit("TK", "TESSEL (jk); Ek 5'in kit sayfası (Rev6Ek5KitPages, Ek5-H3b)", null, "jk"),
            // Ek 2
            Place("E1", "EDDY (sea) · YÜRÜYEN YOL, tur 2; F2 üstünde (yürüme önizlemesi H1b)"),
            Place("E2", "EDDY (sea) · YÜRÜYEN YOL, tur 4; D6 (Çoğaltıcı) üstünde"),
            Place("E3", "EDDY (sea) · YÜRÜYEN YOL, tur 6, kaçış; D8 (çıkış) üstünde"),
            Ek5Kit("EK", "terminal kiti EDDY (sea); dizinde E-kit, Ek 5'in paketinde EK (Rev6Ek5KitPages, Ek5-H3c)", "E-kit", "sea"),
            Missing("E-bant", 6, "Ek 5'te hedef yok (Ek5-S66)"),
            // Son şalter ve Mars
            Missing("S-durum", 7, "son şalter durum sayfası"),
            Room("S1-muhurlu", "LastSwitch", 7, "poz var; mühürlü plaka Aşama 7'de"),
            Missing("S2-acik", 7, "son şalter açık"),
            Missing("S-1212", 7, "12/12 anı"),
            Missing("S3-emir", 7, "bağlantı emri"),
            Missing("S-damga", 7, "damga anı"),
            Missing("S4-damga-sonrasi", 7, "damgadan sonra"),
            Missing("S-harita", 7, "Mars görev fişi"),
            Missing("S5-final", 7, "final sürerken"),
            Missing("S-ifsa", 7, "final İFŞA şeridi"),
            Missing("A13C", 7, "Mars yaşam halkası"),
            Missing("A13B", 7, "Mars reaktör modülü"),
            Missing("A13", 7, "Mars ağırlıksızlık"),
            Missing("MK", 7, "Mars kiti"),
            Missing("MK-kanatlar", 7, "üç kanat ve çekirdek"),
            Rev3("S6-son-rapor", "FR3", note: "Ek 4 · E3 0b: FR3 (Mars zaferi); FR1 silme, FR2 dağılma", stage: 7),
            Missing("S6-tonlar", 7, "son raporun üç tonu"),
            Missing("S-model", 7, "son şalter 3B modeli"),
            Missing("S-once-sonra", 7, "son şalter önce / sonra"),
            // Bileşen sayfaları
            Component("C-kagit1", "harita ve raporlar", "K3b", "K3c", "O1"),
            Component("C-kagit2", "vardiya, kapı, rehber", "S5", "A1"),
            Component("C-kisi", "kişi kartı ve durum katmanları", "F1", "K4d"),
            Component("C-plaka", "pirinç plakalar ve damgalar", "S2", "S4", "KLS"),
            Component("C-hud", "baskın HUD öğeleri", "Z5", "Z6", "Z9"),
            Component("C-isaret", "tahta işaretleri", "Z1", "Z9"),
            new Source { Card = "C-sart", Kind = Kind.Missing, Stage = 5, Note = "şart işaretleri bileşen sayfası", Links = new string[0] },
        };

        static Dictionary<string, Source> byCard;

        /// <summary>Kartın kaydı: Ek 5'in paketindeki adıyla ya da Rev6 kart dizinindeki adıyla (<see cref="Source.IndexCard"/>; Ek5-H3c,
        /// "E-kit" → EK); yoksa null.</summary>
        public static Source For(string card)
        {
            if (byCard == null)
            {
                var map = Table.ToDictionary(s => s.Card);
                foreach (var s in Table.Where(s => s.IndexCard != null)) map.Add(s.IndexCard, s);
                byCard = map;
            }
            return card != null && byCard.TryGetValue(card, out var found) ? found : null;
        }

        /// <summary>Ek5-H3c: kaydın Rev6 kart dizinindeki adı (<see cref="Source.IndexCard"/> ya da <see cref="Source.Card"/>).</summary>
        public static string IndexCardOf(Source s) => s.IndexCard ?? s.Card;

        /// <summary>
        /// Ek5-A8b: kartın karesinin varsayılan klasörü (çekimde çıkış klasörü verilmezse): Ek 5'in kartları (<see cref="Source.Ek5"/>,
        /// R01–R10 ve R02-EN) <see cref="Rev6Paths.Ek5FramesDir"/>'e, öbürleri (eşlemesizler dahil) <see cref="Rev6Paths.Ek4FramesDir"/>'e.
        /// Ek 4'ün baskın kareleri (uygulama_ek4/unity/R0n.png) üzerine yazılmaz.
        /// </summary>
        public static string FramesDirOf(string card) => For(card)?.Ek5 == true ? Rev6Paths.Ek5FramesDir : Rev6Paths.Ek4FramesDir;

        /// <summary>Kart dizininin bir kartı.</summary>
        public sealed class Card
        {
            public string Id, Title;
            /// <summary>Hedef görseller, paket köküne göre (“kareler/oda/K1.jpg”).</summary>
            public string[] Images;
        }

        /// <summary>kart_dizini.json metni → kartlar (kart, baslik, gorsel[]).</summary>
        public static List<Card> ParseCards(string json) =>
            JArray.Parse(json).OfType<JObject>().Select(o => new Card
            {
                Id = (string)o["kart"],
                Title = (string)o["baslik"] ?? "",
                Images = (o["gorsel"] as JArray)?.Select(t => (string)t).Where(s => !string.IsNullOrEmpty(s)).ToArray() ?? new string[0],
            }).Where(c => !string.IsNullOrEmpty(c.Id)).ToList();

        public static List<Card> LoadCards(string path = null) => ParseCards(File.ReadAllText(path ?? Rev6Paths.CardIndexPath));

        /// <summary>
        /// Kartın uygulama görüntüsünün taban adı (uzantısız), hedef görsel başına: tek görselli kartta kartın adı (“K1”, “M0-EN”),
        /// çok görselli kartta hedefin taban adı (“MDL-makine_1”, “TK_1”).
        /// </summary>
        public static string[] AppNames(Card card) =>
            card.Images.Length <= 1 ? new[] { card.Id } : card.Images.Select(Path.GetFileNameWithoutExtension).ToArray();

        /// <summary>Rev3 adımının A10 karesinin taban adı (“A10_K1a_TR”).</summary>
        public static string Rev3ShotBase(string step, string lang) => "A10_" + step + "_" + ((lang ?? "tr").ToLowerInvariant() == "en" ? "EN" : "TR");

        /// <summary>Durum metni (dizinin “durum” sütunu, görüntü yokken).</summary>
        public static string PendingText(Source s)
        {
            if (s == null) return "eşleme yok";
            switch (s.Kind)
            {
                case Kind.Missing: return "henüz yok · Aşama " + s.Stage;
                case Kind.Removed: return "kaldırıldı";
                case Kind.Component: return "bileşen sayfası, doğrudan karşılığı yok";
                case Kind.Place: return s.Alias != null ? "takma ad: " + s.Alias + "'nin karesi" : "çekilmedi (kaynak: yer kartı, Edit)";
                case Kind.Rev3Step: return "çekilmedi (kaynak: Rev3 adımı " + s.Step + " " + s.Lang.ToUpperInvariant() + ")";
                case Kind.RoomPose: return "çekilmedi (kaynak: " + s.Pose + " pozu, Edit 3B)";
                case Kind.KitPage: return "çekilmedi (kaynak: kit sayfası)";
                default: return "çekilmedi";
            }
        }

        /// <summary>Kaynağın kısa adı (dizinin “kaynak adım” sütunu).</summary>
        public static string SourceText(Source s)
        {
            if (s == null) return "";
            switch (s.Kind)
            {
                case Kind.Rev3Step: return s.Step + " (" + s.Lang.ToUpperInvariant() + ")" + (s.Pose != null ? " · " + s.Pose : "");
                case Kind.RoomPose: return s.Pose + " pozu";
                case Kind.KitPage: return "kit: " + string.Join(", ", s.Kits);
                case Kind.Component: return "bileşen → " + string.Join(", ", s.Links ?? new string[0]);
                case Kind.Place: return s.Alias != null ? s.Card + " → " + s.Alias : "yer kartı (Rev6Ek4RaidScenes)";
                default: return "-";
            }
        }
    }
}
