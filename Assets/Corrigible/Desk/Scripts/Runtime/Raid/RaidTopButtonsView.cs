using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sağ üstteki dört simgeli düğme (SonSalter_BaskinYenileme PROMPT §5): Telsiz (okunmamış satırların rozeti), Kurallar, Sıra (basılı tutulur) ve
    /// Geri çekil. Yerleri ve fontları prefab'da, renkleri <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.buttons</c>, <c>badge</c>). Baskın
    /// bitince de ekranda kalır, yalnız tıklanmaz. SIRA'nın basılı tutulmasını <see cref="RaidHudView"/> okur
    /// (<see cref="RaidHudView.OrdersHeld"/>); burada yalnız görünüşü var.
    /// </summary>
    public sealed class RaidTopButtonsView : MonoBehaviour
    {
        const string Key = "hud.ek5.buttons.";

        [SerializeField] CanvasGroup group;
        [SerializeField] Button log, rules, retreat;
        [SerializeField] Image logIcon, rulesIcon, ordersIcon, retreatIcon;
        [SerializeField] TMP_Text logLabel, rulesLabel, ordersLabel, retreatLabel;
        [Header("TELSİZ rozeti")]
        [SerializeField] SteelPartGraphic badge;
        [SerializeField] TMP_Text badgeCount;
        [Header("SIRA")]
        [SerializeField] SteelPanelGraphic orders;

        public void Bind(IRaidCommands commands)
        {
            log.onClick.AddListener(commands.ToggleLog); rules.onClick.AddListener(commands.ToggleRules); retreat.onClick.AddListener(commands.RequestRetreat);
        }

        public void Unbind()
        {
            log.onClick.RemoveAllListeners(); rules.onClick.RemoveAllListeners(); retreat.onClick.RemoveAllListeners();
        }

        /// <param name="ordersHeld">Bütün sıra kutuları açık tutuluyor (Alt ya da SIRA).</param>
        public void Render(RaidViewModel vm, bool ordersHeld)
        {
            group.blocksRaycasts = group.interactable = !vm.Finished;
            var t = RaidTheme.Active;
            if (t == null) return;
            Color ink = t.Get(Key + "ink"), leave = t.Get(Key + "retreat.ink");
            Write(t, logIcon, logLabel, Loc.T("Telsiz"), ink);
            Write(t, rulesIcon, rulesLabel, Loc.T("Kurallar"), ink);
            Write(t, retreatIcon, retreatLabel, vm.RetreatArmed ? Loc.T("Emin misin?") : Loc.T("Geri çekil"), leave);
            // Makine evresinde ve kaçışta geri çekilme yok; tasarım düğmeyi o zaman da soluk çizmez
            retreat.interactable = vm.CanRetreat && vm.Phase != "enemy";

            badge.gameObject.SetActive(vm.LogUnread && vm.LogUnreadCount > 0);
            badgeCount.text = vm.LogUnreadCount > 9 ? "9+" : vm.LogUnreadCount.ToString(); t.steelText.Paint(badgeCount, t.Get(Key + "badge.ink"));
            ShowOrdersHeld(ordersHeld);
        }

        /// <summary>Sıra: basılıyken çerçeve, simge ve yazı sarı.</summary>
        public void ShowOrdersHeld(bool held)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            orders.Selected = held;
            Write(t, ordersIcon, ordersLabel, Loc.T("Sıra"), t.Get(Key + (held ? "held" : "ink")));
        }

        static void Write(RaidTheme t, Image icon, TMP_Text label, string text, Color ink)
        {
            icon.color = ink; label.text = text; t.steelText.Paint(label, ink);
            RaidPersonCardView.Fit(label, t.Number(Key + "label.font[2]"), t.Number(Key + "label.maxPx"));
        }
    }
}
