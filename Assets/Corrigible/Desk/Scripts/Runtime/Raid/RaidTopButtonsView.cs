using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sağ üst düğmeler (Ek5-E4; PROMPT_rev6_ek5.md §3.7, tasarımın <c>ui7.js</c>'i): TELSİZ (L, okunmamış satırların rozeti), KURALLAR (?), GERİ ÇEKİL
    /// ve altlarında SIRA (Alt). Yerleri ve fontları prefab'da, renkleri <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.buttons</c>, <c>badge</c>,
    /// <c>order</c>, <c>ink</c>). Baskın bitince de ekranda kalır, yalnız tıklanmaz. SIRA'nın basılı tutulmasını <see cref="RaidHudView"/> okur
    /// (<see cref="RaidHudView.OrdersHeld"/>); burada yalnız görünüşü var.
    /// </summary>
    public sealed class RaidTopButtonsView : MonoBehaviour
    {
        const string Key = "hud.ek5.buttons.", Ink = "hud.ek5.ink.";

        [SerializeField] CanvasGroup group;
        [SerializeField] Button log, rules, retreat;
        [SerializeField] TMP_Text logLabel, rulesLabel, retreatLabel, logKey, rulesKey;
        [Header("TELSİZ rozeti")]
        [SerializeField] SteelPartGraphic badge;
        [SerializeField] TMP_Text badgeCount;
        [Header("SIRA")]
        [SerializeField] SteelPanelGraphic orders;
        [SerializeField] SteelPartGraphic ordersMark;
        [SerializeField] TMP_Text ordersDigit, ordersLabel, ordersKey;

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
            Color ink = t.Get(Ink + "ink"), mute = t.Get(Ink + "mute");
            void Write(TMP_Text text, string s, Color c) { text.text = s; t.steelText.Paint(text, c); }
            Write(logLabel, Loc.T("TELSİZ"), ink);
            Write(rulesLabel, Loc.T("KURALLAR"), ink);
            Write(retreatLabel, vm.RetreatArmed ? DeskLoc.Instance.Ctx("retreat", "EMİN MİSİN?") : Loc.T("GERİ ÇEKİL"), t.Get(Key + "retreat.ink"));
            RaidKeyCaps.Hide(logKey); RaidKeyCaps.Hide(rulesKey); RaidKeyCaps.Hide(ordersKey);
            // Makine evresinde ve kaçışta geri çekilme yok; tasarım düğmeyi o zaman da soluk çizmez (R04, R06–R08)
            retreat.interactable = vm.CanRetreat && vm.Phase != "enemy";

            badge.gameObject.SetActive(vm.LogUnread && vm.LogUnreadCount > 0);
            Write(badgeCount, vm.LogUnreadCount > 9 ? "9+" : vm.LogUnreadCount.ToString(), t.Get(Key + "badge.ink"));
            ordersLabel.text = Loc.T("SIRA");
            ShowOrdersHeld(ordersHeld);
        }

        /// <summary>SIRA: basılıyken çerçeve, kare, yazı ve tuş başlığı sarı.</summary>
        public void ShowOrdersHeld(bool held)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            orders.Selected = held;
            ordersMark.Kind = held ? SteelPartGraphic.PartKind.OrderHeld : SteelPartGraphic.PartKind.Order;
            t.steelText.Paint(ordersDigit, t.Get(Key + (held ? "orders.digit.held" : "orders.digit.ink")));
            t.steelText.Paint(ordersLabel, t.Get(held ? Key + "orders.heldInk" : Ink + "ink"));
            t.steelText.Paint(ordersKey, t.Get(held ? Key + "orders.heldInk" : Ink + "mute"));
        }
    }
}
