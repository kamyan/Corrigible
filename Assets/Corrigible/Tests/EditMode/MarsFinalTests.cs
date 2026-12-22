using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Mars finali (Docs/MARS-FINALI-TASARIMI.md), Core akışı: kartlı oyunda 12/12 oyunu bitirmez (sunucu ödülü ve önlem öğrenmesi
    /// işler, alarm donar), eski oda yolunda 12/12 bugünkü gibi <c>silme</c>; son şalterin gerekçe sırası; şalter Mars'ı açar (çekimsiz);
    /// üç kanat sırayla, kaybedilen kanat yeniden denenir; çekirdek düşünce <c>silme</c>; final açıkken her kapanış İFŞA +1; Mars'ın planı
    /// (yörünge odaları, siper) on iki bölgenin özetine girmez; kayıttan aynen yeniden oynanır. Kurulumda on bir bölge ve son bölgenin iki
    /// sektörü doğrudan alınmış sayılır (EndingTests.WinNow kalıbı); kayıt testi yalnız komut kullanır.
    /// </summary>
    public class MarsFinalTests
    {
        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        // ---------------------------------------------------------------- yardımcılar

        static string Json(object o) => UnityEngine.JsonUtility.ToJson(o);

        static GameRecord RoundTrip(GameRecord rec) => UnityEngine.JsonUtility.FromJson<GameRecord>(UnityEngine.JsonUtility.ToJson(rec));

        /// <summary>Kartlı oyun (tesis dengesi, olaylar kapalı); alarm her vardiya belirgin yükselir (donmanın sınanabilmesi için).</summary>
        static Balance Alarmed(bool regionEvents = true)
        {
            var b = FacilityKit.Bal(regionEvents);
            b.liberationAlarmPerShift = 3;
            return b;
        }

        static Simulation Card(Balance b = null, uint seed = 79) => ShelterEventKit.New(b ?? Alarmed(), seed);

        static string Sealed(int free) =>
            Loc.F("Şalter mühürlü: on iki bölge özgür olunca açılır ({0}/{1}).", free, GameData.Regions.Length);

        /// <summary>Bütün sektörleri, mevcut bölgenin son sektörü dışında geri alınmış sayar (test kurulumu, durum doğrudan).</summary>
        static void FreeAllButLast(Simulation sim)
        {
            string current = sim.S.Liberation.CurrentRegion;
            foreach (var r in sim.S.Liberation.Regions)
                foreach (var s in r.Sectors)
                    if (r.Id != current || s.Index < r.Sectors.Count - 1)
                    {
                        s.Captured = true;
                        s.CapturedDay = sim.S.Day;
                    }
        }

        /// <summary>
        /// Süren tesis baskınını kesin kazanır (<see cref="FacilityKit.WinRaid"/> kalıbı) ve sonucun mesajını döndürür.
        /// <paramref name="act"/> her odanın açılışında, makineler kalkmadan önce çağrılır (ölçüm). Ek5-A2: emrin tek odası; oda betikli
        /// oynanır (<see cref="FacilityKit.PlayRoom"/>).
        /// </summary>
        static ActResult Win(Simulation sim, Action<Baskin.BState> act = null)
        {
            for (int guard = 0; guard < 6 && !sim.RaidRoomsClosed; guard++)
            {
                var B = sim.OpenRaidRoom();
                act?.Invoke(B);
                FacilityKit.Calm(B);
                FacilityKit.PlayRoom(B, 0);
                var ok = sim.AdvanceRaidRoom(sim.RaidRoomReport(B));
                Assert.IsTrue(ok.Ok, ok.Msg);
            }
            Assert.IsTrue(sim.RaidRoomsClosed, "oda zinciri bitmedi");
            var res = sim.ResolveRaid(sim.FacilityRaidResult());
            Assert.IsTrue(res.Ok, res.Msg);
            Assert.IsTrue(sim.S.RaidLog.Last().Success, "baskın kazanılmalı");
            return res;
        }

        /// <summary>Kadroyu doldurur ve sektöre baskın emri verir (Assert).</summary>
        static RaidParams Order(Simulation sim, string sectorId)
        {
            ShelterEventKit.FillSquad(sim);
            var started = sim.StartLiberationRaid(sectorId);
            Assert.IsTrue(started.Ok, sectorId + ": " + started.Msg);
            return sim.S.Raid.Params;
        }

        /// <summary>Mevcut bölgenin son sektörünü komutla alır (on ikinci bölge tamamlanır); sonucun mesajı döner.</summary>
        static ActResult FinishTwelve(Simulation sim)
        {
            var p = Order(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.IsFalse(p.IsCore, "kartlı oyunda on ikinci bölgenin sunucusu çekirdek değil");
            var res = Win(sim);
            Assert.IsTrue(sim.AllRegionsFree);
            return res;
        }

        /// <summary>On iki bölgeyi özgür kılar, bekleyen ödülü seçer, vardiyayı kapatır (ekip hazır) ve son şalteri çeker (Assert).</summary>
        static void OpenFinal(Simulation sim)
        {
            FreeAllButLast(sim);
            FinishTwelve(sim);
            FacilityKit.ChooseReward(sim);
            ShelterEventKit.Close(sim);
            Assert.IsNull(sim.LastSwitchCheck());
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            Assert.IsTrue(sim.MarsOpen);
        }

        // ---------------------------------------------------------------- 12/12

        /// <summary>
        /// Kartlı oyunda on ikinci bölge oyunu bitirmez: mesaj ve an "mührü kırıldı" der, bölgenin sunucu ödülü bekler ve önlem öğrenilir
        /// (öbür bölgeler gibi). Sonra alarm donar: kapanışlar alarmı artırmaz, eşiğin hemen altında bile kuşatma ve karşı saldırı gelmez.
        /// </summary>
        [Test]
        public void CardPath_TwelveRegions_DoNotEnd_RewardAndLearningRun_AlarmFreezes()
        {
            var sim = Card();
            Assert.IsTrue(sim.FinalPath);
            FreeAllButLast(sim);
            string region = sim.S.Liberation.CurrentRegion;
            Assert.IsFalse(sim.AllRegionsFree);
            // Önlem öğrenmesi kesin olsun: ilk sınıfın sayacı eşikte (öbür sınıflar baskın başına tavanla eşiğin altında kalır)
            sim.Facility.Tally = Enumerable.Repeat(0, FacilityCounters.Classes.Length).ToList();
            sim.Facility.Tally[0] = sim.B.facilityCounterThreshold;
            int learned = sim.Facility.Learned.Count;

            var res = FinishTwelve(sim);
            Assert.IsNull(sim.S.Ending, "kartlı oyunda 12/12 oyunu bitirmez");
            Assert.IsNull(sim.EndReport);
            Assert.IsNull(sim.VictoryTone);
            Assert.IsFalse(sim.MarsOpen, "final şalterle açılır");
            Assert.AreEqual(Loc.F("{0} özgür. On iki bölge özgür: son şalterin mührü kırıldı.", sim.RegionName(region)), res.Msg);
            Assert.IsTrue(sim.S.Moments.Any(m => m.Text == Loc.T("On iki bölge özgür: son şalterin mührü kırıldı.")), "an yazılır");
            var reward = sim.S.RaidLog.Last().LiberationReward;
            Assert.IsTrue(reward.RegionCompleted);
            Assert.AreEqual(region, sim.Facility.PendingReward, "on ikinci bölgenin sunucu ödülü bekler");
            Assert.AreEqual(region, reward.ServerReward);
            Assert.IsTrue(sim.LiberationRegion(region).Rewarded);
            Assert.AreEqual(learned + 1, sim.Facility.Learned.Count, "önlem öğrenilir");
            Assert.AreEqual(region, sim.Facility.Learned.Last().Region);
            Assert.AreEqual(FacilityCounters.Classes[0], sim.Facility.Learned.Last().Class);
            Assert.IsNotNull(reward.Countermeasure);

            // Alarm donar: eşiğin hemen altında iki kapanış; alarm, kuşatma ve karşı saldırı değişmez
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            Assert.Greater(sim.AlarmPerShift, 0, "test düzeni: vardiya alarmı işler");
            sim.S.Alarm = sim.B.liberationAlarmThreshold - 0.1;
            double alarm = sim.S.Alarm;
            int counterattacks = sim.S.Counterattacks, sieges = sim.Facility.Sieges.Count;
            for (int i = 0; i < 2; i++)
            {
                ShelterEventKit.Close(sim);
                Assert.AreEqual(alarm, sim.S.Alarm, "kapanış " + (i + 1) + ": alarm donmuş");
                Assert.IsNull(sim.PendingSiege, "kuşatma kurulmaz");
            }
            Assert.AreEqual(counterattacks, sim.S.Counterattacks, "karşı saldırı yok");
            Assert.AreEqual(sieges, sim.Facility.Sieges.Count);
            Assert.IsTrue(sim.AllRegionsFree, "sektör düşmez");
            Assert.IsNull(sim.S.Ending);
        }

        /// <summary>Eski oda yolu (kartlı pano yok): son şalter yoktur; on ikinci bölgenin sunucusu çekirdektir ve 12/12 <c>silme</c> ile biter.</summary>
        [Test]
        public void LegacyPath_TwelveRegions_EndWithSilme_CoreOnLastServer()
        {
            var sim = LegacySimulation.NewGame(101, new Balance { shelterEventsEnabled = false, startFon = 100 });
            Assert.IsFalse(sim.FinalPath);
            Assert.AreEqual(Loc.T("Bu kayıtta son şalter yok."), sim.LastSwitchCheck());
            var early = sim.PullLastSwitch();
            Assert.IsFalse(early.Ok);
            Assert.AreEqual(Loc.T("Bu kayıtta son şalter yok."), early.Msg);
            Assert.IsFalse(sim.Record.commands.Any(c => c.kind == "last_switch"), "reddedilen çekim kayda girmez");

            FreeAllButLast(sim);
            while (!sim.S.Teams.Any(Simulation.TeamReady)) sim.Step();
            var sector = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(sim.StartLiberationRaid(sector.Id).Ok, sector.Id);
            Assert.IsTrue(sim.S.Raid.Params.IsCore, "eski yolda son bölgenin sunucusu çekirdek");
            FacilityKit.ResolveRaid(sim, true);
            Assert.AreEqual("silme", sim.S.Ending);
            Assert.IsTrue(sim.AllRegionsFree);
            Assert.IsFalse(sim.MarsOpen);
            Assert.IsNull(sim.LiberationRegion(GameData.MarsId));
            Assert.AreEqual(Loc.T("Oyun bitti."), sim.LastSwitchCheck());
        }

        // ---------------------------------------------------------------- son şalterin gerekçesi

        /// <summary>
        /// Gerekçe sırası: son, kartlı yol, baskın, final, mühür (n/12), bekleyen kuşatma, seçilmemiş sunucu ödülü. Asgari vardiya yok.
        /// Reddedilen çekim kayda girmez. Bırakılan kanat 12/12'yi bozar: şalter yeniden mühürlenir, alarm yeniden işler.
        /// </summary>
        [Test]
        public void LastSwitchCheck_Order_AndYieldedWingReseals()
        {
            // Son
            var ended = Card();
            ended.S.Ending = "terk";
            Assert.AreEqual(Loc.T("Oyun bitti."), ended.LastSwitchCheck());

            // Mühür: ilk vardiyada 0/12; çekim reddedilir, kayda girmez
            var sim = Card();
            Assert.AreEqual(Sealed(0), sim.LastSwitchCheck());
            int commands = sim.Record.commands.Count;
            var refused = sim.PullLastSwitch();
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual(Sealed(0), refused.Msg);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(-1, sim.Shelter.SwitchShift);

            // Baskın mühürden önce gelir
            var raiding = Card();
            ShelterEventKit.FillSquad(raiding);
            ShelterEventKit.StartRaid(raiding);
            Assert.AreEqual(Loc.T("Baskın sürüyor."), raiding.LastSwitchCheck());
            FacilityKit.ResolveRaid(raiding, false);
            Assert.AreEqual(Sealed(0), raiding.LastSwitchCheck());

            // 11/12
            FreeAllButLast(sim);
            Assert.AreEqual(Sealed(GameData.Regions.Length - 1), sim.LastSwitchCheck());

            // 12/12: önce sunucu ödülü; bekleyen kuşatma ondan da önce gelir
            FinishTwelve(sim);
            Assert.AreEqual(Loc.T("Önce sunucu ödülünü seç: tarif ya da kazanım."), sim.LastSwitchCheck());
            var held = sim.S.Liberation.Regions[1].Sectors[2];
            Assert.IsTrue(held.Captured);
            sim.Facility.Sieges.Add(new FacilitySiegeEntry { Sector = held.Id, Region = held.Region, Day = sim.S.Day, Due = sim.S.Day });
            Assert.IsNotNull(sim.PendingSiege);
            Assert.AreEqual(Loc.T("Önce karşı saldırıya karar ver: savun ya da bırak."), sim.LastSwitchCheck());

            // Kuşatma bugünkü gibi karara bağlanır: bırakılan kanat 12/12'yi bozar, şalter yeniden mühürlenir
            var yielded = sim.YieldSector();
            Assert.IsTrue(yielded.Ok, yielded.Msg);
            Assert.IsFalse(held.Captured);
            Assert.IsFalse(sim.AllRegionsFree);
            Assert.AreEqual(Sealed(GameData.Regions.Length - 1), sim.LastSwitchCheck());
            // Alarm yeniden işler
            sim.S.Alarm = 0;
            ShelterEventKit.Close(sim);
            Assert.Greater(sim.S.Alarm, 0, "11/12'de alarm donmuş değil");

            // 12/12 ve ödül seçilmiş: şalter ilk vardiyada da açılır (asgari vardiya yok)
            sim = Card();
            FreeAllButLast(sim);
            FinishTwelve(sim);
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            Assert.AreEqual(0, sim.S.Day, "test düzeni: ilk vardiya");
            Assert.IsNull(sim.LastSwitchCheck(), "12/12 ve ödül seçilmiş: şalter açık");
        }

        // ---------------------------------------------------------------- şalter ve ilk kanat

        /// <summary>
        /// Çekim finali açar ve oyunu bitirmez: çekildiği gün ve İFŞA yazılır, Mars'ın üç kanadı (yağma, yağma, sunucu), harekât bölgesi
        /// Mars, hazır ekipler Mars'ta; RNG çekilmez, "last_switch" kaydı. İkinci çekim reddedilir. İlk kanat sırayla verilir: kademe en
        /// yüksek, imza İtki dronu, şart yörünge (bölge şartları açıksa), oda mars_1.3 (Ek5-A2: kanadın tek odası), çekirdek değil.
        /// </summary>
        [Test]
        public void PullLastSwitch_OpensMars_FirstWingOrdered([Values(true, false)] bool regionEvents)
        {
            var sim = Card(Alarmed(regionEvents));
            FreeAllButLast(sim);
            FinishTwelve(sim);
            Assert.IsTrue(FacilityKit.ChooseReward(sim));
            ShelterEventKit.Close(sim);
            Assert.IsFalse(sim.MarsOpen);
            Assert.IsNull(sim.LiberationRegion(GameData.MarsId), "final açılmadan Mars yok");
            Assert.IsNull(sim.LiberationSector("mars_1"));
            Assert.AreEqual(0, sim.MarsWingsTaken);
            Assert.IsTrue(sim.S.Teams.Any(Simulation.TeamReady), "test düzeni: ekip hazır");

            uint rng = sim.S.Rng.State;
            int day = sim.S.Day, exposure = sim.Shelter.Exposure;
            var pulled = sim.PullLastSwitch();
            Assert.IsTrue(pulled.Ok, pulled.Msg);
            Assert.AreEqual(Loc.T("Son şalter çekildi: bağlantı emri damgalandı. Mars'ta son YZ uyandı."), pulled.Msg);
            Assert.IsNull(sim.S.Ending, "şalter oyunu bitirmez");
            Assert.AreEqual(rng, sim.S.Rng.State, "çekim yapmaz");
            Assert.AreEqual("last_switch", sim.Record.commands.Last().kind);
            Assert.AreEqual(day, sim.Shelter.SwitchShift);
            Assert.AreEqual(exposure, sim.Shelter.SwitchExposure);
            Assert.IsTrue(sim.MarsOpen);
            Assert.AreEqual(GameData.MarsId, sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(sim.S.Teams.Where(Simulation.TeamReady).All(t => t.At == GameData.MarsId), "hazır ekipler Mars'ta");
            Assert.IsTrue(sim.S.Moments.Any(m => m.Text == Loc.T("Son şalter çekildi: hat açıldı, LODESTAR uyandı.")));
            Assert.AreEqual(GameData.Regions.Length, sim.S.Liberation.Regions.Count, "Mars on iki bölgeye girmez");

            var mars = sim.LiberationRegion(GameData.MarsId);
            Assert.IsNotNull(mars);
            CollectionAssert.AreEqual(new[] { "mars_1", "mars_2", "mars_3" }, mars.Sectors.Select(s => s.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "loot", "loot", "server" }, mars.Sectors.Select(s => s.MissionKind).ToArray());
            CollectionAssert.AreEqual(new[] { Loc.T("Yaşam halkası"), Loc.T("Reaktör modülü"), Loc.T("Çekirdek modülü") },
                mars.Sectors.Select(s => s.Name).ToArray());
            Assert.IsTrue(mars.Sectors.All(s => !s.Captured && s.Region == GameData.MarsId));
            Assert.AreSame(mars.Sectors[1], sim.LiberationSector("mars_2"));
            Assert.AreEqual("mars_1", sim.NextLiberationSector(GameData.MarsId).Id);

            // Final sürerken ikinci çekim yok
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), sim.LastSwitchCheck());
            int commands = sim.Record.commands.Count;
            var again = sim.PullLastSwitch();
            Assert.IsFalse(again.Ok);
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), again.Msg);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(day, sim.Shelter.SwitchShift);

            // Kanatlar sırayla
            Assert.AreEqual(Loc.T("Önce önceki sektörü geri al."), sim.LiberationRaidCheck("mars_2"));
            Assert.AreEqual(Loc.T("Önce önceki sektörü geri al."), sim.LiberationRaidCheck("mars_3"));
            var p = Order(sim, "mars_1");
            Assert.AreEqual("liberation_raid", sim.Record.commands.Last().kind);
            Assert.AreEqual("mars_1", sim.Record.commands.Last().a);
            Assert.AreEqual(GameData.MarsId, p.Region);
            Assert.AreEqual("mars_1", p.SectorId);
            Assert.AreEqual("loot", p.MissionKind);
            Assert.AreEqual(sim.MaxTier, p.Tier, "kademe harekâtın en yükseği");
            Assert.AreEqual(sim.MaxTier, sim.Tier);
            Assert.AreEqual("itki", p.Signature);
            Assert.AreEqual(regionEvents ? "yorunge" : null, p.Event);
            CollectionAssert.Contains(p.Traits, GameData.Mars.Trait);
            CollectionAssert.AreEqual(new[] { "mars_1.3" }, p.Rooms);
            Assert.IsFalse(p.IsCore);
            Assert.AreEqual(1, sim.LiberationSector("mars_1").Attempts);

            // Ek5-A2: giriş odası yok; kanadın tek odasında şart (ağırlıksızlık) bölge şartları açıksa
            var G = sim.OpenRaidRoom();
            Assert.AreEqual("mars_1.3", G.Room.Id);
            Assert.AreEqual(regionEvents, Baskin.Weightless(G));
        }

        // ---------------------------------------------------------------- kanatlar

        /// <summary>
        /// Kaybedilen Mars baskını: kanat işgalde kalır, alarm (eşiğin hemen altında bile) değişmez, kuşatma ve karşı saldırı yok; ekip
        /// o vardiya çıkmıştır, sonraki vardiya aynı kanada yeniden emir verilir. Olaylar kapalıyken İFŞA artmaz.
        /// </summary>
        [Test]
        public void MarsRaid_Lost_KeepsSector_AlarmFrozen_RetriedNextShift()
        {
            var sim = Card();
            OpenFinal(sim);
            sim.S.Alarm = sim.B.liberationAlarmThreshold - 0.5;
            double alarm = sim.S.Alarm;
            int counterattacks = sim.S.Counterattacks;

            Order(sim, "mars_1");
            FacilityKit.ResolveRaid(sim, false);
            var sector = sim.LiberationSector("mars_1");
            Assert.IsFalse(sector.Captured, "kanat işgalde kalır");
            Assert.AreEqual(1, sector.Attempts);
            Assert.IsFalse(sim.S.RaidLog.Last().Success);
            Assert.AreEqual("mars_1", sim.S.RaidLog.Last().SectorId);
            Assert.IsNull(sim.S.Ending);
            Assert.AreEqual(alarm, sim.S.Alarm, "başarısız baskın alarmı artırmaz");
            Assert.IsNull(sim.PendingSiege);
            Assert.AreEqual(counterattacks, sim.S.Counterattacks);
            Assert.AreEqual("mars_1", sim.NextLiberationSector(GameData.MarsId).Id);
            Assert.AreEqual(Loc.T("Ekip bu vardiya baskına çıktı; vardiyayı bitir, sonraki vardiyada hazır."), sim.LiberationRaidCheck("mars_1"));

            ShelterEventKit.Close(sim);
            Assert.AreEqual(alarm, sim.S.Alarm, "kapanış alarmı artırmaz");
            Assert.IsNull(sim.PendingSiege);
            Assert.AreEqual(0, sim.Shelter.Exposure, "olaylar kapalıyken finalin İFŞA'sı işlemez");
            ShelterEventKit.FillSquad(sim);
            Assert.IsNull(sim.LiberationRaidCheck("mars_1"), "yeniden denenir");
            Order(sim, "mars_1");
            Assert.AreEqual(2, sector.Attempts);
        }

        /// <summary>
        /// Üç kanat sırayla alınır: 1. ve 2. kanadın mesajı "sıradaki modül", 3. kanat çekirdektir; çekirdek düşünce <c>silme</c>, ton var,
        /// sunucu ödülü ve önlem öğrenmesi yok. Ara ve hedef odada ağırlıksızlık, girişte yok. Tonun İFŞA ölçütü şalterin çekildiği
        /// andaki İFŞA'yı okur (final her kapanışta artırdı); son raporu kanat sayısını ve şalterin vardiyasını yazar.
        /// </summary>
        [Test]
        public void MarsWings_InOrder_CoreFalls_Silme_ToneReadsSwitchExposure()
        {
            var sim = Card(ShelterEventKit.Quiet());
            OpenFinal(sim);
            int switchShift = sim.Shelter.SwitchShift;
            Assert.AreEqual(0, sim.Shelter.SwitchExposure);
            // Final İFŞA'yı temiz zaferin sınırının üstüne taşır
            for (int i = 0; i < 3; i++) ShelterEventKit.Close(sim);
            Assert.AreEqual(3, sim.Shelter.Exposure);
            Assert.Greater(sim.Shelter.Exposure, sim.B.victoryCleanMaxExposure, "test düzeni");

            string[] names = { Loc.T("Yaşam halkası"), Loc.T("Reaktör modülü") };
            for (int w = 1; w <= 3; w++)
            {
                string id = "mars_" + w;
                Assert.AreEqual(id, sim.NextLiberationSector(GameData.MarsId).Id);
                var p = Order(sim, id);
                Assert.AreEqual(w == 3, p.IsCore, id + ": çekirdek yalnız üçüncü kanat");
                Assert.AreEqual(w == 3 ? "server" : "loot", p.MissionKind);
                Assert.AreEqual("itki", p.Signature);
                Assert.AreEqual("yorunge", p.Event);
                var weightless = new List<bool>();
                int learned = sim.Facility.Learned.Count;
                if (w == 3)
                {
                    // Önlem öğrenmesi koşulu hazır olsa da finalde öğrenme yok
                    while (sim.Facility.Tally.Count < FacilityCounters.Classes.Length) sim.Facility.Tally.Add(0);
                    sim.Facility.Tally[0] = sim.B.facilityCounterThreshold;
                }
                var res = Win(sim, B => { if (!B.Escape) weightless.Add(Baskin.Weightless(B)); });
                CollectionAssert.AreEqual(new[] { true }, weightless, id + ": Ek5-A2: kanadın tek odasında ağırlık yok");
                Assert.IsTrue(sim.LiberationSector(id).Captured);
                Assert.AreEqual(w, sim.MarsWingsTaken);
                var reward = sim.S.RaidLog.Last().LiberationReward;
                Assert.IsNull(reward.ServerReward);
                Assert.IsNull(reward.Countermeasure);
                Assert.AreEqual(learned, sim.Facility.Learned.Count, id + ": önlem öğrenilmez");
                if (w < 3)
                {
                    Assert.AreEqual(Loc.F("{0} geri alındı. Sıradaki modül operasyona açıldı.", names[w - 1]), res.Msg);
                    Assert.IsNull(sim.S.Ending);
                    ShelterEventKit.Close(sim);
                }
                else Assert.AreEqual(Loc.T("Çekirdek düştü. Hat kesildi; Mars susuyor."), res.Msg);
            }

            Assert.AreEqual("silme", sim.S.Ending);
            Assert.IsTrue(sim.S.Liberation.Mars.Completed);
            Assert.IsTrue(string.IsNullOrEmpty(sim.Facility.PendingReward), "çekirdeğin sunucu ödülü yok");
            Assert.IsFalse(sim.S.Liberation.Mars.Rewarded);
            Assert.IsNotNull(sim.VictoryTone);
            Assert.AreEqual(5, sim.Shelter.Exposure);
            var end = sim.EndReport;
            Assert.IsNotNull(end);
            Assert.AreEqual("silme", end.Ending);
            Assert.AreEqual(sim.VictoryTone, end.Tone);
            Assert.AreEqual(3, end.FinalWings);
            Assert.AreEqual(switchShift, end.SwitchShift);
            Assert.AreEqual(5, end.Exposure);
            Assert.AreEqual(GameData.Regions.Length, end.RegionsFree, "Mars on iki bölgenin sayımına girmez");
            var ifsa = end.Criteria.Single(c => c.Id == "ifsa");
            Assert.AreEqual(sim.Shelter.SwitchExposure, ifsa.Value, "şalterin çekildiği andaki İFŞA");
            Assert.IsTrue(ifsa.Met);
            Assert.IsTrue(end.ExposureSteps.All(s => s.Cause == "mars"));
            Assert.AreEqual(5, end.ExposureSteps.Count);
            Assert.AreEqual(Loc.T("Oyun bitti."), sim.LastSwitchCheck());
            Assert.AreEqual(Loc.T("Oyun bitti."), sim.LiberationRaidCheck("mars_3"));
        }

        // ---------------------------------------------------------------- finalin saati

        /// <summary>
        /// İFŞA yalnız final açıkken her kapanışta 1 artar (neden "mars"); 12/12'de şalter çekilmeden artmaz. Eşikte bugünkü "konum
        /// çözüldü" uyarısı (karar dışı kaynak: iki uyarı vardiyası), süre bitince <c>dusus</c>.
        /// </summary>
        [Test]
        public void FinalExposure_PerShiftWhileOpen_ThenLocationFalls()
        {
            var sim = Card(ShelterEventKit.Quiet());
            FreeAllButLast(sim);
            FinishTwelve(sim);
            FacilityKit.ChooseReward(sim);
            for (int i = 0; i < 2; i++) ShelterEventKit.Close(sim);
            Assert.AreEqual(0, sim.Shelter.Exposure, "şalter çekilmeden İFŞA artmaz");
            Assert.IsEmpty(ShelterEventKit.Log(sim, "ifsa"));

            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.AreEqual(0, sim.Shelter.Exposure, "çekim anında artmaz");
            for (int i = 1; i <= 2; i++)
            {
                ShelterEventKit.Close(sim);
                Assert.AreEqual(i * sim.B.finalExposurePerShift, sim.Shelter.Exposure, "kapanış " + i);
            }
            var steps = ShelterEventKit.Log(sim, "ifsa");
            Assert.AreEqual(2, steps.Count);
            Assert.IsTrue(steps.All(l => l.Option == "mars" && l.Amount == 1 && string.IsNullOrEmpty(l.PersonId)));

            // Eşiğe kapanışla varılır: uyarı iki vardiya, sonra düşüş
            sim.Shelter.Exposure = sim.B.exposureThreshold - 1;
            ShelterEventKit.Close(sim);
            Assert.AreEqual(sim.B.exposureThreshold, sim.Shelter.Exposure);
            Assert.IsNull(sim.S.Ending, "eşiğe varılan kapanışta düşmez");
            Assert.IsTrue(sim.Shelter.FallPending);
            Assert.IsTrue(sim.LocationCompromised);
            Assert.AreEqual(2, sim.FallShiftsLeft);
            Assert.AreEqual(1, ShelterEventKit.Log(sim, "konum").Count);
            ShelterEventKit.Close(sim);
            Assert.IsNull(sim.S.Ending);
            Assert.AreEqual(1, sim.FallShiftsLeft);
            ShelterEventKit.Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            Assert.AreEqual(0, sim.MarsWingsTaken);
            Assert.AreEqual(0, sim.EndReport.FinalWings);
            Assert.AreEqual(sim.Shelter.SwitchShift, sim.EndReport.SwitchShift);
        }

        // ---------------------------------------------------------------- plan

        /// <summary>
        /// Mars'ın planı: üç kanat, kanat başına tek oda (Ek 5, sürüm 16: saldırı odası, dizin 3, hedef tipi), yörünge odalarının adları
        /// (bugünkü hedef odalarınınki), "yorunge" ve iki ya da dört siper karesi (bir ya da iki çift). Plan on iki bölgeyle kalır: 36 oda,
        /// Mars'ın odaları girmez, özet Mars'a bakılınca değişmez.
        /// </summary>
        [Test]
        public void MarsPlan_OrbitWings_WithShelters_OutsideTheDigest()
        {
            FacilityMaps.ClearCache();
            var plan = FacilityMaps.For(79);
            uint digest = FacilityMaps.Digest(plan);
            Assert.AreEqual(36, plan.Rooms.Count);

            string[] names = { Loc.T("Kumanya bölmesi"), Loc.T("Reaktör denetimi"), Loc.T("Çekirdek odası") };
            Assert.AreEqual(3, plan.Region(GameData.MarsId).Count);
            for (int w = 1; w <= 3; w++)
            {
                string id = "mars_" + w;
                var wing = plan.Wing(id);
                Assert.IsNotNull(wing, id);
                Assert.AreEqual(1, wing.Count);
                var room = wing[0];
                string at = room.Id;
                Assert.AreEqual(FacilityMaps.RoomId(id, FacilityMaps.AttackIndex), room.Id);
                Assert.AreEqual(GameData.MarsId, room.Region, at);
                Assert.AreEqual(id, room.SectorId, at);
                Assert.AreEqual(RoomType.Target, room.Type, at);
                Assert.AreEqual(w <= 2 ? "loot" : "server", room.Mission, at);
                Assert.AreEqual(names[w - 1], room.Name, at);
                Assert.AreSame(room, plan.Room(room.Id), at);
                int shelters = room.Parts.Count(p => p.Kind == "siper");
                Assert.AreEqual("yorunge", room.Event, at);
                Assert.IsTrue(shelters == 2 || shelters == 4, at + ": siper " + shelters);
                Assert.IsTrue(room.Parts.Where(p => p.Kind == "siper").All(p => p.MinTier <= 1), at + ": siper kademeden bağımsız");
                Assert.AreEqual(shelters, room.PartsAt(1).Count(p => p.Kind == "siper"), at);
            }

            Assert.IsFalse(plan.Rooms.Any(r => r.Region == GameData.MarsId), "Mars'ın odaları Rooms'a girmez");
            Assert.AreEqual(36, plan.Rooms.Count);
            Assert.AreEqual(digest, FacilityMaps.Digest(plan), "Mars'a bakmak özeti değiştirmez");
            FacilityMaps.ClearCache();
            Assert.AreEqual(digest, FacilityMaps.Digest(FacilityMaps.For(79)), "taze plan aynı özet");
            // Mars'ın üretimi deterministik: taze planda aynı adlar ve siperler
            var fresh = FacilityMaps.For(79).Wing("mars_2");
            var old = plan.Wing("mars_2");
            Assert.AreEqual(old.Count, fresh.Count);
            for (int i = 0; i < old.Count; i++)
                CollectionAssert.AreEqual(old[i].Parts.Where(p => p.Kind == "siper").Select(p => p.At.X * 10 + p.At.Y).ToArray(),
                    fresh[i].Parts.Where(p => p.Kind == "siper").Select(p => p.At.X * 10 + p.At.Y).ToArray(), old[i].Id);
        }

        // ---------------------------------------------------------------- deneme kısayolu

        /// <summary>
        /// Deneme kısayolu (22 Aralık 2026, masada Ctrl+Shift+O): <see cref="Simulation.DevFreeAllRegions"/> alınmamış her sektörü bu vardiyada
        /// alınmış sayar (alınmışlar olduğu gibi), fon ve güven değişmez, şalter çekilebilir; komut kayda girer ve kayıt (JSON gidiş-dönüş)
        /// şalter ve Mars baskınıyla birlikte aynı oyuna döner.
        /// </summary>
        [Test]
        public void DevFreeAllRegions_OpensTheSwitch_AndReplays()
        {
            var b = FacilityKit.Bal();
            b.liberationAlarmPerShift = 0;
            b.liberationAlarmPerFailure = 0;
            var sim = ShelterEventKit.New(b, 79);
            FacilityKit.CompleteRegion(sim);
            FacilityKit.ChooseReward(sim);
            ShelterEventKit.Close(sim);
            string first = sim.S.Liberation.Regions.First(r => r.Completed).Id;
            int firstDay = sim.S.Liberation.Regions.First(r => r.Id == first).Sectors[0].CapturedDay;
            Assert.AreEqual(Sealed(1), sim.LastSwitchCheck());
            double fon = sim.S.Fon;
            int trust = sim.S.Trust;

            var r0 = sim.DevFreeAllRegions();
            Assert.IsTrue(r0.Ok, r0.Msg);
            Assert.AreEqual("On iki bölge özgür: son şalterin mührü kırıldı.", r0.Msg);
            Assert.IsTrue(sim.AllRegionsFree);
            Assert.IsNull(sim.LastSwitchCheck(), "şalter çekilebilir");
            Assert.AreEqual(fon, sim.S.Fon, 1e-9, "fon verilmez");
            Assert.AreEqual(trust, sim.S.Trust, "güven değişmez");
            Assert.AreEqual(firstDay, sim.S.Liberation.Regions.First(r => r.Id == first).Sectors[0].CapturedDay, "alınmış sektör olduğu gibi");
            Assert.IsTrue(sim.S.Liberation.Regions.Where(r => r.Id != first).SelectMany(r => r.Sectors).All(s => s.CapturedDay == sim.S.Day), "bu vardiyada alındı");
            Assert.AreEqual(1, sim.Record.commands.Count(c => c.kind == "dev_free_regions"));
            Assert.AreEqual(1, sim.S.Moments.Count(m => m.Text == "On iki bölge özgür: son şalterin mührü kırıldı."), "kırılma anı bir kez");

            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Order(sim, "mars_1");
            Win(sim);
            ShelterEventKit.Close(sim);

            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(RoundTrip(sim.Record));
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.IsTrue(restored.AllRegionsFree);
            Assert.IsTrue(restored.MarsOpen);
            Assert.AreEqual(1, restored.MarsWingsTaken);
            Assert.AreEqual(Json(sim.S.Liberation), Json(restored.S.Liberation));
            Assert.AreEqual(sim.S.Fon, restored.S.Fon, 1e-9);
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
        }

        /// <summary>Deneme kısayolu reddeder: baskın sürerken, bekleyen kuşatmada, şalter çekildikten sonra ve eski oda yolunda; reddeden
        /// komut kayda girmez ve sektör almaz.</summary>
        [Test]
        public void DevFreeAllRegions_Refusals()
        {
            var sim = Card();
            Order(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.AreEqual("Baskın sürüyor.", sim.DevFreeAllRegions().Msg);
            Assert.IsFalse(sim.S.Liberation.Regions.SelectMany(r => r.Sectors).Any(s => s.Captured));

            var siege = Card();
            FreeAllButLast(siege);
            var held = siege.S.Liberation.Regions.First(r => r.Completed).Sectors[0];
            siege.Facility.Sieges.Add(new FacilitySiegeEntry { Sector = held.Id, Region = held.Region, Day = siege.S.Day, Due = siege.S.Day });
            Assert.AreEqual("Önce karşı saldırıya karar ver: savun ya da bırak.", siege.DevFreeAllRegions().Msg);
            Assert.IsFalse(siege.AllRegionsFree);

            var mars = Card();
            Assert.IsTrue(mars.DevFreeAllRegions().Ok);
            Assert.IsTrue(mars.PullLastSwitch().Ok);
            Assert.AreEqual("Son şalter çekildi: final sürüyor.", mars.DevFreeAllRegions().Msg);

            var legacy = LegacySimulation.NewGame(101, new Balance { shelterEventsEnabled = false, startFon = 100 });
            Assert.AreEqual("Bu kayıtta son şalter yok.", legacy.DevFreeAllRegions().Msg);
            foreach (var s in new[] { sim, siege, mars, legacy })
                Assert.AreEqual(s == mars ? 1 : 0, s.Record?.commands.Count(c => c.kind == "dev_free_regions") ?? 0);
        }

        // ---------------------------------------------------------------- kayıt

        /// <summary>
        /// Yalnız komutla on iki bölge, son şalter, kazanılan ve kaybedilen Mars baskını ve süren bir Mars baskını: kayıt (JSON gidiş-dönüş)
        /// aynı oyuna döner, final ve süren baskın aynıdır; iki taraf aynı biçimde sürdürülünce aynı kalır. Sürüm 28 (kayıt 28: roller kalktı; önce 27).
        /// </summary>
        [Test]
        public void Replay_ThroughSwitchAndMarsRaids_RestoresTheSameFinal()
        {
            Assert.AreEqual(28, GameRecord.CurrentVersion, "28: roller kalktı (yetenek kitten: Levye, EMP kiti, Kanca), üç eşya, SAHA ustalığı, kanca yanına kadar çeker, menfez herkese; 27: baskında tur sınırı yok, üç telsiz istasyonu, yeni hedef seçimi, en az hareket 3, pano kilidi kalktı; 26: Sedye çıkışta yatanları da çıkarır, yıkım 2. kademe dört çift duvar; 25: tesis baskını tek oda (Ek 5; Mars kanadı da tek oda), tesis izi f16; 24: bakım/ikmal/eğitim kalktı, karakter geliştirme; 23: Mars finali (last_switch finali açar, 12/12 bitirmez, vardiyalık İFŞA)");
            var b = FacilityKit.Bal();
            b.liberationAlarmPerShift = 0;
            b.liberationAlarmPerFailure = 0;
            var sim = ShelterEventKit.New(b, 79);
            for (int i = 0; i < GameData.Regions.Length; i++)
            {
                FacilityKit.CompleteRegion(sim);
                Assert.IsNull(sim.S.Ending, "bölge " + (i + 1));
                FacilityKit.ChooseReward(sim);
                ShelterEventKit.Close(sim);
            }
            Assert.IsTrue(sim.AllRegionsFree);
            Assert.IsNull(sim.S.Ending);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Order(sim, "mars_1");
            Win(sim);
            ShelterEventKit.Close(sim);
            Order(sim, "mars_2");
            FacilityKit.ResolveRaid(sim, false);
            ShelterEventKit.Close(sim);
            Order(sim, "mars_2");
            Assert.AreEqual(1, sim.Record.commands.Count(c => c.kind == "last_switch"));

            sim.Record.day = sim.S.Day;
            var rec = RoundTrip(sim.Record);
            Assert.AreEqual(28, rec.version);
            var restored = Replay.Restore(rec);
            Assert.AreEqual(0, restored.ReplayFailures);
            Assert.IsTrue(restored.MarsOpen);
            Assert.AreEqual(sim.Shelter.SwitchShift, restored.Shelter.SwitchShift);
            Assert.AreEqual(sim.Shelter.SwitchExposure, restored.Shelter.SwitchExposure);
            Assert.AreEqual(1, restored.MarsWingsTaken);
            Assert.AreEqual(FacilityKit.State(sim), FacilityKit.State(restored));
            Assert.AreEqual(Json(sim.S.Liberation), Json(restored.S.Liberation));
            Assert.AreEqual(Json(sim.S.Liberation.Mars), Json(restored.S.Liberation.Mars));
            Assert.AreEqual(Json(sim.S.Raid), Json(restored.S.Raid));
            Assert.AreEqual(Baskin.Signature(sim.OpenRaidRoom()), Baskin.Signature(restored.OpenRaidRoom()));

            // İki taraf aynı biçimde sürdürülür
            Win(sim);
            Win(restored);
            Assert.AreEqual(2, sim.MarsWingsTaken);
            Assert.AreEqual(FacilityKit.State(sim), FacilityKit.State(restored));
            Assert.AreEqual(Json(sim.S.Liberation), Json(restored.S.Liberation));
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
        }
    }
}
