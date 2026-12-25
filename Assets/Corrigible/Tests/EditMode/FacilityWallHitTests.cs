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
    /// yeni yerinden aynı yöne önünde ne varsa ona saldırır, duvar da olsa. 24 Aralık 2026'dan beri hedefi hattan çekilen makine de (Patlayan
    /// değil). Düz duvar ilk vuruşta çatlar, ikincide yıkılır; can çubuğu yok.
    /// Duvara doğrudan nişan alınmaz; çift cidar ve kepenk dayanır. 23 Aralık 2026'dan beri itilip düz duvara çarpan robot da (makine, tutsak;
    /// Yalpa'nın yatışı dahil) aynı sayaca bir vuruş işletir; ekip üyesi ve tahta kenarı sayılmaz (<see cref="Baskin.IsRobot"/>).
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

        /// <summary>24 Aralık 2026: itilmeyen makinenin hedefi hattan çekilince ateşini tutmaz, önündeki duvara vurur ve çatlatır. Duvara
        /// doğrudan nişan alınmaz: plan duvarı hedef seçmez.</summary>
        [Test]
        public void UnpushedMachine_TargetLeft_CracksTheWallAhead()
        {
            var B = Board();
            var emp = BySlot(B, 1);
            Place(emp, Pt(5, 4));
            var d = Machine(B, "dron", Pt(5, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsFalse(View(B, d).Held);
            Assert.IsEmpty(View(B, d).Walls, "hedef hatta: duvar tehlikede değil");
            Assert.IsTrue(Baskin.DoMove(B, emp.Id, 4, 4));
            var iv = View(B, d);
            Assert.IsFalse(iv.Held, "hatta yalnız duvar kaldı: ateş tutulmaz");
            Assert.IsTrue(iv.Ahead && !iv.Pushed && !iv.TargetNone);
            Assert.AreEqual((5, 5), (iv.TargetX, iv.TargetY));
            CollectionAssert.AreEqual(new[] { Pt(5, 5) }, iv.Walls);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits, "çatladı");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 5 && f.Y == 5));
        }

        /// <summary>Hedefi hattan çıkmış makine (24 Aralık 2026'dan beri önündekine saldırır) itilince işaretlenir, yeni yerinden önündeki
        /// duvara vurur.</summary>
        [Test]
        public void TargetLeftBeforeThePush_HitsTheWallAheadOfTheNewTile()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 5);
            Assert.IsTrue(Baskin.DoMove(B, emp.Id, 3, 6));
            Assert.IsFalse(View(B, d).Held);
            Assert.IsTrue(View(B, d).Ahead && View(B, d).TargetNone, "boş hat: saldırı boşa gidecek");
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((5, 3), (d.X, d.Y));
            Assert.IsTrue(d.Pushed);
            Assert.AreEqual((5, 5), (View(B, d).TargetX, View(B, d).TargetY));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits);
        }

        /// <summary>23 Aralık 2026: duvara itilen makine çarpar (1 hasar), yerinde kalır ve düz duvarı çatlatır (aynı vuruş sayacı, kendi telsiz
        /// satırı); makine işaretlenmez, makine evresinde hedefine ateş eder (duvara ikinci vuruş yok).</summary>
        [Test]
        public void PushIntoTheWall_CracksTheWall()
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
            Assert.AreEqual("wall", wall.T);
            Assert.AreEqual(1, wall.WallHits, "çarpma düz duvarı çatlatır");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 5 && f.Y == 3 && f.Unit == d.Id && f.N == 1));
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} duvara çarptı: duvar çatladı.", Baskin.UnitName(d))), "çarpma satırı");
            Assert.IsFalse(B.Log.Any(l => l.Text == Loc.F("{0} duvara vurdu: duvar çatladı.", Baskin.UnitName(d))));
            StringAssert.Contains("|W53:1", Baskin.Signature(B));
            Assert.IsFalse(d.Pushed, "yerinden oynamadı");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits, "makine evresinde vuruş yok");
            Assert.IsTrue(B.FxList.Any(f => f.K == "attack" && f.Unit == d.Id && f.X == 4 && f.Y == 6), "hedefine ateş etti");
        }

        /// <summary>Çatlak duvara ikinci çarpma yıkar: zemin, moloz izi, "wall-break"; robot açılan boşluğa girmez, oyuncunun yıkım sayacı sayılmaz.</summary>
        [Test]
        public void SecondSlam_BringsTheWallDown()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 3);
            wall.WallHits = 1;
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual("floor", wall.T, "yıkıldı");
            Assert.AreEqual(0, wall.WallHits);
            Assert.AreEqual((4, 3), (d.X, d.Y), "boşluğa girmez");
            Assert.IsTrue(B.Rubble.Any(p => p.X == 5 && p.Y == 3), "moloz izi");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-break" && f.X == 5 && f.Y == 3 && f.Unit == d.Id));
            Assert.IsFalse(B.FxList.Any(f => f.K == "debris" || f.K == "breach"));
            Assert.AreEqual(0, B.TallyBreach);
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} duvara çarptı: duvar yıkıldı.", Baskin.UnitName(d))));
            StringAssert.Contains("|r53", Baskin.Signature(B));
        }

        /// <summary>Dayanıklı duvara çarpma sessizce tutar: çift cidar ve ağır kepenk çatlamaz, "dayandı" satırı da yazılmaz; robot yine 1 hasar alır.</summary>
        [Test]
        public void Slam_ToughWalls_HoldSilently([Values("double", "shutter")] string kind)
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            var d = Machine(B, "dron", Pt(4, 3), "shoot", South);
            var wall = Wall(B, 5, 3);
            if (kind == "double") wall.Double = true; else wall.Shutter = true;
            // Karşılaştırma: aynı sabotaj boş kareye iterse dron yalnız sabotaj hasarı alır
            var F = Board();
            Place(BySlot(F, 0), Pt(3, 3));
            Place(BySlot(F, 1), Pt(4, 6));
            var free = Machine(F, "dron", Pt(4, 3), "shoot", South);
            Assert.IsTrue(Baskin.DoAct(F, BySlot(F, 0).Id, 4, 3));
            Assert.AreEqual((5, 3), (free.X, free.Y));
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((4, 3), (d.X, d.Y));
            Assert.AreEqual(0, wall.WallHits);
            Assert.AreEqual("wall", wall.T);
            Assert.IsFalse(B.FxList.Any(f => f.K == "wall-crack" || f.K == "wall-break"));
            Assert.IsFalse(B.Log.Any(l => l.Text == Loc.F("{0} duvara vurdu: duvar dayandı.", Baskin.UnitName(d))), "sessiz");
            Assert.AreEqual(free.Hp - 1, d.Hp, "çarpma hasarı yine 1");
        }

        /// <summary>Tahta kenarı duvar sayılmaz: kenara itilen robot çarpar, hiçbir duvar çatlamaz.</summary>
        [Test]
        public void Slam_BoardEdge_IsNotAWall()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(6, 3));
            Place(BySlot(B, 1), Pt(7, 6));
            var d = Machine(B, "dron", Pt(7, 3), "shoot", South);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 7, 3));
            Assert.AreEqual((7, 3), (d.X, d.Y));
            Assert.IsFalse(B.FxList.Any(f => f.K == "wall-crack" || f.K == "wall-break"));
            StringAssert.DoesNotContain("|W", Baskin.Signature(B));
        }

        /// <summary>Bütün robotlar sayılır (geliştiricinin kararı): kelepçeli tutsak da duvarı çatlatır; ekip üyesi çarpınca duvar etkilenmez.</summary>
        [Test]
        public void Slam_CaptiveCracks_TeamMemberDoesNot()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            Place(tek, Pt(3, 3));
            Place(emp, Pt(4, 3));
            var wall = Wall(B, 5, 3);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3), "dosta sabotaj");
            Assert.AreEqual((4, 3), (emp.X, emp.Y), "çarptı");
            Assert.AreEqual(0, wall.WallHits, "ekip üyesi duvarı çatlatmaz");

            var C = Board();
            var t2 = BySlot(C, 0);
            Place(t2, Pt(3, 3));
            Place(BySlot(C, 1), Pt(0, 5));
            var cap = AddMachine(C, "dron", Pt(4, 3), 3);
            cap.Side = 'p';
            cap.Class = Baskin.ClassCaptive;
            cap.Owner = 0;
            cap.Turns = 2;
            Assert.IsTrue(Baskin.IsCaptive(cap));
            var w2 = Wall(C, 5, 3);
            Assert.IsTrue(Baskin.DoAct(C, t2.Id, 4, 3), "tutsağa sabotaj");
            Assert.AreEqual((4, 3), (cap.X, cap.Y));
            Assert.AreEqual(1, w2.WallHits, "tutsak robot da çatlatır");
        }

        /// <summary>Robot gövdesi: türü makine türü olan (düşman, tutsak); ekip, sızmacı, köpek ve aygıt değil.</summary>
        [Test]
        public void IsRobot_MachineBodiesOnly()
        {
            var B = Board();
            Assert.IsTrue(Baskin.IsRobot(AddMachine(B, "tampon", Pt(6, 1))));
            Assert.IsFalse(Baskin.IsRobot(BySlot(B, 0)), "ekip");
            var turncoat = BySlot(B, 1);
            turncoat.Side = 'e';
            Assert.IsTrue(Baskin.IsTurncoat(turncoat));
            Assert.IsFalse(Baskin.IsRobot(turncoat), "sızmacı insandır");
            Assert.IsFalse(Baskin.IsRobot(new Baskin.Unit { Type = "kopek" }), "köpek");
            Assert.IsFalse(Baskin.IsRobot(new Baskin.Unit { Type = "taret" }), "aygıt");
            Assert.IsFalse(Baskin.IsRobot(new Baskin.Unit()));
            Assert.IsFalse(Baskin.IsRobot(null));
        }

        /// <summary>Çarpmanın önizlemesi uygulamayla aynı (önizleme efekti çatlağı gösterir, tahtaya dokunmaz); geri alma çatlağı da geri alır.</summary>
        [Test]
        public void Slam_Preview_MatchesApply_UndoRestores()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(3, 3));
            Place(BySlot(B, 1), Pt(4, 6));
            Machine(B, "dron", Pt(4, 3), "shoot", South);
            Wall(B, 5, 3);
            var pv = Baskin.Preview(B, tek.Id, 4, 3);
            Assert.IsTrue(pv.Fx.Any(f => f.K == "wall-crack" && f.X == 5 && f.Y == 3), "önizlemede çatlak");
            Assert.AreEqual(0, Baskin.CellAt(B, 5, 3).WallHits, "önizleme tahtaya dokunmaz");
            AssertUndoRestores(B, b => Baskin.DoAct(b, tek.Id, 4, 3), "sabotaj");
            Assert.AreEqual(0, Baskin.CellAt(B, 5, 3).WallHits, "geri alma çatlağı geri alır");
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
        /// Hattı boş dron (24 Aralık 2026'dan beri önündekine saldırır) yağa itilir ve kayar: işaretlenir, son karesinin önündeki duvara vurur.
        /// </summary>
        [Test]
        public void EmptyLineBeforeThePush_Slide_HitsTheWallAheadOfTheLastTile()
        {
            var B = Board();
            var tek = BySlot(B, 0);
            Place(tek, Pt(2, 4));
            Place(BySlot(B, 1), Pt(4, 1));
            B.Ev = new Baskin.EvState { Id = "yag", P = Pt(7, 7), Area = new List<Baskin.Pt> { Pt(4, 4), Pt(5, 4) } };
            B.Cells[4, 4].Oil = true; B.Cells[4, 5].Oil = true;
            var d = Machine(B, "dron", Pt(3, 4), "shoot", North);
            var wall = Wall(B, 6, 2);
            Assert.IsFalse(View(B, d).Held, "itilmeden önce hattı boş: yine önündekine");
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 4));
            Assert.AreEqual((6, 4), (d.X, d.Y), "itildi, yağda kaydı");
            Assert.IsTrue(d.Pushed);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, wall.WallHits);
        }

        /// <summary>Nişan itilmeden önceki karede bir kez okunur: çevresi boş (ateşini tutan) Patlayan EMP'yle itilince işaretlenmez, yeni
        /// yerinde de bekler (geliştirici kararı, 24 Aralık 2026: "Beklesin").</summary>
        [Test]
        public void HeldBomber_PushedByEmp_StaysUnmarked_AndWaits()
        {
            var B = Board();
            var emp = BySlot(B, 1);
            Place(emp, Pt(0, 4));
            var b = Machine(B, "bomba", Pt(3, 4), "blast", 0);
            Assert.IsTrue(View(B, b).Held, "çevresi boş");
            Assert.IsTrue(Baskin.DoAct(B, emp.Id, 2, 4), "EMP (2,4)'e: çevresindeki robotu iter");
            Assert.AreEqual((4, 4), (b.X, b.Y), "itildi");
            Assert.IsFalse(b.Pushed, "ateşini tutan işaretlenmez");
            Assert.IsTrue(View(B, b).Held);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsFalse(b.Dead, "patlamadı");
            Assert.IsFalse(B.FxList.Any(f => f.K == "attack" && f.Unit == b.Id));
        }

        /// <summary>24 Aralık 2026: hedefi kaçan imza makinesi de önündekine gider. Tampon hattın son boş karesine koşar, kırağı menzilinin ucunu
        /// dondurur, alev önündeki kareleri yakar (nesneye de işler).</summary>
        [Test]
        public void Signature_TargetLeft_ActsAhead([Values("ram", "frost", "flame")] string kind)
        {
            var B = Board();
            var emp = BySlot(B, 1);
            string type = kind == "ram" ? "tampon" : kind == "frost" ? "kirag" : "alev";
            var at = kind == "flame" ? Pt(3, 3) : Pt(4, 3);
            Place(emp, at);
            var m = Machine(B, type, Pt(1, 3), kind, 1);
            if (kind == "flame") Baskin.CellAt(B, 2, 3).O = new Baskin.Obj { K = "kalas", Hp = 3, Max = 3 };
            Assert.IsFalse(View(B, m).Ahead, "hedef hatta");
            Assert.IsTrue(Baskin.DoMove(B, emp.Id, at.X, 5));
            var iv = View(B, m);
            Assert.IsTrue(iv.Ahead && !iv.Held && iv.HasTarget && !iv.TargetNone, kind + " önündekine");
            Assert.IsTrue(Baskin.EndTurn(B));
            if (kind == "ram") Assert.AreEqual(3, B.FxList.Count(f => f.K == "ram-step" && f.Unit == m.Id), "Tampon hattın sonuna koştu");
            if (kind == "frost") Assert.Greater(Baskin.CellAt(B, 4, 3).FrostUntil, 0, "menzilin ucu dondu");
            if (kind == "flame") Assert.AreEqual(2, Baskin.CellAt(B, 2, 3).O?.Hp, "alev kalasa işledi");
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
