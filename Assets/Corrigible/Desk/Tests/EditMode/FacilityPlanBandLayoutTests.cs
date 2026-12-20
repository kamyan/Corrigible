using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 3.11 (K23): üç paftanın yeri (<see cref="FacilityPlanBandLayout"/>, saf). 1920 / 1728 / 1440 × 1080 (16:9, 16:10, 4:3), fiş
    /// solda ya da sağda, kadro raporu kapalı ya da açık. Sığdığında paftalar HUD'da, fişle ve raporla kesişmez, alt kenarları teleks
    /// şeridinin üstünde (yukarıdan ≤ 1006), 2/3 ötekilerden stagger kadar aşağıda, sıra soldan sağa giriş, ara, hedef. 1920'de rapor
    /// kapalıyken düz diziliş ve karedeki yer (705–1885); dar oranda yelpaze (her pafta en az 150 px görünür); 4:3'te rapor açıkken gizli.
    /// Değerler token önerisinin (space.planBand.*, space.planSheet.size) aynısı; görev fişi 600 × 944, (52, space.slipAt[1]); rapor 470 × 650.
    /// Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 1): paftalar tasarımdaki yerde (at[1] 148; alt kenarlar yukarıdan 932 / 965;
    /// 4r'nin at[1] 330'u kalktı), fiş plakaların altında (slipAt[1] 67); plakalar, pencereler ve tuşlarla örtüşme sahnede
    /// <c>Rev6Ek4RoomLayoutTests.Scene_E3Step4r_MapPoseSlipAndPlansClearPlatesAndKeys</c>.
    /// </summary>
    public sealed class FacilityPlanBandLayoutTests
    {
        const float H = 1080, SlipW = 600, SlipH = 944, SlipX = 52, ReportW = 470, ReportH = 650, ReportGapX = 14, ReportGapY = 10;
        /// <summary>Fişin üstten payı (space.slipAt[1]; E3 4r'de 62 → 67).</summary>
        static float SlipTop => SiginakTheme.Active.NumberOf("space.slipAt[1]", 62);

        // Ek 4 · E3 4e (K13; 0c'nin kenar uydurması): değerler tokendan (space.planBand.*, space.planSheet.size)
        static FacilityPlanBandLayout.Spec Spec()
        {
            var t = SiginakTheme.Active;
            return new FacilityPlanBandLayout.Spec
            {
                Sheet = new Vector2(t.NumberOf("space.planSheet.size[0]", 0), t.NumberOf("space.planSheet.size[1]", 0)),
                Gap = t.NumberOf("space.planBand.gap", 0), Stagger = t.NumberOf("space.planBand.stagger", 0),
                Edge = t.NumberOf("space.planBand.at[0]", 0), Bottom = t.NumberOf("space.planBand.at[1]", 0), SlipGap = 14,
                Tilt = new[] { t.NumberOf("space.planBand.tilt[0]", 0), t.NumberOf("space.planBand.tilt[1]", 0), t.NumberOf("space.planBand.tilt[2]", 0) },
            };
        }

        /// <summary>Fişin HUD kutusu (sol alt orijin).</summary>
        static Rect Slip(float w, bool right) =>
            new Rect(right ? w - SlipX - SlipW : SlipX, H - SlipTop - SlipH, SlipW, SlipH);

        /// <summary>Kadro raporu fişin üst iç köşesinde (Rev6 3.11: üst kenardan 10 aşağı).</summary>
        static Rect Report(Rect slip, bool right) =>
            new Rect(right ? slip.xMin - ReportGapX - ReportW : slip.xMax + ReportGapX, slip.yMax - ReportGapY - ReportH, ReportW, ReportH);

        static Rect SheetRect(FacilityPlanBandLayout.Result r, int i, Vector2 size) =>
            new Rect(r.Centers[i] - size / 2, size);

        static IEnumerable<(float w, bool right, bool report)> Cases()
        {
            foreach (var w in new[] { 1920f, 1728f, 1440f })
                foreach (var right in new[] { false, true })
                    foreach (var report in new[] { false, true })
                        yield return (w, right, report);
        }

        [Test]
        public void EveryCase_StaysInTheHud_ClearOfSlipAndReport_AboveTheTelex()
        {
            var s = Spec();
            foreach (var (w, right, open) in Cases())
            {
                string name = w + (right ? " fiş sağda" : " fiş solda") + (open ? " rapor açık" : "");
                var slip = Slip(w, right);
                Rect? report = open ? Report(slip, right) : (Rect?)null;
                var r = FacilityPlanBandLayout.Solve(new Vector2(w, H), slip, right, report, s);
                Assert.AreEqual(3, r.Centers.Length, name);
                CollectionAssert.AreEqual(s.Tilt, r.Tilt, name + ": dönüş tokendan");
                if (!r.Fits) continue;
                var hud = new Rect(0, 0, w, H);
                Assert.IsTrue(hud.Contains(r.Band.min) && hud.Contains(r.Band.max), name + ": bant HUD'da " + r.Band);
                Assert.IsFalse(r.Band.Overlaps(slip), name + ": bant fişi örtmez");
                if (report is Rect rep) Assert.IsFalse(r.Band.Overlaps(rep), name + ": bant raporu örtmez");
                for (int i = 0; i < 3; i++)
                {
                    var sheet = SheetRect(r, i, s.Sheet);
                    Assert.GreaterOrEqual(sheet.yMin, H - 1006 - 0.01f, name + ": pafta " + i + " teleks şeridinin üstünde");
                    Assert.GreaterOrEqual(sheet.xMin, r.Band.xMin, name);
                    Assert.LessOrEqual(sheet.xMax, r.Band.xMax, name);
                    Assert.GreaterOrEqual(sheet.yMin, r.Band.yMin, name);
                    Assert.LessOrEqual(sheet.yMax, r.Band.yMax, name);
                    Assert.IsFalse(sheet.Overlaps(slip), name + ": pafta " + i + " fişi örtmez");
                    if (report is Rect rp) Assert.IsFalse(sheet.Overlaps(rp), name + ": pafta " + i + " raporu örtmez");
                }
                Assert.AreEqual(r.Centers[0].y - s.Stagger, r.Centers[1].y, 0.01f, name + ": 2/3 aşağıda");
                Assert.AreEqual(r.Centers[0].y, r.Centers[2].y, 0.01f, name);
                Assert.AreEqual(s.Bottom + s.Sheet.y / 2, r.Centers[0].y, 0.01f, name + ": alttan at[1]");
                Assert.Less(r.Centers[0].x, r.Centers[1].x, name + ": sıra soldan sağa");
                Assert.Less(r.Centers[1].x, r.Centers[2].x, name);
                if (right) Assert.GreaterOrEqual(SheetRect(r, 0, s.Sheet).xMin, s.Edge - 0.01f, name + ": dış kenardan at[0]");
                else Assert.LessOrEqual(SheetRect(r, 2, s.Sheet).xMax, w - s.Edge + 0.01f, name + ": dış kenardan at[0]");
            }
        }

        [Test]
        public void At1920_ReportClosed_FlatRowLikeTheFrame()
        {
            var s = Spec();
            var r = FacilityPlanBandLayout.Solve(new Vector2(1920, H), Slip(1920, false), false, null, s);
            Assert.IsTrue(r.Fits);
            Assert.IsFalse(r.Fanned, "düz diziliş");
            // Ek 4 · E3 4e: tasarımın merkezleri 889,8 / 1291,8 / 1694,0 × 763,5 / 797,9 / 765,9 (≤ 2 px; ortak alt kenar 1/3 ve 3/3'ü birlikte tutar)
            Assert.AreEqual(700, SheetRect(r, 0, s.Sheet).xMin, 0.01f, "1/3'ün sol kenarı");
            Assert.AreEqual(1080, SheetRect(r, 0, s.Sheet).xMax, 0.01f);
            Assert.AreEqual(1102, SheetRect(r, 1, s.Sheet).xMin, 0.01f);
            Assert.AreEqual(1884, SheetRect(r, 2, s.Sheet).xMax, 0.01f, "3/3'ün sağ kenarı");
            // Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 1: paftalar aşağıda, tasarımdaki yerde): at[1] 330 → 148 (4r'nin tuş
            // rayının üstündeki bandı kalktı; alt kenarlar 750 / 783 → 932 / 965). Fiş açıkken paftalar tuş rayının iki tuşunu örter
            // (geliştirici kabul etti); fiş kapanınca paftalar da kapanır (FacilityPlanPlayTests)
            Assert.AreEqual(932, H - SheetRect(r, 0, s.Sheet).yMin, 0.01f, "1/3 alt kenarı yukarıdan 932");
            Assert.AreEqual(965, H - SheetRect(r, 1, s.Sheet).yMin, 0.01f, "2/3 alt kenarı yukarıdan 965");
            var design = new[] { new Vector2(889.8f, 763.5f), new Vector2(1291.8f, 797.9f), new Vector2(1694.0f, 765.9f) };
            for (int i = 0; i < 3; i++)
                Assert.Less(Vector2.Distance(new Vector2(r.Centers[i].x, H - r.Centers[i].y), design[i]), 2f, "pafta " + (i + 1) + " merkezi tasarıma ≤ 2 px");

            var mirror = FacilityPlanBandLayout.Solve(new Vector2(1920, H), Slip(1920, true), true, null, s);
            Assert.IsFalse(mirror.Fanned);
            Assert.AreEqual(36, SheetRect(mirror, 0, s.Sheet).xMin, 0.01f, "aynada sol altta");
            Assert.AreEqual(1220, SheetRect(mirror, 2, s.Sheet).xMax, 0.01f);
        }

        [Test]
        public void NarrowScreens_Fan_ReportOn4x3_Hides()
        {
            var s = Spec();
            foreach (var w in new[] { 1728f, 1440f })
                foreach (var right in new[] { false, true })
                {
                    var r = FacilityPlanBandLayout.Solve(new Vector2(w, H), Slip(w, right), right, null, s);
                    Assert.IsTrue(r.Fits, w + " sığar");
                    Assert.IsTrue(r.Fanned, w + ": yelpaze");
                    Assert.GreaterOrEqual(r.Centers[1].x - r.Centers[0].x, 150f, w + ": her pafta en az 150 px görünür");
                }
            // 1920'de rapor açıkken yelpaze (raporun yanından), 4:3'te rapor açıkken gizli
            var at1920 = FacilityPlanBandLayout.Solve(new Vector2(1920, H), Slip(1920, false), false, Report(Slip(1920, false), false), s);
            Assert.IsTrue(at1920.Fits);
            Assert.IsTrue(at1920.Fanned);
            var at1440 = FacilityPlanBandLayout.Solve(new Vector2(1440, H), Slip(1440, false), false, Report(Slip(1440, false), false), s);
            Assert.IsFalse(at1440.Fits, "4:3'te rapor açıkken paftalar gizli (punto küçülmez)");
            var mirror1440 = FacilityPlanBandLayout.Solve(new Vector2(1440, H), Slip(1440, true), true, Report(Slip(1440, true), true), s);
            Assert.IsFalse(mirror1440.Fits, "aynada da");
        }

        [Test]
        public void DegenerateSpec_NoTilt_DefaultsToZero()
        {
            var s = Spec();
            s.Tilt = null;
            var r = FacilityPlanBandLayout.Solve(new Vector2(1920, H), Slip(1920, false), false, null, s);
            Assert.IsTrue(r.Tilt.All(t => t == 0));
        }
    }
}
