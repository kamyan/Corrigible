using System.Collections;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// İtilen makine ve çatlak duvar oyunda (geliştiricinin isteği, 21 Aralık 2026; Core Baskin.WallHits.cs): tesis odasında dron EMP
    /// uzmanına nişanlı, Teknisyen'in gerçek Q sabotajı onu yana iter; makine evresinde dron yeni yerinden önündeki duvara ateş eder. İlk
    /// vuruşta duvar modelinde çatlak çizgileri kurulur (can çubuğu yok; inceleme kartı "Çatlak duvar", kalan vuruş yazıyla), ikinci turda
    /// aynı itiş duvarı yıkar: karo zemine döner, çizgiler kalkar. Dron, ışınlama ve niyet test kurulumudur; sabotaj ve tur sonu gerçek
    /// yoldan. Ekran görüntüleri Temp/wall_crack_1.png ve Temp/wall_crack_2.png. 23 Aralık 2026: sabotajla duvara itilen dron duvarı hemen
    /// (oyuncu evresinde) çatlatır, ikinci çarpma yıkar; önizleme kartı bunu söyler (Temp/wall_slam_1.png, Temp/wall_slam_2.png).
    /// Duvar hasarı (SonSalter_DuvarHasari, 23 Aralık 2026): modeli olan kitte ilk vuruş çatlak çizgisi yerine hasarlı modeli koyar, yıkılan
    /// duvarın yerinde kendi türünün yıkık modeli durur (<see cref="Hit"/>, <see cref="Broke"/>). 24 Aralık 2026: hedefi hattan çekilen
    /// (itilmeyen) dron da önündeki duvara ateş eder; ok ve tehlike işareti duvarda, vuruş duvarı çatlatır (Temp/wall_escape_1.png,
    /// Temp/wall_escape_2.png).
    /// </summary>
    public sealed class FacilityWallCrackPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown()
        {
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        const int South = 2;

        /// <summary>İlk vuruş: tahtada hasarlı (Core'un darbesi); modeli olan kitte hasarlı model, çatlak çizgisi yok; modeli olmayanda çizgiler.</summary>
        static void Hit(Corrigible.Game.Raid.RaidBoard3D board, int x, int y)
        {
            Assert.AreEqual(1, board.WallStateAt(x, y), "tahtada hasarlı");
            var kit = board.Kit;
            bool iso = board.TileSkin(x, y).AppliedIsolated;
            Assert.IsTrue(kit.HasDamaged(iso), "bölge kiti (" + kit.id + ") hasarlı modelli");
            Assert.AreSame(kit.WallModel(iso, Corrigible.Game.Raid.RaidRoomKit.Damaged), board.WallModelAt(x, y), "hasarlı model");
            Assert.IsFalse(board.CrackAt(x, y), "modeli olan kitte çatlak çizgisi yok");
        }

        /// <summary>İkinci vuruş: yıkık; yerinde kitin o türünün yıkık modeli, dönmeden.</summary>
        static void Broke(Corrigible.Game.Raid.RaidBoard3D board, int x, int y, bool iso)
        {
            Assert.AreEqual(2, board.WallStateAt(x, y), "tahtada yıkık");
            var breach = board.BreachAt(x, y);
            Assert.IsNotNull(breach, "yıkık model");
            Assert.AreSame(board.Kit.WallModel(iso, Corrigible.Game.Raid.RaidRoomKit.Broken).mesh, breach.GetComponent<MeshFilter>().sharedMesh, "kendi türünün yıkığı");
            Assert.AreEqual(Quaternion.identity, breach.transform.rotation, "dönmez");
            Assert.IsTrue(breach.GetComponent<Renderer>().enabled && breach.activeInHierarchy, "görünür");
        }

        /// <summary>Kare düz zemin, nesnesiz, birimsiz, menfezsiz ve kapı karesi değil.</summary>
        static bool Free(Baskin.BState B, int x, int y)
        {
            if (x < 0 || y < 0 || x >= Baskin.N || y >= Baskin.N) return false;
            var c = Baskin.CellAt(B, x, y);
            return c.T == "floor" && c.O == null && c.Vent == 0 && Baskin.UnitAt(B, x, y) == null && !Baskin.IsGateTile(B, x, y)
                && (B.Room == null || !B.Room.West.Any(g => g.X == x && g.Y == y));
        }

        /// <summary>Kurulumun yeri: Teknisyen (ox, oy), dron sağında, itildiği kare, onun güneyinde boş kare ve duvar, dronun eski hattında EMP.</summary>
        static (int x, int y)? Spot(Baskin.BState B)
        {
            for (int oy = 0; oy < Baskin.N; oy++)
                for (int ox = 0; ox < Baskin.N; ox++)
                    if (Free(B, ox, oy) && Free(B, ox + 1, oy) && Free(B, ox + 2, oy) && Free(B, ox + 2, oy + 1) && Free(B, ox + 2, oy + 2)
                        && Free(B, ox + 1, oy + 1) && Free(B, ox + 1, oy + 2) && Free(B, ox + 1, oy + 3))
                        return (ox, oy);
            return null;
        }

        /// <summary>Dron nişanlı (güneyde EMP uzmanı), Teknisyen solunda; ikisinin de bu tur hakkı açık.</summary>
        static Baskin.Unit Stage(LiveRaidDataSource src, Baskin.Unit drone, int ox, int oy)
        {
            var B = src.State;
            var tek = K.Team(src, "tek");
            var emp = K.Team(src, "emp");
            K.Put(tek, ox, oy); tek.Moved = tek.Acted = false;
            K.Put(emp, ox + 1, oy + 3);
            if (drone == null) { drone = K.AddMachine(src, "dron", ox + 1, oy); drone.Hp = drone.Max = 6; drone.Armor = 0; }
            K.Put(drone, ox + 1, oy);
            drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = South };
            drone.Order = 1;
            drone.Pushed = false;
            foreach (var e in B.Units.Where(u => u.Side == 'e' && u.Id != drone.Id)) { e.Dead = true; e.Intent = null; }
            src.ClearHover();
            return drone;
        }

        static IEnumerator Sabotage(LiveRaidDataSource src, int x, int y)
        {
            var tek = K.Team(src, "tek");
            src.ClearHover();
            src.Select(K.Letter(tek));
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q sabotajı kurar");
            K.ClickTile(x, y);
            yield return K.Settle(src, "sabotaj");
        }

        [UnityTest, Timeout(480000)]
        public IEnumerator PushedDrone_CracksThenBreaksTheWall()
        {
            yield return K.OpenRaid();
            var src = K.Live;
            var board = K.Board;
            yield return K.Settle(src, "kurulum öncesi");
            K.Calm(src); K.Floor(src); K.Park(src);
            src.State.Ev = null;
            yield return K.Settle(src, "kurulum");
            var B = src.State;
            var spot = Spot(B);
            Assert.IsTrue(spot.HasValue, "kurulumun yeri");
            var (ox, oy) = spot.Value;
            int wx = ox + 2, wy = oy + 2;
            Baskin.CellAt(B, wx, wy).T = "wall";
            var drone = Stage(src, null, ox, oy);
            yield return K.Settle(src, "duvar ve dron");
            Assert.IsTrue(board.TileIsWall(wx, wy), "duvar karosu kuruldu");
            Assert.IsFalse(board.CrackAt(wx, wy), "çatlak yok");

            // Tur 1: itilen dron duvara ateş eder, duvar çatlar
            yield return Sabotage(src, ox + 1, oy);
            drone = src.State.Units.First(u => u.Id == drone.Id);
            Assert.AreEqual((ox + 2, oy), (drone.X, drone.Y), "dron itildi");
            var iv = Baskin.Intents(src.State).Single(i => i.Unit == drone.Id);
            Assert.IsTrue(iv.Pushed && !iv.Held && !iv.TargetNone, "itilen dron ateşini tutmaz");
            Assert.AreEqual((wx, wy), (iv.TargetX, iv.TargetY), "ok duvara");
            yield return K.EndTurnConfirmed(src);
            B = src.State;
            Assert.AreEqual("wall", Baskin.CellAt(B, wx, wy).T, "ilk vuruşta durur");
            Assert.AreEqual(1, Baskin.CellAt(B, wx, wy).WallHits, "çatladı");
            Hit(board, wx, wy);
            bool iso = board.TileSkin(wx, wy).AppliedIsolated;
            src.ClearHover();
            src.Hover(new Vector2Int(wx, wy));
            yield return BoardPlayKit.WaitFor(() => src.Current.HoverCard != null, 2, "duvarın kartı");
            var card = src.Current.HoverCard;
            Assert.AreEqual(Loc.T("Çatlak duvar"), card.Title);
            Assert.IsTrue(card.Rows.Any(r => r.Text == Loc.T("Çatladı: bir vuruş daha yıkar")), "kalan vuruş yazıyla: " + string.Join(" | ", card.Rows.Select(r => r.Text)));
            src.ClearHover();
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_crack_1.png"));
            yield return BoardPlayKit.Frames(3);

            // Tur 2: aynı itiş ikinci vuruşu getirir, duvar yıkılır
            drone = Stage(src, src.State.Units.First(u => u.Id == drone.Id), ox, oy);
            yield return K.Settle(src, "ikinci kurulum");
            yield return Sabotage(src, ox + 1, oy);
            yield return K.EndTurnConfirmed(src);
            B = src.State;
            Assert.AreEqual("floor", Baskin.CellAt(B, wx, wy).T, "ikinci vuruşta yıkıldı");
            Assert.IsTrue(B.Rubble.Any(p => p.X == wx && p.Y == wy), "moloz izi");
            Assert.IsFalse(board.TileIsWall(wx, wy), "karo zemine döndü");
            Assert.IsFalse(board.CrackAt(wx, wy), "çatlak çizgileri kalktı");
            Broke(board, wx, wy, iso);
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_crack_2.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>24 Aralık 2026: dron EMP uzmanına nişanlı, arkasında duvar; uzman gerçek tıkla hattan çekilir. Dron itilmez, ateşini tutmaz:
        /// ok ve tehlike duvara geçer, makine evresinde duvar çatlar.</summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator EscapedTarget_DroneFiresAhead_CracksTheWall()
        {
            yield return K.OpenRaid();
            var src = K.Live;
            var board = K.Board;
            yield return K.Settle(src, "kurulum öncesi");
            K.Calm(src); K.Floor(src); K.Park(src);
            src.State.Ev = null;
            yield return K.Settle(src, "kurulum");
            var B = src.State;
            var spot = Spot(B);
            Assert.IsTrue(spot.HasValue, "kurulumun yeri");
            var (ox, oy) = spot.Value;
            var drone = Stage(src, null, ox, oy);
            var emp = K.Team(src, "emp");
            K.Put(emp, ox + 1, oy + 2); emp.Moved = emp.Acted = false;
            int wx = ox + 1, wy = oy + 3;
            Baskin.CellAt(B, wx, wy).T = "wall";
            src.ClearHover();
            yield return K.Settle(src, "duvar, dron ve hedef");
            Assert.IsTrue(board.TileIsWall(wx, wy), "duvar karosu kuruldu");
            var iv = Baskin.Intents(src.State).Single(i => i.Unit == drone.Id);
            Assert.AreEqual((ox + 1, oy + 2), (iv.TargetX, iv.TargetY), "ok uzmana");
            Assert.IsFalse(iv.Ahead);

            // Uzman gerçek tıkla hattan çekilir: dron itilmeden önündeki duvara döner
            src.Select(K.Letter(emp));
            K.ClickTile(ox + 2, oy + 2);
            yield return K.Settle(src, "hattan çekilme");
            emp = K.Team(src, "emp");
            Assert.AreEqual((ox + 2, oy + 2), (emp.X, emp.Y), "uzman yürüdü");
            drone = src.State.Units.First(u => u.Id == drone.Id);
            iv = Baskin.Intents(src.State).Single(i => i.Unit == drone.Id);
            Assert.IsTrue(iv.Ahead && !iv.Pushed && !iv.Held && !iv.TargetNone, "hedefi kaçan dron ateşini tutmaz");
            Assert.AreEqual((wx, wy), (iv.TargetX, iv.TargetY), "ok duvara");
            src.ClearHover();
            int empHp = emp.Hp + emp.Armor;
            var marks = src.MarksFor(src.Current);
            Assert.IsTrue(marks.Arrows.Contains((drone.X, drone.Y, wx, wy)), "tahtada ok duvara");
            Assert.IsTrue(marks.Danger.Contains(wy * Baskin.N + wx), "duvar tehlikede");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_escape_1.png"));
            yield return BoardPlayKit.Frames(3);

            yield return K.EndTurnConfirmed(src);
            B = src.State;
            Assert.AreEqual(1, Baskin.CellAt(B, wx, wy).WallHits, "çatladı");
            Hit(board, wx, wy);
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} duvara vurdu: duvar çatladı.", Baskin.UnitName(drone))), "telsiz satırı");
            var after = K.Team(src, "emp");
            Assert.AreEqual(empHp, after.Hp + after.Armor, "kaçan vurulmadı");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_escape_2.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>Gerçek Q sabotajının önizleme kartında satır, tıklayınca efekt ve tahta; hamle sonrası duvarın durumu.</summary>
        static IEnumerator Slam(LiveRaidDataSource src, int ox, int oy, string row)
        {
            var tek = K.Team(src, "tek");
            src.ClearHover();
            src.Select(K.Letter(tek));
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q sabotajı kurar");
            src.Hover(new Vector2Int(ox + 1, oy));
            yield return BoardPlayKit.WaitFor(() => src.Current.HoverCard != null, 2, "hedefin önizleme kartı");
            var rows = src.Current.HoverCard.Rows.Select(r => r.Text).ToList();
            Assert.IsTrue(rows.Contains(row), "önizleme: " + row + " · " + string.Join(" | ", rows));
            K.ClickTile(ox + 1, oy);
            yield return K.Settle(src, "sabotaj");
        }

        [UnityTest, Timeout(480000)]
        public IEnumerator SlammedDrone_CracksThenBreaksTheWall_InThePlayerPhase()
        {
            yield return K.OpenRaid();
            var src = K.Live;
            var board = K.Board;
            yield return K.Settle(src, "kurulum öncesi");
            K.Calm(src); K.Floor(src); K.Park(src);
            src.State.Ev = null;
            yield return K.Settle(src, "kurulum");
            var B = src.State;
            var spot = Spot(B);
            Assert.IsTrue(spot.HasValue, "kurulumun yeri");
            var (ox, oy) = spot.Value;
            int wx = ox + 2, wy = oy;
            Baskin.CellAt(B, wx, wy).T = "wall";
            var drone = Stage(src, null, ox, oy);
            yield return K.Settle(src, "duvar ve dron");
            Assert.IsTrue(board.TileIsWall(wx, wy), "duvar karosu kuruldu");

            // 1. çarpma: dron yerinde kalır, duvar hemen çatlar (makine evresini beklemez)
            yield return Slam(src, ox, oy, Loc.T("Duvara çarpar: duvar çatlar"));
            B = src.State;
            drone = B.Units.First(u => u.Id == drone.Id);
            Assert.AreEqual((ox + 1, oy), (drone.X, drone.Y), "dron çarptı, yerinde");
            Assert.AreEqual("player", B.Phase);
            Assert.AreEqual(1, Baskin.CellAt(B, wx, wy).WallHits, "çatladı");
            Hit(board, wx, wy);
            bool iso = board.TileSkin(wx, wy).AppliedIsolated;
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} duvara çarptı: duvar çatladı.", Baskin.UnitName(drone))), "telsiz satırı");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_slam_1.png"));
            yield return BoardPlayKit.Frames(3);

            // 2. çarpma (yeni tur): duvar yıkılır, dron boşluğa girmez
            yield return K.EndTurnConfirmed(src);
            drone = Stage(src, src.State.Units.First(u => u.Id == drone.Id), ox, oy);
            drone.Hp = drone.Max;
            yield return K.Settle(src, "ikinci kurulum");
            Assert.AreEqual(1, Baskin.CellAt(src.State, wx, wy).WallHits, "çatlak tur boyunca kalır");
            yield return Slam(src, ox, oy, Loc.T("Duvara çarpar: duvar yıkılır"));
            B = src.State;
            Assert.AreEqual("floor", Baskin.CellAt(B, wx, wy).T, "ikinci çarpmada yıkıldı");
            Assert.IsTrue(B.Rubble.Any(p => p.X == wx && p.Y == wy), "moloz izi");
            var slammed = B.Units.First(u => u.Id == drone.Id);
            Assert.AreEqual((ox + 1, oy), (slammed.X, slammed.Y), "boşluğa girmez");
            Assert.IsFalse(board.TileIsWall(wx, wy), "karo zemine döndü");
            Assert.IsFalse(board.CrackAt(wx, wy), "çatlak çizgileri kalktı");
            Broke(board, wx, wy, iso);
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/wall_slam_2.png"));
            yield return BoardPlayKit.Frames(3);
        }
    }
}
