using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Sayaç rayı (22 Aralık 2026, <c>Docs/UI_Rev6/SonSalter_SayacRayi/PROMPT.md</c> §5), gerçek DeskGame'de, Play'de: rayda FON yok, beş
    /// sayaç (VARDİYA · ERZAK · HAMMADDE · ÖZGÜR BÖLGE · GÜVEN) simülasyonun değerlerini gösterir (yeni harekâtta ve kayıttan devamda).
    /// Fon 23 Aralık 2026'da oyundan kalktı (fişteki "Fon yetersiz" satırı ve titremesi de): yerine tutmayan başka bir emir denenir. Kadrodan
    /// biri yatarken görev fişi devre dışı, BEDEL "1 vardiya"; BASKIN EMRİ VER'e basılınca (Enter yolu) emir reddedilir, teleks "YAPILAMADI"
    /// satırını basar, komut yazılmaz, RNG çekilmez; hata yazılmaz. TR ve EN. Kişinin yatırılması test kurulumudur (kayda girmez).
    /// </summary>
    public sealed class CounterRailPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.TearDown();
        }

        static readonly string[] Names = { "VARDİYA", "ERZAK", "HAMMADDE", "ÖZGÜR BÖLGE", "GÜVEN" };

        /// <summary>Rayın beş sayacı, çarkları durunca simülasyonun değerlerinde; FON plakası yok.</summary>
        static IEnumerator RailShowsFive(string when)
        {
            var bank = BoardPlayKit.Find<CounterBank>();
            Assert.AreEqual(5, bank.PlateCount, when + ": beş plaka");
            CollectionAssert.AreEqual(Names, Enumerable.Range(0, 5).Select(i => bank.Plate((CounterBank.Slot)i).Label.GetComponent<DeskLocText>().Source).ToArray(),
                when + ": plakaların sırası");
            Assert.IsFalse(bank.GetComponentsInChildren<DeskLocText>(true).Any(t => t.Source == "FON"), when + ": rayda FON yok");
            var wheels = bank.GetComponentsInChildren<CounterWheel>(true);
            Assert.AreEqual(12, wheels.Length, when + ": on iki çark");
            yield return BoardPlayKit.WaitFor(() => !wheels.Any(w => w.Rolling), 6, when + ": çarklar durmadı");
            var sim = BoardPlayKit.Sim;
            var lib = sim.S.Liberation;
            Assert.AreEqual(BoardPlayKit.Surface.Shift, bank[CounterBank.Slot.Shift].Value, 1e-9, when + ": VARDİYA");
            Assert.AreEqual(sim.Shelter.Supplies, bank[CounterBank.Slot.Supplies].Value, 1e-9, when + ": ERZAK");
            Assert.AreEqual(sim.Shelter.Materials, bank[CounterBank.Slot.Materials].Value, 1e-9, when + ": HAMMADDE");
            Assert.AreEqual(lib.Regions.Count(r => r.Completed), bank[CounterBank.Slot.FreeRegions].Value, 1e-9, when + ": ÖZGÜR BÖLGE");
            Assert.AreEqual(sim.S.Trust, bank[CounterBank.Slot.Trust].Value, 1e-9, when + ": GÜVEN");
            for (int i = 0; i < 5; i++)
            {
                var m = bank[(CounterBank.Slot)i];
                var ws = m.GetType().GetField("wheels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(m) as CounterWheel[];
                long shown = ws.Aggregate(0L, (acc, w) => acc * 10 + w.Digit);
                long want = (long)Math.Min(m.Max, Math.Max(0, Math.Floor(m.Value + 1e-6)));
                Assert.AreEqual(want, shown, when + ": " + Names[i] + " çarkları");
            }
        }

        [UnityTest]
        public IEnumerator BlockedRaid_PostsTelex_NoCommand_NoFonOnRail_InBothLanguages()
        {
            yield return BoardPlayKit.LoadDesk();
            yield return RailShowsFive("yeni harekât");
            var sim = BoardPlayKit.Sim;
            var map = Object.FindFirstObjectByType<SiginakMap>();
            var slip = Object.FindFirstObjectByType<OperationSlip>(FindObjectsInactive.Include);
            var telex = ShiftPlayKit.Telex;
            var press = typeof(SiginakMap).GetMethod("SlipAction", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(press, "SiginakMap.SlipAction");
            // Kadrodan biri yatıyor (bellekte): emir Core gerekçesiyle tutmaz
            var down = sim.Board.Person(sim.PlanningSquad()[0].PersonId);
            Assert.IsNotNull(down, "kadroda kişi var");
            down.Down = 2;
            Assert.AreEqual(PlanningBoardData.FieldJobs.Length - 1, sim.PlanningSquad().Count, "kadro eksik");
            var before = BoardPlayKit.Snapshot();
            foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(lang);
                map.ShowMissions();
                yield return ShiftPlayKit.WaitForPose(SiginakPose.Map);
                yield return BoardPlayKit.WaitFor(() => map.SlipOpen, 2, lang + ": görev fişi açılmadı");
                yield return BoardPlayKit.WaitSeconds(.7f);
                Assert.AreEqual(SlipActionState.Disabled, slip.ActionState, lang + ": kadro eksik, düğme devre dışı");
                int failed = telex.Lines.Count(l => l.status == Loc.T("YAPILAMADI"));
                press.Invoke(map, null);
                Assert.AreEqual(failed + 1, telex.Lines.Count(l => l.status == Loc.T("YAPILAMADI")), lang + ": teleks YAPILAMADI");
                StringAssert.Contains(Loc.T("Yatan yaralı önce dinlenmeli."), telex.Lines.Last(l => l.status == Loc.T("YAPILAMADI")).message,
                    lang + ": Core gerekçesi teleksten");
                Assert.IsNull(sim.S.Raid, lang + ": baskın başlamadı");
                Assert.AreEqual(before, BoardPlayKit.Snapshot(), lang + ": komut yazılmadı, RNG çekilmedi");
                Assert.IsTrue(map.SlipOpen, lang + ": fiş açık kaldı");
            }
            down.Down = 0;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.ContinueDesk();
            yield return RailShowsFive("kayıttan devam");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
