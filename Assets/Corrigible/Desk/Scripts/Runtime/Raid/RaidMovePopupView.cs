using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kişi kartında üstünde durulan hamlenin küçük penceresi (25 Aralık 2026): hamlenin adı, ne yaptığını gösteren kısa canlandırma ve en çok iki
    /// kısa satır. Kartın üstünde durur, tahtayı örtmez ve ışın tutmaz. Kullanılamayan satırda da açılır. Girdi kapalıyken (geçiş, makine evresi,
    /// canlandırma, duraklatma), kurallar kartı ya da bir onay açıkken gizlidir.
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.move</c>). Yalnız satırın verisini gösterir
    /// (<see cref="RaidCardRow.Move"/>); kuralı bilmez. Zamanı ölçeksiz akar. <see cref="RaidHudView"/> sürer.</para>
    /// </summary>
    public sealed class RaidMovePopupView : MonoBehaviour
    {
        const string Key = "hud.ek5.move.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text title;
        [SerializeField] RawImage picture;
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [SerializeField] RaidMoveClipLibrary clips;

        string shown, waiting, playing;
        float held, clock;
        RaidMoveClipLibrary.Clip clip;

        public RaidMoveClipLibrary Clips => clips;
        /// <summary>Gösterilen hamlenin kimliği; pencere kapalıyken null.</summary>
        public string Shown => gameObject.activeSelf ? shown : null;
        public RawImage Picture => picture;

        /// <summary>Pencere açılabilir mi: oyuncunun sırası, girdi açık, üstünü örten bir şey yok.</summary>
        public static bool Allowed(RaidViewModel vm, bool intro) => vm != null && !intro && vm.Phase == "player" && !vm.Locked && !vm.Paused && !vm.Finished
            && vm.UnitCard != null && vm.FieldLog == null && !vm.RulesOpen && !vm.EndConfirm && !vm.RetreatArmed;

        /// <summary>Her karede: <paramref name="row"/> üstünde durulan satır (yoksa null). İlk açılış kısa bir bekleyişten sonra; pencere açıkken
        /// başka satıra geçince beklemeden değişir.</summary>
        public void Step(RaidCardRow row, RectTransform card, float seconds)
        {
            string id = row != null && !string.IsNullOrEmpty(row.Move) ? row.Move : null;
            var t = RaidTheme.Active;
            if (id == null || t == null) { Hide(); return; }
            if (!gameObject.activeSelf)
            {
                held = waiting == id ? held + seconds : 0;
                waiting = id;
                if (held < t.Number(Key + "delayS")) return;
            }
            string film = string.IsNullOrEmpty(row.MoveClip) ? id : row.MoveClip;
            if (!gameObject.activeSelf || shown != id || playing != film) { shown = id; playing = film; clock = 0; clip = clips != null ? clips.Find(film) : null; gameObject.SetActive(true); }
            else clock += seconds;
            Draw(t, row, card);
        }

        public void Hide()
        {
            shown = waiting = null; held = 0;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        void Draw(RaidTheme t, RaidCardRow row, RectTransform card)
        {
            float width = t.Number(Key + "widthPx"), pad = t.Number(Key + "padPx"), inner = width - 2 * pad, y = t.Number(Key + "headPx");
            title.text = row.MoveTitle; t.steelText.Paint(title, t.Get(Ink + "ink"));
            RaidPersonCardView.Fit(title, t.Number(Key + "title.font[2]"), inner);

            picture.gameObject.SetActive(clip != null);
            if (clip != null)
            {
                if (picture.texture != clip.atlas) picture.texture = clip.atlas;
                picture.uvRect = clips.Uv(clip, FrameAt(clock, clip.frames, clips.framesPerSecond, t.Number(Key + "restS")));
                y += t.Number(Key + "picturePx[1]") + t.Number(Key + "pictureGapPx");
            }
            float step = t.Number(Key + "row.stepPx");
            for (int i = 0; i < lines.Length; i++)
            {
                string text = row.MoveLines != null && i < row.MoveLines.Length ? row.MoveLines[i] : null;
                bool on = !string.IsNullOrEmpty(text);
                lines[i].gameObject.SetActive(on);
                if (!on) continue;
                lines[i].text = text; t.steelText.Paint(lines[i], t.Get(Ink + (i == 0 ? "ink" : "ink2")));
                RaidPersonCardView.Fit(lines[i], t.Number(Key + "row.font[2]"), inner);
                lines[i].rectTransform.anchoredPosition = new Vector2(pad, -(y + t.Number(Key + "row.baselinePx")));
                y += step;
            }
            var size = new Vector2(width, y + t.Number(Key + "footPx"));
            var r = panel.rectTransform;
            if (r.sizeDelta != size) r.sizeDelta = size;
            // Kartın üstünde; kart çok uzarsa sol üstteki panellerin altında kalır
            float top = ((RectTransform)r.parent).rect.height - t.Number(Key + "topPx");
            float bottom = card.anchoredPosition.y + card.sizeDelta.y + t.Number(Key + "gapPx");
            var at = new Vector2(card.anchoredPosition.x, Mathf.Min(bottom, top - size.y));
            if (r.anchoredPosition != at) r.anchoredPosition = at;
        }

        /// <summary>Oynatılan kare: baştan sona bir kez, sonda <paramref name="rest"/> sn durur, sonra baştan.</summary>
        public static int FrameAt(float seconds, int frames, float perSecond, float rest)
        {
            if (frames <= 1 || perSecond <= 0) return 0;
            float loop = frames / perSecond + Mathf.Max(0, rest);
            return Mathf.Min(frames - 1, Mathf.FloorToInt(Mathf.Repeat(seconds, loop) * perSecond));
        }
    }
}
