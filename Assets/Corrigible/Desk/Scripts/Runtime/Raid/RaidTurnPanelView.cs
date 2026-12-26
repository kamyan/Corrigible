using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// TUR paneli (SonSalter_BaskinYenileme PROMPT §5): solda oynanan tur, sağında evrenin adı ve beş kutu: bu tur ile sonraki dört tur. Kuralın
    /// işlediği (savunmada dalganın geldiği) turun kutusu kuralın renginde, simgesi rakamın solunda, altında çubuk. Baskının tur sınırı yoktur
    /// (20 Aralık 2026). Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.turn</c>, <c>phase</c>, <c>ink</c>); sabit yerler ve
    /// fontlar prefab'da, aynı değerlerde. Yalnız <see cref="RaidViewModel"/>'i gösterir; kuralı bilmez.
    /// </summary>
    public sealed class RaidTurnPanelView : MonoBehaviour
    {
        const string Turn = "hud.ek5.turn.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text label, number, phase;
        [Header("Kutular (bu tur ve sonrakiler, soldan sağa)")]
        [SerializeField] SteelPlateGraphic[] boxes = System.Array.Empty<SteelPlateGraphic>();
        [SerializeField] TMP_Text[] digits = System.Array.Empty<TMP_Text>();
        [SerializeField] Image[] signs = System.Array.Empty<Image>();
        [SerializeField] RaidThumbLibrary icons;

        /// <summary>Baskın bitti mi: evre kazanıldı ya da kaybedildi. Sonuç kartı (<see cref="RaidViewModel.Finished"/>) tahtanın son canlandırmasını
        /// bekler; panel o arada yeni bir tur varmış gibi yazmaz. Makineler oynarken evre "enemy"dir.</summary>
        public static bool Over(RaidViewModel vm) => vm.Finished || vm.Phase is "won" or "lost";

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            bool over = Over(vm), machines = !over && vm.Phase == "enemy";
            panel.Strip = over ? SteelPanelGraphic.StripKind.Neutral : machines ? SteelPanelGraphic.StripKind.Alert : SteelPanelGraphic.StripKind.Team;
            Color tone = panel.Line(t);
            label.text = Loc.T("TUR"); t.steelText.Paint(label, tone);
            phase.text = over ? Loc.T("Baskın bitti") : machines ? Loc.T("Makineler") : Loc.T("Sıra sende"); t.steelText.Paint(phase, tone);
            int turn = Mathf.Max(1, vm.Turn);
            number.text = turn.ToString(); t.steelText.Paint(number, t.Get(Ink + "ink"));
            RaidPersonCardView.Fit(number, t.Number(Turn + "number.font[2]"), t.Number(Turn + "number.maxWidthPx"));
            for (int i = 0; i < boxes.Length; i++) BoxAt(t, vm, turn + i, i);
        }

        void BoxAt(RaidTheme t, RaidViewModel vm, int turn, int i)
        {
            bool now = i == 0, falls = vm.TurnEventColor.HasValue && (vm.RuleAlwaysOn || vm.TurnEvents != null && turn < vm.TurnEvents.Length && vm.TurnEvents[turn] != null);
            Color tone = vm.TurnEventColor ?? Color.clear, ink = t.Get(Turn + (now ? "now.ink" : "next.ink"));
            var fill = t.Get(Turn + (now ? "now.fill" : "next.fill"));
            if (falls && !now) { fill = tone; fill.a = t.Number(Turn + "event.fillAlpha"); ink = Color.Lerp(tone, Color.white, t.Number(Turn + "event.inkLight")); }
            boxes[i].Fill = SteelGraphic.OnPanel(t, fill);
            boxes[i].SetBar(falls ? tone : Color.clear, t.Number(Turn + "event.barPx"));

            var sign = falls && icons != null ? icons.Find(vm.TurnEventIcon) : null;
            signs[i].gameObject.SetActive(sign != null);
            if (sign != null) { signs[i].sprite = sign; signs[i].color = now ? ink : tone; }
            digits[i].text = turn.ToString(); t.steelText.Paint(digits[i], ink);
            float x = sign != null ? t.Number(Turn + "event.digitXPx") : t.Number(Turn + "box.sizePx[0]") / 2;
            digits[i].rectTransform.anchoredPosition = new Vector2(x, digits[i].rectTransform.anchoredPosition.y);
        }
    }
}
