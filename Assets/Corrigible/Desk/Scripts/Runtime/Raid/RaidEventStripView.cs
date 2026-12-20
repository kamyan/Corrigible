using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ekranın üst ortasındaki geçici olay şeridi (Ek5-E11, Ek5-V227; PROMPT_rev6_ek5.md §3.7 "Olay şeridi", tasarımın <c>ui7.js</c>'i): uyanan makineler,
    /// savunmada barikat turu ve dalga, son tur. Haberler (<see cref="RaidViewModel.Events"/>) sırayla, tek tek görünür; reddedilen oda raporu
    /// (<see cref="RaidViewModel.EventHeld"/>) öne geçer ve kalkana dek durur. Oyunu bekletmez, tıklamayı ve imleci tahtaya geçirir. Boşken kapalıdır;
    /// <see cref="RaidHudView"/> yürütür.
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.event</c>); yeri ve fontu prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidEventStripView : MonoBehaviour
    {
        const string Key = "hud.ek5.event.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] SteelPartGraphic mark;
        [SerializeField] TMP_Text text;
        [SerializeField] CanvasGroup group;

        IReadOnlyList<RaidEventModel> events;
        RaidEventModel held, shown;
        int next;
        float age;

        /// <summary>Haberler yayımla gelir; yazı dil değişince de tazelenir.</summary>
        public void Render(RaidViewModel vm)
        {
            // Yeni tahta yeni listedir: eskisinin haberi taşınmaz
            if (!ReferenceEquals(events, vm.Events)) { events = vm.Events; next = 0; shown = null; }
            held = vm.EventHeld;
            if (shown != null) Write(); else gameObject.SetActive(false);
        }

        /// <summary>Şeridi <paramref name="seconds"/> kadar ilerletir.</summary>
        public void Step(float seconds)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            float fade = t.Number(Key + "fadeS"), rest = fade + t.Number(Key + "holdS");
            if (held != null && shown != held) { shown = held; age = 0; Write(); }
            else if (shown == null && events != null && next < events.Count) { shown = events[next++]; age = 0; Write(); }
            if (shown == null) return;
            age += seconds;
            if (shown == held) age = Mathf.Min(age, rest);
            else if (age >= rest + fade) { shown = null; gameObject.SetActive(false); return; }
            group.alpha = Mathf.Clamp01(Mathf.Min(age, rest + fade - age) / fade);
        }

        void Write()
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            gameObject.SetActive(true);
            Color ink = t.Get(shown.Calm ? Ink + "ink" : Key + "ink"), sign = t.Get(shown.Calm ? Ink + "mute" : Key + "ink");
            panel.Strip = shown.Calm ? SteelPanelGraphic.StripKind.Rule : SteelPanelGraphic.StripKind.Alert; panel.StripColor = sign;
            mark.color = sign;
            text.text = DeskText.Upper(shown.Text); t.steelText.Paint(text, ink);
            // Harf aralığı son harften sonra da sayılır (tuval gibi)
            float size = t.Number(Key + "text.font[2]"), pad = t.Number(Key + "padPx"), room = t.Number(Key + "maxWidthPx") - pad, spacing = t.Number(Key + "text.font[3]");
            text.fontSize = size;
            float width = text.GetPreferredValues(text.text).x + spacing;
            if (width > room) { text.fontSize = Mathf.Max(t.Number(Key + "minFontPx"), size * room / width); width = Mathf.Min(room, text.GetPreferredValues(text.text).x + spacing); }
            text.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(width), text.rectTransform.sizeDelta.y);
            panel.rectTransform.sizeDelta = new Vector2(width + pad, t.Number(Key + "heightPx"));
        }
    }
}
