using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E3 adım 6 (plan 6a, K23): son raporunun işgal ızgarası simülasyonu yalnız okuyarak yeniden kurulur. Her sütunun işgal
    /// yüzdesi <c>S.Hist</c>'in aynı günlü noktasıyla, son sütun bugünkü <c>Completed</c>'la tutar; savunma kapalı eski yolda belirsiz
    /// anlar (vardiya kapanışının alarmı, kapı, baskın içi karşı saldırı) doğru sütuna yerleşir; savunma açıkken "birak", "kendi" ve
    /// "dustu" düşüşleri; sütun sayısı kuralı (FIN-S5), satır sırası (FIN-S6), olay aralıkları ve Mars kanatları; kayıt ve RNG değişmez.
    /// Simülasyonu doğrudan yazan kurulumlar (alarm, kapı, günlük) yalnız test kurulumudur, kayda girmez.
    /// </summary>
    public sealed class OccupationGridBuilderTests
    {
        [SetUp] public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);
        [TearDown] public void Back() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        /// <summary>Her sütun S.Hist'le, son sütun bugünkü durumla; öz denetim bayrağı.</summary>
        static void AssertMatchesHist(Simulation sim, OccupationGridBuilder.Result g)
        {
            Assert.IsTrue(g.Verified, g.Mismatch);
            int checkedColumns = 0;
            foreach (var h in sim.S.Hist)
            {
                if (h.Day < 1 || h.Day > g.Shifts) continue;
                Assert.AreEqual(h.Real, g.Occupation[h.Day - 1], "sütun " + h.Day + " (S.Hist)");
                checkedColumns++;
            }
            Assert.Greater(checkedColumns, 0, "S.Hist'le karşılaştırılan sütun yok");
            foreach (var row in g.Rows)
                Assert.AreEqual(sim.LiberationRegion(row.Id).Completed, row.Free[g.Shifts - 1], row.Id + ": son sütun bugünkü durum");
        }

        static string Fingerprint(Simulation sim) => sim.S.Rng.State + "|" + sim.Record.commands.Count + "|" + sim.S.Hist.Count + "|" + sim.S.RaidLog.Count + "|"
            + string.Join(",", sim.S.Liberation.Regions.SelectMany(r => r.Sectors).Select(s => s.Captured ? "1" : "0"));

        // ---------------------------------------------------------------- savunma kapalı (eski yol)

        /// <summary>DeskBridgeTests'in harekât kalıbı: hazır ekip yoksa vardiya ilerler, sıradaki sektör kesin alınır (sivil kırılmaz).</summary>
        static void CaptureNext(Simulation sim)
        {
            string id = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id;
            while (!sim.S.Teams.Any(Simulation.TeamReady)) sim.Step();
            FacilityDeskKit.Raid(sim, id, true, null, FacilityDeskKit.Civilians(0));
        }

        /// <summary>
        /// Savunma kapalı eski oda yolu (<c>facilityDefenseEnabled</c> false): üç karşı saldırı üç ayrı yoldan. (1) Vardiya kapanışının alarmı
        /// (an <c>Day</c>'de, düşüş aynı sütunda); (2) kapıdaki ziyaretçinin görmezden gelinmesi (<c>StepDoor</c> <c>S.Hist</c>'ten sonra:
        /// an <c>Day</c>'de, düşüş <c>Day + 1</c>'de); (3) başarısız baskının karşı saldırısı (<c>LiberationReward.Counterattack</c>, kesin).
        /// Olay kararı "kabul" karşı saldırı üretemez (Core: "Alarm eşiğe çok yakın." denetimi), bu yüzden belirsiz anı kapı sınar.
        /// </summary>
        [Test]
        public void DefenseOff_LegacyRoom_ShiftAlarmDoorAndRaidCounterattacks_SettleOnHist()
        {
            var sim = LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false, startFon = 100, facilityDefenseEnabled = false, liberationAlarmPerShift = 0 });
            Assert.IsFalse(sim.DefenseOn, "savunma kapalı");
            Assert.IsNotNull(sim.S.Door, "eski oda yolunda kapı var");
            for (int i = 0; i < 3; i++) CaptureNext(sim);
            Assert.IsTrue(sim.LiberationRegion(sim.S.Liberation.CurrentRegion).Completed, "ilk bölge özgür");
            Assert.IsTrue(sim.SelectLiberationRegion(sim.LiberationFrontier.First()).Ok);
            CaptureNext(sim);
            double threshold = sim.B.liberationAlarmThreshold;
            int moments0 = sim.S.Moments.Count(m => m.Kind == "bad");

            // (1) kapanışın alarmı: an ve düşüş aynı günde
            sim.S.Alarm = threshold;
            sim.Step();
            Assert.AreEqual(moments0 + 1, sim.S.Moments.Count(m => m.Kind == "bad"), "kapanışta karşı saldırı");
            int shiftAlarmDay = sim.S.Day;
            Assert.AreEqual(shiftAlarmDay, sim.S.Moments.Last(m => m.Kind == "bad").Day);

            // (2) kapıdaki ziyaretçi görmezden gelinir (Ignore: alarm +4): an Day'de, ızgarada Day + 1
            sim.S.Door.Visit = new DoorVisit { Day = sim.S.Day, Card = "teknisyen_casus" };
            sim.S.Alarm = threshold - 1;
            sim.Step();
            var doorMoment = sim.S.Moments.Last(m => m.Kind == "bad");
            Assert.AreEqual(moments0 + 2, sim.S.Moments.Count(m => m.Kind == "bad"), "kapıda karşı saldırı");
            Assert.AreEqual(sim.S.Day, doorMoment.Day);
            sim.Step();   // düşüşün görüneceği sütunun S.Hist noktası da olsun

            // (3) başarısız baskının karşı saldırısı (kesin sütun)
            while (!sim.S.Teams.Any(Simulation.TeamReady)) sim.Step();
            sim.S.Alarm = threshold - sim.B.liberationAlarmPerFailure;
            FacilityDeskKit.Raid(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id, false, null, FacilityDeskKit.Civilians(0));
            Assert.IsFalse(string.IsNullOrEmpty(sim.S.RaidLog.Last().LiberationReward.Counterattack), "baskın içi karşı saldırı");
            sim.Step();

            var g = OccupationGridBuilder.Build(sim);
            Assert.AreEqual(sim.S.Day + 1, g.Shifts, "harekât sürüyor: n = S.Day + 1");
            AssertMatchesHist(sim, g);
            // Kapının düşüşü an gününün değil ertesi sütunun: o gün S.Hist düşüşsüz
            var hist = sim.S.Hist.ToDictionary(h => h.Day, h => h.Real);
            Assert.Less(hist[doorMoment.Day], hist[doorMoment.Day + 1], "kapının düşüşü Day + 1 sütununda");
            Assert.Greater(g.Reoccupations.Count, 0, "özgür bölge düştü: yeniden işgal aralığı");
        }

        /// <summary>
        /// Savunma kapalı eski oda yolunda tam harekât (plan 6a "savunma kapalı tam harekât"; adım 6 düzeltmesi, bulgu 2): gerçek komutlarla
        /// 12/12'ye dek (DeskBridgeTests'in harekât kalıbı). İçinde üç karşı saldırı: (1) vardiya kapanışının alarmı ilk bölge özgür olunca
        /// (o bölgenin son sektörü düşer; alma ve düşüş aynı vardiyada, ızgarada aynı sütun: bölge o sütunda işgal, aralık yok); (2) kapıdaki
        /// ziyaretçinin görmezden gelinmesi altıncı bölgeden sonra (an <c>Day</c>'de, düşüş <c>Day + 1</c>'de: yeniden işgal aralığı oradan
        /// başlar); (3) başarısız baskının karşı saldırısı dokuzuncu bölgeden sonra (kesin sütun <c>Day + 1</c>). "kabul" karşı saldırı
        /// üretemez (Core denetimi; adım 6 sapma 2). Eski yolda 12/12 harekâtı bitirir ("silme"): n = 12/12'yi getiren almanın sütunu;
        /// her sütun S.Hist'le, son sütun hepsi özgür; ızgara kayıt ve RNG'yi değiştirmez.
        /// </summary>
        [Test]
        public void DefenseOff_FullCampaign_ShiftAlarmDoorAndRaidCounterattacks_NIsTheAllFreeCaptureColumn()
        {
            var sim = LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false, startFon = 100, facilityDefenseEnabled = false, liberationAlarmPerShift = 0 });
            Assert.IsFalse(sim.DefenseOn, "savunma kapalı");
            Assert.IsNotNull(sim.S.Door, "eski oda yolunda kapı var");
            double threshold = sim.B.liberationAlarmThreshold;
            bool shiftAlarm = false, door = false, failed = false;
            int doorDay = -1, alarmColumn = -1, failColumn = -1;
            string alarmRegion = null;
            for (int guard = 0; !sim.AllRegionsFree && guard < 300; guard++)
            {
                Assert.IsNull(sim.S.Ending, "harekât 12/12'den önce bitmedi");
                if (!sim.LiberationRegion(sim.S.Liberation.CurrentRegion).Completed) { CaptureNext(sim); continue; }
                int free = sim.S.Liberation.Regions.Count(r => r.Completed);
                int bad = sim.S.Moments.Count(m => m.Kind == "bad");
                if (!shiftAlarm)
                {
                    // (1) kapanışın alarmı: son alınan sektör (özgür bölgenin) yeniden işgal edilir
                    shiftAlarm = true;
                    alarmRegion = sim.S.Liberation.CurrentRegion;
                    alarmColumn = sim.S.Day + 1;   // kapanan vardiya
                    sim.S.Alarm = threshold;
                    sim.Step();
                    Assert.AreEqual(bad + 1, sim.S.Moments.Count(m => m.Kind == "bad"), "kapanışta karşı saldırı");
                    Assert.IsFalse(sim.LiberationRegion(sim.S.Liberation.CurrentRegion).Completed, "özgür bölge düştü");
                    continue;
                }
                if (!door && free >= 6)
                {
                    // (2) kapıdaki ziyaretçi görmezden gelinir (alarm +4): an Day'de, ızgarada Day + 1
                    door = true;
                    sim.S.Door.Visit = new DoorVisit { Day = sim.S.Day, Card = "teknisyen_casus" };
                    sim.S.Alarm = threshold - 1;
                    sim.Step();
                    Assert.AreEqual(bad + 1, sim.S.Moments.Count(m => m.Kind == "bad"), "kapıda karşı saldırı");
                    doorDay = sim.S.Moments.Last(m => m.Kind == "bad").Day;
                    sim.Step();   // düşüşün görüneceği sütunun S.Hist noktası da olsun
                    continue;
                }
                if (!failed && free >= 9)
                {
                    // (3) yeni cephenin ilk baskını başarısız: baskın içi karşı saldırı (kesin sütun)
                    failed = true;
                    Assert.IsTrue(sim.SelectLiberationRegion(sim.LiberationFrontier.First()).Ok);
                    while (!sim.S.Teams.Any(Simulation.TeamReady)) sim.Step();
                    sim.S.Alarm = threshold - sim.B.liberationAlarmPerFailure;
                    FacilityDeskKit.Raid(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id, false, null, FacilityDeskKit.Civilians(0));
                    Assert.IsFalse(string.IsNullOrEmpty(sim.S.RaidLog.Last().LiberationReward.Counterattack), "baskın içi karşı saldırı");
                    failColumn = sim.S.RaidLog.Last().Day + 1;
                    continue;
                }
                Assert.IsTrue(sim.SelectLiberationRegion(sim.LiberationFrontier.First()).Ok);
            }
            Assert.IsTrue(sim.AllRegionsFree, "12/12");
            Assert.IsTrue(shiftAlarm && door && failed, "üç karşı saldırı yolu koşuldu");
            Assert.AreEqual("silme", sim.S.Ending, "eski yolda 12/12 harekâtı bitirir");

            string before = Fingerprint(sim);
            var g = OccupationGridBuilder.Build(sim);
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(before, Fingerprint(sim), "rapor ve ızgara kayıt, RNG ve durum değiştirmez");
            var allFree = sim.S.RaidLog.Last(l => l.Success && l.LiberationReward?.RegionCompleted == true);
            Assert.AreEqual(allFree.Day + 1, g.Shifts, "n = 12/12'yi getiren almanın sütunu");
            Assert.AreEqual(sim.S.Day + 1, g.Shifts, "12/12'yi getiren alma son vardiyada (harekât bitti)");
            AssertMatchesHist(sim, g);
            Assert.AreEqual(12, g.Rows.Count);
            Assert.IsTrue(g.Rows.All(r => !r.Free[0]), "ilk sütun hepsi işgal");
            Assert.IsTrue(g.Rows.All(r => r.Free[g.Shifts - 1]), "son sütun hepsi özgür");
            for (int i = 1; i < g.Rows.Count; i++) Assert.LessOrEqual(g.Rows[i - 1].FirstFree, g.Rows[i].FirstFree, "satırlar ilk özgür kalışa göre");
            var alarmRow = g.Rows.Single(r => r.Id == alarmRegion);
            Assert.IsFalse(alarmRow.Free[alarmColumn - 1], "kapanışın alarmı: alma ve düşüş aynı sütunda, bölge o sütunda işgal");
            Assert.IsTrue(alarmRow.Free.Skip(alarmColumn).Any(f => f), "kapanışta düşen bölge yeniden alındı");
            var hist = sim.S.Hist.ToDictionary(h => h.Day, h => h.Real);
            Assert.Less(hist[doorDay], hist[doorDay + 1], "kapının düşüşü Day + 1 sütununda");
            Assert.IsTrue(g.Reoccupations.Any(e => e.From == doorDay + 1), "kapının düşüşü özgür bölgede: aralık Day + 1'den");
            Assert.IsTrue(g.Reoccupations.Any(e => e.From == failColumn), "başarısız baskının düşüşü özgür bölgede: aralık baskının sütunundan");
            Assert.AreEqual(g.Shifts, d.GridShifts);
            Assert.IsTrue(d.GridVerified);
            Assert.IsNull(d.MarsTitle, "Mars yokken FİNAL · MARS kutusu yok");
            Assert.AreEqual(System.Math.Min(3, g.Reoccupations.Count), d.Events.Count, "Mars yokken en çok üç olay notu");
            Assert.AreEqual(g.Reoccupations.Last().Span, d.Events.Last().Span, "olay notları en yenisiyle biter");
            TestContext.WriteLine($"savunma kapalı tam harekât: n {g.Shifts}, S.Day {sim.S.Day}, karşı saldırı {sim.S.Counterattacks}, kapı anı V.{doorDay:000}, "
                + $"yeniden işgal {string.Join(" | ", g.Reoccupations.Select(e => e.Region + " " + e.From + "–" + e.To))}, olay notu {d.Events.Count}");
        }

        // ---------------------------------------------------------------- savunma açık (oyunun yolu)

        /// <summary>
        /// Savunma açık kartlı oyun (alarm her kapanış eşikte): ilk kanat bırakılır ("birak"), yeniden alınan kanadın kararı verilmez
        /// ("kendi"), üçüncüsünde savunma kaybedilir ("dustu"). Her sütun S.Hist'le tutar.
        /// </summary>
        [Test]
        public void DefenseOn_YieldAutoYieldAndLostDefense_GridMatchesHist()
        {
            var (sim, first) = FacilitySiegeDeskKit.NewSieged();
            Assert.IsTrue(sim.YieldSector().Ok, "siege_yield");
            FacilitySiegeDeskKit.Close(sim);

            FacilityDeskKit.StartFirst(sim);
            FacilityDeskKit.WinRaid(sim);
            FacilitySiegeDeskKit.Close(sim);
            Assert.IsTrue(sim.SiegeDecisionDue, "yeniden alınan kanat kuşatıldı");
            FacilitySiegeDeskKit.Close(sim);   // karar verilmedi: kendiliğinden bırakılır

            FacilityDeskKit.StartFirst(sim);
            FacilityDeskKit.WinRaid(sim);
            FacilitySiegeDeskKit.Close(sim);
            Assert.IsTrue(sim.SiegeDecisionDue, "üçüncü kuşatma");
            FacilitySiegeDeskKit.Defend(sim);
            FacilitySiegeDeskKit.PlayDefense(sim, hold: false);
            FacilitySiegeDeskKit.Close(sim);

            var outcomes = sim.Facility.Sieges.Select(e => e.Outcome).ToList();
            CollectionAssert.IsSubsetOf(new[] { "birak", "kendi", "dustu" }, outcomes, string.Join(",", outcomes));
            string before = Fingerprint(sim);
            var g = OccupationGridBuilder.Build(sim);
            Assert.AreEqual(before, Fingerprint(sim), "ızgara simülasyonu değiştirmez");
            Assert.AreEqual(sim.S.Day + 1, g.Shifts);
            AssertMatchesHist(sim, g);
        }

        /// <summary>
        /// FR3 (Ek 4 · E3 0b, FIN kartının fikstürü): gerçek komutlarla uzun harekât, Mars 3/3. n = 12/12'nin sütunu (46), ilk sütun
        /// hepsi işgal, son sütun hepsi özgür, satırlar ilk özgür kalış sırasıyla, bir yeniden işgal (Mars kutusu varken olay notu en sonuncu),
        /// kanatlar V.047 / V.049 / V.051; rapor ve ızgara kurulurken kayıt ve RNG değişmez.
        /// </summary>
        [Test]
        public void Fr3_MarsCampaign_N46_RowsByFirstFree_OneReoccupation_ThreeWings()
        {
            var fx = Ek4Fixtures.FR3();
            var sim = fx.Sim;
            Assert.AreEqual("silme", sim.S.Ending);
            string before = Fingerprint(sim);
            var g = OccupationGridBuilder.Build(sim);
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(before, Fingerprint(sim), "rapor ve ızgara kayıt, RNG ve durum değiştirmez");

            Assert.AreEqual(fx.LastRegionDay + 1, g.Shifts, "n = 12/12'yi getiren almanın sütunu");
            Assert.AreEqual(Ek4Fixtures.FinalLastDay + 1, g.Shifts, "FR3: 46 sütun");
            Assert.Less(g.Shifts, sim.S.Day + 1, "Mars vardiyaları ızgaraya girmez");
            AssertMatchesHist(sim, g);
            Assert.AreEqual(12, g.Rows.Count);
            Assert.IsTrue(g.Rows.All(r => !r.Free[0]), "ilk sütun hepsi işgal");
            Assert.IsTrue(g.Rows.All(r => r.Free[g.Shifts - 1]), "son sütun hepsi özgür");
            for (int i = 1; i < g.Rows.Count; i++) Assert.LessOrEqual(g.Rows[i - 1].FirstFree, g.Rows[i].FirstFree, "satırlar ilk özgür kalışa göre");
            Assert.GreaterOrEqual(g.Reoccupations.Count, 1, "FR3'te bir kanat bırakıldı");

            Assert.AreEqual(g.Shifts, d.GridShifts);
            Assert.IsTrue(d.GridVerified);
            Assert.AreEqual(1, d.Events.Count, "Mars kutusu varken en son yeniden işgal");
            Assert.AreEqual(g.Reoccupations.Last().Span, d.Events[0].Span);
            Assert.AreEqual(Loc.T("FİNAL · MARS"), d.MarsTitle);
            Assert.AreEqual(3, d.Wings.Count);
            Assert.IsTrue(d.Wings.All(w => w.Done));
            var marsDays = sim.S.RaidLog.Where(l => l.Success && l.Region == GameData.MarsId).Select(l => l.Day + 1).ToArray();
            CollectionAssert.AreEqual(marsDays, d.Wings.Select(w => w.Shift).ToArray(), "kanat = Mars baskınının vardiyası");
            Assert.AreEqual(Loc.F("KANAT {0} · V.{1:000} ✓", 1, marsDays[0]), d.Wings[0].Text);
            Assert.AreEqual(Loc.F("{0} · {1} ✓", sim.S.RaidLog.Count(l => l.Mode != Simulation.DefenseMode), sim.S.RaidLog.Count(l => l.Success && l.Mode != Simulation.DefenseMode)), d.Campaign[1].Value);
            Assert.AreEqual(Loc.F("{0}/{1}", 36, 36), d.Campaign[2].Value);
            Assert.AreEqual(Loc.T("İfşa (şalter çekilirken)"), d.Record2[2].Label, "Mars finalinde şalterdeki ifşa");
            Assert.AreEqual(FinalReportBuilder.MaxMoments, d.Moments.Count, "Mars olsa da altı an (Q9)");
            StringAssert.StartsWith(Loc.F("{0} · {1}", Loc.T("TEMİZ ZAFER"), Loc.F("{0}/{1} bölge", 12, 12)), d.ToneLine, "ton satırı tasarımın bileşimi");
            StringAssert.Contains(Loc.F("Mars {0}/3", 3), d.ToneLine);
            Assert.AreEqual("temiz", d.ToneKey);
        }

        /// <summary>
        /// Sütun sayısı kuralının 12/12'den sonraki düşüşü (kurulum: doğrudan yazılmış baskın ve kuşatma günlüğü ile S.Hist; komutla bu durum
        /// kurulamıyor, çünkü karar vardiyasında baskın emri verilmez ve "kabul" karşı saldırı üretmez). 36 sektör 0–35. günlerde alınır
        /// (12/12 36. sütunda), ilk kanat 37. günde bırakılır (38. sütun), 39. günde yeniden alınır (40. sütun): n = 40, aralık V.038–039.
        /// </summary>
        [Test]
        public void AfterAllFree_YieldThenRetake_NIsTheRetakeColumn_SpanInEvents()
        {
            var sim = FacilityDeskKit.New();
            Assert.IsTrue(sim.DefenseOn);
            var S = sim.S;
            var sectors = S.Liberation.Regions.SelectMany(r => r.Sectors).ToList();
            Assert.AreEqual(36, sectors.Count);
            S.RaidLog.Clear(); S.Hist.Clear();
            for (int i = 0; i < sectors.Count; i++)
                S.RaidLog.Add(new RaidLogEntry { Day = i, Region = sectors[i].Region, Success = true, SectorId = sectors[i].Id });
            var y = sectors[0];
            sim.Facility.Sieges.Add(new FacilitySiegeEntry { Sector = y.Id, Region = y.Region, Day = 36, Due = 37, Outcome = "birak", Closed = 37 });
            S.RaidLog.Add(new RaidLogEntry { Day = 39, Region = y.Region, Success = true, SectorId = y.Id });
            foreach (var s in sectors) s.Captured = true;
            S.Day = 41;
            for (int k = 1; k <= S.Day; k++)
            {
                int open = 36 - System.Math.Min(36, k) + (k >= 38 && k < 40 ? 1 : 0);
                S.Hist.Add(new HistPoint { Day = k, Real = Js.Round(100.0 * open / 36 * 10) / 10 });
            }
            Assert.IsTrue(sim.AllRegionsFree);

            var g = OccupationGridBuilder.Build(sim);
            Assert.AreEqual(40, g.Shifts, "n = yeniden almanın sütunu");
            AssertMatchesHist(sim, g);
            var ev = g.Reoccupations.Single();
            Assert.AreEqual((38, 39), (ev.From, ev.To));
            Assert.AreEqual(Loc.F("V.{0:000}–{1:000} yeniden işgal", 38, 39), ev.Span);
            Assert.AreEqual(DeskText.Upper(sim.RegionName(y.Region)), ev.Region);
            Assert.AreEqual(y.Region, g.Rows[0].Id, "ilk özgür bölge ilk satır");
            CollectionAssert.AreEqual(S.Liberation.Regions.Select(r => r.Id), g.Rows.Select(r => r.Id), "bölge sırası = ilk özgür kalış sırası (kurulum)");
            Assert.AreEqual(Loc.F("V.{0:000} yeniden işgal", 7), OccupationGridBuilder.Span(7, 7), "tek vardiyalık aralık");
        }

        /// <summary>Doğrudan yazılmış özgür durum (testlerin FreeAll'ı; baskın kaydı yok): n = S.Day + 1, son sütun bugünkü durumdan, öz denetim false, hata yok.</summary>
        [Test]
        public void FreeAllDirectWrite_NIsToday_LastColumnFromState_NotVerified_NoError()
        {
            var sim = KosDeskKit.New();
            KosDeskKit.CloseTo(sim, 4);
            foreach (var r in sim.S.Liberation.Regions) foreach (var s in r.Sectors) s.Captured = true;
            LogAssert.Expect(LogType.Warning, new Regex("OccupationGridBuilder"));
            var g = OccupationGridBuilder.Build(sim);
            Assert.AreEqual(sim.S.Day + 1, g.Shifts);
            Assert.IsFalse(g.Verified);
            Assert.IsTrue(g.Rows.All(r => r.Free[g.Shifts - 1]), "son sütun bugünkü durum");
            Assert.IsTrue(g.Rows.All(r => r.Free.Take(g.Shifts - 1).All(f => !f)), "önceki sütunlar baskın kaydından (alma yok)");
            Assert.IsEmpty(g.Reoccupations);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Kısa harekâtta ızgara yine en az bir sütun; özgür bölgesi olmayan satırlar bölge sırasıyla.</summary>
        [Test]
        public void FreshGame_OneColumn_RowsInRegionOrder()
        {
            var sim = KosDeskKit.New();
            var g = OccupationGridBuilder.Build(sim);
            Assert.AreEqual(1, g.Shifts);
            Assert.IsTrue(g.Verified, g.Mismatch);
            CollectionAssert.AreEqual(sim.S.Liberation.Regions.Select(r => r.Id), g.Rows.Select(r => r.Id));
            Assert.IsTrue(g.Rows.All(r => r.FirstFree == 0 && !r.Free[0]));
            Assert.IsEmpty(OccupationGridBuilder.Wings(sim), "son şalter çekilmeden Mars kutusu yok");
        }
    }
}
