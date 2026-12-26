using System.Collections.Generic;
using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// İlk baskının tanıtım penceresi (26 Aralık 2026): tahtada yanan şeyin (ekip, kasa, istasyonlar) yanında kısa bir başlık ve en çok iki
    /// satır. Kendi kapanır, onay istemez, ışın tutmaz. Ne zaman ve neyin yanında duracağını <c>RaidCue</c> söyler; kuralı bilmez.
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.tour</c>).</para>
    /// </summary>
    public sealed class RaidGuidePopupView : MonoBehaviour
    {
        const string Key = "hud.ek5.tour.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();

        /// <summary>Görünen başlık; pencere kapalıyken null.</summary>
        public string Shown => gameObject.activeSelf ? title.text : null;
        public RectTransform Panel => panel.rectTransform;

        public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }

        /// <summary>Pencereyi açar. <paramref name="things"/>: yanan şeylerin ekrandaki kutuları (px); pencere birinin yanında, hiçbirini
        /// örtmeden ve HUD'un köşelerinden uzakta durur.</summary>
        public void Show(string head, string[] text, IReadOnlyList<Rect> things)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            gameObject.SetActive(true);
            float width = t.Number(Key + "widthPx"), pad = t.Number(Key + "padPx"), y = t.Number(Key + "headPx"), step = t.Number(Key + "row.stepPx");
            title.text = head; t.steelText.Paint(title, t.Get(Ink + "ink"));
            RaidPersonCardView.Fit(title, t.Number(Key + "title.font[2]"), width - 2 * pad);
            title.rectTransform.anchoredPosition = new Vector2(pad, -t.Number(Key + "title.baselinePx"));
            for (int i = 0; i < lines.Length; i++)
            {
                bool on = i < text.Length;
                lines[i].gameObject.SetActive(on);
                if (!on) continue;
                lines[i].text = text[i]; t.steelText.Paint(lines[i], t.Get(Ink + "ink"));
                RaidPersonCardView.Fit(lines[i], t.Number(Key + "row.font[2]"), width - 2 * pad);
                lines[i].rectTransform.anchoredPosition = new Vector2(pad, -(y + t.Number(Key + "row.baselinePx")));
                y += step;
            }
            var size = new Vector2(width, y + t.Number(Key + "footPx"));
            panel.rectTransform.sizeDelta = size;
            var parent = (RectTransform)panel.rectTransform.parent;
            var canvas = panel.canvas;
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var local = new List<Rect>();
            foreach (var r in things)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, r.min, cam, out var a);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, r.max, cam, out var b);
                local.Add(Rect.MinMaxRect(a.x - parent.rect.xMin, a.y - parent.rect.yMin, b.x - parent.rect.xMin, b.y - parent.rect.yMin));
            }
            var safe = Rect.MinMaxRect(t.Number(Key + "safePx[0]"), t.Number(Key + "safePx[3]"), parent.rect.width - t.Number(Key + "safePx[2]"), parent.rect.height - t.Number(Key + "safePx[1]"));
            panel.rectTransform.anchoredPosition = Place(size, local, safe, t.Number(Key + "gapPx"));
        }

        /// <summary>
        /// Pencerenin sol alt köşesi (kökeni sol alt): bir şeyin sağı, solu, altı ya da üstü; güvenli alanda kalan ve hiçbir şeyi örtmeyen ilk yer.
        /// Yan yerlerde boyu güvenli alana kaydırılır. Hiçbiri tutmazsa ilk şeyin sağı, alana sıkıştırılmış.
        /// </summary>
        public static Vector2 Place(Vector2 size, IReadOnlyList<Rect> things, Rect safe, float gap)
        {
            float X(float x) => Mathf.Clamp(x, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - size.x));
            float Y(float y) => Mathf.Clamp(y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - size.y));
            if (things.Count == 0) return new Vector2(X(safe.center.x - size.x / 2), Y(safe.center.y - size.y / 2));
            for (int side = 0; side < 4; side++)
                foreach (var r in things)
                {
                    var at = side switch
                    {
                        0 => new Vector2(r.xMax + gap, Y(r.center.y - size.y / 2)),
                        1 => new Vector2(r.xMin - gap - size.x, Y(r.center.y - size.y / 2)),
                        2 => new Vector2(X(r.center.x - size.x / 2), r.yMin - gap - size.y),
                        _ => new Vector2(X(r.center.x - size.x / 2), r.yMax + gap),
                    };
                    var box = new Rect(at, size);
                    if (box.xMin < safe.xMin || box.xMax > safe.xMax || box.yMin < safe.yMin || box.yMax > safe.yMax) continue;
                    bool covers = false;
                    foreach (var o in things) covers |= o.Overlaps(box);
                    if (!covers) return at;
                }
            return new Vector2(X(things[0].xMax + gap), Y(things[0].center.y - size.y / 2));
        }
    }
}
