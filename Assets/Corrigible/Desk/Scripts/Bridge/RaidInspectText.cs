using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İnceleme kartının kısa satırları (Ek5-E6b; PROMPT_rev6_ek5.md §3.8, kurulum Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md §4): makinenin
    /// niyeti ("E4’e vurur · sıra 1", "yeni geldi · G4’e vurur", "onarım → E4"), yürünebilen kare ("3 kare · güvenli", "3 kare · −1"), sivil sunucu ve
    /// vuruş önizlemesinin yeni canı. Saf ve durumsuz: oynanan tahtayı yazmaz, sonucu kopyada Core'a sorar. Hangi satırın hangi karede çıktığına
    /// <see cref="RaidDataSource"/> karar verir.
    /// </summary>
    public static class RaidInspectText
    {
        /// <summary>Kartta en çok bu kadar satır durur, CAN dâhil (uzun satır sarar, yine bir satır sayılır).</summary>
        public const int MaxLines = 4;

        /// <summary>Karta sığan satırlar: önce karar anının satırları (önizleme, niyet, yürüyüş, çıkış, bölge olayı), kalan yere açıklamalar.</summary>
        public static RaidCardRow[] Fit(IEnumerable<RaidCardRow> now, IEnumerable<RaidCardRow> facts, bool health) =>
            now.Concat(facts).Take(MaxLines - (health ? 1 : 0)).ToArray();

        public static string IntentName(string kind) => kind switch
        {
            "emp" or "kanca" or "sabotaj" or "dinamit" or "duman" => RaidDataSource.AbilityName(kind, false), "repair" => Loc.T("onarım"), "melee" => Loc.T("vuruş"),
            "lob" => Loc.T("havan"), "blast" => Loc.T("patlama"), "lock" => Loc.T("kilit"), "shield" => Loc.T("kalkan"), "clone" => Loc.T("çoğaltma"), "flame" => Loc.T("alev"),
            "ram" => Loc.T("koşu darbesi"), "pull" => Loc.T("çekiş"), "seal" => Loc.T("kalas kurma"), "build" => Loc.T("dron montajı"), "frost" => Loc.T("kırağı"), "thrust" => Loc.T("itki"), _ => Loc.T("ateş"),
        };

        /// <summary>Niyet bu karedekine dokunur mu (onarım, kalkan, çoğaltma dokunmaz; patlama çevresine dokunur).</summary>
        public static bool Threatens(Baskin.IntentView i, int x, int y) => i.HasTarget && !i.TargetNone && i.Kind != "repair" && i.Kind != "shield" && i.Kind != "clone" && i.Kind != "build" && i.Kind != "seal"
            && (i.Area.Count > 0 ? i.Area.Any(a => a.X == x && a.Y == y) : i.TargetX == x && i.TargetY == y);

        /// <summary>Bu tür niyet vurur mu. Onarım, kalkan, çoğaltma, kurma, kilit, kırağı, itme, çekme ve sis vurmaz.</summary>
        public static bool Strikes(string kind) =>
            !(kind is "repair" or "shield" or "clone" or "build" or "seal" or "lock" or "frost" or "ram" or "pull" or "thrust" or "duman");

        /// <summary>Niyet hedef karesine hasar veriyor mu; sızmacının kancası ve sabotajı karede biri varsa verir.</summary>
        static bool Strikes(Baskin.BState B, Baskin.IntentView i) =>
            Strikes(i.Kind) && !i.TargetNone && (!(i.Kind is "kanca" or "sabotaj") || Baskin.UnitAt(B, i.TargetX, i.TargetY) != null);

        /// <summary>
        /// Makinenin niyet satırı. Vuran "E4’e vurur · sıra 1", vurmayan (hattı boşa giden de) "onarım → E4", patlayan "patlar · çevresine −1 · sıra 1"; bu tur
        /// gelen <paramref name="arrived"/> sıra yerine başta "yeni geldi". Sise, buluta ya da suya kesilen niyet bugünkü satırıyla. Niyeti de gelişi de
        /// yoksa null.
        /// </summary>
        public static RaidCardRow IntentRow(Baskin.BState B, Baskin.IntentView i, bool arrived)
        {
            if (i == null) return arrived ? Row("ic_bolt_s", Loc.T("yeni geldi")) : null;
            if (i.Smoked) return Row("ic_x_s", Loc.F("Niyet {0} sise kesildi", i.Order), true);
            if (i.Cloud) return Row("ic_x_s", Loc.F("Niyet {0} buluta kesildi", i.Order), true);
            if (i.Flood) return Row("ic_x_s", Loc.F("Niyet {0} suda söndü", i.Order), true);
            bool blast = i.Kind == "blast", strikes = blast || i.HasTarget && Strikes(B, i);
            string cell = FacilityRaidText.Cell(B.Room?.Index ?? 0, i.TargetX, i.TargetY);
            string what = blast ? Loc.T("patlar · çevresine −1") : strikes ? RaidCellText.Hits(cell) : i.HasTarget ? Loc.F("{0} → {1}", IntentName(i.Kind), cell) : IntentName(i.Kind);
            if (arrived) what = Loc.F("{0} · {1}", Loc.T("yeni geldi"), what);
            else if (strikes || !i.HasTarget) what = Loc.F("{0} · {1}", what, Loc.F("sıra {0}", i.Order));
            return Row("ic_bolt_s", what);
        }

        /// <summary>
        /// Seçili kişinin yürüyebildiği kare: adım sayısı ve orada beklerse bu turun sonunda ne olacağı. Hasar alacaksa "3 kare · −1"; hasar almadan
        /// dokunulacaksa dokunanın adı ("3 kare · kilit"; vuruşu zırh plakası karşılıyorsa da); olay yalnız yerini değiştirecekse ya da donduracaksa yalnız
        /// adım (olay kendi satırında); yoksa "3 kare · güvenli". Kaçışın son turunda bekleyen geride kalır ve ölür: "güvenli" yazılmaz, altına onay
        /// panelinin satırı gelir ("Agnes geride kalırsa kalıcı olarak ölür."). Yürünemiyorsa ya da kişi orada tahtadan çıkıyorsa satır yok.
        /// </summary>
        public static IEnumerable<RaidCardRow> WalkRows(Baskin.BState B, Baskin.Unit u, int x, int y, Baskin.HazardView hazards)
        {
            var path = u == null ? null : Baskin.MovePath(B, u, x, y);
            if (path == null || !Waits(B, u, x, y, out int damage, out var threat, out var end)) yield break;
            string steps = RaidCellText.Tiles(path.Count - 1);
            bool moved = hazards != null && hazards.Warnings.Any(w => w.Unit == u.Id);
            yield return damage > 0 ? Row("ic_bolt_s", Loc.F("{0} · −{1}", steps, damage)) : threat != null ? Row("ic_bolt_s", Loc.F("{0} · {1}", steps, IntentName(threat.Kind)))
                : moved || end.Dead ? Row("ic_boots_s", steps) : Row("ic_boots_s", Loc.F("{0} · {1}", steps, Loc.T("güvenli")), true);
            if (end.Left) yield return Row("ic_x_s", Loc.F("{0} geride kalırsa kalıcı olarak ölür.", FacilityMoveText.Who(u)));
        }

        /// <summary>
        /// Kişi kareye yürüyüp beklerse makine evresinin sonunda kaybedeceği can: kopyada Core'un yürüyüşü ve tur sonu (<see cref="Baskin.DoMove"/>,
        /// <see cref="Baskin.EndTurn(Baskin.BState)"/>); hasar burada hesaplanmaz. Oyuncunun bilmediği sonuca karışmaz: emrin kopyası yalnız açık alanları taşır
        /// (sızmacının kimliği ve dönüş turu iç alanlardır, yazılmaz), kum fırtınasında uyanma yerleri silinir. Yeni planın zarı kopyada kalır. Kişi karede
        /// tahtadan çıkıyorsa (çıkış, kapı) false. <paramref name="threat"/>: kareye dokunacak ilk niyet; <paramref name="end"/>: tur sonunda kopyadaki kişi
        /// (kaçışın süresi dolunca Core onu hasar yazmadan düşürür: <c>Left</c>).
        /// </summary>
        static bool Waits(Baskin.BState B, Baskin.Unit u, int x, int y, out int damage, out Baskin.IntentView threat, out Baskin.Unit end)
        {
            damage = 0; threat = null; end = null;
            var copy = Copy(B);
            if (!Baskin.DoMove(copy, u.Id, x, y)) return false;
            int Lost() => copy.FxList.Where(f => f.K == "dmg" && f.Unit == u.Id).Sum(f => f.N);
            var walker = copy.Units.First(v => v.Id == u.Id);
            if (!Baskin.OnBoard(walker) && !walker.Dead) return false;
            damage = Lost();
            threat = Baskin.Intents(copy).FirstOrDefault(i => Threatens(i, walker.X, walker.Y));
            if (Baskin.EndTurn(copy)) damage += Lost();
            end = copy.Units.First(v => v.Id == u.Id);
            return true;
        }

        /// <summary>
        /// Ek5-H2 (Ek5-S169 a; astates8.js A10B): bu turun makine evresinde bir makinenin niyetiyle açık kenardan düşecek birimler (Katar). Kopyada
        /// Core'un tur sonu (<see cref="Baskin.EndTurn(Baskin.BState)"/>): "fall" efekti (X/Y son kare, Dx/Dy yön), düşenin turun başındaki karesine
        /// nişanlı bir makine niyeti varsa (itme, koşu darbesi). Düşüş kuralı Core'da; sunum yalnız okur. Açık kenarı olmayan odada, oyuncu turu
        /// değilken ya da tur sonu reddedilirse boş.
        /// </summary>
        public static IReadOnlyList<Baskin.Fx> MachineFalls(Baskin.BState B)
        {
            if (B?.Room == null || B.Phase != "player" || Baskin.OpenEdgeRows(B.Room).Count == 0) return Array.Empty<Baskin.Fx>();
            var aimed = new HashSet<(int, int)>(Baskin.Intents(B).Where(i => i.HasTarget && !i.TargetNone).Select(i => (i.TargetX, i.TargetY)));
            if (aimed.Count == 0) return Array.Empty<Baskin.Fx>();
            var start = B.Units.Where(Baskin.OnBoard).ToDictionary(u => u.Id, u => (u.X, u.Y));
            var copy = Copy(B);
            if (!Baskin.EndTurn(copy)) return Array.Empty<Baskin.Fx>();
            return copy.FxList.Where(f => f.K == "fall" && start.TryGetValue(f.Unit, out var p) && aimed.Contains(p)).ToList();
        }

        /// <summary>Tahtanın kopyası (<see cref="Waits"/> ve <see cref="ColdHit"/>): emrin kopyası yalnız açık alanlarla, kum fırtınasında uyanma
        /// yerleri silinmiş, efekt listesi boş.</summary>
        static Baskin.BState Copy(Baskin.BState B)
        {
            var copy = B.Clone();
            if (B.Params != null) copy.Params = JsonUtility.FromJson<RaidParams>(JsonUtility.ToJson(B.Params));
            if (copy.Fog) copy.Spawns.Clear();
            copy.FxList.Clear();
            return copy;
        }

        /// <summary>
        /// Ek5-G8b düzeltmesi (Ek5-V378): soğuk koridorda duran birimin bu turun makine evresinde aldığı darbe, koridorun fazlası dahil: kopyada Core'un
        /// tur sonu (<see cref="Baskin.EndTurn(Baskin.BState)"/>), koridorun efektinden (<c>brittle</c>, Core'un <c>Hurt</c>'ü) sonraki hasar efekti.
        /// Sayı sunumda hesaplanmaz (makinenin vuruş kuralı Core'da). Koridor bu evrede işlemiyorsa, buz ya da zırh darbeyi (bir kısmını da olsa)
        /// karşılıyorsa ya da tur sonu reddedilirse null.
        /// </summary>
        public static int? ColdHit(Baskin.BState B, int unitId)
        {
            var copy = Copy(B);
            if (!Baskin.EndTurn(copy)) return null;
            var fx = copy.FxList;
            int i = fx.FindIndex(f => f.K == "brittle" && f.Unit == unitId);
            if (i < 0) return null;
            for (int k = i + 1; k < fx.Count; k++)
            {
                var f = fx[k];
                if (f.Unit != unitId) continue;
                if (f.K == "dmg") return f.N;
                if (f.K == "ice" || f.K == "plate") return null;
            }
            return null;
        }

        /// <summary>Sivil sunucu: "kırılırsa GÜVEN −1" (bedel dengeden).</summary>
        public static RaidCardRow CivilianRow(Balance rules) => Row("ic_x_s", Loc.F("kırılırsa GÜVEN −{0}", (rules ?? new Balance()).liberationTrustPerCivilian));

        /// <summary>
        /// Önizlenen hamleden sonra karedekinin canı, Core'un önizleme efektlerinden (<see cref="Baskin.PreviewResult.Fx"/>); hamle ona vurmuyorsa −1. Zırh,
        /// buz ya da hedef dolabın kalkanı vuruşu karşılıyorsa can aynı kalır; kenardan düşenin canı kalmaz.
        /// </summary>
        public static int HpAfter(Baskin.PreviewResult preview, Baskin.Unit u, Baskin.Obj o, int x, int y)
        {
            if (preview == null || u == null && o == null) return -1;
            var hits = preview.Fx.Where(f => u != null ? f.Unit == u.Id && (f.K == "dmg" || f.K == "plate" || f.K == "ice" || f.K == "fall")
                : f.X == x && f.Y == y && (f.K == "dmg" && f.Obj == o.K || f.K == "armor")).ToList();
            if (hits.Count == 0) return -1;
            return hits.Any(f => f.K == "fall") ? 0 : Math.Max(0, (u?.Hp ?? o.Hp) - hits.Where(f => f.K == "dmg").Sum(f => f.N));
        }

        // ------------------------------------------------------------ Ek5-S156 (a): bandı geçen yürüyüş

        /// <summary>
        /// Ek5-S156 (a): yolun her adımı bantta okun yönünde mi (yolun kare sayısı − 1 adım). Core'un yürüyen yol kuralı (<c>Baskin.BeltFree</c>,
        /// Core'da özel): bant karesinden okun yönündeki aynı yönlü bant karesine adım bedava; banda binmek ve ters yön normal bedel. Kural yalnız
        /// yürüyen yol odasında (<c>"yuruyenyol"</c>); başka odada, yol yoksa ya da iki kareden kısaysa null. Saf; Core'un hücre bayrağını okur.
        /// </summary>
        public static bool[] FreeSteps(Baskin.BState B, IList<Vector2Int> path)
        {
            if (B?.Ev == null || B.Ev.Id != "yuruyenyol" || path == null || path.Count < 2) return null;
            var free = new bool[path.Count - 1];
            for (int i = 0; i < free.Length; i++)
            {
                Vector2Int p = path[i], n = path[i + 1];
                int belt = B.Cells[p.y, p.x].Belt, d = Dir(n.x - p.x, n.y - p.y);
                free[i] = belt != 0 && d >= 0 && belt == d + 1 && B.Cells[n.y, n.x].Belt == belt;
            }
            return free;
        }

        /// <summary>Yön dizini (Core <see cref="Baskin.Dirs"/>: 0 kuzey, 1 doğu, 2 güney, 3 batı); birim vektör değilse −1.</summary>
        static int Dir(int dx, int dy)
        {
            for (int d = 0; d < 4; d++) if (Baskin.Dirs[d][0] == dx && Baskin.Dirs[d][1] == dy) return d;
            return -1;
        }

        /// <summary>
        /// Ek5-S156 (a): yürüyüşün adım satırı, tasarımın kalıbı (astates8.js E1, E3): "3 adım: 1 + bant + 2". Sayılan adımlar bedava parçalarla
        /// bölünür; her bedava parça (ardışık bedava adımlar) "bant"; ilk sayı yürüyüşün toplam bedeli. Bedava adım yoksa null.
        /// </summary>
        public static string BeltSteps(IList<bool> free)
        {
            if (free == null || !free.Any(f => f)) return null;
            var parts = new List<string>();
            int paid = 0, total = 0;
            for (int i = 0; i < free.Count; i++)
            {
                if (!free[i]) { paid++; total++; continue; }
                if (i > 0 && free[i - 1]) continue;
                if (paid > 0) parts.Add(paid.ToString(System.Globalization.CultureInfo.InvariantCulture));
                parts.Add(Loc.T("bant"));
                paid = 0;
            }
            if (paid > 0) parts.Add(paid.ToString(System.Globalization.CultureInfo.InvariantCulture));
            string sum = parts[0];
            for (int i = 1; i < parts.Count; i++) sum = Loc.F("{0} + {1}", sum, parts[i]);
            return total == 1 ? Loc.F("1 adım: {0}", sum) : Loc.F("{0} adım: {1}", total, sum);
        }

        /// <summary>
        /// Ek5-S156 (a): seçili kişinin yolu bandı geçiyorsa varış karesinin kartının satırları: adım satırı (<see cref="BeltSteps"/>), ardından
        /// <paramref name="second"/> (çıkışta <see cref="ExitRow"/>) ya da kuralın kısa sözü "bantta ok yönü bedava"; kişi orada beklerse makine
        /// evresinde kaybedeceği can ya da ona dokunacak niyet ve geride kalma bugünkü yürüyüş satırlarının kuralıyla (<see cref="WalkRows"/>'un
        /// kopyası; tasarımın E1'inde yok, veri). Yol bandı geçmiyorsa boş.
        /// </summary>
        public static IEnumerable<RaidCardRow> BeltWalkRows(Baskin.BState B, Baskin.Unit u, int x, int y, RaidCardRow second)
        {
            var path = u == null ? null : Baskin.MovePath(B, u, x, y);
            string steps = BeltSteps(FreeSteps(B, path?.Select(p => new Vector2Int(p.X, p.Y)).ToList()));
            if (steps == null) yield break;
            yield return Row("ic_boots_s", steps);
            yield return second ?? Row("ic_eye_s", Loc.T("bantta ok yönü bedava"));
            if (!Waits(B, u, x, y, out int damage, out var threat, out var end)) yield break;
            if (damage > 0) yield return Row("ic_bolt_s", Loc.F("orada beklerse −{0}", damage));
            else if (threat != null) yield return Row("ic_bolt_s", Loc.F("orada beklerse: {0}", IntentName(threat.Kind)));
            if (end.Left) yield return Row("ic_x_s", Loc.F("{0} geride kalırsa kalıcı olarak ölür.", FacilityMoveText.Who(u)));
        }

        /// <summary>
        /// Ek5-S156 (a), Ek5-S168 VARSAYIMI: çıkış karesine bandı geçerek varanın ikinci satırı. Core'un kuralı (Ek5-S7 c): kapıya basan hemen
        /// çıkar, baskın tahtada (ve asansör kabininde) uzman kalmayınca biter, taşıyıcı çıktıysa kazanılır. Tasarımın "yük kapıda: baskın biter"i
        /// yalnız yükü taşıyan son uzmanda doğru; yükü taşıyan çıkarken başkası kalıyorsa "yük kapıda: tahtada kalan 2", yükü taşımayan son uzman
        /// "son uzman çıkar: baskın biter", ötekiler bugünkü çıkış satırı ("Tahtada kalan: 2 · 5 tur"). Köpek, tutsak ve aygıt sayılmaz.
        /// </summary>
        public static RaidCardRow ExitRow(Baskin.BState B, Baskin.Unit u)
        {
            var carrier = B.Carrier != 0 ? B.Units.FirstOrDefault(v => v.Id == B.Carrier) : null;
            bool carries = Baskin.IsLoot(B) && carrier != null && carrier == u;
            int others = B.Units.Count(v => v != u && Baskin.IsSpecialist(v) && !v.Dead && (Baskin.OnBoard(v) || v.Cab));
            if (others == 0) return Row("ic_eye_s", carries ? Loc.T("yük kapıda: baskın biter") : Loc.T("son uzman çıkar: baskın biter"), true);
            if (carries) return Row("ic_eye_s", Loc.F("yük kapıda: tahtada kalan {0}", others), true);
            return new RaidCardRow { Icon = "ic_boots_s", Text = Loc.F("Tahtada kalan: {0}", others), Detail = Loc.F("{0} tur", B.MaxTurns - B.Turn + 1) };
        }

        /// <summary>
        /// Ek5-H1b düzeltmesi (doğrulayıcının 1. bulgusu): bandı geçerek çıkış karesine varanın kartında <see cref="ExitRow"/>'dan sonra bugünkü
        /// çıkış kartının uyarıları (<c>RaidDataSource.InspectRows</c>'un çıkış dalıyla aynı kural): tahtada yatan düşenler ve yere düşmüş yük
        /// (Ek5-S82 b, <see cref="FacilityRaidText.LeftBehindRow"/>), son uzman çıkarken yükü taşıyan köpek tahtadaysa yükün kaybı. İkisi de yoksa boş.
        /// </summary>
        public static IEnumerable<RaidCardRow> ExitWarnings(Baskin.BState B, Baskin.Unit u)
        {
            if (FacilityRaidText.LeftBehindRow(B) is RaidCardRow left) yield return left;
            var carrier = B.Carrier != 0 ? B.Units.FirstOrDefault(v => v.Id == B.Carrier) : null;
            bool last = !B.Units.Any(v => v != u && Baskin.IsSpecialist(v) && !v.Dead && (Baskin.OnBoard(v) || v.Cab));
            if (last && carrier != null && carrier != u && Baskin.OnBoard(carrier) && Baskin.IsDog(carrier))
                yield return Row("ic_x_s", Loc.T("Köpek yükle kalırsa yük kaybedilir"));
        }

        static RaidCardRow Row(string icon, string text, bool good = false) => new RaidCardRow { Icon = icon, Text = text, Good = good };
    }
}
