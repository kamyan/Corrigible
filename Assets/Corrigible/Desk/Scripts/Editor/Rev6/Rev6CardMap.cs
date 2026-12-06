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
    /// <item><b>KitPage</b>: kit sayfası (<see cref="RaidKitPreview.PageKits"/>, Edit modda);</item>
    /// <item><b>ModelFamily</b>: model ailesi sayfası (<see cref="Rev3ModelSheet.RenderFamily"/>, Edit modda; boş sahne açar);</item>
    /// <item><b>Missing</b>: bugün ulaşılamıyor; dizinde “henüz yok · Aşama n”;</item>
    /// <item><b>Component</b>: bileşen sayfası, doğrudan oyun karesi yok; dizinde ilgili adımlara bağlantı.</item>
    /// </list>
    /// Eşleme Docs/UI_Rev6/rapor/asama1_plan.md › Rev6 araçları §2'den.
    /// </summary>
    public static class Rev6CardMap
    {
        public enum Kind { Rev3Step, RoomPose, KitPage, ModelFamily, Missing, Component }

        public sealed class Source
        {
            public string Card;
            public Kind Kind;
            /// <summary>Rev3 adımı (Rev3Step) ya da rig pozu (RoomPose).</summary>
            public string Step, Pose;
            /// <summary>Rev3 adımının dili: "tr" ya da "en".</summary>
            public string Lang = "tr";
            public string[] Kits;
            public string Family;
            /// <summary>Durumun geleceği aşama (Missing) ya da kaynağın değişeceği aşama (0: yok).</summary>
            public int Stage;
            public string Note;
            /// <summary>Bileşen sayfasının ilgili adımları (Component).</summary>
            public string[] Links;
        }

        static Source Rev3(string card, string step, string lang = "tr", string pose = null, string note = null, int stage = 0) =>
            new Source { Card = card, Kind = Kind.Rev3Step, Step = step, Lang = lang, Pose = pose, Note = note, Stage = stage };
        static Source Room(string card, string pose, int stage, string note) => new Source { Card = card, Kind = Kind.RoomPose, Pose = pose, Stage = stage, Note = note };
        static Source Kit(string card, string note, params string[] kits) => new Source { Card = card, Kind = Kind.KitPage, Kits = kits, Note = note };
        static Source Family(string card, string family, string note) => new Source { Card = card, Kind = Kind.ModelFamily, Family = family, Note = note };
        static Source Missing(string card, int stage, string note) => new Source { Card = card, Kind = Kind.Missing, Stage = stage, Note = note };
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
            Rev3("K1-rehber", "K1r", pose: "Desk", note: "Ek 4 · E2: kartlı rehber \"counters\" adımı (2/N, BAK), fiş K1e'deki gibi"),
            Rev3("K1-EN", "K1e", "en", pose: "Desk"),
            Rev3("K23", "K3t", pose: "Map", note: "Ek 4 · E3 0b: tasarımın 13. günü (K3t; fiş solda, paftalar çizili); K3b V.001, K3a üzerine gelme, K3c kadro raporu, K2a harita pozu"),
            Rev3("K23-EN", "K3t", "en", pose: "Map"),
            Rev3("K4", "K4t", pose: "Shelf", note: "Ek 4 · E3 0b: tasarımın 13. günü (K4t; kayıplar gerçek baskında); K4j İŞ EMRİ en uzun hâl (stres), K4f–K4l, K4a boş pano"),
            Rev3("K6", "S6t", pose: "ShiftClose", note: "Ek 4 · E3 0b: fiş elde, tasarımın V.014 satır yapısı (S6t, yalnız sunum); S6 V031, S5 V001, S7 en kötü, S6r gerçek fiş (bilgi)"),
            Rev3("K8-amber", "D3", pose: "Door", note: "Rev6 3.15: DocDrawer6, tutanak çekmecede, lamba amber"),
            Rev3("K8-yesil", "D4", pose: "Door", note: "Rev6 3.15: karar tablada, lamba yeşil"),
            Rev3("K8A", "A1t", pose: "Admission", note: "Ek 4 · E3 0b: canlı ilk grup (A1t); A1 sunum, A3 damgalı, A7 damga etiketi"),
            Rev3("K8A-oku", "AR3", pose: "Admission", note: "S28 ekran kartı (kamera K8A'da); AR1 eski K8R okuması"),
            Rev3("K8R", "ER2", pose: "DocRead", note: "Ek 4 · E3 0b: 13. gün, kabul satırı seçili (ER2); ER1/ER1k kabul YZ nedenli KAPALI"),
            Rev3("K9", "K9t", pose: "Cabinet", note: "Ek 4 · E4 0b: 13. gün (K9t, K1e'nin günü), dolap açık, MENÜYE DÖN kapağı 1. tıkla kalkık; ses tercihleri E1 değerlerinde; K9a V.001, K9b"),
            Rev3("KLS", "KLSt", pose: "LastSwitch", note: "Ek 4 · E4 0b: FR3'ün gerçek komutlarıyla 7/12 (KLSt), mühürlü tık, teleks ve etiket (oyuncunun ulaşamadığı kurulum); KLS1 V.001 0/12, KLSa 12/12 amber, KLSp bekleyen ödül"),
            Rev3("OP", "O1t", note: "Ek 4 · E3 0b: iki baskın, ikincide yaralı (O1t); O1 Z10 kazanç dönüşü, O2 geri çekilme dönüşü"),
            Rev3("FIN", "FR3", note: "Ek 4 · E3 0b: uzun harekât, Mars 3/3, n = 46 (FR3); FR1 silme, FR2 dağılma"),
            // Baskın
            Rev3("R01", "Z1", note: "ilk oda; rehber notu yok"),
            Rev3("R02", "Z1", note: "yürüyüş yolu için hedef kareye üzerine gelme eklenmeli"),
            Rev3("R02-EN", "Z1", "en"),
            Rev3("R03", "Z4", note: "yetenek hedefi"),
            Rev3("R04", "Z2", note: "makine evresi"),
            Missing("R05", 4, "kayarak oda geçişi: geçiş anına görüntü eklenmeli"),
            Missing("R06", 4, "döndürülmüş oda: yeni fikstür"),
            Rev3("R07", "Z8", note: "kaçış"),
            Rev3("R08", "Z4", note: "son tur varyantı gerekir"),
            Rev3("R09", "Z10", note: "kazandı; Z11 geri çekildi"),
            Missing("R10", 4, "savunma kipi: DefendSector kuşatma fikstürü"),
            Kit("Baskin-ortamlari", "varsayılan ve bütün bölge kitleri, şebeke giriş odası", "*"),
            Family("MDL-makine", "raidpieces", "bugünkü baskın parçaları (Rev6 modelleri Aşama 4)"),
            Family("MDL-nesne", "raidcivil", "bugünkü sivil ekipman (Rev6 modelleri Aşama 4)"),
            Missing("MDL-ek3", 5, "Ek 3 modelleri"),
            // On iki yer (Ek 1, Ek 3)
            Missing("A1", 5, "yer fikstürü (bölge, kit, şart, tur) gerekir"),
            Missing("A2", 5, "yer fikstürü gerekir"),
            Missing("A3", 5, "yer fikstürü gerekir"),
            Missing("A4", 5, "yer fikstürü gerekir"),
            Missing("A5", 5, "yer fikstürü gerekir"),
            Missing("A6", 6, "EDDY yürüyen yol (Ek 2); görseli E2"),
            Missing("A7", 5, "yer fikstürü gerekir"),
            Missing("A8", 5, "yer fikstürü gerekir"),
            Missing("A9", 5, "yer fikstürü gerekir"),
            Missing("A10", 5, "yer fikstürü gerekir"),
            Missing("A10B", 5, "yer fikstürü gerekir"),
            Missing("A11", 5, "yer fikstürü gerekir"),
            Missing("A12", 5, "yer fikstürü gerekir"),
            Kit("AK1", "VERITY (weu), WAYPOINT (na); Rev6 kitleri Aşama 4/5", "weu", "na"),
            Kit("AK2", "HALCYON (oc), PARAGON (cn); Rev6 kitleri Aşama 5", "oc", "cn"),
            Kit("TK", "TESSEL (jk); Ek 3 renkleri Aşama 5", "jk"),
            // Ek 2
            Missing("E1", 6, "EDDY ara oda"),
            Missing("E2", 6, "EDDY hedef"),
            Missing("E3", 6, "EDDY kaçış"),
            Kit("E-kit", "terminal kiti (sea); E-token renkleri Aşama 6", "sea"),
            Missing("E-bant", 6, "bant işaretleri bileşen sayfası"),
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
            Component("C-kagit2", "vardiya, kapı, rehber", "S5", "A1", "K1-rehber"),
            Component("C-kisi", "kişi kartı ve durum katmanları", "F1", "K4d"),
            Component("C-plaka", "pirinç plakalar ve damgalar", "S2", "S4", "KLS"),
            Component("C-hud", "baskın HUD öğeleri", "Z5", "Z6", "Z9"),
            Component("C-isaret", "tahta işaretleri", "Z1", "Z9"),
            new Source { Card = "C-sart", Kind = Kind.Missing, Stage = 5, Note = "şart işaretleri bileşen sayfası", Links = new string[0] },
        };

        static Dictionary<string, Source> byCard;

        public static Source For(string card)
        {
            byCard ??= Table.ToDictionary(s => s.Card);
            return card != null && byCard.TryGetValue(card, out var s) ? s : null;
        }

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
                case Kind.Component: return "bileşen sayfası, doğrudan karşılığı yok";
                case Kind.Rev3Step: return "çekilmedi (kaynak: Rev3 adımı " + s.Step + " " + s.Lang.ToUpperInvariant() + ")";
                case Kind.RoomPose: return "çekilmedi (kaynak: " + s.Pose + " pozu, Edit 3B)";
                case Kind.KitPage: return "çekilmedi (kaynak: kit sayfası)";
                case Kind.ModelFamily: return "çekilmedi (kaynak: model ailesi " + s.Family + ")";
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
                case Kind.ModelFamily: return "aile: " + s.Family;
                case Kind.Component: return "bileşen → " + string.Join(", ", s.Links ?? new string[0]);
                default: return "-";
            }
        }
    }
}
