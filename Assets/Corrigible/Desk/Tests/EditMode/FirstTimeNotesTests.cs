using System;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// İLK KEZ notları (21 Aralık 2026, Ö7; Docs/OGRETICI-TASARIMI.md §5, Ö-K6, Ö-K10): katalog (<see cref="FirstTimeCatalog"/>) ve durum
    /// (<see cref="FirstTimeNotes"/>). Kimlikler tekil, baskın ve masa ayrı; baskında bir oyuncu evresinde en çok bir yeni not (rehberin eski
    /// dört notu sınırsız); masa notu yalnız istenince; görülmeden kapanan not yine çıkar; öğretici baskının anlattıkları sessizce görülür;
    /// editörde test kayıt klasörü notları susturur; görülenler kayda bağlı dosyada birleşir.
    /// </summary>
    public sealed class FirstTimeNotesTests
    {
        const string StorageKey = "Corrigible.TestStorage";
        string originalStorage, directory;

        [SetUp]
        public void UseIsolatedStorage()
        {
            originalStorage = SessionState.GetString(StorageKey, "");
            // Yarıda kalan bir koşunun açık bıraktığı anahtar bu testi etkilemesin (inceleme, Ö7): her test sessiz başlar
            SessionState.EraseBool(FirstTimeNotes.OnKey);
            directory = Path.Combine(Path.GetTempPath(), "Corrigible-FirstTime-" + Guid.NewGuid().ToString("N"));
            SessionState.SetString(StorageKey, directory);
            Directory.CreateDirectory(directory);
            Loc.SetLanguage(Loc.Turkish);
        }

        [TearDown]
        public void RestoreStorage()
        {
            if (string.IsNullOrEmpty(originalStorage)) SessionState.EraseString(StorageKey);
            else SessionState.SetString(StorageKey, originalStorage);
            SessionState.EraseBool(FirstTimeNotes.OnKey);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        /// <summary>Rehbersiz harekâtın ilk baskını emredilmiş, oda açık (kanadın üretilmiş odası: istasyonlar ve kasa).</summary>
        static (Simulation sim, Baskin.BState B) PlainRaid()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false, planningBoardEnabled = true, guidedCampaign = 0 });
            var r = sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.IsTrue(r.Ok, r.Msg);
            var B = sim.OpenRaidRoom();
            Assert.IsNotNull(B);
            return (sim, B);
        }

        static FirstTimeNotes InRaid(Simulation sim, Baskin.BState B)
        {
            var n = new FirstTimeNotes();
            var x = n.Context; x.Sim = sim; x.Raid = B; x.Legacy = new PlanningTutorialContext();
            return n;
        }

        [Test]
        public void Catalog_IdsAreUnique_RaidAndDeskApart_LegacyAreTheGuideNotes()
        {
            var ids = FirstTimeCatalog.All.Select(e => e.Id).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            Assert.IsTrue(FirstTimeCatalog.Raid.All(e => e.Raid), "baskın notları baskında");
            Assert.IsTrue(FirstTimeCatalog.Desk.All(e => !e.Raid && !e.Legacy), "masa notları masada");
            CollectionAssert.AreEquivalent(PlanningTutorialFlow.FirstNotes.Select(s => s.Id), FirstTimeCatalog.Raid.Where(e => e.Legacy).Select(e => e.Id),
                "eski dört not rehberin notlarıdır");
            foreach (var id in FirstTimeNotes.TaughtInTutorial) Assert.IsTrue(FirstTimeCatalog.Raid.Any(e => e.Id == id && !e.Legacy), id);
            foreach (var ev in FirstTimeCatalog.LiveEvents) Assert.IsNotNull(FirstTimeNotes.Find("ev:" + ev), "bölge olayı " + ev);
            // Ö-K6: kapı, harita olayları ve son aşamalar masada
            foreach (var id in new[] { "firstEvent", "firstDecide", "firstDoor", "firstStamp", "firstReward", "firstSiege", "firstTier2", "firstCounter", "firstExposure", "firstLocation", "firstSeal", "firstMars" })
                Assert.IsTrue(FirstTimeCatalog.Desk.Any(e => e.Id == id), id);
            var (sim, B) = PlainRaid();
            var x = new FirstTimeContext { Sim = sim, Raid = B, Legacy = new PlanningTutorialContext() };
            foreach (var e in FirstTimeCatalog.All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Title(x)), e.Id + ": başlık");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Body(x)), e.Id + ": metin");
                StringAssert.DoesNotContain("’", e.Body(x), e.Id);
            }
        }

        [Test]
        public void Raid_OneNewNotePerPlayerPhase_LegacyNotesAreNotLimited()
        {
            var (sim, B) = PlainRaid();
            Assert.AreEqual("player", B.Phase, "oda oyuncunun evresinde açılır");
            var n = InRaid(sim, B); var x = n.Context;
            var first = n.Pick(legacy: true, fresh: true, desk: false);
            Assert.AreEqual("firstStation", first?.Id, "kataloğun sırası: ilk tutan not");
            Assert.AreSame(first, n.Pick(true, true, false), "açık not kapanana dek kalır");
            Assert.IsNotNull(first.TargetFor(x), "istasyonu gösterir");
            n.Acknowledge();
            Assert.IsTrue(n.HasSeen("firstStation")); Assert.IsTrue(n.Dirty); Assert.IsNull(n.Current);
            Assert.IsTrue(FirstTimeCatalog.Raid.Any(e => !e.Legacy && !n.HasSeen(e.Id) && e.Holds(x)), "sınavın şartı: tutan başka yeni not var");
            Assert.IsNull(n.Pick(true, true, false), "aynı oyuncu evresinde ikinci yeni not açılmaz");
            // Rehberin eski notları sınırsız
            x.Legacy.RaidDown = true;
            Assert.AreEqual("firstDown", n.Pick(true, true, false)?.Id, "eski not sınırdan muaf");
            n.Acknowledge(); x.Legacy.RaidDown = false;
            Assert.IsNull(n.Pick(true, false, false), "fresh kapalıyken yeni not yok");
            // Makinelerin evresinde not açılmaz; sonraki oyuncu evresinde sıradaki
            B.Phase = "enemy"; Assert.IsNull(n.Pick(true, true, false));
            B.Phase = "player"; B.Turn++;
            var second = n.Pick(true, true, false);
            Assert.IsNotNull(second, "yeni turda yeni not"); Assert.AreNotEqual("firstStation", second.Id); Assert.IsFalse(second.Legacy);
            // Görülmeden kapanan not görülmedi sayılır, yine çıkar
            n.Drop(); Assert.IsFalse(n.HasSeen(second.Id)); Assert.AreSame(second, n.Pick(true, true, false));
            // EMRİ İLET'ten sonra makineler oynarken (Core turu bitirdi) kapatılan not açıldığı evreyi sayar: sıradaki evre boş kalmaz
            B.Turn++; n.Acknowledge();
            Assert.IsTrue(FirstTimeCatalog.Raid.Any(e => !e.Legacy && !n.HasSeen(e.Id) && e.Holds(x)), "sınavın şartı: tutan üçüncü yeni not");
            Assert.IsNotNull(n.Pick(true, true, false), "makineler oynarken kapatılan not sıradaki oyuncu evresini harcamaz");
        }

        [Test]
        public void Desk_NotesOnlyWhenAsked_InCatalogOrder()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false, planningBoardEnabled = true });
            var n = new FirstTimeNotes(); var x = n.Context; x.Sim = sim; x.Raid = null;
            x.GroupWaiting = true;
            Assert.IsNull(n.Pick(true, true, desk: false), "masa notu istenmeden açılmaz");
            Assert.AreEqual("firstDoor", n.Pick(true, true, desk: true)?.Id);
            x.AtCounter = true;
            Assert.AreEqual("firstDoor", n.Current?.Id, "açık not tezgâha geçince de ANLADIM'a dek kalır");
            n.Acknowledge();
            Assert.AreEqual("firstStamp", n.Pick(true, true, true)?.Id, "tezgâhta damga notu");
            n.Acknowledge();
            x.EventAtDoor = true;
            Assert.AreEqual("firstEvent", n.Pick(true, true, true)?.Id);
            n.Drop(); x.EventInHand = true;
            Assert.AreEqual("firstDecide", n.Pick(true, true, true)?.Id, "elde tutanak: karar notu önce");
            Assert.AreEqual(TutorialTargets.DeskKeys, FirstTimeNotes.Find("firstEvent").TargetFor(x)?.Anchor, "tutanak notu KAPI tuşlarını gösterir");
        }

        /// <summary>İnceleme (Ö7): savunmada işlemeyen nesnelerin notu (donanım, büyük sandık, kopya dolabı) yalnız saldırıda; konumun notu uyarı
        /// kurulunca (eşiğe varılan vardiyada değil); finalin notu şalterin satırıyla aynı (İFŞA artışı yalnız sığınak olayları açıkken).</summary>
        [Test]
        public void RuleNotes_FollowTheCoreRules()
        {
            var (sim, B) = PlainRaid();
            var x = new FirstTimeContext { Sim = sim, Raid = B, Legacy = new PlanningTutorialContext() };
            var attackOnly = FirstTimeCatalog.Raid.Where(e => e.Id.StartsWith("dev:") || e.Id == "firstBigCrate" || e.Id == "firstSpawner").ToArray();
            Assert.IsTrue(attackOnly.Any(e => e.Holds(x)), "sınavın şartı: saldırı odasında en az biri tutar");
            B.Defense = true;
            foreach (var e in attackOnly) Assert.IsFalse(e.Holds(x), e.Id + ": savunmada yok");
            B.Defense = false;

            var shelter = Simulation.NewGame(79, new Balance { shelterEventsEnabled = true, planningBoardEnabled = true });
            var location = FirstTimeNotes.Find("firstLocation"); var y = new FirstTimeContext { Sim = shelter };
            shelter.Shelter.Exposure = shelter.B.exposureThreshold; shelter.Shelter.FallPending = false;
            Assert.IsTrue(shelter.LocationCompromised, "eşikte"); Assert.IsFalse(location.Holds(y), "uyarı kapanışta kurulur: not o zaman");
            shelter.Shelter.FallPending = true;
            Assert.IsTrue(location.Holds(y), "uyarı kuruldu");
            Assert.IsTrue(LastSwitchViewBuilder.FinalExposureRises(shelter), "sınavın şartı: sığınak olayları açık, finalde İFŞA artar");
            StringAssert.Contains(Loc.F("her vardiya İFŞA {0} artar", shelter.B.finalExposurePerShift), FirstTimeNotes.Find("firstMars").Body(y), "olaylar açık: artış yazılır");
            StringAssert.DoesNotContain("İFŞA", FirstTimeNotes.Find("firstMars").Body(x), "sığınak olayları kapalı: final İFŞA artırmaz");

            // Açıkken konusu kalkan not (Live) görülmeden kapanır: tehdit kalkınca "bu vardiya son" yazan not kalmaz
            var notes = new FirstTimeNotes(); notes.Reset(FirstTimeCatalog.Desk.Where(e => e.Id != "firstLocation").Select(e => e.Id));
            notes.Context.Sim = shelter;
            Assert.AreEqual("firstLocation", notes.Pick(false, false, true)?.Id);
            shelter.Shelter.FallPending = false; shelter.Shelter.Exposure = 0;
            Assert.IsNull(notes.Pick(false, false, true), "tehdit kalktı: not kapandı"); Assert.IsFalse(notes.HasSeen("firstLocation"), "görülmedi sayılır");
            Assert.IsTrue(FirstTimeCatalog.Desk.Single(e => e.Id == "firstSiege").Live, "kuşatma notu da kararla kapanır");
        }

        [Test]
        public void MarkTaught_MarksOnlyHoldingNotes_Silently()
        {
            var (sim, B) = PlainRaid();
            var n = InRaid(sim, B);
            Assert.IsFalse(B.Escape);
            n.MarkTaught(FirstTimeNotes.TaughtInTutorial);
            Assert.IsTrue(n.HasSeen("firstStation"), "istasyonlar tahtada");
            Assert.IsFalse(n.HasSeen("firstEscape"), "kaçış başlamadı: görülmedi");
            Assert.IsNull(n.Current, "not açılmaz"); Assert.IsTrue(n.Dirty);
        }

        [Test]
        public void Muted_InTestStorage_UnlessTurnedOn()
        {
            Assert.IsTrue(FirstTimeNotes.Muted, "test kayıt klasörü açık");
            SessionState.SetBool(FirstTimeNotes.OnKey, true);
            Assert.IsFalse(FirstTimeNotes.Muted, "anahtar açar");
            SessionState.EraseBool(FirstTimeNotes.OnKey); SessionState.EraseString(StorageKey);
            Assert.IsFalse(FirstTimeNotes.Muted, "oyunda açık");
            SessionState.SetString(StorageKey, directory);
        }

        [Test]
        public void GuideStore_MarkSeen_UnionsWithTheFile_AndKeepsTheGuideState()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false, planningBoardEnabled = true });
            Assert.IsNull(GuideStore.Load(sim.Record));
            GuideStore.MarkSeen(sim.Record, new[] { "firstDoor" }, done: true);
            var p = GuideStore.Load(sim.Record);
            Assert.IsTrue(p.done, "rehbersiz harekâtta dosya bitmiş rehberle başlar"); CollectionAssert.AreEqual(new[] { "firstDoor" }, p.seen);
            GuideStore.Save(sim.Record, new GuideStore.Progress { done = false, step = "goal", index = 7, seen = { "firstDoor", "firstStation" } });
            GuideStore.MarkSeen(sim.Record, new[] { "firstStation", "firstEvent", "" }, done: true);
            p = GuideStore.Load(sim.Record);
            Assert.IsFalse(p.done, "rehberin durumu korunur"); Assert.AreEqual("goal", p.step); Assert.AreEqual(7, p.index);
            CollectionAssert.AreEqual(new[] { "firstDoor", "firstStation", "firstEvent" }, p.seen, "birleşim, sıra korunur, boş kimlik yok");
            var other = Simulation.NewGame(80, new Balance { shelterEventsEnabled = false, planningBoardEnabled = true });
            Assert.IsNull(GuideStore.Load(other.Record), "başka harekâtın dosyası okunmaz");
            var n = new FirstTimeNotes(); n.Reset(GuideStore.Load(sim.Record).seen);
            Assert.IsTrue(n.HasSeen("firstEvent")); Assert.IsFalse(n.Dirty);
        }
    }
}
