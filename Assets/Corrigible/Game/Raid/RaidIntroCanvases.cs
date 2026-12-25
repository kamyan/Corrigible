using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskin sahnesinin kök Overlay tuvalleri (RaidHUDCanvas, RaidPanelCanvas, RaidIntentCanvas, WorldLabels) giriş geçişinde 0'dan başlar,
    /// tahta yerine oturunca 1'e çıkar (<see cref="RaidIntro.HudAlpha"/>). Gruplar sahnede saydamlık 1 ile kayıtlıdır; görünmezken tık almaz.
    /// </summary>
    public sealed class RaidIntroCanvases : MonoBehaviour
    {
        [SerializeField] CanvasGroup[] groups = new CanvasGroup[0];

        float shown = -1;

        public CanvasGroup[] Groups => groups;

        public void Configure(CanvasGroup[] canvasGroups) => groups = canvasGroups;

        void Awake() => Apply();

        void Update() => Apply();

        void Apply()
        {
            float alpha = RaidIntro.HudAlpha;
            if (alpha == shown) return;
            shown = alpha;
            bool on = alpha >= 1;
            foreach (var g in groups)
            {
                if (g == null) continue;
                g.alpha = alpha;
                g.interactable = on;
                g.blocksRaycasts = on;
            }
        }
    }
}
