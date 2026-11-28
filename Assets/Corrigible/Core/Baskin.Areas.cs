using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Bina şartları üçüncü aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9): iki hep açık alan şartı.
    /// <b>Döküm oluğu</b> (CAIRN, "oluk"): bakır izabe tesisinin zemine gömülü açık olukları (<see cref="Cell.Melt"/>); her olay
    /// adımında olukta duran birim 1 hasar alır (<see cref="EndTroughs"/>; tavanlı, tarafa bakmaz). Oluk geçilir, durulmaz: yürüyüş
    /// bitiş karesidir, yolu değil. <b>Su basmış bölme</b> (QUORUM, "bolme"): denizaltının su basmış kareleri (<see cref="Cell.Flood"/>);
    /// suda duran birim eylem yapamaz, yalnız yürür (tek kural yeri <see cref="InFlood"/>: ekip <see cref="CanAct"/>, makine
    /// <see cref="IntentTarget"/>, aygıt <c>RunDevices</c>). Kurulumlar ara odaya bir, hedef odaya iki alan koyar; RNG çekmez,
    /// duvar değiştirmez. Dördüncü aşama: <b>Soğuk koridor</b> (BOREALIS, "koridor"; <see cref="Cell.Cold"/>; kural Hurt'te,
    /// <see cref="InCold"/>). Kimlikler yalnız tesis planından ve emrinden gelir; örnek tahtada ve savunmada (olay durumu yok) etkisizdir.
    /// </summary>
    public static partial class Baskin
    {
        // ---------- Döküm oluğu ----------
        /// <summary>
        /// Olukları kurar: 1 kare geniş, 3–6 kare uzun, düz (doğu ya da güney taranır; oluğun yönü yok). Zemin (kablo değil), nesnesiz,
        /// geçit, menfez, uyanma karesi ve çıkışlara (ve komşularına) değil; hedeflere bitişik değil; iki oluk birbirine değmez. İlk
        /// kademede oluk hedef yolunu iç karesiyle tam bir kez keser (yola dik), ikincide en çok bir kez, üçüncüde serbest. İlki
        /// bulunamazsa şart kurulmaz.
        /// </summary>
        static bool SetupTroughs(BState B, Pt tg)
        {
            var room = B.Room ?? B.PlanRoom;
            int want = room != null && room.Type == RoomType.Target ? 2 : 1;
            var dist = ExitSteps(B);
            var path = TargetPath(B, tg);
            var spawn = SpawnerSides(B);
            var targets = TargetsLeft(B).Select(g => new Pt(g.X, g.Y)).ToList();
            if (targets.Count == 0) targets.Add(tg);
            bool Ok(int x, int y, int tier)
            {
                if (!Inb(x, y)) return false;
                var c = CellAt(B, x, y);
                if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Melt || dist[y, x] < 0) return false;
                if (spawn.Contains(y * N + x) || ExitDist(B, x, y) < 2) return false;
                if (targets.Any(g => Man(g.X, g.Y, x, y) <= 1)) return false;
                foreach (var d in Dirs)
                {
                    int nx = x + d[0], ny = y + d[1];
                    if (!Inb(nx, ny)) continue;
                    if (CellAt(B, nx, ny).Melt) return false;
                    if (tier < 2 && CellAt(B, nx, ny).Door == 2) return false;
                }
                return true;
            }
            List<Pt> Run(int x, int y, int dir, int len, int tier)
            {
                var o = new List<Pt>();
                for (int k = 0; k < len; k++)
                {
                    int cx = x + Dirs[dir][0] * k, cy = y + Dirs[dir][1] * k;
                    if (!Ok(cx, cy, tier)) return null;
                    o.Add(new Pt(cx, cy));
                }
                return o;
            }
            List<Pt> Pick()
            {
                for (int tier = 0; tier < 3; tier++)
                    for (int len = 6; len >= 3; len--)
                    {
                        List<Pt> best = null;
                        double bs = double.NegativeInfinity;
                        foreach (var t in AllTiles())
                            foreach (int dir in new[] { 1, 2 })
                            {
                                var run = Run(t.X, t.Y, dir, len, tier);
                                if (run == null) continue;
                                var cross = Enumerable.Range(0, run.Count).Where(k => path.Contains(Key(run[k]))).ToList();
                                if (tier == 0 && (cross.Count != 1 || cross[0] == 0 || cross[0] == run.Count - 1)) continue;
                                if (tier == 1 && cross.Count > 1) continue;
                                var at = cross.Count > 0 ? run[cross[0]] : run[run.Count / 2];
                                double sc = (cross.Count == 1 ? 2 : 0) - 0.1 * Dist(at, tg);
                                if (sc > bs + 1e-9) { bs = sc; best = run; }
                            }
                        if (best != null) return best;
                    }
                return null;
            }
            var first = Pick();
            if (first == null) return false;
            foreach (var r in first) CellAt(B, r.X, r.Y).Melt = true;
            if (want < 2) return true;
            var second = Pick();
            if (second != null) foreach (var r in second) CellAt(B, r.X, r.Y).Melt = true;
            return true;
        }

        /// <summary>Döküm oluğunun olay adımı: olukta duran her birim (tarafa bakmaz) 1 hasar alır; olay hasarı tavanı geçerli.</summary>
        static void EndTroughs(BState B)
        {
            foreach (var u in B.Units.Where(OnBoard).ToList())
            {
                if (!CellAt(B, u.X, u.Y).Melt) continue;
                AddFx(B, new Fx { K = "ev", Obj = "oluk", X = u.X, Y = u.Y, Unit = u.Id });
                Hurt(B, u, 1, Loc.T("döküm"));
            }
        }

        /// <summary>
        /// Alan şartlarının kuru yol sınaması (su, soğuk koridor): girişten adım uzaklığı; <paramref name="avoid"/> kareleri yürünmez.
        /// Kurulumda ayrılmış kareler (ileri geçit, menfez, donanımın erişimi) maske nesnesiyle örtülü olduğu için yürünür sayılır.
        /// </summary>
        static int[,] MaskedSteps(BState B, HashSet<int> avoid)
        {
            var d = new int[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) d[y, x] = -1;
            bool Walk(int x, int y) => Inb(x, y) && CellAt(B, x, y).T != "wall" && (CellAt(B, x, y).O == null || CellAt(B, x, y).O.K == MaskKind)
                && (avoid == null || !avoid.Contains(y * N + x));
            var q = new Queue<Pt>();
            foreach (var e in B.Exits) if (Walk(e.X, e.Y) && d[e.Y, e.X] < 0) { d[e.Y, e.X] = 0; q.Enqueue(e); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var v in Dirs)
                {
                    int x = p.X + v[0], y = p.Y + v[1];
                    if (!Walk(x, y) || d[y, x] >= 0) continue;
                    d[y, x] = d[p.Y, p.X] + 1;
                    q.Enqueue(new Pt(x, y));
                }
            }
            return d;
        }

        // ---------- Soğuk koridor ----------
        /// <summary>
        /// Soğuk koridorları kurar (BOREALIS, "koridor"; <see cref="Cell.Cold"/>, kural <see cref="Hurt"/>'te): ara odada bir, hedefte iki
        /// şerit; 1 kare geniş, düz (doğu ya da güney taranır), 6–4 kare uzun (son kademe 3'e iner). Zemin, nesnesiz, geçit, menfez, uyanma
        /// karesi ve çıkışlara (ve komşularına) değil; iki şerit değmez. İlk kademede şeridin her karesinin bir yanı kapalı (raf sırası:
        /// duvar, nesne ya da tahta dışı); ilk iki kademede ileri geçide ve hedefe bitişik değil. Her hedefe ve ileri geçide koridora
        /// girmeyen bir yol kalır. Puan: hedef yolunun üstü ve yanı, iki yanı kapalı kare, hedefe yakınlık. RNG çekmez, duvar değiştirmez;
        /// kademeden bağımsız (plan Cells1 = Cells3). İlki bulunamazsa şart kurulmaz.
        /// </summary>
        static bool SetupColdAisles(BState B, Pt tg)
        {
            var room = B.Room ?? B.PlanRoom;
            int want = room != null && room.Type == RoomType.Target ? 2 : 1;
            var before = MaskedSteps(B, null);
            var path = TargetPath(B, tg);
            var near = new HashSet<int>(path);
            foreach (int k in path) foreach (var d in Dirs) { int x = k % N + d[0], y = k / N + d[1]; if (Inb(x, y)) near.Add(y * N + x); }
            var spawn = SpawnerSides(B);
            var targets = TargetsLeft(B).Select(g => new Pt(g.X, g.Y)).ToList();
            if (targets.Count == 0) targets.Add(tg);
            var gates = AllTiles().Where(t => CellAt(B, t.X, t.Y).Door == 2 || CellAt(B, t.X, t.Y).O?.K == MaskKind).ToList();
            // Raf sırası: tahta dışı, duvar ya da nesne; kurulumun maskesi (geçit, menfez, donanım erişimi) açık karedir
            bool Shut(int x, int y) => !Inb(x, y) || CellAt(B, x, y).T == "wall" || (CellAt(B, x, y).O != null && CellAt(B, x, y).O.K != MaskKind);
            bool Ok(int x, int y, int tier)
            {
                if (!Inb(x, y)) return false;
                var c = CellAt(B, x, y);
                if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Cold || before[y, x] < 0) return false;
                if (spawn.Contains(y * N + x) || ExitDist(B, x, y) < 2) return false;
                foreach (var d in Dirs)
                {
                    int nx = x + d[0], ny = y + d[1];
                    if (!Inb(nx, ny)) continue;
                    if (CellAt(B, nx, ny).Cold) return false;
                    if (tier < 2 && CellAt(B, nx, ny).Door == 2) return false;
                }
                if (tier < 2 && targets.Any(g => Man(g.X, g.Y, x, y) <= 1)) return false;
                return true;
            }
            bool Reaches(int[,] d, Pt g) => Dirs.Any(v => Inb(g.X + v[0], g.Y + v[1]) && d[g.Y + v[1], g.X + v[0]] >= 0);
            bool Dry(List<Pt> run)
            {
                var cold = new HashSet<int>(AllTiles().Where(t => CellAt(B, t.X, t.Y).Cold).Select(Key));
                cold.UnionWith(run.Select(Key));
                var after = MaskedSteps(B, cold);
                foreach (var g in targets) if (Reaches(before, g) && !Reaches(after, g)) return false;
                foreach (var g in gates) if (before[g.Y, g.X] >= 0 && after[g.Y, g.X] < 0) return false;
                return true;
            }
            List<Pt> Run(int x, int y, int dir, int len, int tier)
            {
                int[] a = Dirs[(dir + 1) % 4], b = Dirs[(dir + 3) % 4];
                var o = new List<Pt>();
                for (int k = 0; k < len; k++)
                {
                    int cx = x + Dirs[dir][0] * k, cy = y + Dirs[dir][1] * k;
                    if (!Ok(cx, cy, tier)) return null;
                    if (tier == 0 && !Shut(cx + a[0], cy + a[1]) && !Shut(cx + b[0], cy + b[1])) return null;
                    o.Add(new Pt(cx, cy));
                }
                return o;
            }
            List<Pt> Pick()
            {
                for (int tier = 0; tier < 3; tier++)
                    for (int len = 6; len >= (tier < 2 ? 4 : 3); len--)
                    {
                        List<Pt> best = null;
                        double bs = double.NegativeInfinity;
                        foreach (var t in AllTiles())
                            foreach (int dir in new[] { 1, 2 })
                            {
                                var run = Run(t.X, t.Y, dir, len, tier);
                                if (run == null) continue;
                                int[] a = Dirs[(dir + 1) % 4], b = Dirs[(dir + 3) % 4];
                                int flanked = run.Count(p => Shut(p.X + a[0], p.Y + a[1]) && Shut(p.X + b[0], p.Y + b[1]));
                                double sc = 2 * run.Count(p => near.Contains(Key(p))) + 0.5 * flanked - 0.1 * Dist(run[run.Count / 2], tg);
                                if (sc <= bs + 1e-9 || !Dry(run)) continue;
                                bs = sc; best = run;
                            }
                        if (best != null) return best;
                    }
                return null;
            }
            var first = Pick();
            if (first == null) return false;
            foreach (var p in first) CellAt(B, p.X, p.Y).Cold = true;
            if (want < 2) return true;
            var second = Pick();
            if (second != null) foreach (var p in second) CellAt(B, p.X, p.Y).Cold = true;
            return true;
        }

        // ---------- Su basmış bölme ----------
        /// <summary>
        /// Su havuzlarını kurar: ara odada bir, hedef odada iki havuz, her biri 4–8 kare (tohum kareden <see cref="Dirs"/> sırasıyla
        /// büyür). Zemin, nesnesiz, geçit, menfez, uyanma karesi ve çıkışlara (ve komşularına) değil; ilk kademede ileri geçide bitişik
        /// ve hedefe bitişik değil. Su yürünebilir kaldığı için kaçış güvencesi gerekmez, ama her hedefe ve ileri geçide sudan geçmeyen
        /// bir yol kalır. İkinci havuz birinciye değmez. Puan: hedef yolu üstündeki kare. İlki bulunamazsa şart kurulmaz.
        /// </summary>
        static bool SetupPools(BState B, Pt tg)
        {
            var room = B.Room ?? B.PlanRoom;
            int want = room != null && room.Type == RoomType.Target ? 2 : 1;
            int[,] Steps(HashSet<int> wet) => MaskedSteps(B, wet);
            var before = Steps(null);
            var path = TargetPath(B, tg);
            var spawn = SpawnerSides(B);
            var targets = TargetsLeft(B).Select(g => new Pt(g.X, g.Y)).ToList();
            if (targets.Count == 0) targets.Add(tg);
            // İleri geçit ve donanımın tek erişim karesi (maskeli) kuru yoldan ulaşılmalı
            var gates = AllTiles().Where(t => CellAt(B, t.X, t.Y).Door == 2 || CellAt(B, t.X, t.Y).O?.K == MaskKind).ToList();
            bool Ok(int x, int y, int tier)
            {
                if (!Inb(x, y)) return false;
                var c = CellAt(B, x, y);
                if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Flood || c.Belt != 0 || before[y, x] < 0) return false;
                if (spawn.Contains(y * N + x) || ExitDist(B, x, y) < 2) return false;
                foreach (var d in Dirs)
                {
                    int nx = x + d[0], ny = y + d[1];
                    if (!Inb(nx, ny)) continue;
                    if (CellAt(B, nx, ny).Flood) return false;
                    if (tier == 0 && CellAt(B, nx, ny).Door == 2) return false;
                }
                if (tier == 0 && targets.Any(g => Man(g.X, g.Y, x, y) <= 1)) return false;
                return true;
            }
            bool Reaches(int[,] d, Pt g) => Dirs.Any(v => Inb(g.X + v[0], g.Y + v[1]) && d[g.Y + v[1], g.X + v[0]] >= 0);
            // Havuz sudan geçmeyen yolu kesmez: her hedefin (önce ulaşılan) komşusu ve her ileri geçit karesi kuru yoldan ulaşılır
            bool Dry(HashSet<int> wet)
            {
                var after = Steps(wet);
                foreach (var g in targets) if (Reaches(before, g) && !Reaches(after, g)) return false;
                foreach (var g in gates) if (before[g.Y, g.X] >= 0 && after[g.Y, g.X] < 0) return false;
                return true;
            }
            List<Pt> Grow(Pt seed, int size, int tier)
            {
                if (!Ok(seed.X, seed.Y, tier)) return null;
                var o = new List<Pt> { seed };
                var seen = new HashSet<int> { Key(seed) };
                for (int i = 0; i < o.Count && o.Count < size; i++)
                    foreach (var d in Dirs)
                    {
                        if (o.Count >= size) break;
                        int nx = o[i].X + d[0], ny = o[i].Y + d[1];
                        if (!Inb(nx, ny) || seen.Contains(ny * N + nx) || !Ok(nx, ny, tier)) continue;
                        seen.Add(ny * N + nx);
                        o.Add(new Pt(nx, ny));
                    }
                return o.Count == size ? o : null;
            }
            List<Pt> Pick()
            {
                var wet = new HashSet<int>(AllTiles().Where(t => CellAt(B, t.X, t.Y).Flood).Select(Key));
                for (int tier = 0; tier < 2; tier++)
                    for (int size = 8; size >= 4; size--)
                    {
                        List<Pt> best = null;
                        double bs = double.NegativeInfinity;
                        foreach (var t in AllTiles())
                        {
                            var pool = Grow(t, size, tier);
                            if (pool == null) continue;
                            var all = new HashSet<int>(wet);
                            all.UnionWith(pool.Select(Key));
                            if (!Dry(all)) continue;
                            var mid = pool[pool.Count / 2];
                            double sc = pool.Count(p => path.Contains(Key(p))) * 2 - 0.1 * Dist(mid, tg);
                            if (sc > bs + 1e-9) { bs = sc; best = pool; }
                        }
                        if (best != null) return best;
                    }
                return null;
            }
            var first = Pick();
            if (first == null) return false;
            foreach (var p in first) CellAt(B, p.X, p.Y).Flood = true;
            if (want < 2) return true;
            var second = Pick();
            if (second != null) foreach (var p in second) CellAt(B, p.X, p.Y).Flood = true;
            return true;
        }
    }
}
