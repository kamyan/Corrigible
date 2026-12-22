using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.ShelterEventKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Sığınağın sonları (biçim 17, aşama 5): ifşa kaynakları (tavansız), "konum çözüldü" vardiyası ve dusus, alarm ara bedeli,
    /// terk (eksik kadro sayacı ve acil grup), son şalter ve Mars finali (Docs/MARS-FINALI-TASARIMI.md: 12/12'ye kadar mühürlü,
    /// çekilince Mars açılır, finalde her kapanış İFŞA +1), zaferin tonu, son raporu, öncelik, gizlilik ve kayıt.
    /// Public durum yalnız kurulum için doğrudan yazılır; kayıt testleri yalnız komut kullanır.
    /// </summary>
    public class EndingTests
    {
        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        // ---------------------------------------------------------------- yardımcılar

        static int Alive(Simulation sim) => sim.Board.People.Count(p => p.Alive);

        /// <summary>Açlıkla boşalan sığınak: ilk aç kapanışta ayrılma, acil grup 3'ün altında; kapı olağan grup getirmez.</summary>
        static Balance Starve(int residents, Balance b = null)
        {
            b = b ?? Quiet();
            b.desertStreak = 1;
            b.boardStartResidents = residents;
            b.candidateEmergencyBelow = 3;
            return b;
        }

        /// <summary>Aç kapanış (erzak sıfırlanır).</summary>
        static void CloseHungry(Simulation sim)
        {
            sim.Shelter.Supplies = 0;
            Close(sim);
        }

        /// <summary>Tok kapanış.</summary>
        static void CloseFed(Simulation sim)
        {
            sim.Shelter.Supplies = 50;
            Close(sim);
        }

        /// <summary>
        /// On iki bölgenin sektörlerini geri alınmış sayar (kurulum, durum doğrudan); <paramref name="occupied"/> tutan sektörler işgalde
        /// kalır. Sunucu ödülü ve önlem öğrenmesi kurulmaz.
        /// </summary>
        static void FreeAll(Simulation sim, Func<LiberationSectorState, bool> occupied = null)
        {
            foreach (var s in sim.S.Liberation.Regions.SelectMany(r => r.Sectors))
                if (occupied == null || !occupied(s)) s.Captured = true;
        }

        /// <summary>
        /// Kartlı yolda zafer (Mars finali): on iki bölge özgür sayılır (<see cref="FreeAll"/>), son şalter çekilir (İFŞA ölçütü bu anı
        /// okur), Mars'ın ilk iki kanadı alınmış sayılır ve çekirdek baskını başarıyla çözülür. Vardiya kapanmaz (finalin İFŞA'sı artmaz).
        /// </summary>
        static void WinNow(Simulation sim)
        {
            FreeAll(sim);
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            foreach (var s in sim.S.Liberation.Mars.Sectors.Take(2)) s.Captured = true;
            Raid(sim, true);
            Assert.AreEqual("silme", sim.S.Ending);
        }

        /// <summary>Süren baskını kesin kazanır (<see cref="FacilityKit.WinRaid"/> gibi, yalnız komut ve tahta) ve sonucu döndürür.</summary>
        static ActResult WinRaidResult(Simulation sim)
        {
            for (int guard = 0; guard < 6 && !sim.RaidRoomsClosed; guard++)
            {
                var B = sim.OpenRaidRoom();
                FacilityKit.Calm(B);
                if (!B.Escape) FacilityKit.StartEscape(B);
                FacilityKit.ToGate(B);
                Assert.AreNotEqual("player", B.Phase, "ekip çıkınca oda biter: " + B.Room.Id);
                var ok = sim.AdvanceRaidRoom(sim.RaidRoomReport(B));
                Assert.IsTrue(ok.Ok, ok.Msg);
            }
            Assert.IsTrue(sim.RaidRoomsClosed, "oda zinciri bitmedi");
            var res = sim.ResolveRaid(sim.FacilityRaidResult());
            Assert.IsTrue(res.Ok, res.Msg);
            Assert.IsTrue(sim.S.RaidLog.Last().Success, "baskın kazanılmalı");
            return res;
        }

        /// <summary>
        /// On iki bölgeyi yalnız komutlarla özgürleştirir (<see cref="FacilityKit.CompleteRegion"/>; bekleyen sunucu ödülü hep tarif,
        /// her bölgeden sonra vardiya kapanır). Kartlı yolda 12/12 oyunu bitirmez.
        /// </summary>
        static void FreeAllByCommands(Simulation sim)
        {
            for (int guard = 0; guard < 2 * GameData.Regions.Length && !sim.AllRegionsFree; guard++)
            {
                FacilityKit.CompleteRegion(sim);
                FacilityKit.ChooseReward(sim);
                Close(sim);
            }
            Assert.IsTrue(sim.AllRegionsFree, "on iki bölge özgür olmadı");
        }

        static string Json(object o) => UnityEngine.JsonUtility.ToJson(o);

        /// <summary>Karşılaştırma için durum: sığınak (pano dahil), gün, son, güven, alarm ve RNG.</summary>
        static string State(Simulation s) => Json(s.Shelter) + "|" + s.S.Day + "|" + s.S.Ending + "|" + s.S.Trust + "|" + s.S.Alarm + "|" + s.S.Rng.State;

        static GameRecord RoundTrip(GameRecord rec) => UnityEngine.JsonUtility.FromJson<GameRecord>(UnityEngine.JsonUtility.ToJson(rec));

        // ---------------------------------------------------------------- ifşa

        /// <summary>İki kaynak ve sorgu: görmezden gelinen iz +1 (iki kâğıt), tamamlanan sabotaj +2, sorgu −1; günlükte kaynak ve kişi.</summary>
        [Test]
        public void Exposure_TwoSources_IgnoredTraceAndSabotage_LogCauseAndPerson()
        {
            var sim = Open("sabotaj");
            string id = sim.PendingShelterEvent.PersonId;
            Assert.AreEqual(4, sim.Shelter.Exposure, "iki yoksay + sabotaj");
            Decide(sim, "sorgula");
            Assert.AreEqual(3, sim.Shelter.Exposure);
            var steps = Log(sim, "ifsa").Select(l => l.Option + ":" + (l.PersonId == id ? "kisi" : l.PersonId) + ":" + l.Amount).ToArray();
            CollectionAssert.AreEqual(new[] { "iz:kisi:1", "ikinci_iz:kisi:1", "sabotaj:kisi:2", "sorgula:kisi:-1" }, steps);

            // Konvoy ve tecrit ifşaya dokunmaz
            sim = Open("iz");
            Decide(sim, "tecrit");
            Assert.AreEqual(0, sim.Shelter.Exposure);
            sim = Open("konvoy");
            Decide(sim, "kabul");
            Assert.AreEqual(0, sim.Shelter.Exposure);
            Assert.IsEmpty(Log(sim, "ifsa"));
        }

        /// <summary>
        /// Kararla eşiğe varılır (ikinci tur kararı): karar anında son yok; o vardiyanın kapanışı uyarır, uyarı iki vardiya sürer,
        /// sığınak ikinci kapanışta düşer. Fiş ve günlük kalan vardiyayı yazar.
        /// </summary>
        [Test]
        public void Exposure_ReachesThresholdByDecision_TwoWarningShifts_ThenFalls()
        {
            var sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            sim.Shelter.Exposure = 4;
            Assert.AreEqual(Loc.F("İfşa +{0}.", 1), Option(sim, "yoksay").Cost, "eşikten uzakken düz bedel");
            sim.Shelter.Exposure = 5;
            Assert.IsFalse(sim.LocationCompromised);
            Assert.AreEqual(Loc.F("İfşa +{0}: eşiğe ulaşır; kapanışta konum çözülür, {1} vardiyan kalır.", 1, 2), Option(sim, "yoksay").Cost,
                "adalet ilkesi (a): eşiğe vardıran karar kâğıtta söyler");
            Decide(sim, "yoksay");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.IsNull(sim.S.Ending, "karar anında son yok");
            Assert.IsFalse(sim.Shelter.FallPending, "uyarı kapanışta kurulur");
            Assert.IsTrue(sim.LocationCompromised, "eşikteki ifşa okunur");
            StringAssert.Contains("İFŞA · eşikte: bu kapanışta konum çözülür.", sim.BoardReceiptPreview);
            Assert.AreEqual(1, sim.Shelter.FallGrace, "kararla varılan eşik: bir ek uyarı vardiyası");
            Assert.AreEqual(2, sim.FallShiftsLeft);

            CloseTo(sim, "-");
            Assert.IsNull(sim.S.Ending, "eşiğe ulaşılan kapanışta harekât bitmez");
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.AreEqual(1, Log(sim, "konum").Count);
            Assert.AreEqual(2, Log(sim, "konum").Single().Amount, "günlük uyarının süresini yazar");
            Assert.AreEqual(2, sim.FallShiftsLeft);
            StringAssert.Contains(Loc.F("İFŞA · konum çözüldü: bu vardiya dahil {0} vardiya kaldı.", 2), sim.BoardReceiptPreview);

            Close(sim);
            Assert.IsNull(sim.S.Ending, "uyarının ilk kapanışı düşürmez");
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.AreEqual(0, sim.Shelter.FallGrace);
            Assert.AreEqual(1, sim.FallShiftsLeft);
            StringAssert.Contains("İFŞA · konum çözüldü: bu vardiya son vardiya.", sim.BoardReceiptPreview);

            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending, "ikinci kapanış düşürür");
            Assert.AreEqual(1, Log(sim, "konum").Count);

            // Süre Balance'tan: 1 iken eski kural (bir uyarı vardiyası)
            sim = Open("iz", b => { b.secondTraceGapMin = b.secondTraceGapMax = 20; b.exposureDecisionWarnShifts = 1; });
            sim.Shelter.Exposure = 5;
            Decide(sim, "yoksay");
            Assert.AreEqual(0, sim.Shelter.FallGrace);
            CloseTo(sim, "-");
            Assert.AreEqual(1, Log(sim, "konum").Single().Amount);
            StringAssert.Contains("İFŞA · konum çözüldü: bu vardiya son vardiya.", sim.BoardReceiptPreview);
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
        }

        /// <summary>
        /// Kararla varılan eşiğin uyarısı ikinci vardiyasında da sorguyla kalkar; ek süre sıfırlanır. Uyarı sürerken gelen sabotaj
        /// süreyi uzatmaz. (Sabotajın ifşası 0'a kurulur ki sorgu eşiğin altına indirebilsin.)
        /// </summary>
        [Test]
        public void Exposure_DecisionGrace_SecondWarningShift_InterrogationLifts_GraceResets()
        {
            var sim = Open("ikinci_iz", b => { b.interventionShifts = 1; b.exposureSabotage = 0; });
            sim.Shelter.Exposure = 5;
            Decide(sim, "yoksay");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.AreEqual(1, sim.Shelter.FallGrace);
            CloseTo(sim, "-");
            Assert.IsTrue(sim.Shelter.FallPending);
            CloseTo(sim, "sabotaj");
            Assert.IsNull(sim.S.Ending, "ilk uyarı kapanışı düşürmez");
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.AreEqual(0, sim.Shelter.FallGrace, "uyarı sürerken açılan sabotaj süreyi uzatmaz");
            Assert.AreEqual(1, sim.FallShiftsLeft);
            Assert.IsTrue(Option(sim, "sorgula").Open);
            Decide(sim, "sorgula");
            Assert.AreEqual(5, sim.Shelter.Exposure);
            Assert.IsFalse(sim.Shelter.FallPending, "uyarı ikinci vardiyasında da sorguyla kalkar");
            Assert.AreEqual(0, sim.Shelter.FallGrace);
            Assert.AreEqual(0, sim.FallShiftsLeft);
            Assert.AreEqual(1, Log(sim, "konum_kalkti").Count);
            Close(sim);
            Assert.IsNull(sim.S.Ending);
        }

        /// <summary>Sabotaj kapanışta eşiği doldurur: aynı kapanış uyarır (adım 6'dan sonra 7), sonraki kapanış düşürür.</summary>
        [Test]
        public void Exposure_ReachesThresholdBySabotageAtClosing_SameClosingWarns_NextFalls()
        {
            var sim = Open("ikinci_iz");
            sim.Shelter.Exposure = 3;
            Decide(sim, "yoksay");
            Assert.AreEqual(4, sim.Shelter.Exposure);
            for (int i = 0; i < sim.B.interventionShifts; i++) CloseTo(sim, "-");
            Assert.IsFalse(sim.Shelter.FallPending);
            CloseTo(sim, "sabotaj");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.IsTrue(sim.Shelter.FallPending, "sabotajın açıldığı kapanış uyarır");
            Assert.AreEqual(0, sim.Shelter.FallGrace, "sabotajla varılan eşikte bir vardiya kalır");
            Assert.AreEqual(1, Log(sim, "konum").Single().Amount);
            Assert.AreEqual(1, sim.FallShiftsLeft);
            Assert.IsNull(sim.S.Ending);
            Decide(sim, "sok");
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
        }

        /// <summary>
        /// Uyarı vardiyasında sorgu ifşayı eşiğin altına indirir: uyarı o anda kalkar (fiş satırı da), kapanışta
        /// düşüş yok.
        /// </summary>
        [Test]
        public void Exposure_InterrogationBelowThreshold_WarningLiftsAtOnce_NoFall()
        {
            var sim = Open("ikinci_iz");
            sim.Shelter.Exposure = 3;
            Decide(sim, "yoksay");
            for (int i = 0; i < sim.B.interventionShifts; i++) CloseTo(sim, "-");
            CloseTo(sim, "sabotaj");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.AreEqual(2, Log(sim, "ifsa").Last().Amount);
            Assert.IsTrue(sim.Shelter.FallPending);
            Decide(sim, "sorgula");
            Assert.AreEqual(5, sim.Shelter.Exposure);
            Assert.IsFalse(sim.Shelter.FallPending, "uyarı karar anında kalkar");
            Assert.IsFalse(sim.LocationCompromised);
            Assert.AreEqual(1, Log(sim, "konum_kalkti").Count);
            Assert.AreEqual(sim.S.Day, Log(sim, "konum_kalkti").Single().Shift);
            Assert.IsFalse(sim.BoardReceiptPreview.Contains("İFŞA"), "eşiğin altındayken fiş satırı yok");
            Close(sim);
            Assert.IsNull(sim.S.Ending);
            Assert.IsFalse(sim.Shelter.FallPending);
            Assert.AreEqual(1, Log(sim, "konum_kalkti").Count);

            // Eşik kapalıyken düşüş yok (sayaç yine tavansız)
            sim = Open("ikinci_iz", b => b.exposureThreshold = 0);
            sim.Shelter.Exposure = 4;
            Decide(sim, "yoksay");
            for (int i = 0; i < sim.B.interventionShifts; i++) CloseTo(sim, "-");
            CloseTo(sim, "sabotaj");
            Assert.AreEqual(7, sim.Shelter.Exposure);
            Assert.IsFalse(sim.Shelter.FallPending);
            Decide(sim, "sok");
            Close(sim);
            Assert.IsNull(sim.S.Ending);
        }

        /// <summary>
        /// İnceleme bulgusu (tavan): sayaç eşikte kırpılmaz. Eşikteki ifşaya gelen sabotaj da +2 yazar; sorgu onu eşiğin altına
        /// indiremez, düşüş gelir. Kırpma olsaydı ek bir kötü olay (sabotaj) sığınağı sorgu fırsatıyla kurtarırdı.
        /// </summary>
        [Test]
        public void Exposure_NoCeiling_SabotageAtTheThresholdNeverHelps()
        {
            var sim = Open("ikinci_iz", b => b.interventionShifts = 0);
            sim.Shelter.Exposure = 5;
            Decide(sim, "yoksay");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            CloseTo(sim, "sabotaj");
            Assert.AreEqual(8, sim.Shelter.Exposure, "tavan yok");
            Assert.AreEqual(2, Log(sim, "ifsa").Last().Amount);
            Assert.IsTrue(sim.Shelter.FallPending);
            Decide(sim, "sorgula");
            Assert.AreEqual(7, sim.Shelter.Exposure);
            Assert.IsTrue(sim.Shelter.FallPending, "hâlâ eşikte: uyarı sürer");
            Assert.IsTrue(sim.LocationCompromised);
            Assert.IsEmpty(Log(sim, "konum_kalkti"));
            // Eşiğe görmezden gelinen izle (kararla) varıldı: uyarı iki vardiya, sabotaj süreyi kısaltmaz
            Close(sim);
            Assert.IsNull(sim.S.Ending);
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            // Rapor gerçek değişimleri yazar (5'e kurulum günlükte yok)
            CollectionAssert.AreEqual(new[] { 1, 1, 2, -1 }, sim.EndReport.ExposureSteps.Select(x => x.Delta).ToArray());
        }

        /// <summary>
        /// İnceleme bulgusu (uyarı sonrası ikinci sabotaj): iki sızmacı, bütün izler görmezden gelinir. Birinin sabotajı ifşayı eşiğe
        /// taşır (uyarı), sorgu eşiğin altına indirir (uyarı kalkar); ertesi kapanışta ötekinin sabotajı eşiği yeniden aşar. Bu
        /// kapanış K4'e göre yalnız uyarır, düşürmez; düşüş bir sonraki kapanıştadır. Yalnız komutlar.
        /// </summary>
        [Test]
        public void Exposure_WarningLiftedByInterrogation_NextSabotageWarnsAgain_DoesNotFall()
        {
            var sim = New(Robots(Quiet(1), 1, 1));
            sim.B.interventionShifts = 2;
            string a = Admit(sim);
            Assert.AreEqual("-", Pending(sim));
            string c = Admit(sim, 0);
            ShutDoor(sim);
            Assert.AreEqual("iz", Pending(sim));
            Assert.AreEqual(a, sim.PendingShelterEvent.PersonId);
            Decide(sim, "yoksay");
            Assert.AreEqual(a, CloseTo(sim, "ikinci_iz").PersonId);
            sim.B.interventionShifts = 0;   // ikinci sızmacının sabotajı birinciden hemen sonra
            Decide(sim, "yoksay");
            Assert.AreEqual(c, CloseTo(sim, "iz").PersonId);
            Decide(sim, "yoksay");
            Assert.AreEqual(c, CloseTo(sim, "ikinci_iz").PersonId);
            Decide(sim, "yoksay");
            Assert.AreEqual(4, sim.Shelter.Exposure);

            Assert.AreEqual(a, CloseTo(sim, "sabotaj").PersonId);
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.IsTrue(sim.Shelter.FallPending);
            Decide(sim, "sorgula");
            Assert.AreEqual(5, sim.Shelter.Exposure);
            Assert.IsFalse(sim.Shelter.FallPending);

            Assert.AreEqual(c, CloseTo(sim, "sabotaj").PersonId);
            Assert.IsNull(sim.S.Ending, "sabotajla eşiğe varılan kapanış uyarır, düşürmez");
            Assert.AreEqual(7, sim.Shelter.Exposure);
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.AreEqual(2, Log(sim, "konum").Count);
            StringAssert.Contains("İFŞA · konum çözüldü: bu vardiya son vardiya.", sim.BoardReceiptPreview);
            // İkinci tur kararı: ilk sabotajcı sorguda olsa da sorgu tecrit yeri istemez; ama 7 → 6 eşiğin altına inmez
            Assert.IsTrue(Option(sim, "sorgula").Open, "sorgu tecrit yeri istemez");
            Decide(sim, "sorgula");
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.IsTrue(sim.Shelter.FallPending);
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
        }

        /// <summary>
        /// Uyarı vardiyasında son şalter çekilir ve çekirdek düşer: zafer (uyarı çekimi engellemez); şalterin çekildiği andaki ifşa ve
        /// izli sızmacı tonu belirler.
        /// </summary>
        [Test]
        public void Exposure_FinalRaidWinsDuringTheWarningShift()
        {
            var sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            sim.Shelter.Exposure = 5;
            Decide(sim, "yoksay");
            CloseTo(sim, "-");
            Assert.IsTrue(sim.Shelter.FallPending);
            WinNow(sim);
            Assert.AreEqual(6, sim.Shelter.SwitchExposure, "şalter uyarı vardiyasında çekildi");
            Assert.AreEqual("golgeli", sim.VictoryTone, "izi görülmüş, ortaya çıkmamış sızmacı içeride");
            sim.Board.People.First(p => p.Alive && sim.Admission.File(p.Id).Tier >= 0).Alive = false;
            Assert.AreEqual("bedelli", sim.VictoryTone, "sızmacı içeride değilse ifşa tonu bozar");
        }

        /// <summary>Ara bedel: ifşa 3 ve üstündeyken vardiya alarmı 0,5 fazla; olaylar kapalıyken ya da bedel 0'ken yok.</summary>
        [Test]
        public void Exposure_AlarmBonus_FromThreeOnly_EventsOffNone()
        {
            var sim = New(Quiet());
            Assert.AreEqual(0, sim.AlarmPerShift);
            sim.Shelter.Exposure = 2;
            Assert.AreEqual(0, sim.ExposureAlarmBonus);
            double before = sim.S.Alarm;
            Close(sim);
            Assert.AreEqual(before, sim.S.Alarm);

            sim.Shelter.Exposure = 3;
            Assert.AreEqual(0.5, sim.ExposureAlarmBonus);
            Assert.AreEqual(0.5, sim.AlarmPerShift, "bonus vardiya alarmının içinde (karartma tetiği de görür)");
            Close(sim);
            Assert.AreEqual(before + 0.5, sim.S.Alarm, 1e-9);

            var off = Quiet();
            off.shelterEventsEnabled = false;
            sim = New(off);
            sim.Shelter.Exposure = 5;
            Assert.AreEqual(0, sim.AlarmPerShift);

            var zero = Quiet();
            zero.exposureAlarmBonus = 0;
            sim = New(zero);
            sim.Shelter.Exposure = 5;
            Assert.AreEqual(0, sim.AlarmPerShift);
        }

        // ---------------------------------------------------------------- terk

        /// <summary>
        /// Ayrılmayla 3'ün altına inilen kapanışta acil grup gelir, sayaç 0; sonraki üç kapanış 1, 2, terk. Fiş sayacı bu kapanıştan
        /// sonraki değeriyle yazar (1/3, 2/3, 3/3 ve "sığınak boşalır").
        /// </summary>
        [Test]
        public void Abandon_StarvationBelowThree_EmergencyGroupStartsTheCount_ThirdClosingEnds()
        {
            var sim = New(Starve(3));
            CloseHungry(sim);
            Assert.AreEqual(3, Alive(sim), "kurucular kuruluş kapanışında ayrılmaz");
            CloseHungry(sim);
            Assert.AreEqual(2, Alive(sim));
            Assert.AreEqual(1, sim.Shelter.Deserted);
            Assert.IsTrue(sim.Admission.GroupEmergency);
            Assert.AreEqual(0, sim.Shelter.UnderstaffedStreak, "grup bu kapanışta geldi: sayım sonraki kapanışta başlar");
            Assert.AreEqual(sim.S.Day + 1, sim.Shelter.EmergencyDoorShift);
            Assert.IsTrue(sim.Shelter.DesertedSinceFull);
            Assert.IsTrue(sim.UnderstaffedCounting, "sayaç bu kapanışta işleyecek");
            Assert.AreEqual(1, sim.UnderstaffedAtClose);
            StringAssert.Contains("SIĞINAK EKSİK · 1/3.", sim.BoardReceiptPreview, "ilk eksik vardiya da fişte");

            CloseFed(sim);
            Assert.AreEqual(1, sim.Shelter.UnderstaffedStreak);
            StringAssert.Contains("SIĞINAK EKSİK · 2/3.", sim.BoardReceiptPreview);
            Assert.IsNull(sim.S.Ending);
            CloseFed(sim);
            Assert.AreEqual(2, sim.Shelter.UnderstaffedStreak);
            StringAssert.Contains("SIĞINAK EKSİK · 3/3: bu kapanışta sığınak boşalır.", sim.BoardReceiptPreview);
            Assert.IsNull(sim.S.Ending);
            CloseFed(sim);
            Assert.AreEqual(3, sim.Shelter.UnderstaffedStreak);
            Assert.AreEqual("terk", sim.S.Ending);
        }

        /// <summary>
        /// Varsayılan eşik (<c>candidateEmergencyBelow</c> 4, tek kip denge turu; öbür terk testleri 3'e sabitler): terk sayacı acil
        /// grupla aynı eşiği okur. Dört kişilik sığınakta tek açlık ayrılması kalanı üçe indirir ve sayım başlar; üçüncü kapanış terk.
        /// Eşik 3'te aynı kurulum (üç canlı) sayılmaz.
        /// </summary>
        [Test]
        public void Abandon_DefaultThreshold_ThreeLeftAfterDesertion_Counts_ThresholdThreeDoesNot()
        {
            Assert.AreEqual(4, new Balance().candidateEmergencyBelow);
            var b = Starve(4);
            b.candidateEmergencyBelow = new Balance().candidateEmergencyBelow;
            var sim = New(b);
            CloseHungry(sim);
            Assert.AreEqual(4, Alive(sim), "kurucular kuruluş kapanışında ayrılmaz");
            CloseHungry(sim);
            Assert.AreEqual(3, Alive(sim));
            Assert.IsTrue(sim.Admission.GroupEmergency, "üç canlı eşiğin altında: acil grup");
            Assert.IsTrue(sim.Shelter.DesertedSinceFull);
            Assert.IsTrue(sim.UnderstaffedCounting);
            CloseFed(sim);
            Assert.AreEqual(1, sim.Shelter.UnderstaffedStreak);
            CloseFed(sim);
            Assert.AreEqual(2, sim.Shelter.UnderstaffedStreak);
            Assert.IsNull(sim.S.Ending);
            CloseFed(sim);
            Assert.AreEqual("terk", sim.S.Ending);

            var three = New(Starve(4));
            CloseHungry(three);
            CloseHungry(three);
            Assert.AreEqual(3, Alive(three));
            Assert.IsFalse(three.Admission.GroupEmergency, "eşik 3: üç canlı eksik sayılmaz");
            Assert.IsFalse(three.UnderstaffedCounting);
            for (int i = 0; i < 4; i++) CloseFed(three);
            Assert.IsNull(three.S.Ending);
            Assert.AreEqual(0, three.Shelter.UnderstaffedStreak);
        }

        /// <summary>Vardiya acil grupla açıldıysa içinde aday alınsa da sayılır; canlı 3'e ulaşan kapanış sıfırlar.</summary>
        [Test]
        public void Abandon_TakingSomeoneButStillBelow_StillCounts_ReachingThreeResets()
        {
            var sim = New(Starve(3));
            CloseHungry(sim);
            CloseHungry(sim);
            CloseHungry(sim);
            Assert.AreEqual(1, Alive(sim));
            Assert.AreEqual(1, sim.Shelter.UnderstaffedStreak);
            Assert.IsTrue(sim.Admission.GroupEmergency);
            Assert.IsTrue(sim.ChooseCandidate(sim.Admission.Group[0].Resident.Id).Ok);
            Assert.AreEqual(2, Alive(sim));
            CloseFed(sim);
            Assert.AreEqual(2, sim.Shelter.UnderstaffedStreak, "aday alındı ama canlı hâlâ 3'ün altında");
            Assert.IsNull(sim.S.Ending);
            Assert.IsTrue(sim.Admission.GroupEmergency, "yeni acil grup");
            Assert.IsTrue(sim.ChooseCandidate(sim.Admission.Group[0].Resident.Id).Ok);
            Assert.AreEqual(3, Alive(sim));
            Assert.IsFalse(sim.UnderstaffedCounting, "canlı 3: sayaç bu kapanışta sıfırlanacak");
            Assert.IsFalse(sim.BoardReceiptPreview.Contains("SIĞINAK EKSİK"));
            CloseFed(sim);
            Assert.AreEqual(0, sim.Shelter.UnderstaffedStreak, "3 ve üstüyle kapanan vardiya sıfırlar");
            Assert.IsFalse(sim.Shelter.DesertedSinceFull, "ayrılma dönemi de kapanır");
            Assert.IsNull(sim.S.Ending);
        }

        /// <summary>Soru 6 varsayılanı: yalnız ölümlerle 3'ün altına inen, ayrılma yaşamamış sığınak kendiliğinden bitmez.</summary>
        [Test]
        public void Abandon_DeathsOnlyBelowThree_NeverEnds()
        {
            var b = Quiet();
            b.boardStartResidents = 4;
            b.candidateEmergencyBelow = 3;
            var sim = New(b);
            Raid(sim, false, 1, 1, 0);
            Assert.AreEqual(2, Alive(sim));
            for (int i = 0; i < 10; i++)
            {
                CloseFed(sim);
                Assert.IsNull(sim.S.Ending);
                Assert.AreEqual(0, sim.Shelter.UnderstaffedStreak);
                Assert.IsTrue(sim.Admission.GroupEmergency, "acil grup kapıda");
            }
            Assert.AreEqual(0, sim.Shelter.Deserted);
        }

        /// <summary>
        /// İnceleme bulgusu (eski ayrılma): harekâtın başında bir kişi açlıktan ayrılır ama sığınak tam kadroyla kapanır; çok sonra
        /// yalnız ölümlerle 3'ün altına iner. Terk işlemez (soru 6): ayrılma o eksik kadro döneminde yaşanmadı.
        /// </summary>
        [Test]
        public void Abandon_OldDesertion_ThenDeathsBelowThree_NeverEnds()
        {
            var sim = New(Starve(5));
            CloseFed(sim);
            CloseHungry(sim);
            Assert.AreEqual(4, Alive(sim));
            Assert.AreEqual(1, sim.Shelter.Deserted);
            Assert.IsFalse(sim.Shelter.DesertedSinceFull, "canlı 4 ile kapandı: ayrılma dönemi kapandı");
            for (int i = 0; i < 6; i++) CloseFed(sim);
            Raid(sim, false, 1, 1, 0);
            Assert.AreEqual(2, Alive(sim));
            for (int i = 0; i < 6; i++)
            {
                CloseFed(sim);
                Assert.IsNull(sim.S.Ending);
                Assert.IsTrue(sim.Admission.GroupEmergency);
                Assert.AreEqual(0, sim.Shelter.UnderstaffedStreak);
                Assert.IsFalse(sim.UnderstaffedCounting);
            }

            // Bu eksik dönemde yeni bir açlık ayrılması sayımı başlatır
            CloseHungry(sim);
            Assert.AreEqual(1, Alive(sim));
            Assert.IsTrue(sim.Shelter.DesertedSinceFull);
            Assert.IsTrue(sim.UnderstaffedCounting);
            sim.Shelter.Supplies = 50;
            for (int i = 0; i < 3 && sim.S.Ending == null; i++) CloseFed(sim);
            Assert.AreEqual("terk", sim.S.Ending);
        }

        /// <summary>Olağan grupla açılan vardiya sayacı tutar (sıfırlamaz, artırmaz); acil grup dönünce sayım sürer.</summary>
        [Test]
        public void Abandon_NormalGroupAtTheDoor_HoldsTheCount()
        {
            var sim = New(Starve(3));
            CloseHungry(sim);
            CloseHungry(sim);
            CloseFed(sim);
            Assert.AreEqual(1, sim.Shelter.UnderstaffedStreak);
            // Vardiya kapıda olağan grupla açılmış gibi (public kapı durumu)
            sim.Admission.GroupEmergency = false;
            sim.Shelter.EmergencyDoorShift = -1;
            CloseFed(sim);
            Assert.AreEqual(1, sim.Shelter.UnderstaffedStreak, "tutulur");
            Assert.IsNull(sim.S.Ending);
            Assert.IsTrue(sim.Admission.GroupEmergency, "bekleme bitti, acil grup geldi");
            CloseFed(sim);
            Assert.AreEqual(2, sim.Shelter.UnderstaffedStreak);
            CloseFed(sim);
            Assert.AreEqual("terk", sim.S.Ending);

            // Terk kapalıyken sayaç işler, son gelmez
            var b = Starve(3);
            b.abandonUnderstaffedShifts = 0;
            sim = New(b);
            CloseHungry(sim);
            CloseHungry(sim);
            for (int i = 0; i < 5; i++) CloseFed(sim);
            Assert.AreEqual(5, sim.Shelter.UnderstaffedStreak);
            Assert.IsNull(sim.S.Ending);
        }

        // ---------------------------------------------------------------- öncelik

        [Test]
        public void Endings_Priority_SameClosing()
        {
            // topluluk > dusus
            var sim = New(Quiet());
            sim.Shelter.Exposure = 6;
            sim.Shelter.FallPending = true;
            foreach (var p in sim.Board.People) p.Alive = false;
            Close(sim);
            Assert.AreEqual("topluluk", sim.S.Ending);

            // dusus > terk
            sim = New(Starve(3));
            CloseHungry(sim);
            CloseHungry(sim);
            CloseFed(sim);
            CloseFed(sim);
            Assert.AreEqual(2, sim.Shelter.UnderstaffedStreak);
            sim.Shelter.Exposure = 6;
            sim.Shelter.FallPending = true;
            CloseFed(sim);
            Assert.AreEqual(3, sim.Shelter.UnderstaffedStreak, "sayaç sonlardan önce güncellenir");
            Assert.AreEqual("dusus", sim.S.Ending);

            // terk kapanışında alarm adımı işlemez: dagilma ve karşı saldırı gelmez
            sim = New(Starve(3));
            CloseHungry(sim);
            CloseHungry(sim);
            CloseFed(sim);
            CloseFed(sim);
            sim.B.liberationAlarmPerShift = 50;
            sim.S.Trust = 1;
            double alarm = sim.S.Alarm;
            CloseFed(sim);
            Assert.AreEqual("terk", sim.S.Ending);
            Assert.AreEqual(alarm, sim.S.Alarm);
            Assert.AreEqual(0, sim.S.Counterattacks);
        }

        // ---------------------------------------------------------------- son şalter ve Mars finali

        static string Sealed(int free) => Loc.F("Şalter mühürlü: on iki bölge özgür olunca açılır ({0}/{1}).", free, GameData.Regions.Length);

        /// <summary>
        /// Şalter harekât boyunca mühürlüdür (gerekçe n/12 yazar; en az vardiya yok) ve süren baskın engeldir. On ikinci bölgeyi
        /// özgürleştiren baskın kartlı yolda oyunu bitirmez: mühür kırılır, bölgenin sunucu ödülü bekler ve önce o seçilir. Kilitli plan
        /// ve basılmış fiş engel değildir. Çekim RNG çekmez, "last_switch" kaydını yazar, oyunu bitirmez ve Mars'ı açar (harekât bölgesi
        /// Mars, sırayla üç kanat; çekildiği gün ve İFŞA yazılır). İkinci çekim reddedilir. Eski oda yolunda şalter yok.
        /// </summary>
        [Test]
        public void LastSwitch_SealedUntilTwelveRegions_RaidBlocks_PullOpensMars_OnceOnly()
        {
            var sim = New(Quiet());
            Assert.IsTrue(sim.FinalPath);
            Assert.IsFalse(sim.AllRegionsFree);
            Assert.IsFalse(sim.MarsOpen);
            Assert.IsNull(sim.LiberationRegion(GameData.MarsId), "şalter çekilmeden Mars yok");
            Assert.IsNull(sim.LiberationSector("mars_1"));
            Assert.AreEqual(-1, sim.Shelter.SwitchShift);
            int commands = sim.Record.commands.Count;
            var early = sim.PullLastSwitch();
            Assert.IsFalse(early.Ok);
            Assert.AreEqual(Sealed(0), early.Msg);
            Assert.AreEqual(commands, sim.Record.commands.Count, "başarısız çağrı kayda yazılmaz");
            for (int i = 0; i < 6; i++) Close(sim);
            Assert.AreEqual(Sealed(0), sim.LastSwitchCheck(), "en az vardiya yok: mühür yalnız bölgelere bağlı");

            // 11/12: bulunulan bölge işgalde; tamamlanmamış bölge sayılmaz
            string current = sim.S.Liberation.CurrentRegion;
            FreeAll(sim, s => s.Region == current);
            Assert.AreEqual(Sealed(GameData.Regions.Length - 1), sim.LastSwitchCheck());
            FreeAll(sim, s => s.Region == current && s.Index == 2);
            Assert.AreEqual(Sealed(GameData.Regions.Length - 1), sim.LastSwitchCheck(), "bölge tamamlanmadan sayılmaz");

            // On ikinci bölgenin son baskını: sürerken engel; kazanılınca oyun bitmez, mühür kırılır
            FillSquad(sim);
            StartRaid(sim);
            Assert.AreEqual(Loc.T("Baskın sürüyor."), sim.LastSwitchCheck());
            Assert.IsFalse(sim.PullLastSwitch().Ok);
            var won = WinRaidResult(sim);
            Assert.AreEqual(Loc.F("{0} özgür. On iki bölge özgür: son şalterin mührü kırıldı.", sim.RegionName(current)), won.Msg);
            Assert.IsNull(sim.S.Ending, "kartlı yolda 12/12 oyunu bitirmez");
            Assert.IsTrue(sim.AllRegionsFree);
            Assert.IsFalse(sim.MarsOpen, "mühür kırıldı ama şalter çekilmedi");
            Assert.IsTrue(sim.S.Moments.Any(m => m.Kind == "good" && m.Text == Loc.T("On iki bölge özgür: son şalterin mührü kırıldı.")));
            Assert.AreEqual(current, sim.Facility.PendingReward, "on ikinci bölgenin sunucu ödülü her bölge gibi bekler");
            Assert.AreEqual(Loc.T("Önce sunucu ödülünü seç: tarif ya da kazanım."), sim.LastSwitchCheck());
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            Assert.IsNull(sim.LastSwitchCheck(), "baskından sonra da çekilebilir");
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsNull(sim.LastSwitchCheck(), "fiş basıldıktan sonra da");

            sim.Shelter.Exposure = 2;
            uint rng = sim.S.Rng.State;
            commands = sim.Record.commands.Count;
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            Assert.AreEqual(Loc.T("Son şalter çekildi: bağlantı emri damgalandı. Mars'ta son YZ uyandı."), pulled.Msg);
            Assert.AreEqual(rng, sim.S.Rng.State, "çekim yok");
            Assert.IsNull(sim.S.Ending, "şalter oyunu bitirmez; finali açar");
            Assert.AreEqual(commands + 1, sim.Record.commands.Count);
            Assert.AreEqual("last_switch", sim.Record.commands.Last().kind);
            Assert.AreEqual(sim.S.Day, sim.Record.commands.Last().day);
            Assert.AreEqual(sim.S.Day, sim.Shelter.SwitchShift);
            Assert.AreEqual(2, sim.Shelter.SwitchExposure);
            Assert.AreEqual(2, sim.Shelter.Exposure, "çekimin kendisi İFŞA yazmaz");
            Assert.IsTrue(sim.S.Moments.Any(m => m.Kind == "good" && m.Text == Loc.T("Son şalter çekildi: hat açıldı, LODESTAR uyandı.")));

            Assert.IsTrue(sim.MarsOpen);
            Assert.AreEqual(GameData.MarsId, sim.S.Liberation.CurrentRegion, "harekât bölgesi Mars");
            var mars = sim.LiberationRegion(GameData.MarsId);
            Assert.AreSame(sim.S.Liberation.Mars, mars);
            CollectionAssert.AreEqual(new[] { "mars_1", "mars_2", "mars_3" }, mars.Sectors.Select(s => s.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "loot", "loot", "server" }, mars.Sectors.Select(s => s.MissionKind).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, mars.Sectors.Select(s => s.Index).ToArray());
            Assert.IsTrue(mars.Sectors.All(s => !s.Captured && s.Region == GameData.MarsId));
            CollectionAssert.AreEqual(new[] { Loc.T("Yaşam halkası"), Loc.T("Reaktör modülü"), Loc.T("Çekirdek modülü") },
                mars.Sectors.Select(s => s.Name).ToArray());
            Assert.AreSame(mars.Sectors[0], sim.LiberationSector("mars_1"));
            Assert.AreEqual("mars_1", sim.NextLiberationSector(GameData.MarsId).Id);
            Assert.AreEqual(0, sim.MarsWingsTaken);
            Assert.AreEqual(GameData.Regions.Length, sim.S.Liberation.Regions.Count, "Mars on iki bölgeye girmez");
            Assert.IsTrue(sim.AllRegionsFree);

            var again = sim.PullLastSwitch();
            Assert.IsFalse(again.Ok);
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), again.Msg);
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), sim.LastSwitchCheck());
            Assert.AreEqual(commands + 1, sim.Record.commands.Count, "tek kez işlenir");

            // Açık olay ve olaylar kapalı oyun engel değildir; eski oda yolunda şalter yok
            sim = New(For("konvoy"));
            Arrange(sim, "konvoy");
            CloseTo(sim, "konvoy");
            FreeAll(sim);
            Assert.IsNull(sim.LastSwitchCheck());
            var off = Quiet();
            off.shelterEventsEnabled = false;
            sim = New(off);
            FreeAll(sim);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.IsTrue(sim.MarsOpen);
            var legacy = LegacySimulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            Assert.IsFalse(legacy.FinalPath);
            Assert.AreEqual(Loc.T("Bu kayıtta son şalter yok."), legacy.LastSwitchCheck());
            Assert.IsFalse(legacy.PullLastSwitch().Ok);
            Assert.IsNull(legacy.EndReport);
            Assert.IsNull(legacy.VictoryTone);
        }

        /// <summary>
        /// 12/12'de bekleyen kuşatma kararı ve seçilmemiş sunucu ödülü şalteri tutar (kuşatma önce gelir). Kuşatma 12/12'den önce kurulur
        /// (sonra alarm donar) ve kanat karar verilene dek alınmış sayılır; bırakılan kanat şalteri yeniden mühürler (11/12).
        /// </summary>
        [Test]
        public void LastSwitch_PendingSiegeAndServerReward_Block()
        {
            var sim = New(Quiet());
            string last = sim.S.Liberation.Regions.Last().Sectors.Last().Id;
            FreeAll(sim, s => s.Id == last);
            var siege = FacilityKit.ForceSiege(sim);
            Assert.AreNotEqual(last, siege.Sector);
            FreeAll(sim);
            Assert.IsTrue(sim.AllRegionsFree, "kuşatılan kanat karar verilene dek alınmış sayılır");
            sim.Facility.PendingReward = Simulation.HQ;
            Assert.AreEqual(Loc.T("Önce karşı saldırıya karar ver: savun ya da bırak."), sim.LastSwitchCheck(), "kuşatma ödülden önce");
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            Assert.AreEqual(Loc.T("Önce karşı saldırıya karar ver: savun ya da bırak."), sim.LastSwitchCheck());
            int commands = sim.Record.commands.Count;
            Assert.IsFalse(sim.PullLastSwitch().Ok);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.IsFalse(sim.MarsOpen);
            var yielded = sim.YieldSector();
            Assert.IsTrue(yielded.Ok, yielded.Msg);
            Assert.IsFalse(sim.LiberationSector(siege.Sector).Captured);
            Assert.IsFalse(sim.AllRegionsFree);
            Assert.AreEqual(Sealed(GameData.Regions.Length - 1), sim.LastSwitchCheck(), "bırakılan kanat şalteri yeniden mühürler");

            // Seçilmemiş sunucu ödülü
            sim = New(Quiet());
            FreeAll(sim);
            sim.Facility.PendingReward = Simulation.HQ;
            Assert.AreEqual(Loc.T("Önce sunucu ödülünü seç: tarif ya da kazanım."), sim.LastSwitchCheck());
            Assert.IsFalse(sim.PullLastSwitch().Ok);
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            Assert.IsNull(sim.LastSwitchCheck());
            Assert.IsTrue(sim.PullLastSwitch().Ok);
        }

        /// <summary>
        /// Final açıkken her vardiya kapanışı İFŞA'yı <c>finalExposurePerShift</c> (1) artırır (neden "mars"). Eşiğe varan kapanış bugünkü
        /// "konum çözüldü" uyarısını kurar (sabotaj değil: kararla varılan eşik gibi iki vardiya), süre bitince sığınak düşer. Şalterin
        /// çekildiği andaki İFŞA değişmez; son raporu adımları ve çekildiği günü yazar.
        /// </summary>
        [Test]
        public void Final_ExposureRisesEachClosing_WarningThenFall()
        {
            var sim = New(Quiet());
            FreeAll(sim);
            sim.Shelter.Exposure = 4;
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            int pulledAt = sim.S.Day;
            Assert.AreEqual(4, sim.Shelter.SwitchExposure);
            Assert.AreEqual(1, sim.B.finalExposurePerShift);

            Close(sim);
            Assert.AreEqual(5, sim.Shelter.Exposure);
            var step = Log(sim, "ifsa").Last();
            Assert.AreEqual("mars", step.Option);
            Assert.AreEqual(1, step.Amount);
            Assert.AreEqual(sim.S.Day, step.Shift);
            Assert.IsFalse(sim.Shelter.FallPending);

            Close(sim);
            Assert.AreEqual(6, sim.Shelter.Exposure);
            Assert.IsNull(sim.S.Ending, "eşiğe varan kapanış uyarır, düşürmez");
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.AreEqual(2, Log(sim, "konum").Single().Amount, "kararla varılan eşik gibi iki vardiya");
            Assert.AreEqual(2, sim.FallShiftsLeft);

            Close(sim);
            Assert.AreEqual(7, sim.Shelter.Exposure);
            Assert.IsNull(sim.S.Ending, "uyarının ilk kapanışı düşürmez");
            Assert.AreEqual(1, sim.FallShiftsLeft);

            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            Assert.AreEqual(8, sim.Shelter.Exposure);
            Assert.AreEqual(4, sim.Shelter.SwitchExposure, "çekildiği andaki İFŞA değişmez");
            var r = sim.EndReport;
            Assert.AreEqual("dusus", r.Ending);
            Assert.IsNull(r.Tone);
            Assert.AreEqual(0, r.FinalWings);
            Assert.AreEqual(pulledAt, r.SwitchShift);
            CollectionAssert.AreEqual(new[] { "mars:1", "mars:1", "mars:1", "mars:1" }, r.ExposureSteps.Select(x => x.Cause + ":" + x.Delta).ToArray());
        }

        /// <summary>
        /// Şalter çekilmeden kapanış İFŞA'yı artırmaz: harekât boyunca da 12/12'de de (mühür kırık, şalter çekilmemiş). 12/12'de alarm donar:
        /// eşikteki alarm kuşatma kurmaz (final açıkken de). Çekimden sonraki ilk kapanış artırır; olaylar kapalıyken final İFŞA yazmaz.
        /// </summary>
        [Test]
        public void Final_Exposure_DoesNotRiseBeforeThePull_AlarmFrozenAtTwelve()
        {
            var sim = New(Quiet());
            for (int i = 0; i < 3; i++) Close(sim);
            Assert.AreEqual(0, sim.Shelter.Exposure);
            FreeAll(sim);
            for (int i = 0; i < 3; i++) Close(sim);
            Assert.AreEqual(0, sim.Shelter.Exposure, "mühür kırık ama şalter çekilmedi");
            Assert.IsEmpty(Log(sim, "ifsa"));
            Assert.IsNull(sim.S.Ending);
            Assert.AreEqual(-1, sim.Shelter.SwitchShift);

            int counterattacks = sim.S.Counterattacks;
            sim.S.Alarm = sim.B.liberationAlarmThreshold;
            Close(sim);
            Assert.IsNull(sim.PendingSiege, "12/12'de alarm donar: kuşatma yok");
            Assert.AreEqual(counterattacks, sim.S.Counterattacks);
            Assert.IsTrue(sim.AllRegionsFree);

            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.AreEqual(0, sim.Shelter.Exposure);
            Close(sim);
            Assert.AreEqual(1, sim.Shelter.Exposure, "çekimden sonraki ilk kapanış");
            Assert.AreEqual("mars", Log(sim, "ifsa").Single().Option);
            Assert.IsNull(sim.PendingSiege, "final açıkken de alarm donuk");
            Assert.AreEqual(counterattacks, sim.S.Counterattacks);

            var off = Quiet();
            off.shelterEventsEnabled = false;
            sim = New(off);
            FreeAll(sim);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            for (int i = 0; i < 8; i++) Close(sim);
            Assert.AreEqual(0, sim.Shelter.Exposure, "olaylar kapalıyken final İFŞA yazmaz");
            Assert.IsNull(sim.S.Ending);
        }

        // ---------------------------------------------------------------- zaferin tonu

        /// <summary>
        /// İkinci tur kararı: temiz zaferin ölüm sınırı harekât uzunluğuyla büyür: <c>victoryCleanMaxDeaths</c> +
        /// VARDİYA ÷ <c>victoryCleanDeathShifts</c>. Varsayılan taban 0, her 15 vardiyada +1 (aşama 8 ölçümü): 30–44. vardiyada 2,
        /// 45–59'da 3; hedef uzunluk (35–45) bir basamağı da kapsar. Satırın sınırı da onu yazar. Sıfırken sınır sabit.
        /// </summary>
        [Test]
        public void VictoryTone_DeathLimit_ScalesWithCampaignLength()
        {
            Simulation At(int shift, int deaths, Action<Balance> tune = null)
            {
                var b = Quiet();
                tune?.Invoke(b);
                var s = New(b);
                while (s.S.Day + 1 < shift) CloseFed(s);
                foreach (var p in s.Board.People.Skip(4).Take(deaths)) p.Alive = false;
                WinNow(s);
                return s;
            }
            var sim = At(1, 0);
            Assert.AreEqual(0, sim.EndReport.Criteria[1].Limit, "1. vardiyada taban sınır 0");
            Assert.AreEqual("temiz", sim.VictoryTone);
            Assert.AreEqual("bedelli", At(1, 1).VictoryTone);
            Assert.AreEqual(1, At(15, 1).EndReport.Criteria[1].Limit, "sınır 15. vardiyada artar");
            Assert.AreEqual("temiz", At(15, 1).VictoryTone);
            sim = At(14, 1);
            Assert.AreEqual(0, sim.EndReport.Criteria[1].Limit);
            Assert.AreEqual("bedelli", sim.VictoryTone);
            sim = At(30, 2);
            Assert.AreEqual(30, sim.S.Day + 1);
            Assert.AreEqual(30 / 15, sim.EndReport.Criteria[1].Limit, "30. vardiyada 0 + 2");
            Assert.AreEqual("temiz", sim.VictoryTone);
            Assert.AreEqual("bedelli", At(30, 3).VictoryTone);
            sim = At(30, 4, b => { b.victoryCleanMaxDeaths = 2; b.victoryCleanDeathShifts = 20; });
            Assert.AreEqual(3, sim.EndReport.Criteria[1].Limit, "taban 2, her 20 vardiyada +1");
            Assert.AreEqual("bedelli", sim.VictoryTone);
            Assert.IsFalse(sim.EndReport.Criteria[1].Met);
            sim = At(30, 3, b => { b.victoryCleanMaxDeaths = 2; b.victoryCleanDeathShifts = 0; });
            Assert.AreEqual(2, sim.EndReport.Criteria[1].Limit, "sıfır: sabit sınır");
            Assert.AreEqual("bedelli", sim.VictoryTone);
        }

        /// <summary>
        /// İkinci tur kararı: gölgeli yalnız izi görmezden gelinmiş ve ortaya çıkmamış sızmacıda. İzi araştırılmış (tecrit, bulgu yok)
        /// sızmacı gölgelemez; eşik Balance'ta (iki görmezden gelinmiş iz istenince tek iz gölgelemez).
        /// </summary>
        [Test]
        public void VictoryTone_Shadow_OnlyAnIgnoredTraceShadows()
        {
            var sim = Open("iz", b => { b.secondTraceGapMin = b.secondTraceGapMax = 20; b.isolationFindChance = 0; });
            string id = sim.PendingShelterEvent.PersonId;
            Decide(sim, "tecrit");
            for (int i = 0; i < sim.B.isolationShifts; i++) CloseTo(sim, "-");
            Assert.AreEqual(1, Log(sim, "bulgu_yok").Count, "tecrit bulgu vermedi");
            Assert.IsFalse(sim.Board.Person(id).Isolated);
            WinNow(sim);
            Assert.AreEqual("temiz", sim.VictoryTone, "araştırılmış iz gölgelemez");
            Assert.IsTrue(sim.EndReport.Criteria[0].Met);
            var hidden = sim.EndReport.Hidden.Single();
            Assert.AreEqual(id, hidden.Id);
            Assert.AreEqual(1, hidden.Clues);
            Assert.AreEqual(0, hidden.IgnoredTraces);

            sim = Open("iz", b => { b.secondTraceGapMin = b.secondTraceGapMax = 20; b.victoryShadowIgnoredTraces = 2; });
            Decide(sim, "yoksay");
            sim.Shelter.Exposure = 0;
            WinNow(sim);
            Assert.AreEqual("temiz", sim.VictoryTone, "eşik 2 iken tek görmezden gelinmiş iz gölgelemez");
            Assert.AreEqual(1, sim.EndReport.Hidden.Single().IgnoredTraces);

            sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            Decide(sim, "yoksay");
            WinNow(sim);
            Assert.AreEqual("golgeli", sim.VictoryTone, "varsayılan: tek görmezden gelinmiş iz gölgeler");
        }

        [Test]
        public void VictoryTone_ThreeTones_RowByRow()
        {
            // Ölüm satırı burada sabit sınırla (2) sınanır; harekât uzunluğuyla ölçeklenmesi VictoryTone_DeathLimit_ScalesWithCampaignLength'te
            Balance Fixed() { var b = Quiet(); b.victoryCleanMaxDeaths = 2; b.victoryCleanDeathShifts = 0; return b; }
            var sim = New(Fixed());
            WinNow(sim);
            Assert.AreEqual("temiz", sim.VictoryTone);
            var rows = sim.EndReport.Criteria;
            CollectionAssert.AreEqual(new[] { "golge", "olum", "aclik", "ifsa", "guven" }, rows.Select(r => r.Id).ToArray());
            Assert.IsTrue(rows.All(r => r.Met));

            // Her ölçüt tek başına bozulunca bedelli; satır "tutmadı" der
            void Costly(int row, Action<Simulation> arrange)
            {
                var s = New(Fixed());
                arrange(s);
                WinNow(s);
                Assert.AreEqual("bedelli", s.VictoryTone, rows[row].Id);
                var criteria = s.EndReport.Criteria;
                for (int i = 0; i < criteria.Count; i++) Assert.AreEqual(i != row, criteria[i].Met, criteria[i].Id);
                Assert.AreEqual("bedelli", s.EndReport.Tone);
            }
            Costly(1, s => { foreach (var p in s.Board.People.Skip(4).Take(3)) p.Alive = false; });
            Costly(2, s => s.Shelter.Deserted = 1);
            Costly(3, s => s.Shelter.Exposure = 3);
            Costly(4, s => s.Shelter.MinTrust = 4);

            // Ölüm 2 ve ifşa 2 temizdir (sınır dahil)
            sim = New(Fixed());
            foreach (var p in sim.Board.People.Skip(4).Take(2)) p.Alive = false;
            sim.Shelter.Exposure = 2;
            WinNow(sim);
            Assert.AreEqual("temiz", sim.VictoryTone);

            // Güven harekât boyunca izlenir: sivil bedelle düşüp sonra geri çıkması temizliği bozar
            sim = New(Quiet());
            Assert.AreEqual(sim.S.Trust, sim.Shelter.MinTrust, "başlangıç güveni");
            FillSquad(sim);
            StartRaid(sim);
            // Kayıpsız geri çekilme; emrin ilk odasında (Ek5-A2: kanadın tek odası) güvenin üç fazlası kadar sivil kırıldı (test düzeni)
            int costly = sim.S.Trust - 3;
            FacilityKit.ResolveRaid(sim, false, null, null, B => { if (FacilityKit.IsFirstRoom(B) && !B.Escape) B.Collateral = costly; });
            int low = sim.S.Trust;
            Assert.Less(low, sim.B.victoryCleanMinTrust);
            Assert.AreEqual(low, sim.Shelter.MinTrust);
            sim.S.Trust = sim.TrustMax;
            Close(sim);
            WinNow(sim);
            Assert.AreEqual("bedelli", sim.VictoryTone);
            Assert.IsFalse(sim.EndReport.Criteria[4].Met);
            Assert.AreEqual(low, sim.EndReport.Criteria[4].Value);

            // İzli ve ortaya çıkmamış sızmacı içerideyken gölgeli
            sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            Decide(sim, "yoksay");
            string infiltrator = Log(sim, "iz").Single().PersonId;
            WinNow(sim);
            Assert.AreEqual("golgeli", sim.VictoryTone);
            Assert.IsFalse(sim.EndReport.Criteria[0].Met);
            Assert.AreEqual(1, sim.EndReport.Criteria[0].Value);
            var hidden = sim.EndReport.Hidden.Single();
            Assert.AreEqual(infiltrator, hidden.Id);
            Assert.AreEqual("icerde", hidden.Where);
            Assert.AreEqual(1, hidden.Clues);
            Assert.AreEqual(1, hidden.IgnoredTraces);

            // İzsiz sızmacı gölgelemez, raporun kapı bölümünde görünür
            sim = New(Robots(Quiet(1), delay: 50));
            string quiet = Admit(sim);
            ShutDoor(sim);
            WinNow(sim);
            Assert.AreEqual("temiz", sim.VictoryTone);
            hidden = sim.EndReport.Hidden.Single();
            Assert.AreEqual(quiet, hidden.Id);
            Assert.AreEqual("icerde", hidden.Where);
            Assert.AreEqual(0, hidden.Clues);
            Assert.IsTrue(sim.EndReport.Survivors.Single(p => p.Id == quiet).Infiltrator);
            Assert.IsFalse(sim.EndReport.Survivors.Where(p => p.Id != quiet).Any(p => p.Infiltrator));

            // Ortaya çıkmış (sabotaj) sızmacı gölgelemez
            sim = Open("sabotaj");
            Decide(sim, "sorgula");
            WinNow(sim);
            Assert.AreEqual("bedelli", sim.VictoryTone, "ifşa 3");
            Assert.IsTrue(sim.EndReport.Criteria[0].Met);
            Assert.IsEmpty(sim.EndReport.Hidden);
        }

        // ---------------------------------------------------------------- son raporu

        [Test]
        public void EndReport_DoorCounts_SentHumans_HiddenInfiltrators_Deserters()
        {
            var b = Robots(Quiet(1), delay: 1, gap: 50);
            b.boardResidentCapacity = 14;
            var sim = New(b);
            // İlk grup insandır (geri çevrilir), sonraki gruplar sızmacı
            int humansPassed = NextGroup(sim).Count;
            Assert.IsTrue(sim.PassCandidates().Ok);
            int robotsPassed = NextGroup(sim).Count;
            Assert.IsTrue(sim.PassCandidates().Ok);
            var group = NextGroup(sim);
            string robot = group[0].Resident.Id;
            robotsPassed += group.Count - 1;
            Assert.IsTrue(sim.ChooseCandidate(robot).Ok);
            ShutDoor(sim);
            var e = CloseTo(sim, "iz");
            Assert.AreEqual(robot, e.PersonId);
            Decide(sim, "yolla");

            // İnsan: iz bırakır, yollanır
            sim.B.candidateTier0Robot = sim.B.candidateTier1Robot = sim.B.candidateTier2Robot = 0;
            sim.B.humanTraceChance = 1;
            sim.Admission.NextArrivalShift = sim.S.Day + 1;
            group = NextGroup(sim);
            string human = group[0].Resident.Id;
            int humansPassed2 = group.Count - 1;
            Assert.IsTrue(sim.ChooseCandidate(human).Ok);
            ShutDoor(sim);
            e = CloseTo(sim, "iz");
            Assert.AreEqual(human, e.PersonId);
            Decide(sim, "yolla");

            // İzsiz sızmacı içeride kalır
            sim.B.candidateTier0Robot = sim.B.candidateTier1Robot = sim.B.candidateTier2Robot = 1;
            sim.B.traceDelayMin = sim.B.traceDelayMax = 80;
            sim.Admission.NextArrivalShift = sim.S.Day + 1;
            group = NextGroup(sim);
            string quiet = group[0].Resident.Id;
            robotsPassed += group.Count - 1;
            Assert.IsTrue(sim.ChooseCandidate(quiet).Ok);
            ShutDoor(sim);

            // Bir kayıp ve bir açlık ayrılması (yeni gelen o kapanışta ayrılmaz)
            Raid(sim, false, 1, 0, 0);
            string dead = sim.Board.People.Single(p => !p.Alive).Id;
            sim.B.desertStreak = 1;
            CloseHungry(sim);
            sim.B.desertStreak = 0;
            sim.Shelter.Supplies = 50;
            Assert.AreEqual(1, sim.Shelter.Deserted);
            string deserter = Log(sim, "ayrilma").Single().PersonId;
            Assert.IsNull(sim.EndReport, "son yokken null");
            // Zafer: şalter ve çekirdek aynı vardiyada (finalin kapanışı yok)
            WinNow(sim);

            var r = sim.EndReport;
            Assert.AreEqual("silme", r.Ending);
            Assert.AreEqual(sim.VictoryTone, r.Tone);
            Assert.AreEqual(5, r.Criteria.Count);
            Assert.AreEqual(sim.S.Day, r.Shift);
            Assert.AreEqual(3, r.FinalWings);
            Assert.AreEqual(sim.S.Day, r.SwitchShift);
            Assert.AreEqual(3, r.Admitted);
            Assert.AreEqual(2, r.Sent);
            Assert.AreEqual(1, r.SentHumans);
            Assert.AreEqual(human, r.SentHumanList.Single().Id);
            Assert.AreEqual("yollandi", r.SentHumanList.Single().Where);
            Assert.AreEqual(0, r.Removed);
            Assert.AreEqual(humansPassed + robotsPassed + humansPassed2, r.Passed);
            Assert.AreEqual(robotsPassed, r.PassedInfiltrators);
            CollectionAssert.AreEquivalent(new[] { robot + ":yollandi:1", quiet + ":icerde:0" },
                r.Hidden.Select(p => p.Id + ":" + p.Where + ":" + p.Clues).ToArray(), "yollanan sızmacı da ortaya çıkmamıştır");
            Assert.AreEqual(dead, r.Dead.Single().Id);
            Assert.AreEqual(1, r.Deaths);
            Assert.AreEqual(deserter, r.Deserters.Single().Id);
            Assert.AreEqual("aclik", r.Deserters.Single().Where);
            Assert.GreaterOrEqual(r.Deserters.Single().Shift, 0);
            Assert.AreEqual(Alive(sim), r.Survivors.Count);
            Assert.IsTrue(r.Survivors.Any(p => p.Founder));
            Assert.IsEmpty(r.ExposureSteps, "yollamak ifşa değildir");
            Assert.AreEqual(0, r.Exposure);
            Assert.AreEqual(sim.Shelter.MinTrust, r.MinTrust);
            Assert.AreEqual(GameData.Regions.Length, r.RegionsFree, "Mars on iki bölgeye girmez");
            Assert.AreEqual(3 * GameData.Regions.Length, r.SectorsFree);

            // İfşa adımları kişi adıyla
            sim = Open("sabotaj");
            string id = sim.PendingShelterEvent.PersonId;
            Decide(sim, "sok");
            WinNow(sim);
            r = sim.EndReport;
            CollectionAssert.AreEqual(new[] { "iz", "ikinci_iz", "sabotaj" }, r.ExposureSteps.Select(x => x.Cause).ToArray());
            Assert.IsTrue(r.ExposureSteps.All(x => x.PersonId == id && !string.IsNullOrEmpty(x.Name)));
            CollectionAssert.AreEqual(new[] { 1, 1, 2 }, r.ExposureSteps.Select(x => x.Delta).ToArray());
            Assert.AreEqual(1, r.Removed);
            Assert.IsEmpty(r.Hidden, "sökülen sızmacı ortaya çıkmıştı");
        }

        // ---------------------------------------------------------------- gizlilik

        [Test]
        public void Privacy_VictoryToneAndEndReport_NullWithoutAnEnding()
        {
            // Uyarı vardiyası, işleyen terk sayacı, gizli ve izli sızmacı: ikisi de null
            var sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            Decide(sim, "yoksay");
            sim.Shelter.Exposure = 6;
            CloseTo(sim, "-");
            Assert.IsTrue(sim.Shelter.FallPending);
            sim.Shelter.UnderstaffedStreak = 2;
            Assert.IsNull(sim.VictoryTone);
            Assert.IsNull(sim.EndReport);

            // Zafer dışı sonlarda ton yok, rapor dolu
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            Assert.IsNull(sim.VictoryTone);
            Assert.IsNotNull(sim.EndReport);
            Assert.AreEqual("dusus", sim.EndReport.Ending);
            Assert.IsNull(sim.EndReport.Tone);
            Assert.AreEqual(-1, sim.EndReport.SwitchShift, "şalter çekilmedi");
            Assert.AreEqual(0, sim.EndReport.FinalWings);
            Assert.AreEqual(1, sim.EndReport.Hidden.Count);

            // Yeni sayaçlar public durumda; kimlik alanları (internal) serileşmez. Kimlikten türemedikleri ayrıca sınanır:
            // HiddenIdentity_ExposureWarning_HumanAndInfiltrator_SameShelterState.
            string json = BoardJson(sim) + Json(sim.S);
            foreach (string visible in new[] { "\"FallPending\"", "\"UnderstaffedStreak\"", "\"DesertedSinceFull\"", "\"EmergencyDoorShift\"", "\"MinTrust\"", "\"SwitchShift\"", "\"SwitchExposure\"" })
                StringAssert.Contains(visible, Json(sim.S), visible);
            foreach (string hidden in new[] { "\"Robot\"", "\"TraceDelay\"", "\"Clock\"", "\"TraceClock\"", "\"Sabotaged\"" })
                StringAssert.DoesNotContain(hidden, json, hidden);
        }

        /// <summary>
        /// Gizlilik: aynı tohumda iz bırakan bir insan ile bir sızmacı, izleri görmezden gelinip ifşa eşiğe varırken birebir aynı
        /// sığınak durumunu (ifşa, uyarı, sayaçlar), fişi, kâğıt bedellerini, şalterin gerekçesini ve alarm ara bedelini görür. İkisi
        /// iki uyarı vardiyası boyunca aynı kalır; ikinci kapanışta ikisi de düşer ve kimlik yalnız son raporunda ayrışır.
        /// </summary>
        [Test]
        public void HiddenIdentity_ExposureWarning_HumanAndInfiltrator_SameShelterState()
        {
            string Visible(Simulation s) => Json(s.Shelter) + "|" + s.BoardReceiptPreview + "|" + (s.LastSwitchCheck() ?? "-")
                + "|" + s.LocationCompromised + "|" + s.UnderstaffedCounting + "|" + s.ExposureAlarmBonus + "|" + s.AlarmPerShift + "|" + s.S.Alarm
                + "|" + s.S.Rng.State + "|" + s.S.Ending + "|" + (s.PendingShelterEvent?.Kind ?? "-")
                + "|" + string.Join(";", s.ShelterEventOptions().Select(o => o.Id + ":" + o.Cost + ":" + o.Risk + ":" + o.Open));
            // Müdahale süresi uzun: sabotaj iki uyarı vardiyasından sonra gelirdi (kimlik düşüşten önce ayrışmasın)
            var pair = new[] { Robots(Quiet(1)), Humans(Quiet(1), 1, 1) }.Select(b => { b.interventionShifts = 5; return New(b); }).ToArray();
            var ids = pair.Select(s => Admit(s)).ToArray();
            Assert.AreEqual(ids[0], ids[1]);
            foreach (var s in pair) { ShutDoor(s); s.Shelter.Exposure = 4; }
            foreach (var s in pair) CloseTo(s, "iz");
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "iz");
            foreach (var s in pair) Decide(s, "yoksay");
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "iz yoksay");
            foreach (var s in pair) CloseTo(s, "ikinci_iz");
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "ikinci iz: eşik metni ve sabotaj riski aynı");
            StringAssert.Contains("kapanışta konum çözülür", Option(pair[0], "yoksay").Cost);
            foreach (var s in pair) Decide(s, "yoksay");
            Assert.AreEqual(6, pair[1].Shelter.Exposure);
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "eşikte");
            foreach (var s in pair) Close(s);
            Assert.IsTrue(pair[1].Shelter.FallPending);
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "uyarı vardiyası (müdahale vardiyası)");
            // Kararla varılan eşik (ikinci tur kararı): uyarının ilk kapanışı ikisini de düşürmez; ikinci uyarı vardiyası da aynı
            foreach (var s in pair) Close(s);
            Assert.IsNull(pair[1].S.Ending);
            Assert.AreEqual(1, pair[1].FallShiftsLeft, "ikinci uyarı vardiyası son");
            Assert.AreEqual(Visible(pair[0]), Visible(pair[1]), "ikinci uyarı vardiyası");
            foreach (var s in pair) Close(s);
            Assert.AreEqual("dusus", pair[1].S.Ending);
            Assert.AreEqual(1, pair[0].EndReport.Hidden.Count, "kimlik yalnız son raporunda");
            Assert.IsEmpty(pair[1].EndReport.Hidden);
        }

        /// <summary>Okuyucular çekim yapmaz ve durumu değiştirmez; başarısız şalter kayda yazılmaz.</summary>
        [Test]
        public void NewReaders_DrawNothing()
        {
            var sim = Open("iz", b => b.secondTraceGapMin = b.secondTraceGapMax = 20);
            Decide(sim, "yoksay");
            sim.Shelter.Exposure = 6;
            uint rng = sim.S.Rng.State;
            string before = Json(sim.S);
            int commands = sim.Record.commands.Count;
            for (int i = 0; i < 3; i++)
            {
                _ = sim.VictoryTone;
                _ = sim.EndReport;
                _ = sim.LastSwitchCheck();
                _ = sim.AllRegionsFree;
                _ = sim.MarsOpen;
                _ = sim.MarsWingsTaken;
                _ = sim.LocationCompromised;
                _ = sim.ExposureAlarmBonus;
                _ = sim.AlarmPerShift;
                _ = sim.BoardReceiptPreview;
                Assert.IsFalse(sim.PullLastSwitch().Ok, "mühürlü");
            }
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(before, Json(sim.S));
            Assert.AreEqual(commands, sim.Record.commands.Count);

            CloseTo(sim, "-");
            Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            rng = sim.S.Rng.State;
            before = Json(sim.S);
            Assert.AreEqual(Json(sim.EndReport), Json(sim.EndReport), "her okumada aynı");
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(before, Json(sim.S));
        }

        // ---------------------------------------------------------------- veri, denge, kayıt

        [Test]
        public void GameData_Endings_ContainEveryId()
        {
            CollectionAssert.AreEqual(new[] { "topluluk", "silme", "dagilma", "vuruldu", "sizma", "dusus", "terk" },
                GameData.Endings.Select(e => e.Id).ToArray());
            foreach (var e in GameData.Endings)
            {
                Assert.AreSame(e, GameData.Ending(e.Id));
                Assert.IsFalse(string.IsNullOrEmpty(e.Title), e.Id);
                Assert.IsFalse(string.IsNullOrEmpty(e.Text), e.Id);
            }
            Assert.AreNotEqual(GameData.Ending("sizma").Text, GameData.Ending("dusus").Text, "dusus sizma ile aynı cümleyi kullanmaz");
            // ÇEKİLME ve TAHLİYE kalktı (Mars finali); Mars bölge listesinde değil, kimlik sözlüğünde
            Assert.Throws<KeyNotFoundException>(() => GameData.Ending("salter"));
            Assert.AreSame(GameData.Mars, GameData.Find(GameData.MarsId));
            Assert.AreSame(GameData.Mars, GameData.Region(GameData.MarsId));
            Assert.IsFalse(GameData.Regions.Any(x => x.Id == GameData.MarsId));
            Assert.AreEqual("LODESTAR", GameData.Mars.Ai);
            Assert.AreEqual("itki", GameData.Mars.Enemy);
            Assert.AreEqual("yorunge", GameData.Mars.Event);
        }

        [Test]
        public void Balance_EndingFields_DefaultsAndFlat()
        {
            var b = new Balance();
            Assert.AreEqual(6, b.exposureThreshold);
            Assert.AreEqual(2, b.exposureWarnAt1);
            Assert.AreEqual(4, b.exposureWarnAt2);
            Assert.AreEqual(3, b.exposureAlarmAt);
            Assert.AreEqual(0.5, b.exposureAlarmBonus);
            Assert.AreEqual(3, b.abandonUnderstaffedShifts);
            Assert.AreEqual(1, b.finalExposurePerShift);
            Assert.AreEqual(0, b.victoryCleanMaxDeaths);
            Assert.AreEqual(2, b.victoryCleanMaxExposure);
            Assert.AreEqual(5, b.victoryCleanMinTrust);
            Assert.AreEqual(2, b.exposureDecisionWarnShifts);
            Assert.AreEqual(15, b.victoryCleanDeathShifts);
            Assert.AreEqual(1, b.victoryShadowIgnoredTraces);
            var fields = typeof(Balance).GetFields(BindingFlags.Instance | BindingFlags.Public);
            foreach (string name in new[] { "exposureThreshold", "exposureWarnAt1", "exposureWarnAt2", "exposureAlarmAt", "exposureAlarmBonus",
                         "abandonUnderstaffedShifts", "finalExposurePerShift", "victoryCleanMaxDeaths",
                         "victoryCleanMaxExposure", "victoryCleanMinTrust", "exposureDecisionWarnShifts", "victoryCleanDeathShifts",
                         "victoryShadowIgnoredTraces" })
            {
                var f = fields.Single(x => x.Name == name);
                Assert.IsTrue(f.FieldType == typeof(int) || f.FieldType == typeof(double), name);
            }
            var copy = b.Clone();
            copy.exposureThreshold = 9;
            copy.exposureAlarmBonus = 2;
            copy.exposureDecisionWarnShifts = 5;
            copy.victoryCleanDeathShifts = 1;
            Assert.AreEqual(6, b.exposureThreshold);
            Assert.AreEqual(0.5, b.exposureAlarmBonus);
            Assert.AreEqual(2, b.exposureDecisionWarnShifts);
            Assert.AreEqual(15, b.victoryCleanDeathShifts);
            // ÇEKİLME ve TAHLİYE alanları kalktı
            foreach (string removed in new[] { "lastSwitchMinShift", "evacuationTrustBelow" })
                Assert.IsNull(typeof(Balance).GetField(removed), removed);
            Assert.AreEqual(28, GameRecord.CurrentVersion, "28: roller kalktı (yetenek kitten: Levye, EMP kiti, Kanca), üç eşya, SAHA ustalığı, kanca yanına kadar çeker, menfez herkese; 27: baskında tur sınırı yok, üç telsiz istasyonu, yeni hedef seçimi, en az hareket 3, pano kilidi kalktı; 26: Sedye çıkışta yatanları da çıkarır, yıkım 2. kademe dört çift duvar; 25: tesis baskını tek oda (Ek 5), tesis izi f16; 24: bakım/ikmal/eğitim kalktı, karakter geliştirme; 23: Mars finali (son şalter finali açar, 12/12 kartlı oyunu bitirmez, finalde vardiyalık İFŞA; biçim 17; 18 üretilmiş harita; 19: tesis oda zinciri (raid_room), tesis parmak izi; 20: g5 paket yerleşimi; 21: tesis baskını tek kip; 22: görevde iyileşme)");
            Assert.AreEqual(28, new GameRecord().version);
        }

        /// <summary>
        /// Yalnız komutlar: on iki bölge sırayla özgürleşir (12/12 kartlı oyunu bitirmez), şalter çekilir; kayıt JSON'dan aynı duruma (Mars
        /// açık, harekât bölgesi Mars, kanatlar, çekildiği gün ve İFŞA) varır. Kanatlar sırayla alınır (ikincisi önce verilemez; kademe en
        /// yüksek, imza İtki, şart yörünge, çekirdek yalnız üçüncüde); aradaki kapanışlar İFŞA'yı artırır, ton ölçütü çekildiği andakini
        /// okur. Çekirdek düşünce silme; kayıt aynı sona varır.
        /// </summary>
        [Test]
        public void Replay_LastSwitch_WholeCampaign_MarsOpens_CoreEndsTheGame()
        {
            var b = Quiet();
            b.boardSuppliesCapacity = 1000;
            b.boardStartSupplies = 1000;
            var sim = New(b);
            FreeAllByCommands(sim);
            Assert.IsNull(sim.S.Ending, "kartlı yolda 12/12 oyunu bitirmez");
            Assert.IsNull(sim.LastSwitchCheck());
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            Assert.AreEqual(1, sim.Record.commands.Count(c => c.kind == "last_switch"));
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.IsNull(restored.S.Ending);
            Assert.IsTrue(restored.MarsOpen);
            Assert.AreEqual(GameData.MarsId, restored.S.Liberation.CurrentRegion);
            Assert.AreEqual(Json(sim.S.Liberation.Mars), Json(restored.S.Liberation.Mars));
            Assert.AreEqual(sim.Shelter.SwitchShift, restored.Shelter.SwitchShift);
            Assert.AreEqual(sim.Shelter.SwitchExposure, restored.Shelter.SwitchExposure);
            Assert.AreEqual(State(sim), State(restored));
            Assert.AreEqual(28, RoundTrip(sim.Record).version);

            Assert.AreEqual(Loc.T("Önce önceki sektörü geri al."), sim.LiberationRaidCheck("mars_2"));
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) Close(sim);
                string id = GameData.MarsId + "_" + (i + 1);
                FillSquad(sim);
                var started = sim.StartLiberationRaid(id);
                Assert.IsTrue(started.Ok, started.Msg);
                var p = sim.S.Raid.Params;
                Assert.AreEqual(GameData.MarsId, p.Region, id);
                Assert.AreEqual(sim.MaxTier, p.Tier, "final en yüksek kademede: " + id);
                Assert.AreEqual("itki", p.Signature, id);
                Assert.AreEqual("yorunge", p.Event, id);
                Assert.AreEqual(i == 2, p.IsCore, "çekirdek yalnız üçüncü kanatta: " + id);
                var won = WinRaidResult(sim);
                Assert.AreEqual(i + 1, sim.MarsWingsTaken);
                if (i < 2)
                {
                    Assert.AreEqual(Loc.F("{0} geri alındı. Sıradaki modül operasyona açıldı.", sim.LiberationSector(id).Name), won.Msg);
                    Assert.IsNull(sim.S.Ending, id);
                }
                else Assert.AreEqual(Loc.T("Çekirdek düştü. Hat kesildi; Mars susuyor."), won.Msg);
            }
            Assert.AreEqual("silme", sim.S.Ending);
            Assert.IsTrue(string.IsNullOrEmpty(sim.Facility.PendingReward), "çekirdeğin sunucu ödülü yok");
            Assert.AreEqual(sim.Shelter.SwitchExposure + 2 * sim.B.finalExposurePerShift, sim.Shelter.Exposure, "finalde iki kapanış");
            Assert.IsNotNull(sim.VictoryTone);
            Assert.AreEqual(3, sim.EndReport.FinalWings);
            Assert.AreEqual(sim.Shelter.SwitchShift, sim.EndReport.SwitchShift);
            Assert.AreEqual(sim.Shelter.SwitchExposure, sim.EndReport.Criteria[3].Value, "ton ölçütü şalterin çekildiği andaki İFŞA");
            sim.Record.day = sim.S.Day;
            restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.AreEqual("silme", restored.S.Ending);
            Assert.AreEqual(State(sim), State(restored));
            Assert.AreEqual(Json(sim.EndReport), Json(restored.EndReport));
        }

        /// <summary>İki görmezden gelinen sızmacı ifşayı eşiğe taşır; kayıt aynı düşüşe, kayıt ortasından devam da aynı sona varır.</summary>
        [Test]
        public void Replay_FallAndAbandon_ContinueToTheSameEnding()
        {
            // dusus: yalnız komutlar (iki sızmacı, bütün izler görmezden gelinir, sabotajcı sökülür)
            Simulation PlayToFall(Simulation s, int limit)
            {
                while (s.S.Ending == null && s.S.Day < limit)
                {
                    var e = s.PendingShelterEvent;
                    if (e != null) Assert.IsTrue(s.DecideShelterEvent(e.Kind == "sabotaj" ? "sok" : "yoksay").Ok);
                    if (s.Admission.Group.Count > 0)
                    {
                        if (s.Admission.Files.Count(f => !f.Founder) < 2 && s.Admission.GeneratedGroups > 1)
                            Assert.IsTrue(s.ChooseCandidate(s.Admission.Group[0].Resident.Id).Ok);
                        else Assert.IsTrue(s.PassCandidates().Ok);
                    }
                    Close(s);
                }
                return s;
            }
            var b = Robots(Quiet(1), delay: 1, gap: 1);
            var sim = PlayToFall(New(b), 40);
            Assert.AreEqual("dusus", sim.S.Ending);
            // Eşiğe görmezden gelinen izle varıldı: iki uyarı vardiyasında sabotaj da yazdı (tavansız)
            Assert.GreaterOrEqual(sim.Shelter.Exposure, sim.B.exposureThreshold);
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual("dusus", restored.S.Ending);
            Assert.AreEqual(sim.S.Day, restored.S.Day);
            Assert.AreEqual(State(sim), State(restored));

            // Kayıt ortasından devam: düşüşten önceki bir fiş kapanışına kadar kesilen kayıt, aynı oyunla sürdürülür
            var cut = RoundTrip(sim.Record);
            int k = cut.commands.FindLastIndex(c => c.kind == "board_file" && c.day < sim.S.Day - 3);
            Assert.Greater(k, 0);
            cut.day = cut.commands[k].day + 1;
            cut.commands = cut.commands.Take(k + 1).ToList();
            var resumed = PlayToFall(Replay.Restore(cut), 40);
            Assert.AreEqual("dusus", resumed.S.Ending);
            Assert.AreEqual(sim.S.Day, resumed.S.Day);
            Assert.AreEqual(State(sim), State(resumed));

            // terk: erzaksız başlayan üç kişilik sığınak, yalnız komutlar
            var t = Starve(3);
            t.boardStartSupplies = 0;
            sim = New(t);
            for (int i = 0; i < 12 && sim.S.Ending == null; i++) Close(sim);
            Assert.AreEqual("terk", sim.S.Ending);
            sim.Record.day = sim.S.Day;
            restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual("terk", restored.S.Ending);
            Assert.AreEqual(sim.S.Day, restored.S.Day);
            Assert.AreEqual(State(sim), State(restored));
        }
    }
}
