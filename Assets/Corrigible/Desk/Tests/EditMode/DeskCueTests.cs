using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Odanın tek işareti (ilk saatler planı, aşama 1): sıradaki işi bulan <see cref="DeskJobFinder"/> ve işaretin saati <see cref="CueClock"/>.
    /// Sahnedeki hâli <c>DeskCuePlayTests</c>'tedir.
    /// </summary>
    public sealed class DeskCueTests
    {
        static readonly CueClock.Timing T = new CueClock.Timing { StartS = 0.6f, FadeS = 0.5f, PulseHz = 0.5f, Low = 0.25f, NudgeS = 20, RepeatS = 20, LineS = 45 };

        static CueClock.Frame F(int spot, string topic, bool quiet = false, bool active = false, bool blocked = false) =>
            new CueClock.Frame { Spot = spot, Topic = topic, Quiet = quiet, Active = active, Blocked = blocked, Dt = 0.1f };

        /// <summary>Saati ilerletir; kımıldama, ilk kımıldama ve satır sayısını toplar.</summary>
        static (int nudges, int first, int lines) Run(CueClock c, CueClock.Frame f, float seconds)
        {
            int n = 0, first = 0, l = 0;
            for (int i = 0; i < Mathf.RoundToInt(seconds * 10); i++)
            {
                c.Step(f, T);
                if (c.Nudge) n++;
                if (c.FirstNudge) first++;
                if (c.Line) l++;
            }
            return (n, first, l);
        }

        static void Ok(ActResult r) => Assert.IsTrue(r.Ok, r.Msg);

        // ---------- Sıradaki iş ----------

        [Test]
        public void Find_FollowsTheShift_FromRaidToFiledSlip()
        {
            var sim = FacilityDeskKit.New();
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim), "yeni oyun: ekip hazır");
            FacilityDeskKit.StartFirst(sim);
            Assert.AreEqual(DeskJob.None, DeskJobFinder.Find(sim), "baskın sürerken işaret yok");
            FacilityDeskKit.WinRaid(sim);
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "baskından sonra vardiya kapanır");
            Ok(sim.PrintShift());
            Assert.AreEqual(DeskJob.Receipt, DeskJobFinder.Find(sim), "fiş daktiloda");
            Ok(sim.FileShift(sim.Board.ReceiptId));
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim), "yeni vardiya, sıradaki sektör");
        }

        [Test]
        public void Find_LostRaid_GoesToTheLever_ThenBackToTheSamePin()
        {
            var sim = FacilityDeskKit.New();
            string sector = FacilityDeskKit.StartFirst(sim);
            FacilityDeskKit.ResolveRaid(sim, false);
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim));
            Ok(sim.PrintShift());
            Ok(sim.FileShift(sim.Board.ReceiptId));
            Assert.AreEqual(sector, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Find_BlockingPlan_ComesFirst()
        {
            var sim = FacilityDeskKit.New();
            Ok(sim.QueueProduction("armor"));
            Assert.IsNotNull(sim.BoardPlanCheck());
            Assert.AreEqual(DeskJob.Order, DeskJobFinder.Find(sim));
            Ok(sim.CancelProduction(sim.Board.Orders.Last().Id));
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Find_PlanBrokenAfterPrinting_ComesBeforeTheSlip()
        {
            var sim = FacilityDeskKit.New();
            Ok(sim.PrintShift());
            Ok(sim.QueueProduction("armor"));
            Assert.IsFalse(sim.FileShift(sim.Board.ReceiptId).Ok, "bozuk planla fiş dosyalanmaz");
            Assert.AreEqual(DeskJob.Order, DeskJobFinder.Find(sim));
            Ok(sim.CancelProduction(sim.Board.Orders.Last().Id));
            Assert.AreEqual(DeskJob.Receipt, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Find_FullOrderInAFullDepot_IsNotShortOfMaterials()
        {
            var sim = FacilityDeskKit.New();
            Ok(sim.QueueProduction("armor"));
            foreach (var input in sim.BoardRecipes.First(r => r.Id == "armor").Inputs) Ok(sim.ReserveProductionMaterial(input.Kind, input.Quantity));
            Assert.IsNull(sim.BoardPlanCheck());
            sim.B.boardEquipmentCapacity = 0; // kurulum: depo dolu
            Assert.IsNotNull(sim.BoardPlanCheck());
            Assert.AreEqual(DeskJob.Plan, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Find_FeudInAFullSquad_IsAPlanProblem_AndTheShiftWhenNoTrioIsLeft()
        {
            var sim = Simulation.NewGame(79, new Balance());
            Assert.IsNotNull(sim.ShelterEvents);
            var squad = sim.PlanningSquad().Select(s => s.PersonId).ToList();
            sim.ShelterEvents.Feuds.Add(new ShelterFeud { A = squad[0], B = squad[1], Until = sim.S.Day + 2 });
            Assert.IsNotNull(sim.PlanningRaidCheck());
            Assert.AreEqual(DeskJob.Plan, DeskJobFinder.Find(sim), "kadro dolu: boş yer yok");
            foreach (var p in sim.Board.People.Where(p => !squad.Contains(p.Id))) { p.Job = "rest"; p.Down = 3; } // kurulum: öbürleri yatıyor
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "ayrı tutulanlardan başka üçlü yok");
        }

        [Test]
        public void Find_EmptySquadPlace_IsCrew_OnlyWhileSomeoneCanFillIt()
        {
            var sim = FacilityDeskKit.New();
            var member = sim.Board.People.First(p => p.Job == PlanningBoardData.FieldJobs[0]);
            Ok(sim.AssignResident(member.Id, "rest"));
            Assert.AreEqual(DeskJob.Crew, DeskJobFinder.Find(sim));
            foreach (var p in sim.Board.People.Skip(2)) p.Down = 3; // kurulum: iki sağlıklı kişi kalır
            Assert.AreNotEqual(DeskJob.Crew, DeskJobFinder.Find(sim), "dolduracak kimse yok");
        }

        [Test]
        public void Find_CompletedRegion_WaitsForTheReward_ThenAsksForAFront()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.CompleteRegion(sim);
            Assert.IsNotEmpty(sim.Facility.PendingReward, "bölgenin ödülü bekliyor");
            Assert.AreEqual(DeskJob.Reward, DeskJobFinder.Find(sim), "ödül kapıda");
            Assert.IsTrue(FacilityDeskKit.ChooseReward(sim));
            Assert.AreEqual(DeskJob.Watch, DeskJobFinder.Find(sim), "Gözetim boş: yeni bölgenin planı kapalı kalır");
            Assert.AreEqual(DeskJob.Front, DeskJobFinder.Find(sim, new[] { DeskJob.Watch }), "çağrısı yanıtsız kalan ders yerini cepheye bırakır");
            Ok(sim.SelectLiberationRegion(sim.LiberationFrontier.First()));
            Assert.AreNotEqual(DeskJob.Front, DeskJobFinder.Find(sim));
        }

        static void CloseShift(Simulation sim)
        {
            Ok(sim.PrintShift());
            Ok(sim.FileShift(sim.Board.ReceiptId));
        }

        static void WinDay(Simulation sim)
        {
            FacilityDeskKit.StartFirst(sim);
            FacilityDeskKit.WinRaid(sim);
        }

        static void OrderArmor(Simulation sim)
        {
            Ok(sim.QueueProduction("armor"));
            foreach (var i in sim.BoardRecipes.First(r => r.Id == "armor").Inputs) Ok(sim.ReserveProductionMaterial(i.Kind, i.Quantity));
        }

        [Test]
        public void Armor_IsMadeInTheSecondShift_AndPutOnInTheThird_ThenNeverAskedAgain()
        {
            var sim = FacilityDeskKit.New();
            Assert.IsNotNull(DeskJobFinder.BareRaider(sim), "üç kişiden biri zırhsız başlar");
            WinDay(sim);
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "ilk vardiyanın dersi baskındır");
            CloseShift(sim);
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim), "üretim baskının önüne geçmez");
            WinDay(sim);
            Assert.AreEqual(DeskJob.Armor, DeskJobFinder.Find(sim));
            Ok(sim.QueueProduction("armor"));
            Assert.AreEqual(DeskJob.Order, DeskJobFinder.Find(sim), "tarif kondu, malzeme bekliyor");
            Assert.AreEqual("metal", BoardCue.MissingMaterial(sim));
            Ok(sim.ReserveProductionMaterial("metal", 2));
            Assert.AreEqual("kumas", BoardCue.MissingMaterial(sim));
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            Assert.IsNull(BoardCue.MissingMaterial(sim));
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim));
            CloseShift(sim);
            var plate = DeskJobFinder.FreeArmor(sim);
            Assert.IsNotNull(plate, "zırh depoda");
            // Üçüncü vardiyada bölgenin son kanadı durur: zırh baskından önce giyilir
            Assert.AreEqual(DeskJob.Equip, DeskJobFinder.Find(sim));
            Ok(sim.EquipResident(plate.Id, DeskJobFinder.BareRaider(sim).Id));
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Armor_IsNotAsked_WhenItCannotBeMade_OrIsKnown()
        {
            Simulation Second() { var s = FacilityDeskKit.New(); WinDay(s); CloseShift(s); WinDay(s); Assert.AreEqual(DeskJob.Armor, DeskJobFinder.Find(s)); return s; }
            var sim = Second();
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim, new[] { DeskJob.Armor }), "yanıtsız kalan ders");
            foreach (var m in sim.Board.Materials) m.Quantity = 0; // kurulum: malzeme yok
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "malzeme yok");
            sim = Second();
            foreach (var p in sim.Board.People.Where(p => p.Job == "craft")) p.Job = "rest"; // kurulum: üretici yok
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "üretici yok");
            sim = Second();
            sim.B.boardEquipmentCapacity = 0; // kurulum: depo dolu
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "depo dolu");
            sim = Second();
            for (int i = 0; i < DeskJobFinder.KnownAfter; i++) { Ok(sim.QueueProduction("armor")); Ok(sim.CancelProduction(sim.Board.Orders.Last().Id)); }
            Assert.AreEqual(DeskJob.Shift, DeskJobFinder.Find(sim), "iki kez yapan biliyor");
        }

        [Test]
        public void Missing_MaterialThatIsNotInTheDepot_KeepsTheCueOnTheForm()
        {
            var sim = FacilityDeskKit.New();
            Ok(sim.QueueProduction("armor"));
            sim.Board.Material("kumas").Quantity = 0; // kurulum
            Assert.AreEqual(DeskJob.Order, DeskJobFinder.Find(sim));
            Assert.IsNull(BoardCue.MissingMaterial(sim));
        }

        [Test]
        public void Watch_BeforeTheNewFront_OpensItsPlanTheMomentItIsChosen()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.CompleteRegion(sim);
            Assert.IsTrue(FacilityDeskKit.ChooseReward(sim));
            Assert.AreEqual(DeskJob.Watch, DeskJobFinder.Find(sim));
            Ok(sim.AssignResident(sim.Board.People.First(p => p.Job == "rest").Id, "watch"));
            if (sim.S.Teams.Any(Simulation.TeamReady)) CloseShift(sim); // CompleteRegion vardiyayı kapattıysa baskın hakkı durur
            else
            {
                Assert.AreNotEqual(DeskJob.Front, DeskJobFinder.Find(sim), "önce vardiya kapanır");
                CloseShift(sim);
            }
            Assert.AreEqual(DeskJob.Front, DeskJobFinder.Find(sim));
            Ok(sim.SelectLiberationRegion(sim.LiberationFrontier.First()));
            Assert.IsNull(sim.FacilityIntelTarget, "planı seçildiği an açıldı");
            Assert.AreNotEqual(DeskJob.Watch, DeskJobFinder.Find(sim));
        }

        [Test]
        public void Watch_AsksAgain_WhenTheChosenRegionsPlanIsClosed_AndNeverInTheFirstRegion()
        {
            var sim = FacilityDeskKit.New();
            Assert.IsNull(sim.Board.People.FirstOrDefault(p => p.Job == "watch"));
            Assert.AreEqual(DeskJob.Raid, DeskJobFinder.Find(sim), "ilk bölgede Gözetim sorulmaz");
            FacilityDeskKit.CompleteRegion(sim);
            Assert.IsTrue(FacilityDeskKit.ChooseReward(sim));
            Ok(sim.SelectLiberationRegion(sim.LiberationFrontier.First()));
            Assert.IsNotNull(sim.FacilityIntelTarget);
            Assert.AreEqual(DeskJob.Watch, DeskJobFinder.Find(sim, new[] { DeskJob.Equip }));
        }

        [Test]
        public void Develop_AsksOnlyForTheNewcomer_WhileASlotIsFree()
        {
            var sim = FacilityDeskKit.New();
            Assert.AreEqual(-1, DeskJobFinder.FreeTrack(sim), "kurucular için sorulmaz");
            for (int guard = 0; sim.Admission.Group.Count == 0 && guard < 10; guard++) CloseShift(sim);
            string id = sim.Admission.Group[0].Resident.Id;
            Ok(sim.ChooseCandidate(id));
            Assert.GreaterOrEqual(DeskJobFinder.FreeTrack(sim), 0);
            foreach (var other in new[] { DeskJob.Equip, DeskJob.Watch, DeskJob.Armor }) Assert.IsTrue(DeskJobFinder.Lesson(other));
            Assert.IsFalse(DeskJobFinder.Lesson(DeskJob.Raid) || DeskJobFinder.Lesson(DeskJob.Shift) || DeskJobFinder.Lesson(DeskJob.Reward));
            WinDay(sim);
            Assert.AreEqual(DeskJob.Develop, DeskJobFinder.Find(sim, new[] { DeskJob.Equip, DeskJob.Watch, DeskJob.Armor }));
            Ok(sim.DevelopResident(id, "har"));
            Assert.AreEqual(-1, DeskJobFinder.FreeTrack(sim), "yeni gelen yuvada");
        }

        [Test]
        public void News_FirstTrace_ShowsThePerson_Once_AndNeverAGauge()
        {
            var sim = FacilityDeskKit.New();
            var news = new DeskNews();
            news.Observe(sim);
            sim.S.Alarm = sim.B.liberationAlarmThreshold / 2;
            var person = sim.Board.People.Last();
            sim.Admission.File(person.Id).ClueCount = 1; // kurulum: ilk iz
            Assert.AreEqual(person, DeskJobFinder.Traced(sim));
            news.Observe(sim);
            Assert.AreEqual(CueSpot.None, news.Spot(SiginakPose.Desk), "göstergelerin haberi örtülerinin inişidir");
            Assert.AreEqual(CueSpot.TracedPerson, news.Spot(SiginakPose.Shelf));
            news.Seen(CueSpot.TracedPerson);
            sim.Admission.File(sim.Board.People.First().Id).ClueCount = 1; // kurulum: ikinci kişi
            news.Observe(sim);
            Assert.AreEqual(CueSpot.None, news.Spot(SiginakPose.Shelf), "yalnız ilk iz");
            var loaded = new DeskNews();
            loaded.Observe(sim);
            loaded.Observe(sim);
            Assert.AreEqual(CueSpot.None, loaded.Spot(SiginakPose.Shelf), "yüklenen oyunda olmuş sayılır");
        }

        [Test]
        public void Find_NeverChangesTheGame()
        {
            var sim = FacilityDeskKit.New();
            var before = (sim.Record.commands.Count, sim.S.Rng.State);
            foreach (DeskJob job in System.Enum.GetValues(typeof(DeskJob))) DeskJobFinder.Known(sim, job);
            DeskJobFinder.Find(sim);
            Assert.AreEqual(before, (sim.Record.commands.Count, sim.S.Rng.State));
            Assert.AreEqual(DeskJob.None, DeskJobFinder.Find(null));
        }

        [Test]
        public void Known_AfterTwoTimes_ButBoardJobsNever()
        {
            var sim = FacilityDeskKit.New();
            for (int shift = 0; shift < 2; shift++)
            {
                Assert.IsFalse(DeskJobFinder.Known(sim, DeskJob.Raid), "vardiya " + shift);
                Assert.IsFalse(DeskJobFinder.Known(sim, DeskJob.Shift), "vardiya " + shift);
                FacilityDeskKit.StartFirst(sim);
                FacilityDeskKit.WinRaid(sim);
                Ok(sim.PrintShift());
                Ok(sim.FileShift(sim.Board.ReceiptId));
            }
            Assert.IsTrue(DeskJobFinder.Known(sim, DeskJob.Raid));
            Assert.IsTrue(DeskJobFinder.Known(sim, DeskJob.Shift));
            Assert.IsFalse(DeskJobFinder.Known(sim, DeskJob.Order));
            Assert.IsFalse(DeskJobFinder.Known(sim, DeskJob.Crew));
            Assert.IsFalse(DeskJobFinder.KnowsPapers(sim) || DeskJobFinder.KnowsApplicants(sim));
        }

        [Test]
        public void Spot_EveryJobIsVisibleFromTheDesk()
        {
            foreach (DeskJob job in System.Enum.GetValues(typeof(DeskJob)))
                foreach (bool cover in new[] { false, true })
                    Assert.AreEqual(job == DeskJob.None, DeskJobFinder.Spot(job, SiginakPose.Desk, cover, CueSpot.Region) == CueSpot.None, job.ToString());
            Assert.AreEqual(CueSpot.Lever, DeskJobFinder.Spot(DeskJob.Shift, SiginakPose.Desk, true, CueSpot.None));
            Assert.AreEqual(CueSpot.DeskKey, DeskJobFinder.Spot(DeskJob.Shift, SiginakPose.Map, false, CueSpot.None), "haritadan şalter görünmez");
            Assert.AreEqual(CueSpot.BackPlate, DeskJobFinder.Spot(DeskJob.Raid, SiginakPose.Shelf, false, CueSpot.Region));
            Assert.AreEqual(CueSpot.ArmorSlot, DeskJobFinder.Spot(DeskJob.Armor, SiginakPose.Shelf, false, CueSpot.None));
            Assert.AreEqual(CueSpot.None, DeskJobFinder.Spot(DeskJob.Event, SiginakPose.Map, false, CueSpot.None), "KAPI tuşunun lambası zaten yanıyor");
            // Sayılar sahnede saklı (SiginakCue.anchors): eskisi kaymamalı
            Assert.AreEqual((13, 14, 25, 28), ((int)CueSpot.BackPlate, (int)CueSpot.DoorKey, (int)CueSpot.DevelopSlot, (int)CueSpot.TracedPerson));
        }

        /// <summary>Teleks şeridi tek satırdır (886 px, 19 px daktilo); uzun satırın sonu üç noktaya düşer.</summary>
        static void FitsTheStrip(string tr, string en)
        {
            Assert.LessOrEqual(tr.Length, 52, "şeride sığmaz: " + tr);
            Assert.LessOrEqual(en.Length, 56, "şeride sığmaz: " + en);
        }

        [Test]
        public void DoorLines_AreTranslated_AndFitTheStrip()
        {
            var before = DeskLoc.Instance.Lang;
            try
            {
                foreach (var (send, paper) in new[] { (true, true), (false, true), (false, false) })
                {
                    DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                    string tr = DeskJobFinder.DoorLine(send, paper);
                    DeskLoc.Instance.SetLanguage(DeskLang.En);
                    string en = DeskJobFinder.DoorLine(send, paper);
                    Assert.AreNotEqual(tr, en, "çevrilmemiş: " + tr);
                    FitsTheStrip(tr, en);
                }
            }
            finally { DeskLoc.Instance.SetLanguage(before); }
        }

        [Test]
        public void FreeArmor_IsTheNewestPlate_DrawnOnTopOfTheStack()
        {
            var sim = FacilityDeskKit.New();
            for (int i = 0; i < 5; i++) sim.Board.Equipment.Add(new BoardEquipment { Id = "plaka" + i, Kind = "armor", Charges = 1 }); // kurulum
            Assert.AreEqual("plaka4", DeskJobFinder.FreeArmor(sim).Id);
        }

        [Test]
        public void Lines_AreTranslatedAndNeverTellWhereToClick()
        {
            var before = DeskLoc.Instance.Lang;
            try
            {
                foreach (DeskJob job in System.Enum.GetValues(typeof(DeskJob)))
                {
                    if (job == DeskJob.None) { Assert.IsNull(DeskJobFinder.Line(job)); continue; }
                    DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                    string tr = DeskJobFinder.Line(job);
                    DeskLoc.Instance.SetLanguage(DeskLang.En);
                    string en = DeskJobFinder.Line(job);
                    Assert.IsNotEmpty(tr);
                    Assert.AreNotEqual(tr, en, "çevrilmemiş: " + tr);
                    FitsTheStrip(tr, en);
                    StringAssert.DoesNotContain("tıkla", tr.ToLowerInvariant());
                    StringAssert.DoesNotContain("click", en.ToLowerInvariant());
                }
            }
            finally { DeskLoc.Instance.SetLanguage(before); }
        }

        // ---------- Saat ----------

        [Test]
        public void Clock_LightAtOnce_NudgeAt20_LineOnceAt45()
        {
            var c = new CueClock();
            Run(c, F(1, "0:Raid"), 0.4f);
            Assert.IsFalse(c.Lit, "işaret " + T.StartS + " sn'de yanar");
            Run(c, F(1, "0:Raid"), 1);
            Assert.IsTrue(c.Lit);
            Assert.Greater(c.Level, 0);
            Assert.AreEqual((0, 0, 0), Run(c, F(1, "0:Raid"), 18));
            Assert.AreEqual((1, 1, 0), Run(c, F(1, "0:Raid"), 2));
            Assert.AreEqual((1, 0, 0), Run(c, F(1, "0:Raid"), 20), "20 sn'de bir yineler, ses yalnız ilkinde");
            Assert.AreEqual(1, Run(c, F(1, "0:Raid"), 60).lines, "satır bir kez");
        }

        [Test]
        public void Clock_InputRestartsTheIdleButKeepsTheLight()
        {
            var c = new CueClock();
            Run(c, F(1, "0:Raid"), 15);
            c.Step(F(1, "0:Raid", active: true), T);
            Assert.IsTrue(c.Lit);
            Assert.AreEqual(0, c.Idle);
            Assert.AreEqual((0, 0, 0), Run(c, F(1, "0:Raid"), 19));
            Assert.AreEqual((1, 1, 0), Run(c, F(1, "0:Raid"), 2));
        }

        [Test]
        public void Clock_KnownJob_LightsOnlyAfterALongIdle_AndSaysNothing()
        {
            var c = new CueClock();
            Run(c, F(1, "5:Raid", quiet: true), 19.5f);
            Assert.IsFalse(c.Lit);
            Assert.AreEqual(0, c.Level);
            var r = Run(c, F(1, "5:Raid", quiet: true), 60);
            Assert.IsTrue(c.Lit);
            Assert.AreEqual(1, r.first);
            Assert.AreEqual(0, r.lines);
        }

        /// <summary>Bir kez görülen işaret (baskın) uzun durunca yanar; bilinen işin tersine satırı yine söylenir.</summary>
        [Test]
        public void Clock_SeenCue_LightsOnlyAfterALongIdle_ButStillSpeaks()
        {
            var c = new CueClock();
            var seen = F(1, "5:Raid"); seen.Seen = true;
            Run(c, F(1, "5:Raid"), 3); Assert.IsTrue(c.Lit);
            Run(c, seen, 1); Assert.IsFalse(c.Lit, "görülünce söner"); Assert.AreEqual(0, c.Level);
            var r = Run(c, seen, 50);
            Assert.IsTrue(c.Lit); Assert.AreEqual((1, 1), (r.first, r.lines));
        }

        [Test]
        public void Clock_NoVisibleObject_SaysTheLineAt20()
        {
            var c = new CueClock();
            Assert.AreEqual((0, 0, 0), Run(c, F(0, "0:Raid", quiet: true), 19));
            Assert.AreEqual((0, 0, 1), Run(c, F(0, "0:Raid", quiet: true), 40));
            Assert.IsFalse(c.Lit);
        }

        [Test]
        public void Clock_BlockedOrNewObject_StartsOver_SaidLineStaysSaid()
        {
            var c = new CueClock();
            Assert.AreEqual(1, Run(c, F(1, "0:Raid"), 50).lines);
            c.Step(F(1, "0:Raid", blocked: true), T);
            Assert.IsFalse(c.Lit);
            Assert.AreEqual(0, c.Level);
            Assert.AreEqual(0, Run(c, F(2, "0:Raid"), 50).lines, "aynı iş, başka bakış: satır yinelenmez");
            Assert.AreEqual(1, Run(c, F(2, "1:Raid"), 50).lines, "yeni vardiya");
            c.Reset();
            Assert.AreEqual(1, Run(c, F(2, "1:Raid"), 50).lines, "yeni oyun");
        }

        [Test]
        public void Tokens_MatchTheJson()
        {
            var json = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText("Assets/Corrigible/Desk/Data/Siginak/tokens_siginak.json"));
            var theme = SiginakTheme.Active;
            foreach (var p in ((Newtonsoft.Json.Linq.JObject)json["deskCue"]).Descendants().OfType<Newtonsoft.Json.Linq.JProperty>().Where(p => p.Name != "_" && !p.Value.HasValues))
                if (p.Name.EndsWith("olor"))
                {
                    Assert.IsTrue(ColorUtility.TryParseHtmlString((string)p.Value, out var want));
                    Assert.AreEqual(want, theme.ColorOf(p.Path));
                }
                else Assert.AreEqual((float)p.Value, theme.NumberOf(p.Path, float.NaN), 1e-5f, p.Path);
        }

        // ---------- İlk vardiyalar (aşama 5) ----------

        /// <summary>Sakin tohumlu yeni harekâtı oyunun dengesiyle, hep işareti izleyerek oynar: her işin ilk çıktığı gün.</summary>
        static System.Collections.Generic.Dictionary<string, int> FirstDays(uint seed, int days)
        {
            var b = UnityEditor.AssetDatabase.LoadAssetAtPath<Corrigible.Game.BalanceConfig>("Assets/Corrigible/Settings/BalanceConfig.asset").CreateRuntimeCopy();
            b.liberationMapGen = 0; // tohum başına ~130 ms; olayları ve adayları etkilemez
            var sim = Simulation.NewGame(seed, b);
            var first = new System.Collections.Generic.Dictionary<string, int>();
            void See(string what) { if (!first.ContainsKey(what)) first[what] = sim.S.Day; }
            for (int step = 0; sim.S.Day < days && sim.S.Ending == null; step++)
            {
                Assert.Less(step, days * 20, "tohum " + seed + " tıkandı, gün " + sim.S.Day + ": " + DeskJobFinder.Find(sim));
                if (sim.Admission.Group.Count > 0 && !sim.Board.Printed && sim.PendingShelterEvent == null)
                {
                    See("Aday");
                    string id = sim.Admission.Group[0].Resident.Id;
                    if (sim.Board.People.Count(p => p.Alive) >= sim.B.boardResidentCapacity || !sim.ChooseCandidate(id).Ok) Ok(sim.PassCandidates());
                    continue;
                }
                var job = DeskJobFinder.Find(sim);
                See(job.ToString());
                switch (job)
                {
                    case DeskJob.Event: Ok(sim.DecideShelterEvent(sim.ShelterEventOptions().First(o => sim.ShelterEventDecisionCheck(o.Id) == null).Id)); break;
                    case DeskJob.Reward: Ok(sim.ChooseServerReward(sim.Facility.PendingReward, FacilityGear.ChoiceRecipe)); break;
                    case DeskJob.Raid: Ok(sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id)); FacilityDeskKit.WinRaid(sim); break;
                    case DeskJob.Front: Ok(sim.SelectLiberationRegion(sim.LiberationFrontier.First())); break;
                    case DeskJob.Equip: Ok(sim.EquipResident(DeskJobFinder.FreeArmor(sim).Id, DeskJobFinder.BareRaider(sim).Id)); break;
                    case DeskJob.Armor: Ok(sim.QueueProduction("armor")); break;
                    case DeskJob.Order:
                        string kind = BoardCue.MissingMaterial(sim);
                        Ok(sim.ReserveProductionMaterial(kind, sim.BoardRecipes.First(r => r.Id == sim.Board.Orders[0].RecipeId).Inputs.First(i => i.Kind == kind).Quantity));
                        break;
                    case DeskJob.Watch: Ok(sim.AssignResident(sim.Board.People.First(p => p.Job == "rest" && sim.AssignResidentCheck(p.Id, "watch") == null).Id, "watch")); break;
                    case DeskJob.Develop:
                        string track = PlanningBoardData.DevelopTracks[DeskJobFinder.FreeTrack(sim)];
                        Ok(sim.DevelopResident(sim.Board.People.First(p => p.Job == "rest" && !sim.Admission.File(p.Id).Founder && sim.DevelopResidentCheck(p.Id, track) == null).Id, track));
                        break;
                    case DeskJob.Crew:
                        string free = PlanningBoardData.FieldJobs.First(j => !sim.Board.People.Any(p => p.Alive && p.Job == j));
                        Ok(sim.AssignResident(sim.Board.People.First(p => p.Job == "rest" && sim.AssignResidentCheck(p.Id, free) == null).Id, free));
                        break;
                    case DeskJob.Shift: Ok(sim.PrintShift()); break;
                    case DeskJob.Receipt: Ok(sim.FileShift(sim.Board.ReceiptId)); break;
                    default: Assert.Fail("tohum " + seed + ", gün " + sim.S.Day + ": beklenmeyen iş " + job + " (" + sim.BoardPlanCheck() + ")"); break;
                }
            }
            return first;
        }

        /// <summary>
        /// Planın takvimi (Docs/ILK-SAATLER-PLANI.md, "Vardiya vardiya"): işareti izleyip kazanan oyuncu zırhı V.002'de, ödülü ve Gözetim'i V.003'te, yeni bölgeyi
        /// V.004'te, adayları V.005'te, ilk sığınak olayını V.006'da görür. Kapı iki yeniliği aynı vardiyada getirmez.
        /// </summary>
        [Test]
        public void NewCampaign_FollowingTheCue_MeetsThePlansCalendar()
        {
            foreach (uint seed in CalmSeeds.Pool.Where((_, i) => i % 16 == 0))
            {
                var first = FirstDays(seed, 8);
                foreach (var (what, shift) in new[] { ("Raid", 1), ("Armor", 2), ("Equip", 3), ("Reward", 3), ("Watch", 3), ("Front", 4), ("Aday", 5), ("Event", 6) })
                {
                    Assert.IsTrue(first.TryGetValue(what, out int day), "tohum " + seed + ": " + what + " sekiz vardiyada hiç çıkmadı");
                    Assert.AreEqual(shift, day + 1, "tohum " + seed + ": " + what + " vardiyası");
                }
            }
        }
    }
}
