using System;
using System.Globalization;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının sonuç kartı (Ek5-E12b; PROMPT_rev6_ek5.md §3.7 "Sonuç kartı", tasarımın <c>ui7.js</c>'i): kararan tahtanın üstünde vidalı çelik panel;
    /// üst yazı, sonucu söyleyen tek damga (kazanılınca mavi, değilse kırmızı), HEDEF / SİVİL / TAHLİYE ya da EKİP satırları ve RAPORA GEÇ (Enter).
    /// Boyu satırlarındandır: uzun değer alt satıra iner, düğme hep alttadır. Baskın bitince sağdan girer, sonra damgası basılır
    /// (<see cref="Stamped"/>; sesi veri kaynağı çalar). Yalnız gösterir; metinleri veri kaynağı yazar.
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.result</c>); sabit yerler ve fontlar RaidPanels.prefab'da, aynı değerlerde.</para>
    /// </summary>
    public sealed class RaidResultCardView : MonoBehaviour
    {
        const string Key = "hud.ek5.result.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text head;
        [Header("Damga")]
        [SerializeField] SteelPartGraphic stamp;
        [SerializeField] TMP_Text stampText;
        [Header("Satırlar (yukarıdan aşağı)")]
        [SerializeField] TMP_Text[] labels = Array.Empty<TMP_Text>();
        [SerializeField] TMP_Text[] values = Array.Empty<TMP_Text>();
        [Header("RAPORA GEÇ")]
        [Tooltip("Tıklamayı alan sabit kutu; kalkıp inen yalnız yüzüdür.")]
        [SerializeField] Button go;
        [SerializeField] UiHoverTarget goHover;
        [SerializeField] SteelPartGraphic goFace, goKey;
        [SerializeField] TMP_Text goLabel, goKeyText;

        float shownAt = -1;
        bool success, stamped;

        /// <summary>Damga basıldı (baskın kazanıldı mı): bağlayıcı sesi çalar.</summary>
        public event Action<bool> Stamped;

        public void Bind(IRaidCommands commands) => go.onClick.AddListener(commands.ContinueToReport);

        public void Unbind() => go.onClick.RemoveAllListeners();

        public void Render(RaidViewModel vm)
        {
            gameObject.SetActive(vm.Finished);
            var t = RaidTheme.Active;
            if (!vm.Finished) { shownAt = -1; return; }
            if (t == null) return;
            success = vm.Success;

            head.text = vm.ResultHead; t.steelText.Paint(head, t.Get(Ink + "mute"));
            string outcome = Key + (success ? "stamp.won." : "stamp.lost.");
            stamp.color = t.Get(outcome + "edge");
            stampText.text = vm.ResultTitle; t.steelText.Paint(stampText, t.Get(outcome + "ink"));
            panel.rectTransform.sizeDelta = new Vector2(t.Number(Key + "widthPx"), Rows(t, vm.ResultRows) + t.Number(Key + "footPx"));

            goLabel.text = Loc.T("RAPORA GEÇ");
            t.steelText.Paint(goLabel, t.Get(Ink + "go")); t.steelText.Paint(goKeyText, t.Get(Ink + "go"));
            goKey.rectTransform.sizeDelta = new Vector2(goKeyText.preferredWidth + t.Number(Key + "go.key.padPx"), t.Number(Key + "go.key.heightPx"));

            if (shownAt < 0) { shownAt = Time.unscaledTime; stamped = false; }
            Arrive(t);
        }

        /// <summary>Satırları yazar; son satırın altını (kartın üst kenarından) döndürür.</summary>
        float Rows(RaidTheme t, RaidResultRow[] rows)
        {
            float y = t.Number(Key + "headPx"), step = t.Number(Key + "row.stepPx"), width = t.Number(Key + "row.valueWidthPx");
            for (int i = 0; i < labels.Length; i++)
            {
                bool on = i < rows.Length;
                labels[i].gameObject.SetActive(on); values[i].gameObject.SetActive(on);
                if (!on) continue;
                labels[i].text = rows[i].Label; t.steelText.Paint(labels[i], t.Get(Ink + "mute"));
                values[i].text = "<line-height=" + step.ToString(CultureInfo.InvariantCulture) + ">" + rows[i].Value; t.steelText.Paint(values[i], t.Get(Ink + "ink"));
                labels[i].rectTransform.anchoredPosition = new Vector2(t.Number(Key + "row.xPx"), -y);
                values[i].rectTransform.anchoredPosition = new Vector2(t.Number(Key + "row.valueXPx"), -y);
                // Satır adımı yazının kendi boyundan büyük: n satırın boyu (n − 1) × adım + bir yazı boyu
                int lines = Mathf.CeilToInt(values[i].GetPreferredValues(values[i].text, width, float.PositiveInfinity).y / step);
                y += t.Number(Key + "row.gapPx") + lines * step;
            }
            return y;
        }

        void Update()
        {
            var t = RaidTheme.Active;
            if (t == null || shownAt < 0) return;
            Arrive(t);
            RaidCommandView.Lift(t, go, goHover, goFace);
        }

        /// <summary>Kart sağdan kayar, ardından damga basılır; düzenleme modunda ikisi de yerindedir.</summary>
        void Arrive(RaidTheme t)
        {
            float N(string k) => t.Number(Key + k);
            float since = Application.isPlaying ? Time.unscaledTime - shownAt : float.PositiveInfinity;
            float slide = 1 - Mathf.Clamp01((since - N("enter.delayS")) / N("enter.slideS"));
            panel.rectTransform.anchoredPosition = new Vector2(N("atPx[0]") + N("enter.slidePx") * slide * slide, -N("atPx[1]"));
            float press = Mathf.Clamp01((since - N("enter.delayS") - N("enter.slideS")) / N("enter.stampS"));
            stamp.rectTransform.localScale = Vector3.one * (press <= 0 ? 0 : Mathf.Lerp(N("enter.stampScale"), 1, press));
            if (press <= 0 || stamped || !Application.isPlaying) return;
            stamped = true;
            Stamped?.Invoke(success);
        }
    }
}
