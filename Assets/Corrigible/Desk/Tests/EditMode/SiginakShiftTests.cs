using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Sığınak Aşama 8: vardiya raporu iki anlık görüntüden (K6b'deki V.014 → 015 sayıları, işaretler, düzeltme satırları),
    /// YAPILAMADI satırları, Türkçe sayı ekleri, dizinin atlanması, yan dosya biçimi ve sahne bağlantıları.
    /// </summary>
    public class SiginakShiftTests
    {
        /// <summary>V.014/K6 tasarım düzeni alarmı vardiyada +1 çizer; tek kip denge turundan (2026-11-22) beri varsayılan 0,5, burada 1 sabit.</summary>
        static Simulation NewLiberation(double fon = 100) => LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false, startFon = fon, liberationAlarmPerShift = 1 });

        static string N(double v) => DeskFormat.Number(v, 1);
        static string S(double v) => DeskFormat.Signed(v, 1);

        /// <summary>K6 fikstürü: V.014, sığınak PROMPT §7'deki gibi, Doğu Avrupa 02 baskını başarısız; kol iner.</summary>
        static (ShiftReportInput input, ShiftReportData data) K6(IEnumerable<TelexLine> telex = null)
        {
            var sim = NewLiberation();
            SiginakFixtures.ApplyV014(sim);
            SiginakFixtures.ApplyShelterV014(sim);
            SiginakFixtures.ApplyFailedRaid(sim);
            var before = ShiftReportBuilder.Capture(sim);
            var ledger = ShiftReportBuilder.Ledger(sim);
            var failures = ShiftReportBuilder.Failures(telex ?? Enumerable.Empty<TelexLine>(), before.shift);
            sim.Step();
            var input = ShiftReportBuilder.Input(sim, before, ledger, failures);
            input.code = "014/10";
            return (input, ShiftReportBuilder.Build(input));
        }

        static void Row(ReportRow row, string label, string value, ReportTone tone, bool total = false)
        {
            Assert.AreEqual(label, row.Label);
            Assert.AreEqual(value, row.Value, label);
            Assert.AreEqual(tone, row.Tone, label);
            Assert.AreEqual(total, row.Total, label);
        }

        [Test]
        public void Report_CounterattackDuringShift_IsReportedAndSentToTelex()
        {
            // Anlık karşı saldırı savunma alt bayrağı kapalıyken olur (açıkken eşik kuşatma kurar: FacilityDefenseTextTests)
            var sim = LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false, startFon = 100, facilityDefenseEnabled = false, liberationAlarmPerShift = 1 });
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityDeskKit.ResolveRaid(sim, true);
            sim.S.Alarm = sim.B.liberationAlarmThreshold - sim.B.liberationAlarmPerShift;
            var before = ShiftReportBuilder.Capture(sim);
            sim.Step();
            var input = ShiftReportBuilder.Input(sim, before, ShiftReportBuilder.Ledger(sim), null);
            input.counterCode = "015/03";
            var d = ShiftReportBuilder.Build(input);
            string lost = Loc.F("{0} · {1:00} {2}", "VERITY", 1, Loc.T("Teknik depo"));
            Assert.AreEqual(Loc.F("{0} yeniden işgal altında · sivil güven −{1}", lost, sim.B.liberationCounterattackTrust), d.Counterattack);
            // S5b: raporun başında kutu; alarm gözü eşikte kırmızı, ölçek dolu; alarm notu yok, ekip bölümünde alarm satırı yok
            Assert.AreEqual(Loc.T("YZ KARŞI SALDIRISI"), d.CounterTitle);
            Assert.AreEqual("015/03", d.CounterCode);
            Assert.AreEqual(Loc.F("{0} yeniden işgal altında.", lost), d.CounterText);
            int steps = (int)sim.B.liberationAlarmThreshold;
            Assert.IsTrue(d.Alarm.Alert);
            Assert.AreEqual(ReportTone.Alert, d.Alarm.DeltaTone);
            StringAssert.StartsWith(steps + "<size=20>/" + steps, d.Alarm.Value);
            Assert.AreEqual(Loc.F("{0} → {1} · EŞİK", DeskFormat.Number(before.alarm, 0), steps), d.Alarm.Line);
            Assert.AreEqual(steps, d.AlarmCells);
            Assert.IsNull(d.AlarmNote);
            Assert.IsTrue(d.Teams.All(t => t.Label != Loc.T("YZ alarmı")), "alarm dökümde tekrar edilmez");
        }

        [Test]
        public void Report_V014_MatchesK6b()
        {
            var (input, d) = K6();
            Assert.AreEqual(14, input.before.shift);
            Assert.AreEqual(15, input.after.shift);
            Assert.AreEqual(Loc.F("VARDİYA RAPORU · {0:000}", 14), d.Title);
            Assert.AreEqual(Loc.F("{0:000} → {1:000} · bir gün ilerledi", 14, 15), d.Sub);
            Assert.AreEqual("014/10", d.Code);

            // FON: açılış 62,0 · baskın emri OP-02 −12,0 · vardiya geliri 2 + 0,5 × 1 · kapanış 52,5
            Assert.AreEqual(4, d.Funds.Count);
            Row(d.Funds[0], Loc.T("Açılış"), N(62), ReportTone.Plain);
            Row(d.Funds[1], Loc.F("Baskın emri · OP-{0:00}", 2), S(-12), ReportTone.Bad);
            Row(d.Funds[2], Loc.T("Vardiya geliri"), S(2.5), ReportTone.Good);
            Assert.AreEqual(Loc.F("{0} + {1} × {2} özgür bölge", DeskFormat.Number(2, 0), DeskFormat.Number(0.5, 1), 1), d.Funds[2].Note);
            Row(d.Funds[3], Loc.T("Kapanış"), N(52.5), ReportTone.Plain, true);
            Assert.AreEqual(62, d.Opening, 1e-9);
            Assert.AreEqual(52.5, d.Closing, 1e-9);
            Assert.AreEqual(d.Opening + input.ledger.Sum(e => e.fon) + d.Income, d.Closing, 1e-9, "satırlar kapanışa çıkar");

            // ÖZET (S5a): ERZAK 20,6/30 · 14 vardiya yeter · −1,4; YZ ALARMI +1 ölçekle; FON 62,0 → 52,5
            Assert.AreEqual(Loc.T("ERZAK"), d.Supplies.Label);
            Assert.AreEqual(N(20.6) + "<size=20>/30</size>", d.Supplies.Value);
            Assert.AreEqual((S(-1.4), ReportTone.Bad), (d.Supplies.Delta, d.Supplies.DeltaTone));
            Assert.AreEqual(Loc.F("{0} vardiya yeter", 14), d.Supplies.Line, "S3'ün hesabı: ⌊20,6 ÷ 1,4⌋");
            Assert.AreEqual(ShelterViewBuilder.ShiftsLeft(20.6, -1.4), 14);
            Assert.AreEqual(Loc.T("YZ ALARMI"), d.Alarm.Label);
            Assert.AreEqual("+1", d.Alarm.Delta);
            Assert.AreEqual(ReportTone.Plain, d.Alarm.DeltaTone, "alarmın artısı yeşil değil");
            Assert.IsFalse(d.Alarm.Alert);
            Assert.AreEqual((int)input.after.alarm, d.AlarmCells);
            Assert.AreEqual(10, d.AlarmSteps);
            Assert.AreEqual(8, d.AlarmHighFrom);
            Assert.AreEqual(Loc.F("{0} → {1} · {2} karşı saldırı", DeskFormat.Number(input.before.alarm, 0), DeskFormat.Number(input.after.alarm, 0),
                TrNumber.WithLocative(10, "0")), d.Alarm.Line);
            // Ek5-S79: kırılan sunucu alarmı düşürmez; eşikte alarm sıfırlanır, YZ son geri alınan kanadı kuşatır
            Assert.AreEqual(Loc.T("Alarmı her vardiya ve her başarısız baskın yükseltir. Eşikte alarm sıfırlanır ve YZ son geri alınan kanadı kuşatır."), d.AlarmNote);
            Assert.AreEqual(N(52.5), d.FundsEye.Value);
            Assert.AreEqual((S(-9.5), ReportTone.Bad), (d.FundsEye.Delta, d.FundsEye.DeltaTone), "FON gözü vardiyanın bütünü");
            Assert.AreEqual(Loc.F("{0} → {1}", N(62), N(52.5)), d.FundsEye.Line);
            Assert.IsNull(d.CounterTitle);

            // ÜRETİM: toplama +1,4 · tüketim −2,8 · zırh plakası 0/3 ±0 (döküm yarıda); erzakın toplamı özette, dökümde yok
            Assert.AreEqual(3, d.Production.Count);
            Row(d.Production[0], Loc.T("Erzak toplama"), S(1.4), ReportTone.Good);
            Assert.AreEqual(Loc.F("yaşam alanı · {0} kişi", 2), d.Production[0].Note);
            Row(d.Production[1], Loc.T("Erzak tüketimi"), S(-2.8), ReportTone.Bad);
            Assert.AreEqual(Loc.F("{0} kişi × {1}", 8, DeskFormat.Number(0.35, 2)), d.Production[1].Note);
            Row(d.Production[2], Loc.F("Zırh plakası · {0}/{1}", 0, 3), "±0", ReportTone.Neutral);
            Assert.IsNull(d.Production[2].Badge);
            Assert.AreEqual(Loc.F("{0} kişi × {1} · plaka {2} malzeme", 2, DeskFormat.Number(0.25, 2), 4), d.Production[2].Note);
            Assert.AreEqual(0.5, input.after.plateProgress, 1e-9);
            Assert.IsFalse(d.Production.Any(r => r.Total), "erzak satırı tekrar edilmez");

            Assert.AreEqual(Loc.T("→ revir onarılırsa yaralar sarılır"), d.Analyst);

            // EKİP: Teknisyen düştü (3 → 2 gün), yerine yedek çıkar; revir hasarlı. Fikstür vardiyayı kapıdaki ziyaretçiyi
            // açmadan kapatır: kapı satırı ekibin altında; alarm özette (dökümde satırı yok)
            Assert.AreEqual(Loc.T("EKİP"), d.TeamTitle);
            Assert.AreEqual(2, d.Teams.Count);
            StringAssert.StartsWith(Loc.F("Kapı · {0}", ""), d.Teams[1].Label);
            Assert.AreEqual(Loc.T("AÇILMADI"), d.Teams[1].Value);
            Assert.IsTrue(d.Teams[1].HideIcon, "kapı satırında ekip simgesi yok");
            Assert.AreEqual(1, input.door.Count);
            Assert.AreEqual(input.before.alarm + 1, input.after.alarm, 1e-9);
            Assert.IsNull(d.Counterattack);
            Assert.AreEqual(Loc.F("{0} · {1} yaralı", Loc.T("Alfa"), 1), d.Teams[0].Label);
            Assert.AreEqual(Loc.T("YEDEKLE HAZIR"), d.Teams[0].Value);
            StringAssert.Contains(Loc.T("Revir hasarlı: yara sarılmadı."), d.Teams[0].Detail);
            StringAssert.Contains(Loc.F("{0} yaralı: {1} gün.", Baskin.UnitTypes["tek"].Name, 2), d.Teams[0].Detail);
            Assert.IsFalse(d.TeamReturned);

            // Sayaç fişleri: +1 · +2,5 · −1,4 · ±0
            Assert.AreEqual(("+1", ReportTone.Good), d.Slips[0]);
            Assert.AreEqual((S(2.5), ReportTone.Good), d.Slips[1]);
            Assert.AreEqual((S(-1.4), ReportTone.Bad), d.Slips[2]);
            Assert.AreEqual(("±0", ReportTone.Neutral), d.Slips[3]);
            Assert.AreEqual(Loc.F("VARDİYA {0} BAŞLAT", TrNumber.WithAccusative(15, "000", true)), d.Action);
        }

        [Test]
        public void ToneRule_PlusGreen_MinusInk_ZeroGrey_RedOnlyForThreshold()
        {
            // İşaret metinde: artı “+”, eksi U+2212, sıfır “±0”
            Assert.AreEqual(S(2.5), ShiftReportBuilder.Delta(2.5, 1));
            StringAssert.StartsWith("+", ShiftReportBuilder.Delta(2.5, 1));
            StringAssert.StartsWith("\u2212", ShiftReportBuilder.Delta(-1.4, 1));
            Assert.AreEqual("±0", ShiftReportBuilder.Delta(0.04, 1));
            Assert.AreEqual(ReportTone.Good, ShiftReportBuilder.Tone(2.5, 1));
            Assert.AreEqual(ReportTone.Bad, ShiftReportBuilder.Tone(-1.4, 1));
            Assert.AreEqual(ReportTone.Neutral, ShiftReportBuilder.Tone(0.04, 1));
            // Renk: + yeşil, − mürekkep, ±0 gri; kırmızı yalnız uyarı (alarm eşiği, işgal)
            var t = SiginakTheme.Active;
            Assert.AreEqual(t.ColorOf("report.positive"), t.ColorOf(ShiftReportBuilder.ToneColor(ReportTone.Good)));
            Assert.AreEqual(t.ColorOf("ink"), t.ColorOf(ShiftReportBuilder.ToneColor(ReportTone.Bad)), "eksi mürekkep");
            Assert.AreEqual(t.ColorOf("report.neutral"), t.ColorOf(ShiftReportBuilder.ToneColor(ReportTone.Neutral)));
            Assert.AreEqual(t.ColorOf("report.counterAttackLine"), t.ColorOf(ShiftReportBuilder.ToneColor(ReportTone.Alert)));
            foreach (ReportTone tone in System.Enum.GetValues(typeof(ReportTone)))
                if (tone != ReportTone.Alert) Assert.AreNotEqual(t.ColorOf("report.counterAttackLine"), t.ColorOf(ShiftReportBuilder.ToneColor(tone)), tone.ToString());
            // Raporun bütün satırları ve fişleri kurala uyar
            var (_, d) = K6();
            foreach (var row in d.Funds.Concat(d.Production).Where(r => !r.Total && r.Tone != ReportTone.Plain))
            {
                if (row.Value.StartsWith("+")) Assert.AreEqual(ReportTone.Good, row.Tone, row.Label);
                else if (row.Value.StartsWith("\u2212")) Assert.AreEqual(ReportTone.Bad, row.Tone, row.Label);
                else Assert.AreEqual(("±0", ReportTone.Neutral), (row.Value, row.Tone), row.Label);
            }
            foreach (var (text, tone) in d.Slips)
                Assert.AreEqual(text.StartsWith("+") ? ReportTone.Good : text == "±0" ? ReportTone.Neutral : ReportTone.Bad, tone, text);
        }

        [Test]
        public void Report_FailedTelexLines_OnlyClosingShift()
        {
            var telex = new[]
            {
                new TelexLine { code = "013/04", status = "YAPILAMADI", message = "dün", kind = TelexKind.Failed },
                new TelexLine { code = "014/07", status = "EMİR UYGULANDI", message = "baskın", kind = TelexKind.Done },
                new TelexLine { code = "014/08", status = "YAPILAMADI", message = "Revir onarımı: malzeme yetersiz (24 gerekli / 19 var)", kind = TelexKind.Failed },
            };
            var (_, d) = K6(telex);
            Assert.AreEqual(1, d.Failures.Count);
            Assert.AreEqual(("014/08", "Revir onarımı: malzeme yetersiz (24 gerekli / 19 var)"), d.Failures[0]);
            Assert.IsNull(d.MoreFailures);

            var many = Enumerable.Range(1, 6).Select(i => new TelexLine { code = $"014/{i:00}", message = "x", kind = TelexKind.Failed });
            (_, d) = K6(many);
            Assert.AreEqual(ShiftReportBuilder.MaxFailures, d.Failures.Count);
            Assert.AreEqual(Loc.F("… ve {0} satır daha", 2), d.MoreFailures);
        }

        /// <summary>Elle kurulan anlık görüntü: uzmanların yarası (T, E, A), Teknisyenin yatacağı gün, revir, baskına çıktı mı.</summary>
        static ShiftSnapshot Snap(int shift, double fon, double supplies, int[] wounds = null, int techDown = 0, int infirmaryLevel = 0,
            int infirmaryWorkers = 0, bool busy = false, bool canRaid = true)
        {
            var s = new ShiftSnapshot
            {
                shift = shift, fon = fon, supplies = supplies, suppliesCapacity = 40, materials = 10, materialsCapacity = 100,
                population = 8, idle = 0, freeRegions = 2, regions = 12, plates = 0, plateCapacity = 1,
            };
            s.rooms.Add(new ShiftRoomSnapshot { id = ShelterLogic.Living, level = 1, workers = 4 });
            s.rooms.Add(new ShiftRoomSnapshot { id = ShelterLogic.Radio, level = 1, workers = 2 });
            s.rooms.Add(new ShiftRoomSnapshot { id = ShelterLogic.Workshop, level = 1, workers = 2 });
            s.rooms.Add(new ShiftRoomSnapshot { id = ShelterLogic.Infirmary, level = infirmaryLevel, workers = infirmaryWorkers });
            var team = new ShiftTeamSnapshot { id = "alfa", name = "Alfa", busy = busy, canRaid = canRaid };
            for (int i = 0; i < Simulation.Roles.Length; i++)
                team.members.Add(new ShiftMemberSnapshot { role = Simulation.Roles[i], wounds = wounds != null && i < wounds.Length ? wounds[i] : 0, down = i == 0 ? techDown : 0 });
            s.teams.Add(team);
            return s;
        }

        static ShiftReportInput Synthetic(ShiftSnapshot before, ShiftSnapshot after, params ShiftLedgerEntry[] ledger) => new ShiftReportInput
        {
            before = before, after = after, ledger = ledger.ToList(), incomeCentral = 2, incomeRegional = 1,
            rates = new ShiftRates
            {
                dailyFunds = 2, regionIncome = 0.5, suppliesPerWorker = 1, suppliesPerResident = 0.2, platesPerWorker = 0.25, plateMaterials = 4,
                healPerWorker = 0.34, starvingMultiplier = 0.5, workersPerLevel = 2, healingDays = 1, healingWorkers = 1, restHeal = 1,
            },
        };

        [Test]
        public void Report_Signs_CorrectionRows_AndLedgerLabels()
        {
            // Depo sınırı: 38 + 4 − 1,6 = 40,4 → 40 (−0,4 düzeltme); atölye bir plaka döktü (−4 malzeme); gelirden başka fon hareketi (“Diğer”)
            var before = Snap(20, 30, 38);
            var after = Snap(21, 34, 40);
            after.plates = 1; after.materials = 6;
            var input = Synthetic(before, after,
                new ShiftLedgerEntry { kind = "shelter_upgrade", id = ShelterLogic.Infirmary, fon = -12, number = 1 },
                new ShiftLedgerEntry { kind = "shelter_upgrade", id = ShelterLogic.Workshop, fon = -10, number = 2 },
                new ShiftLedgerEntry { kind = "raidres", id = "eeu_1", fon = 22, number = 1 });
            var d = ShiftReportBuilder.Build(input);

            Assert.AreEqual(30 - (-12 - 10 + 22), d.Opening, 1e-9);
            Row(d.Funds[1], Loc.F("Onarım · {0}", ShelterLogic.RoomName(ShelterLogic.Infirmary)), S(-12), ReportTone.Bad);
            Row(d.Funds[2], Loc.F("Geliştirme · {0} SV{1}", ShelterLogic.RoomName(ShelterLogic.Workshop), 2), S(-10), ReportTone.Bad);
            Row(d.Funds[3], Loc.F("Baskın ödülü · OP-{0:00}", 1), S(22), ReportTone.Good);
            Row(d.Funds[4], Loc.T("Vardiya geliri"), S(3), ReportTone.Good);
            Row(d.Funds[5], Loc.T("Diğer"), S(1), ReportTone.Good);
            Row(d.Funds[6], Loc.T("Kapanış"), N(34), ReportTone.Plain, true);

            Row(d.Production[2], Loc.F("Depo sınırı · {0}", 40), S(-0.4), ReportTone.Bad);
            Row(d.Production[3], Loc.F("Zırh plakası · {0}/{1}", 1, 1), "+1", ReportTone.Good);
            Assert.IsNull(d.Production[3].Badge);
            Assert.AreEqual(Loc.F("{0} kişi × {1} · plaka {2} malzeme", 2, DeskFormat.Number(0.25, 2), 4), d.Production[3].Note);
            Assert.AreEqual(Loc.T("DEPO DOLU"), ShiftReportBuilder.Build(Synthetic(after, Snap(22, 36, 40))).Production.Single(r => r.Badge != null).Badge, "depo doluyken döküm bekler");
            Assert.AreEqual(4, d.Production.Count, "erzakın toplamı özette (ERZAK gözü)");
            Assert.AreEqual(N(40) + "<size=20>/40</size>", d.Supplies.Value);
            Assert.AreEqual((S(2), ReportTone.Good), (d.Supplies.Delta, d.Supplies.DeltaTone));
            Assert.AreEqual(Loc.T("erzak artıyor"), d.Supplies.Line);
            Assert.AreEqual(("±0", ReportTone.Neutral), (ShiftReportBuilder.Delta(0.04, 1), ShiftReportBuilder.Tone(0.04, 1)), "yuvarlanınca sıfır");
            Assert.AreEqual(ReportTone.Bad, ShiftReportBuilder.Tone(-0.05, 1));
            Assert.IsNull(d.Analyst, "boşta kişi ve yaralı yok: öneri yok");
            Assert.AreEqual(Loc.F("{0} · hazır", Loc.T("Alfa")), d.Teams[0].Label);
        }

        [Test]
        public void Analyst_WarnsWhenGatherersCannotFeedTheShelter()
        {
            // Yaşam alanı dolu (seviye 1, 2 kişi), 16 kişi: toplama 2, tüketim 3,2; boşta kimse yok
            ShiftReportData Report(double supplies)
            {
                var after = Snap(10, 10, supplies);
                after.population = 16;
                after.Room(ShelterLogic.Living).workers = 2;
                return ShiftReportBuilder.Build(Synthetic(Snap(9, 10, supplies), after));
            }
            Assert.AreEqual(Loc.F("→ erzak {0} vardiyaya yeter, ikmale çık", 4), Report(5).Analyst, "5 / 1,2 → 4 vardiya");
            Assert.AreEqual(Loc.T("→ erzak bitti, ikmale çık"), Report(0).Analyst);
            Assert.IsNull(Report(20).Analyst, "erzak daha 16 vardiya yeter: öneri yok");
        }

        [Test]
        public void Report_TeamWounds_RestInfirmaryAndReturn()
        {
            // Baskınsız vardiya: dinlenme her ayaktaki uzmanı bir toparlar (2), kalanını revir sarar (1)
            var d = ShiftReportBuilder.Build(Synthetic(Snap(9, 10, 20, new[] { 2, 1, 0 }, 0, 1, 1), Snap(10, 13, 21.4, new[] { 0, 0, 0 }, 0, 1, 1)));
            Assert.AreEqual(Loc.F("{0} · uzmanlar", Loc.T("Alfa")), d.Teams[0].Label);
            Assert.AreEqual(Loc.F("yara {0} → {1}", 3, 0), d.Teams[0].Value);
            StringAssert.Contains(Loc.F("Dinlenme {0} yara toparladı.", 2), d.Teams[0].Detail);
            StringAssert.Contains(Loc.F("Revir {0} yara sardı.", 1), d.Teams[0].Detail);
            Assert.IsNull(d.Analyst, "yara kalmadı, boşta kişi yok");

            // Baskın vardiyası, revirde kimse yok: yara kalır, neden yazılır
            d = ShiftReportBuilder.Build(Synthetic(Snap(9, 10, 20, new[] { 1, 0, 0 }, 0, 1, 0, true), Snap(10, 13, 21.4, new[] { 1, 0, 0 }, 0, 1, 0)));
            Assert.AreEqual(Loc.F("yara {0} → {1}", 1, 1), d.Teams[0].Value);
            StringAssert.Contains(Loc.T("Revirde görevli yok: yara sarılmadı."), d.Teams[0].Detail);

            // Teknisyen yatıyor, yedek yok: ekip bekler, ne zaman hazır olacağı yazılır
            d = ShiftReportBuilder.Build(Synthetic(Snap(9, 10, 20, null, 3, canRaid: false), Snap(10, 13, 21.4, null, 2, canRaid: false)));
            Assert.AreEqual(Loc.T("BEKLİYOR"), d.Teams[0].Value);
            StringAssert.Contains(Loc.F("Teknisyen kalkana kadar baskın yok: vardiya {0} hazır.", TrNumber.WithLocative(12)), d.Teams[0].Detail);
            Assert.IsFalse(d.TeamReturned);

            // Teknisyen kalktı: ekip cepheye döner (teleks)
            d = ShiftReportBuilder.Build(Synthetic(Snap(9, 10, 20, null, 1, canRaid: false), Snap(10, 13, 21.4, null, 0)));
            StringAssert.Contains(Loc.F("{0} ayağa kalktı.", Baskin.UnitTypes["tek"].Name), d.Teams[0].Detail);
            Assert.AreEqual(Loc.T("HAZIR"), d.Teams[0].Value);
            Assert.IsTrue(d.TeamReturned);
        }

        [Test]
        public void Ledger_RaidOrderRepairAndReward_FromSimulation()
        {
            var sim = NewLiberation();
            sim.Shelter.Materials = 50;
            Assert.IsTrue(sim.ShelterUpgrade(ShelterLogic.Infirmary).Ok);
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityDeskKit.ResolveRaid(sim, true);
            var ledger = ShiftReportBuilder.Ledger(sim);
            Assert.AreEqual(new[] { "shelter_upgrade", "liberation_raid", "raidres" }, ledger.Select(e => e.kind).ToArray());
            Assert.AreEqual(1, ledger[0].number, "revir 0 → 1: onarım");
            Assert.AreEqual(1, ledger[1].number, "OP-01");
            Assert.AreEqual("weu_1", ledger[2].id);
            Assert.AreEqual(1, ledger[2].number);
            Assert.AreEqual(sim.B.liberationLootFunds, ledger[2].fon, 1e-9);
        }

        [Test]
        public void TrNumber_PicksSuffixFromSpokenLastWord()
        {
            Assert.AreEqual("İ", TrNumber.Accusative(15, true));
            Assert.AreEqual("YI", TrNumber.Accusative(16, true));
            Assert.AreEqual("U", TrNumber.Accusative(19, true));
            Assert.AreEqual("Yİ", TrNumber.Accusative(20, true));
            Assert.AreEqual("Ü", TrNumber.Accusative(3, true));
            Assert.AreEqual("da", TrNumber.Locative(16));
            Assert.AreEqual("de", TrNumber.Locative(17));
            Assert.AreEqual("te", TrNumber.Locative(15));
            Assert.AreEqual("ta", TrNumber.Locative(40));
            Assert.AreEqual("da", TrNumber.Locative(10));
            Assert.AreEqual("de", TrNumber.Locative(100));
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                Assert.AreEqual("015'İ", TrNumber.WithAccusative(15, "000", true));
                Assert.AreEqual("016'da", TrNumber.WithLocative(16));
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual("015", TrNumber.WithAccusative(15, "000", true), "İngilizcede ek yok");
            }
            finally { DeskLoc.Instance.SetLanguage(lang); }
        }

        [Test]
        public void Sequence_Skip_FiresRemainingCuesInOrder()
        {
            var go = new GameObject("Sequence");
            try
            {
                var seq = go.AddComponent<ShiftSequence>();
                var fired = new List<(ShiftSequence.Cue cue, bool skipped)>();
                seq.Play((c, s) => fired.Add((c, s)));
                Assert.IsTrue(seq.Playing);
                seq.Skip();
                Assert.IsFalse(seq.Playing);
                Assert.AreEqual(new[] { ShiftSequence.Cue.Counters, ShiftSequence.Cue.Telex, ShiftSequence.Cue.Generator, ShiftSequence.Cue.Camera,
                    ShiftSequence.Cue.Report, ShiftSequence.Cue.End }, fired.Select(f => f.cue).ToArray());
                Assert.IsTrue(fired.All(f => f.skipped));
                Assert.AreEqual(1, ShiftSequence.AmbientScale, "oda ışığı geri geldi");
                seq.Skip();
                Assert.AreEqual(6, fired.Count, "ikinci atlama bir şey yapmaz");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ReportInput_SurvivesJsonRoundTrip()
        {
            var (input, d) = K6(new[] { new TelexLine { code = "014/08", status = "YAPILAMADI", message = "m", kind = TelexKind.Failed } });
            var copy = JsonUtility.FromJson<ShiftReportInput>(JsonUtility.ToJson(input));
            var again = ShiftReportBuilder.Build(copy);
            Assert.AreEqual(d.Funds.Select(r => r.Label + r.Value), again.Funds.Select(r => r.Label + r.Value));
            Assert.AreEqual(d.Production.Select(r => r.Label + r.Value + r.Badge), again.Production.Select(r => r.Label + r.Value + r.Badge));
            Assert.AreEqual(d.Teams[0].Detail, again.Teams[0].Detail);
            Assert.AreEqual(d.Failures, again.Failures);
            Assert.AreEqual(d.Analyst, again.Analyst);
        }

        [Test]
        public void DeskGameScene_ShiftIsWired()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var shift = roots.SelectMany(g => g.GetComponentsInChildren<SiginakShift>(true)).Single();
                var so = new SerializedObject(shift);
                foreach (var f in new[] { "game", "surface", "desk", "rig", "map", "shiftSwitch", "telex", "counters", "sequence", "report", "tray", "view",
                             "briefing", "close" })
                    Assert.IsNotNull(so.FindProperty(f).objectReferenceValue, f);
                var desk = roots.SelectMany(g => g.GetComponentsInChildren<SiginakDesk>(true)).Single();
                Assert.AreSame(shift, new SerializedObject(desk).FindProperty("shift").objectReferenceValue);
                // Revizyon 3 · Aşama 4: kartlı oyunun fiş kodu SiginakShiftClose'a taşındı; eski alanlar kalktı (PLAN W5, §2.2 #7)
                var close = roots.SelectMany(g => g.GetComponentsInChildren<SiginakShiftClose>(true)).Single();
                Assert.AreSame(close, so.FindProperty("close").objectReferenceValue);
                Assert.AreSame(close, new SerializedObject(desk).FindProperty("shiftClose").objectReferenceValue);
                Assert.AreSame(shift.gameObject, close.gameObject, "kapanış Shift controller'da");
                foreach (var gone in new[] { "receiptMachine", "receiptFade", "planningBoard" })
                    Assert.IsNull(so.FindProperty(gone), "SiginakShift." + gone + " kalktı");
                var cs = new SerializedObject(close);
                foreach (var f in new[] { "shiftSwitch", "tray", "telex", "rig", "view", "briefing", "game", "surface", "desk" })
                    Assert.AreSame(so.FindProperty(f).objectReferenceValue, cs.FindProperty(f).objectReferenceValue, "kapanış ve vardiya aynı " + f);

                var report = (ShiftReportView)so.FindProperty("report").objectReferenceValue;
                Assert.IsFalse(report.gameObject.activeSelf, "rapor kapalı başlar");
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, report.GetComponentInParent<Canvas>(true).renderMode);
                var view = new SerializedObject(report);
                Assert.AreEqual(8, view.FindProperty("fundsRows").arraySize);
                Assert.AreEqual(6, view.FindProperty("productionRows").arraySize);
                Assert.AreEqual(4, view.FindProperty("failures").arraySize);
                // Ekip bölümü: Alfa + kapı; kapı satırı ekip simgesini gizleyebilsin
                var teamRows = view.FindProperty("teamRows");
                Assert.AreEqual(3, teamRows.arraySize, "ekip ve kapı (yedek yuva)");
                for (int i = 0; i < teamRows.arraySize; i++)
                {
                    var icon = (UnityEngine.UI.Image)teamRows.GetArrayElementAtIndex(i).FindPropertyRelative("icon").objectReferenceValue;
                    Assert.IsNotNull(icon, "ekip satırı simgesi " + i);
                    Assert.IsTrue(icon.transform.IsChildOf(((GameObject)teamRows.GetArrayElementAtIndex(i).FindPropertyRelative("root").objectReferenceValue).transform));
                }

                // Revizyon 2 · S5: Overlay sol 24 · üst 274, 540 px; karşı saldırı kutusu, üç göz, on hücreli alarm ölçeği
                foreach (var f in new[] { "sheet", "paper", "shadow", "group", "counterBox", "counterStamp", "counterHover", "counterTitle", "counterCode",
                             "counterText", "cellFill", "cellFrame", "alarmNote", "action", "actionHover", "actionFace", "actionShadow" })
                    Assert.IsNotNull(view.FindProperty(f).objectReferenceValue, f);
                var eyes = view.FindProperty("eyes");
                Assert.AreEqual(3, eyes.arraySize);
                for (int i = 0; i < 3; i++)
                    foreach (var f in new[] { "root", "group", "hover", "label", "delta", "value", "line" })
                        Assert.IsNotNull(eyes.GetArrayElementAtIndex(i).FindPropertyRelative(f).objectReferenceValue, "göz " + i + " · " + f);
                Assert.AreEqual(10, view.FindProperty("alarmCells").arraySize);
                var sheet = (RectTransform)view.FindProperty("sheet").objectReferenceValue;
                Assert.AreEqual(new Vector2(0, 1), sheet.anchorMin);
                Assert.AreEqual(new Vector2(0.5f, 1), sheet.pivot);
                Assert.AreEqual(540, sheet.sizeDelta.x, 0.5f);
                Assert.AreEqual(new Vector2(24 + 270, -274), sheet.anchoredPosition);
                Assert.IsFalse(((GameObject)view.FindProperty("counterBox").objectReferenceValue).activeSelf, "karşı saldırı kutusu kapalı başlar");

                var sequence = (ShiftSequence)so.FindProperty("sequence").objectReferenceValue;
                var amber = (Light)new SerializedObject(sequence).FindProperty("amber").objectReferenceValue;
                Assert.IsNotNull(amber);
                Assert.IsFalse(amber.enabled, "amber ışık yalnız dizide");
                Assert.AreEqual(LightType.Point, amber.type);

                var tray = (EvrakTray)so.FindProperty("tray").objectReferenceValue;
                Assert.IsFalse(((GameObject)new SerializedObject(tray).FindProperty("sheet").objectReferenceValue).activeSelf, "rapor yokken tepsi boş");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
