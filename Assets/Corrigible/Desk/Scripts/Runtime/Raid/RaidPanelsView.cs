using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// RaidPanels.prefab'ın kökü: oyunun üstüne açılan KURALLAR kartı (<see cref="RaidRulesCardView"/>) ve duraklatma (<see cref="RaidPauseView"/>).
    /// Sonuç kartı (<see cref="RaidResultCardView"/>) aynı prefab'da, <see cref="RaidHudView"/>'e ayrıca bağlıdır.
    /// </summary>
    public sealed class RaidPanelsView : MonoBehaviour
    {
        [SerializeField] RaidRulesCardView rules;
        [SerializeField] RaidPauseView pause;

        public RaidRulesCardView Rules => rules;
        public RaidPauseView Pause => pause;

        public void Bind(IRaidCommands commands) { rules.Bind(commands); pause.Bind(commands); }

        public void Unbind() { rules.Unbind(); pause.Unbind(); }

        public void Render(RaidViewModel vm) { rules.Render(vm); pause.Render(vm); }
    }
}
