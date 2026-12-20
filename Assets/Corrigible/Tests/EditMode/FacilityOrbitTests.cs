using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Mars finali (Docs/MARS-FINALI-TASARIMI.md §4–5): yörünge istasyonunun şartı <b>Ağırlıksızlık ve fırtına</b> ("yorunge") ve imza
    /// makinesi <b>İtki dronu</b> ("itki"). Ağırlıksızlıkta itilen birim çarpana dek süzülür (bir itmede en çok 1 hasar; cıvata tutar;
    /// çekme süzülmez; itme döngüleri ilk itmede durur). Güneş fırtınası her üçüncü turun sonunda (son tur hariç) siperde durmayan her
    /// birime 1 olay hasarı verir. İtki hattındaki ilk birimi bir kare iter; ağırlıksızlıkta itilen süzülür, dron geri teper.
    /// </summary>
    public class FacilityOrbitTests
    {
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Düz tesis tahtası (kanadın giriş odası, olaysız açılır; kapı bayrakları silinir), şart elle kurulur: siper (3,5) ve
        /// (4,5); ekip (0,7), (1,7), (2,7); tur 1. <paramref name="weightless"/> false ise olay yok (siper bayrağı yine yazılır).</summary>
        static Baskin.BState Orbit(bool weightless = true, List<int> counters = null)
        {
            var p = Params(Wings[0], 41, 1, false);
            if (counters != null) p.Counters = counters;
            var B = Open(p, new List<RoomReport>(), Bal(false));
            Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
            foreach (var c in B.Cells) c.Door = 0;
            // Fırtınanın iki turu (3 ve 6) son tur olmasın (Ek5-S78: saldırı odası 10 → 8 tur)
            Assert.Greater(B.MaxTurns, 6);
            if (weightless) B.Ev = new Baskin.EvState { Id = "yorunge" };
            B.Cells[5, 3].Shelter = true;
            B.Cells[5, 4].Shelter = true;
            B.Turn = 1;
            return B;
        }

        static Baskin.Unit Specialist(Baskin.BState B, int slot, Baskin.Pt at)
        {
            var u = BySlot(B, slot);
            Place(u, at);
            u.Armor = 0;
            u.Ice = 0;
            return u;
        }

        /// <summary>FacilitySignatureTests.Board kalıbı: düz tahta, imza makinesi (1,3)'te niyetiyle, Teknisyen (3,3)'te; isteğe bağlı
        /// ağırlıksızlık ve önlem kademeleri.</summary>
        static Baskin.BState Machine(string type, string kind, bool weightless, List<int> counters = null, int dir = 1)
        {
            var p = Params(Wing("weu_1"), 13, events: false);
            p.Signature = type;
            if (counters != null) p.Counters = counters;
            var b = Open(p, System.Array.Empty<RoomReport>());
            foreach (var c in b.Cells)
            {
                c.T = "floor"; c.O = null; c.Door = 0; c.Vent = 0; c.Smoke = false;
            }
            b.Units.Clear();
            b.Spawns.Clear();
            b.Units.Add(new Baskin.Unit { Id = b.NextId++, Type = type, Side = 'e', X = 1, Y = 3, Hp = 2, Max = 2,
                Intent = new Baskin.Intent { Kind = kind, Dir = dir }, Order = 1 });
            b.Units.Add(new Baskin.Unit { Id = b.NextId++, Type = "tek", Side = 'p', X = 3, Y = 3, Hp = 3, Max = 3 });
            if (weightless) b.Ev = new Baskin.EvState { Id = "yorunge" };
            return b;
        }

        static void ResolveOnly(Baskin.BState b)
        {
            int rng = b.Rs;
            b.MaxTurns = b.Turn;
            Assert.IsTrue(Baskin.EndTurn(b));
            Assert.AreEqual(rng, b.Rs, "niyet uygulaması çekim yapmaz");
        }

        static void Step(Baskin.BState B, int turn)
        {
            B.Turn = turn;
            B.FxList.Clear();
            Baskin.TestEventStep(B);
        }

        static bool HasFx(Baskin.BState B, string obj) => B.FxList.Any(f => f.K == "ev" && f.Obj == obj);

        static List<Baskin.Fx> Pushes(Baskin.BState B, Baskin.Unit u) => B.FxList.Where(f => f.K == "push" && f.Unit == u.Id).ToList();

        /// <summary>Koşu darbesinin tahtası: Teknisyen (0,3), dron (4,3) (can 5); koşu hedefi açık (Assert).</summary>
        static (Baskin.BState B, Baskin.Unit Tek, Baskin.Unit Foe) RushBoard(bool weightless = true)
        {
            var B = Orbit(weightless);
            var tek = Specialist(B, 0, Pt(0, 3));
            var e = AddMachine(B, "dron", Pt(4, 3), 5);
            Assert.IsTrue(Has(Baskin.ActionTargets(B, tek, Baskin.ActRush), Pt(4, 3)), "koşu hedefi");
            return (B, tek, e);
        }

        // ---------- Eşleme ----------
        [Test]
        public void Mars_Def_Event_Machine()
        {
            var mars = GameData.Mars;
            Assert.AreEqual(GameData.MarsId, mars.Id);
            Assert.AreEqual("itki", mars.Enemy);
            Assert.AreEqual("yorunge", mars.Event);
            Assert.AreEqual("yorunge", FacilityMaps.EventFor(mars, FacilityRules.All));
            Assert.IsFalse(GameData.Regions.Any(r => r.Id == GameData.MarsId), "Mars on iki bölgenin dışında");
            Assert.AreEqual(Loc.T("Ağırlıksızlık ve fırtına"), Loc.T(Baskin.RegionEvents["yorunge"].Name));
            Assert.AreEqual(Loc.T("FIRTINA"), Loc.T(Baskin.RegionEvents["yorunge"].Tag));

            var itki = Baskin.UnitTypes["itki"];
            Assert.AreEqual('e', itki.Side);
            CollectionAssert.AreEqual(new[] { "thrust" }, itki.Kinds);
            Assert.AreEqual("İ", itki.Short);
            Assert.AreEqual((2, 2, true), (itki.Hp, itki.Move, itki.Ranged));
            Assert.AreEqual(Loc.T("İtki dronu"), itki.Name);
            Assert.IsTrue(FacilityCounters.SignatureMachine("itki"), "itki imza makinesi (cıvata işler)");
            Assert.AreEqual(4, new Balance().facilityThrustRange);
        }

        [Test]
        public void Weightless_And_Shelter_OnlyWithEvent()
        {
            Assert.IsFalse(Baskin.Weightless(null));
            var off = Orbit(false);
            Assert.IsFalse(Baskin.Weightless(off), "olay yok");
            Assert.IsFalse(Baskin.InShelter(off, 3, 5), "olaysız tahtada siper yok");
            off.Ev = new Baskin.EvState { Id = "istif" };
            Assert.IsFalse(Baskin.Weightless(off), "başka şart");
            var B = Orbit();
            Assert.IsTrue(Baskin.Weightless(B));
            Assert.IsTrue(Baskin.InShelter(B, 3, 5));
            Assert.IsTrue(Baskin.InShelter(B, 4, 5));
            Assert.IsFalse(Baskin.InShelter(B, 2, 5));
            Assert.IsFalse(Baskin.InShelter(B, -1, 5), "tahta dışı");
            StringAssert.Contains("35h", Baskin.Signature(B), "imza siper bayrağını taşır");
            StringAssert.Contains("45h", Baskin.Signature(B));
        }

        // ---------- Plan ----------
        [Test]
        public void Plan_Mars_SheltersInTheAttackRoom_20Seeds()
        {
            Assert.IsFalse(Plan79.Rooms.Any(r => r.Region == GameData.MarsId), "Mars'ın odaları planın 36 odasına girmez");
            for (uint seed = 1; seed <= 20; seed++)
            {
                var plan = FacilityMaps.For(seed);
                var wing = plan.Wing("mars_2");
                Assert.IsNotNull(wing, "mars_2 kanadı: tohum " + seed);
                // Ek 5 (sürüm 16): kanat tek oda, saldırı odası (hedef odası)
                Assert.AreEqual(1, wing.Count);
                Assert.AreEqual(RoomType.Target, wing[0].Type);
                foreach (var r in wing)
                {
                    Assert.AreEqual(GameData.MarsId, r.Region, r.Id);
                    Assert.AreEqual("mars_2", r.SectorId, r.Id);
                    Assert.AreEqual("yorunge", r.Event, r.Id);
                    var siper = r.Parts.Where(p => p.Kind == "siper").ToList();
                    Assert.That(siper.Count, Is.InRange(2, 4), r.Id + ": bir ya da iki siper çifti");
                    Assert.AreEqual(0, siper.Count % 2, r.Id + ": siperler çift çift");
                    Assert.AreSame(r.Cells1, r.Cells3, r.Id + ": kademeden bağımsız");
                    foreach (var s in siper)
                    {
                        Assert.AreEqual(1, s.MinTier, r.Id);
                        int x = s.At.X, y = s.At.Y;
                        var c = r.Cells3[y, x];
                        Assert.IsTrue(c.Shelter, r.Id + ": parça siper karesinde");
                        Assert.AreEqual("floor", c.T, r.Id + ": siper zemin (kablo değil)");
                        Assert.IsNull(c.O, r.Id + ": siper nesnesiz");
                        Assert.AreEqual(0, c.Door, r.Id + ": siper geçitte değil");
                        Assert.AreEqual(0, c.Vent, r.Id + ": siper menfezde değil");
                        Assert.IsFalse(r.West.Any(w => w.X == x && w.Y == y), r.Id + ": siper çıkışta değil");
                        Assert.IsFalse(r.Vents.Any(w => w.X == x && w.Y == y), r.Id);
                        Assert.IsFalse(r.TargetAt.HasValue && r.TargetAt.Value.X == x && r.TargetAt.Value.Y == y, r.Id + ": siper hedefte değil");
                        foreach (var d in Baskin.Dirs)
                        {
                            int nx = x + d[0], ny = y + d[1];
                            if (nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N) continue;
                            Assert.AreNotEqual("spawner", r.Cells3[ny, nx].O?.K, r.Id + ": siper uyanma yanında değil");
                        }
                        Assert.IsTrue(siper.Any(o => System.Math.Abs(o.At.X - x) + System.Math.Abs(o.At.Y - y) == 1), r.Id + ": siperin eşi yanında");
                        Assert.IsFalse(r.BaseCells[y, x].Shelter, r.Id + ": şartsız tahtada siper yok");
                    }
                }
            }
        }

        // ---------- Ağırlıksızlık: süzülme ----------
        [Test]
        public void Drift_UntilEdge_OneDamage_PushFxEachStep()
        {
            var (B, tek, e) = RushBoard();
            ActPreviewed(B, tek, Baskin.ActRush, Pt(4, 3));
            Assert.AreEqual((3, 3), (tek.X, tek.Y), "koşucu makinenin önünde");
            Assert.AreEqual((7, 3), (e.X, e.Y), "kenara dek süzüldü");
            Assert.AreEqual(4, e.Hp, "kenara çarpma 1 hasar");
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 7 }, Pushes(B, e).Select(f => f.X), "her süzülme adımı bir push Fx'i");
            Assert.IsTrue(Pushes(B, e).All(f => f.Dx == 1 && f.Dy == 0 && f.Y == 3));
        }

        [Test]
        public void Drift_IntoWall_OneDamage_RushPushesOnce()
        {
            var (B, tek, e) = RushBoard();
            B.Cells[3, 6].T = "wall";
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((5, 3), (e.X, e.Y), "duvarın önünde durdu");
            Assert.AreEqual(4, e.Hp, "tek çarpma: ikinci itme duvara yeniden vurmaz");
            Assert.AreEqual(2, Pushes(B, e).Count, "süzülmenin iki adımı, ikinci itme yok");
        }

        [Test]
        public void Drift_IntoObject_BothTakeOne()
        {
            var (B, tek, e) = RushBoard();
            B.Cells[3, 6].O = new Baskin.Obj { K = "kalas", Hp = 2, Max = 2 };
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((5, 3), (e.X, e.Y));
            Assert.AreEqual(4, e.Hp, "itilen 1");
            Assert.AreEqual(1, B.Cells[3, 6].O.Hp, "nesne 1");
        }

        [Test]
        public void Drift_IntoUnit_BothTakeOne()
        {
            var (B, tek, e) = RushBoard();
            var other = AddMachine(B, "dron", Pt(7, 3), 3);
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((6, 3), (e.X, e.Y), "birimin önünde durdu");
            Assert.AreEqual(4, e.Hp, "itilen 1");
            Assert.AreEqual((7, 3), (other.X, other.Y), "çarpılan yerinde");
            Assert.AreEqual(2, other.Hp, "çarpılan 1");
        }

        [Test]
        public void Drift_CableHurtsOnce_ThenCrashSparesPushed()
        {
            // Kablo yolda, engel yok: kablo bir kez vurur, kenar çarpması vurmaz
            var (B, tek, e) = RushBoard();
            B.Cells[3, 5].T = "cable";
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((7, 3), (e.X, e.Y), "kablodan geçip süzüldü");
            Assert.AreEqual(4, e.Hp, "bir itmede en çok 1 hasar");

            // Kablo ve duvar: duvara çarpma itilene vurmaz
            (B, tek, e) = RushBoard();
            B.Cells[3, 5].T = "cable";
            B.Cells[3, 7].T = "wall";
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((6, 3), (e.X, e.Y));
            Assert.AreEqual(4, e.Hp, "kablo vurdu, çarpma vurmaz");

            // Kablo ve birim: çarpılan yine 1 alır
            (B, tek, e) = RushBoard();
            B.Cells[3, 5].T = "cable";
            var other = AddMachine(B, "dron", Pt(7, 3), 3);
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((6, 3), (e.X, e.Y));
            Assert.AreEqual(4, e.Hp, "itilen yalnız kablodan 1");
            Assert.AreEqual(2, other.Hp, "çarpılan 1");
        }

        [Test]
        public void NoWeightless_RushPushesTwoSteps_Regression()
        {
            var (B, tek, e) = RushBoard(false);
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActRush, 4, 3));
            Assert.AreEqual((6, 3), (e.X, e.Y), "iki kare itme, süzülme yok");
            Assert.AreEqual(5, e.Hp, "çarpma yok");
            Assert.AreEqual(2, Pushes(B, e).Count);
        }

        [Test]
        public void Sabotage_Drifts_PreviewMatches()
        {
            foreach (bool zeroG in new[] { false, true })
            {
                var B = Orbit(zeroG);
                var tek = Specialist(B, 0, Pt(3, 3));
                tek.Power = 1;
                var e = AddMachine(B, "dron", Pt(4, 3), 5);
                var pv = Baskin.Preview(B, tek.Id, 4, 3);
                Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
                CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Unit), B.FxList.Select(f => f.K + f.X + f.Y + f.Unit), "önizleme = uygulama: " + zeroG);
                if (zeroG)
                {
                    Assert.AreEqual((7, 3), (e.X, e.Y), "sabotaj itmesi süzülür");
                    Assert.AreEqual(3, e.Hp, "sabotaj 1 + kenar çarpması 1");
                    Assert.AreEqual(4, Pushes(B, e).Count);
                }
                else
                {
                    Assert.AreEqual((5, 3), (e.X, e.Y), "tek kare");
                    Assert.AreEqual(4, e.Hp, "yalnız sabotaj");
                    Assert.AreEqual(1, Pushes(B, e).Count);
                }
            }
        }

        [Test]
        public void Bolted_MachineHolds_InWeightless()
        {
            var B = Orbit(true, new List<int> { 1, 0, 0, 0, 0, 0 });
            var tek = Specialist(B, 0, Pt(3, 3));
            tek.Power = 1;
            var z = AddMachine(B, "zdron", Pt(4, 3), 3);
            Assert.IsTrue(Baskin.Bolted(B, z));
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 3));
            Assert.AreEqual((4, 3), (z.X, z.Y), "cıvata tutar");
            Assert.AreEqual(2, z.Hp, "yalnız sabotaj hasarı");
            Assert.IsTrue(B.FxList.Any(f => f.K == "bolted" && f.Unit == z.Id));
            Assert.IsEmpty(Pushes(B, z), "süzülme yok");
        }

        [Test]
        public void Rush_Weightless_Undo()
        {
            var (B, tek, e) = RushBoard();
            AssertUndoRestores(B, b => Baskin.DoAction(b, tek.Id, Baskin.ActRush, 4, 3), "süzülen koşu");
            var foe = Fresh(B, e);
            Assert.AreEqual((4, 3, 5), (foe.X, foe.Y, foe.Hp));
        }

        // ---------- İmza makineleri ağırlıksızlıkta ----------
        [Test]
        public void Ram_Weightless_SinglePushDrifts()
        {
            var b = Machine("tampon", "ram", true);
            var victim = b.Units[1];
            ResolveOnly(b);
            Assert.AreEqual(2, b.Units[0].X, "tampon koştu");
            Assert.AreEqual((7, 3), (victim.X, victim.Y), "kenara dek süzüldü");
            Assert.AreEqual(2, victim.Hp, "tek çarpma");
            Assert.AreEqual(5, Pushes(b, victim).Count, "ikinci itme yok");

            var dry = Machine("tampon", "ram", false);
            ResolveOnly(dry);
            Assert.AreEqual((5, 3), (dry.Units[1].X, dry.Units[1].Y), "olaysız tampon iki kare iter");
            Assert.AreEqual(3, dry.Units[1].Hp);
        }

        [Test]
        public void Pull_Weightless_DoesNotDrift()
        {
            var b = Machine("capa", "pull", true);
            var victim = b.Units[1];
            ResolveOnly(b);
            Assert.AreEqual((2, 3), (victim.X, victim.Y), "çekme bir kare, süzülmez");
            Assert.AreEqual(3, victim.Hp, "çapaya çarpmadı");
            Assert.AreEqual(2, b.Units[0].Hp);
        }

        // ---------- İtki dronu ----------
        [Test]
        public void Thrust_NoWeightless_PushesOneStep()
        {
            var b = Machine("itki", "thrust", false);
            var drone = b.Units[0];
            var victim = b.Units[1];
            Assert.AreEqual(4, b.Moves.ThrustRange);
            var view = Baskin.Intents(b).Single();
            Assert.IsTrue(view.HasTarget && !view.TargetNone);
            Assert.AreEqual((3, 3), (view.TargetX, view.TargetY), "hattın ilk birimi");
            ResolveOnly(b);
            Assert.AreEqual((4, 3), (victim.X, victim.Y), "bir kare");
            Assert.AreEqual(3, victim.Hp, "çarpma yok");
            Assert.AreEqual((1, 3), (drone.X, drone.Y), "olaysız geri tepme yok");
            Assert.AreEqual(2, drone.Hp);
            Assert.IsTrue(b.FxList.Any(f => f.K == "thrust" && f.Unit == drone.Id && f.N == victim.Id));
            Assert.AreEqual(1, Pushes(b, victim).Count);
            Assert.IsEmpty(Pushes(b, drone));
        }

        [Test]
        public void Thrust_Weightless_VictimDrifts_DroneRecoils()
        {
            var b = Machine("itki", "thrust", true);
            var drone = b.Units[0];
            var victim = b.Units[1];
            ResolveOnly(b);
            Assert.AreEqual((7, 3), (victim.X, victim.Y), "itilen kenara dek süzüldü");
            Assert.AreEqual(2, victim.Hp, "kenar çarpması 1");
            Assert.AreEqual((0, 3), (drone.X, drone.Y), "dron ters yöne geri tepti");
            Assert.AreEqual(1, drone.Hp, "geri tepen kenara çarptı");
            int thrust = b.FxList.FindIndex(f => f.K == "thrust" && f.Unit == drone.Id);
            int push = b.FxList.FindIndex(f => f.K == "push");
            Assert.GreaterOrEqual(thrust, 0);
            Assert.Less(thrust, push, "thrust Fx'i itmelerden önce");
            Assert.AreEqual(5, Pushes(b, victim).Count);
            Assert.AreEqual(2, Pushes(b, drone).Count);
            Assert.IsTrue(Pushes(b, drone).All(f => f.Dx == -1 && f.Dy == 0));
        }

        [Test]
        public void Thrust_BoltedDrone_DoesNotRecoil_BoltedVictimHolds()
        {
            var bolt = new List<int> { 1, 0, 0, 0, 0, 0 };
            var b = Machine("itki", "thrust", true, bolt);
            var drone = b.Units[0];
            var victim = b.Units[1];
            Assert.IsTrue(Baskin.Bolted(b, drone));
            ResolveOnly(b);
            Assert.AreEqual((7, 3), (victim.X, victim.Y), "uzman yine süzülür");
            Assert.AreEqual((1, 3), (drone.X, drone.Y), "cıvatalı itki geri tepmez");
            Assert.AreEqual(2, drone.Hp);
            Assert.IsTrue(b.FxList.Any(f => f.K == "bolted" && f.Unit == drone.Id));

            // Hattaki ilk birim cıvatalı makine: yerinde kalır
            var m = Machine("itki", "thrust", true, bolt);
            var z = m.Units[1];
            z.Type = "zdron"; z.Side = 'e'; z.Hp = z.Max = 3;
            m.Units.Add(new Baskin.Unit { Id = m.NextId++, Type = "tek", Side = 'p', X = 6, Y = 6, Hp = 3, Max = 3 });
            Assert.IsTrue(Baskin.Bolted(m, z));
            ResolveOnly(m);
            Assert.AreEqual((3, 3), (z.X, z.Y), "cıvatalı kurban tutar");
            Assert.AreEqual(3, z.Hp);
            Assert.AreEqual((1, 3), (m.Units[0].X, m.Units[0].Y));
        }

        [Test]
        public void Thrust_Range_AndBlockers()
        {
            // Menzil 4: (5,3) vurulur, (6,3) hattın dışında
            var near = Machine("itki", "thrust", false);
            Place(near.Units[1], Pt(5, 3));
            ResolveOnly(near);
            Assert.AreEqual((6, 3), (near.Units[1].X, near.Units[1].Y), "menzil içinde");

            var far = Machine("itki", "thrust", false);
            Place(far.Units[1], Pt(6, 3));
            Assert.IsFalse(Baskin.Intents(far).Single().HasTarget, "menzil dışında hedef yok");
            ResolveOnly(far);
            Assert.AreEqual((6, 3), (far.Units[1].X, far.Units[1].Y));

            // Duvar ve nesne hattı keser
            foreach (var block in new[] { "wall", "obj" })
            {
                var b = Machine("itki", "thrust", true);
                if (block == "wall") b.Cells[3, 2].T = "wall";
                else b.Cells[3, 2].O = new Baskin.Obj { K = "kalas", Hp = 2, Max = 2 };
                ResolveOnly(b);
                Assert.AreEqual((3, 3), (b.Units[1].X, b.Units[1].Y), block + ": hat kesildi");
                Assert.AreEqual((1, 3), (b.Units[0].X, b.Units[0].Y), block + ": geri tepme yok");
                Assert.IsFalse(b.FxList.Any(f => f.K == "thrust"), block);
            }

            // Sis nişanı keser
            var smoke = Machine("itki", "thrust", true);
            smoke.Cells[3, 2].Smoke = true;
            Assert.IsTrue(Baskin.Intents(smoke).Single().TargetNone, "siste nişan yok");
            ResolveOnly(smoke);
            Assert.AreEqual((3, 3), (smoke.Units[1].X, smoke.Units[1].Y));
        }

        // ---------- Güneş fırtınası ----------
        [Test]
        public void Storm_Schedule_EveryThirdTurn_NotLast()
        {
            CollectionAssert.AreEqual(new[] { 3 }, Baskin.EventStepTurns("yorunge", 5));
            CollectionAssert.AreEqual(new[] { 3, 6 }, Baskin.EventStepTurns("yorunge", 7), "kısa nöbet");
            CollectionAssert.AreEqual(new[] { 3, 6 }, Baskin.EventStepTurns("yorunge", 8), "saldırı odası (Ek5-S78)");
            CollectionAssert.AreEqual(new[] { 3, 6 }, Baskin.EventStepTurns("yorunge", 9), "son turda fırtına yok");
            CollectionAssert.AreEqual(new[] { 3, 6, 9 }, Baskin.EventStepTurns("yorunge", 10));

            var B = Orbit();
            B.MaxTurns = 9;
            var hv = Baskin.Hazards(B);
            Assert.AreEqual(Loc.T("FIRTINA"), hv.Turns[3], "şeritte fırtına çipi");
            Assert.AreEqual(Loc.T("FIRTINA"), hv.Turns[6]);
            Assert.IsNull(hv.Turns[2]);
            Assert.IsNull(hv.Turns[4]);
            Assert.IsNull(hv.Turns[9], "son tur hariç");
        }

        [Test]
        public void Storm_HitsOffShelter_ShelterSafe_PlateAbsorbs()
        {
            var B = Orbit();
            var safe = Specialist(B, 0, Pt(3, 5));
            var open = Specialist(B, 1, Pt(1, 1));
            var plated = Specialist(B, 2, Pt(6, 1));
            plated.Armor = 1;
            var m = AddMachine(B, "dron", Pt(5, 2), 3);
            var mSafe = AddMachine(B, "dron", Pt(4, 5), 3);
            var g = AddGadget(B, "taret", Pt(6, 6), Baskin.Dirs[0]);
            int hs = safe.Hp, ho = open.Hp, hp = plated.Hp;

            foreach (int t in new[] { 1, 2, 4, 5 })
            {
                Step(B, t);
                Assert.IsFalse(HasFx(B, "firtina"), "tur " + t + ": fırtına yok");
                Assert.AreEqual(ho, open.Hp, "tur " + t);
                Assert.AreEqual(3, m.Hp, "tur " + t);
            }

            Step(B, 3);
            var board = B.FxList.Single(f => f.K == "ev" && f.Obj == "firtina");
            Assert.AreEqual((-1, -1), (board.X, board.Y), "tahtanın Fx'i");
            Assert.AreEqual(hs, safe.Hp, "siperdeki uzman");
            Assert.AreEqual(3, mSafe.Hp, "siperdeki makine");
            Assert.AreEqual(ho - 1, open.Hp, "açıktaki uzman 1");
            Assert.AreEqual(2, m.Hp, "açıktaki makine 1");
            Assert.AreEqual(1, g.Hp, "aygıt da 1");
            Assert.AreEqual(hp, plated.Hp, "plaka karşıladı");
            Assert.AreEqual(0, plated.Armor);
            Assert.IsTrue(B.FxList.Any(f => f.K == "plate" && f.Unit == plated.Id));
            CollectionAssert.AreEquivalent(new[] { open.Id, plated.Id, m.Id, g.Id },
                B.FxList.Where(f => f.K == "ev" && f.Obj == "firtina_vur").Select(f => f.Unit), "birim başına Fx");
            Assert.IsEmpty(B.Ev.Hurt, "tavan adım sonunda temizlenir");

            Step(B, 6);
            Assert.AreEqual(ho - 2, open.Hp, "6. turda yine");
            Assert.AreEqual(hp - 1, plated.Hp, "plaka kırıldı, şimdi can");
        }

        [Test]
        public void Storm_EventCap_And_LastTurn()
        {
            var B = Orbit();
            var open = Specialist(B, 1, Pt(1, 1));
            int ho = open.Hp;
            B.Ev.Hurt.Add(open.Id);
            Step(B, 3);
            Assert.AreEqual(ho, open.Hp, "olay hasarı tavanı: bu adımda zaten hasar aldı");
            Assert.IsTrue(HasFx(B, "firtina"));

            B.MaxTurns = 9;
            Step(B, 9);
            Assert.IsFalse(HasFx(B, "firtina"), "son turda fırtına yok");
            Assert.AreEqual(ho, open.Hp);
            Step(B, 6);
            Assert.AreEqual(ho - 1, open.Hp);
        }

        [Test]
        public void Storm_ViaEndTurn()
        {
            var B = Orbit();
            var safe = Specialist(B, 0, Pt(3, 5));
            var open = Specialist(B, 1, Pt(1, 1));
            int hs = safe.Hp, ho = open.Hp;
            B.Turn = 3;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(4, B.Turn);
            Assert.AreEqual(hs, safe.Hp);
            Assert.AreEqual(ho - 1, open.Hp);
            Assert.IsTrue(HasFx(B, "firtina"));
        }

        // ---------- İşaretler ----------
        [Test]
        public void Hazards_ShelterMarks_Labels_Warnings()
        {
            var B = Orbit();
            var safe = Specialist(B, 0, Pt(3, 5));
            var open = Specialist(B, 1, Pt(1, 1));
            var plated = Specialist(B, 2, Pt(6, 1));
            plated.Armor = 1;
            string tag = Loc.T("FIRTINA");

            B.Turn = 3;
            var hv = Baskin.Hazards(B);
            Assert.AreEqual("yorunge", hv.Event);
            Assert.AreEqual(Loc.T("Ağırlıksızlık ve fırtına"), hv.Name);
            var marks = hv.Marks.Where(m => m.Kind == "shelter").ToList();
            CollectionAssert.AreEqual(new[] { (3, 5), (4, 5) }, marks.Select(m => (m.X, m.Y)), "siper kalıcı işaret");
            Assert.AreEqual(Loc.F("FIRTINA {0}", 1), marks[0].Label, "fırtına turu");
            Assert.IsNull(marks[1].Label, "etiket ilk siperde");
            Assert.AreEqual(tag, hv.Next);
            var w = hv.Warnings.Single(x => x.Unit == open.Id);
            Assert.AreEqual(1, w.Damage);
            Assert.AreEqual(Loc.F("{0}: {1} hasar", tag, 1), w.Text);
            Assert.IsFalse(hv.Warnings.Any(x => x.Unit == safe.Id), "siperdekine uyarı yok");
            Assert.AreEqual(Loc.F("{0}: buz ya da zırh karşılar", tag), hv.Warnings.Single(x => x.Unit == plated.Id).Text);
            Assert.AreEqual(1, plated.Armor, "işaretler durumu değiştirmez");

            B.Turn = 2;
            hv = Baskin.Hazards(B);
            Assert.AreEqual(Loc.F("FIRTINA {0}", 2), hv.Marks.First(m => m.Kind == "shelter").Label, "fırtınadan önceki tur");
            Assert.IsNull(hv.Next);
            Assert.IsEmpty(hv.Warnings);

            B.Turn = 4;
            hv = Baskin.Hazards(B);
            Assert.IsTrue(hv.Marks.Where(m => m.Kind == "shelter").All(m => m.Label == null), "takvim dışı turda etiket yok");
            Assert.AreEqual(2, hv.Marks.Count(m => m.Kind == "shelter"));
            Assert.IsEmpty(hv.Warnings);

            B.Turn = 5;
            Assert.AreEqual(Loc.F("FIRTINA {0}", 2), Baskin.Hazards(B).Marks.First(m => m.Kind == "shelter").Label);
        }

        // ---------- Makine aklı ----------
        [Test]
        public void MachineSeeksShelterOnStormTurn()
        {
            var B = Orbit();
            var e = AddMachine(B, "dron", Pt(6, 6), 3);
            B.Turn = 3;
            Assert.AreEqual(-1.5, Baskin.TestEventPos(B, e, Pt(2, 2)), 1e-9, "fırtına turunda siper dışı");
            Assert.AreEqual(0, Baskin.TestEventPos(B, e, Pt(3, 5)), 1e-9, "siper");
            B.Turn = 4;
            Assert.AreEqual(0, Baskin.TestEventPos(B, e, Pt(2, 2)), 1e-9, "fırtınasız tur");
        }
    }
}
