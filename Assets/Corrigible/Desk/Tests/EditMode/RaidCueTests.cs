using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskının tek işareti (ilk saatler planı, aşama 2): sıradaki işin bulunuşu (<see cref="RaidJobFinder"/>), EMRİ İLET'in ve son kişinin
    /// Çık'ının onayı, istasyon haberi, süreler. Sahnedeki işaret <c>RaidCuePlayTests</c>'te.
    /// </summary>
    public sealed class RaidCueTests
    {
        static Baskin.BState Room(out Baskin.Unit lever, out Baskin.Unit emp, out Baskin.Unit hook, bool escape = false)
        {
            var B = AttackRoom().B;
            Floor(B); Plain(B); Park(B);
            foreach (var u in B.Units.Where(u => u.Side == 'p')) { u.Moved = u.Acted = false; }
            lever = Team(B, "tek"); emp = Team(B, "emp"); hook = Team(B, "ana");
            if (escape) { foreach (var t in Baskin.TargetsLeft(B).ToList()) Baskin.CellAt(B, t.X, t.Y).O = null; B.Escape = true; }
            return B;
        }

        static void Spend(params Baskin.Unit[] units) { foreach (var u in units) u.Moved = u.Acted = true; }

        static void WithSource(Baskin.BState B, Action<LiveRaidDataSource> act)
        {
            var go = new GameObject("source"); go.SetActive(false);
            try { var s = go.AddComponent<LiveRaidDataSource>(); s.OpenForValidation(B); typeof(RaidDataSource).GetField("confirmUnusedActions", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, true); act(s); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ---------- Sıradaki iş ----------
        [Test]
        public void Attack_ApproachesTheCrate_ThenOpensIt()
        {
            var B = Room(out var lever, out var emp, out _);
            Assume.That(Baskin.IsLoot(B), "ilk sektör ikmal");
            var crate = Baskin.TargetsLeft(B)[0];
            var task = RaidJobFinder.Find(B, emp);
            Assert.AreEqual((RaidJob.Approach, emp.Id), (task.Job, task.Unit), "seçili kişi önce");
            Assert.IsNull(task.Kind);
            Assert.AreEqual((crate.X, crate.Y), (task.Tiles.Single().X, task.Tiles.Single().Y), "kasa");
            Put(lever, crate.X - 1, crate.Y);
            task = RaidJobFinder.Find(B, emp);
            Assert.AreEqual((RaidJob.Loot, lever.Id, Baskin.CrateAbility), (task.Job, task.Unit, task.Kind), "kasanın yanındaki seçiliden önce");
            Assert.IsTrue(Baskin.DoAct(B, lever.Id, crate.X, crate.Y, Baskin.CrateAbility));
            Assert.IsTrue(B.Escape);
            Assert.AreEqual(RaidJob.Gate, RaidJobFinder.Find(B, emp).Job, "yük alınınca iş kapıya geçer");
        }

        [Test]
        public void Escape_GateThenExit_ThenOrder()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            Spend(emp, hook);
            var task = RaidJobFinder.Find(B, null);
            Assert.AreEqual((RaidJob.Gate, lever.Id), (task.Job, task.Unit));
            CollectionAssert.AreEquivalent(gate.Select(p => (p.X, p.Y)), task.Tiles.Select(p => (p.X, p.Y)), "kapının kareleri");
            Put(lever, gate[0].X, gate[0].Y); Spend(lever);
            task = RaidJobFinder.Find(B, null);
            Assert.AreEqual((RaidJob.Exit, lever.Id, RaidMoveInfoText.Exit), (task.Job, task.Unit, task.Kind), "hakkı bitse de çıkar");
            Assert.IsTrue(Baskin.EnterGate(B, lever.Id));
            Assert.AreEqual(RaidJob.Order, RaidJobFinder.Find(B, null).Job, "kimsenin işi kalmadı");
        }

        [Test]
        public void Fallen_ComesBeforeTheGate_NearestFriendGoes()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            Put(hook, 4, 3); MakeBody(hook);
            Put(lever, 4, 5); Put(emp, gate[0].X, gate[0].Y);
            var task = RaidJobFinder.Find(B, emp);
            Assert.AreEqual((RaidJob.Rescue, lever.Id, hook.Id), (task.Job, task.Unit, task.Body), "kapıdaki seçili olsa da önce yerdeki");
            Assert.IsNull(task.Kind, "önce yanına varır");
            Put(lever, 4, 4);
            task = RaidJobFinder.Find(B, emp);
            Assert.AreEqual((RaidJob.Rescue, Baskin.ActCarry), (task.Job, task.Kind), "yanındayken satır");
            Assert.IsTrue(Baskin.DoAction(B, lever.Id, Baskin.ActCarry, hook.X, hook.Y, hook.Id));
            Assert.AreEqual(RaidJob.Gate, RaidJobFinder.JobOf(B, lever).Job, "sırtladı: kapıya");
            Assert.AreEqual(RaidJob.Exit, RaidJobFinder.JobOf(B, emp).Job);
        }

        [Test]
        public void Rescuer_AtTheGate_Waits_AndIsNotAsked()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            Put(hook, 6, 4); MakeBody(hook);
            emp.Out = true;
            Put(lever, gate[0].X, gate[0].Y); Spend(lever);
            Assert.IsTrue(RaidJobFinder.Waits(B, lever));
            Assert.AreEqual(RaidJob.Order, RaidJobFinder.Find(B, lever).Job, "arkadaşı yerdeyken çıkması istenmez");
            WithSource(B, s => { s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm, "beklediği için sorulmaz"); });
        }

        [Test]
        public void DroppedCrate_ComesBeforeTheGate()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            Put(lever, 4, 4); Put(emp, 1, 7); Put(hook, 0, 7);
            B.Carrier = 0; B.CargoX = 5; B.CargoY = 4;
            var task = RaidJobFinder.Find(B, null);
            Assert.AreEqual((RaidJob.Cargo, lever.Id, 5, 4), (task.Job, task.Unit, task.Tiles.Single().X, task.Tiles.Single().Y));
        }

        /// <summary>Son kişi arkadaşını taşırken kasa yerdeyse önce kasaya gider; kapıdayken kasa içerideyse çıkması istenmez.</summary>
        [Test]
        public void CrateInside_LastPersonIsNotSentOut()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            Assume.That(Baskin.IsLoot(B));
            var gate = Baskin.GateTiles(B);
            emp.Out = true; Put(hook, 4, 4); MakeBody(hook); Put(lever, 4, 4); lever.Carry = hook.Id;
            B.Carrier = 0; B.CargoX = 6; B.CargoY = 4;
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Cargo, lever.Id), (task.Job, task.Unit), "taşıyan da kasayı yürüyerek alır");
            Put(lever, gate[0].X, gate[0].Y); Put(hook, gate[0].X, gate[0].Y); Spend(lever);
            Assert.IsTrue(Baskin.CanEnterGate(B, lever));
            Assert.AreEqual(RaidJob.Order, RaidJobFinder.Find(B, lever).Job, "kapıda ama kasa içeride: beklenir");
            Assert.IsTrue(RaidJobFinder.Waits(B, lever));
            B.CargoX = B.CargoY = -1; B.Carrier = lever.Id;
            Assert.AreEqual(RaidJob.Exit, RaidJobFinder.Find(B, lever).Job, "kasa onda: çıkar");
        }

        [Test]
        public void DogWithTheCrate_GoesFirst()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            emp.Out = hook.Out = true;
            var dog = new Baskin.Unit { Id = B.Units.Max(u => u.Id) + 1, Type = "kopek", Class = Baskin.ClassDog, Side = 'p', X = 5, Y = 4, Hp = 2, Max = 2 };
            B.Units.Add(dog); B.Carrier = dog.Id;
            Put(lever, gate[0].X, gate[0].Y);
            Assume.That(Baskin.IsDog(dog) && Baskin.OnBoard(dog) && Baskin.CanEnterGate(B, lever));
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Gate, dog.Id), (task.Job, task.Unit), "önce köpek kapıya");
            Assert.IsTrue(RaidJobFinder.Waits(B, lever));
            Put(dog, gate[1].X, gate[1].Y);
            Assert.AreEqual(RaidJob.Exit, RaidJobFinder.Find(B, lever).Job);
            Assert.IsFalse(RaidJobFinder.Waits(B, lever));
        }

        /// <summary>Suda duran kaldıramaz: gövde sudaysa yanındaki kuru kare yanar; kuru komşusu yoksa iş kapıya geçer.</summary>
        [Test]
        public void Fallen_InTheWater_IsLiftedFromADryTile()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            B.Ev = new Baskin.EvState { Id = "bolme" };
            emp.Out = true; Put(hook, 5, 4); MakeBody(hook); Put(lever, 5, 6);
            void Flood(params (int x, int y)[] tiles) { foreach (var (x, y) in tiles) Baskin.CellAt(B, x, y).Flood = true; }
            Flood((5, 4), (5, 5));
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Rescue, hook.Id), (task.Job, task.Body));
            CollectionAssert.AreEquivalent(new[] { (4, 4), (6, 4), (5, 3) }, task.Tiles.Select(p => (p.X, p.Y)), "kuru komşular");
            Put(lever, 5, 4);
            Assert.AreEqual((RaidJob.Rescue, (string)null), (RaidJobFinder.Find(B, lever).Job, RaidJobFinder.Find(B, lever).Kind), "suda duruyor: kuruya çıkar");
            Put(lever, 4, 4);
            Assert.AreEqual((RaidJob.Rescue, Baskin.ActCarry), (RaidJobFinder.Find(B, lever).Job, RaidJobFinder.Find(B, lever).Kind));
            Flood((4, 4), (6, 4), (5, 3)); Put(lever, 2, 4);
            Assert.IsNull(RaidJobFinder.Fallen(B), "hiçbir yerden kaldırılamaz");
            Assert.AreEqual(RaidJob.Gate, RaidJobFinder.Find(B, lever).Job);
        }

        [Test]
        public void BeforeTheEscape_TheOnlyOneStanding_PutsHisFriendDown()
        {
            var B = Room(out var lever, out var emp, out var hook);
            Put(hook, 4, 4); MakeBody(hook); Put(lever, 4, 4); lever.Carry = hook.Id;
            Assert.AreEqual(RaidJob.None, RaidJobFinder.JobOf(B, lever).Job, "eli boş biri var: taşımaya devam");
            MakeBody(emp);
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Drop, lever.Id, Baskin.ActDrop), (task.Job, task.Unit, task.Kind));
            Assert.IsTrue(Baskin.DoAction(B, lever.Id, Baskin.ActDrop, lever.X, lever.Y));
            Assert.AreEqual(RaidJob.Approach, RaidJobFinder.Find(B, lever).Job);
        }

        /// <summary>Sunucu görevinde eli boş biri olsa da Levye'si sırtında arkadaşıyla kalan bırakır; yardım edemeyecek kişi bırakmaz.</summary>
        [Test]
        public void ServerRoom_TheLeverPutsHisFriendDown()
        {
            var B = Room(out var lever, out var emp, out var hook);
            var t = Baskin.TargetsLeft(B)[0];
            B.Params.MissionKind = "sabotage"; t.O.K = "node";
            Put(hook, 4, 4); MakeBody(hook); Put(lever, 4, 4); lever.Carry = hook.Id;
            Assert.AreEqual((RaidJob.Drop, lever.Id), (RaidJobFinder.Find(B, emp).Job, RaidJobFinder.Find(B, emp).Unit), "sunucuyu yalnız o kırar");
            lever.Carry = 0; Put(emp, 4, 4); emp.Carry = hook.Id;
            Assert.AreEqual(RaidJob.None, RaidJobFinder.JobOf(B, emp).Job, "Levye'nin eli boş");
        }

        [Test]
        public void InDeepWater_HeWadesAshore_BeforePuttingHimDown()
        {
            var B = Room(out var lever, out var emp, out var hook);
            B.Ev = new Baskin.EvState { Id = "bolme" };
            MakeBody(emp); Put(hook, 4, 4); MakeBody(hook); Put(lever, 4, 4); lever.Carry = hook.Id;
            foreach (var (x, y) in new[] { (4, 4), (3, 4), (5, 4), (4, 3), (4, 5) }) Baskin.CellAt(B, x, y).Flood = true;
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Step, lever.Id), (task.Job, task.Unit), "bırakılan bir daha kaldırılamazdı");
            Put(lever, 3, 4); Put(hook, 3, 4);
            Assert.AreEqual(RaidJob.Drop, RaidJobFinder.Find(B, lever).Job, "kıyıda: yanından kaldırılır");
        }

        /// <summary>Kasa yürüyerek alınır: üstünde duran (itilmiş, kaymış) önce çekilir; üstündeki köpek de.</summary>
        [Test]
        public void StandingOnTheCrate_StepsOffFirst()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            Put(lever, 4, 4); Put(emp, 1, 7); Put(hook, 0, 7);
            B.Carrier = 0; B.CargoX = 4; B.CargoY = 4;
            var task = RaidJobFinder.Find(B, lever);
            Assert.AreEqual((RaidJob.Step, lever.Id), (task.Job, task.Unit));
            Assert.IsTrue(Baskin.DoMove(B, lever.Id, task.Tiles[0].X, task.Tiles[0].Y));
            lever.Moved = false;
            Assert.AreEqual((RaidJob.Cargo, lever.Id), (RaidJobFinder.Find(B, lever).Job, RaidJobFinder.Find(B, lever).Unit), "sonraki tur geri gelir");
            var dog = new Baskin.Unit { Id = B.Units.Max(u => u.Id) + 1, Type = "kopek", Class = Baskin.ClassDog, Side = 'p', X = 4, Y = 4, Hp = 2, Max = 2 };
            B.Units.Add(dog);
            Assert.AreEqual(RaidJob.Step, RaidJobFinder.JobOf(B, dog).Job, "köpek yolu açar");
        }

        /// <summary>Hedefin yanını tutan ama açamayan kişi yer açar; boş yan varken kimse kımıldamaz.</summary>
        [Test]
        public void HoldingTheOnlyAccessTile_StepsAside()
        {
            var B = Room(out var lever, out var emp, out var hook);
            var t = Baskin.TargetsLeft(B)[0];
            B.Params.MissionKind = "sabotage"; t.O.K = "node";
            var sides = Baskin.Dirs.Select(d => (x: t.X + d[0], y: t.Y + d[1])).Where(p => p.x >= 0 && p.y >= 0 && p.x < Baskin.N && p.y < Baskin.N).ToList();
            foreach (var (x, y) in sides.Skip(1)) Baskin.CellAt(B, x, y).T = "wall";
            hook.Out = true; Put(emp, sides[0].x, sides[0].y);
            var task = RaidJobFinder.JobOf(B, emp);
            Assert.AreEqual(RaidJob.Step, task.Job, "tek yanı o tutuyor");
            Assert.IsFalse(task.Tiles.Any(p => p.X == sides[0].x && p.Y == sides[0].y));
            Baskin.CellAt(B, sides[1].x, sides[1].y).T = "floor";
            Assert.AreEqual(RaidJob.None, RaidJobFinder.JobOf(B, emp).Job, "öbür yan boş");
        }

        /// <summary>Kasayı taşıyan köpeğin yolu dururken EMRİ İLET onay ister.</summary>
        [Test]
        public void EndTurn_AsksForTheDogWithTheCrate()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            emp.Out = hook.Out = true; Put(lever, gate[0].X, gate[0].Y); Spend(lever);
            var dog = new Baskin.Unit { Id = B.Units.Max(u => u.Id) + 1, Type = "kopek", Class = Baskin.ClassDog, Side = 'p', X = 5, Y = 4, Hp = 2, Max = 2 };
            B.Units.Add(dog); B.Carrier = dog.Id;
            WithSource(B, s => { s.EndTurn(); Assert.IsTrue(s.Current.EndConfirm); Assert.AreEqual("Köpek", s.Current.Unused.Single().Name); });
        }

        /// <summary>Plaka da bir hedeftir: EMP ve kanca zırhlı dronun plakasını kırar, plakası kırılmışın canını alır.</summary>
        [Test]
        public void ArmouredMachine_IsWorthHitting([Values(1, 0)] int armor)
        {
            var B = Room(out var lever, out var emp, out var hook);
            Spend(lever, hook); emp.Moved = true; Put(emp, 2, 4);
            var e = Machine(B, 5, 4); e.Type = "zdron"; e.Armor = armor; e.Intent = null;
            Assert.AreEqual((RaidJob.Strike, "emp"), (RaidJobFinder.JobOf(B, emp).Job, RaidJobFinder.JobOf(B, emp).Kind));
            int hp = e.Hp;
            Assert.IsTrue(Baskin.DoAct(B, emp.Id, 5, 4, "emp"));
            Assert.Less(e.Hp + e.Armor, hp + armor);
        }

        /// <summary>Yürüyüp vurulacak yer olarak nişan alınmış kare ancak başkası yoksa yanar.</summary>
        [Test]
        public void Place_PrefersTilesNobodyAimsAt()
        {
            var aimedAt = typeof(RaidJobFinder).GetMethod("Aimed", BindingFlags.Static | BindingFlags.NonPublic);
            int checkedRooms = 0;
            foreach (uint seed in new uint[] { 79, 1, 2, 3, 4, 5 })
            {
                var sim = FacilityDeskKit.New(seed);
                FacilityDeskKit.StartFirst(sim);
                var B = new FacilityRaidSession(sim, null).Open();
                foreach (var t in Baskin.TargetsLeft(B).ToList()) Baskin.CellAt(B, t.X, t.Y).O = null;
                for (int turn = 0; turn < 4 && B.Phase == "player"; turn++)
                {
                    var aimed = (Func<int, int, bool>)aimedAt.Invoke(null, new object[] { B });
                    foreach (var u in B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)))
                    {
                        var task = RaidJobFinder.JobOf(B, u);
                        if (task.Job != RaidJob.Place) continue;
                        checkedRooms++;
                        int hot = task.Tiles.Count(p => aimed(p.X, p.Y));
                        Assert.IsTrue(hot == 0 || hot == task.Tiles.Count, "nişan alınan kare güvenli kareyle birlikte yanmaz");
                    }
                    Baskin.EndTurn(B);
                }
            }
            Assert.Greater(checkedRooms, 0);
        }

        [Test]
        public void Strike_CountsMachines_NotFriendsStationsOrEmptyTiles()
        {
            var B = Room(out var lever, out var emp, out var hook);
            Spend(emp, hook); lever.Moved = true;
            Put(lever, 4, 4); Put(hook, 3, 4);
            Baskin.CellAt(B, 4, 3).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 3, Max = 3 };
            Assert.IsNotEmpty(Baskin.Targets(B, lever, "sabotaj"), "Core arkadaşı ve istasyonu da hedef sayar");
            Assert.IsFalse(RaidJobFinder.HasWork(B, lever), "ikisi de iş değil");
            var e = Machine(B, 5, 4); e.Intent = null;
            var task = RaidJobFinder.JobOf(B, lever);
            Assert.AreEqual((RaidJob.Strike, "sabotaj"), (task.Job, task.Kind));
            Assert.IsTrue(RaidJobFinder.Good(B, lever, "sabotaj", new Baskin.Pt(5, 4)));
            Assert.IsFalse(RaidJobFinder.Good(B, lever, "sabotaj", new Baskin.Pt(3, 4)), "arkadaş");
            Assert.IsFalse(RaidJobFinder.Good(B, lever, "sabotaj", new Baskin.Pt(4, 3)), "istasyon");
            emp.Acted = false; e.Dead = true; Put(emp, 0, 0);
            Assert.IsNotEmpty(Baskin.Targets(B, emp, "emp"), "EMP boş kareye de atılır");
            Assert.IsFalse(RaidJobFinder.HasWork(B, emp), "boş kare iş değil");
        }

        [Test]
        public void ServerRoom_IsTheLeversGoal()
        {
            var B = Room(out var lever, out var emp, out _);
            var t = Baskin.TargetsLeft(B)[0];
            B.Params.MissionKind = "sabotage"; t.O.K = "node";
            Assume.That(!Baskin.IsLoot(B));
            Assert.AreEqual(RaidJob.Approach, RaidJobFinder.JobOf(B, lever).Job);
            Assert.AreEqual(RaidJob.None, RaidJobFinder.JobOf(B, emp).Job, "sunucuyu yalnız Levye kırar");
        }

        /// <summary>EMRİ İLET'in altındaki sayı hakkı kalan kişidir: yakında işi olmayan ama yürüyebilen de sayılır, “Herkes oynadı” ancak kimsenin
        /// hakkı kalmayınca yazar. Emrin onayı yine yalnız işi duranı sorar.</summary>
        [Test]
        public void CanStillPlay_CountsWhoeverCanStillWalk_EvenWithoutAJob()
        {
            var B = Room(out var lever, out var emp, out var hook);
            B.Params.MissionKind = "sabotage"; Baskin.TargetsLeft(B)[0].O.K = "node";
            Spend(lever, hook);
            Assert.IsTrue(Baskin.CanMove(B, emp), "yürüyebilir");
            Assert.IsFalse(RaidJobFinder.HasWork(B, emp), "sunucuyu yalnız Levye kırar: işi yok");
            WithSource(B.Clone(), s =>
            {
                Assert.AreEqual(1, s.Current.CanStillPlay, "işi olmasa da yürüyebilen sayılır");
                s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm, "işi olmayan için onay sorulmaz"); Assert.AreEqual(0, s.Current.CanStillPlay, "makine evresinde sayı yok");
            });
            hook.Moved = hook.Acted = false;
            WithSource(B.Clone(), s => Assert.AreEqual(2, s.Current.CanStillPlay));
            Spend(emp, hook);
            WithSource(B.Clone(), s => Assert.AreEqual(0, s.Current.CanStillPlay, "herkes oynadı"));
        }

        [Test]
        public void SampleBoard_AndMachinePhase_HaveNoJob()
        {
            var old = Baskin.Create(new RaidParams { Seed = 11 });
            Assert.AreEqual(RaidJob.None, RaidJobFinder.Find(old, null).Job, "örnek tahta");
            Assert.IsTrue(RaidJobFinder.HasWork(old, old.Units.First(Baskin.IsSpecialist)), "örnek tahtada eski ölçü: hak");
            var B = Room(out _, out _, out _);
            B.Phase = "enemy";
            Assert.AreEqual(RaidJob.None, RaidJobFinder.Find(B, null).Job);
        }

        // ---------- İşareti izleyen oyuncu ----------
        /// <summary>
        /// Yalnız işareti izleyen oyuncu tıkanmaz: her işaret yapılabilir bir hamledir, hamle tahtayı değiştirir, bir turda en çok on iki işaret
        /// çıkar ve baskın biter (kazanılır ya da kaybedilir). Bulucu hiçbir adımda tahtayı değiştirmez.
        /// </summary>
        [Test]
        public void FollowingTheCue_NeverStalls()
        {
            int won = 0, raids = 0;
            foreach (uint seed in new uint[] { 79, 1, 2, 3, 4, 5, 6, 7 })
            {
                var sim = FacilityDeskKit.New(seed);
                FacilityDeskKit.StartFirst(sim);
                raids++;
                if (Follow(new FacilityRaidSession(sim, null).Open(), "ilk bölge, tohum " + seed)) won++;
            }
            foreach (string region in new[] { "weu", "sea" })
            {
                var sim = FacilityDeskKit.Reach(79, region);
                FacilityDeskKit.StartFirst(sim);
                raids++;
                if (Follow(new FacilityRaidSession(sim, null).Open(), region)) won++;
            }
            TestContext.WriteLine($"kazanılan {won}/{raids}");
            Assert.Greater(won, 0, "işareti izleyen en az birini kazanır");
        }

        /// <summary>Baskını yalnız işareti izleyerek bitirir; kazanıldıysa true (<see cref="CalmSeedTests"/> da kullanır).</summary>
        internal static bool Follow(Baskin.BState B, string where)
        {
            var distance = typeof(RaidJobFinder).GetMethod("Distance", BindingFlags.Static | BindingFlags.NonPublic);
            for (int turn = 0; turn < 60; turn++)
            {
                for (int step = 0; B.Phase == "player"; step++)
                {
                    string at = $"{where}, tur {B.Turn}, adım {step}";
                    Assert.Less(step, 12, at + ": tur bitmiyor");
                    // İmza zırh plakasını yazmaz
                    string State() => Baskin.Signature(B) + string.Join(",", B.Units.Select(v => v.Armor));
                    string before = State();
                    var task = RaidJobFinder.Find(B, null);
                    Assert.AreEqual(before, State(), at + ": bulucu tahtayı değiştirdi");
                    at += " " + task.Job + " " + task.Kind;
                    if (task.Job == RaidJob.Order) { Assert.IsFalse(B.Units.Any(v => Baskin.IsSpecialist(v) && RaidJobFinder.HasWork(B, v)), at + ": işi olan varken emir"); break; }
                    Assert.AreNotEqual(RaidJob.None, task.Job, at);
                    var u = B.Units.Single(v => v.Id == task.Unit);
                    Assert.IsTrue(RaidJobFinder.HasWork(B, u), at);
                    bool done;
                    if (task.Kind == RaidMoveInfoText.Exit) done = Baskin.EnterGate(B, u.Id);
                    else if (task.Kind != null && (task.Kind == Baskin.CrateAbility || Baskin.HasAbility(u, task.Kind)))
                    {
                        var p = Baskin.Targets(B, u, task.Kind).First(t => task.Kind == Baskin.CrateAbility || RaidJobFinder.Good(B, u, task.Kind, t));
                        done = Baskin.DoAct(B, u.Id, p.X, p.Y, task.Kind);
                    }
                    else if (task.Kind != null)
                    {
                        var p = Baskin.ActionTargets(B, u, task.Kind, task.Body).First();
                        done = Baskin.DoAction(B, u.Id, task.Kind, p.X, p.Y, task.Body);
                    }
                    else
                    {
                        IReadOnlyList<Baskin.Pt> goals = task.Job == RaidJob.Approach
                            ? task.Tiles.SelectMany(t => Baskin.Dirs.Select(d => new Baskin.Pt(t.X + d[0], t.Y + d[1]))).ToList() : task.Tiles;
                        var map = (int[,])distance.Invoke(null, new object[] { B, goals, true });
                        if (map[u.Y, u.X] == int.MaxValue) map = (int[,])distance.Invoke(null, new object[] { B, goals, false });
                        var to = Baskin.Reachable(B, u).OrderBy(p => map[p.Y, p.X]).First();
                        done = Baskin.DoMove(B, u.Id, to.X, to.Y);
                    }
                    Assert.IsTrue(done, at + ": işaretin hamlesi yapılamadı");
                    Assert.AreNotEqual(before, State(), at + ": hamle bir şey değiştirmedi");
                }
                if (B.Phase != "player") return B.Phase == "won";
                Baskin.EndTurn(B);
                if (B.Phase == "won" || B.Phase == "lost") return B.Phase == "won";
            }
            Assert.Fail(where + ": 60 turda bitmedi");
            return false;
        }

        // ---------- Onaylar ----------
        [Test]
        public void EndTurn_AsksOnlyForThoseWithWork()
        {
            var B = Room(out var lever, out var emp, out var hook);
            Spend(emp, hook); lever.Moved = true; lever.Acted = false; Put(lever, 4, 4);
            WithSource(B.Clone(), s => { s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm, "yürüdü, vuracak kimse yok: sorulmaz"); Assert.AreNotEqual("player", s.State.Phase); });
            Machine(B, 5, 4).Intent = null;
            WithSource(B, s =>
            {
                s.EndTurn();
                Assert.IsTrue(s.Current.EndConfirm, "yanında makine var");
                Assert.IsFalse(s.Current.LeaveConfirm);
                Assert.AreEqual(1, s.Current.Unused.Length);
                Assert.AreEqual((RaidConfirmText.EndTitle, "EMRİ İLET"), (RaidConfirmText.TitleOf(s.Current), RaidConfirmText.ActionOf(s.Current)));
            });
        }

        [Test]
        public void LastExit_AsksOnce_WhenSomeoneIsDown()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            var gate = Baskin.GateTiles(B);
            Put(hook, 6, 4); MakeBody(hook);
            Put(lever, gate[0].X, gate[0].Y); Put(emp, gate[1].X, gate[1].Y);
            WithSource(B, s =>
            {
                s.Select(Letter(emp)); s.EnterGate();
                Assert.IsTrue(s.State.Units.Single(u => u.Id == emp.Id).Out, "son kişi değil: sorulmaz");
                s.Select(Letter(lever)); s.EnterGate();
                Assert.IsTrue(s.Current.EndConfirm && s.Current.LeaveConfirm, "son kişi: sorulur");
                Assert.AreEqual(1, s.Current.LeftBehind.Length);
                Assert.AreEqual(1, RaidConfirmText.End(s.Current).Length);
                Assert.AreNotEqual(RaidConfirmText.EndTitle, RaidConfirmText.TitleOf(s.Current));
                s.Cancel();
                Assert.IsFalse(s.Current.EndConfirm); Assert.IsFalse(s.Current.LeaveConfirm); Assert.IsFalse(s.SelectedUnit.Out, "vazgeçti");
                s.EnterGate();
                Assert.IsTrue(s.Current.LeaveConfirm);
                s.EndTurn();
                Assert.IsTrue(s.State.Units.Single(u => u.Id == lever.Id).Out, "onayın düğmesi (ve Enter) çıkarır, turu bitirmez");
            });
        }

        [Test]
        public void LastExit_DoesNotAsk_WhenCarryingHim_OrWithTheStretcher()
        {
            var B = Room(out var lever, out var emp, out var hook, escape: true);
            emp.Out = true; Put(lever, 4, 4); Put(hook, 4, 3); MakeBody(hook);
            Assert.AreEqual(1, RaidJobFinder.LeftBehind(B, lever).Count);
            var stretcher = B.Moves.GetType().GetField("Stretcher");
            stretcher.SetValue(B.Moves, true);
            Assert.IsEmpty(RaidJobFinder.LeftBehind(B, lever), "sedye yatanları çıkarır");
            Assert.IsNull(RaidJobFinder.Fallen(B));
            stretcher.SetValue(B.Moves, false);
            Assert.IsTrue(Baskin.DoAction(B, lever.Id, Baskin.ActCarry, 4, 3, hook.Id));
            Assert.IsEmpty(RaidJobFinder.LeftBehind(B, lever), "sırtında");
        }

        // ---------- İstasyonlar ----------
        [Test]
        public void AimedStations_OnlyThoseAMachineWillHit()
        {
            var B = Room(out _, out _, out _);
            Baskin.CellAt(B, 4, 3).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 3, Max = 3 };
            Assert.IsEmpty(RaidJobFinder.AimedStations(B));
            var e = Machine(B, 4, 4); e.Type = "bakim";
            e.Intent = new Baskin.Intent { Kind = "melee", Dir = 0, Range = 1 };
            Assume.That(Baskin.Intents(B).Any(i => i.HasTarget && i.TargetX == 4 && i.TargetY == 3), "niyet istasyonda");
            Assert.AreEqual((4, 3), RaidJobFinder.AimedStations(B).Select(p => (p.X, p.Y)).Single());
        }

        // ---------- Süreler, renkler, satırlar ----------
        [Test]
        public void Times_AreTwiceTheRooms_AndTokensMatchTheAsset()
        {
            var ek5 = (JObject)JObject.Parse(File.ReadAllText("Assets/Corrigible/Desk/Data/Sade/raid_tokens.json"))["hud"]["ek5"];
            var theme = AssetDatabase.LoadAssetAtPath<RaidTheme>("Assets/Corrigible/Desk/Resources/RaidTheme.asset");
            foreach (var json in new[] { (JObject)ek5["cue"], (JObject)ek5["tour"] }) foreach (var p in json.Descendants().OfType<JProperty>().Where(p => !p.Value.HasValues && p.Value.Type == JTokenType.Integer || p.Value.Type == JTokenType.Float))
                Assert.AreEqual((float)p.Value, theme.Number(p.Path, float.NaN), 1e-4f, p.Path);
            Assert.AreEqual("FFB060", ColorUtility.ToHtmlStringRGB(theme.Get("hud.ek5.cue.color")), "iş amberi; sarı yalnız seçimdir");
            Assert.AreEqual((3f, 3f), (theme.Number("hud.ek5.cue.showS"), theme.Number("hud.ek5.tour.stepS")), "işaret ve tanıtım adımı üçer saniye");
            CueClock.Timing raid = CueClock.Timing.From(theme), room = CueClock.Timing.From(SiginakTheme.Active);
            Assert.AreEqual((40f, 40f, 90f), (raid.NudgeS, raid.RepeatS, raid.LineS));
            Assert.AreEqual((room.NudgeS * 2, room.LineS * 2), (raid.NudgeS, raid.LineS), "odanın iki katı");
        }

        [Test]
        public void EveryJob_HasALine_ExceptNone()
        {
            foreach (RaidJob job in Enum.GetValues(typeof(RaidJob)))
            {
                var line = RaidRadioText.Waiting("Iris", job, "Nell", true, false, false);
                Assert.AreEqual(job == RaidJob.None, line == null, job.ToString());
                if (line != null) Assert.AreEqual(RadioVoice.Team, line.Voice, job.ToString());
            }
        }
    }
}
