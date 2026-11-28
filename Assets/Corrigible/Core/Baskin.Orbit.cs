using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Mars finali (Docs/MARS-FINALI-TASARIMI.md §4): yörünge istasyonunun şartı <b>Ağırlıksızlık ve fırtına</b> ("yorunge"). Tek olay
    /// kimliği iki kuralı birlikte taşır. <b>Ağırlıksızlık:</b> itilen birim çarpana dek süzülür (kural yeri <see cref="Push"/>; çekmeler
    /// süzülmez; itme döngüleri ilk itmede durur). <b>Güneş fırtınası:</b> 3., 6. ve 9. turun sonunda (son tur hariç) siperde
    /// (<see cref="Cell.Shelter"/>) durmayan her birim 1 olay hasarı alır (<see cref="EndStorm"/>). Kurulum ara ve hedef odaya iki siper
    /// çifti koyar (<see cref="SetupShelters"/>); RNG çekmez, duvar değiştirmez, kademeden bağımsızdır. Kimlik yalnız Mars'ın planından ve
    /// emrinden gelir; giriş odasında, örnek tahtada ve savunmada (olay durumu yok) etkisizdir.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Ağırlıksızlık açık mı (Mars'ın ara ve hedef odası).</summary>
        public static bool Weightless(BState B) => B != null && B.Ev != null && B.Ev.Id == "yorunge";

        /// <summary>Güneş fırtınası bu turun sonunda vurur mu: üçün katı turlar, son tur hariç.</summary>
        static bool StormAt(BState B, int t) => Is(B, "yorunge") && t % 3 == 0 && t >= 3 && t < B.MaxTurns;

        /// <summary>Siper karesi mi (fırtına vurmaz). Olay yoksa false.</summary>
        public static bool InShelter(BState B, int x, int y) => Weightless(B) && Inb(x, y) && CellAt(B, x, y).Shelter;

        /// <summary>
        /// Siperleri kurar: girişin üç adım yakınına bir, hedefin üç kare yakınına bir siper çifti (yan yana iki zemin karesi; doğu ya da
        /// güney komşusu). Zemin (kablo değil), nesnesiz, geçit, menfez, uyanma karesi ve çıkış değil; girişten yürünür. Puan: iki karenin
        /// kapalı yanları (duvar, nesne, tahta dışı; oyuk gibi), sonra çapaya yakınlık. İki çift birbirine değmez; ikinci çift bulunamazsa
        /// tek çift kalır. Hiç çift bulunamazsa şart kurulmaz.
        /// </summary>
        static bool SetupShelters(BState B, Pt tg)
        {
            var steps = MaskedSteps(B, null);
            var spawn = SpawnerSides(B);
            var targets = TargetsLeft(B).Select(g => new Pt(g.X, g.Y)).ToList();
            if (targets.Count == 0) targets.Add(tg);
            bool Shut(int x, int y) => !Inb(x, y) || CellAt(B, x, y).T == "wall" || (CellAt(B, x, y).O != null && CellAt(B, x, y).O.K != MaskKind);
            bool Ok(int x, int y)
            {
                if (!Inb(x, y)) return false;
                var c = CellAt(B, x, y);
                if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Shelter || steps[y, x] < 0) return false;
                if (spawn.Contains(y * N + x) || ExitDist(B, x, y) < 1) return false;
                return !targets.Any(g => Same(g, new Pt(x, y)));
            }
            int Closed(Pt p) => Dirs.Count(d => Shut(p.X + d[0], p.Y + d[1]));
            bool Touches(List<Pt> pair, List<Pt> other) => other != null && pair.Any(a => other.Any(b => Man(a.X, a.Y, b.X, b.Y) <= 1));
            List<Pt> Pick(System.Func<Pt, bool> near, System.Func<Pt, int> anchor, List<Pt> avoid)
            {
                List<Pt> best = null;
                double bs = double.NegativeInfinity;
                foreach (var t in AllTiles())
                    foreach (int dir in new[] { 1, 2 })
                    {
                        var u = new Pt(t.X + Dirs[dir][0], t.Y + Dirs[dir][1]);
                        if (!Ok(t.X, t.Y) || !Ok(u.X, u.Y) || !near(t) || !near(u)) continue;
                        var pair = new List<Pt> { t, u };
                        if (Touches(pair, avoid)) continue;
                        double sc = Closed(t) + Closed(u) - 0.1 * (anchor(t) + anchor(u));
                        if (sc > bs + 1e-9) { bs = sc; best = pair; }
                    }
                return best;
            }
            int TargetMan(Pt p) => targets.Min(g => Man(g.X, g.Y, p.X, p.Y));
            var entry = Pick(p => steps[p.Y, p.X] >= 1 && steps[p.Y, p.X] <= 3, p => steps[p.Y, p.X], null);
            var goal = Pick(p => TargetMan(p) <= 3, TargetMan, entry);
            if (entry == null && goal == null) return false;
            foreach (var p in (entry ?? new List<Pt>()).Concat(goal ?? new List<Pt>())) CellAt(B, p.X, p.Y).Shelter = true;
            return true;
        }

        /// <summary>Güneş fırtınasının olay adımı (<see cref="StormAt"/>): siper dışındaki her birim (tarafa bakmaz; aygıt da) 1 hasar
        /// alır; plaka ve buz kabuğu karşılar, olay hasarı tavanı geçerli. Fx "ev"/"firtina" (tahta), birim başına "ev"/"firtina_vur".</summary>
        static void EndStorm(BState B, int t)
        {
            if (!StormAt(B, t)) return;
            AddFx(B, new Fx { K = "ev", Obj = "firtina", X = -1, Y = -1 });
            Say(B, Loc.T("Güneş fırtınası istasyonu dövdü: siperde olmayan herkes hasar aldı."), "sys");
            foreach (var u in B.Units.Where(OnBoard).ToList())
            {
                if (CellAt(B, u.X, u.Y).Shelter) continue;
                AddFx(B, new Fx { K = "ev", Obj = "firtina_vur", X = u.X, Y = u.Y, Unit = u.Id });
                Hurt(B, u, 1, Loc.T("güneş fırtınası"));
            }
        }

        /// <summary>Fırtınanın işaretleri: siper kalıcı işaret; fırtına turunda "FIRTINA 1", önceki turda "FIRTINA 2" (ilk siper
        /// karesinde). Birim uyarıları Forecast'tan gelir.</summary>
        static void StormHazards(BState pre, bool step, int t, HazardView hv)
        {
            string label = !step ? null : StormAt(pre, t) ? Loc.F("FIRTINA {0}", 1) : StormAt(pre, t + 1) ? Loc.F("FIRTINA {0}", 2) : null;
            bool first = true;
            foreach (var p in AllTiles())
            {
                if (!CellAt(pre, p.X, p.Y).Shelter) continue;
                hv.Marks.Add(new HazardMark { X = p.X, Y = p.Y, Kind = "shelter", Label = first ? label : null });
                first = false;
            }
        }
    }
}
