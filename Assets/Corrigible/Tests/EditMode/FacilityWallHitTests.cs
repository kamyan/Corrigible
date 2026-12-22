using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// İtilen makine ve duvar vuruşu (geliştiricinin isteği, 21 Aralık 2026; Core/Baskin.WallHits.cs): saldırısı hedefe dönükken itilen makine
    /// yeni yerinden aynı yöne önünde ne varsa ona saldırır, duvar da olsa. Düz duvar ilk vuruşta çatlar, ikincide yıkılır; can çubuğu yok.
    /// Duvara doğrudan nişan alınmaz, duvara çarpma duvara işlemez; çift cidar ve kepenk dayanır.
    /// </summary>
    public sealed class FacilityWallHitTests
    {
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Kanadın olaysız odası düz zeminde (makinesiz, uyanma yok): Teknisyen, EMP uzmanı ve Analist alt sırada.</summary>
        static Baskin.BState Board(Action<Balance> tune = null)
        {
            var b = Bal(events: false);
            tune?.Invoke(b);
            var B = Open(Params(Wings[0], 41, 1, false), new List<RoomReport>(), b);
            Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
            B.Spawns.Clear();
            Assert.AreEqual("tek", BySlot(B, 0).Type);
            Assert.AreEqual("emp", BySlot(B, 1).Type);
            Assert.AreEqual("ana", BySlot(B, 2).Type);
            return B;
        }

        static Baskin.Unit Machine(Baskin.BState B, string type, Baskin.Pt at, string kind, int dir)
        {
            var e = AddMachine(B, type, at, 3);
            e.Intent = new Baskin.Intent { Kind = kind, Dir = dir };
            e.Order = B.Units.Count(u => u.Side == 'e' && u.Intent != null);
            return e;
        }

        static Baskin.Cell Wall(Baskin.BState B, int x, int y)
        {
            var c = Baskin.CellAt(B, x, y);
            c.T = "wall";
            return c;
        }

        static Baskin.IntentView View(Baskin.BState B, Baskin.Unit e) => Baskin.Intents(B).Single(i => i.Unit == e.Id);

        const int North = 0, South = 2;

        /// <summary>
        /// Dron güneydeki EMP uzmanına nişanlı; Teknisyen onu doğuya iter. Yeni hattında duvar var: dron ateşini tutmaz, duvara vurur, duvar
        /// çatlar (can çubuğu yok, uzman vurulmaz). Niyet görünümü itildiğini ve duvarı gösterir.
        /// </summary>
        [Test]
        public void PushedShot_CracksTheWallInFront()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsFalse(View(B, d).Held);
            Assert.IsFalse(View(B, d).Pushed);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3), "sabotaj");
            Assert.AreEqual((5, 3), (d.X, d.Y), "itildi");
            var iv = View(B, d);
            Assert.IsTrue(iv.Pushed);
            Assert.IsFalse(iv.Held, "ateşini tutmaz");
            Assert.IsFalse(iv.TargetNone);
            Assert.AreEqual((5, 5), (iv.TargetX, iv.TargetY), "ok duvara");
            CollectionAssert.AreEqual(new[] { (5, 5) }, iv.Walls.Select(p => (p.X, p.Y)));
            int empHp = emp.Hp;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("wall", wall.T, "ilk vuruşta durur");
            Assert.AreEqual(1, wall.WallHits, "çatladı");
            Assert.IsTrue(B.FxList.Any(f => f.K == "attack" && f.Unit == d.Id && f.X == 5 && f.Y == 5), "duvara saldırdı");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 5 && f.Y == 5 && f.N == 1));
            Assert.IsFalse(B.FxList.Any(f => f.K == "dmg" && f.X == 5 && f.Y == 5), "duvarın can çubuğu ve hasar kutusu yok");
            Assert.AreEqual(empHp, emp.Hp, "uzman hattan çıktı");
            StringAssert.Contains("|W55:1", Baskin.Signature(B));
            Assert.IsFalse(d.Pushed, "işaret yeni planla silinir");
        }

        /// <summary>Çatlak duvar ikinci vuruşta yıkılır: zemin, moloz izi (sonraki ziyarete kalıcı), "wall-break"; moloz sıçramaz.</summary>
        [Test]
        public void SecondHit_BringsTheWallDown()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            wall.WallHits = 1;
            StringAssert.Contains("|W55:1", Baskin.Signature(B));
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("floor", wall.T, "yıkıldı");
            Assert.AreEqual(0, wall.WallHits);
            Assert.IsTrue(B.Rubble.Any(p => p.X == 5 && p.Y == 5), "moloz izi");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-break" && f.X == 5 && f.Y == 5 && f.Unit == d.Id));
            Assert.IsFalse(B.FxList.Any(f => f.K == "wall-crack" || f.K == "debris" || f.K == "breach"));
            Assert.AreEqual(0, B.TallyBreach, "oyuncunun yıkım sayacı değil");
            StringAssert.DoesNotContain("|W", Baskin.Signature(B));
            StringAssert.Contains("|r55", Baskin.Signature(B));
        }

        /// <summary>Yıkım sayısı dengeden: facilityWallHits 1 ise ilk vuruş yıkar.</summary>
        [Test]
        public void WallHits_ComeFromTheBalance()
        {
            var B = Board(b => b.facilityWallHits = 1);
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("floor", wall.T);
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-break"));
        }

        /// <summary>İtilmeyen makineye duvar hedef olmaz: hedefi hattan çekilince ateşini tutar, duvara vurmaz.</summary>
        [Test]
        public void UnpushedMachine_HoldsFire_WallUntouched()
        {
            var B = Board();
            var emp = BySlot(B, 1);
            Place(emp, Pt(5, 4));
            var d = Machine(B, "dron", Pt(5, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsFalse(View(B, d).Held);
            Assert.IsTrue(Baskin.DoMove(B, emp.Id, 4, 4));
            Assert.IsTrue(View(B, d).Held, "hatta yalnız duvar kaldı");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, wall.WallHits);
            Assert.IsFalse(B.FxList.Any(f => f.K == "attack" || f.K == "wall-crack"));
        }

        /// <summary>Hedefi hattan çıkmış (ateşini tutan) makine itilince işaretlenmez: itilmeden önce bir yere saldırmıyordu.</summary>
        [Test]
        public void HeldBeforeThePush_StaysHeld()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsTrue(Baskin.DoMove(B, emp.Id, 3, 6));
            Assert.IsTrue(View(B, d).Held);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((5, 3), (d.X, d.Y));
            Assert.IsFalse(d.Pushed);
            Assert.IsTrue(View(B, d).Held);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, wall.WallHits);
            Assert.IsFalse(B.FxList.Any(f => f.K == "attack"));
        }

        /// <summary>Duvara itilen makine çarpar (1 hasar) ve yerinde kalır; duvar hasar almaz, makine işaretlenmez, hedefine ateş eder.</summary>
        [Test]
        public void PushIntoTheWall_DoesNotHurtTheWall()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 3);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((4, 3), (d.X, d.Y), "çarptı, yerinde");
            Assert.AreEqual(0, wall.WallHits, "çarpma duvara işlemez");
            Assert.IsFalse(d.Pushed, "yerinden oynamadı");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, wall.WallHits);
            Assert.IsTrue(B.FxList.Any(f => f.K == "attack" && f.Unit == d.Id && f.X == 4 && f.Y == 6), "hedefine ateş etti");
        }

        /// <summary>Çift cidar ve ağır kepenk dayanır: itilen makinenin vuruşu onları çatlatmaz.</summary>
        [Test]
        public void ToughWalls_Hold([Values("double", "shutter")] string kind)
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            if (kind == "double") wall.Double = true; else wall.Shutter = true;
            Assert.IsFalse(Baskin.WallBreakable(B, 5, 5));
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("wall", wall.T);
            Assert.AreEqual(0, wall.WallHits);
            Assert.IsFalse(B.FxList.Any(f => f.K == "wall-crack" || f.K == "wall-break"));
        }

        /// <summary>İtilen makinenin hattı boşsa saldırı boşa gider (ateş eder, kimseye ve hiçbir şeye işlemez).</summary>
        [Test]
        public void PushedShot_EmptyLine_FiresIntoNothing()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            var iv = View(B, d);
            Assert.IsFalse(iv.Held);
            Assert.IsTrue(iv.TargetNone, "boş hat");
            int empHp = emp.Hp;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(B.FxList.Any(f => f.K == "attack" && f.Unit == d.Id), "saldırdı");
            Assert.AreEqual(empHp, emp.Hp);
        }

        /// <summary>İtilen patlayan robot yeni yerinde patlar: çevresindeki duvarlar çatlar.</summary>
        [Test]
        public void PushedBomb_CracksTheWallsAroundIt()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 4));
            var bomb = Machine(B, "bomba", Pt(4, 3), "blast", 0);
            var east = Wall(B, 6, 3);
            var north = Wall(B, 5, 2);
            Assert.IsFalse(View(B, bomb).Held);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((5, 3), (bomb.X, bomb.Y));
            Assert.IsFalse(View(B, bomb).Held, "çevresinde kimse yok ama itildi: patlar");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(bomb.Dead);
            Assert.AreEqual(1, east.WallHits);
            Assert.AreEqual(1, north.WallHits);
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 6 && f.Y == 3 && f.Dx == 1 && f.Dy == 0));
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 5 && f.Y == 2 && f.Dx == 0 && f.Dy == -1));
        }

        /// <summary>Alev duvarda kesilir; itilen alev robotunun hemen önü duvarsa hedef o duvardır ve çatlar.</summary>
        [Test]
        public void PushedFlame_WallRightInFront()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 5));
            var f = Machine(B, "alev", Pt(4, 3), "flame", South);
            var wall = Wall(B, 5, 4);
            Assert.IsFalse(View(B, f).Held);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            var iv = View(B, f);
            Assert.IsFalse(iv.Held);
            Assert.IsFalse(iv.TargetNone, "ok duvara");
            Assert.AreEqual((5, 4), (iv.TargetX, iv.TargetY));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits);
            Assert.IsTrue(B.FxList.Any(x => x.K == "attack" && x.Unit == f.Id && x.X == 5 && x.Y == 4));
        }

        /// <summary>İtilen Tampon önündeki duvara koşar: duvarın önüne kadar yürür, duvar çatlar.</summary>
        [Test]
        public void PushedRam_ChargesIntoTheWall()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 5));
            var r = Machine(B, "tampon", Pt(4, 3), "ram", South);
            var wall = Wall(B, 5, 6);
            Assert.IsFalse(View(B, r).Held);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits);
            Assert.IsTrue(B.FxList.Any(x => x.K == "ram-step" && x.Unit == r.Id), "koştu");
            Assert.IsTrue(B.FxList.Any(x => x.K == "wall-crack" && x.X == 5 && x.Y == 6));
        }

        /// <summary>Duvara varmadan kabloda düşen Tampon duvarı vurmaz (inceleme bulgusu, 21 Aralık 2026).</summary>
        [Test]
        public void PushedRam_DyingOnACable_DoesNotHitTheWall()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 5));
            var r = Machine(B, "tampon", Pt(4, 3), "ram", South);
            r.Hp = 1 + System.Math.Max(1, tek.Power);
            Baskin.CellAt(B, 5, 4).T = "cable";
            var wall = Wall(B, 5, 6);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((5, 3), (r.X, r.Y));
            Assert.AreEqual(1, r.Hp);
            Assert.IsTrue(r.Pushed);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(r.Dead, "kabloda düştü");
            Assert.AreEqual(0, wall.WallHits, "varamadığı duvar çatlamaz");
            Assert.IsFalse(B.FxList.Any(f => f.K == "wall-crack" || f.K == "wall-break"));
        }

        /// <summary>Tahtanın kenarından bütün satırı boş geçen itilmiş atış da boşa gider (ateşini tutmaz; inceleme bulgusu).</summary>
        [Test]
        public void PushedShot_FromTheEdge_AcrossAnEmptyRow_FiresIntoNothing()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(0, 4));
            Place(BySlot(B, 1), Pt(3, 3));
            var d = Machine(B, "dron", Pt(0, 3), "shoot", 1);
            Assert.IsFalse(View(B, d).Held);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 0, 3));
            Assert.AreEqual((0, 2), (d.X, d.Y), "kuzeye itildi");
            var iv = View(B, d);
            Assert.IsTrue(iv.Pushed);
            Assert.IsFalse(iv.Held, "ateşini tutmaz");
            Assert.IsTrue(iv.TargetNone, "boş satır");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(B.FxList.Any(f => f.K == "attack" && f.Unit == d.Id && f.X == 7 && f.Y == 2), "satırın sonuna boşa ateş");
        }

        /// <summary>
        /// Nişan itilmeden önceki karede bir kez okunur (inceleme bulgusu): hattı boş, ateşini tutan dron yağa itilir ve kayar; kaydığı ara
        /// karenin hattında uzman olsa da işaretlenmez, son karesinin önündeki duvara vurmaz.
        /// </summary>
        [Test]
        public void HeldBeforeThePush_SlideAcrossALine_StaysHeld()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(2, 4));
            Place(BySlot(B, 1), Pt(4, 1));
            B.Ev = new Baskin.EvState { Id = "yag", P = Pt(7, 7), Area = new List<Baskin.Pt> { Pt(4, 4), Pt(5, 4) } };
            B.Cells[4, 4].Oil = true; B.Cells[4, 5].Oil = true;
            var d = Machine(B, "dron", Pt(3, 4), "shoot", North);
            var wall = Wall(B, 6, 2);
            Assert.IsTrue(View(B, d).Held, "itilmeden önce hattı boş");
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 4));
            Assert.AreEqual((6, 4), (d.X, d.Y), "itildi, yağda kaydı");
            Assert.IsFalse(d.Pushed, "ara karedeki hat sayılmaz");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, wall.WallHits);
        }

        /// <summary>Analist'in kancasıyla çekilen makine de itilmiş sayılır.</summary>
        [Test]
        public void HookedMachine_AlsoHitsTheWall()
        {
            var B = Board();
            var ana = BySlot(B, 2);
            Place(ana, Pt(2, 3)); // kayıt 28: kanca yanına kadar çeker; dron (4,3)'ten (3,3)'e
            Place(BySlot(B, 1), Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 3, 5);
            Assert.IsTrue(Baskin.DoAct(B, ana.Id, 4, 3), "kanca");
            Assert.AreEqual((3, 3), (d.X, d.Y), "çekildi");
            Assert.IsTrue(d.Pushed);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits);
        }

        /// <summary>Önizleme uygulamayla aynı: itilen makinenin yeni niyeti duvarı gösterir. Geri alma işareti de geri alır.</summary>
        [Test]
        public void Preview_ShowsTheWall_UndoRestores()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            Wall(B, 5, 5);
            var pv = Baskin.Preview(B, tek.Id, 4, 3);
            var after = pv.Intents.Single(i => i.Unit == d.Id);
            Assert.IsTrue(after.Pushed);
            Assert.AreEqual((5, 5), (after.TargetX, after.TargetY));
            Assert.IsFalse(d.Pushed, "önizleme tahtaya dokunmaz");
            AssertUndoRestores(B, b => Baskin.DoAct(b, tek.Id, 4, 3), "sabotaj");
            Assert.IsFalse(B.Units.Single(u => u.Id == d.Id).Pushed, "geri alma birimleri kopyadan kurar");
        }
    }
}
