using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Bina şartları beşinci aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9): TESSEL'in konteyner limanı, <b>İstif</b>
    /// ("istif"). Vinç çift turların sonunda (son iki tur hariç) konteyneri öbür işaretli yere taşır; iniş yerindeki birim 1 hasar alır
    /// ve gidiş yönünde bir kare itilir (çarpma ve zincir yok; gövde ve yük hasarsız kayar); itilemezse (duvar, birim, kapı, kenar,
    /// cıvata) hasar yine işler, vinç bekler ve sonraki takvim turunda yeniden dener. İniş yerinde nesne varsa vinç bekler, kimse hasar
    /// almaz; kaçış güvencesi bozulacaksa sıkışır. Konteyner dinamitle ve lokumla yıkılmaz. Eski kimlik (faz) dokunulmadan kalır.
    /// </summary>
    public class FacilityStackTests
    {
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Düz tesis tahtası (kanadın giriş odası, olaysız açılır), istif elle kurulur: konteyner P'de (2,3), iniş yeri Q (5,3);
        /// ekip (0,7), (1,7), (2,7); tur 2 (taşıma turu).</summary>
        static Baskin.BState Stack(List<int> counters = null, int px = 2, int qx = 5)
        {
            var p = Params(Wings[0], 41, 1, false);
            if (counters != null) p.Counters = counters;
            var B = Open(p, new List<RoomReport>(), Bal(false));
            Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
            B.Ev = new Baskin.EvState { Id = "istif", P = Pt(px, 3), Q = Pt(qx, 3), Mode = 0 };
            B.Cells[3, px].T = "wall";
            B.Cells[3, px].Shelf = true;
            B.Cells[3, qx].Shelf = true;
            B.Turn = 2;
            return B;
        }

        static Baskin.Unit Specialist(Baskin.BState B, int slot, Baskin.Pt at)
        {
            var u = BySlot(B, slot);
            Place(u, at);
            u.Armor = 0;
            return u;
        }

        static void Step(Baskin.BState B, int turn)
        {
            B.Turn = turn;
            B.FxList.Clear();
            Baskin.TestEventStep(B);
        }

        /// <summary>25 Aralık 2026: yürüyüş önizlemesinde sırttaki gövde taşıyanla gelir; eski karesinde kalıp vinci bekletmez.</summary>
        [Test]
        public void PreviewMove_CarriedBodyGoesAlong()
        {
            var B = Stack();
            B.Phase = "player";
            var bearer = Specialist(B, 0, Pt(5, 4));
            var body = Specialist(B, 1, Pt(5, 4));
            Down(B, body);
            Assert.IsTrue(Baskin.DoAction(B, bearer.Id, Baskin.ActCarry, 5, 4, body.Id));
            var alone = B.Clone();
            foreach (var u in alone.Units.Where(u => u.Id == body.Id).ToList()) alone.Units.Remove(u);
            alone.Units.First(u => u.Id == bearer.Id).Carry = 0;
            string Marks(Baskin.HazardView v) => string.Join(" ", v.Marks.Where(m => m.Kind.StartsWith("crane")).Select(m => m.Kind + m.X + m.Y + m.Label));
            Assert.AreEqual(Marks(Baskin.PreviewMove(alone, bearer.Id, 5, 3)), Marks(Baskin.PreviewMove(B, bearer.Id, 5, 3)));
            StringAssert.DoesNotContain("BEKLER", Marks(Baskin.PreviewMove(B, bearer.Id, 5, 3)));
        }

        static bool HasFx(Baskin.BState B, string obj) => B.FxList.Any(f => f.K == "ev" && f.Obj == obj);

        // ---------- Eşleme ve plan ----------
        [Test]
        public void Rules_Names_AndPlan_30Seeds()
        {
            var jk = GameData.Region("jk");
            Assert.AreEqual("istif", FacilityMaps.EventFor(jk, FacilityRules.All));
            Assert.AreEqual("faz", FacilityMaps.EventFor(jk, FacilityRules.None));
            Assert.AreEqual("faz", FacilityMaps.EventFor(jk, new FacilityRules(true, true, true, true, true, true, true, true, true, true, false)));
            Assert.IsTrue(FacilityRules.Of(new Balance()).Equals(FacilityRules.All));
            Assert.IsFalse(new FacilityRules(true, true, true, true, true, true, true, true, true, true, false).Equals(FacilityRules.All), "önbellek anahtarı istifi ayırır");
            Assert.AreEqual("Konteyner limanı", jk.Building);
            CollectionAssert.AreEqual(new[] { "İstif sahası", "Vinç altı", "Kontrol kulesi" }, new[] { jk.Sector(0), jk.Sector(1), jk.Sector(2) });
            Assert.IsFalse(string.IsNullOrEmpty(jk.FacilityNote));
            Assert.AreEqual(jk.FacilityNote, jk.BuildingNote, "Rev6 (S55): binanın notu şimdiki şartı (istif) anlatır");
            for (uint seed = 1; seed <= 30; seed++)
            {
                var plan = FacilityMaps.For(seed);
                foreach (var r in plan.Region("jk"))
                {
                    Assert.AreEqual("istif", r.Event, r.Id);
                    var box = r.Parts.Where(p => p.Kind == "konteyner").ToList();
                    var land = r.Parts.Where(p => p.Kind == "vinc_yeri").ToList();
                    Assert.AreEqual(1, box.Count, r.Id + ": tek konteyner");
                    Assert.AreEqual(1, land.Count, r.Id + ": tek iniş yeri");
                    Assert.AreEqual(1, box[0].MinTier, r.Id);
                    Assert.AreEqual(1, land[0].MinTier, r.Id);
                    Baskin.Pt a = box[0].At, b = land[0].At;
                    var ca = r.Cells3[a.Y, a.X];
                    var cb = r.Cells3[b.Y, b.X];
                    Assert.IsTrue(ca.T == "wall" && ca.Shelf, r.Id + ": konteyner Shelf bayraklı duvar");
                    Assert.IsTrue(cb.T == "floor" && cb.Shelf && cb.O == null && cb.Door == 0 && cb.Vent == 0, r.Id + ": iniş yeri boş zemin");
                    Assert.AreEqual(0, r.Ev3.Mode, r.Id);
                    Assert.AreEqual((a.X, a.Y), (r.Ev3.P.X, r.Ev3.P.Y), r.Id + ": konteyner P'de başlar");
                    Assert.AreEqual((b.X, b.Y), (r.Ev3.Q.X, r.Ev3.Q.Y), r.Id);
                    Assert.IsTrue(a.X == b.X || a.Y == b.Y, r.Id + ": aynı doğrultu");
                    Assert.That(System.Math.Abs(a.X - b.X) + System.Math.Abs(a.Y - b.Y), Is.InRange(2, 5), r.Id + ": aralık");
                    Assert.IsTrue(r.BaseCells[a.Y, a.X].T == "floor" && !r.BaseCells[a.Y, a.X].Shelf, r.Id + ": şartsız tahtada zemin");
                    Assert.IsTrue(r.BaseCells[b.Y, b.X].T == "floor" && !r.BaseCells[b.Y, b.X].Shelf, r.Id);
                    Assert.AreSame(r.Cells1, r.Cells3, r.Id + ": kademeden bağımsız");
                    Assert.IsNull(FacilityMaps.Recheck(r), r.Id + ": konteynerin iki konumu da geçerli");
                }
            }
        }

        [Test]
        public void Schedule_EvenTurns()
        {
            CollectionAssert.AreEqual(new[] { 2, 4, 6 }, Baskin.EventStepTurns("istif", 6));
            CollectionAssert.AreEqual(new[] { 2, 4, 6, 8, 10 }, Baskin.EventStepTurns("istif", 10));
            var B = Stack();
            B.Turn = 1;
            var hv = Baskin.Hazards(B);
            Assert.AreEqual("VİNÇ", hv.Turns[2]);
            Assert.IsNull(hv.Turns[3]);
            Assert.AreEqual(B.Turn + Baskin.TurnsAhead + 1, hv.Turns.Length, "şerit tur sınırı bilmez, sonraki turları gösterir");
            Assert.AreEqual("VİNÇ", hv.Turns[8]);
        }

        // ---------- Taşıma ----------
        [Test]
        public void Crane_MovesEmptyContainer_AndBack()
        {
            var B = Stack();
            Step(B, 1);
            Assert.AreEqual(0, B.Ev.Mode, "tek turda taşıma yok");
            Assert.AreEqual("wall", B.Cells[3, 2].T);
            Step(B, 2);
            Assert.AreEqual(1, B.Ev.Mode);
            Assert.AreEqual("floor", B.Cells[3, 2].T);
            Assert.AreEqual("wall", B.Cells[3, 5].T);
            Assert.IsTrue(B.Cells[3, 2].Shelf && B.Cells[3, 5].Shelf, "bayrak iki yerde kalır");
            var f = B.FxList.Single(x => x.K == "ev" && x.Obj == "istif");
            Assert.AreEqual((5, 3, 2, 3), (f.X, f.Y, f.Dx, f.Dy), "rafın kalıbı: (X, Y) iniş, (Dx, Dy) kalkış");
            Step(B, 4);
            Assert.AreEqual(0, B.Ev.Mode, "4. turda geri");
            Assert.AreEqual("wall", B.Cells[3, 2].T);
            Assert.AreEqual("floor", B.Cells[3, 5].T);
        }

        [Test]
        public void Crane_HitsAndPushesUnitOnLanding()
        {
            var B = Stack();
            var u = Specialist(B, 0, Pt(5, 3));
            int hp = u.Hp;
            Step(B, 2);
            Assert.AreEqual(hp - 1, u.Hp, "1 hasar");
            Assert.AreEqual((6, 3), (u.X, u.Y), "gidiş yönünde bir kare");
            int push = B.FxList.FindIndex(x => x.K == "push" && x.Unit == u.Id);
            int land = B.FxList.FindIndex(x => x.K == "ev" && x.Obj == "istif");
            Assert.GreaterOrEqual(push, 0);
            Assert.Less(push, land, "itme konteyner inmeden önce");
            Assert.AreEqual("wall", B.Cells[3, 5].T);
        }

        [Test]
        public void Crane_PushBlocked_HurtButWaits_RetriesNextTurn()
        {
            foreach (var block in new[] { "wall", "unit", "door", "edge" })
            {
                var B = block == "edge" ? Stack(px: 4, qx: 7) : Stack();
                int qx = block == "edge" ? 7 : 5;
                if (block != "edge") B.Cells[3, 4].T = "floor";
                var u = Specialist(B, 0, Pt(qx, 3));
                int hp = u.Hp;
                Baskin.Unit other = null;
                if (block == "wall") B.Cells[3, 6].T = "wall";
                if (block == "unit") other = Specialist(B, 1, Pt(6, 3));
                if (block == "door") B.Cells[3, 6].Door = 1;
                Step(B, 2);
                Assert.AreEqual(hp - 1, u.Hp, block + ": hasar yine işler");
                Assert.AreEqual((qx, 3), (u.X, u.Y), block + ": itilmedi");
                Assert.AreEqual(0, B.Ev.Mode, block + ": vinç bekledi");
                Assert.IsTrue(HasFx(B, "istif_bekle"), block);
                Assert.IsFalse(HasFx(B, "istif"), block);
                if (block == "edge") continue;
                if (block == "wall") B.Cells[3, 6].T = "floor";
                if (block == "unit") Place(other, Pt(6, 6));
                if (block == "door") B.Cells[3, 6].Door = 0;
                Step(B, 4);
                Assert.AreEqual(1, B.Ev.Mode, block + ": sonraki takvim turunda taşıdı");
                Assert.AreEqual((6, 3), (u.X, u.Y), block);
                Assert.AreEqual(hp - 2, u.Hp, block + ": ikinci denemede de 1 hasar");
            }
        }

        [Test]
        public void Crane_ObjectOnLanding_WaitsNoDamage()
        {
            var B = Stack();
            B.Cells[3, 5].O = new Baskin.Obj { K = "kalas", Hp = 2, Max = 2 };
            Step(B, 2);
            Assert.AreEqual(2, B.Cells[3, 5].O.Hp, "kalas olay hasarı almaz");
            Assert.AreEqual(0, B.Ev.Mode);
            Assert.IsTrue(HasFx(B, "istif_bekle"));
            Assert.IsFalse(B.FxList.Any(x => x.K == "dmg"), "kimse hasar almaz");
        }

        [Test]
        public void Crane_Jams_WhenEscapeWouldBreak()
        {
            var B = Stack();
            // Doğu yarısı yalnız iniş yerinden bağlı: konteyner inerse kopar
            for (int y = 0; y < Baskin.N; y++) if (y != 3) B.Cells[y, 5].T = "wall";
            var u = Specialist(B, 0, Pt(7, 7));
            int hp = u.Hp;
            Step(B, 2);
            Assert.IsTrue(HasFx(B, "istif_sikisti"));
            Assert.AreEqual(0, B.Ev.Mode);
            Assert.AreEqual("floor", B.Cells[3, 5].T);
            Assert.AreEqual(hp, u.Hp);
            Assert.IsFalse(B.FxList.Any(x => x.K == "dmg"));
        }

        [Test]
        public void Crane_BodyAndCargoSlide_NoDamage()
        {
            var B = Stack();
            var body = Specialist(B, 1, Pt(5, 3));
            body.Dead = true;
            body.Hp = 0;
            Assert.IsTrue(Baskin.LyingBody(body));
            B.CargoX = 5; B.CargoY = 3;
            Step(B, 2);
            Assert.AreEqual((6, 3), (body.X, body.Y), "gövde kaydı");
            Assert.AreEqual((6, 3), (B.CargoX, B.CargoY), "yük kaydı");
            Assert.IsTrue(B.FxList.Any(x => x.K == "slide" && x.Obj == "body" && x.N == 1 && x.Unit == body.Id));
            Assert.IsTrue(B.FxList.Any(x => x.K == "slide" && x.Obj == "cargo" && x.N == 1));
            Assert.IsFalse(B.FxList.Any(x => x.K == "dmg"));
            Assert.AreEqual(1, B.Ev.Mode);
        }

        [Test]
        public void Crane_KilledSpecialistOnLanding_BodySlidesContainerLands()
        {
            var B = Stack();
            var u = Specialist(B, 0, Pt(5, 3));
            u.Hp = 1;
            Step(B, 2);
            Assert.IsTrue(u.Dead, "konteyner düşürdü");
            Assert.AreEqual((6, 3), (u.X, u.Y), "gövde itildi");
            Assert.AreEqual(1, B.Ev.Mode);
            Assert.AreEqual("wall", B.Cells[3, 5].T);
        }

        [Test]
        public void Crane_BoltedMachine_HitHoldsCraneWaits()
        {
            var B = Stack(new List<int> { 1, 0, 0, 0, 0, 0 });
            var z = AddMachine(B, "zdron", Pt(5, 3), 3);
            Assert.IsTrue(Baskin.Bolted(B, z));
            Step(B, 2);
            Assert.AreEqual(2, z.Hp, "hasar işler");
            Assert.AreEqual((5, 3), (z.X, z.Y), "cıvata tutar");
            Assert.IsTrue(B.FxList.Any(x => x.K == "bolted" && x.Unit == z.Id));
            Assert.IsTrue(HasFx(B, "istif_bekle"));
            Assert.AreEqual(0, B.Ev.Mode);
        }

        [Test]
        public void Crane_GadgetDiesOnLanding_ScrapBlocks()
        {
            var B = Stack();
            var g = AddGadget(B, "taret", Pt(5, 3), Baskin.Dirs[0]);
            g.Hp = 1;
            Step(B, 2);
            Assert.IsTrue(g.Dead, "aygıt düştü");
            Assert.AreEqual("hurda", B.Cells[3, 5].O?.K, "hurda iniş yerinde");
            Assert.AreEqual(0, B.Ev.Mode, "hurda iniş yerini kapatır");
            Assert.IsTrue(HasFx(B, "istif_bekle"));
            Assert.AreEqual("floor", B.Cells[3, 5].T);
        }

        [Test]
        public void Crane_PushOntoCable_NoSecondHit()
        {
            var B = Stack();
            B.Cells[3, 6].T = "cable";
            var u = Specialist(B, 0, Pt(5, 3));
            int hp = u.Hp;
            Step(B, 2);
            Assert.AreEqual((6, 3), (u.X, u.Y));
            Assert.AreEqual(hp - 1, u.Hp, "olay tavanı: kablo ikinci hasar vermez");
        }

        // ---------- Konteyner yıkılmaz ----------
        [Test]
        public void Container_NotDynamiteNorChargeTarget()
        {
            var B = Stack();
            var maden = Specialist(B, 1, Pt(1, 3));
            maden.Type = "maden";
            maden.Charges = 1;
            B.Cells[2, 1].T = "wall";
            var t = Baskin.Targets(B, maden);
            Assert.IsTrue(Has(t, Pt(1, 2)), "sıradan duvar hedef");
            Assert.IsFalse(Has(t, Pt(2, 3)), "konteyner dinamit hedefi değil");
            var tek = Specialist(B, 0, Pt(2, 4));
            Gear(tek, FacilityGear.Charge, 2);
            Assert.IsFalse(Has(Baskin.ActionTargets(B, tek, Baskin.ActCharge), Pt(2, 3)), "lokum hedefi değil");
            // Olay durumu yoksa (savunma) odanın şartına bakılır
            Assert.IsTrue(Baskin.IsContainer(B, 2, 3));
            var jkRoom = Plan79.Region("jk").First(r => r.Event == "istif");
            B.Ev = null;
            var room = B.Room;
            B.Room = jkRoom;
            Assert.IsTrue(Baskin.IsContainer(B, 2, 3), "savunma tahtasında da konteyner");
            Assert.IsFalse(Has(Baskin.Targets(B, maden), Pt(2, 3)));
            B.Room = room;
            Assert.IsFalse(Baskin.IsContainer(B, 2, 3), "istifsiz odada Shelf duvarı rafındır");
        }

        [Test]
        public void Container_TurncoatDynamiteDoesNotBreach()
        {
            var B = Stack();
            var maden = Specialist(B, 1, Pt(1, 3));
            maden.Type = "maden";
            maden.Charges = 1;
            Baskin.TestApplyAbility(B, maden, 2, 3);
            Assert.AreEqual("wall", B.Cells[3, 2].T, "konteyner yerinde");
            Assert.IsTrue(B.Cells[3, 2].Shelf);
            Assert.AreEqual(1, maden.Charges, "dinamit harcanmaz");
            B.Cells[2, 1].T = "wall";
            Baskin.TestApplyAbility(B, maden, 1, 2);
            Assert.AreEqual("floor", B.Cells[2, 1].T, "sıradan duvar yıkılır");
        }

        [Test]
        public void Spawns_SkipLandingSpots()
        {
            for (int k = 0; k < 20; k++)
            {
                var B = Stack();
                B.QuietTurns = 0;
                B.SpawnPerTurn = 4;
                B.Rs = k * 7919 + 1;
                B.Cells[2, 5].O = new Baskin.Obj { K = "spawner", Hp = 2, Max = 2 };
                Baskin.TestPlaceSpawns(B);
                Assert.IsNotEmpty(B.Spawns, "öbür komşular aday");
                Assert.IsFalse(B.Spawns.Any(s => s.X == 5 && s.Y == 3), "iniş yerinde uyanma yok");
            }
        }

        // ---------- İşaretler ----------
        [Test]
        public void Hazards_ShowLanding_ShoveArrow()
        {
            var B = Stack();
            B.Turn = 1;
            var hv = Baskin.Hazards(B);
            Assert.IsTrue(hv.Marks.Any(m => m.Kind == "container" && m.X == 2 && m.Y == 3));
            Assert.IsTrue(hv.Marks.Any(m => m.Kind == "crane_spot" && m.X == 5 && m.Y == 3));
            Assert.IsEmpty(hv.Lines);
            B.Turn = 2;
            var u = Specialist(B, 0, Pt(5, 3));
            hv = Baskin.Hazards(B);
            var land = hv.Marks.Single(m => m.X == 5 && m.Y == 3);
            Assert.AreEqual("crane_land", land.Kind);
            Assert.AreEqual("VİNÇ 1", land.Label);
            var line = hv.Lines.Single(l => l.Kind == "shove");
            Assert.AreEqual((5, 3, 6, 3, false), (line.X, line.Y, line.X2, line.Y2, line.Hit));
            Assert.IsTrue(hv.Warnings.Any(w => w.Unit == u.Id && w.Damage == 1), "uzmana uyarı");
            B.Cells[3, 6].T = "wall";
            hv = Baskin.Hazards(B);
            Assert.AreEqual("crane_wait", hv.Marks.Single(m => m.X == 5 && m.Y == 3).Kind);
            Assert.AreEqual("VİNÇ BEKLER", hv.Marks.Single(m => m.X == 5 && m.Y == 3).Label);
            Assert.IsTrue(hv.Lines.Single(l => l.Kind == "shove").Hit, "itilmez");
            Assert.AreEqual(0, B.Ev.Mode, "işaretler durumu değiştirmez");
        }

        // ---------- Makine aklı ----------
        [Test]
        public void MachineAvoidsLandingOnMoveTurn()
        {
            var B = Stack();
            var e = AddMachine(B, "dron", Pt(4, 5), 3);
            Assert.AreEqual(-2, Baskin.TestEventPos(B, e, Pt(5, 3)));
            Assert.AreEqual(0, Baskin.TestEventPos(B, e, Pt(6, 3)));
            B.Turn = 3;
            Assert.AreEqual(0, Baskin.TestEventPos(B, e, Pt(5, 3)), "tek turda taşıma yok");
        }
    }
}
