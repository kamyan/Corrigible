using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// TUR panelinin altındaki telsiz istasyonları (SonSalter_BaskinYenileme PROMPT §5): korunan üç istasyonun simgesi ve can kareleri, yazı yok.
    /// Üçü de yıkılırsa baskın kaybedilir. Vurulan istasyonun tabağı kısa süre kırmızı yanar, yıkılanın simgesi kırmızı kalır. Ölçüler raid_tokens
    /// <c>hud.ek5.station</c>, kareler <c>pips</c>. Yalnız <see cref="RaidViewModel.Stations"/>'ı gösterir; kuralı bilmez.
    /// </summary>
    public sealed class RaidStationPanelView : MonoBehaviour
    {
        const string Key = "hud.ek5.station.";

        [SerializeField] SteelPanelGraphic panel;
        [Tooltip("İstasyonların tabakları (vuruşun ışığı), simgeleri; soldan sağa.")]
        [SerializeField] SteelPlateGraphic[] plates = System.Array.Empty<SteelPlateGraphic>();
        [SerializeField] Image[] icons = System.Array.Empty<Image>();
        [Tooltip("Can kareleri: istasyon başına aynı sayıda, istasyon sırasıyla.")]
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();

        object board;
        int[] health = System.Array.Empty<int>();
        float[] struck = System.Array.Empty<float>();

        /// <summary>İstasyonun vuruş ışığının payı: vurulduğu anda 1, <c>hitS</c> sonunda 0.</summary>
        public float Flash(int station) => station < struck.Length ? struck[station] : 0;

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            var stations = vm.Stations;
            bool shown = t != null && stations != null && stations.Length > 0;
            gameObject.SetActive(shown);
            if (!shown) return;
            Watch(vm);

            float pip = t.Number(Key + "pipPx"), gap = t.Number("hud.ek5.pips.gapPx"), icon = t.Number(Key + "iconPx"), lead = icon + t.Number(Key + "iconGapPx");
            float left = t.Number(Key + "leftPx"), right = t.Number(Key + "rightPx"), least = t.Number(Key + "minGapPx"), width = t.Number(Key + "sizePx[0]"), height = t.Number(Key + "sizePx[1]");
            int max = 1;
            foreach (var s in stations) max = Mathf.Max(max, s.Max);
            // Siper'le canı artan istasyonda (4 ve üstü) panel genişler
            float each = lead + max * (pip + gap) - gap;
            width = Mathf.Max(width, left + right + stations.Length * each + (stations.Length - 1) * least);
            panel.rectTransform.sizeDelta = new Vector2(width, height);
            float step = stations.Length > 1 ? (width - left - right - each) / (stations.Length - 1) : 0, pad = t.Number(Key + "hitPadPx");

            int most = icons.Length == 0 ? 0 : pips.Length / icons.Length;
            for (int i = 0; i < icons.Length; i++)
            {
                bool used = i < stations.Length;
                icons[i].gameObject.SetActive(used); plates[i].gameObject.SetActive(used);
                float x = left + i * step;
                if (used)
                {
                    icons[i].color = stations[i].Broken ? SteelGraphic.OnPanel(t, t.Get(Key + "broken")) : t.Get("hud.ek5.pips.team");
                    icons[i].rectTransform.anchoredPosition = new Vector2(x, icons[i].rectTransform.anchoredPosition.y);
                    plates[i].rectTransform.anchoredPosition = new Vector2(x - pad, plates[i].rectTransform.anchoredPosition.y);
                    plates[i].rectTransform.sizeDelta = new Vector2(each + 2 * pad, plates[i].rectTransform.sizeDelta.y);
                }
                for (int k = 0; k < most; k++)
                {
                    var p = pips[i * most + k];
                    bool on = used && k < stations[i].Max;
                    p.gameObject.SetActive(on);
                    if (!on) continue;
                    p.Kind = k < stations[i].Hp ? SteelPartGraphic.PartKind.Pip : SteelPartGraphic.PartKind.PipLost;
                    p.rectTransform.anchoredPosition = new Vector2(x + lead + k * (pip + gap), p.rectTransform.anchoredPosition.y);
                }
            }
            Paint(t);
        }

        /// <summary>Canı düşen istasyon yanar; yeni tahtada ve geri almada yanmaz.</summary>
        void Watch(RaidViewModel vm)
        {
            int n = vm.Stations.Length;
            bool fresh = !ReferenceEquals(board, vm.Radio) || health.Length != n;
            if (fresh) { board = vm.Radio; health = new int[n]; struck = new float[n]; }
            for (int i = 0; i < n; i++)
            {
                int hp = vm.Stations[i].Hp;
                if (!fresh && hp < health[i]) struck[i] = 1; else if (hp > health[i]) struck[i] = 0;
                health[i] = hp;
            }
        }

        void Update()
        {
            var t = RaidTheme.Active; bool lit = false;
            if (t == null) return;
            for (int i = 0; i < struck.Length; i++) if (struck[i] > 0) { struck[i] = Mathf.Max(0, struck[i] - Time.unscaledDeltaTime / t.Number(Key + "hitS")); lit = true; }
            if (lit) Paint(t);
        }

        void Paint(RaidTheme t)
        {
            Color rest = t.Get("hud.ek5.panel.fill"), hit = SteelGraphic.OnPanel(t, t.Get(Key + "hit"));
            for (int i = 0; i < plates.Length && i < struck.Length; i++) plates[i].Fill = struck[i] > 0 ? Color.Lerp(rest, hit, struck[i]) : Color.clear;
        }

        void OnDisable() { for (int i = 0; i < struck.Length; i++) struck[i] = 0; }
    }
}
