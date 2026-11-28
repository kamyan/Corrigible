using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Bina şartları beşinci aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9), TESSEL'in konteyner limanı: <b>İstif</b>
    /// ("istif"). İki işaretli iniş yeri (<see cref="EvState.P"/>, <see cref="EvState.Q"/>; aynı doğrultuda) ve tek konteyner: iki yer de
    /// <see cref="Cell.Shelf"/> bayraklıdır, konteyner bayraklı duvardır (rafın kalıbı: yalnız T yer değiştirir). <see cref="EvState.Mode"/>
    /// konteynerin yeri (0 P'de, 1 Q'da). Vinç çift turların sonunda (<see cref="StackAt"/>) konteyneri öbür yere taşır
    /// (<see cref="EndStack"/>): kaçış güvencesi tutmazsa sıkışır; iniş yerinde nesne varsa bekler; orada duran birim 1 hasar alır ve
    /// gidiş yönünde bir kare itilir (çarpma ve zincir yok), yatan gövde ve yük hasarsız kayar; itilemezse vinç bekler. Konteyner dinamitle
    /// ve lokumla yıkılmaz (<see cref="IsContainer"/>, savunmada da). RNG yok. Kimlik yalnız tesis planından ve emrinden gelir; örnek tahtada yok.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>İstif takvimi (kabinin: çift turlar, 2. turdan, son iki turda değil; 6 turda 2, 4; 10 turda 2…8). Konteyner yıkıldıysa
        /// (Stop: izden ya da dönüşten gelen moloz) vinç durur.</summary>
        static bool StackAt(BState B, int t) => Is(B, "istif") && !B.Ev.Stop && t % 2 == 0 && t >= 2 && t < B.MaxTurns - 1;

        /// <summary>Konteyner karesi mi: istif tahtasında Shelf bayraklı duvar. Olay durumu yoksa (savunma) odanın şartına bakılır. Dinamit (dönek
        /// Madenci dahil), lokum ve sunum (kart başlığı; alt satır boş kalır) buradan okur.</summary>
        public static bool IsContainer(BState B, int x, int y)
        {
            if (B == null || !Inb(x, y)) return false;
            var c = CellAt(B, x, y);
            if (c.T != "wall" || !c.Shelf) return false;
            return B.Ev != null ? B.Ev.Id == "istif" : B.Room?.Event == "istif";
        }

        /// <summary>Konteynerin şimdiki yeri ve sıradaki iniş yeri; gidiş yönü kalkılan yerden inişe birim vektör.</summary>
        static Pt StackFrom(EvState ev) => ev.Mode == 0 ? ev.P : ev.Q;
        static Pt StackLand(EvState ev) => ev.Mode == 0 ? ev.Q : ev.P;
        static int[] StackDir(EvState ev)
        {
            Pt a = StackFrom(ev), b = StackLand(ev);
            return new[] { Sign(b.X - a.X), Sign(b.Y - a.Y) };
        }

        static bool LyingAt(BState B, int x, int y) => B.Units.Any(b => LyingBody(b) && b.X == x && b.Y == y);

        /// <summary>Karede ayakta birim, yatan gövde ya da yerdeki yük var mı.</summary>
        static bool StackOccupied(BState B, Pt p) => UnitAt(B, p.X, p.Y) != null || LyingAt(B, p.X, p.Y) || B.CargoX == p.X && B.CargoY == p.Y;

        /// <summary>Kare duvar olsa kaçış güvencesi tutar mı (rafın ShelfSafe'i, tek kare).</summary>
        static bool StackSafe(BState B, Pt at, int[,] before)
        {
            var c = CellAt(B, at.X, at.Y);
            string was = c.T;
            c.T = "wall";
            bool ok = ExitSafe(B, before);
            c.T = was;
            return ok;
        }

        /// <summary>İtme karesi uyar mı: tahta içi, duvar ve nesne yok (kablo olur: CableHurt), geçit ve menfez değil, ayakta birim, yatan
        /// gövde ve yük yok, konteyner indikten sonra çıkışa bağlı (<paramref name="after"/>).</summary>
        static bool ShoveFits(BState B, int x, int y, int[,] after)
        {
            if (!Passable(B, x, y) || after[y, x] < 0) return false;
            var c = CellAt(B, x, y);
            if (c.Door != 0 || c.Vent != 0 || UnitAt(B, x, y) != null || B.CargoX == x && B.CargoY == y) return false;
            return !LyingAt(B, x, y);
        }

        /// <summary>
        /// İki iniş yerini kurar (SetupShelf/ShelfSafe kalıbı): P ile Q aynı satırda ya da sütunda, aralarında 2–4 kare (uzaklık 3–5); ikisi
        /// de nesnesiz, birimsiz zemin, geçit ve menfez değil, girişe en az 2, hedefe bitişik değil, kanonik x 1..6; iki konumda da kaçış
        /// güvencesi tutar. Kademe 0: iki itme karesi (Q+d, P−d) açık, iki yer de uyanma karesi değil; kademe 1: itme ve uyanma serbest;
        /// kademe 2: uzaklık 2'den, kanonik x 1..7. Puan: Q hedef yolundaysa +10, hedefe yakınlık −0,1·uzaklık; eşitlikte AllTiles, Dirs ve
        /// uzaklık sırası. Konteyner P'de başlar (Mode 0), ilk taşıma P→Q. RNG çekmez.
        /// </summary>
        static bool SetupStack(BState B, Pt tg)
        {
            var before = ExitSteps(B);
            var path = TargetPath(B, tg);
            var spawn = SpawnerSides(B);
            bool Open(int x, int y) => Passable(B, x, y) && CellAt(B, x, y).Door == 0 && CellAt(B, x, y).Vent == 0;
            for (int tier = 0; tier < 3; tier++)
            {
                int hiX = tier < 2 ? 6 : 7, minGap = tier < 2 ? 3 : 2;
                bool Spot(Pt t)
                {
                    if (!Inb(t.X, t.Y)) return false;
                    var c = CellAt(B, t.X, t.Y);
                    return c.T == "floor" && c.O == null && c.Door == 0 && c.Vent == 0 && UnitAt(B, t.X, t.Y) == null
                        && ExitDist(B, t.X, t.Y) >= 2 && Dist(t, tg) > 1 && CanonX(B, t) >= 1 && CanonX(B, t) <= hiX
                        && (tier > 0 || !spawn.Contains(Key(t)));
                }
                Pt? bp = null, bq = null;
                double bs = double.NegativeInfinity;
                foreach (var p in AllTiles())
                {
                    if (!Spot(p) || !StackSafe(B, p, before)) continue;
                    foreach (var d in Dirs)
                        for (int k = minGap; k <= 5; k++)
                        {
                            var q = new Pt(p.X + d[0] * k, p.Y + d[1] * k);
                            if (!Spot(q)) continue;
                            if (tier == 0 && (!Open(q.X + d[0], q.Y + d[1]) || !Open(p.X - d[0], p.Y - d[1]))) continue;
                            if (!StackSafe(B, q, before)) continue;
                            double sc = (path.Contains(Key(q)) ? 10 : 0) - 0.1 * Dist(q, tg);
                            if (sc > bs) { bs = sc; bp = p; bq = q; }
                        }
                }
                if (bp == null) continue;
                B.Ev.P = bp.Value; B.Ev.Q = bq.Value; B.Ev.Mode = 0;
                var cp = CellAt(B, bp.Value.X, bp.Value.Y);
                cp.T = "wall"; cp.Shelf = true;
                CellAt(B, bq.Value.X, bq.Value.Y).Shelf = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Vincin olay adımı. Sıra: (1) konteyner taşınmış hâlde kaçış güvencesi tutmazsa sıkışır; iniş yerinde nesne (kalas, tel, hurda)
        /// varsa bekler (kimse hasar almaz). (2) Ayaktaki birim 1 hasar alır (olay hasarı, tavan; iki dalda da). (3) Hasardan sonra iniş
        /// yeri yeniden okunur: ölen aygıtın hurdası beklemek demektir; kalan birim, yatan gövdeler ve yük gidiş yönündeki kareye itilir:
        /// birim cıvatalıysa ya da kare uymuyorsa (<see cref="ShoveFits"/>) vinç bekler. Birim çarpmasız bir kare kayar (kabloda CableHurt;
        /// tavan ikinci hasarı keser), gövde ve yük hasarsız. (4) Konteyner iner, Mode değişir. Bekleyen vinç sonraki takvim turunda yeniden dener.
        /// </summary>
        static void EndStack(BState B, int t)
        {
            if (!StackAt(B, t)) return;
            var ev = B.Ev;
            Pt from = StackFrom(ev), land = StackLand(ev);
            var d = StackDir(ev);
            Cell fc = CellAt(B, from.X, from.Y), lc = CellAt(B, land.X, land.Y);
            // Konteyner yerinde değilse (izden gelen moloz) vinç durur: yeni konteyner yaratılmaz
            if (fc.T != "wall") { ev.Stop = true; return; }
            var before = ExitSteps(B);
            fc.T = "floor"; lc.T = "wall";
            bool safe = ExitSafe(B, before);
            var after = ExitSteps(B);
            fc.T = "wall"; lc.T = "floor";
            if (!safe)
            {
                AddFx(B, new Fx { K = "ev", Obj = "istif_sikisti", X = land.X, Y = land.Y });
                Say(B, Loc.T("Vinç sıkıştı: konteyner bu evre taşınmadı."), "sys");
                return;
            }
            if (lc.O != null) { StackWait(B, land, Loc.T("Vinç bekledi: iniş yeri kapalı.")); return; }
            var u = UnitAt(B, land.X, land.Y);
            if (u != null) EventHurt(B, u, Loc.T("konteyner"));
            // §B.9 şartı: iniş yerinde ölen aygıt hurda bırakabilir (GadgetDown)
            if (lc.O != null) { StackWait(B, land, Loc.T("Vinç bekledi: iniş yeri kapalı.")); return; }
            u = UnitAt(B, land.X, land.Y);
            var bodies = B.Units.Where(b => LyingBody(b) && b.X == land.X && b.Y == land.Y).ToList();
            bool cargo = B.CargoX == land.X && B.CargoY == land.Y;
            if (u != null || bodies.Count > 0 || cargo)
            {
                int nx = land.X + d[0], ny = land.Y + d[1];
                if (u != null && Bolted(B, u))
                {
                    BoltHold(B, u);
                    StackWait(B, land, Loc.T("Vinç bekledi: iniş yerindeki itilemedi."));
                    return;
                }
                if (!ShoveFits(B, nx, ny, after)) { StackWait(B, land, Loc.T("Vinç bekledi: iniş yerindeki itilemedi.")); return; }
                if (u != null)
                {
                    AddFx(B, new Fx { K = "push", X = u.X, Y = u.Y, Dx = d[0], Dy = d[1], Unit = u.Id });
                    u.X = nx; u.Y = ny;
                    CableHurt(B, u);
                }
                foreach (var b in bodies)
                {
                    AddFx(B, new Fx { K = "slide", X = land.X, Y = land.Y, Dx = d[0], Dy = d[1], N = 1, Unit = b.Id, Obj = "body" });
                    b.X = nx; b.Y = ny;
                }
                if (cargo)
                {
                    AddFx(B, new Fx { K = "slide", X = land.X, Y = land.Y, Dx = d[0], Dy = d[1], N = 1, Obj = "cargo" });
                    B.CargoX = nx; B.CargoY = ny;
                }
            }
            fc.T = "floor"; lc.T = "wall";
            ev.Mode = 1 - ev.Mode;
            // Rafın kalıbı: (X, Y) duvara dönen kare, (Dx, Dy) zemine dönen kare
            AddFx(B, new Fx { K = "ev", Obj = "istif", X = land.X, Y = land.Y, Dx = from.X, Dy = from.Y });
            Say(B, Loc.T("Vinç konteyneri öbür işaretli yere taşıdı."), "sys");
        }

        static void StackWait(BState B, Pt land, string say)
        {
            AddFx(B, new Fx { K = "ev", Obj = "istif_bekle", X = land.X, Y = land.Y });
            Say(B, say, "sys");
        }

        /// <summary>
        /// İstifin işaretleri: konteyner ("container", çizimsiz), boş iniş yeri ("crane_spot"); taşıma turunda iniş yeri "crane_land"
        /// ("VİNÇ 1") ya da vinç bekleyecekse "crane_wait" ("VİNÇ BEKLER"); iniş yerinde biri varsa itme oku ("shove"; Hit: itilmez).
        /// Sonuç olay adımının kopyasından (<paramref name="post"/>): ok ve etiket uygulanacak olanla hep aynı.
        /// </summary>
        static void StackHazards(BState pre, BState post, bool move, HazardView hv)
        {
            var ev = pre.Ev;
            Pt box = StackFrom(ev), land = StackLand(ev);
            hv.Marks.Add(new HazardMark { X = box.X, Y = box.Y, Kind = "container" });
            if (!move || post == null) { hv.Marks.Add(new HazardMark { X = land.X, Y = land.Y, Kind = "crane_spot" }); return; }
            bool lands = post.FxList.Any(f => f.K == "ev" && f.Obj == "istif");
            hv.Marks.Add(new HazardMark { X = land.X, Y = land.Y, Kind = lands ? "crane_land" : "crane_wait",
                Label = lands ? Loc.F("VİNÇ {0}", 1) : Loc.T("VİNÇ BEKLER") });
            if (!StackOccupied(pre, land)) return;
            var d = StackDir(ev);
            bool pushed = post.FxList.Any(f => (f.K == "push" || f.K == "slide") && f.X == land.X && f.Y == land.Y);
            hv.Lines.Add(new HazardLine { X = land.X, Y = land.Y, X2 = land.X + d[0], Y2 = land.Y + d[1], Kind = "shove", Hit = !pushed });
        }
    }
}
