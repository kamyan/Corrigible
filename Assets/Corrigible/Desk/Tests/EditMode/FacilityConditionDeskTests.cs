using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 12, parça P4a (aşama 12 tasarımı §11.1, §11.6, §11.8): masanın Katar ve Yalpa yüzeyleri, sahnesiz kurucularla. Görev
    /// fişinin OLAY satırı ve kimlik emre yazılan şartı okur (<see cref="Simulation.RegionEvent"/>: bayrak açıkken "Katar"/"Yalpa", kapalıyken
    /// bugünkü olay), bina satırının hover'ı şartın notunu (<see cref="Simulation.RegionNote"/>); operasyon raporunda kenardan düşenin satırı
    /// "vagondan düştü · 5 vardiya yatış" (Alert; yatış Core'un sonuçta yazdığı değer, vardiya geçince de aynı). Kurulum
    /// <see cref="FacilityDeskKit.Reach"/> (yalnız komutlar); tahta kurulumu test ışınlamasıdır, rapor ve sonuç gerçek komutlardan.
    /// </summary>
    public sealed class FacilityConditionDeskTests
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

        static SlipField EventRow(OperationSlipData d) => d.Fields.FirstOrDefault(f => f.Label == Loc.T("OLAY"));

        static void AssertEventRow(Simulation sim, string region, string evId)
        {
            var d = LiberationMapBuilder.Slip(sim, region);
            var row = EventRow(d);
            Assert.IsNotNull(row, region + ": OLAY satırı");
            var ev = Baskin.RegionEvents[evId];
            Assert.AreEqual(Loc.T(ev.Name), row.Value, region);
            Assert.AreEqual(Loc.T(ev.Desc), row.HoverLine, region);
            Assert.AreEqual(Loc.F("OLAY · {0}", DeskText.Upper(Loc.T(ev.Name))), row.HoverTitle, region);
            Assert.LessOrEqual(d.Fields.Count, LiberationMapBuilder.SlipFieldsMax, region + ": beş SAHA yuvası");
            StringAssert.Contains(Loc.T(ev.Name) + ": " + Loc.T(ev.Desc), LiberationMapBuilder.Identity(region, true, sim), region + ": kimlik");
        }

        [Test]
        public void Slip_EventRow_KatarAndYalpa_SubFlagsOffTodaysEvent()
        {
            var sim = FacilityDeskKit.Reach(79, "na");
            Assert.AreEqual("na", sim.S.Liberation.CurrentRegion, "Reach: na cephe");
            Assert.IsNull(sim.S.Raid);
            AssertEventRow(sim, "na", "katar");
            AssertEventRow(sim, "oc", "yalpa");
            Assert.AreEqual("Katar", EventRow(LiberationMapBuilder.Slip(sim, "na")).Value);
            Assert.AreEqual("Yalpa", EventRow(LiberationMapBuilder.Slip(sim, "oc")).Value);
            // Emir aynı şartı taşır (okuyucu = emir = tahta)
            FacilityDeskKit.StartFirst(sim);
            Assert.AreEqual("katar", sim.S.Raid.Params.Event);

            // Öbür bölgelerin kimliği imza makinesi alt bayrağından bağımsız
            var on = FacilityDeskKit.New();
            var legacySignature = FacilityDeskKit.Bal();
            legacySignature.facilitySignatureMachines = false;
            var legacy = Simulation.NewGame(79, legacySignature);
            // §B.9: cn ve sea'nin şartı robot kol ve yürüyen yol
            AssertEventRow(sim, "cn", "robotkol");
            AssertEventRow(sim, "sea", "yuruyenyol");
            AssertEventRow(sim, "in", "kabin");
            AssertEventRow(sim, "me", "varil");
            AssertEventRow(sim, "af", "oluk");
            AssertEventRow(sim, "eeu", "bolme");
            AssertEventRow(sim, "sa", "kereste");
            AssertEventRow(sim, "ru", "koridor");
            AssertEventRow(sim, "jk", "istif");
            foreach (var def in GameData.Regions.Where(r => r.Id != "na" && r.Id != "oc" && r.Id != "cn" && r.Id != "sea" && r.Id != "in" && r.Id != "me" && r.Id != "af" && r.Id != "eeu" && r.Id != "sa" && r.Id != "ru" && r.Id != "jk"))
            {
                Assert.AreEqual(GameData.Region(def.Id).Event, FacilityConditionText.EventOf(on, def.Id), def.Id);
                Assert.AreEqual(LiberationMapBuilder.Identity(def.Id, true), LiberationMapBuilder.Identity(def.Id, true, legacy), def.Id);
            }
            // Simülasyonsuz kimlik bugünkü gibi (eski çağıranlar)
            StringAssert.Contains("Yük asansörü", LiberationMapBuilder.Identity("na", true));

            // Alt bayraklar kapalı: tesis açık ama bugünkü olay
            var bal = FacilityDeskKit.Bal();
            bal.facilityKatar = false;
            bal.facilityYalpa = false;
            var sub = Simulation.NewGame(79, bal);
            AssertEventRow(sub, "na", "asansor");
            AssertEventRow(sub, "oc", "yag");

            // Bölge olayları kapalı: OLAY satırı yok (bugünkü gibi)
            bal = FacilityDeskKit.Bal();
            bal.liberationRegionEvents = false;
            var quiet = Simulation.NewGame(79, bal);
            Assert.IsNull(EventRow(LiberationMapBuilder.Slip(quiet, "na")));
            Assert.IsNull(EventRow(LiberationMapBuilder.Slip(quiet, "oc")));
        }

        [Test]
        public void Slip_EventRow_English()
        {
            UseEnglish();
            var sim = FacilityDeskKit.New();
            Assert.AreEqual("Train", EventRow(LiberationMapBuilder.Slip(sim, "na")).Value);
            Assert.AreEqual("Roll", EventRow(LiberationMapBuilder.Slip(sim, "oc")).Value);
            AssertEventRow(sim, "na", "katar");
            AssertEventRow(sim, "oc", "yalpa");
        }

        [Test]
        public void Slip_BuildingHover_ReadsTheRegionNote()
        {
            var sim = FacilityDeskKit.New();
            foreach (var def in GameData.Regions)
            {
                var d = LiberationMapBuilder.Slip(sim, def.Id);
                Assert.AreEqual(sim.RegionNote(def.Id), d.BuildingHoverLine, def.Id);
                // Ek 4 · E3 4d (tasarım K23, cevap Q7): kartlı oyunda cephenin bina satırı sıradaki kanadı da yazar ("bina · kanat 01");
                // öbür bölgelerde yalnız bina. Hover'ın başlığı yine yalnız bina
                var next = sim.NextLiberationSector(def.Id);
                bool front = sim.Board != null && def.Id == sim.S.Liberation.CurrentRegion && !sim.LiberationRegion(def.Id).Completed && next != null;
                Assert.AreEqual(front ? Loc.F("{0} · {1}", def.Building, Loc.F("kanat {0:00}", next.Index + 1)) : def.Building, d.Building, def.Id);
                Assert.AreEqual(Loc.F("BİNA · {0}", DeskText.Upper(def.Building)), d.BuildingHoverTitle, def.Id);
            }
            Assert.IsNotNull(sim.Board, "kartlı oyun (4d'nin kanat satırı)");
            Assert.AreEqual("Banka veri merkezi · kanat 01", LiberationMapBuilder.Slip(sim, sim.S.Liberation.CurrentRegion).Building, "cephe: bina · kanat");
            Assert.AreEqual(GameData.Region("na").FacilityNote, LiberationMapBuilder.Slip(sim, "na").BuildingHoverLine, "na: şartın notu");
            Assert.AreEqual(GameData.Region("oc").FacilityNote, LiberationMapBuilder.Slip(sim, "oc").BuildingHoverLine, "oc: şartın notu");
            Assert.AreEqual("Sevkiyat katarı", LiberationMapBuilder.Slip(sim, "na").Building);
            Assert.AreEqual("Yüzer maden platformu", LiberationMapBuilder.Slip(sim, "oc").Building);
            StringAssert.Contains("açık", LiberationMapBuilder.Slip(sim, "na").BuildingHoverLine);
        }

        /// <summary>
        /// Süren na baskınını oynar: kanadın tek odasında (saldırı odası, Katar; Ek 5, Ek5-A7a: G ve GEÇ yok) düz zeminde 2. cep (EMP kiti)
        /// 3. cebi (Kanca; kayıt 28: eski Analist) kuzey kenarından düşürür; kaçışta kalanlar tesisin girişinden çıkar; sonuç raporlardan
        /// (<see cref="Simulation.ResolveRaid"/>). Düşenin kimliği döner.
        /// </summary>
        static string OverboardRaid(Simulation sim)
        {
            FacilityDeskKit.StartFirst(sim);
            Assert.AreEqual("katar", sim.S.Raid.Params.Event);
            var A = sim.OpenRaidRoom();
            Assert.AreEqual(FacilityMaps.AttackIndex, A.Room.Index, "kanadın tek odası");
            Assert.AreEqual("katar", A.Ev?.Id, "saldırı odası Katar");
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = Baskin.CellAt(A, x, y);
                    c.T = "floor"; c.O = null; c.Shutter = false; c.Crate = false; c.Vent = 0; c.Smoke = false;
                }
            FacilityDeskKit.Calm(A);
            var team = A.Units.Where(Baskin.IsSpecialist).OrderBy(u => u.Slot).ToList();
            // Kayıt 28: kadro tek tür (saha); eski rol kimliği cep sırasıdır (2. cep EMP kiti, 3. cep Kanca; FacilityMovesTestKit.IsRole)
            foreach (var u in team)
            {
                (u.X, u.Y) = FacilityMovesTestKit.IsRole(u, "emp") ? (3, 3) : FacilityMovesTestKit.IsRole(u, "ana") ? (3, 0) : (5, 5);
            }
            var ana = team.First(u => FacilityMovesTestKit.IsRole(u, "ana"));
            var emp = team.First(u => FacilityMovesTestKit.IsRole(u, "emp"));
            Assert.IsTrue(Baskin.IsOpenEdge(A, ana.X, ana.Y));
            Assert.IsTrue(Baskin.DoAct(A, emp.Id, 3, 1), "EMP");
            ana = A.Units.First(u => u.Id == ana.Id);
            Assert.IsTrue(ana.Overboard && ana.Dead, "Analist vagondan düştü");
            // Ek5-S7 c: kaçışta kapıda Çık ile çıkar; herkes çıkınca baskın biter
            FacilityDeskKit.StartEscape(A);
            FacilityDeskKit.ToGateCore(A);
            Assert.AreNotEqual("player", A.Phase, "herkes çıktı");
            var ok = sim.AdvanceRaidRoom(sim.RaidRoomReport(A));
            Assert.IsTrue(ok.Ok, "A: " + ok.Msg);
            Assert.IsTrue(sim.RaidRoomsClosed);
            var result = sim.FacilityRaidResult();
            int slot = ana.Slot;
            CollectionAssert.AreEqual(new[] { slot }, result.Overboard);
            var res = sim.ResolveRaid(result);
            Assert.IsTrue(res.Ok, res.Msg);
            return sim.S.RaidLog.Last().LiberationReward.Squad.Single(o => o.PersonId == ana.PersonId).PersonId;
        }

        [Test]
        public void TeamRows_Overboard_LaidUpFive_AndStaysFiveAfterTheShift()
        {
            var sim = FacilityDeskKit.Reach(79, "na");
            string personId = OverboardRaid(sim);
            var log = sim.S.RaidLog.Last();
            var o = log.LiberationReward.Squad.Single(x => x.PersonId == personId);
            Assert.IsTrue(o.Overboard && o.Down && !o.Dead, "kenardan düşen yaşar, yatar");
            Assert.AreEqual(5, sim.Board.Person(personId).Down, "Core: facilityFallInjuryTurns");

            var d = OperationReportBuilder.Build(sim);
            // Kayıt 28: satır kişinin adıyla başlar (rol harfi "A" kalktı; bugün "ad · K", bkz. OperationReportBuilder.cs:307)
            var row = d.Results.Single(r => r.Label.StartsWith(o.PersonName));
            Assert.AreEqual("vagondan düştü · 5 vardiya yatış", row.Value);
            Assert.AreEqual(OperationTone.Alert, row.Tone);
            Assert.IsFalse(d.Results.Any(r => r.Value.Contains("kurtarıldı")), "öbür ikisi ayakta döndü; kenar düşüşü 'kurtarıldı' değil");
            StringAssert.Contains(Loc.F("{0} vagondan düştü; {1} vardiya yatış gerekiyor.", o.PersonName, 5), sim.Board.RaidSummary);

            // Yatış Core'un sonuçta yazdığı değerdir: vardiya geçip kişinin kalan yatışı azalınca rapor yine 5 der
            var printed = sim.PrintShift();
            Assert.IsTrue(printed.Ok, printed.Msg);
            var filed = sim.FileShift(sim.Board.ReceiptId);
            Assert.IsTrue(filed.Ok, filed.Msg);
            Assert.Less(sim.Board.Person(personId).Down, 5, "vardiya geçti");
            var again = OperationReportBuilder.Build(sim, log);
            Assert.AreEqual("vagondan düştü · 5 vardiya yatış", again.Results.Single(r => r.Label == row.Label).Value);

            // Dönüşün alanı değişince satır onu izler (kural kopyalanmaz)
            var tuned = FacilityDeskKit.Reach(79, "na", b => b.facilityFallInjuryTurns = 3);
            string tunedId = OverboardRaid(tuned);
            Assert.AreEqual(3, tuned.Board.Person(tunedId).Down);
            StringAssert.Contains("vagondan düştü · 3 vardiya yatış", string.Join("|", OperationReportBuilder.Build(tuned).Results.Select(r => r.Value)));

            UseEnglish();
            var en = OperationReportBuilder.Build(sim, log);
            StringAssert.Contains("fell off the car · laid up 5 shifts", string.Join("|", en.Results.Select(r => r.Value)));
        }
    }
}
