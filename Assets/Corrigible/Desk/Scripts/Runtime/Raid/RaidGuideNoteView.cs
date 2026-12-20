using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının rehber notu (Ek5-E8a; PROMPT_rev6_ek5.md §3.7 "Rehber notu", tasarımın <c>ui7.js</c>'i): sarı şeritli çelik panelde REHBER ve adım,
    /// başlık, metin, altta altı çizili eylemler. Sol altta durur; orası doluyken sağ altta, inceleme kartı o zaman notun üstüne çıkar (Ek5-V207).
    /// Boyu metnin satır sayısındandır, alt kenarından büyür. Yalnız gösterir: hangi adımda, ne zaman ve hangi tarafta duracağını çağıran bilir.
    /// <para>HUD'un kökündedir, köşelerin grubunda değil: sonuç adımının notu baskın bitince de okunur. Değerler <see cref="RaidTheme"/>'den
    /// (raid_tokens <c>hud.ek5.guide</c>).</para>
    /// </summary>
    public sealed class RaidGuideNoteView : MonoBehaviour
    {
        const string Key = "hud.ek5.guide.", Ink = "hud.ek5.ink.", Act = Key + "action.";

        [SerializeField] SteelPanelGraphic panel;
        [Tooltip("Not sağ alttayken onun üstünde duran kart.")]
        [SerializeField] RaidInspectCardView inspectCard;
        [SerializeField] TMP_Text head, step, title, body;
        [Header("Eylemler")]
        [Tooltip("Solda: SONRAKİ (oklu) ya da ANLADIM.")]
        [SerializeField] Button ok;
        [SerializeField] TMP_Text okLabel;
        [SerializeField] SteelPartGraphic okLine;
        [SerializeField] Image okArrow;
        [Tooltip("Sağda: EĞİTİMİ BİTİR.")]
        [SerializeField] Button skip;
        [SerializeField] TMP_Text skipLabel;
        [SerializeField] SteelPartGraphic skipLine;

        public event Action OkClicked, SkipClicked;

        (string head, string step, string title, string body, string ok, string skip, bool right) shown;

        void Awake()
        {
            ok.onClick.AddListener(() => OkClicked?.Invoke());
            skip.onClick.AddListener(() => SkipClicked?.Invoke());
        }

        /// <summary>
        /// Notu yazar ve yerine koyar; her karede çağrılabilir. Eylemler veriden: bilgi adımında ikisi de (<see cref="TutorialNoteData.Ok"/> oklu),
        /// bekleme adımında (<see cref="TutorialNoteData.ShowOk"/> kapalı) yalnız <see cref="TutorialNoteData.Skip"/>, İLK KEZ notunda Skip boş:
        /// yalnız ANLADIM, oksuz.
        /// </summary>
        /// <param name="right">Sağ altta; değilse sol altta.</param>
        public void Show(TutorialNoteData d, bool right)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            string onward = d.ShowOk ? d.Ok : null;
            var next = (d.Head, d.Step, d.Title, d.Body, onward, d.Skip, right);
            if (gameObject.activeSelf && shown.Equals(next)) return;
            shown = next;
            gameObject.SetActive(true);

            string side = Key + (right ? "right." : "left.");
            float width = t.Number(side + "widthPx"), inner = width - 2 * t.Number(Key + "padPx"), line = t.Number(Key + "stepPx");
            Color yellow = t.Get(Key + "ink"), second = t.Get(Ink + "ink2");
            head.text = d.Head; t.steelText.Paint(head, t.Get(Ink + "mute"));
            step.text = d.Step; t.steelText.Paint(step, yellow);
            title.text = d.Title; t.steelText.Paint(title, t.Get(Ink + "ink"));
            RaidPersonCardView.Fit(title, t.Number(Key + "title.font[2]"), inner);
            body.rectTransform.sizeDelta = new Vector2(inner, body.rectTransform.sizeDelta.y);
            body.text = "<line-height=" + line.ToString(System.Globalization.CultureInfo.InvariantCulture) + ">" + d.Body; t.steelText.Paint(body, second);
            // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
            int lines = Mathf.CeilToInt(body.GetPreferredValues(body.text, inner, float.PositiveInfinity).y / line);

            Place(t, side, right, width, t.Number(Key + "headPx") + lines * line + t.Number(Key + "footPx"));
            Write(t, ok, okLabel, okLine, onward, yellow, !string.IsNullOrEmpty(d.Skip));
            Write(t, skip, skipLabel, skipLine, d.Skip, second, false);
        }

        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            inspectCard.StandOn(0);
        }

        void Place(RaidTheme t, string side, bool right, float width, float height)
        {
            var r = panel.rectTransform; float x = t.Number(side + "atPx[0]"), y = t.Number(side + "atPx[1]");
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(right ? 1 : 0, 0);
            r.anchoredPosition = new Vector2(right ? -x : x, y);
            r.sizeDelta = new Vector2(width, height);
            inspectCard.StandOn(right ? y + height + t.Number(Key + "inspectGapPx") : 0);
        }

        /// <summary>Eylemin yazısı; tıklama kutusu ve alt çizgisi yazının eninden.</summary>
        void Write(RaidTheme t, Button button, TMP_Text label, SteelPartGraphic line, string text, Color ink, bool arrow)
        {
            button.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;
            label.text = text; t.steelText.Paint(label, ink);
            float width = label.GetPreferredValues(text).x, pad = t.Number(Act + "hitPx[0]");
            if (button == ok) okArrow.gameObject.SetActive(arrow);
            if (arrow)
            {
                // Libre Franklin'de → yok: ayrı doku (inceleme kartının satır oku)
                okArrow.color = ink;
                okArrow.rectTransform.anchoredPosition = new Vector2(pad + width + t.Number(Act + "arrow.atPx[0]"), okArrow.rectTransform.anchoredPosition.y);
                width += t.Number(Act + "arrow.advancePx");
            }
            ((RectTransform)button.transform).sizeDelta = new Vector2(width + 2 * pad, t.Number(Act + "hitPx[1]"));
            line.color = ink;
            line.rectTransform.sizeDelta = new Vector2(width + 2 * t.Number(Act + "line.overPx"), t.Number(Act + "line.heightPx"));
        }
    }
}
