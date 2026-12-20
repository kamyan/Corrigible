using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis baskınının sunum oturumu (aşama 3; FacilityRaidSession): yalnız tesis baskınında kurulur, ilk oda giriş odası, rapor
    /// dosyalanınca raid_room kaydedilir ve sıradaki oda açılır, kayıttan devamda içinde bulunulan oda baştan aynı tahtayla açılır,
    /// reddedilen rapor hiçbir şeyi değiştirmez, sonuç ve kırılan sivil toplamı raporlardan. Saf sınıf; sahne açmaz.
    /// <para>Ek 5 (Ek5-A7a): baskın tek oda (saldırı odası, dizin 3; Ek5-S7 c): kaçışta ekip tesisin girişinden çıkınca oda biter, rapor
    /// tek ve son raportur (sıradaki oda yok, GEÇ yok); kayıttan devamda oda baştan açılır.</para>
    /// </summary>
    public class FacilityRaidSessionTests
    {
        [Test]
        public void Applies_WhenARaidRuns()
        {
            var sim = FacilityDeskKit.New();
            Assert.IsFalse(FacilityRaidSession.Applies(sim), "emir yok");
            FacilityDeskKit.StartFirst(sim);
            Assert.IsTrue(FacilityRaidSession.Applies(sim));
            Assert.IsFalse(FacilityRaidSession.Applies(null));
        }

        [Test]
        public void Open_FirstRoomIsEntry()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var session = new FacilityRaidSession(sim, null);
            Assert.IsFalse(session.Resumed);
            var B = session.Open();
            // Ek 5: ilk (ve tek) oda saldırı odası
            Assert.AreEqual(FacilityMaps.AttackIndex, session.Step.Room);
            Assert.AreEqual(RoomType.Target, B.Room.Type);
            Assert.AreEqual(0, session.CollateralBefore);
            Assert.IsFalse(session.Closed);
            Assert.IsNull(session.Result());
            Assert.IsNull(session.Preview(B), "oda sürüyor");
            Assert.IsNull(session.Member(0), "rapor yok");
        }

        [Test]
        public void FileAdvancesAndRecords()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var session = new FacilityRaidSession(sim, null);
            var B = session.Open();
            FacilityDeskKit.Calm(B);
            // Ek 5 (Ek5-S7 c): kaçışta ekip tesisin girişinden çıkar, oda (baskın) biter; GEÇ yok
            FacilityDeskKit.StartEscape(B);
            FacilityDeskKit.ToGateCore(B);
            Assert.AreEqual("won", B.Phase);
            var report = session.Preview(B);
            Assert.AreEqual("won", report.End);
            Assert.IsTrue(report.Last);
            Assert.IsTrue(session.File(report).Ok);
            Assert.AreEqual("raid_room", sim.Record.commands.Last().kind);
            Assert.IsNull(session.NextStep, "sıradaki oda yok");
            Assert.IsTrue(session.Closed);
            Assert.AreEqual(1, session.Filed.Count);
            Assert.AreEqual("a", session.Member(0).State);
            Assert.Throws<System.InvalidOperationException>(() => session.Open());
        }

        [Test]
        public void Resume_ReopensCurrentRoomFromStart()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var live = new FacilityRaidSession(sim, null);
            string expected = Baskin.Signature(live.Open());
            // Ek 5: rapor yokken devam aynı odayı baştan aynı tahtayla açar (rapor yok: Resumed false)
            var again = Replay.Restore(sim.Record);
            var resumed = new FacilityRaidSession(again, null);
            Assert.IsFalse(resumed.Resumed);
            Assert.AreEqual(FacilityMaps.AttackIndex, resumed.NextStep.Value.Room);
            Assert.AreEqual(expected, Baskin.Signature(resumed.Open()));

            // Rapor dosyalanınca baskının odası kapanır: devamda açılacak oda yok
            var B = live.Open();
            FacilityDeskKit.Calm(B);
            FacilityDeskKit.StartEscape(B);
            FacilityDeskKit.ToGateCore(B);
            Assert.IsTrue(live.File(live.Preview(B)).Ok);
            var after = new FacilityRaidSession(Replay.Restore(sim.Record), null);
            Assert.IsTrue(after.Resumed);
            Assert.IsTrue(after.Closed);
            Assert.IsNull(after.NextStep);
        }

        [Test]
        public void RejectedReport_DoesNotAdvance()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var session = new FacilityRaidSession(sim, null);
            var B = session.Open();
            FacilityDeskKit.Calm(B);
            FacilityDeskKit.StartEscape(B);
            FacilityDeskKit.ToGateCore(B);
            var report = session.Preview(B);
            report.Room = 2;   // Ek 5: kanatta 2. oda yok
            int commands = sim.Record.commands.Count;
            Assert.IsFalse(session.File(report).Ok);
            Assert.AreEqual(0, session.Filed.Count);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(FacilityMaps.AttackIndex, session.NextStep.Value.Room);
        }

        /// <summary>Kanadın tamamı: Ek 5'te tek oda (saldırı odası); sonuç raporların toplamı.</summary>
        [Test]
        public void WholeWing_ResultSumsTheReports()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var session = new FacilityRaidSession(sim, null);
            var rooms = new System.Collections.Generic.List<string>();
            for (int guard = 0; guard < 6 && !session.Closed; guard++)
            {
                var B = session.Open();
                Assert.AreEqual(session.Filed.Sum(r => r.Collateral), session.CollateralBefore);
                rooms.Add(B.Room.Index.ToString());
                FacilityDeskKit.PlayRoom(B);
                Assert.IsTrue(session.File(session.Preview(B)).Ok);
            }
            Assert.IsTrue(session.Closed, string.Join(" ", rooms));
            CollectionAssert.AreEqual(new[] { FacilityMaps.AttackIndex.ToString() }, rooms);
            var result = session.Result();
            Assert.IsTrue(result.Success);
            Assert.AreEqual(session.Filed.Sum(r => r.Turns), result.Turns);
            Assert.IsNull(session.NextStep);
            Assert.Throws<System.InvalidOperationException>(() => session.Open());
        }
    }
}
