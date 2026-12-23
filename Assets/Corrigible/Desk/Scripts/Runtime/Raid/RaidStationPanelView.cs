using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// TUR panelinin altındaki TELSİZ İSTASYONLARI paneli (20 Aralık 2026): korunan üç istasyonun simgesi ve can kareleri, sağ üstte ayakta kalanların
    /// sayısı. Üçü de yıkılırsa baskın kaybedilir. Tasarımda yoktur (tasarımın tur sınırının yerine geldi): çeliği, yazısı ve can kareleri HUD'un
    /// öbür panellerininki; ölçüler raid_tokens <c>hud.ek5.station</c>'da. Yalnız <see cref="RaidViewModel.Stations"/>'ı gösterir; kuralı bilmez.
    /// Simge telsiz istasyonunun <c>ikon_telsiz</c>'i (22 Aralık 2026, SonSalter_TelsizIstasyonu PROMPT §3): 20 × 20, eski 26 px simgenin ortasında
    /// (<c>icon.xPx</c>, <c>icon.yPx</c>, <c>icon.sizePx</c>).
    /// </summary>
    public sealed class RaidStationPanelView : MonoBehaviour
    {
        const string Key = "hud.ek5.station.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text label, count;
        [Tooltip("İstasyonların simgeleri, soldan sağa.")]
        [SerializeField] Image[] icons = System.Array.Empty<Image>();
        [Tooltip("Can kareleri: istasyon başına aynı sayıda, istasyon sırasıyla.")]
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            var stations = vm.Stations;
            bool shown = t != null && stations != null && stations.Length > 0;
            gameObject.SetActive(shown);
            if (!shown) return;

            int standing = 0, max = 1;
            foreach (var s in stations) { if (!s.Broken) standing++; max = Mathf.Max(max, s.Max); }
            float pip = t.Number(Key + "pipPx"), step = pip + t.Number(Key + "pipGapPx"), lead = t.Number(Key + "pipsXPx");
            float pad = t.Number(Key + "xPx"), width = t.Number(Key + "widthPx");
            float iconX = t.Number(Key + "icon.xPx"), iconY = -t.Number(Key + "icon.yPx"), iconSize = t.Number(Key + "icon.sizePx");
            // Siper'le canı artan istasyonda (4 ve üstü) panel genişler
            float group = Mathf.Max((width - 2 * pad) / stations.Length, lead + max * step + t.Number(Key + "gapPx"));
            width = Mathf.Max(width, 2 * pad + stations.Length * group - t.Number(Key + "gapPx"));
            panel.rectTransform.sizeDelta = new Vector2(width, t.Number(Key + "heightPx"));

            Color lost = t.Get("hud.ek5.inspect.title.ai"), alive = t.Get("hud.ek5.inspect.title.ok"), off = t.Get(Ink + "off");
            label.text = Loc.T("TELSİZ İSTASYONLARI"); t.steelText.Paint(label, t.Get(Ink + "mute"));
            count.text = Loc.F("{0}/{1}", standing, stations.Length);
            t.steelText.Paint(count, standing > 1 ? t.Get(Ink + "ink") : lost);
            count.rectTransform.anchoredPosition = new Vector2(width - pad - count.GetPreferredValues(count.text).x, count.rectTransform.anchoredPosition.y);

            int each = icons.Length == 0 ? 0 : pips.Length / icons.Length;
            for (int i = 0; i < icons.Length; i++)
            {
                bool used = i < stations.Length;
                icons[i].gameObject.SetActive(used);
                float x = pad + i * group;
                if (used)
                {
                    icons[i].color = stations[i].Broken ? off : alive;
                    icons[i].rectTransform.anchoredPosition = new Vector2(x + iconX, iconY);
                    icons[i].rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
                }
                for (int k = 0; k < each; k++)
                {
                    var p = pips[i * each + k];
                    bool on = used && k < stations[i].Max;
                    p.gameObject.SetActive(on);
                    if (!on) continue;
                    p.Kind = k < stations[i].Hp ? SteelPartGraphic.PartKind.Pip : SteelPartGraphic.PartKind.PipLost;
                    p.rectTransform.anchoredPosition = new Vector2(x + lead + k * step, p.rectTransform.anchoredPosition.y);
                    p.rectTransform.sizeDelta = new Vector2(pip, pip);
                }
            }
        }
    }
}
