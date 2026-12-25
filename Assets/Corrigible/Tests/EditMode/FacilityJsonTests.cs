using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis baskınının kaydı, JsonUtility gidiş-dönüşüyle (aşama 2; yalnız Unity, Mono koşum takımında koşmaz): baskının
    /// ortasındaki durum (<see cref="RaidState.Reports"/>) ve baskın günlüğünün oda raporları (<see cref="RaidLogEntry.Rooms"/>)
    /// diske yazılıp okunduktan sonra yeniden oynatılan oyunla aynı.
    /// </summary>
    public class FacilityJsonTests
    {
        static string Json(object o) => UnityEngine.JsonUtility.ToJson(o);
        static GameRecord RoundTrip(GameRecord rec) => UnityEngine.JsonUtility.FromJson<GameRecord>(Json(rec));

        [Test]
        public void Json_MidRaid_RaidStateRoundTrips()
        {
            // Ek5-A2: emrin tek odası. Oda açıkken (rapor yok) ve tek rapor dosyalanıp sonuç yazılmadan (baskın sürer) iki ara durum
            var sim = Sim();
            sim.Record.day = sim.S.Day;
            var open = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual(0, open.ReplayFailures);
            Assert.AreEqual(Json(sim.S.Raid), Json(open.S.Raid));
            Assert.AreEqual(Baskin.Signature(sim.OpenRaidRoom()), Baskin.Signature(open.OpenRaidRoom()));
            var H = sim.OpenRaidRoom();
            Calm(H); Assert.IsTrue(Baskin.Retreat(H));
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(H)).Ok);
            Assert.IsTrue(sim.RaidRoomsClosed);
            sim.Record.day = sim.S.Day;
            var rec = RoundTrip(sim.Record);
            Assert.AreEqual(FacilityMaps.FingerprintFor(sim.B), rec.facility);
            var restored = Replay.Restore(rec);
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.AreEqual(Json(sim.S.Raid), Json(restored.S.Raid));
            var copy = UnityEngine.JsonUtility.FromJson<RaidState>(Json(sim.S.Raid));
            Assert.AreEqual(1, copy.Params.Rooms.Count);
            Assert.AreEqual(sim.S.Raid.Reports[0].Encode(), copy.Reports[0].Encode());
            Assert.IsTrue(restored.RaidRoomsClosed);
            Assert.AreEqual(sim.FacilityRaidResult().Encode(), restored.FacilityRaidResult().Encode());
        }

        /// <summary>Ek5-Y7b (Ek5-S196 a): KOKLA'lı eski kayıt dosyası. Dosyanın metninde raid_room dizgisi elle eski biçime çevrilir (Sniff alanı 4);
        /// JSON'dan okunan kayıt reddedilen komutsuz yeniden oynatılır, baskın günlüğünün dizgisi dışında oyun aynıdır.</summary>
        [Test]
        public void Json_OldRecord_SniffField_Loads()
        {
            var sim = Sim();
            PlayRaid(sim);
            sim.Record.day = sim.S.Day;
            string json = Json(sim.Record), a = sim.Record.commands.Last(c => c.kind == "raid_room").a;
            Assert.AreEqual(28, sim.Record.version, "kayıt 28");
            var f = a.Split('|').ToList();
            while (f.Count < 20) f.Add(f.Count == 15 ? "-1" : f.Count == 17 ? "0" : f.Count == 19 ? "4" : "");
            f[19] = "4";
            string old = string.Join("|", f);
            Assert.AreNotEqual(a, old);
            Assert.AreEqual(4, RoomReport.Decode(old).Sniff);
            StringAssert.Contains("\"a\":\"" + a + "\"", json);
            var rec = UnityEngine.JsonUtility.FromJson<GameRecord>(json.Replace("\"a\":\"" + a + "\"", "\"a\":\"" + old + "\""));
            var back = Replay.Restore(rec);
            Assert.AreEqual(0, back.ReplayFailures);
            Assert.AreEqual(old, back.S.RaidLog.Last().Rooms.Last(), "rapor dizgisi aynen durur");
            Assert.AreEqual(Json(sim.S).Replace(a, old), Json(back.S), "durum aynı");
        }

        /// <summary>Aşama 10: önlem defterinin listeleri yeni oyunda boş (olaylı ve varsayılan denge), dolu hâli ve emrin kopyası
        /// (<see cref="RaidParams.Counters"/>, <see cref="RaidParams.Answers"/>) JsonUtility'den aynen döner.</summary>
        [Test]
        public void Json_CounterState_EmptyAtStart_RoundTrips()
        {
            foreach (var b in new[] { Bal(), new Balance { shelterEventsEnabled = false } })
            {
                string fresh = Json(Simulation.NewGame(79, b).S.Liberation.Facility);
                StringAssert.Contains("\"Tally\":[]", fresh);
                StringAssert.Contains("\"Counter\":[]", fresh);
                StringAssert.Contains("\"Learned\":[]", fresh);
            }
            var f = new FacilityState();
            f.Tally.AddRange(new[] { 0, 2, 0, 0, 6, 1 });
            f.Counter.AddRange(new[] { 1, 0, 0, 0, 0, 2 });
            f.Learned.Add(new FacilityCounterEntry { Day = 14, Region = "weu", Class = FacilityCounters.Push, Level = 1 });
            f.Learned.Add(new FacilityCounterEntry { Day = 30, Region = "af", Class = FacilityCounters.Gadget, Level = 2 });
            var copy = UnityEngine.JsonUtility.FromJson<FacilityState>(Json(f));
            Assert.AreEqual(CounterLine(f), CounterLine(copy));
            var p = new RaidParams { Counters = new List<int> { 1, 0, 0, 0, 0, 2 }, Answers = new List<string> { FacilityGear.AnsSokum } };
            var q = UnityEngine.JsonUtility.FromJson<RaidParams>(Json(p));
            CollectionAssert.AreEqual(p.Counters, q.Counters);
            CollectionAssert.AreEqual(p.Answers, q.Answers);
        }

        [Test]
        public void Json_RaidLog_RoomsRoundTrip()
        {
            var sim = Sim();
            var reps = PlayRaid(sim);
            Assert.AreEqual(reps.Count, sim.S.RaidLog.Last().Rooms.Count);
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.AreEqual(sim.S.RaidLog.Count, restored.S.RaidLog.Count);
            for (int i = 0; i < sim.S.RaidLog.Count; i++) Assert.AreEqual(Json(sim.S.RaidLog[i]), Json(restored.S.RaidLog[i]));
            CollectionAssert.AreEqual(sim.S.RaidLog.Last().Rooms, restored.S.RaidLog.Last().Rooms);
        }

        /// <summary>Aşama 11: kalıcı tahta, kuşatma ve onarım günlükleri yeni oyunda boş (olaylı ve varsayılan denge), emrin kipi ve iz kopyası,
        /// günlüğün kipi boş başlar; dolu hâlleri JsonUtility'den aynen döner (boş sonuç "" kalır, null olmaz).</summary>
        [Test]
        public void Json_Stage11State_EmptyAtStart_RoundTrips()
        {
            foreach (var b in new[] { Bal(), new Balance { shelterEventsEnabled = false } })
            {
                string fresh = Json(Simulation.NewGame(79, b).S.Liberation.Facility);
                StringAssert.Contains("\"Marks\":[]", fresh);
                StringAssert.Contains("\"Sieges\":[]", fresh);
                StringAssert.Contains("\"Repairs\":[]", fresh);
            }
            string order = Json(new RaidParams());
            StringAssert.Contains("\"Mode\":\"\"", order);
            StringAssert.Contains("\"Marks\":[]", order);
            StringAssert.Contains("\"Mode\":\"\"", Json(new RaidLogEntry()));
            var f = new FacilityState();
            f.Marks.Add(new FacilityMark { Room = "weu_1.1", Kind = FacilityMarks.Wire, X = 3, Y = 4, Hp = 2, Max = 3, Day = 7 });
            f.Marks.Add(new FacilityMark { Room = "weu_1.2", Kind = FacilityMarks.Wall, X = 0, Y = 5, Day = 7 });
            f.Repairs.Add(new FacilityMark { Room = "weu_2.1", Kind = FacilityMarks.Shutter, X = 6, Y = 2, Day = 9 });
            f.Sieges.Add(new FacilitySiegeEntry { Sector = "weu_1", Region = "weu", Day = 7, Due = 8, Outcome = "tutuldu", Closed = 8 });
            f.Sieges.Add(new FacilitySiegeEntry { Sector = "weu_2", Region = "weu", Day = 9, Due = 9 });
            var copy = UnityEngine.JsonUtility.FromJson<FacilityState>(Json(f));
            Assert.AreEqual(MarkLine(f), MarkLine(copy));
            Assert.AreEqual(Json(f), Json(copy));
            Assert.AreEqual("", copy.Sieges[1].Outcome, "bekleyen kuşatma boş sonuçla döner");
            Assert.AreEqual(-1, copy.Sieges[1].Closed);
            var p = new RaidParams { Mode = "defense", Marks = new List<FacilityMark> { f.Marks[0] } };
            var q = UnityEngine.JsonUtility.FromJson<RaidParams>(Json(p));
            Assert.AreEqual("defense", q.Mode);
            Assert.AreEqual(MarkKey(p.Marks[0]), MarkKey(q.Marks[0]));
            Assert.AreEqual("defense", UnityEngine.JsonUtility.FromJson<RaidLogEntry>(Json(new RaidLogEntry { Mode = "defense" })).Mode);
        }

        /// <summary>Aşama 12: <see cref="RaidResult.Overboard"/> ve oda raporunda kenardan düşen (kişi durumu
        /// "k") JsonUtility'den aynen döner; Katar'lı harekâtın kaydı diske yazılıp okunduktan
        /// sonra aynı oyuna döner.</summary>
        [Test]
        public void Json_KatarResultAndReport_RoundTrip()
        {
            var res = new RaidResult { Success = true, Hp = { 2, 0, 3 }, Armor = { 0, 0, 0 }, Down = 1, Overboard = { 1 } };
            var back = UnityEngine.JsonUtility.FromJson<RaidResult>(Json(res));
            CollectionAssert.AreEqual(new[] { 1 }, back.Overboard);
            Assert.AreEqual(res.Encode(), back.Encode());
            StringAssert.Contains("\"Overboard\":[]", Json(new RaidResult()), "boş liste");
            var rep = new RoomReport { Room = 3, End = "won", Team = { new RoomMember { State = "k", Fell = 2, X = 3, Y = 0 } },
                Machines = { new RoomMachine { Type = "dron", X = 1, Y = 3, Hp = 3 } } };
            var r2 = UnityEngine.JsonUtility.FromJson<RoomReport>(Json(rep));
            Assert.AreEqual(rep.Encode(), r2.Encode());
            Assert.AreEqual("k", r2.Team[0].State);

            var sim = SimAt(79, "na");
            FacilityConditionCampaignTests.Order(sim);
            RaidState mid = null;
            // Ek5-A2: tek oda raporu dosyalanıp sonuç yazılmadan
            FacilityConditionCampaignTests.KatarRaid(sim, beforeResult: s => mid = UnityEngine.JsonUtility.FromJson<RaidState>(Json(s.S.Raid)));
            Assert.AreEqual(1, mid.Reports.Count);
            Assert.IsTrue(mid.Reports.Any(x => x.Team.Any(m => m.State == "k")));
            sim.Record.day = sim.S.Day;
            var rec = RoundTrip(sim.Record);
            Assert.AreEqual(FacilityMaps.FingerprintFor(sim.B), rec.facility);
            var restored = Replay.Restore(rec);
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.AreEqual(State(sim), State(restored));
            Assert.AreEqual(Json(sim.S.RaidLog.Last()), Json(restored.S.RaidLog.Last()));
        }

        /// <summary>Aşama 11: iki yeni komutlu harekâtın kaydı diske yazılıp okunduktan sonra aynı oyuna döner (kuşatma günlüğü, izler,
        /// onarım, baskın günlüğünün kipi).</summary>
        [Test]
        public void Json_SiegeCampaign_RecordRoundTrips()
        {
            var b = Bal();
            b.liberationAlarmThreshold = 2;
            var sim = ShelterEventKit.New(b, 79);
            CaptureNext(sim);
            for (int i = 0; i < 4 && !sim.SiegeDecisionDue; i++) ShelterEventKit.Close(sim);
            Defend(sim);
            PlayDefense(sim, true);
            for (int i = 0; i < 4 && !sim.SiegeDecisionDue; i++) ShelterEventKit.Close(sim);
            Assert.IsTrue(sim.YieldSector().Ok);
            ShelterEventKit.Close(sim);
            sim.Record.day = sim.S.Day;
            var rec = RoundTrip(sim.Record);
            Assert.AreEqual(FacilityMaps.FingerprintFor(sim.B), rec.facility);
            var restored = Replay.Restore(rec);
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.AreEqual(State(sim), State(restored));
            Assert.AreEqual(Json(sim.S.Liberation.Facility), Json(restored.S.Liberation.Facility));
            for (int i = 0; i < sim.S.RaidLog.Count; i++) Assert.AreEqual(Json(sim.S.RaidLog[i]), Json(restored.S.RaidLog[i]));
            Assert.IsTrue(sim.S.RaidLog.Any(l => l.Mode == "defense"));
        }
    }
}
