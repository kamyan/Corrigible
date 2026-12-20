using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G4b · şart işaretlerinin düzlem dökümü (PROMPT_rev6_ek5.md §7.3; tasarımın <c>hl.rule</c> listesi, <c>astates8.js</c>): Core'un olay
    /// katmanından (<see cref="Baskin.HazardView"/>) tahtaya konacak dokulu düzlemler. Her düzlem w × d kare, dokusunun tarifi
    /// (<see cref="RaidRuleMarkTexture.Spec"/>) ve pafta üstünden yüksekliği (<see cref="RaidRuleMarks"/>: y, heights.*) ile.
    /// <para>Birleşme: aynı türün komşu kareleri tasarımın tek düzlemiyle çizdiği nesnelerde birleşir. Oluk düz dizi (A3: 6 × 1, 1 × 3), havuz ve
    /// soğuk koridor dikdörtgen (A7: 2 × 2, 2 × 3; A8: 6 × 1), yürüyen yol akış boyunca dizi (E1: 1 × 4, z yönünde). Öteki türler kare
    /// başına: tasarım bulutu (A9), varilin patlama alanını (A4), yığınları (A2) ve durakları (A5) kare kare çizer. Farklı türler hiç
    /// birleşmez.</para>
    /// <para>Simgeler: kabin durağında durağın harfi (P → A, Q → B), bulutta memenin karesinde bulut, gelecek bulutta dolacak memenin harfi
    /// (A9), vinç karelerinde kanca, tutuşmuş yığında alev, fitilli varilde varil, robot kolun vuracağı karede darbe. Core türü olmayan üç
    /// işaret (Ek5-G1 devri): vinç turunda konteynerin kalktığı boş kare (<c>land</c> + kanca, A1 C3), itme okunun bittiği kare (<c>preview</c>, A1 G3;
    /// itilmeyecekse yok) ve yalpa odasında her çapa robotunun karesi (<c>perm</c> + durmaz, simgenin beyaz yuvarlağı yok; A11).</para>
    /// <para>Düzlemsiz türler (<see cref="Handles"/> içinde, dokusu yok): meme ve yerdeki konteyner kendi modelleriyle görünür, yalpa okları
    /// kenarda, kabinin yolcusu (tasarımın A5'inde işaretsiz). Bunlar düzlem yolunda hiçbir şey çizmez; etiketleri tahtanın işidir.</para>
    /// </summary>
    public static class RaidRuleMarkLayout
    {
        /// <summary>Komşu karelerin birleşmesi: kare başına, düz dizi (en uzun önce), x ya da y boyunca dizi, en büyük dikdörtgen önce.</summary>
        public enum Merge { Cell, Run, RunX, RunY, Rect }

        /// <summary>Yükseklik türü (<see cref="RaidRuleMarks"/>: y, yBelt, yFlood, yStop).</summary>
        public enum Height { Default, Belt, Flood, Stop }

        /// <summary>Tahtaya konacak tek düzlem.</summary>
        public struct Plane
        {
            /// <summary>Olay katmanına giren tür (sayaçlar ve söndürme; türetilen işaretlerde "container", "shove", "anchor").</summary>
            public string Kind;
            /// <summary>Şart stilinin bulunduğu tür (çapa robotu: yalpanın "tilt"i).</summary>
            public string StyleKind;
            /// <summary>Kuzeybatı karesi (en küçük x ve y) ve x, y boyunca kare sayısı.</summary>
            public int X, Y, W, D;
            public RaidRuleMarkTexture.Spec Spec;
            public Height Height;
            /// <summary>Tasarımın <c>zdir</c>'i: tuval akış boyunca (y) çizilir, düzlem 90° döner (yürüyen yolun kuzey–güney bandı).</summary>
            public bool AlongY;
            /// <summary>Olay hâli: bu tur sonunda olacak (titrer).</summary>
            public bool Pulse;

            public IEnumerable<(int x, int y)> Cells()
            {
                for (int j = 0; j < D; j++)
                    for (int i = 0; i < W; i++)
                        yield return (X + i, Y + j);
            }

            public override string ToString() => Kind + " " + X + "," + Y + " " + W + "×" + D + " · " + Spec;
        }

        /// <summary>Olayın iki noktası (kabin durakları, memeler; yoksa null), asılı konteynerin kalktığı kare (vinç turu; yoksa null) ve çapa
        /// robotlarının kareleri (yalnız yalpa odasında; yoksa null).</summary>
        public struct Context
        {
            public (int x, int y)? P, Q, HangingFrom;
            public IList<(int x, int y)> Anchors;
        }

        /// <summary>Düzlem yolunun üstlendiği Core türleri (dokusu olsun olmasın): <c>DrawRuleHazard</c>'ın türleri.</summary>
        public static readonly string[] Kinds =
        {
            "cloud", "cloud_next", "nozzle", "stop", "stop_cab", "ghost", "melt", "flood", "lumber", "lumber_lit", "cold",
            "crane_spot", "crane_land", "crane_wait", "container", "shelter", "belt_n", "belt_e", "belt_s", "belt_w",
            "weld", "weld_next", "barrel_hot", "barrel_blast", "tilt", "tilt_next",
        };

        public static bool Handles(string kind) => kind != null && Array.IndexOf(Kinds, kind) >= 0;

        /// <summary>Türün kendi düzlemi var mı (meme, konteyner, yolcu ve yalpa türlerinde yok; konteynerin asılıyken kalktığı karenin işareti
        /// türetilir).</summary>
        public static bool HasPlane(string kind) => Base(kind) != null;

        /// <summary>Türün birleşmesi.</summary>
        public static Merge MergeOf(string kind) => kind switch
        {
            "melt" => Merge.Run,
            "flood" or "cold" => Merge.Rect,
            "belt_e" or "belt_w" => Merge.RunX,
            "belt_n" or "belt_s" => Merge.RunY,
            _ => Merge.Cell,
        };

        /// <summary>Türün düzlemi: hâl, desen, simge (harf ve bulut simgesi bağlamdan), yükseklik; düzlemsiz türde null.</summary>
        static (string state, string pattern, string icon, Height h)? Base(string kind) => kind switch
        {
            "cloud" => ("flat", "dots", null, Height.Default),
            "cloud_next" => ("next", "dots", null, Height.Default),
            "stop" => ("preview", null, null, Height.Stop),
            "stop_cab" => ("event", null, null, Height.Stop),
            "melt" => ("solid", null, null, Height.Default),
            "flood" => ("flat", "wave2", null, Height.Flood),
            "lumber" => ("thin", null, null, Height.Default),
            "lumber_lit" => ("event", null, "flame", Height.Default),
            "cold" => ("flat", "lines3", null, Height.Default),
            "crane_spot" => ("land", null, "hook", Height.Default),
            "crane_land" => ("event", null, "hook", Height.Default),
            // VİNÇ BEKLER: tasarımın TK sayfasında iniş yeri gibi land + kanca (astates8.js :240–242, G3; TK_sart_02.png)
            "crane_wait" => ("land", null, "hook", Height.Default),
            "shelter" => ("land", null, null, Height.Default),
            "belt_n" or "belt_e" or "belt_s" or "belt_w" => ("belt", null, null, Height.Belt),
            "weld" => ("event", null, "strike", Height.Default),
            "weld_next" => ("next", null, null, Height.Default),
            "barrel_hot" => ("event", null, "barrel", Height.Default),
            "barrel_blast" => ("event", null, null, Height.Default),
            _ => null,
        };

        /// <summary>
        /// Olay katmanının düzlemleri. <paramref name="marks"/>: düzlem yoluna düşen işaretler (tür ve kare; tahta tahtadışını ve stilsiz türü
        /// ayıklar), <paramref name="lines"/>: katmanın hatları (yalnız itilecek "shove" okunun ucu kullanılır). Sıra: Core türleri işaret
        /// sırasıyla (türün ilk karesi), sonra türetilenler.
        /// </summary>
        public static List<Plane> Planes(IEnumerable<(string kind, int x, int y)> marks, IEnumerable<Baskin.HazardLine> lines, Context ctx)
        {
            var list = new List<Plane>();
            var byKind = new Dictionary<string, List<(int x, int y)>>();
            var order = new List<string>();
            foreach (var (kind, x, y) in marks)
            {
                if (!Handles(kind) || !In(x, y)) continue;
                if (!byKind.TryGetValue(kind, out var cells)) { byKind[kind] = cells = new List<(int, int)>(); order.Add(kind); }
                if (!cells.Contains((x, y))) cells.Add((x, y));
            }
            foreach (var kind in order)
            {
                var cells = byKind[kind];
                var b = Base(kind);
                if (kind == "container")
                {
                    // Vinç turunda konteyner iniş yerinin üstünde asılı: kalktığı kare boş görünür, iniş yeri gibi işaretli (A1 C3)
                    foreach (var (x, y) in cells)
                        if (Same(ctx.HangingFrom, x, y)) list.Add(Cell("container", kind, x, y, new RaidRuleMarkTexture.Spec("land", icon: "hook"), Height.Default));
                    continue;
                }
                if (b == null) continue;
                var (state, pattern, icon, h) = b.Value;
                bool belt = state == "belt";
                int dir = kind == "belt_s" || kind == "belt_e" ? 1 : -1;
                var merge = MergeOf(kind);
                foreach (var (x, y, w, d) in Rects(cells, merge))
                {
                    string ic = icon;
                    if (kind == "stop" || kind == "stop_cab") ic = Letter(ctx, x, y);
                    else if (kind == "cloud") ic = Same(ctx.P, x, y) || Same(ctx.Q, x, y) ? "cloud" : null;
                    else if (kind == "cloud_next") ic = Letter(ctx, x, y);
                    bool along = belt && merge == Merge.RunY;
                    var spec = along ? new RaidRuleMarkTexture.Spec(state, d, w, pattern, ic, dir) : new RaidRuleMarkTexture.Spec(state, w, d, pattern, ic, belt ? dir : 1);
                    list.Add(new Plane { Kind = kind, StyleKind = kind, X = x, Y = y, W = w, D = d, Spec = spec, Height = h, AlongY = along, Pulse = state == "event" });
                }
            }
            // İtme okunun bittiği kare (itilmeyecekse ok kırmızı uçla kenarda biter, varış yok)
            if (lines != null)
                foreach (var l in lines)
                    if (l.Kind == "shove" && !l.Hit && In(l.X2, l.Y2) && (l.X2 != l.X || l.Y2 != l.Y))
                        list.Add(Cell("shove", "shove", l.X2, l.Y2, new RaidRuleMarkTexture.Spec("preview"), Height.Default));
            // Yalpa: çapa robotu kaymaz; karesi kalıcı "durmaz" (Ek5-V297)
            if (ctx.Anchors != null)
                foreach (var (x, y) in ctx.Anchors.Distinct())
                    if (In(x, y)) list.Add(Cell("anchor", "tilt", x, y, new RaidRuleMarkTexture.Spec("perm", icon: "nostop", iconDisc: false), Height.Default));
            return list;
        }

        /// <summary>
        /// Ek5-G6 (S146 a) · odanın kuralının baskın boyunca çizebileceği düzlemler (dokuların ısıtılması): <paramref name="current"/>'in
        /// düzlemleri (kalıcı alanlar kendi ölçüleriyle: oluk, su, soğuk, bant; birleşen türler baskın boyunca değişmez) ve kuralın her kare
        /// türü (<see cref="Merge.Cell"/>) P'de, Q'da ve ikisinin dışındaki bir karede (harfli, simgeli ve sade hâlleri), türetilenler (vinçte
        /// asılı konteynerin kalktığı kare ve itme okunun ucu, Yalpa'nın çapası). Konumlar dokuyu değiştirmez: aynı spec bir kez üretilir.
        /// </summary>
        public static List<Plane> AllPlanes(string ruleKey, IEnumerable<(string kind, int x, int y)> current, IEnumerable<Baskin.HazardLine> lines, Context ctx)
        {
            var list = Planes(current, lines, ctx);
            if (string.IsNullOrEmpty(ruleKey)) return list;
            var spots = new List<(int x, int y)>();
            if (ctx.P.HasValue && In(ctx.P.Value.x, ctx.P.Value.y)) spots.Add(ctx.P.Value);
            if (ctx.Q.HasValue && In(ctx.Q.Value.x, ctx.Q.Value.y) && !spots.Contains(ctx.Q.Value)) spots.Add(ctx.Q.Value);
            (int x, int y) other = (0, 0);
            for (int i = 0; i < Baskin.N * Baskin.N; i++) { var c = (i % Baskin.N, i / Baskin.N); if (!spots.Contains(c)) { other = c; break; } }
            spots.Add(other);
            var marks = new List<(string, int, int)>();
            foreach (var kind in Kinds)
            {
                if (RaidRuleStyle.RuleKeyForKind(kind) != ruleKey || MergeOf(kind) != Merge.Cell || Base(kind) == null) continue;
                foreach (var (x, y) in spots) marks.Add((kind, x, y));
            }
            var derived = ctx;
            var shove = new List<Baskin.HazardLine>();
            if (ruleKey == RaidRuleStyle.RuleKeyForKind("container"))
            {
                marks.Add(("container", other.x, other.y));
                derived.HangingFrom = other;
                shove.Add(new Baskin.HazardLine { Kind = "shove", X = other.x, Y = other.y, X2 = other.x + (other.x + 1 < Baskin.N ? 1 : -1), Y2 = other.y });
            }
            if (ruleKey == RaidRuleStyle.RuleKeyForKind("tilt")) derived.Anchors = new List<(int x, int y)> { other };
            list.AddRange(Planes(marks, shove, derived));
            return list;
        }

        static Plane Cell(string kind, string styleKind, int x, int y, RaidRuleMarkTexture.Spec spec, Height h) =>
            new Plane { Kind = kind, StyleKind = styleKind, X = x, Y = y, W = 1, D = 1, Spec = spec, Height = h, Pulse = spec.State == "event" };

        static bool In(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N;
        static bool Same((int x, int y)? p, int x, int y) => p.HasValue && p.Value.x == x && p.Value.y == y;
        /// <summary>Olay noktasının harfi (P → A, Q → B); nokta değilse null.</summary>
        static string Letter(Context ctx, int x, int y) => Same(ctx.P, x, y) ? "A" : Same(ctx.Q, x, y) ? "B" : null;

        /// <summary>
        /// Karelerin birleşmesi (yinelenen kare bir kez sayılır): her dikdörtgen (kuzeybatı x, y; x boyunca w, y boyunca d) yalnız verilen
        /// kareleri kapsar, her kare tek dikdörtgende. Belirlenimci: adaylar y, sonra x sırasıyla; eşitlikte ilk aday.
        /// </summary>
        public static List<(int x, int y, int w, int d)> Rects(IEnumerable<(int x, int y)> cells, Merge merge)
        {
            var left = new HashSet<(int x, int y)>(cells);
            var list = new List<(int, int, int, int)>();
            while (left.Count > 0)
            {
                (int x, int y, int w, int d) best = (0, 0, 0, 0);
                int bestArea = 0;
                foreach (var (x, y) in left.OrderBy(c => c.y).ThenBy(c => c.x))
                {
                    switch (merge)
                    {
                        case Merge.Cell:
                            Take(ref best, ref bestArea, (x, y, 1, 1));
                            break;
                        case Merge.RunX:
                            if (left.Contains((x - 1, y))) continue;
                            Take(ref best, ref bestArea, (x, y, Length(left, x, y, 1, 0), 1));
                            break;
                        case Merge.RunY:
                            if (left.Contains((x, y - 1))) continue;
                            Take(ref best, ref bestArea, (x, y, 1, Length(left, x, y, 0, 1)));
                            break;
                        case Merge.Run:
                            Take(ref best, ref bestArea, (x, y, Length(left, x, y, 1, 0), 1));
                            Take(ref best, ref bestArea, (x, y, 1, Length(left, x, y, 0, 1)));
                            break;
                        default:
                        {
                            int maxW = Length(left, x, y, 1, 0), h = int.MaxValue;
                            for (int w = 1; w <= maxW; w++)
                            {
                                h = Math.Min(h, Length(left, x + w - 1, y, 0, 1));
                                Take(ref best, ref bestArea, (x, y, w, h));
                            }
                            break;
                        }
                    }
                    // Kare başına ve eksen boyunca dizide ilk aday yeter (sıra belirlenimci, dizi bölünmez)
                    if (merge == Merge.Cell || merge == Merge.RunX || merge == Merge.RunY) break;
                }
                for (int j = 0; j < best.d; j++)
                    for (int i = 0; i < best.w; i++)
                        left.Remove((best.x + i, best.y + j));
                list.Add(best);
            }
            return list;
        }

        static void Take(ref (int x, int y, int w, int d) best, ref int bestArea, (int x, int y, int w, int d) c)
        {
            int area = c.w * c.d;
            if (area > bestArea) { best = c; bestArea = area; }
        }

        static int Length(HashSet<(int x, int y)> set, int x, int y, int dx, int dy)
        {
            int n = 0;
            while (set.Contains((x + n * dx, y + n * dy))) n++;
            return n;
        }
    }
}
