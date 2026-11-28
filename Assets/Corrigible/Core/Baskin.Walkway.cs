using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Bina şartları (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9), EDDY'nin havalimanı terminali: <b>Yürüyen yol</b>
    /// ("yuruyenyol"): yürüyen yolda okun yönüne atılan adım sayılmaz. Bant bir kare bayrağıdır (<see cref="Cell.Belt"/>: okun
    /// yönü); kurulum (<see cref="SetupBelts"/>) ara odaya bir, hedef odaya iki zıt bant koyar. Kural yalnız yürüyüşün bedelindedir
    /// (<see cref="BeltWalk"/>: <see cref="Reachable"/>, <see cref="Walk"/> ve <see cref="WalkDist"/> bu odada onu çağırır): banda binmek
    /// 1 adım, bant karesinden okun yönündeki bant karesine adım 0; son adımıyla banda binen bandın kalanını bedava geçer. Kimse
    /// kendiliğinden kaymaz, itilen süzülmez; takvim, hasar ve RNG yok. Kural tarafa bakmaz: makinelerin planı da Reachable'dan geçer.
    /// Kimlik yalnız tesis planından ve emrinden gelir; örnek tahtada ve savunmada (olay durumu yok) hiçbir şey değişmez.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Bant karesinden okun yönündeki bant karesine (aynı yönlü) adım mı: bedava.</summary>
        static bool BeltFree(BState B, int px, int py, int dir, int nx, int ny)
        {
            int belt = CellAt(B, px, py).Belt;
            return belt == dir + 1 && CellAt(B, nx, ny).Belt == belt;
        }

        /// <summary>
        /// Yürüyen yol odasının yürüyüşü: <see cref="Reachable"/>'ın geçiş kuralları (duvar, nesne, düşman, turnike, buzlu karede
        /// biten yürüyüş) aynı, adımın bedeli 0 ya da 1 (0-1 BFS, <see cref="Dirs"/> sırası). Çıktı ilk bulunuş sırasıyla, her kare bir
        /// kez; <paramref name="parent"/> verilirse her karenin en ucuz yoldaki ebeveyni, <paramref name="cost"/> verilirse başlangıç (0)
        /// ve varılan karelerin bedeli yazılır.
        /// </summary>
        static List<Pt> BeltWalk(BState B, Unit u, int move, Dictionary<int, int> parent, Dictionary<int, int> cost)
        {
            int start = u.Y * N + u.X;
            var dist = new Dictionary<int, int> { [start] = 0 };
            var dq = new LinkedList<Pt>();
            dq.AddFirst(new Pt(u.X, u.Y));
            var o = new List<Pt>();
            var added = new HashSet<int>();
            while (dq.Count > 0)
            {
                var p = dq.First.Value;
                dq.RemoveFirst();
                int pk = p.Y * N + p.X;
                int d = dist[pk];
                // Buzlu karede yürüyüş biter (Reachable: buzlu kareden genişleme yok); başlangıç karesi hep genişler
                if (pk != start && Frosted(B, p.X, p.Y)) continue;
                for (int i = 0; i < Dirs.Length; i++)
                {
                    int nx = p.X + Dirs[i][0], ny = p.Y + Dirs[i][1];
                    if (!Inb(nx, ny)) continue;
                    var c = CellAt(B, nx, ny);
                    if (c.T == "wall" || c.O != null) continue;
                    if (!CanStep(B, p.X, p.Y, nx, ny)) continue;
                    var other = UnitAt(B, nx, ny);
                    if (other != null && other.Side != u.Side) continue;
                    int w = BeltFree(B, p.X, p.Y, i, nx, ny) ? 0 : 1;
                    int nd = d + w;
                    if (nd > move) continue;
                    int nk = ny * N + nx;
                    if (dist.TryGetValue(nk, out int od) && od <= nd) continue;
                    dist[nk] = nd;
                    if (parent != null) parent[nk] = pk;
                    if (w == 0) dq.AddFirst(new Pt(nx, ny)); else dq.AddLast(new Pt(nx, ny));
                    if (other == null && added.Add(nk)) o.Add(new Pt(nx, ny));
                }
            }
            if (cost != null)
            {
                cost[start] = 0;
                foreach (var t in o) cost[t.Y * N + t.X] = dist[t.Y * N + t.X];
            }
            return o;
        }

        /// <summary>Bant karesinin işaret türü (<see cref="Hazards"/>): okun yönü kuzey, doğu, güney, batı.</summary>
        static string BeltMark(int belt) => belt == 1 ? "belt_n" : belt == 2 ? "belt_e" : belt == 3 ? "belt_s" : "belt_w";

        /// <summary>
        /// Yürüyen yollar: ara odada bir, hedef odada iki bant (1 kare geniş, düz). Birincisi içeri akar (girişten uzaklık artar), ikincisi
        /// onun tersine, çıkışa (uzaklık azalır) ve birincinin yanında olmayı yeğler. Bant geçit, menfez, kablo ve kopya dolabının uyanma
        /// karelerine girmez; çıkışlara bitişik değildir; birimli kareye de konabilir (bant nesne değil). Koşullar kademe kademe gevşer
        /// (5–3 kare, girişe yakınlık, yol boyunca olma); birincisi bulunamazsa şart kurulmaz. Kareler zemin kaldığı için kaçış güvencesi
        /// gerekmez; RNG çekilmez.
        /// </summary>
        static bool SetupBelts(BState B, Pt tg)
        {
            var room = B.Room ?? B.PlanRoom;
            int want = room != null && room.Type == RoomType.Target ? 2 : 1;
            var dist = ExitSteps(B);
            var path = TargetPath(B, tg);
            var spawn = SpawnerSides(B);
            bool Ok(int x, int y, int tier)
            {
                if (!Inb(x, y)) return false;
                var c = CellAt(B, x, y);
                if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Belt != 0 || dist[y, x] < 0) return false;
                if (spawn.Contains(y * N + x)) return false;
                // Çıkışlara ve komşularına olay karesi konmaz (EventSetup kuralı; her kademede)
                if (ExitDist(B, x, y) < 2) return false;
                // İleri geçide bitişik değil (kapıdaki kareler serbest kalır)
                foreach (var d in Dirs) if (Inb(x + d[0], y + d[1]) && CellAt(B, x + d[0], y + d[1]).Door == 2) return false;
                return true;
            }
            // Düz bir dizi: (x, y)'den dir yönünde len kare; inward: girişten uzaklık her adımda 1 artar (+1) ya da azalır (−1), 0: serbest
            List<Pt> Run(int x, int y, int dir, int len, int tier, int slope)
            {
                var o = new List<Pt>();
                for (int k = 0; k < len; k++)
                {
                    int cx = x + Dirs[dir][0] * k, cy = y + Dirs[dir][1] * k;
                    if (!Ok(cx, cy, tier)) return null;
                    if (slope != 0 && k > 0 && dist[cy, cx] != dist[o[k - 1].Y, o[k - 1].X] + slope) return null;
                    o.Add(new Pt(cx, cy));
                }
                return o;
            }
            List<Pt> first = null;
            int firstDir = 0;
            for (int tier = 0; tier < 3 && first == null; tier++)
                for (int len = 5; len >= (tier < 2 ? 3 : 2) && first == null; len--)
                {
                    double best = double.NegativeInfinity;
                    foreach (var t in AllTiles())
                        for (int dir = 0; dir < 4; dir++)
                        {
                            var run = Run(t.X, t.Y, dir, len, tier, tier == 0 ? 1 : 0);
                            if (run == null) continue;
                            var end = run[run.Count - 1];
                            // Gevşek kademelerde yön hedefe doğru olmalı (uzaklık artmalı)
                            if (tier > 0 && dist[end.Y, end.X] <= dist[run[0].Y, run[0].X]) continue;
                            double sc = run.Count(r => path.Contains(Key(r))) * 2 - Dist(end, tg) * 0.1;
                            if (sc > best) { best = sc; first = run; firstDir = dir; }
                        }
                }
            if (first == null) return false;
            foreach (var r in first) CellAt(B, r.X, r.Y).Belt = firstDir + 1;
            if (want < 2) return true;
            // İkinci bant: birincinin tersine (çıkışa) akar; birincinin yanında olmayı yeğler, ona değmesi gerekmez; bulunamazsa tek bant
            var firstKeys = new HashSet<int>(first.Select(Key));
            List<Pt> second = null;
            int secondDir = 0;
            for (int tier = 0; tier < 3 && second == null; tier++)
                for (int len = 5; len >= (tier < 2 ? 3 : 2) && second == null; len--)
                {
                    double best = double.NegativeInfinity;
                    foreach (var t in AllTiles())
                        {
                            // Zıt yön (birincinin tersi); çıkışa akar
                            int dir = (firstDir + 2) % 4;
                            var run = Run(t.X, t.Y, dir, len, tier, tier == 0 ? -1 : 0);
                            if (run == null) continue;
                            var end = run[run.Count - 1];
                            if (tier > 0 && dist[end.Y, end.X] >= dist[run[0].Y, run[0].X]) continue;
                            int beside = run.Count(r => Dirs.Any(d => firstKeys.Contains((r.Y + d[1]) * N + r.X + d[0])));
                            double sc = beside * 2 + run.Count(r => path.Contains(Key(r)));
                            if (sc > best) { best = sc; second = run; secondDir = dir; }
                        }
                }
            if (second != null) foreach (var r in second) CellAt(B, r.X, r.Y).Belt = secondDir + 1;
            return true;
        }
    }
}
