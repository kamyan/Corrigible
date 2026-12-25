using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Büyük sandık mekaniği kalktı (geliştirici, 25 Aralık 2026): kazanılan ikmal baskınının operasyon raporunda sandık satırı yok, oda raporunun
    /// sandık alanı hep "0" yazılır (kayıt biçimi aynı kaldı). Sandığın kazancını ve rapor satırını sınayan eski testler git geçmişindedir.
    /// </summary>
    public class FacilityBigCrateReportTests
    {
        DeskLang lang;

        [SetUp] public void Remember() { lang = DeskLoc.Instance.Lang; DeskLoc.Instance.SetLanguage(DeskLang.Tr); }
        [TearDown] public void Restore() => DeskLoc.Instance.SetLanguage(lang);

        [Test]
        public void NoCrateRow_InTheReport_NorInTheRecord()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            Assert.AreEqual("loot", sim.S.Raid.Params.MissionKind, "ilk tesis baskını ikmal");
            var last = FacilityDeskKit.Rep(FacilityMaps.AttackIndex, end: "won", squad: sim.S.Raid.Params.Squad.Count);
            last.Last = true; last.Success = true; last.Cargo = 0;
            Assert.AreEqual("0", new RoomReport { CargoDog = true }.Encode().Split('|')[17], "sandık alanı");
            Assert.IsTrue(sim.AdvanceRaidRoom(last).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            var report = OperationReportBuilder.Build(sim);
            Assert.IsNotEmpty(report.Results);
            Assert.IsFalse(report.Results.Any(r => r.Label.Contains("sandık")), string.Join(" | ", report.Results.Select(r => r.Label)));
        }
    }
}
