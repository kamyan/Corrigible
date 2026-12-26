using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>İsimli kişi/eşya sahipliği, vardiya kilidi, gerçek üretim ve gelişim yuvası için deterministik regresyonlar.</summary>
    public class PlanningBoardTests
    {
        /// <summary><paramref name="kitTurns"/>: iki vardiyalık iş isteyen testler EMP kitini 2 yapar (oyunda kit tek vardiyadır).</summary>
        static Simulation Ready(uint seed = 79, int kitTurns = 1) => Simulation.NewGame(seed, new Balance
        { shelterEventsEnabled = false, boardKitTurns = kitTurns,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100
        });

        /// <summary>Depodaki EMP kitleri (başlangıç kiti sahibinin üstündedir, sayılmaz).</summary>
        static int StoredEmpKits(Simulation sim) => sim.Board.Equipment.Count(e => e.Kind == "kit_emp" && e.OwnerId == null);

        static void Close(Simulation sim)
        {
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            string receipt = sim.Board.ReceiptId;
            Assert.IsTrue(sim.FileShift(receipt).Ok);
        }

        /// <summary>Ek5-S79: alarm yalnız eşikte sıfırlandığından uzun harekâtta kuşatma gelir; karar vardiyasında kanat savunulur,
        /// tutulur ve vardiya kapanır. Kuşatma yoksa hiçbir şey yapmaz.</summary>
        static void HoldSiege(Simulation sim)
        {
            if (!sim.SiegeDecisionDue) return;
            string wing = sim.PendingSiege.Sector;
            FacilityKit.Defend(sim);
            FacilityKit.PlayDefense(sim);
            Assert.IsTrue(sim.LiberationSector(wing).Captured, wing + ": savunulan kanat tutuldu");
            Close(sim);
        }

        static void ReserveRecipe(Simulation sim, string recipeId)
        {
            Assert.IsTrue(sim.QueueProduction(recipeId).Ok);
            foreach (var input in sim.BoardRecipes.Single(r => r.Id == recipeId).Inputs)
                Assert.IsTrue(sim.ReserveProductionMaterial(input.Kind, input.Quantity).Ok);
        }

        [Test]
        public void AutomaticProduction_PartialInputsStayAndProduceOnlyAfterACompleteRecipe()
        {
            var sim=Ready();Assert.IsTrue(sim.EnableAutomaticProduction().Ok);
            int metal=sim.Board.Material("metal").Quantity, cloth=sim.Board.Material("kumas").Quantity, count=sim.Board.Equipment.Count;
            Assert.IsTrue(sim.StageProductionMaterial("metal",2).Ok);Close(sim);
            Assert.AreEqual(metal,sim.Board.Material("metal").Quantity);Assert.AreEqual(count,sim.Board.Equipment.Count);
            Assert.IsTrue(sim.StageProductionMaterial("kumas",1).Ok);Close(sim);
            Assert.AreEqual(count+1,sim.Board.Equipment.Count);Assert.AreEqual(metal-2,sim.Board.Material("metal").Quantity);Assert.AreEqual(cloth-1,sim.Board.Material("kumas").Quantity);
            Assert.AreEqual(0,sim.Board.ProductionInputs.Sum(m=>m.Quantity));
        }

        [Test]
        public void AutomaticProduction_PrefersMissingFieldKitAndReplaysItsInputs()
        {
            var sim=Ready();Assert.IsTrue(sim.ScrapEquipment(sim.Board.Equipment.First(e=>e.Kind=="kit_ana").Id).Ok);
            Assert.IsTrue(sim.EnableAutomaticProduction().Ok);Assert.IsTrue(sim.StageProductionMaterial("metal",1).Ok);Assert.IsTrue(sim.StageProductionMaterial("devre",1).Ok);
            Assert.AreEqual("kit_ana",sim.AutomaticProductionRecipe.Id);Close(sim);
            Assert.IsTrue(sim.Board.Equipment.Any(e=>e.Kind=="kit_ana"));Assert.AreEqual(1,sim.Board.Equipment.Count(e=>e.Kind=="kit_tek"),"aynı girdiyi isteyen Levye üretilmez");
            sim.Record.day=sim.S.Day;var restored=Replay.Restore(sim.Record);
            Assert.IsTrue(restored.Board.AutomaticProduction);Assert.AreEqual(sim.S.Rng.State,restored.S.Rng.State);
            CollectionAssert.AreEqual(sim.Board.Materials.Select(m=>m.Quantity),restored.Board.Materials.Select(m=>m.Quantity));
            CollectionAssert.AreEqual(sim.Board.ProductionInputs.Select(m=>m.Quantity),restored.Board.ProductionInputs.Select(m=>m.Quantity));
            CollectionAssert.AreEqual(sim.Board.Equipment.Select(e=>e.Id+e.Kind),restored.Board.Equipment.Select(e=>e.Id+e.Kind));
        }

        [Test]
        public void AutomaticProduction_WithoutProducerOrStorageSpaceSpendsNothing()
        {
            var sim=Ready();sim.EnableAutomaticProduction();sim.StageProductionMaterial("metal",2);sim.StageProductionMaterial("kumas",1);
            var producer=sim.Board.People.First(p=>p.Job=="craft");sim.AssignResident(producer.Id,"rest");int metal=sim.Board.Material("metal").Quantity;Close(sim);
            Assert.AreEqual(metal,sim.Board.Material("metal").Quantity);Assert.AreEqual(3,sim.Board.ProductionInputs.Sum(m=>m.Quantity));
            sim.AssignResident(producer.Id,"craft");
            while(sim.Board.Equipment.Count<sim.B.boardEquipmentCapacity)sim.Board.Equipment.Add(new BoardEquipment{Id="fixture-"+sim.Board.Equipment.Count,Kind="armor"});
            Close(sim);Assert.AreEqual(metal,sim.Board.Material("metal").Quantity);Assert.AreEqual(3,sim.Board.ProductionInputs.Sum(m=>m.Quantity));
        }

        [Test]
        public void AutomaticProduction_ReservationCanReturnToDepotAndCannotExceedStockAndStaysOpenAfterTheSlip()
        {
            var sim=Ready();sim.EnableAutomaticProduction();int metal=sim.BoardMaterialFree("metal");sim.StageProductionMaterial("metal",1);
            Assert.AreEqual(metal-1,sim.BoardMaterialFree("metal"));Assert.IsTrue(sim.StageProductionMaterial("metal",0).Ok);Assert.AreEqual(metal,sim.BoardMaterialFree("metal"));
            int commands=sim.Record.commands.Count;uint rng=sim.S.Rng.State;
            Assert.IsFalse(sim.StageProductionMaterial("metal",metal+1).Ok);Assert.AreEqual(commands,sim.Record.commands.Count);Assert.AreEqual(rng,sim.S.Rng.State);
            Assert.IsTrue(sim.PrintShift().Ok);Assert.IsTrue(sim.StageProductionMaterial("metal",1).Ok,"basılı fiş panoyu kilitlemez");Assert.AreEqual(metal-1,sim.BoardMaterialFree("metal"));
        }

        [Test]
        public void NamedCommunity_CanCompleteAllRegionsWithDefaultEconomy_AndReplayTheVictory()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            for (int region = 0; region < GameData.Regions.Length; region++)
            {
                string current = sim.S.Liberation.CurrentRegion;
                while (!sim.LiberationRegion(current).Completed)
                {
                    FacilityKit.ChooseReward(sim);
                    HoldSiege(sim);
                    var sector = sim.NextLiberationSector(current);
                    var launched = sim.StartLiberationRaid(sector.Id);
                    Assert.IsTrue(launched.Ok, launched.Msg);
                    FacilityKit.ResolveRaid(sim, true);
                    if (sim.S.Ending == null) Close(sim);
                }
                if (sim.S.Ending == null && !sim.AllRegionsFree)
                {
                    Assert.IsNotEmpty(sim.LiberationFrontier);
                    Assert.IsTrue(sim.SelectLiberationRegion(sim.LiberationFrontier.First()).Ok);
                }
            }
            // Mars finali: 12/12 oyunu bitirmez; son şalter finali açar, çekirdek Mars'ın üçüncü kanadında düşer
            Assert.IsNull(sim.S.Ending);
            Assert.IsTrue(sim.AllRegionsFree);
            Assert.IsNotEmpty(sim.Facility.Sieges, "uzun harekâtta kuşatma gelir (Ek5-S79) ve savunulur");
            FacilityKit.ChooseReward(sim);
            HoldSiege(sim);
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            while (sim.S.Ending == null)
            {
                var wing = sim.NextLiberationSector(GameData.MarsId);
                var launched = sim.StartLiberationRaid(wing.Id);
                Assert.IsTrue(launched.Ok, launched.Msg);
                FacilityKit.ResolveRaid(sim, true);
                if (sim.S.Ending == null) Close(sim);
            }
            Assert.AreEqual("silme", sim.S.Ending);
            Assert.AreEqual(3, sim.MarsWingsTaken);
            Assert.AreEqual(0, sim.Occupation);
            Assert.AreEqual(8, sim.Board.People.Count(p => p.Alive));
            Assert.Greater(sim.Shelter.Supplies, 0);
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(sim.Record);
            Assert.AreEqual(sim.S.Ending, restored.S.Ending);
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
            Assert.AreEqual(sim.Shelter.Supplies, restored.Shelter.Supplies);
        }

        [Test]
        public void SameSeed_CreatesEightDistinctKnownResidentsAndCorrelatedProfiles()
        {
            var sim = Ready();
            var same = Ready();
            Assert.AreEqual(8, sim.Board.People.Count);
            Assert.AreEqual(8, sim.Board.People.Select(p => p.Id).Distinct().Count());
            Assert.AreEqual(8, sim.Board.People.Select(p => p.Name).Distinct().Count());
            CollectionAssert.AreEqual(sim.Board.People.Select(p => p.Name), same.Board.People.Select(p => p.Name));
            CollectionAssert.AreEqual(sim.Board.People.Select(p => p.Hp), same.Board.People.Select(p => p.Hp));
            CollectionAssert.AreEqual(sim.Board.People.Select(p => p.Move), same.Board.People.Select(p => p.Move));
            Assert.IsTrue(sim.Board.People.All(p => p.Alive && !p.Restricted && p.Hp == p.MaxHp));
            Assert.IsTrue(sim.Board.People.All(p => p.MaxHp >= 2 && p.Move >= 2 && p.Power >= 1));
            Assert.AreEqual(sim.S.Rng.State, same.S.Rng.State);
            Assert.AreEqual(0, sim.Record.commands.Count);
        }

        [Test]
        public void Assignment_SwapsExactlyTwoPeopleAndInvalidDropDoesNotMutateOrConsumeRandomness()
        {
            var sim = Ready();
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            var emp = sim.Board.People.Single(p => p.Job == "emp");
            uint rng = sim.S.Rng.State;
            Assert.IsTrue(sim.AssignResident(producer.Id, "emp").Ok);
            Assert.AreEqual("emp", producer.Job);
            Assert.AreEqual("craft", emp.Job);
            Assert.AreEqual(1, sim.Board.People.Count(p => p.Job == "emp"));
            Assert.AreEqual(1, sim.Board.People.Count(p => p.Job == "craft"));
            int commands = sim.Record.commands.Count;
            Assert.IsFalse(sim.AssignResident(producer.Id, "missing").Ok);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual("emp", producer.Job);
            Assert.AreEqual(rng, sim.S.Rng.State);
            producer.Down = 1;
            Assert.IsFalse(sim.AssignResident(producer.Id, "cook").Ok);
            Assert.AreEqual("emp", producer.Job);
        }

        [Test]
        public void Equipment_TransfersOnePhysicalItemAndSwapsOccupiedPocketWithoutDuplication()
        {
            var sim = Ready();
            var first = sim.Board.People[0];
            var second = sim.Board.People[1];
            var firstKit = sim.Board.Equipment.Single(e => e.OwnerId == first.Id && e.Kind.StartsWith("kit_"));
            var secondKit = sim.Board.Equipment.Single(e => e.OwnerId == second.Id && e.Kind.StartsWith("kit_"));
            int count = sim.Board.Equipment.Count;
            // Kayıt 28: kit takas edilmez (üç satır, her biri herhangi bir eşya); ikinci kişi iki kit ve zırhla dolar
            Assert.IsTrue(sim.EquipResident(firstKit.Id, second.Id).Ok);
            Assert.AreEqual(second.Id, firstKit.OwnerId);
            Assert.AreEqual(second.Id, secondKit.OwnerId);
            Assert.AreEqual(count, sim.Board.Equipment.Count);
            Assert.AreEqual(count, sim.Board.Equipment.Select(e => e.Id).Distinct().Count());
            Assert.AreEqual(3, sim.Board.Equipment.Count(e => e.OwnerId == second.Id));
            var thirdKit = sim.Board.Equipment.Single(e => e.Kind == "kit_ana");
            string thirdOwner = thirdKit.OwnerId;
            Assert.AreEqual(Loc.T("Kişi en fazla üç eşya taşır."), sim.EquipResident(thirdKit.Id, second.Id).Msg);
            Assert.AreEqual(thirdOwner, thirdKit.OwnerId);
            var firstArmor = sim.Board.Equipment.Single(e => e.OwnerId == first.Id && e.Kind == "armor");
            Assert.AreEqual(Loc.T("Aynı eşyadan ikincisi taşınmaz."), sim.EquipResident(firstArmor.Id, second.Id).Msg);
            Assert.AreEqual(first.Id, firstArmor.OwnerId);
            // Dolu yardımcı ekipman yuvası takas edilir: yenisi gelir, eskisi yenisinin geldiği yere (depoya) döner; kopya yok
            var wire = sim.AddBoardEquipment(FacilityGear.Wire, first.Id);
            var decoy = sim.AddBoardEquipment(FacilityGear.Decoy);
            Assert.IsTrue(sim.EquipResident(decoy.Id, first.Id).Ok);
            Assert.AreEqual(first.Id, decoy.OwnerId);
            Assert.IsNull(wire.OwnerId);
            Assert.AreEqual(count + 2, sim.Board.Equipment.Select(e => e.Id).Distinct().Count());
            Assert.IsTrue(sim.EquipResident(firstKit.Id, null).Ok);
            Assert.IsNull(firstKit.OwnerId);
            Assert.IsFalse(sim.EquipResident(firstKit.Id, null).Ok);
        }

        [Test]
        public void Scrapping_RemovesOneOwnedItemReturnsMetalOnceAndReplays()
        {
            var sim = Ready();
            var plate = sim.Board.Equipment.First(e => e.Kind == "armor");
            string id = plate.Id;
            int metal = sim.Board.Material("metal").Quantity;
            int count = sim.Board.Equipment.Count;
            Assert.IsTrue(sim.ScrapEquipment(id).Ok);
            Assert.IsNull(sim.Board.EquipmentItem(id));
            Assert.AreEqual(count - 1, sim.Board.Equipment.Count);
            Assert.AreEqual(metal + sim.B.boardScrapMetal, sim.Board.Material("metal").Quantity);
            Assert.IsFalse(sim.ScrapEquipment(id).Ok);
            var restored = Replay.Restore(sim.Record);
            Assert.IsNull(restored.Board.EquipmentItem(id));
            Assert.AreEqual(sim.Board.Material("metal").Quantity, restored.Board.Material("metal").Quantity);
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsTrue(sim.ScrapEquipment(sim.Board.Equipment.First(e => e.Kind == "armor" && !e.Bound).Id).Ok, "basılı fiş panoyu kilitlemez");
        }

        [Test]
        public void Production_ReservesWithoutSpending_PaysOnlyFirstWorkingShift_AndCanChangeWorker()
        {
            var sim = Ready(kitTurns: 2);
            int metal = sim.Board.Material("metal").Quantity;
            int circuits = sim.Board.Material("devre").Quantity;
            ReserveRecipe(sim, "kit_emp");
            Assert.AreEqual(metal, sim.Board.Material("metal").Quantity);
            Assert.AreEqual(metal - sim.B.boardKitMetal, sim.BoardMaterialFree("metal"));
            var order = sim.Board.Orders.Single();
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            Close(sim);
            Assert.IsTrue(order.Started);
            Assert.AreEqual(1, order.Remaining);
            Assert.AreEqual(metal - sim.B.boardKitMetal, sim.Board.Material("metal").Quantity);
            Assert.AreEqual(circuits - sim.B.boardKitCircuits, sim.Board.Material("devre").Quantity);
            Assert.IsTrue(sim.AssignResident(producer.Id, "rest").Ok);
            Close(sim);
            Assert.AreEqual(1, order.Remaining, "İşçisiz iş durur; ilerleme kişiye bağlı değildir.");
            var replacement = sim.Board.People.First(p => p.Alive && p.Job == "rest" && p.Id != producer.Id);
            Assert.IsTrue(sim.AssignResident(replacement.Id, "craft").Ok);
            Close(sim);
            Assert.AreEqual(0, sim.Board.Orders.Count);
            Assert.AreEqual(1, StoredEmpKits(sim));
            Assert.AreEqual(metal - sim.B.boardKitMetal, sim.Board.Material("metal").Quantity, "İkinci iş vardiyası tekrar ödeme yapmaz.");
            Assert.AreEqual(circuits - sim.B.boardKitCircuits, sim.Board.Material("devre").Quantity);
        }

        [Test]
        public void ExperiencedProducer_CompletesTwoShiftWorkInOneShiftWithoutDiscountingInputs()
        {
            var sim = Ready(kitTurns: 2);
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            producer.Experience.Single(e => e.Subject == "craft").Points = sim.B.boardExperiencedAt;
            int metal = sim.Board.Material("metal").Quantity;
            ReserveRecipe(sim, "kit_emp");
            Close(sim);
            Assert.AreEqual(0, sim.Board.Orders.Count);
            Assert.AreEqual(1, StoredEmpKits(sim));
            Assert.AreEqual(metal - sim.B.boardKitMetal, sim.Board.Material("metal").Quantity);
        }

        [Test]
        public void Cancellation_ReleasesDraftReservationButDoesNotRefundStartedWork()
        {
            var sim = Ready(kitTurns: 2);
            int metal = sim.Board.Material("metal").Quantity;
            ReserveRecipe(sim, "kit_emp");
            Assert.IsTrue(sim.CancelProduction(sim.Board.Orders.Single().Id).Ok);
            Assert.AreEqual(metal, sim.BoardMaterialFree("metal"));
            ReserveRecipe(sim, "kit_emp");
            Close(sim);
            Assert.IsTrue(sim.CancelProduction(sim.Board.Orders.Single().Id).Ok);
            Assert.AreEqual(metal - sim.B.boardKitMetal, sim.BoardMaterialFree("metal"));
            Assert.AreEqual(0, StoredEmpKits(sim));
        }

        /// <summary>
        /// Kayıt 24 (KARAKTER GELİŞTİRME): gelişim yuvası işi dışlar (üretici yuvadayken emir başlamaz, iş deneyimi yok); eski
        /// eğitimin aksine kişi tek kapanışta Boşta'ya dönmez, sayaç sürer. Elle göreve dönüş sayacı sıfırlar; tamamlanan CAN
        /// gelişimi yeniden açılmaz.
        /// </summary>
        [Test]
        public void Development_IsExclusive_KeepsTheSlot_AndRejectsACompletedTrack()
        {
            var sim = Ready();
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            int craft = producer.Skill("craft");
            ReserveRecipe(sim, "armor");
            Assert.IsTrue(sim.DevelopResident(producer.Id, "can").Ok);
            Close(sim);
            Assert.AreEqual(craft, producer.Skill("craft"), "Gelişim ve iş deneyimi aynı kişiye aynı vardiyada verilmez.");
            Assert.AreEqual(PlanningBoardData.DevelopHp, producer.Job, "Gelişim üç kapanış sürer; kişi yuvada kalır.");
            Assert.AreEqual(1, producer.Growth);
            Assert.IsFalse(sim.Board.Orders.Single().Started);
            Assert.IsTrue(sim.AssignResident(producer.Id, "craft").Ok);
            Assert.AreEqual(0, producer.Growth);
            Close(sim);
            Assert.IsTrue(sim.Board.Orders.Count == 0 || sim.Board.Orders.Single().Started, "Göreve dönen üretici işi başlatır.");
            producer.HpGains = sim.B.boardDevelopMaxHpGain;
            Assert.IsFalse(sim.DevelopResident(producer.Id, "can").Ok);
            Assert.AreEqual("craft", producer.Job);
        }

        [Test]
        public void EmptyProduction_DoesNotCreateExperience()
        {
            var sim = Ready();
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            int craft = producer.Skill("craft");
            Close(sim);
            Assert.AreEqual(craft, producer.Skill("craft"));
        }

        [Test]
        public void Receipt_LeavesThePlanOpen_AndOnlyCurrentReceiptAdvancesExactlyOnce()
        {
            var sim = Ready();
            int day = sim.S.Day;
            uint rng = sim.S.Rng.State;
            sim.Step();
            Assert.AreEqual(day, sim.S.Day, "Fiş kutuya bırakılmadan zaman geçmez.");
            Assert.IsTrue(sim.PrintShift().Ok);
            string receipt = sim.Board.ReceiptId;
            string text = sim.Board.ReceiptText;
            var moved = sim.Board.People.First(p => p.Job == "craft");
            Assert.IsTrue(sim.AssignResident(moved.Id, "rest").Ok, "basılı fiş panoyu kilitlemez");
            Assert.AreEqual(receipt, sim.Board.ReceiptId, "aynı fiş");
            Assert.AreNotEqual(text, sim.Board.ReceiptText, "fişin metni yeni planı yazar");
            Assert.IsTrue(sim.AssignResident(moved.Id, "craft").Ok);
            Assert.AreEqual(text, sim.Board.ReceiptText);
            Assert.IsFalse(sim.PrintShift().Ok);
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.IsFalse(sim.FileShift("eski-fis").Ok);
            Assert.IsTrue(sim.FileShift(receipt).Ok);
            Assert.AreEqual(day + 1, sim.S.Day);
            Assert.IsFalse(sim.Board.Printed);
            Assert.IsFalse(sim.FileShift(receipt).Ok);
            Assert.AreEqual(day + 1, sim.S.Day);
        }

        [Test]
        public void Replay_RestoresPendingReceiptAndStartedProduction_ThenContinuesIdentically()
        {
            var sim = Ready(kitTurns: 2);
            var trainee = sim.Board.People.First(p => p.Job == "rest");
            Assert.IsTrue(sim.DevelopResident(trainee.Id, "can").Ok);
            ReserveRecipe(sim, "kit_emp");
            Close(sim);
            Assert.IsTrue(sim.PrintShift().Ok);
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(sim.Record);
            Assert.AreEqual(sim.Board.ReceiptId, restored.Board.ReceiptId);
            Assert.AreEqual(sim.Board.ReceiptText, restored.Board.ReceiptText);
            Assert.IsTrue(restored.Board.Printed);
            Assert.AreEqual(sim.Board.Orders.Single().Remaining, restored.Board.Orders.Single().Remaining);
            Assert.AreEqual(sim.Board.Material("metal").Quantity, restored.Board.Material("metal").Quantity);
            Assert.AreEqual(1, trainee.Growth);
            Assert.AreEqual(trainee.Job, restored.Board.Person(trainee.Id).Job);
            Assert.AreEqual(trainee.Growth, restored.Board.Person(trainee.Id).Growth);
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
            string receipt = sim.Board.ReceiptId;
            Assert.IsTrue(sim.FileShift(receipt).Ok);
            Assert.IsTrue(restored.FileShift(receipt).Ok);
            Assert.AreEqual(sim.S.Day, restored.S.Day);
            Assert.AreEqual(sim.Shelter.Supplies, restored.Shelter.Supplies);
            CollectionAssert.AreEqual(sim.Board.Equipment.Select(e => e.Id + ":" + e.Kind + ":" + e.OwnerId), restored.Board.Equipment.Select(e => e.Id + ":" + e.Kind + ":" + e.OwnerId));
            Assert.AreEqual(2, trainee.Growth);
            Assert.AreEqual(trainee.Growth, restored.Board.Person(trainee.Id).Growth);
            Assert.AreEqual(trainee.MaxHp, restored.Board.Person(trainee.Id).MaxHp);
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
        }

        [Test]
        public void TacticalPreviewAndActualBoard_UseTheSameIndividualsAndEffectiveBodyValues()
        {
            var sim = Ready();
            var person = sim.Board.People.Single(p => p.Job == "tek");
            person.Hp = person.MaxHp - 1;
            // Kayıt 28: saha ustalığı tek konu (FieldSubject)
            person.Experience.Single(e => e.Subject == PlanningBoardData.FieldSubject).Points = sim.B.boardExperiencedAt;
            var preview = sim.PlanningSquad();
            Assert.AreEqual(person.Id, preview[0].PersonId);
            Assert.AreEqual(person.Hp, preview[0].Hp);
            Assert.AreEqual(person.MaxHp, preview[0].MaxHp);
            Assert.AreEqual(System.Math.Min(sim.B.boardMaxFieldMove, person.Move + sim.B.boardFieldSkillMoveBonus), preview[0].Move);
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            var board = sim.OpenRaidRoom();
            var actual = board.Units.Single(u => u.PersonId == person.Id);
            Assert.AreEqual(preview[0].Hp, actual.Hp);
            Assert.AreEqual(preview[0].MaxHp, actual.Max);
            Assert.AreEqual(preview[0].Move, actual.MoveRange);
            Assert.AreEqual(preview[0].Power, actual.Power);
            Assert.AreEqual(preview[0].PersonName, actual.PersonName);
            Assert.IsFalse(sim.DevelopResident(sim.Board.People.Last().Id, "can").Ok, "baskın sürerken pano değişmez");
        }

        [Test]
        public void RaidReturn_RescuesDownedResident_ButOneLeftLyingDiesWithoutAutomaticReplacement()
        {
            var sim = Ready();
            var squad = sim.PlanningSquad();
            string rescued = squad[0].PersonId, lost = squad[2].PersonId;
            int before = sim.Board.People.Count;
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            // Tesiste kurtarılan düşen tesisten çıkarılandır (kader 3), tahtada yatan (kader 1) ölür: kazanılan baskın
            FacilityKit.ResolveRaid(sim, true, 3, 0, 1);
            Assert.IsTrue(sim.Board.Person(rescued).Alive);
            Assert.Greater(sim.Board.Person(rescued).Down, 0);
            Assert.AreEqual("rest", sim.Board.Person(rescued).Job);
            Assert.IsFalse(sim.Board.Person(lost).Alive);
            Assert.AreEqual(0, sim.Board.Person(lost).Hp);
            Assert.AreEqual(before, sim.Board.People.Count, "Ölü kişi arşivde kalır; yeni yedek kendiliğinden üremez.");
            Assert.AreEqual(before - 1, sim.Shelter.Population);
            Assert.IsFalse(sim.Board.Equipment.Any(e => e.OwnerId == lost));
            Assert.IsFalse(sim.AssignResident(lost, "ana").Ok);
            Assert.IsTrue(sim.PrintShift().Ok, "Dönüşte yaralanma planın fişini engellemez.");
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(sim.Record);
            Assert.IsFalse(restored.Board.Person(lost).Alive);
            Assert.AreEqual(sim.Board.Person(rescued).Down, restored.Board.Person(rescued).Down);
            Assert.AreEqual(sim.Board.ReceiptText, restored.Board.ReceiptText);
        }

        /// <summary>
        /// Bütün kadro kaybı: oyun bitmez; kalan üretici eksik rol kitlerini başlangıç stoğundan yeniden yapar (kit kilidi: eksik kit
        /// <c>boardMissingKitCircuits</c> kadar devre ister) ve beş kişi yeniden baskına çıkabilir; kayıttan devam aynıdır.
        /// </summary>
        [Test]
        public void WholeSquadLoss_ProducerRebuildsMissingKitsAndFiveSurvivorsCanLaunchAgain_AfterReplay()
        {
            var sim = Ready();
            var lost = sim.PlanningSquad().Select(p => p.PersonId).ToArray();
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityKit.ResolveRaid(sim, false, 1, 1, 1);
            Assert.IsTrue(lost.All(id => !sim.Board.Person(id).Alive));
            Assert.AreEqual(5, sim.Shelter.Population);
            Assert.IsFalse(sim.Board.Equipment.Any(e => e.Kind.StartsWith("kit_")));
            Assert.IsNull(sim.S.Ending, "Topluluk yaşarken bir saha kaybı oyunu gizlice sona erdirmemeli.");
            Close(sim);

            foreach (string role in PlanningBoardData.FieldJobs)
            {
                foreach (var input in sim.BoardRecipes.Single(r => r.Id == "kit_" + role).Inputs)
                    Assert.GreaterOrEqual(sim.BoardMaterialFree(input.Kind), input.Quantity,
                        "Eksik kitin tarifi başlangıç stoğuyla karşılanmalı (kit kilidi).");
                ReserveRecipe(sim, "kit_" + role);
                int production = 0;
                while (sim.BoardKitMissing("kit_" + role))
                {
                    Assert.Less(production++, sim.B.boardKitTurns + 1);
                    Close(sim);
                }
                // Tek kip (tesis aşama 8, K19): açık emir varken eksik kit emrin dışında da üretilir ve emir ilerlemez; ayrılan girdisi
                // artık tarife uymayan emir iptal edilir (girdi serbest kalır)
                foreach (var o in sim.Board.Orders.ToList()) Assert.IsTrue(sim.CancelProduction(o.Id).Ok);
            }
            Assert.AreEqual(3, sim.Board.Equipment.Count(e => e.Kind.StartsWith("kit_")));
            var idle = sim.Board.People.Where(p => p.Alive && p.Job == "rest").Take(2).ToArray();
            var replacements = new[] { sim.Board.People.Single(p => p.Alive && p.Job == "craft"), idle[0], idle[1] };
            for (int i = 0; i < replacements.Length; i++)
            {
                string role = PlanningBoardData.FieldJobs[i];
                Assert.IsTrue(sim.AssignResident(replacements[i].Id, role).Ok);
                Assert.IsTrue(sim.EquipResident(sim.Board.Equipment.Single(e => e.Kind == "kit_" + role).Id, replacements[i].Id).Ok);
            }
            Assert.IsNull(sim.PlanningRaidCheck());
            Assert.IsNull(sim.LiberationRaidCheck("weu_1"));
            Assert.IsFalse(sim.PlanningSquad().Any(p => lost.Contains(p.PersonId)), "Kaybedilen kişiler geri dönmez; kalan kişiler yeni görevleri üstlenir.");

            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(sim.Record);
            Assert.IsNull(restored.PlanningRaidCheck());
            Assert.IsNull(restored.LiberationRaidCheck("weu_1"));
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
            Assert.AreEqual(sim.Shelter.Supplies, restored.Shelter.Supplies);
            CollectionAssert.AreEqual(sim.Board.Materials.Select(m => m.Kind + ":" + m.Quantity), restored.Board.Materials.Select(m => m.Kind + ":" + m.Quantity));
            CollectionAssert.AreEqual(sim.Board.Equipment.Select(e => e.Id + ":" + e.Kind + ":" + e.OwnerId), restored.Board.Equipment.Select(e => e.Id + ":" + e.Kind + ":" + e.OwnerId));
            CollectionAssert.AreEqual(sim.Board.People.Select(p => p.Id + ":" + p.Alive + ":" + p.Job), restored.Board.People.Select(p => p.Id + ":" + p.Alive + ":" + p.Job));
        }

        [Test]
        public void Loot_GrantsTypedMaterialsWithoutCreatingAnonymousPeople_AndLeavesTheBoardOpen()
        {
            var sim = Ready();
            int people = sim.Board.People.Count;
            int metal = sim.Board.Material("metal").Quantity;
            int circuits = sim.Board.Material("devre").Quantity;
            int cloth = sim.Board.Material("kumas").Quantity;
            int chemicals = sim.Board.Material("kimyasal").Quantity;
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityKit.ResolveRaid(sim, true);
            Assert.AreEqual(metal + sim.B.boardLootMetal, sim.Board.Material("metal").Quantity);
            Assert.AreEqual(circuits + sim.B.boardLootCircuits, sim.Board.Material("devre").Quantity);
            Assert.AreEqual(cloth + sim.B.boardLootCloth, sim.Board.Material("kumas").Quantity);
            Assert.AreEqual(chemicals + sim.B.boardLootChemicals, sim.Board.Material("kimyasal").Quantity);
            Assert.AreEqual(people, sim.Board.People.Count);
            Assert.AreEqual(people, sim.Shelter.Population);
            Assert.IsTrue(sim.QueueProduction("armor").Ok, "baskından sonra pano açık");
            Assert.IsFalse(sim.ResolveRaid(new RaidResult { Success = true }).Ok);
        }

        /// <summary>EMP hücresi yok: tarifi, eşyası ve adı yok, emri açılmaz; EMP kitinin atışı önizlemede de gerçekte de 1 hasar verir.</summary>
        [Test]
        public void EmpCell_IsGone()
        {
            var sim = Ready();
            Assert.IsFalse(sim.BoardRecipes.Any(r => r.Id == "emp_cell" || r.Output == "emp_cell"), "defterde tarifi yok");
            Assert.IsFalse(sim.Board.Equipment.Any(e => e.Kind == "emp_cell"), "depoda eşyası yok");
            Assert.AreEqual("emp_cell", PlanningBoardData.EquipmentName("emp_cell"), "adı yok");
            Assert.IsFalse(sim.QueueProduction("emp_cell").Ok, "emri açılmaz");
            Assert.AreEqual(0, sim.Board.Orders.Count);
            var person = sim.Board.People.Single(p => p.Job == "emp");
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            // Emrin gerçek tahtası (tek kip: tesisin giriş odası); oda düz zemine indirilir (kapı, menfez, kepenk yok)
            var board = sim.OpenRaidRoom();
            var emp = board.Units.Single(u => u.PersonId == person.Id);
            board.Units.RemoveAll(u => u.Id != emp.Id);
            board.Ev = null;
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) board.Cells[y, x] = new Baskin.Cell { T = "floor" };
            emp.X = 0; emp.Y = 0;
            var target = new Baskin.Unit { Id = 999, Type = "dron", Side = 'e', X = 2, Y = 0, Hp = 3, Max = 3 };
            board.Units.Add(target);
            var shot = Baskin.Preview(board, emp.Id, target.X, target.Y);
            Assert.AreEqual(1, shot.Fx.Single(f => f.K == "dmg" && f.Unit == target.Id).N, "önizleme: 1 hasar");
            Assert.AreEqual(3, target.Hp, "Önizleme kopyada çalışır.");
            Assert.IsTrue(Baskin.DoAct(board, emp.Id, target.X, target.Y));
            Assert.AreEqual(1, board.FxList.Single(f => f.K == "dmg" && f.Unit == target.Id).N, "ilk atış: 1 hasar");
            Assert.AreEqual(2, target.Hp);
            emp.Acted = false; emp.Moved = false;
            Assert.IsTrue(Baskin.DoAct(board, emp.Id, target.X, target.Y));
            Assert.AreEqual(1, board.FxList.Single(f => f.K == "dmg" && f.Unit == target.Id).N, "ikinci atış: yine 1 hasar");
            Assert.AreEqual(1, target.Hp);
        }

        /// <summary>
        /// Kurucu adları İngilizceye geçince (aşama 3, TASARIM §7.3) karıştırma aynı kalır: aynı tohumda i'inci eski adın yerinde
        /// i'inci yeni ad durur (eskiden Nermin, Orhan, Deniz, Suna, Selin, Cem, İpek, Zeynep).
        /// </summary>
        [Test]
        public void Founders_Seed79_KeepTheShuffleOrder()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            CollectionAssert.AreEqual(new[] { "Agnes", "Walter", "Quinn", "Nell", "Robin", "Victor", "Margot", "Iris" },
                sim.Board.People.Select(p => p.Name).ToArray());
        }
    }
}
