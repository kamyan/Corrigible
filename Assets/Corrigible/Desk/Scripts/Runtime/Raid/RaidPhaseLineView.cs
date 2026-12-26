using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ekranın üst kenarında evrenin ince ışığı (SonSalter_BaskinYenileme PROMPT §5): oyuncunun sırasında yeşil, makinelerde kırmızı; altında aşağı
    /// sönen parıltı. Baskın bitince söner. Ölçüler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.phase.line</c>); ışın tutmaz.
    /// </summary>
    public sealed class RaidPhaseLineView : MonoBehaviour
    {
        const string Key = "hud.ek5.phase.";

        [SerializeField] SoftBandGraphic light;

        public SoftBandGraphic Light => light;

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            bool shown = t != null && !RaidTurnPanelView.Over(vm);
            light.enabled = shown;
            if (!shown) return;
            light.color = t.Get(Key + (vm.Phase == "enemy" ? "machines" : "yours"));
            if (light.Stops.Length > 0) return;
            // Duraklar: y (px) ve doğrusal uzayda alfa çiftleri
            var stops = new Vector2[Mathf.RoundToInt(t.Number(Key + "line.stops.count"))];
            for (int i = 0; i < stops.Length; i++) stops[i] = new Vector2(t.Number(Key + "line.stops.y[" + i + "]"), t.Number(Key + "line.stops.alpha[" + i + "]"));
            light.Set(false, stops);
        }
    }
}
