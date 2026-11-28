using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Bina şartları dördüncü aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9), HEADWATER'ın kereste fabrikası:
    /// <b>Yangın</b> ("kereste"). Kereste yığını nesnedir (atışı keser, yürünmez, siper). Atış, alev ya da patlama değen yığın
    /// tutuşur (<see cref="Kindle"/>; gazın <see cref="Fire"/> kancası), sonraki turun olay adımında yanıp kalkar
    /// (<see cref="EndLumber"/>): siper bir tur sonra yok olur, yol yalnız açılır. EMP, sabotaj, koşu darbesi, çarpma, kanca ve dinamit
    /// ateş değildir (yığın darbe almaz; <see cref="EventObjectHit"/>). Olay adımında tutuşma yoktur, zincir de yoktur; hasar ve RNG
    /// yok. Varilin kalıbı: <see cref="EvState.Fuses"/> bütün yığınları tutar (Due 0 = tutuşmadı). Kimlik yalnız tesis planından ve
    /// emrinden gelir; örnek tahtada ve savunmada (olay durumu yok) yığın sıradan 1 canlı nesnedir.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Plan sayısı: ara odada 3, hedef odada 4 yığın (varilin 3'ü gibi plan sabiti; plan dengeden bağımsız).</summary>
        const int LumberMiddle = 3, LumberTarget = 4;

        /// <summary>Ateş (atış, alev, patlama) değen tutuşmamış yığını tutuşturur: bir tur sonra yanar. Olay adımında işlemez (zincir yok).</summary>
        static void Kindle(BState B, int x, int y)
        {
            if (!Is(B, "kereste") || B.InEvent || !Inb(x, y) || CellAt(B, x, y).O?.K != "kereste") return;
            var f = B.Ev.Fuses.FirstOrDefault(t => t.X == x && t.Y == y);
            if (f == null || f.Due != 0) return;
            f.Due = B.Turn + 1;
            AddFx(B, new Fx { K = "ev", Obj = "kereste_tutus", X = x, Y = y });
            Say(B, Loc.T("Kereste yığını tutuştu: bir tur sonra yanıp yok olacak."), "sys");
        }

        /// <summary>
        /// Yığınları kurar: ara odada 3, hedefte 4. Zemin, nesnesiz, birimsiz, geçit, menfez, uyanma karesi ve çıkışlara (ve komşularına)
        /// değil; hedefe ve sivile bitişik değil. İlk iki kademede hedef yolunun yanında (üstünde değil), ileri geçide bitişik değil ve
        /// odanın orta bandında; yığınlar arası en az 3 (ikinci kademeden 2). Yolu kapatan yığın konmaz (<see cref="ExitSafe"/>). Siper
        /// puanı: yol yanı, açık kare, hedefe yakınlık. İlk iki kademe tam sayı ister; son kademe en az bir yığınla kurar. RNG çekmez.
        /// </summary>
        static bool SetupLumber(BState B, Pt tg)
        {
            var room = B.Room ?? B.PlanRoom;
            int want = room != null && room.Type == RoomType.Target ? LumberTarget : LumberMiddle;
            var before = ExitSteps(B);
            var path = TargetPath(B, tg);
            var spawn = SpawnerSides(B);
            bool Side(Pt p) => Dirs.Any(d => path.Contains(Key(new Pt(p.X + d[0], p.Y + d[1]))));
            for (int tier = 0; tier < 3; tier++)
            {
                var cands = new List<Pt>();
                foreach (var t in AllTiles())
                {
                    var c = CellAt(B, t.X, t.Y);
                    if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || UnitAt(B, t.X, t.Y) != null || ExitDist(B, t.X, t.Y) < 2 || spawn.Contains(Key(t))) continue;
                    if (tier < 2 && (CanonX(B, t) < 2 || CanonX(B, t) > 6 || path.Contains(Key(t)) || !Side(t))) continue;
                    if (tier < 2 && Dirs.Any(d => Inb(t.X + d[0], t.Y + d[1]) && CellAt(B, t.X + d[0], t.Y + d[1]).Door == 2)) continue;
                    if (Dirs.Any(d => Inb(t.X + d[0], t.Y + d[1]) && CellAt(B, t.X + d[0], t.Y + d[1]).O is Obj o && (IsTarget(o.K) || o.K == "civ"))) continue;
                    cands.Add(t);
                }
                // Siper: yol yanı önce, açık kare (geçilebilir komşu) önce, hedefe yakın; OrderBy kararlı → eşitlikte y, x sırası
                var order = cands.OrderByDescending(p => (Side(p) ? 10 : 0) + Dirs.Count(d => Passable(B, p.X + d[0], p.Y + d[1])) - 0.1 * Dist(p, tg)).ToList();
                var pick = new List<Fuse>();
                foreach (var p in order)
                {
                    if (pick.Count >= want) break;
                    if (pick.Any(q => Man(q.X, q.Y, p.X, p.Y) < (tier == 0 ? 3 : 2))) continue;
                    CellAt(B, p.X, p.Y).O = NewObj("kereste", 1);
                    if (!ExitSafe(B, before)) { CellAt(B, p.X, p.Y).O = null; continue; }
                    pick.Add(new Fuse { X = p.X, Y = p.Y });
                }
                if (pick.Count == 0 || tier < 2 && pick.Count < want)
                {
                    foreach (var f in pick) CellAt(B, f.X, f.Y).O = null;
                    continue;
                }
                B.Ev.Fuses = pick;
                return true;
            }
            return false;
        }

        /// <summary>Yangının olay adımı: süresi gelen tutuşmuş yığın yanar ve kalkar (hasar yok; olay adımında yeni tutuşma yok).</summary>
        static void EndLumber(BState B, int t)
        {
            foreach (var f in B.Ev.Fuses.Where(f => f.Due != 0 && f.Due <= t).ToList())
            {
                B.Ev.Fuses.Remove(f);
                if (CellAt(B, f.X, f.Y).O?.K == "kereste") CellAt(B, f.X, f.Y).O = null;
                AddFx(B, new Fx { K = "ev", Obj = "kereste_yan", X = f.X, Y = f.Y });
                Say(B, Loc.T("Kereste yığını yandı."), "sys");
            }
        }
    }
}
