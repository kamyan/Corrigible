using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 12, parça P4a (aşama 12 tasarımı §11.1, §11.5, §11.6): iki tesis şartının (Katar, Yalpa) saf masa metinleri. Paftanın
    /// açık kenar satırı (yatış <see cref="Balance.facilityFallInjuryTurns"/>), yatış takvimi (Core <see cref="Baskin.TiltSchedule"/>: 5 turluk
    /// odada 6. tur yok, 8 turluk odada var), odanın tur bütçesi, operasyon raporunun kenar satırı ve fişin olayı; TR ve EN (EN'de Türkçe
    /// harf yok). Bölge olayları ya da alt bayrak kapalıyken metin yok.
    /// <para>Ek 5 (Ek5-A7a): kanadın tek odası saldırı odası (dizin 3, <see cref="FacilityMaps.AttackIndex"/>); giriş ve ara oda (tur
    /// bütçeleri 6) kalktı, şart ve tur bütçesi saldırı odasında okunur.</para>
    /// </summary>
    public sealed class FacilityConditionTextTests
    {
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";

        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void Restore() => Loc.SetLanguage(Loc.Turkish);

        static void UseEnglish()
        {
            var table = Loc.ParseTable(File.ReadAllText(TablePath));
            table.TryGetValue(Loc.English, out var en);
            Loc.SetLanguage(Loc.English, en);
        }

        static bool HasTurkish(string s) => s != null && s.Any(c => "çğışöüÇĞİŞÖÜ".IndexOf(c) >= 0);

        static FacilityRoom Room(Simulation sim, string region, int wing, int index) =>
            sim.FacilityPlan.Room(sim.LiberationRegion(region).Sectors[wing].Id, index);

        [Test]
        public void PlanLines_Calendar_AndReport_Turkish()
        {
            var b = new Balance();
            Assert.AreEqual(5, b.facilityFallInjuryTurns, "C# varsayılanı (tasarım §1.2)");
            Assert.AreEqual("Açık kenar (kuzey, güney): itilen düşer; makine yok olur, ekip üyesi 5 vardiya yatar.", FacilityConditionText.PlanOpenEdge(b));
            b.facilityFallInjuryTurns = 3;
            StringAssert.Contains("ekip üyesi 3 vardiya yatar", FacilityConditionText.PlanOpenEdge(b));
            b.facilityFallInjuryTurns = 0;
            Assert.AreEqual(1, FacilityConditionText.FallShifts(b), "Core'un dönüşü gibi en az 1");

            Assert.AreEqual("2. tur batı, 4. tur doğu", FacilityConditionText.TiltCalendar(5), "5 turluk odada 6. tur yazılmaz");
            Assert.AreEqual("2. tur batı, 4. tur doğu, 6. tur batı", FacilityConditionText.TiltCalendar(8));
            Assert.AreEqual("2. tur batı, 4. tur doğu, 6. tur batı", FacilityConditionText.TiltCalendar(7));
            Assert.AreEqual("2. tur batı", FacilityConditionText.TiltCalendar(3));
            Assert.IsNull(FacilityConditionText.TiltCalendar(2), "son turda yatış yok");
            Assert.IsNull(FacilityConditionText.PlanTilt(2));
            // Takvim Core'dan (TiltSchedule); beklenti sabit metin ve sabit adımlar (aşama 12 kapanışı: aynı ifadeyle yeniden kurmak yerine)
            Assert.AreEqual("2. tur batı, 4. tur doğu", FacilityConditionText.TiltCalendar(6), "6 turluk odada 6. tur son tur");
            CollectionAssert.AreEqual(new[] { (2, -1), (4, 1), (6, -1) }, Baskin.TiltSchedule(8).Select(s => (s.Turn, s.Dir)).ToArray());
            CollectionAssert.AreEqual(new[] { (2, -1), (4, 1) }, Baskin.TiltSchedule(5).Select(s => (s.Turn, s.Dir)).ToArray());
            Assert.AreEqual("Yalpa: 2. tur batı, 4. tur doğu · sabitlenmemiş her şey 1 kare kayar", FacilityConditionText.PlanTilt(5));
            Assert.AreEqual("Yalpa: 2. tur batı, 4. tur doğu, 6. tur batı · sabitlenmemiş her şey 1 kare kayar", FacilityConditionText.PlanTilt(8));

            Assert.AreEqual("vagondan düştü · 5 vardiya yatış", FacilityConditionText.ReportOverboard(5));
        }

        [Test]
        public void PlanLines_Calendar_AndReport_English_NoTurkishLetters()
        {
            UseEnglish();
            var b = new Balance();
            Assert.AreEqual("Open edge (north, south): pushed units fall; machines are lost, crew are laid up 5 shifts.", FacilityConditionText.PlanOpenEdge(b));
            Assert.AreEqual("turn 2 west, turn 4 east", FacilityConditionText.TiltCalendar(5));
            Assert.AreEqual("Roll: turn 2 west, turn 4 east, turn 6 west · anything not fixed slides 1 square", FacilityConditionText.PlanTilt(8));
            Assert.AreEqual("fell off the car · laid up 5 shifts", FacilityConditionText.ReportOverboard(5));
            foreach (var t in new[] { FacilityConditionText.PlanOpenEdge(b), FacilityConditionText.PlanTilt(5), FacilityConditionText.PlanTilt(8),
                         FacilityConditionText.ReportOverboard(5) })
                Assert.IsFalse(HasTurkish(t), t);

            var sim = FacilityDeskKit.New();
            Assert.AreEqual("Open edge (north, south): pushed units fall; machines are lost, crew are laid up 5 shifts.",
                FacilityConditionText.PlanLine(sim, Room(sim, "na", 0, FacilityMaps.AttackIndex)));
            Assert.IsFalse(HasTurkish(FacilityConditionText.PlanLine(sim, Room(sim, "oc", 2, 3))));
        }

        [Test]
        public void PlanLine_FollowsTheRoomsCondition_AndTurnBudget()
        {
            var sim = FacilityDeskKit.New();
            for (int wing = 0; wing < 3; wing++)
            {
                // Ek 5: kanadın tek odası saldırı odası; giriş vagonu ve ara oda yok
                var naTarget = sim.FacilityPlan.Wing(sim.LiberationRegion("na").Sectors[wing].Id).Single();
                Assert.AreEqual(FacilityMaps.AttackIndex, naTarget.Index);
                Assert.AreEqual(RoomType.Target, naTarget.Type);
                Assert.AreEqual("katar", naTarget.Event, naTarget.Id);
                Assert.AreEqual(FacilityConditionText.PlanOpenEdge(sim.B), FacilityConditionText.PlanLine(sim, naTarget), naTarget.Id);
                CollectionAssert.AreEqual(Baskin.OpenEdgeRows(naTarget), FacilityConditionText.PlanOpenRows(sim, naTarget), naTarget.Id);
                CollectionAssert.AreEqual(new[] { 0, 7 }, FacilityConditionText.PlanOpenRows(sim, naTarget), naTarget.Id);
                // Tur bütçesi: saldırı odası 8 (na "kisa": 7)
                Assert.AreEqual(sim.B.facilityTargetTurns - 1, FacilityConditionText.RoomTurns(sim, naTarget), "na kısa nöbet: hedef bir tur kısa");

                var ocTarget = sim.FacilityPlan.Wing(sim.LiberationRegion("oc").Sectors[wing].Id).Single();
                Assert.AreEqual(FacilityMaps.AttackIndex, ocTarget.Index);
                Assert.AreEqual("yalpa", ocTarget.Event);
                Assert.AreEqual(sim.B.facilityTargetTurns, FacilityConditionText.RoomTurns(sim, ocTarget));
                Assert.AreEqual(FacilityConditionText.PlanTilt(sim.B.facilityTargetTurns), FacilityConditionText.PlanLine(sim, ocTarget));
                StringAssert.Contains("6. tur batı", FacilityConditionText.PlanLine(sim, ocTarget));
                Assert.IsEmpty(FacilityConditionText.PlanOpenRows(sim, ocTarget), "Yalpa'da açık kenar yok");
            }
            // §B.9: yürüyen yol odasında kural satırı
            foreach (var room in sim.FacilityPlan.Region("sea").Where(r => r.Event == "yuruyenyol"))
                Assert.AreEqual(FacilityConditionText.PlanWalkway, FacilityConditionText.PlanLine(sim, room), room.Id);
            Assert.AreEqual("Yürüyen yol: ok yönünde adım sayılmaz", FacilityConditionText.PlanWalkway);
            // Öbür bölgelerin şartlı odalarında satır yok
            foreach (var room in sim.FacilityPlan.Region("in").Where(r => r.Event == "kabin"))
                Assert.AreEqual(FacilityConditionText.PlanCabin, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("me").Where(r => r.Event == "varil"))
                Assert.AreEqual(FacilityConditionText.PlanBarrel, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("af").Where(r => r.Event == "oluk"))
                Assert.AreEqual(FacilityConditionText.PlanTrough, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("eeu").Where(r => r.Event == "bolme"))
                Assert.AreEqual(FacilityConditionText.PlanFlood, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("sa").Where(r => r.Event == "kereste"))
                Assert.AreEqual(FacilityConditionText.PlanLumber, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("ru").Where(r => r.Event == "koridor"))
                Assert.AreEqual(FacilityConditionText.PlanColdAisle, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Region("jk").Where(r => r.Event == "istif"))
                Assert.AreEqual(FacilityConditionText.PlanStack, FacilityConditionText.PlanLine(sim, room), room.Id);
            foreach (var room in sim.FacilityPlan.Rooms.Where(r => r.Region != "na" && r.Region != "oc" && r.Region != "sea" && r.Region != "in" && r.Region != "me" && r.Region != "af" && r.Region != "eeu" && r.Region != "sa" && r.Region != "ru" && r.Region != "jk"))
                Assert.IsNull(FacilityConditionText.PlanLine(sim, room), room.Id);
            Assert.AreEqual("katar", FacilityConditionText.EventOf(sim, "na"));
            Assert.AreEqual("yalpa", FacilityConditionText.EventOf(sim, "oc"));
            Assert.AreEqual(GameData.Region("weu").Event, FacilityConditionText.EventOf(sim, "weu"));
            Assert.AreEqual("asansor", FacilityConditionText.EventOf(null, "na"), "simülasyonsuz: bugünkü olay");
        }

        [Test]
        public void FlagsOff_NoText()
        {
            // Bölge olayları kapalı: şart planda görünmez
            var bal = FacilityDeskKit.Bal();
            bal.liberationRegionEvents = false;
            var quiet = Simulation.NewGame(79, bal);
            Assert.IsNull(FacilityConditionText.PlanLine(quiet, Room(quiet, "na", 0, FacilityMaps.AttackIndex)));
            Assert.IsNull(FacilityConditionText.PlanLine(quiet, Room(quiet, "oc", 0, FacilityMaps.AttackIndex)));
            Assert.IsEmpty(FacilityConditionText.PlanOpenRows(quiet, Room(quiet, "na", 0, FacilityMaps.AttackIndex)));
            Assert.IsNull(FacilityConditionText.EventOf(quiet, "na"));

            // Alt bayraklar kapalı: na ve oc'nin odaları bugünkü olayla, satır yok
            bal = FacilityDeskKit.Bal();
            bal.facilityKatar = false;
            bal.facilityYalpa = false;
            var sub = Simulation.NewGame(79, bal);
            var subNa = Room(sub, "na", 0, FacilityMaps.AttackIndex);
            var subOc = Room(sub, "oc", 0, FacilityMaps.AttackIndex);
            Assert.AreEqual("asansor", subNa.Event);
            Assert.AreEqual("yag", subOc.Event);
            Assert.IsNull(FacilityConditionText.PlanLine(sub, subNa));
            Assert.IsNull(FacilityConditionText.PlanLine(sub, subOc));
            Assert.IsEmpty(FacilityConditionText.PlanOpenRows(sub, subNa));
            Assert.AreEqual("asansor", FacilityConditionText.EventOf(sub, "na"));
        }

        /// <summary>Ek5-S78: güneş fırtınasının iki cümlesi (şartın açıklaması ve pafta satırı) kuralı tur sayısı vermeden anlatır
        /// (üçün katı, son tur hariç; takvim <c>FacilityOrbitTests.Storm_Schedule_EveryThirdTurn_NotLast</c>'ta).</summary>
        [Test]
        public void StormTexts_TellTheRule_WithoutTurnNumbers()
        {
            foreach (bool en in new[] { false, true })
            {
                if (en) UseEnglish();
                string rule = en ? "every third turn" : "her üçüncü turun sonunda";
                foreach (string text in new[] { Loc.T(Baskin.RegionEvents["yorunge"].Desc), FacilityConditionText.PlanOrbit })
                {
                    StringAssert.Contains(rule, text);
                    Assert.IsFalse(text.Any(c => c >= '2' && c <= '9'), text);
                    if (en) Assert.IsFalse(HasTurkish(text), text);
                }
            }
        }

        /// <summary>
        /// Ek5-Y7a (Ek5-S197 a): baskın tek oda. Oyuncunun okuduğu Core cümleleri (bölge olayları ve özellikleri, binaların notları, önlemler)
        /// üç odalı baskını anlatmaz; kerestenin sayısı her odadaki sayıdır, oluğun sayısı odadan odaya değiştiği için cümlede yoktur.
        /// </summary>
        [Test]
        public void CoreTexts_DescribeTheSingleRoom_AndTheLumberCount()
        {
            var b = new Balance();
            var texts = Baskin.RegionEvents.Values.Concat(Baskin.RegionTraits.Values.Select(t => (t.Name, t.Desc, (string)null))).Select(t => t.Item2)
                .Concat(GameData.Regions.SelectMany(r => new[] { r.BuildingNote, r.FacilityNote }))
                .Concat(FacilityCounters.Classes.SelectMany(c => new[] { 1, 2 }.Select(level => FacilityCounters.Desc(b, c, level))))
                .Where(t => !string.IsNullOrEmpty(t)).ToList();
            Assert.Greater(texts.Count, 30);
            foreach (string t in texts)
                foreach (string old in new[] { "ara oda", "giriş oda", "hedef odas", "hedefte", "dönüşte", "sonraki vagon", "sonraki oda", "her odada", "ilk ziyaret", "ayır)" })
                    StringAssert.DoesNotContain(old, t.ToLower(new System.Globalization.CultureInfo("tr-TR")));

            for (uint seed = 1; seed <= 5; seed++)
                foreach (var room in FacilityMaps.For(seed).Region("sa"))
                    StringAssert.Contains("odada " + room.Parts.Count(p => p.Kind == "kereste") + " tane", Baskin.RegionEvents["kereste"].Desc, room.Id);
            StringAssert.DoesNotContain("bulunur", Baskin.RegionEvents["oluk"].Desc);
        }
    }
}
