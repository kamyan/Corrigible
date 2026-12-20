using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Ek5-S155 (a): kuralın karesinin inceleme kartı tasarımın biçiminde (astates8.js <c>INS(…, { rule: true })</c>): başlık "&lt;KURAL&gt; · &lt;kare&gt;",
    /// CAN satırı yok, iki kısa satır (ilki parlak, ikincisi soluk; <see cref="RaidInspectCardView"/> satır sırasından boyar). Kural bu tur o
    /// karede işliyorsa satırlar tasarımın kart cümlelerinden kalıptır: VİNÇ :72, KERESTE :83, DÖKÜM OLUĞU :93, VARİL :103, ASANSÖR :113,
    /// SU :123, SOĞUK KORİDOR :134, AÇIK KENAR :156, ROBOT KOL :189. İçindeki sayı, yön, kare, durak ve ad Core'un verisinden
    /// (<see cref="Baskin.Hazards"/>'ın işaret ve hatları, olay evresinin fitilleri, önizlemenin düşme efekti, makinelerin niyeti; sayı ve
    /// adın Türkçe eki <see cref="Accusative"/> ve <see cref="Dative"/>'te, İngilizcede ek yok; Ek5-G8b düzeltmesi, Ek5-V378: vinç, döküm oluğu ve
    /// robot kolun hasarı karedeki birimin Core uyarısından, soğuk koridorunki kopyadaki makine evresinden); kalıbın koşulu tutmayan ikinci
    /// satırı lejanttır. Kalıbı olmayan kuralda ve kuralın işlemediği turda birinci satır Core'un bugünkü metni (veri kaynağının verdiği,
    /// karedeki işaretin, kenarın ya da nesnenin satırı), ikinci satır kuralın lejantı (<see cref="Legend"/>: bina planının şart cümlesi; uzunsa
    /// kart sarar, kararlı fark Ek5-V375). Makinelerin kartı (Ek5-S117) burada değil. Saf; sunum okur, Core değişmez.
    /// </summary>
    public static class RaidRuleCardText
    {
        /// <summary>Varilin kural cümlesindeki sayı ("dört yanındaki herkes −1"): kuralın sözü, birime özgü tahmin değil (Core'un olay hasarı tavanı
        /// 1; Core'un açıklaması ve satırları "1 hasar" yazar, <c>RaidDataSource.HazardRow</c>). Ek5-G8b düzeltmesi (Ek5-V378): vinç, döküm oluğu ve robot
        /// kol bunu kullanmaz; sayıları karedeki birimin Core uyarısından (<see cref="Baskin.HazardView.Warnings"/>: zırh, buz ve olay hasarı tavanı
        /// dahil).</summary>
        public const int EventDamage = 1;

        /// <summary>Soğuk koridorun darbe artışı (Core <c>Baskin.Hurt</c>: koridorda duran aldığı darbeden 1 fazla; Core'un uyarısı "DARBE +1"). Ek5-G8b
        /// düzeltmesi: ikinci satırın darbesi Core'dan (<see cref="RaidInspectText.ColdHit"/>), makinenin kendi sayısı o darbeden bu fazla çıkınca.</summary>
        public const int ColdBonus = 1;

        /// <summary>Kuralın adı (tasarımın kart başlığı; kural stilinin anahtarıyla, <c>RaidRuleStyle.RuleKeyForEvent</c>).
        /// Tasarımda kartı olmayan kurallarda (bant, yalpa, fırtına, bulut) kuralın tahta etiketinin adı.</summary>
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["vinc"] = Loc.N("VİNÇ"), ["kabin"] = Loc.N("ASANSÖR"), ["bant"] = Loc.N("YÜRÜYEN YOL"), ["yalpa"] = Loc.N("YALPA"),
            ["katar"] = Loc.N("AÇIK KENAR"), ["yangin"] = Loc.N("KERESTE"), ["dokum"] = Loc.N("DÖKÜM OLUĞU"), ["varil"] = Loc.N("VARİL"),
            ["kaynak"] = Loc.N("ROBOT KOL"), ["firtina"] = Loc.N("FIRTINA"), ["su"] = Loc.N("SU"), ["soguk"] = Loc.N("SOĞUK KORİDOR"),
            ["bulut"] = Loc.N("BULUT"),
        };

        /// <summary>Kuralın adı (çevrilmiş); bilinmeyen anahtarda null.</summary>
        public static string Name(string key) => key != null && Names.TryGetValue(key, out var n) ? Loc.T(n) : null;

        /// <summary>Kartın başlığı: "VİNÇ · F3" (kare harf + rakam, odanın kare adı).</summary>
        public static string Title(string key, string cell) => Loc.F("{0} · {1}", Name(key), cell);

        /// <summary>
        /// Kuralın lejantı (kalıbın koşulu tutmayan ikinci satır ve kuralın işlemediği turun ikinci satırı): bina planının şart cümlesi
        /// (<see cref="FacilityConditionText"/>; paftanın ve karenin hover satırı). Robot kolun plan cümlesi yoktu (Ek5-G8b'de eklendi), bulutunki
        /// bulut karesinin satırı. Yalpa'da takvim boşsa null.
        /// </summary>
        public static string Legend(string key, Baskin.BState B, Balance rules) => key switch
        {
            "vinc" => FacilityConditionText.PlanStack,
            "kabin" => FacilityConditionText.PlanCabin,
            "bant" => FacilityConditionText.PlanWalkway,
            "yalpa" => FacilityConditionText.PlanTilt(B?.MaxTurns ?? 0),
            "katar" => FacilityConditionText.PlanOpenEdge(rules),
            "yangin" => FacilityConditionText.PlanLumber,
            "dokum" => FacilityConditionText.PlanTrough,
            "varil" => FacilityConditionText.PlanBarrel,
            "kaynak" => Loc.T("Robot kol: her tur sonunda önündeki kareye vurur, sonra çeyrek döner"),
            "firtina" => FacilityConditionText.PlanOrbit,
            "su" => FacilityConditionText.PlanFlood,
            "soguk" => FacilityConditionText.PlanColdAisle,
            "bulut" => Loc.T("Söndürme bulutu: buraya ve buradan nişan alınmaz"),
            _ => null,
        };

        /// <summary>Önizlemede karedeki birim kenardan düşüyor mu (Core'un <c>fall</c> efekti bu karede; Katar). Tasarımın A10'unda kuralın
        /// kartı önizleme kuruluyken de bu düşmeyi yazar.</summary>
        public static bool Falls(Baskin.PreviewResult preview, int x, int y) =>
            preview?.Fx != null && preview.Fx.Any(f => f.K == "fall" && f.X == x && f.Y == y);

        /// <summary>Ek5-S154 (d): kural bu tur bu karede işliyor mu (<see cref="Acting"/> kalıp veriyor mu). Birim ya da makinenin durduğu kural
        /// karesinde kart yalnız bu doğruysa kuralın kartıdır; değilse birimin ya da makinenin kartı (veri kaynağı seçer).</summary>
        public static bool Acts(Baskin.BState B, Baskin.HazardView hv, Baskin.PreviewResult preview, string key, int x, int y,
            System.Func<int, int, string> cell, Balance rules) =>
            Acting(B, hv, preview, key, x, y, cell, rules).Now != null;

        /// <summary>
        /// Kural kartı: başlık, iki satır (CAN yok: Max 0). <paramref name="current"/>: Core'un bugünkü metni (veri kaynağı verir; yoksa lejant
        /// birinci satır olur). <paramref name="cell"/>: odanın kare adı (x, y). Şerit ve başlığın rengini çağıran yazar.
        /// </summary>
        public static RaidInspectorModel Card(Baskin.BState B, Baskin.HazardView hv, Baskin.PreviewResult preview, string key, int x, int y,
            System.Func<int, int, string> cell, Balance rules, RaidCardRow current)
        {
            var rows = new List<RaidCardRow>();
            var (now, next) = Acting(B, hv, preview, key, x, y, cell, rules);
            string legend = Legend(key, B, rules);
            if (now != null)
            {
                rows.Add(new RaidCardRow { Icon = "ic_bolt_s", Text = now });
                string second = next ?? legend;
                if (!string.IsNullOrEmpty(second)) rows.Add(new RaidCardRow { Icon = "ic_eye_s", Text = second });
            }
            else
            {
                if (current != null) rows.Add(current);
                // Core'un metni lejantın kendisiyse (bant, oluk, su karesinin satırı) tek satır kalır
                if (!string.IsNullOrEmpty(legend) && (current == null || current.Text != legend)) rows.Add(new RaidCardRow { Icon = "ic_eye_s", Text = legend });
            }
            return new RaidInspectorModel { Title = Title(key, cell(x, y)), Tone = RaidInspectTone.Plain, Rows = rows.ToArray() };
        }

        /// <summary>Yön dizini (Core <see cref="Baskin.Dirs"/>: 0 kuzey, 1 doğu, 2 güney, 3 batı); birim vektör değilse −1.</summary>
        static int Dir(int dx, int dy)
        {
            for (int d = 0; d < 4; d++) if (Baskin.Dirs[d][0] == dx && Baskin.Dirs[d][1] == dy) return d;
            return -1;
        }

        /// <summary>
        /// Kural bu tur bu karede işliyorsa kalıbın iki satırı (ikincisi koşulu tutmazsa null: lejant); işlemiyorsa (null, null). Koşullar
        /// Core'un verisinden: vinç iniş yeri <c>crane_land</c> (itme hattı <c>shove</c>), kereste ve varilin fitili bu turda, oluk ve suda
        /// duran birim, soğuk koridorda duran birim, kalkan kabin Core'un "KABİN 1" etiketiyle (varış durağı A / B), kenardan düşme
        /// önizlemenin <c>fall</c> efektinden, robot kolun kaidesi kaynak işaretiyle (<c>weld</c>, sonraki <c>weld_next</c>).
        /// </summary>
        static (string Now, string Next) Acting(Baskin.BState B, Baskin.HazardView hv, Baskin.PreviewResult preview, string key, int x, int y, System.Func<int, int, string> cell,
            Balance rules)
        {
            if (B == null) return (null, null);
            var c = Baskin.CellAt(B, x, y);
            var u = Baskin.UnitAt(B, x, y);
            var o = c.O;
            // Core'un evre sonu adımı: oyuncunun evresinde ve son turdan önce (Baskin.Hazards'ın "step"i)
            bool step = B.Phase == "player" && B.Turn < B.MaxTurns;
            bool Due() => B.Ev != null && B.Ev.Fuses.Any(f => f.X == x && f.Y == y && f.Due == B.Turn);
            Baskin.HazardMark Mark(string kind) => hv?.Marks.FirstOrDefault(m => m.Kind == kind && m.X == x && m.Y == y);
            // Ek5-G8b düzeltmesi (Ek5-V378): birimin bu evre sonundaki uyarısı (Core: olay adımının kopyadaki farkı; Damage zırh, buz ve olay hasarı
            // tavanından sonra). Uyarısı olmayan birim bu adımda hasar almaz
            Baskin.HazardWarn Warn(Baskin.Unit v) => v == null ? null : hv?.Warnings.FirstOrDefault(w => w.Unit == v.Id);
            switch (key)
            {
                case "vinc":
                {
                    if (Mark("crane_land") == null) return (null, null);
                    var shove = hv.Lines.FirstOrDefault(l => l.Kind == "shove" && l.X == x && l.Y == y);
                    // Altındakinin hasarı Core'un uyarısından; hasar almıyorsa (zırh ya da buz karşılar), itilmiyorsa ya da düşüyorsa ikinci satır
                    // Core'un uyarısı ("VİNÇ: buz ya da zırh karşılar"); uyarı yoksa lejant
                    var w = Warn(u);
                    string next = w == null ? null : w.Damage <= 0 || w.Down || shove == null || shove.Hit ? w.Text : Dir(shove.X2 - x, shove.Y2 - y) switch
                    {
                        0 => Loc.F("altındaki −{0}, kuzeye itilir", w.Damage),
                        1 => Loc.F("altındaki −{0}, doğuya itilir", w.Damage),
                        2 => Loc.F("altındaki −{0}, güneye itilir", w.Damage),
                        3 => Loc.F("altındaki −{0}, batıya itilir", w.Damage),
                        _ => w.Text,
                    };
                    return (Loc.T("konteyner bu tur sonunda iner"), next);
                }
                case "yangin":
                {
                    if (o?.K != "kereste" || !step || !Due()) return (null, null);
                    var cover = Baskin.Dirs.Select(d => Baskin.UnitAt(B, x + d[0], y + d[1])).FirstOrDefault(v => v != null && Baskin.IsSpecialist(v) && Baskin.OnBoard(v));
                    return (Loc.T("bu tur sonunda yanar, yok olur"), cover == null ? null : Loc.F("arkasındaki {0} açıkta kalır", Who(cover)));
                }
                case "dokum":
                {
                    // Oluktakinin hasarı Core'un uyarısından; hasar almıyorsa (zırh ya da buz karşılar) birinci satır Core'un uyarısı; uyarı yoksa
                    // kural bu birime bu evre işlemez (olay hasarı tavanı): Core'un bugünkü metni ve lejant
                    if (!c.Melt || u == null || !step) return (null, null);
                    var w = Warn(u);
                    if (w == null) return (null, null);
                    return (w.Damage > 0 ? Loc.F("tur sonunda içindeki −{0}", w.Damage) : w.Text, Loc.T("geçilir, üstünde durulmaz"));
                }
                case "varil":
                    if (o?.K != "varil" || !step || !Due()) return (null, null);
                    return (Loc.T("bu tur sonunda patlar"), Loc.F("dört yanındaki herkes −{0}", EventDamage));
                case "kabin":
                {
                    // Core'un kalkış etiketi (Baskin.Hazards, "kabin": Loc.F("KABİN {0}", 1)); "KABİN BEKLER" ve durağın harfi işlemiyor demektir
                    var cab = Mark("stop_cab");
                    if (cab == null || B.Ev == null || cab.Label != Loc.F("KABİN {0}", 1)) return (null, null);
                    var dest = hv.Marks.FirstOrDefault(m => m.Kind == "stop");
                    if (dest == null) return (null, null);
                    string now = dest.X == B.Ev.P.X && dest.Y == B.Ev.P.Y ? Loc.T("kabin bu tur sonunda A’ya iner")
                        : dest.X == B.Ev.Q.X && dest.Y == B.Ev.Q.Y ? Loc.T("kabin bu tur sonunda B’ye iner") : null;
                    if (now == null) return (null, null);
                    // Kabindeki kalkan dronu kalkan niyetiyle: kabin kalkınca koruduğundan kopar (tasarımın A5'i)
                    return (now, u != null && u.Side == 'e' && u.Intent?.Kind == "shield" ? Loc.T("kalkan dronu robottan kopar") : null);
                }
                case "su":
                    if (!c.Flood || u == null) return (null, null);
                    return (Loc.T("suda: eylem yok, yalnız yürür"), u.Locked ? Loc.T("kilitli: bu tur yürüyemez de") : null);
                case "soguk":
                {
                    if (!c.Cold || u == null) return (null, null);
                    // İkinci satır tasarımın "robotun 1’i Quinn’e 2 vurur"u: bu kareye nişanlı makinenin darbesi (Core'un ApplyIntent'i: yakın
                    // vuruş 2, montajcınınki facilityBuildDamage, havan ve atış 1) ve koridorun fazlası; fazla bu tur kullanılmadıysa
                    // (B.Ev.Hurt). Nişan yoksa lejant
                    var hit = Baskin.Intents(B).FirstOrDefault(i => i.HasTarget && !i.TargetNone && !i.Smoked && !i.Cloud && !i.Flood && i.TargetX == x && i.TargetY == y
                        && (i.Kind == "melee" || i.Kind == "lob" || i.Kind == "shoot"));
                    // Ek5-G8b düzeltmesi (Ek5-V378): darbe kopyada Core'un makine evresinden (RaidInspectText.ColdHit; makinenin vuruş kuralı sunumda
                    // kopyalanmaz), makinenin kendi sayısı darbeden koridorun fazlası çıkınca. Buz ya da zırh karşılıyorsa ya da koridor bu evre
                    // işlemiyorsa lejant
                    string next = null;
                    if (hit != null && B.Ev != null && !B.Ev.Hurt.Contains(u.Id) && RaidInspectText.ColdHit(B, u.Id) is int m && m > ColdBonus)
                        next = Loc.F("robotun {0} {1} {2} vurur", Accusative(m - ColdBonus), Dative(Who(u)), m);
                    return (Loc.F("koridorda darbe +{0}", ColdBonus), next);
                }
                case "katar":
                {
                    var fall = preview?.Fx?.FirstOrDefault(f => f.K == "fall" && f.X == x && f.Y == y);
                    var who = fall == null ? null : B.Units.FirstOrDefault(v => v.Id == fall.Unit);
                    if (who == null) return (null, null);
                    string name = Who(who);
                    string now = Dir(fall.Dx, fall.Dy) switch
                    {
                        0 => Loc.F("{0} kuzeye itilir, vagondan düşer", name),
                        1 => Loc.F("{0} doğuya itilir, vagondan düşer", name),
                        2 => Loc.F("{0} güneye itilir, vagondan düşer", name),
                        3 => Loc.F("{0} batıya itilir, vagondan düşer", name),
                        _ => null,
                    };
                    if (now == null) return (null, null);
                    return (now, Baskin.IsSpecialist(who) ? null : Loc.T("kural taraf seçmez: ekip de düşer"));
                }
                case "kaynak":
                {
                    if (o?.K != "kol") return (null, null);
                    var weld = hv?.Marks.FirstOrDefault(m => m.Kind == "weld");
                    if (weld == null || Dir(weld.X - x, weld.Y - y) < 0) return (null, null);
                    string at = cell(weld.X, weld.Y);
                    // Ek5-G8b düzeltmesi (Ek5-V378): hasar vurulan karedeki birimin Core uyarısından; karede kimse yoksa ya da darbe karşılanıyorsa
                    // sayı yazılmaz. Kare adının son rakamının okunuşu eki seçer (RaidCellText.Hits: bir, üç, dört, beş, sekiz ’e; iki, yedi ’ye; altı ’ya)
                    int n = Warn(Baskin.UnitAt(B, weld.X, weld.Y))?.Damage ?? 0;
                    string now = (string.IsNullOrEmpty(at) ? '\0' : at[at.Length - 1]) switch
                    {
                        '2' or '7' => n > 0 ? Loc.F("tur sonunda {0}’ye vurur: −{1}", at, n) : Loc.F("tur sonunda {0}’ye vurur", at),
                        '6' => n > 0 ? Loc.F("tur sonunda {0}’ya vurur: −{1}", at, n) : Loc.F("tur sonunda {0}’ya vurur", at),
                        _ => n > 0 ? Loc.F("tur sonunda {0}’e vurur: −{1}", at, n) : Loc.F("tur sonunda {0}’e vurur", at),
                    };
                    var turn = hv.Marks.FirstOrDefault(m => m.Kind == "weld_next");
                    string next = turn == null ? null : Dir(turn.X - x, turn.Y - y) switch
                    {
                        0 => Loc.T("sonra kuzeye döner"), 1 => Loc.T("sonra doğuya döner"), 2 => Loc.T("sonra güneye döner"), 3 => Loc.T("sonra batıya döner"),
                        _ => null,
                    };
                    return (now, next);
                }
            }
            return (null, null);
        }

        /// <summary>Sayının belirtme eki (okunuşun son ünlüsü, ünlüyle bitende y): "1’i", "2’yi", "3’ü", "6’yı", "9’u"; İngilizcede ek yok.</summary>
        static string Accusative(int n)
        {
            // Son basamağın (sıfırsa onluğun) okunuşu: bir, iki, üç, dört, beş, altı, yedi, sekiz, dokuz; on, yirmi, otuz, kırk, elli, altmış, yetmiş, seksen, doksan
            int d = System.Math.Abs(n) % 10, t = System.Math.Abs(n) / 10 % 10;
            string tail = n == 0 ? "ı" : d != 0 ? new[] { "", "i", "yi", "ü", "ü", "i", "yı", "yi", "i", "u" }[d] : new[] { "ı", "u", "yi", "u", "ı", "yi", "ı", "i", "i", "ı" }[t];
            return tail switch
            {
                "i" => Loc.F("{0}’i", n), "yi" => Loc.F("{0}’yi", n), "ı" => Loc.F("{0}’ı", n), "yı" => Loc.F("{0}’yı", n),
                "u" => Loc.F("{0}’u", n), "ü" => Loc.F("{0}’ü", n), _ => Loc.F("{0}’i", n),
            };
        }

        /// <summary>
        /// Ek5-G8b düzeltmesi (Ek5-V379): yabancı adın eki okunuşa göre gelir (TDK: Shakespeare’e). Core'un ad havuzunda (<c>CandidateData.Founders</c>,
        /// <c>CandidateData.Names</c>; İngilizce, çevrilmez) eki yazımdan farklı çıkan adların Türkçe okunuşu: İngiliz okunuşu Türkçe harflerle; sondaki
        /// okunmayan e yazılmaz (Kate → Keyt), ünlü sesiyle biten y ünlüdür (Ivy → Ayvi), vurgusuz hecedeki ə ı'dır (Walter → Voltır, Hazel → Heyzıl),
        /// æ e'dir (Jack → Cek). Öbür adlarda yazım okunuşla aynı eki verir (Quinn’e, Agnes’e, Victor’a); Eli yazımla kalır (Eli’ye; okunuşla
        /// "İlay’a" yanlış okunur).
        /// </summary>
        static readonly Dictionary<string, string> Readings = new Dictionary<string, string>
        {
            ["Hazel"] = "Heyzıl", ["Margot"] = "Margo", ["Walter"] = "Voltır", ["Frank"] = "Frenk", ["Mabel"] = "Meybıl", ["Ivy"] = "Ayvi",
            ["Albert"] = "Elbıt", ["June"] = "Cun", ["Ray"] = "Rey", ["Daisy"] = "Deyzi", ["Alice"] = "Elis", ["Grace"] = "Greys", ["Dean"] = "Din",
            ["Rose"] = "Rouz", ["Wendy"] = "Vendi", ["Jack"] = "Cek", ["Holly"] = "Holi", ["Lucy"] = "Lusi", ["Amy"] = "Eymi", ["Miles"] = "Maylz",
            ["Sam"] = "Sem", ["Fay"] = "Fey", ["Luke"] = "Luk", ["Kate"] = "Keyt", ["Olive"] = "Oliv", ["Pearl"] = "Pörl",
            ["Nate"] = "Neyt", ["Lily"] = "Lili", ["Joel"] = "Covıl", ["Ann"] = "En", ["Abe"] = "Eyb", ["Cole"] = "Koul", ["Dale"] = "Deyl", ["Eve"] = "İv",
        };

        /// <summary>Okunuşu yazımından farklı ek alan adlar (<see cref="Readings"/>'in anahtarları; testler havuzla karşılaştırır).</summary>
        public static IEnumerable<string> ReadingNames => Readings.Keys;

        /// <summary>Adın yönelme eki (okunuştaki son ünlü, <see cref="Readings"/>; ünlüyle bitende y): "Quinn’e", "Walter’a", "Kate’e", "Ivy’ye",
        /// "Sara’ya"; İngilizcede ek yok.</summary>
        static string Dative(string name)
        {
            const string back = "aıouAIOU", front = "eiöüEİÖÜ";
            string said = name != null && Readings.TryGetValue(name, out var r) ? r : name;
            bool? isBack = null;
            for (int i = (said ?? "").Length - 1; i >= 0 && isBack == null; i--)
                if (back.IndexOf(said[i]) >= 0) isBack = true; else if (front.IndexOf(said[i]) >= 0) isBack = false;
            bool vowelEnd = !string.IsNullOrEmpty(said) && (back + front).IndexOf(said[said.Length - 1]) >= 0;
            if (isBack == true) return vowelEnd ? Loc.F("{0}’ya", name) : Loc.F("{0}’a", name);
            return vowelEnd ? Loc.F("{0}’ye", name) : Loc.F("{0}’e", name);
        }

        /// <summary>Birimin kartta geçen adı: uzmanın kişi adı, yoksa türün adı (çevrilmiş).</summary>
        static string Who(Baskin.Unit u) => !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : Loc.T(Baskin.UnitTypes[u.Type].Name);
    }
}
