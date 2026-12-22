using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Öğretici baskın (21 Aralık 2026; Docs/OGRETICI-TASARIMI.md §4, Ö-K1 ve Ö-K5; <see cref="TutorialRoom"/>): rehberli harekâtın ilk
    /// baskını sabit öğretici odada, rehbersizinki kanadın üretilmiş odasında. Oda, makineler ve niyetler her harekâtta aynı; senaryo her
    /// kurucu kadrosunda kazanır ve tohum 79'da imzası kilitli. Dönüşte teyp, kalıcı izler ve önlem sayımı atlanır, ödül ve sektör olağan.
    /// Kayıttan aynı tahta kurulur; rehberli kaydın tesis izi oda sürümünü taşır.
    /// </summary>
    public sealed class TutorialRoomTests
    {
        static Balance Bal(bool guided) => new Balance
        {
            shelterEventsEnabled = false, planningBoardEnabled = true, guidedCampaign = guided ? 1 : 0,
            liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
        };

        static Simulation Ordered(uint seed, bool guided = true)
        {
            var sim = Simulation.NewGame(seed, Bal(guided));
            var r = sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.IsTrue(r.Ok, r.Msg);
            return sim;
        }

        static void PlayScript(Baskin.BState B)
        {
            foreach (var step in TutorialRoom.Script) Assert.IsTrue(TutorialRoom.Apply(B, step), "senaryo adımı: " + step);
        }

        static Baskin.Unit Of(Baskin.BState B, int slot) => B.Units.Single(u => u.Side == 'p' && u.Slot == slot && Baskin.IsSpecialist(u));

        [Test]
        public void Room_IsTheDrawnRoom_NoShutterVentCrateDeviceOrRule()
        {
            var sim = Ordered(79);
            var room = TutorialRoom.Room(sim.S.Raid.Params);
            CollectionAssert.AreEqual(TutorialRoom.Rows, room.Rows.ToArray(), "döküm çizimin aynısı (serpiştirme yok)");
            Assert.AreEqual("weu_1.3", room.Id, "kimlik kanadın saldırı odası");
            Assert.AreEqual(FacilityMaps.AttackIndex, room.Index);
            Assert.IsNull(room.Shutter, "kepenk yok");
            Assert.IsEmpty(room.Vents, "menfez yok");
            Assert.IsNull(room.BigCrate, "büyük sandık yok");
            Assert.IsNull(room.Device, "donanım yok");
            Assert.IsNull(room.Event, "oda kuralı yok");
            Assert.AreEqual(TutorialRoom.NameKey, room.NameKey);
            CollectionAssert.AreEqual(new[] { new Baskin.Pt(3, 0), new Baskin.Pt(4, 0) }, room.West.ToArray(), "kapı D8, E8");
            Assert.AreEqual(Loc.T("EĞİTİM ODASI"), room.Name);
        }

        [Test]
        public void GuidedFirstRaid_OpensTheTutorialRoom_WithFixedMachinesAndIntents()
        {
            var sim = Ordered(79);
            var p = sim.S.Raid.Params;
            Assert.IsTrue(p.Tutorial, "rehberli harekâtın ilk baskını");
            Assert.IsNull(p.Signature, "imza makinesi yok");
            Assert.IsNull(p.Event, "oda kuralı yok");
            Assert.IsEmpty(p.Traits, "bölge özelliği yok");
            Assert.AreEqual(1, p.Tier);
            CollectionAssert.AreEqual(new[] { "weu_1.3" }, p.Rooms, "rapor kanadın odasıyla dosyalanır");
            var B = sim.OpenRaidRoom();
            Assert.AreEqual("weu_1.3", B.Room.Id);
            var machines = B.Units.Where(u => u.Side == 'e').OrderBy(u => u.Type).Select(u => u.Type + "@" + u.X + "," + u.Y).ToArray();
            CollectionAssert.AreEqual(new[] { "bakim@6,1", "dron@1,2" }, machines, "yalnız iki makine, sabit karelerde (kayıt 28, oda sürüm 2: robot G7)");
            Assert.AreEqual(new Baskin.Pt(3, 0), new Baskin.Pt(Of(B, 0).X, Of(B, 0).Y), "1. cep (Levye) D8");
            Assert.AreEqual(new Baskin.Pt(4, 0), new Baskin.Pt(Of(B, 1).X, Of(B, 1).Y), "2. cep (EMP) E8");
            Assert.AreEqual(new Baskin.Pt(2, 0), new Baskin.Pt(Of(B, 2).X, Of(B, 2).Y), "3. cep (Kanca) C8");
            var intents = Baskin.Intents(B).Select(i => i.Kind + "->" + i.TargetX + "," + i.TargetY).OrderBy(s => s).ToArray();
            CollectionAssert.AreEqual(new[] { "melee->7,1", "shoot->1,5" }, intents, "robot H7'deki, dron B3'teki istasyonu hedefler (oda sürüm 2)");
            Assert.AreEqual(3, Baskin.Stations(B).Count, "üç telsiz istasyonu");
            Assert.AreEqual("player|t1|c0|rs1219991364|bakim61:2,dron12:2,saha30:2,saha40:4,saha20:4|civ71:3,node34:4,civ15:3,civ67:3|p0.1|Rweu_1.3",
                Baskin.Signature(B), "açılış imzası (tohum 79)");
        }

        [Test]
        public void Script_WinsWithEveryFoundingCrew_AndTheSeed79SignatureIsLocked()
        {
            var signatures = new HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var B = Ordered(seed).OpenRaidRoom();
                PlayScript(B);
                Assert.AreEqual("won", B.Phase, "tohum " + seed);
                var res = Baskin.Result(B);
                Assert.AreEqual(0, res.Down, "tohum " + seed + ": kimse düşmez");
                Assert.AreEqual(3, res.CiviliansLeft, "tohum " + seed + ": istasyonlar sağlam");
                Assert.AreEqual(3, res.Turns, "tohum " + seed + ": üç tur");
                signatures.Add(Baskin.Signature(B));
            }
            Assert.Greater(signatures.Count, 1, "kadronun değerleri panodaki kişilerinki (harekâta göre değişir)");
            var won = Ordered(79).OpenRaidRoom();
            PlayScript(won);
            Assert.AreEqual("won|t3|c0|rs1219991364|k3|bakim31:0x,dron12:0x,saha30:2o,saha40:4o,saha30:4o|civ71:3,civ15:3,civ67:3|p0.1|Rweu_1.3",
                Baskin.Signature(won), "kazanılan senaryonun imzası (tohum 79)");
        }

        [Test]
        public void Script_FirstTurn_PushesTheDroneIntoTheWall_HooksAndFinishesTheRobot()
        {
            var B = Ordered(79).OpenRaidRoom();
            var drone = B.Units.Single(u => u.Type == "dron");
            var robot = B.Units.Single(u => u.Type == "bakim");
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[0]));
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[1]));
            Assert.IsTrue(drone.Dead, "sabotaj ve duvara çarpma dronu düşürür");
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[2]));
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[3]));
            Assert.AreEqual(new Baskin.Pt(3, 1), new Baskin.Pt(robot.X, robot.Y), "kanca robotu kullananın (C7) yanına, D7'ye kadar çeker (kayıt 28)");
            Assert.AreEqual(1, robot.Hp, "kanca 1 hasar");
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[4]));
            Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[5]));
            Assert.IsTrue(robot.Dead, "EMP robotu bitirir");
            Assert.IsFalse(B.Units.Any(u => u.Side == 'p' && u.Hp < u.Max), "ekipten kimse hasar almaz");
            Assert.IsTrue(TutorialRoom.Script[6].IsEnd);
            // Senaryo dışı hamle reddedilir, durum değişmez (rehberin kilidi aynı adımları sorar)
            string before = Baskin.Signature(B);
            Assert.IsFalse(TutorialRoom.Apply(B, new TutorialRoom.Step { Kind = TutorialRoom.Step.Walk, Slot = 0, X = 7, Y = 7 }), "menzil dışı");
            Assert.AreEqual(before, Baskin.Signature(B));
        }

        [Test]
        public void Progress_ReadsTheNextScriptStepFromTheBoard()
        {
            var B = Ordered(79).OpenRaidRoom();
            Assert.AreEqual(0, TutorialRoom.Progress(B), "açılış");
            for (int i = 0; i < TutorialRoom.Script.Count; i++)
            {
                Assert.IsTrue(TutorialRoom.Apply(B, TutorialRoom.Script[i]), "adım " + i);
                Assert.AreEqual(i + 1, TutorialRoom.Progress(B), "adım " + i + " oynandı");
            }
            Assert.AreEqual("won", B.Phase);
            Assert.AreEqual(0, TutorialRoom.Progress(Ordered(79).OpenRaidRoom()), "devamda oda baştan açılır");
            Assert.AreEqual(0, TutorialRoom.Progress(null));
        }

        [Test]
        public void TutorialReturn_SkipsTapeMarksAndTally_KeepsRewardCaptureAndCrew()
        {
            var sim = Ordered(79);
            double fon = sim.S.Fon;
            var tally = sim.Facility.Tally.ToList();
            var B = sim.OpenRaidRoom();
            PlayScript(B);
            var filed = sim.AdvanceRaidRoom(sim.RaidRoomReport(B));
            Assert.IsTrue(filed.Ok, filed.Msg);
            Assert.IsFalse(sim.FacilityKnown("weu_1.3"), "teyp: ekip kanadın odasını görmedi");
            var res = sim.ResolveRaid(sim.FacilityRaidResult());
            Assert.IsTrue(res.Ok, res.Msg);
            Assert.IsTrue(sim.FacilityKnown("weu_1.3"), "alınan kanadın planı evraktan (kuşatmada savunma o odada)");
            Assert.IsTrue(sim.FacilityKnown("weu_2.3"), "sıradaki kanadın planı evraktan (olağan)");
            Assert.IsTrue(sim.S.RaidLog.Last().Success, "kazanılan baskın");
            Assert.IsTrue(sim.S.Liberation.Regions.SelectMany(r => r.Sectors).Single(s => s.Id == "weu_1").Captured, "sektör alınır");
            Assert.Greater(sim.S.Fon, fon - sim.B.liberationRaidCost, "ikmal ödülü");
            Assert.IsFalse(sim.Facility.Marks.Any(m => m.Room == "weu_1.3"), "kanada iz düşmez");
            CollectionAssert.AreEqual(tally, sim.Facility.Tally, "YZ senaryonun hamlelerini saymaz");
            Assert.AreEqual(3, sim.Board.People.Count(p => p.Alive && PlanningBoardData.FieldJobs.Contains(p.Job)), "kadro döner");
            Assert.IsNull(sim.S.Raid, "baskın kapandı");
        }

        [Test]
        public void NextIsTutorial_BeforeTheOrder_KeepsTheWatchOffTheRealRoom()
        {
            var guided = Simulation.NewGame(79, Bal(true));
            var first = guided.NextLiberationSector(guided.S.Liberation.CurrentRegion);
            Assert.IsTrue(guided.NextRaidIsTutorial(first), "emirden önce: sıradaki emir eğitim odasında");
            // İnceleme (21 Aralık 2026): yalnız cephenin sıradaki kanadı; başka bölgenin ilk kanadı ve cephenin ikinci kanadı değil
            var elsewhere = guided.S.Liberation.Regions.Where(r => r.Id != guided.S.Liberation.CurrentRegion).Select(r => guided.NextLiberationSector(r.Id)).First(x => x != null && x.MissionKind == "loot");
            Assert.IsFalse(guided.NextRaidIsTutorial(elsewhere), "başka bölgenin ilk kanadı: " + elsewhere.Id);
            var second = guided.LiberationRegion(first.Region).Sectors.FirstOrDefault(x => x != first);
            if (second != null) Assert.IsFalse(guided.NextRaidIsTutorial(second), "cephenin ikinci kanadı");
            Assert.IsNull(guided.FacilityIntelTarget, "dinleme eğitim odasında alınacak kanadın gerçek odasına puan harcamaz");
            var unguided = Simulation.NewGame(79, Bal(false));
            Assert.IsFalse(unguided.NextRaidIsTutorial(unguided.NextLiberationSector(unguided.S.Liberation.CurrentRegion)));
            Assert.AreEqual("weu_1.3", unguided.FacilityIntelTarget?.Id, "rehbersiz harekâtta dinleme değişmez");
            Assert.IsTrue(guided.StartLiberationRaid(first.Id).Ok);
            Assert.IsTrue(guided.S.Raid.Params.Tutorial, "sorgu emrin kararıyla aynı");
            Assert.IsFalse(guided.NextRaidIsTutorial(first), "emir verildi: sıradaki emir olağan");
            Assert.IsFalse(TutorialRoom.NextIsTutorial(guided.B, 0, new LiberationSectorState { Id = "weu_3", MissionKind = "server" }), "sunucu görevi olağan");
            Assert.IsFalse(TutorialRoom.NextIsTutorial(guided.B, 0, first, defense: true), "savunma olağan");
        }

        [Test]
        public void OnlyTheFirstRaidOfAGuidedCampaign_UsesTheTutorialRoom()
        {
            var unguided = Ordered(79, guided: false);
            Assert.IsFalse(unguided.S.Raid.Params.Tutorial, "rehbersiz harekât (Ö-K5): ilk baskın rastgele oda");
            Assert.IsNotNull(unguided.OpenRaidRoom().Room.Shutter, "üretilmiş odada kepenk var");
            var sim = Ordered(79);
            var B = sim.OpenRaidRoom();
            PlayScript(B);
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(B)).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsFalse(TutorialRoom.Applies(sim.B, sim.S.Raids + 1, sim.S.Liberation.Regions.SelectMany(r => r.Sectors).First(s => !s.Captured), false),
                "ikinci baskın olağan");
            var sector = new LiberationSectorState { Id = "weu_1", MissionKind = "loot", Attempts = 1 };
            Assert.IsTrue(TutorialRoom.Applies(sim.B, 1, sector, false));
            Assert.IsFalse(TutorialRoom.Applies(sim.B, 1, sector, true), "savunma olağan");
            Assert.IsFalse(TutorialRoom.Applies(sim.B, 2, new LiberationSectorState { Id = "weu_1", MissionKind = "loot", Attempts = 2 }, false), "yeniden deneme olağan");
            Assert.IsFalse(TutorialRoom.Applies(sim.B, 1, new LiberationSectorState { Id = "weu_3", MissionKind = "server", Attempts = 1 }, false), "sunucu görevi olağan");
        }

        [Test]
        public void Replay_RebuildsTheSameTutorialBoard_AndTheSameReturn()
        {
            var sim = Ordered(79);
            sim.Record.day = sim.S.Day;
            var mid = Replay.Restore(sim.Record);
            Assert.AreEqual(0, mid.ReplayFailures);
            Assert.IsTrue(mid.S.Raid.Params.Tutorial, "işaret kayıttan yeniden türetilir");
            Assert.AreEqual(Baskin.Signature(sim.OpenRaidRoom()), Baskin.Signature(mid.OpenRaidRoom()), "devamda aynı tahta");
            var B = sim.OpenRaidRoom();
            PlayScript(B);
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(B)).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            sim.Record.day = sim.S.Day;
            var r = Replay.Restore(sim.Record);
            Assert.AreEqual(0, r.ReplayFailures);
            Assert.AreEqual(sim.S.Rng.State, r.S.Rng.State);
            Assert.AreEqual(sim.S.Fon, r.S.Fon);
            CollectionAssert.AreEqual(sim.Facility.Known, r.Facility.Known);
            CollectionAssert.AreEqual(sim.Facility.Tally, r.Facility.Tally);
            Assert.AreEqual(sim.Facility.Marks.Count, r.Facility.Marks.Count);
            Assert.AreEqual(sim.S.RaidLog.Last().Rooms.Single(), r.S.RaidLog.Last().Rooms.Single());
        }

        [Test]
        public void Fingerprint_GuidedCarriesTheTutorialVersion_UnguidedIsUnchanged()
        {
            Assert.AreEqual("t" + TutorialRoom.Version, TutorialRoom.Fingerprint);
            Assert.AreEqual("f" + FacilityMaps.GeneratorVersion, FacilityMaps.FingerprintFor(Bal(false)), "rehbersiz ve eski kayıtlar");
            Assert.AreEqual("f" + FacilityMaps.GeneratorVersion + TutorialRoom.Fingerprint, FacilityMaps.FingerprintFor(Bal(true)));
            var guided = Ordered(79);
            Assert.IsTrue(Replay.MapMatches(guided.Record), "rehberli kayıt kendi iziyle yüklenir");
            guided.Record.facility = "f" + FacilityMaps.GeneratorVersion;
            Assert.IsFalse(Replay.MapMatches(guided.Record), "öğretici odadan önceki rehberli kayıt yüklenmez (sessizce ayrışmaz)");
            Assert.IsTrue(Replay.MapMatches(Ordered(79, guided: false).Record));
        }
    }
}
