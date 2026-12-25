using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Bina şartları dördüncü aşama (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §B.9): HEADWATER'ın kereste yığınları ("kereste",
    /// Yangın) ve BOREALIS'in soğuk koridoru ("koridor"). Kereste: yığın siperdir; atış, alev ya da patlama değen yığın bir tur sonra
    /// yanar ve kalkar; EMP ve sabotaj ateş değildir; zincir, hasar ve RNG yok. Koridor: koridorda duran birim darbeden 1 fazla hasar
    /// alır (olay hasarı tavanı: oyuncu turu + makine evresinde bir kez; buz ve plaka fazlayı da emer). Eski kimlikler (tup, kriyo)
    /// dokunulmadan kalır.
    /// </summary>
    public class FacilityLumberColdTests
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

        static Baskin.BState Lumber(out Baskin.Fuse f, int x = 3, int y = 3)
        {
            var B = Empty("kereste");
            f = new Baskin.Fuse { X = x, Y = y };
            B.Ev.Fuses = new List<Baskin.Fuse> { f };
            B.Cells[y, x].O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            return B;
        }

        // ---------- Eşleme ve plan ----------
        [Test]
        public void Rules_Names_AndPlan_30Seeds()
        {
            var sa = GameData.Region("sa");
            var ru = GameData.Region("ru");
            Assert.AreEqual("kereste", FacilityMaps.EventFor(sa, FacilityRules.All));
            Assert.AreEqual("koridor", FacilityMaps.EventFor(ru, FacilityRules.All));
            Assert.AreEqual("tup", FacilityMaps.EventFor(sa, FacilityRules.None));
            Assert.AreEqual("kriyo", FacilityMaps.EventFor(ru, FacilityRules.None));
            Assert.AreEqual("tup", FacilityMaps.EventFor(sa, new FacilityRules(true, true, true, true, true, true, true, true, false, true)));
            Assert.AreEqual("kriyo", FacilityMaps.EventFor(ru, new FacilityRules(true, true, true, true, true, true, true, true, true, false)));
            Assert.IsTrue(FacilityRules.Of(new Balance()).Equals(FacilityRules.All));
            Assert.AreEqual("Kereste fabrikası", sa.Building);
            CollectionAssert.AreEqual(new[] { "Tomruk sahası", "Hızar holü", "Kumanda odası" }, new[] { sa.Sector(0), sa.Sector(1), sa.Sector(2) });
            Assert.AreEqual("Kutup veri merkezi", ru.Building, "BOREALIS'in bina adı kaldı");
            CollectionAssert.AreEqual(new[] { "Dış hava panjuru", "Soğuk koridor", "Sunucu bunkeri" }, new[] { ru.Sector(0), ru.Sector(1), ru.Sector(2) });
            for (uint seed = 1; seed <= 30; seed++)
            {
                var plan = FacilityMaps.For(seed);
                foreach (var r in plan.Region("sa"))
                {
                    Assert.AreEqual("kereste", r.Event, r.Id);
                    var piles = r.Parts.Where(p => p.Kind == "kereste").ToList();
                    Assert.GreaterOrEqual(piles.Count, 1, r.Id);
                    Assert.LessOrEqual(piles.Count, 4, r.Id);
                    Assert.AreEqual(r.Ev3.Fuses.Count, piles.Count, r.Id + ": her yığının fitili");
                    Assert.IsTrue(r.Ev3.Fuses.All(f => f.Due == 0), r.Id + ": tutuşmamış başlar");
                    foreach (var p in piles)
                    {
                        Assert.AreEqual(1, p.MinTier, r.Id + ": kademeden bağımsız");
                        Assert.AreEqual("kereste", r.Cells3[p.At.Y, p.At.X].O?.K, r.Id + ": yığın nesnesi");
                    }
                }
                foreach (var r in plan.Region("ru"))
                {
                    Assert.AreEqual("koridor", r.Event, r.Id);
                    var cold = r.Parts.Where(p => p.Kind == "koridor").ToList();
                    Assert.GreaterOrEqual(cold.Count, 3, r.Id);
                    foreach (var p in cold)
                    {
                        var c = r.Cells3[p.At.Y, p.At.X];
                        Assert.IsTrue(c.Cold && c.T == "floor" && c.O == null && c.Door == 0 && c.Vent == 0, r.Id + ": koridor zeminde");
                    }
                    // Şeritler düz, 1 kare geniş, birbirine değmez: her bileşen tek satır ya da tek sütun, 3–6 kare; en çok 2
                    var parts = Components(cold.Select(q => q.At));
                    Assert.LessOrEqual(parts.Count, 2, r.Id + ": şerit sayısı");
                    foreach (var comp in parts)
                    {
                        Assert.IsTrue(comp.Select(q => q.X).Distinct().Count() == 1 || comp.Select(q => q.Y).Distinct().Count() == 1, r.Id + ": düz şerit");
                        Assert.That(comp.Count, Is.InRange(3, 6), r.Id + ": şerit boyu");
                    }
                    AssertDryPath(r, new HashSet<(int, int)>(cold.Select(q => (q.At.X, q.At.Y))), "koridor");
                }
            }
        }

        /// <summary>Karelerin 4-komşulukla bağlı bileşenleri.</summary>
        internal static List<List<Baskin.Pt>> Components(IEnumerable<Baskin.Pt> tiles)
        {
            var left = new HashSet<(int, int)>(tiles.Select(t => (t.X, t.Y)));
            var o = new List<List<Baskin.Pt>>();
            while (left.Count > 0)
            {
                var start = left.First();
                left.Remove(start);
                var comp = new List<Baskin.Pt>();
                var q = new Queue<(int, int)>();
                q.Enqueue(start);
                while (q.Count > 0)
                {
                    var (x, y) = q.Dequeue();
                    comp.Add(new Baskin.Pt(x, y));
                    foreach (var d in Baskin.Dirs) if (left.Remove((x + d[0], y + d[1]))) q.Enqueue((x + d[0], y + d[1]));
                }
                o.Add(comp);
            }
            return o;
        }

        /// <summary>Planda girişten (batı geçidi) <paramref name="avoid"/> karelerine girmeden ileri geçitlere ve hedefin bir komşusuna
        /// yol kalır (alan olmadan ulaşılabiliyorsa). Duvar ve nesne yürünmez.</summary>
        internal static void AssertDryPath(FacilityRoom r, HashSet<(int, int)> avoid, string what)
        {
            HashSet<(int, int)> Reach(HashSet<(int, int)> block)
            {
                var seen = new HashSet<(int, int)>();
                var q = new Queue<(int, int)>();
                foreach (var w in r.West) if (r.Cells3[w.Y, w.X].T != "wall" && !block.Contains((w.X, w.Y)) && seen.Add((w.X, w.Y))) q.Enqueue((w.X, w.Y));
                while (q.Count > 0)
                {
                    var (x, y) = q.Dequeue();
                    foreach (var d in Baskin.Dirs)
                    {
                        int nx = x + d[0], ny = y + d[1];
                        if (nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N || block.Contains((nx, ny))) continue;
                        var c = r.Cells3[ny, nx];
                        if (c.T == "wall" || c.O != null || !seen.Add((nx, ny))) continue;
                        q.Enqueue((nx, ny));
                    }
                }
                return seen;
            }
            var open = Reach(new HashSet<(int, int)>());
            var dry = Reach(avoid);
            if (r.TargetAt is Baskin.Pt t)
            {
                bool Near(HashSet<(int, int)> set) => Baskin.Dirs.Any(d => set.Contains((t.X + d[0], t.Y + d[1])));
                if (Near(open)) Assert.IsTrue(Near(dry), $"{r.Id}: hedefe {what} dışından yol");
            }
        }

        static (Baskin.BState B, Baskin.Fuse F) FacilityLumber(Baskin.Pt pile)
        {
            var B = Open(Params(Wings[0], 41, 1, false), new List<RoomReport>(), Bal(false));
            Flat(B, new Baskin.Pt(0, 7), new Baskin.Pt(1, 7), new Baskin.Pt(2, 7));
            var f = new Baskin.Fuse { X = pile.X, Y = pile.Y };
            B.Ev = new Baskin.EvState { Id = "kereste", Fuses = new List<Baskin.Fuse> { f } };
            Baskin.CellAt(B, pile.X, pile.Y).O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            return (B, f);
        }

        // ---------- Kereste ----------
        [Test]
        public void Lumber_PrisonerShotLights_PushAndRushCrashDont()
        {
            // Tutsak dronun atışı ateştir (ayrı Kindle kancası; darbe satırı çıkmaz)
            var (B, f) = FacilityLumber(new Baskin.Pt(3, 3));
            var c = Captive(AddMachine(B, "dron", new Baskin.Pt(3, 5)));
            Assert.IsTrue(Baskin.ActionTargets(B, c, Baskin.ActCommand).Any(t => t.X == 3 && t.Y == 3), "tutsak dron yığını hedefler");
            Assert.IsTrue(Baskin.DoAction(B, c.Id, Baskin.ActCommand, 3, 3));
            Assert.AreEqual(B.Turn + 1, f.Due, "tutsak atışı tutuşturdu");
            Assert.IsFalse(B.Log.Any(l => l.Text.Contains("darbeye dayanır")), "ateş önce tutuşturur, darbe satırı yok");
            // Sabotajın itmesi makineyi yığına çarptırır: çarpma ateş değil
            var (C, g) = FacilityLumber(new Baskin.Pt(3, 4));
            var tek = BySlot(C, 0);
            Place(tek, new Baskin.Pt(1, 4));
            AddMachine(C, "bakim", new Baskin.Pt(2, 4), 5);
            Assert.IsTrue(Baskin.DoAct(C, tek.Id, 2, 4));
            Assert.AreEqual(0, g.Due, "çarpma ateş değil");
            Assert.AreEqual("kereste", Baskin.CellAt(C, 3, 4).O?.K);
            Assert.AreEqual(1, Baskin.CellAt(C, 3, 4).O.Hp, "yığın darbe almaz");
            // Koşu darbesi makineyi yığına iter: ateş değil
            var (D, h) = FacilityLumber(new Baskin.Pt(6, 3));
            var t2 = BySlot(D, 0);
            Place(t2, new Baskin.Pt(0, 3));
            AddMachine(D, "dron", new Baskin.Pt(4, 3), 5);
            Assert.IsTrue(Baskin.DoAction(D, t2.Id, Baskin.ActRush, 4, 3), "koşu darbesi");
            Assert.AreEqual(0, h.Due, "koşu ateş değil");
            Assert.AreEqual("kereste", Baskin.CellAt(D, 6, 3).O?.K);
        }

        /// <summary>Yığın siperdir: arkasındaki uzman vurulmaz. Hedefi yığının arkasında kalan atış önündekine, yığına gider (24 Aralık
        /// 2026) ve onu tutuşturur; darbe yığına işlemez. Alev değen yığın da tutuşur; tutuşan yığın bir tur sonra yanıp kalkar.</summary>
        [Test]
        public void Pile_IsCover_ShotAndFlameLightIt_BurnsNextTurn()
        {
            var B = Lumber(out var f);
            var tek = Team(B, "tek", 5, 3);
            int hp = tek.Hp, armor = tek.Armor;
            var dron = Machine(B, "dron", 0, 3, 2);
            dron.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
            int first = B.Turn;
            Assert.IsTrue(Baskin.EndTurn(B), "ilk tur: " + B.Phase);
            Assert.AreEqual(first + 1, f.Due, "atış yığına gitti, yığın tutuştu");
            Assert.AreEqual((hp, armor), (tek.Hp, tek.Armor), "yığın siper");
            Assert.AreEqual("kereste", B.Cells[3, 3].O?.K, "darbe işlemez, aynı evrede yanmaz");
            dron.Dead = true;
            Assert.IsTrue(Baskin.EndTurn(B), "ikinci tur: " + B.Phase);
            Assert.IsNull(B.Cells[3, 3].O, "atışın tutuşturduğu yığın bir tur sonra yandı");
            B = Lumber(out f);
            tek = Team(B, "tek", 5, 3);
            var alev = Machine(B, "alev", 2, 3, 2);
            alev.Intent = new Baskin.Intent { Kind = "flame", Dir = 1 };
            Place(tek, new Baskin.Pt(4, 3));
            int turn = B.Turn;
            Assert.IsTrue(Baskin.EndTurn(B), "ikinci tur: " + B.Phase);
            Assert.AreEqual(turn + 1, f.Due, "alev yığını tutuşturdu");
            Assert.AreEqual("kereste", B.Cells[3, 3].O?.K, "aynı evrede yanmaz");
            alev.Dead = true;
            Assert.IsTrue(Baskin.EndTurn(B), "üçüncü tur: " + B.Phase);
            Assert.IsNull(B.Cells[3, 3].O, "bir tur sonra yanıp kalktı");
            Assert.IsEmpty(B.Ev.Fuses);
            Assert.IsTrue(B.FxList.Any(x => x.K == "ev" && x.Obj == "kereste_yan" && x.X == 3 && x.Y == 3),
                "yanma efekti: " + string.Join(",", B.FxList.Select(x => x.K + ":" + x.Obj)));
        }

        [Test]
        public void Flame_LightsPile_AndBurnsBehindAtOnce()
        {
            var B = Lumber(out var f);
            var tek = Team(B, "tek", 4, 3);
            tek.Armor = 0;
            int hp = tek.Hp;
            var alev = Machine(B, "alev", 2, 3, 2);
            alev.Intent = new Baskin.Intent { Kind = "flame", Dir = 1 };
            int turn = B.Turn;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(turn + 1, f.Due, "alev yığını tutuşturdu");
            Assert.Less(tek.Hp, hp, "alev nesnede kesilmez: arkadaki uzman yandı");
        }

        [Test]
        public void Sabotage_And_Emp_AreNotFire()
        {
            var B = Lumber(out var f);
            var tek = Team(B, "tek", 3, 4);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 3, 3), "yığına sabotaj");
            Assert.AreEqual(0, f.Due, "sabotaj ateş değil");
            Assert.AreEqual("kereste", B.Cells[3, 3].O?.K);
            Assert.AreEqual(1, B.Cells[3, 3].O.Hp, "yığın darbe almaz");
            Assert.IsTrue(B.Log.Any(l => l.Text.Contains("darbeye dayanır")), "telsiz söyler");
            var C = Lumber(out var g);
            var emp = Team(C, "emp", 3, 0);
            Assert.IsTrue(Baskin.DoAct(C, emp.Id, 3, 3), "yığına EMP");
            Assert.AreEqual(0, g.Due, "EMP ateş değil");
            Assert.AreEqual("kereste", C.Cells[3, 3].O?.K);
        }

        [Test]
        public void RobotBlast_Lights_NoChain()
        {
            var B = Lumber(out var f);
            Team(B, "ana", 2, 4);   // robot yalnız ekibe ya da istasyona patlar
            var bomb = Machine(B, "bomba", 3, 4, 1);
            bomb.Intent = new Baskin.Intent { Kind = "blast", Dir = 0 };
            int turn = B.Turn;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(turn + 1, f.Due, "patlama tutuşturdu");
            // Zincir yok: yanan yığın bitişiğindekini tutuşturmaz
            var C = Empty("kereste");
            var f1 = new Baskin.Fuse { X = 3, Y = 3, Due = C.Turn };
            var f2 = new Baskin.Fuse { X = 4, Y = 3 };
            C.Ev.Fuses = new List<Baskin.Fuse> { f1, f2 };
            C.Cells[3, 3].O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            C.Cells[3, 4].O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            Assert.IsTrue(Baskin.EndTurn(C));
            Assert.IsNull(C.Cells[3, 3].O, "süresi gelen yandı");
            Assert.AreEqual(0, f2.Due, "zincir yok");
            Assert.AreEqual("kereste", C.Cells[3, 4].O?.K);
        }

        [Test]
        public void Lumber_Hazards_LitAndCold_StripGlyph_NoSchedule()
        {
            var B = Lumber(out var f);
            var other = new Baskin.Fuse { X = 5, Y = 5 };
            B.Ev.Fuses.Add(other);
            B.Cells[5, 5].O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            f.Due = 3;
            B.Turn = 2;
            string before = Baskin.Signature(B);
            var hz = Baskin.Hazards(B);
            Assert.AreEqual("kereste", hz.Event);
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "lumber_lit" && k.X == 3 && k.Y == 3));
            Assert.IsTrue(hz.Marks.Any(k => k.Kind == "lumber" && k.X == 5 && k.Y == 5));
            Assert.AreEqual("YANGIN", hz.Turns[3]);
            Assert.IsNull(hz.Turns[4]);
            Assert.IsEmpty(hz.Warnings, "hasar yok, uyarı yok");
            Assert.AreEqual(before, Baskin.Signature(B), "önizleme durumu değiştirmez");
            CollectionAssert.IsEmpty(Baskin.EventStepTurns("kereste", 10));
            CollectionAssert.IsEmpty(Baskin.EventStepTurns("koridor", 10));
        }

        // ---------- Soğuk koridor ----------
        [Test]
        public void Cold_HitLandsOneHarder_OncePerWindow()
        {
            var B = Empty("koridor");
            for (int x = 2; x <= 5; x++) B.Cells[3, x].Cold = true;
            var m = Machine(B, "bakim", 3, 3, 5);
            m.Armor = 0;
            Assert.IsTrue(Baskin.InCold(B, 3, 3));
            Baskin.TestHurt(B, m, 1);
            Assert.AreEqual(3, m.Hp, "koridorda darbe 1 fazla");
            Assert.AreEqual(1, B.FxList.Count(x => x.K == "brittle"));
            Baskin.TestHurt(B, m, 1);
            Assert.AreEqual(2, m.Hp, "aynı pencerede ikinci fazla yok");
            Baskin.TestEventStep(B);
            Baskin.TestHurt(B, m, 1);
            Assert.AreEqual(0, m.Hp, "olay adımından sonra yeniden");
            Assert.IsTrue(m.Dead);
        }

        [Test]
        public void Cold_PlateAndIceSoak_SideBlind_OtherIdInert()
        {
            var B = Empty("koridor");
            B.Cells[3, 3].Cold = true;
            var tek = Team(B, "tek", 3, 3);
            tek.Armor = 1;
            int hp = tek.Hp;
            Baskin.TestHurt(B, tek, 1);
            Assert.AreEqual(hp - 1, tek.Hp, "plaka 1'i emdi, fazla geçti");
            Assert.AreEqual(0, tek.Armor);
            var emp = Team(B, "emp", 5, 5);
            int ehp = emp.Hp;
            Baskin.TestHurt(B, emp, 1);
            Assert.AreEqual(ehp - 1, emp.Hp, "koridor dışında fazla yok");
            var C = Empty("raf");
            C.Cells[3, 3].Cold = true;
            var t2 = Team(C, "tek", 3, 3);
            t2.Armor = 0;
            int h2 = t2.Hp;
            Assert.IsFalse(Baskin.InCold(C, 3, 3));
            Baskin.TestHurt(C, t2, 1);
            Assert.AreEqual(h2 - 1, t2.Hp, "başka kimlikte bayrak etkisiz");
        }

        [Test]
        public void Cold_DamageCounters_IceSoaks_OncePerWindow()
        {
            var B = Empty("koridor");
            for (int x = 2; x <= 5; x++) B.Cells[3, x].Cold = true;
            var tek = Team(B, "tek", 2, 3);
            tek.Armor = 1;
            Baskin.TestHurt(B, tek, 1);
            Assert.AreEqual(0, B.EvDamageTeam, "plaka fazlayı emdi: sayaç yazmaz");
            var emp = Team(B, "emp", 3, 3);
            emp.Armor = 0;
            Baskin.TestHurt(B, emp, 1);
            Assert.AreEqual(1, B.EvDamageTeam, "kaybedilen fazla can sayılır");
            var m = Machine(B, "bakim", 4, 3, 5);
            m.Armor = 0;
            Baskin.TestHurt(B, m, 1);
            Assert.AreEqual(1, B.EvDamageMachines);
            var ice = Machine(B, "bakim", 5, 3, 5);
            ice.Armor = 0;
            ice.Ice = 1;
            Baskin.TestHurt(B, ice, 1);
            Assert.AreEqual((0, 4), (ice.Ice, ice.Hp), "buz 1'i emdi, fazla geçti");
            Baskin.TestHurt(B, ice, 1);
            Assert.AreEqual(3, ice.Hp, "aynı pencerede ikinci fazla yok");
        }

        [Test]
        public void Cold_MachineHit_LandsTwo_AndWarnings_Signature()
        {
            var B = Empty("koridor");
            for (int x = 2; x <= 5; x++) B.Cells[3, x].Cold = true;
            var tek = Team(B, "tek", 3, 3);
            tek.Armor = 0;
            tek.Hp = tek.Max = 10;
            int hp = tek.Hp;
            var hz = Baskin.Hazards(B);
            Assert.AreEqual(4, hz.Marks.Count(k => k.Kind == "cold"));
            Assert.IsTrue(hz.Turns.All(t => t == null), "takvim yok");
            var w = hz.Warnings.Single(x => x.Unit == tek.Id);
            StringAssert.Contains("DARBE +1", w.Text);
            Assert.AreEqual(0, w.Damage);
            StringAssert.Contains("33c", Baskin.Signature(B), "koridor imzaya girer");
            var m = Machine(B, "bakim", 3, 2, 3);
            m.Intent = new Baskin.Intent { Kind = "melee", Dir = 2 };
            // Önizleme (Forecast kopyası) gerçek tavanı doldurmaz
            Baskin.Hazards(B);
            Baskin.PreviewMove(B, tek.Id, 3, 4);
            Assert.IsEmpty(B.Ev.Hurt, "önizleme tavanı kirletmez");
            // Aynı vuruş koridorsuz tahtada (karşılaştırma)
            var C = Empty("koridor");
            var t2 = Team(C, "tek", 3, 3);
            t2.Armor = 0;
            t2.Hp = t2.Max = 10;
            var m2 = Machine(C, "bakim", 3, 2, 3);
            m2.Intent = new Baskin.Intent { Kind = "melee", Dir = 2 };
            Assert.IsTrue(Baskin.EndTurn(C));
            int plain = 10 - t2.Hp;
            Assert.Greater(plain, 0, "karşılaştırma vuruşu isabet etti");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(hp - plain - 1, tek.Hp, "koridordaki uzmana yakın vuruş 1 fazla");
        }
    }
}
