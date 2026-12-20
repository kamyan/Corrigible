using System.Globalization;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının onay paneli (Ek5-E10; PROMPT_rev6_ek5.md §3.7 "Son tur onayı", tasarımın <c>ui7.js</c>'i): kırmızı şeritli çelik panelde başlık ve ONAY,
    /// satırlar, solda onaylayan düğme, sağda Vazgeç (Esc). RaidHud.prefab'da iki tanedir ve her biri basılan düğmenin yanında açılır (Ek5-V216): emrin onayı
    /// sağ altta Geri al ile EMRİ İLET'in yerinde, alt kenarından büyür; geri çekilmeninki GERİ ÇEKİL'in altında, üst kenarından büyür. Boyu satır
    /// sayısındandır. Yalnız gösterir; satırları <see cref="RaidConfirmText"/> kurar, komutları <see cref="RaidHudView"/> bağlar.
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.confirm</c>); sabit yerler ve fontlar prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidConfirmPanelView : MonoBehaviour
    {
        const string Key = "hud.ek5.confirm.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text title, mark;
        [Header("Satırlar (yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [Tooltip("Aynı sıradaki satırın kalın bölümü: yazının ardından, sığmazsa alt satırdan.")]
        [SerializeField] TMP_Text[] strongs = System.Array.Empty<TMP_Text>();
        [Header("Düğmeler")]
        [SerializeField] Button ok;
        [Tooltip("Onaylayan düğmenin yeşil yüzü (EMRİ İLET); boşsa düğme çelik, yazısı kırmızıdır (GERİ ÇEKİL).")]
        [SerializeField] SteelPartGraphic okGo;
        [SerializeField] TMP_Text okLabel;
        [SerializeField] Button cancel;
        [SerializeField] TMP_Text cancelLabel, cancelKey;

        /// <summary>Açıkken boyu (px), kapalıyken 0.</summary>
        public float Height => gameObject.activeSelf ? panel.rectTransform.sizeDelta.y : 0;

        public void Bind(UnityEngine.Events.UnityAction confirm, UnityEngine.Events.UnityAction back) { ok.onClick.AddListener(confirm); cancel.onClick.AddListener(back); }

        public void Unbind() { ok.onClick.RemoveAllListeners(); cancel.onClick.RemoveAllListeners(); }

        /// <param name="body">Satırlar; null ise panel kapalı.</param>
        public void Render(string head, string action, RaidConfirmLine[] body)
        {
            var t = RaidTheme.Active;
            gameObject.SetActive(body != null);
            if (body == null || t == null) return;
            title.text = head; t.steelText.Paint(title, t.Get(Key + "title.ink"));
            mark.text = Loc.T("ONAY"); t.steelText.Paint(mark, t.Get(Ink + "mute"));
            float step = t.Number(Key + "stepPx"), inner = t.Number(Key + "widthPx") - 2 * t.Number(Key + "padPx");
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), t.Number(Key + "headPx") + Body(t, body, inner, step) * step + t.Number(Key + "footPx"));
            okLabel.text = action; t.steelText.Paint(okLabel, t.Get(okGo != null ? Ink + "go" : "hud.ek5.buttons.retreat.ink"));
            cancelLabel.text = Loc.T("Vazgeç"); t.steelText.Paint(cancelLabel, t.Get(Ink + "ink"));
            t.steelText.Paint(cancelKey, t.Get(Ink + "mute"));
        }

        /// <summary>Satırları yazar, kaç satır tuttuklarını döndürür. Uzun yazı aynı adımla sarar.</summary>
        int Body(RaidTheme t, RaidConfirmLine[] body, float inner, float step)
        {
            int used = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = i < body.Length ? body[i] : null;
                int plain = Write(t, lines[i], line?.Text, t.Get(Ink + "ink2"), 0, used, inner, step);
                // Kalın bölüm tek satırlık yazının ardından gelir (ui7.js: cümlenin devamı); yazı yoksa ya da sığmazsa kendi satırından başlar
                float lead = plain == 1 && !string.IsNullOrEmpty(line.Strong) ? lines[i].GetPreferredValues(line.Text).x + Space(lines[i]) : 0;
                bool joined = lead > 0 && lead + strongs[i].GetPreferredValues(line.Strong).x <= inner;
                int bold = Write(t, strongs[i], line?.Strong, t.Get(Ink + "ink"), joined ? lead : 0, joined ? used : used + plain, inner, step);
                used += joined ? 1 : plain + bold;
            }
            return used;
        }

        static int Write(RaidTheme t, TMP_Text text, string s, Color ink, float x, int row, float inner, float step)
        {
            text.gameObject.SetActive(!string.IsNullOrEmpty(s));
            if (string.IsNullOrEmpty(s)) return 0;
            text.rectTransform.anchoredPosition = new Vector2(t.Number(Key + "padPx") + x, -(t.Number(Key + "line.baselinePx") + row * step));
            text.rectTransform.sizeDelta = new Vector2(inner - x, text.rectTransform.sizeDelta.y);
            text.text = "<line-height=" + step.ToString(CultureInfo.InvariantCulture) + ">" + s; t.steelText.Paint(text, ink);
            // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
            return Mathf.CeilToInt(text.GetPreferredValues(text.text, inner - x, float.PositiveInfinity).y / step);
        }

        /// <summary>Boşluğun eni: TMP sondaki boşluğu yazının enine saymaz.</summary>
        static float Space(TMP_Text text) => text.GetPreferredValues("x x").x - text.GetPreferredValues("xx").x;
    }
}
