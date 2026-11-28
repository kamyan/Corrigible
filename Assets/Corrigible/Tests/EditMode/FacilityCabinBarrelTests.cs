using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Bina şartları ikinci aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9): SOLACE'ın gökdelen asansörü ("kabin") ve
    /// EMBER'in varilleri ("varil"). Kabin yük asansörünün duraklarını paylaşır, yolculuk evresi ve iniş hasarı yoktur: kalkış turunda
    /// (çift turlar, son iki tur hariç) kabinin durağındaki birim öbür durağa konur; iniş durağı doluysa kabin bekler; boş kabin de geçer.
    /// Varil tüpün fitilini paylaşır: darbe alan varil hasar almaz, bir tur sonra patlar, dört komşusundaki herkes 1 hasar alır; zincir,
    /// itme ve nesne hasarı yok. Eski kimlikler (asansor, turnike, tup, gaz) dokunulmadan kalır (RaidEventTests).
    /// </summary>
    public class FacilityCabinBarrelTests
    {
        static Baskin.BState Empty(string ev)
        {
            var B = Baskin.Create(new RaidParams { Seed = 11, MissionKind = "server" });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) B.Cells[y, x] = new Baskin.Cell { T = "floor" };
            B.Cells[0, 7].O = new Baskin.Obj { K = "node", Hp = 4, Max = 4 };
            foreach (var u in B.Units.Where(u => u.Side == 'e')) u.Dead = true;
            var team = B.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 0; team[0].Y = 0; team[1].X = 0; team[1].Y = 7; team[2].X = 7; team[2].Y = 7;
            B.Spawns.Clear();
            B.Ev = new Baskin.EvState { Id = ev };
            return B;
        }

        static Baskin.Unit Machine(Baskin.BState B, string type, int x, int y, int hp)
        {
            var T = Baskin.UnitTypes[type];
            var u = new Baskin.Unit { Id = B.NextId++, Type = type, Side = 'e', X = x, Y = y, Hp = hp, Max = hp, Armor = T.Armor, Order = 1 };
            B.Units.Add(u);
            return u;
        }

        static Baskin.Unit Team(Baskin.BState B, string type, int x, int y)
        {
            var u = B.Units.First(v => v.Type == type);
            u.X = x; u.Y = y;
            return u;
        }

        static Baskin.BState Cabin()
        {
            var B = Empty("kabin");
            B.Ev.P = new Baskin.Pt(2, 3); B.Ev.Q = new Baskin.Pt(5, 3); B.Ev.Mode = 0;
            B.MaxTurns = 6;
            return B;
        }

        // ---------- Eşleme ve plan ----------
        [Test]
        public void Rules_MapInAndMe_FlagsOffKeepTodaysEvents()
        {
            var sol = GameData.Region("in");
            var emb = GameData.Region("me");
            Assert.AreEqual("kabin", FacilityMaps.EventFor(sol, FacilityRules.All));
            Assert.AreEqual("varil", FacilityMaps.EventFor(emb, FacilityRules.All));
            Assert.AreEqual("turnike", FacilityMaps.EventFor(sol, FacilityRules.None));
            Assert.AreEqual("gaz", FacilityMaps.EventFor(emb, FacilityRules.None));
            Assert.AreEqual("turnike", FacilityMaps.EventFor(sol, new FacilityRules(true, true, true, true, false, true)));
            Assert.AreEqual("varil", FacilityMaps.EventFor(emb, new FacilityRules(true, true, true, true, false, true)));
            Assert.AreEqual("gaz", FacilityMaps.EventFor(emb, new FacilityRules(true, true, true, true, true, false)));
            Assert.IsTrue(FacilityRules.Of(new Balance()).Equals(FacilityRules.All));
            Assert.AreEqual("Gökdelen", sol.Building);
            CollectionAssert.AreEqual(new[] { "Lobi", "Asansör holü", "Sunucu katı" }, new[] { sol.Sector(0), sol.Sector(1), sol.Sector(2) });
            Assert.AreEqual("Akaryakıt deposu", emb.Building, "EMBER: Mars finali turunda adı değişti");
            CollectionAssert.AreEqual(new[] { "Dolum sahası", "Varil ambarı", "Pompa dairesi" }, new[] { emb.Sector(0), emb.Sector(1), emb.Sector(2) });
            var sim = Simulation.NewGame(79, new Balance());
            Assert.AreEqual(sol.FacilityNote, sim.RegionNote("in"));
            Assert.AreEqual(emb.FacilityNote, sim.RegionNote("me"));
        }

        [Test]
        public void Plan_InHasStops_MeHasThreeBarrels_30Seeds()
        {
            for (uint seed = 1; seed <= 30; seed++)
            {
                var plan = FacilityMaps.For(seed);
                foreach (var r in plan.Region("in"))
                {
                    if (r.Type == RoomType.Entry) { Assert.IsNull(r.Event, r.Id); continue; }
                    Assert.AreEqual("kabin", r.Event, r.Id);
                    Assert.AreEqual(2, r.Parts.Count(p => p.Kind == "durak"), r.Id + ": iki durak");
                    Assert.AreEqual(0, r.Ev3.Mode, r.Id + ": kabin uzak durakta başlar");
                }
                foreach (var r in plan.Region("me"))
                {
                    if (r.Type == RoomType.Entry) { Assert.IsNull(r.Event, r.Id); continue; }
                    Assert.AreEqual("varil", r.Event, r.Id);
                    var barrels = r.Parts.Where(p => p.Kind == "varil").ToList();
                    Assert.AreEqual(3, barrels.Count, r.Id + ": üç varil");
                    Assert.IsTrue(barrels.All(p => p.MinTier == 1), r.Id + ": kademeden bağımsız");
                    foreach (var b in barrels) Assert.AreEqual("varil", r.Cells3[b.At.Y, b.At.X].O?.K, r.Id + ": varil nesnesi");
                }
            }
        }

        // ---------- Kabin ----------
        [Test]
        public void Cabin_CarriesRider_OnEvenTurns_NoDamage_NoBolt()
        {
            var B = Cabin();
            var tek = Team(B, "tek", 2, 3);
            int hp = tek.Hp;
            B.Turn = 1;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((2, 3), (tek.X, tek.Y), "tek turda kalkış yok");
            Assert.AreEqual(0, B.Ev.Mode);
            Assert.IsTrue(Baskin.EndTurn(B));   // tur 2
            Assert.AreEqual((5, 3), (tek.X, tek.Y), "kabin içindekini öbür durağa taşıdı");
            Assert.AreEqual(hp, tek.Hp, "iniş hasarı yok");
            Assert.AreEqual(1, B.Ev.Mode);
            Assert.IsFalse(tek.Cab, "yolculuk evresi yok");
            // Makine de taşınır (tarafa bakmaz)
            var m = Machine(B, "bakim", 5, 3, 3);
            tek.X = 0; tek.Y = 0;
            Assert.IsTrue(Baskin.EndTurn(B));   // tur 3
            m.X = 5; m.Y = 3; m.Intent = null;
            int fx = B.FxList.Count;
            Assert.IsTrue(Baskin.EndTurn(B));   // tur 4: kalkış (makine sonra planda yürüyebilir; taşınma efekti kanıttır)
            Assert.IsTrue(B.FxList.Skip(fx).Any(x => x.K == "ev" && x.Obj == "kabin_in" && x.Unit == m.Id && x.X == 2 && x.Y == 3), "makine de taşınır");
            Assert.AreEqual(0, B.Ev.Mode);
        }

        [Test]
        public void Cabin_WaitsWhenLandingOccupied_EmptyCarStillMoves_NotInLastTurns()
        {
            var B = Cabin();
            var tek = Team(B, "tek", 2, 3);
            var emp = Team(B, "emp", 5, 3);
            int hp = emp.Hp;
            B.Turn = 2;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((2, 3), (tek.X, tek.Y), "iniş durağı dolu: kabin bekler");
            Assert.AreEqual(hp, emp.Hp, "durakta bekleyen hasar almaz");
            Assert.AreEqual(0, B.Ev.Mode);
            // Boş kabin de geçer
            var C = Cabin();
            C.Turn = 2;
            Assert.IsTrue(Baskin.EndTurn(C));
            Assert.AreEqual(1, C.Ev.Mode, "boş kabin öbür durağa geçti");
            // Son iki turda kalkış yok (6 turluk odada 2 ve 4)
            CollectionAssert.AreEqual(new[] { 2, 4 }, Baskin.EventStepTurns("kabin", 6));
            CollectionAssert.AreEqual(new[] { 2, 4, 6, 8 }, Baskin.EventStepTurns("kabin", 10));
        }

        [Test]
        public void Cabin_Hazards_ShowCarStop_AndGhostOnDepartureTurn()
        {
            var B = Cabin();
            var tek = Team(B, "tek", 2, 3);
            B.Turn = 2;
            string before = Baskin.Signature(B);
            var hz = Baskin.Hazards(B);
            Assert.AreEqual("kabin", hz.Event);
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "stop_cab" && k.X == 2 && k.Y == 3));
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "stop" && k.X == 5 && k.Y == 3));
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "ghost" && k.X == 5 && k.Y == 3 && k.Unit == tek.Id), "yolcunun iniş yeri");
            Assert.AreEqual("KABİN", hz.Turns[2]);
            Assert.AreEqual(before, Baskin.Signature(B), "önizleme durumu değiştirmez");
        }

        // ---------- Varil ----------
        static Baskin.BState Barrel(out Baskin.Fuse f)
        {
            var B = Empty("varil");
            f = new Baskin.Fuse { X = 3, Y = 3 };
            B.Ev.Fuses = new List<Baskin.Fuse> { f };
            B.Cells[3, 3].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            return B;
        }

        [Test]
        public void Barrel_HitLightsIt_ExplodesNextTurn_FourSidesOnly()
        {
            var B = Barrel(out var f);
            var tek = Team(B, "tek", 3, 2);
            var m = Machine(B, "bakim", 4, 3, 3);
            var diag = Machine(B, "bakim", 4, 4, 3);
            int hp = tek.Hp;
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 3), "varile sabotaj");
            Assert.AreEqual("varil", B.Cells[3, 3].O?.K, "varil kırılmaz, tutuşur");
            Assert.AreEqual(B.Turn + 1, f.Due);
            m.Intent = null; diag.Intent = null;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsNotNull(B.Cells[3, 3].O, "aynı evrede patlamaz");
            m.X = 4; m.Y = 3; m.Intent = null; diag.X = 4; diag.Y = 4; diag.Intent = null;
            tek.X = 3; tek.Y = 2;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsNull(B.Cells[3, 3].O, "patlayan varil kalkar");
            Assert.AreEqual(hp - 1, tek.Hp, "komşu uzman 1 hasar");
            Assert.AreEqual(2, m.Hp, "komşu makine 1 hasar");
            Assert.AreEqual(3, diag.Hp, "çapraz etkilenmez");
        }

        [Test]
        public void Barrel_NoChain_NoObjectDamage_AndDamageCap()
        {
            var B = Empty("varil");
            var f1 = new Baskin.Fuse { X = 3, Y = 3, Due = 2 };
            var f2 = new Baskin.Fuse { X = 3, Y = 4, Due = 0 };
            B.Ev.Fuses = new List<Baskin.Fuse> { f1, f2 };
            B.Cells[3, 3].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            B.Cells[4, 3].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };   // komşu varil (3,4)
            B.Cells[3, 4].O = new Baskin.Obj { K = "civ", Hp = 2, Max = 2 };     // komşu sivil (4,3)
            var m = Machine(B, "bakim", 4, 2, 3);
            B.Turn = 2;
            // İlk varilin patlaması komşu nesneye (sivil) ve komşu varile işlemez
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsNull(B.Cells[3, 3].O);
            Assert.AreEqual(2, B.Cells[3, 4].O.Hp, "nesne hasarı yok");
            Assert.AreEqual(0, f2.Due, "zincir yok");
            Assert.AreEqual("varil", B.Cells[4, 3].O?.K, "komşu varil yerinde");
            // Tavan: iki varilin ortak komşusu tek adımda en çok 1 hasar alır
            var C = Empty("varil");
            C.Ev.Fuses = new List<Baskin.Fuse> { new Baskin.Fuse { X = 2, Y = 3, Due = 2 }, new Baskin.Fuse { X = 4, Y = 3, Due = 2 } };
            C.Cells[3, 2].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            C.Cells[3, 4].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            var mid = Machine(C, "bakim", 3, 3, 3);
            mid.Intent = null;
            C.Turn = 2;
            Assert.IsTrue(Baskin.EndTurn(C));
            Assert.AreEqual(2, mid.Hp, "iki varil, tek hasar (olay tavanı)");
        }

        /// <summary>Patlayan robot varilin yanında infilak ederse varili tutuşturur (makine evresi olay adımı değil); varil bir tur sonra
        /// patlar: aynı köşe iki turda iki kez patlar.</summary>
        [Test]
        public void Barrel_RobotBlastLightsIt_InMachinePhase()
        {
            var B = Barrel(out var f);
            var bomb = Machine(B, "bomba", 3, 4, 1);
            bomb.Intent = new Baskin.Intent { Kind = "blast", Dir = 0 };
            int turn = B.Turn;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(bomb.Dead, "robot infilak etti");
            Assert.AreEqual("varil", B.Cells[3, 3].O?.K, "varil kırılmadı");
            Assert.AreEqual(turn + 1, f.Due, "robotun patlaması fitili kurdu");
            var m = Machine(B, "bakim", 4, 3, 3);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsNull(B.Cells[3, 3].O, "bir tur sonra varil patladı");
        }

        [Test]
        public void Barrel_Hazards_HotAndBlastArea_StripGlyph()
        {
            var B = Barrel(out var f);
            f.Due = 3;
            B.Turn = 2;
            var hz = Baskin.Hazards(B);
            Assert.AreEqual("varil", hz.Event);
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "barrel_hot" && k.X == 3 && k.Y == 3));
            Assert.AreEqual(4, hz.Marks.Count(k => k.Kind == "barrel_blast"));
            B.Cells[3, 4].O = new Baskin.Obj { K = "civ", Hp = 2, Max = 2 };
            Assert.AreEqual(3, Baskin.Hazards(B).Marks.Count(k => k.Kind == "barrel_blast"), "nesne karesi işaretlenmez (patlama nesneye işlemez)");
            Assert.AreEqual("VARİL", hz.Turns[3]);
            Assert.IsNull(hz.Turns[4]);
        }
    }
}
