using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// 26 Aralık 2026 · İlk baskının tanıtım penceresi (<see cref="RaidGuidePopupView"/>): iki dilde taşmaz, ışın tutmaz, yanan şeyin
    /// yanında durur ve hiçbirini örtmez. Sahnesiz.
    /// </summary>
    public sealed class RaidGuidePopupTests
    {
        static float N(string key) => RaidTheme.Active.Number("hud.ek5.tour." + key);

        [Test]
        public void Popup_FitsInBothLanguages_AndHoldsNoRays([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            RaidPanelsRig.With(r =>
            {
                DeskLoc.Instance.SetLanguage(lang);
                var popup = r.Hud.GuidePopup; Assert.IsNotNull(popup, "HUD'a bağlı");
                Assert.IsNull(popup.Shown, "kapalı başlar");
                foreach (var g in popup.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget, g.name + " ışın tutmaz");
                foreach (var (head, lines) in new[]
                {
                    (Loc.T("Ekibin"), new[] { Loc.T("Kişiyi seç, yürüyeceği kareye tıkla.") }),
                    (Loc.T("Hedef: kasayı al ve çık"), new[] { Loc.T("Alınca ekibi girdiği kapıdan çıkar.") }),
                    (Loc.T("Hedef: sunucuyu kır ve çık"), new[] { Loc.T("Kırınca ekibi girdiği kapıdan çıkar.") }),
                    (Loc.T("Telsiz istasyonları"), new[] { Loc.T("Hepsi yıkılırsa iletişim kesilir"), Loc.T("ve baskın kaybedilir.") }),
                })
                {
                    popup.Show(head, lines, new[] { new Rect(800, 500, 160, 160) });
                    Assert.AreEqual(head, popup.Shown);
                    var texts = popup.GetComponentsInChildren<TMP_Text>().Where(t => t.gameObject.activeInHierarchy).ToArray();
                    Assert.AreEqual(lines.Length + 1, texts.Length, head);
                    foreach (var t in texts)
                    {
                        Assert.LessOrEqual(t.GetPreferredValues(t.text).x, N("widthPx") - 2 * N("padPx") + .5f, lang + ": " + t.text);
                        Assert.GreaterOrEqual(t.fontSize, 14, lang + ": " + t.text + " okunur punto");
                    }
                }
                popup.Hide(); Assert.IsNull(popup.Shown);
            });
        }

        [Test]
        public void Place_StaysBesideTheThings_CoversNone_KeepsInside()
        {
            var size = new Vector2(340, 110); var safe = Rect.MinMaxRect(412, 210, 1896, 948); const float gap = 16;
            Vector2 At(params Rect[] things) => RaidGuidePopupView.Place(size, things, safe, gap);
            var one = new Rect(900, 500, 160, 160);
            Assert.AreEqual(new Vector2(one.xMax + gap, one.center.y - 55), At(one), "sağında");
            Assert.AreEqual(1700 - gap - 340, At(new Rect(1700, 500, 160, 160)).x, .01f, "sağda yer yoksa solunda");
            // Yan yana üç şey: hiçbirini örtmez
            var three = new[] { new Rect(500, 600, 160, 160), new Rect(660, 540, 160, 160), new Rect(820, 480, 160, 160) };
            var box = new Rect(At(three), size);
            foreach (var t in three) Assert.IsFalse(t.Overlaps(box));
            foreach (float x in new[] { 420f, 1000, 1730 }) foreach (float y in new[] { 215f, 500, 780 })
            {
                var b = new Rect(At(new Rect(x, y, 160, 160)), size);
                Assert.IsTrue(b.xMin >= safe.xMin && b.xMax <= safe.xMax && b.yMin >= safe.yMin && b.yMax <= safe.yMax, x + "," + y);
                Assert.IsFalse(b.Overlaps(new Rect(x, y, 160, 160)), x + "," + y);
            }
        }
    }
}
