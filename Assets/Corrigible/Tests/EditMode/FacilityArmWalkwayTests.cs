using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Bina şartları ilk aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9): PARAGON'un robot kolu ("robotkol") ve EDDY'nin
    /// havalimanı terminalindeki yürüyen yol ("yuruyenyol"). Robot kol kaynak kolunun kurulumunu ve çizimini paylaşır; darbe dönüşü
    /// değiştirmez (kaide yine hasar almaz). Yürüyen yolda okun yönüne atılan adım sayılmaz (banda binmek 1, ters yön normal); kimse
    /// kaymaz, takvim ve hasar yok. Eski kimlikler (kaynak, suzgec) örnek tahta için dokunulmadan kalır (RaidEventTests). Eşleme
    /// <see cref="FacilityRules"/> ile; adlar bayraktan bağımsız (Havalimanı terminali).
    /// </summary>
    public class FacilityArmWalkwayTests
    {
        /// <summary>Boş tahta (RaidEventTests.Empty ile aynı): her yer zemin, makineler devre dışı, ekip köşelerde.</summary>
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

        static Baskin.BState Arm()
        {
            var B = Empty("robotkol");
            B.Ev.P = new Baskin.Pt(3, 3); B.Ev.Mode = 1;
            B.Cells[3, 3].O = new Baskin.Obj { K = "kol", Hp = 1, Max = 1 };
            return B;
        }

        // ---------- Eşleme ----------
        [Test]
        public void Rules_MapCnAndSea_FlagsOffKeepTodaysEvents()
        {
            var cn = GameData.Region("cn");
            var sea = GameData.Region("sea");
            Assert.AreEqual("robotkol", FacilityMaps.EventFor(cn, FacilityRules.All));
            Assert.AreEqual("yuruyenyol", FacilityMaps.EventFor(sea, FacilityRules.All));
            Assert.AreEqual("kaynak", FacilityMaps.EventFor(cn, FacilityRules.None));
            Assert.AreEqual("suzgec", FacilityMaps.EventFor(sea, FacilityRules.None));
            Assert.AreEqual("kaynak", FacilityMaps.EventFor(cn, new FacilityRules(true, true, false, true)), "robot kol bayrağı kapalı");
            Assert.AreEqual("yuruyenyol", FacilityMaps.EventFor(sea, new FacilityRules(true, true, false, true)), "öbür bayrak etkilenmez");
            Assert.AreEqual("suzgec", FacilityMaps.EventFor(sea, new FacilityRules(true, true, true, false)), "yürüyen yol bayrağı kapalı");
            Assert.IsTrue(FacilityRules.Of(new Balance()).Equals(FacilityRules.All), "varsayılan denge bütün şartları açar");
            Assert.AreEqual("kaynak", cn.Event, "bugünkü olay değişmez");
            Assert.AreEqual("suzgec", sea.Event);
            StringAssert.Contains("darbe", Baskin.RegionEvents["kaynak"].Desc, "kaynak kolunun kuralı örnek tahta için aynı");
        }

        [Test]
        public void Plan_CnSameGeometry_SeaHasBelts()
        {
            FacilityMaps.ClearCache();
            var on = FacilityMaps.For(79);
            foreach (var r in on.Region("cn"))
            {
                if (r.Type == RoomType.Entry) { Assert.IsNull(r.Event, r.Id + " giriş şartsız"); continue; }
                Assert.AreEqual("robotkol", r.Event, r.Id);
                Assert.IsTrue(r.Parts.Any(p => p.Kind == "kol"), r.Id + " kaide parçası");
            }
            var off = FacilityMaps.For(79, FacilityRules.None);
            CollectionAssert.AreEqual(off.Region("cn").Select(FacilityMaps.Dump).ToList(),
                FacilityMaps.For(79).Region("cn").Select(FacilityMaps.Dump).Select(d => d.Replace("|robotkol|", "|kaynak|")).ToList(),
                "cn: geometri ve parçalar aynı, yalnız olay kimliği farklı");
        }

        /// <summary>Bantlar: ara odada bir, hedefte iki zıt yönlü düz dizi (2–5 kare); geçit, menfez, kablo ve çıkışa bitişik değil. 40 tohum.</summary>
        [Test]
        public void Plan_Belts_OneInMiddle_TwoOppositeInTarget_40Seeds()
        {
            int targets = 0, twoBelts = 0;
            for (uint seed = 1; seed <= 40; seed++)
                foreach (var r in FacilityMaps.For(seed).Region("sea"))
                {
                    if (r.Type == RoomType.Entry) { Assert.IsFalse(r.Parts.Any(p => p.Kind == "bant"), r.Id); continue; }
                    Assert.AreEqual("yuruyenyol", r.Event, r.Id);
                    var belts = r.Parts.Where(p => p.Kind == "bant").ToList();
                    var runs = belts.GroupBy(p => p.Dir).ToList();
                    Assert.GreaterOrEqual(belts.Count, 2, r.Id);
                    if (r.Type == RoomType.Middle) Assert.AreEqual(1, runs.Count, r.Id + ": ara odada tek bant");
                    else
                    {
                        targets++;
                        Assert.LessOrEqual(runs.Count, 2, r.Id);
                        if (runs.Count == 2) { twoBelts++; Assert.AreEqual(2, System.Math.Abs(runs[0].Key - runs[1].Key), r.Id + ": iki bant zıt yönlü"); }
                    }
                    foreach (var run in runs)
                    {
                        Assert.LessOrEqual(run.Count(), 5, r.Id);
                        var d = Baskin.Dirs[run.Key];
                        // Düz dizi: bütün kareler aynı doğru üzerinde, ardışık
                        bool horizontal = d[1] == 0;
                        Assert.AreEqual(1, run.Select(p => horizontal ? p.At.Y : p.At.X).Distinct().Count(), r.Id + ": düz");
                        var along = run.Select(p => horizontal ? p.At.X : p.At.Y).OrderBy(v => v).ToList();
                        Assert.AreEqual(along.Count - 1, along[along.Count - 1] - along[0], r.Id + ": ardışık");
                    }
                    var cells = r.Cells3;
                    foreach (var b in belts)
                    {
                        var c = cells[b.At.Y, b.At.X];
                        Assert.AreEqual("floor", c.T, r.Id + " bant zeminde");
                        Assert.AreEqual(0, c.Door, r.Id); Assert.AreEqual(0, c.Vent, r.Id);
                        Assert.AreEqual(b.Dir + 1, c.Belt, r.Id + ": hücre bayrağı parçayla aynı");
                        // Çıkışlara (batı girişi, Door 1) ve komşularına bant konmaz
                        for (int y = 0; y < Baskin.N; y++)
                            for (int x = 0; x < Baskin.N; x++)
                                if (cells[y, x].Door == 1) Assert.Greater(System.Math.Abs(x - b.At.X) + System.Math.Abs(y - b.At.Y), 1, r.Id + ": çıkışa bitişik bant");
                    }
                }
            Assert.AreEqual(targets, twoBelts, $"hedef odaların hepsinde iki zıt bant ({twoBelts}/{targets})");
        }

        // ---------- Robot kol ----------
        [Test]
        public void RobotArm_StrikesEveryTurn_HitsDoNotTurnIt_BaseTakesNoDamage()
        {
            var B = Arm();
            var tek = Team(B, "tek", 4, 3);
            int hp = tek.Hp;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(hp - 1, tek.Hp, "önündeki kareye vurur");
            Assert.AreEqual(2, B.Ev.Mode, "saat yönünde çeyrek döner");
            Assert.IsTrue(B.Log.Any(l => l.Text.StartsWith("Robot kol ")), "telsiz kuralın adıyla yazar");
            Assert.IsFalse(B.Log.Any(l => l.Text.StartsWith("Kaynak kolu ")));
            var m = Machine(B, "bakim", 3, 4, 3);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(2, m.Hp, "makineye de vurur (kural tarafa bakmaz)");
            Assert.AreEqual(3, B.Ev.Mode);
            m.X = 6; m.Y = 6;
            Team(B, "tek", 3, 2);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 3), "kola sabotaj");
            Assert.AreEqual(0, B.Ev.Count, "darbe sayılmaz");
            Assert.AreEqual(1, B.Cells[3, 3].O.Hp, "kaide hasar almaz");
            Assert.AreEqual("kol", B.Cells[3, 3].O.K);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, B.Ev.Mode, "darbeye rağmen yalnız bir adım (kaynak kolu iki adım dönerdi)");
        }

        [Test]
        public void RobotArm_Undo_AndHazards_NextTileOneStep()
        {
            var B = Arm();
            var tek = Team(B, "tek", 4, 3);
            string before = Baskin.Signature(B);
            var hz = Baskin.Hazards(B);
            Assert.AreEqual("robotkol", hz.Event);
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "weld" && k.X == 4 && k.Y == 3));
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "weld_next" && k.X == 3 && k.Y == 4), "sıradaki kare bir adım ötede");
            Assert.AreEqual(1, hz.Warnings.Single(w => w.Unit == tek.Id).Damage);
            Assert.AreEqual(before, Baskin.Signature(B), "önizleme durumu değiştirmez");
            Team(B, "tek", 3, 2);
            string beforeHit = Baskin.Signature(B);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 3));
            Assert.IsTrue(Baskin.Hazards(B).Marks.Any(k => k.Kind == "weld_next" && k.X == 3 && k.Y == 4), "darbe sıradaki kareyi değiştirmez");
            Assert.IsTrue(Baskin.Undo(B));
            Assert.AreEqual(beforeHit, Baskin.Signature(B));
        }

        // ---------- Yürüyen yol ----------
        static Baskin.BState Walkway(int dir)
        {
            var B = Empty("yuruyenyol");
            for (int x = 1; x <= 4; x++) B.Cells[3, x].Belt = dir + 1;
            return B;
        }

        [Test]
        public void Walkway_StepsAlongArrowAreFree_BoardingAndAgainstCostAsUsual()
        {
            var B = Walkway(1);   // doğuya akan 4 karelik bant: (1,3)…(4,3)
            var tek = Team(B, "tek", 0, 3);
            int move = Baskin.UnitTypes["tek"].Move;
            Assert.AreEqual(3, move, "kurulum: Teknisyen 3 kare yürür");
            var reach = Baskin.Reachable(B, tek);
            Assert.IsTrue(reach.Any(p => p.X == 6 && p.Y == 3), "binmek 1, bant boyu bedava, sonra 2 adım");
            Assert.IsFalse(reach.Any(p => p.X == 7 && p.Y == 3));
            var path = Baskin.WalkPath(B, tek, move, 6, 3);
            Assert.IsNotNull(path);
            Assert.AreEqual(7, path.Count, "yol bandın üstünden geçer");
            Assert.IsTrue(path.All(p => p.Y == 3));

            var W = Walkway(3);   // batıya akan bant: doğuya yürümek normal bedel
            var t2 = Team(W, "tek", 0, 3);
            var r2 = Baskin.Reachable(W, t2);
            Assert.IsTrue(r2.Any(p => p.X == 3 && p.Y == 3));
            Assert.IsFalse(r2.Any(p => p.X == 4 && p.Y == 3), "ters yön normal bedel");
        }

        [Test]
        public void Walkway_LastStepBoarding_RidesTheRest_AndMachinesUseItToo()
        {
            var B = Walkway(1);
            var tek = Team(B, "tek", 1, 0);   // üçüncü (son) adım banda biner: (1,1), (1,2), (1,3)
            var reach = Baskin.Reachable(B, tek);
            Assert.IsTrue(reach.Any(p => p.X == 4 && p.Y == 3), "son adımla binen bandın kalanını bedava geçer");
            Assert.IsFalse(reach.Any(p => p.X == 5 && p.Y == 3), "bandın ucundan sonra adım kalmadı");
            var m = Machine(B, "bakim", 0, 3, 3);
            int mm = Baskin.UnitTypes["bakim"].Move;
            var mr = Baskin.Reachable(B, m);
            Assert.IsTrue(mr.Any(p => p.X == 4 + mm - 1 && p.Y == 3), "kural tarafa bakmaz: makine de bandı kullanır");
        }

        [Test]
        public void Walkway_Hazards_PersistentArrows_NoSchedule_NoDrift()
        {
            var B = Walkway(1);
            var tek = Team(B, "tek", 2, 3);
            string before = Baskin.Signature(B);
            var hz = Baskin.Hazards(B);
            Assert.AreEqual("yuruyenyol", hz.Event);
            Assert.AreEqual(4, hz.Marks.Count(k => k.Kind == "belt_e"));
            Assert.IsTrue(hz.Turns.All(t => t == null), "takvim yok");
            Assert.IsEmpty(hz.Warnings);
            Assert.AreEqual(before, Baskin.Signature(B));
            StringAssert.Contains("w2", Baskin.Signature(B), "bant imzaya girer");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((2, 3), (tek.X, tek.Y), "bant kimseyi kendiliğinden taşımaz");
        }

        // ---------- Adlar ve kampanya ----------
        [Test]
        public void Names_AirportTerminal_AndRegionNotes()
        {
            var sea = GameData.Region("sea");
            Assert.AreEqual("Havalimanı terminali", sea.Building);
            CollectionAssert.AreEqual(new[] { "Gidiş holü", "Kapı iskelesi", "Bagaj holü" }, new[] { sea.Sector(0), sea.Sector(1), sea.Sector(2) });
            StringAssert.Contains("okun yönüne atılan adım sayılmaz", sea.FacilityNote);
            StringAssert.DoesNotContain("adım", sea.BuildingNote, "bina notu iki hâle de uyar (bayrak kapalıyken süzgeç)");
            var cn = GameData.Region("cn");
            Assert.AreEqual("Otomobil fabrikası", cn.Building, "PARAGON: Mars finali turunda bina adı değişti, kanatlar kaldı");
            Assert.IsNotNull(cn.FacilityNote);

            var sim = Simulation.NewGame(79, new Balance());
            Assert.AreEqual("robotkol", sim.RegionEvent("cn"));
            Assert.AreEqual("yuruyenyol", sim.RegionEvent("sea"));
            Assert.AreEqual(sea.FacilityNote, sim.RegionNote("sea"));
            Assert.AreEqual(cn.FacilityNote, sim.RegionNote("cn"));
            var old = Simulation.NewGame(79, new Balance { facilityRobotArm = false, facilityWalkway = false });
            Assert.AreEqual("kaynak", old.RegionEvent("cn"));
            Assert.AreEqual("suzgec", old.RegionEvent("sea"));
            Assert.AreEqual(sea.BuildingNote, old.RegionNote("sea"));
        }
    }
}
