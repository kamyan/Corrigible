using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// TUR paneli (Ek5-E3; PROMPT_rev6_ek5.md §3.7, tasarımın <c>ui7.js</c>'i): solda “n/N”, yanında turların hücreleri, sağ üstte evre çipi (SIRA
    /// SENDE, MAKİNELER, SON TUR, BASKIN BİTTİ). Panelin eni ve hücrelerin adımı tur sayısına göredir; ölçü ve renkler <see cref="RaidTheme"/>'den
    /// (raid_tokens <c>hud.ek5.turn</c>, <c>chip</c>, <c>cell</c>, <c>ink</c>). Sabit yazıların yeri ve fontu prefab'da, aynı değerlerde. Yalnız
    /// <see cref="RaidViewModel"/>'i gösterir; kuralı bilmez.
    /// </summary>
    public sealed class RaidTurnPanelView : MonoBehaviour
    {
        const string Turn = "hud.ek5.turn.", Chip = "hud.ek5.chip.", Cell = "hud.ek5.cell.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [SerializeField] TMP_Text label, number;
        [Header("Hücreler (tur sırasıyla; N'den çoğu gizlenir)")]
        [SerializeField] RectTransform cellRow;
        [SerializeField] SteelPartGraphic[] cells = System.Array.Empty<SteelPartGraphic>();
        [SerializeField] TMP_Text[] digits = System.Array.Empty<TMP_Text>();
        [Tooltip("Kuralın işlediği turun (savunmada dalganın geldiği turun) hücresinin altındaki çubuk (MarkColor boşken gizli).")]
        [SerializeField] SteelPartGraphic[] marks = System.Array.Empty<SteelPartGraphic>();
        [Header("Evre çipi")]
        [SerializeField] SteelPartGraphic chip;
        [SerializeField] TMP_Text chipText;

        /// <summary>Kuralın işlediği turların (<see cref="RaidViewModel.TurnEvents"/>; <see cref="RaidViewModel.RuleAlwaysOn"/>'da her tur) çubuğunun
        /// rengi. Ek5-G7: <see cref="RaidHudView"/> her çizimde <see cref="RaidViewModel.TurnEventColor"/>'dan yazar (kuralın uiMark'ı); boşken çubuk
        /// yoktur. Rakam hep düz yazılır (tasarımın ui7.js:31'i; alt çizgi ve savunmanın küçük "D" / "W" harfi kalktı).</summary>
        public Color? MarkColor { get; set; }

        public void Render(RaidViewModel vm)
        {
            var t = RaidTheme.Active;
            if (t == null) return;
            // Süre dolunca Core'un turu son turun bir ötesindedir; panel son turda kalır (tasarım R09)
            int turn = Mathf.Min(vm.Turn, vm.Turns), shown = Mathf.Min(vm.Turns, cells.Length);
            bool many = shown > t.Number(Turn + "manyAbove");
            float step = t.Number(Turn + (many ? "stepManyPx" : "stepPx")), size = step - t.Number(Turn + "gapPx");
            float width = Mathf.Max(t.Number(Turn + "minWidthPx"), t.Number(Turn + "cellsXPx") + shown * step + t.Number(Turn + "padRightPx"));
            panel.rectTransform.sizeDelta = new Vector2(width, t.Number(Turn + "heightPx"));

            t.steelText.Paint(label, t.Get(Ink + "mute")); label.text = Loc.T("TUR");
            Number(t, turn, vm.Turns);
            cellRow.sizeDelta = new Vector2(Mathf.Max(0, shown * step - t.Number(Turn + "gapPx")), size);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].gameObject.SetActive(i < shown);
                if (i < shown) CellAt(t, vm, turn, i, step, size);
            }
            Phase(t, vm, width);
        }

        /// <summary>“n/N”: yerine sığmayan (10/10) küçülür; hücrelerin yeri ve panelin eni değişmez.</summary>
        void Number(RaidTheme t, int turn, int turns)
        {
            t.steelText.Paint(number, t.Get(Ink + "ink"));
            number.text = Loc.F("{0}/{1}", turn, turns);
            number.fontSize = t.Number(Turn + "number.font[2]");
            number.fontSize *= Mathf.Min(1, t.Number(Turn + "number.maxWidthPx") / Mathf.Max(1, number.GetPreferredValues(number.text).x));
        }

        /// <summary>Baskın bitti mi: evre kazanıldı ya da kaybedildi. Sonuç kartı (<see cref="RaidViewModel.Finished"/>) tahtanın son canlandırmasını
        /// bekler; panel o arada yeni bir tur varmış gibi yazmaz. Makineler oynarken evre "enemy"dir.</summary>
        public static bool Over(RaidViewModel vm) => vm.Finished || vm.Phase is "won" or "lost";

        /// <summary>Hücrenin durumu: geçmiş, şimdiki (son turda kırmızı), gelecek, son iki tur.</summary>
        static SteelPartGraphic.PartKind KindOf(RaidViewModel vm, int now, int turn) =>
            turn < now ? SteelPartGraphic.PartKind.CellPast
            : turn == now ? vm.LastTurn && !Over(vm) ? SteelPartGraphic.PartKind.CellCurrentLast : SteelPartGraphic.PartKind.CellCurrent
            : turn > vm.Turns - 2 ? SteelPartGraphic.PartKind.CellLast : SteelPartGraphic.PartKind.CellNext;

        void CellAt(RaidTheme t, RaidViewModel vm, int now, int i, float step, float size)
        {
            int turn = i + 1;
            var cell = cells[i]; var digit = digits[i];
            cell.Kind = KindOf(vm, now, turn);
            cell.rectTransform.anchoredPosition = new Vector2(i * step, 0);
            cell.rectTransform.sizeDelta = new Vector2(size, size);
            // Kuralın işlediği tur (savunmada dalganın geldiği tur): hücrenin altında çubuk (ui7.js:33; olayın tam açıklaması telsiz kaydında ve
            // üzerine gelme kartında). Ek5-G7: rakam hep düz; alt çizgi ve tek harfli olayın küçük harfi (savunmanın "D" / "W"'si, Yalpa'nın oku) kalktı
            string ev = vm.TurnEvents != null && turn < vm.TurnEvents.Length ? vm.TurnEvents[turn] : null;
            digit.text = turn.ToString();
            digit.rectTransform.anchoredPosition = new Vector2(0, -Mathf.Floor(size / 2 + t.Number(Turn + "digit.baselinePx") + 0.5f));
            t.steelText.Paint(digit, t.Get(cell.Kind switch
            {
                SteelPartGraphic.PartKind.CellPast => Cell + "past",
                SteelPartGraphic.PartKind.CellCurrent => Turn + "digit.current",
                SteelPartGraphic.PartKind.CellCurrentLast => Turn + "digit.currentLast",
                SteelPartGraphic.PartKind.CellLast => Cell + "last",
                _ => Cell + "next",
            }));
            var mark = marks[i];
            mark.gameObject.SetActive(MarkColor.HasValue && (ev != null || vm.RuleAlwaysOn));
            if (!mark.gameObject.activeSelf) return;
            float inset = t.Number(Turn + "mark.insetPx");
            mark.rectTransform.anchoredPosition = new Vector2(inset, -size - t.Number(Turn + "mark.gapPx"));
            mark.rectTransform.sizeDelta = new Vector2(size - 2 * inset, t.Number(Turn + (turn == now ? "mark.heightCurrentPx" : "mark.heightPx")));
            var color = MarkColor.Value; if (turn < now) color.a *= t.Number(Turn + "mark.pastAlpha");
            mark.color = color;
        }

        /// <summary>Evre çipi: biçim, kelime ve renk birlikte. Makine evresi SON TUR'dan önce gelir: son turda hücre kırmızı kalır, çip kimin
        /// oynadığını söyler.</summary>
        void Phase(RaidTheme t, RaidViewModel vm, float panelWidth)
        {
            var (kind, state, text) =
                Over(vm) ? (SteelPartGraphic.PartKind.ChipOver, "over", Loc.T("BASKIN BİTTİ"))
                : vm.Phase == "enemy" ? (SteelPartGraphic.PartKind.ChipMachines, "machines", Loc.T("MAKİNELER"))
                : vm.LastTurn ? (SteelPartGraphic.PartKind.ChipLast, "last", Loc.T("SON TUR"))
                : (SteelPartGraphic.PartKind.ChipYours, "yours", Loc.T("SIRA SENDE"));
            chip.Kind = kind;
            t.steelText.Paint(chipText, t.Get(Chip + state + ".ink"));
            chipText.text = text;
            // Tasarım yazının enini son harfin aralığıyla ölçer, TMP onsuz
            float width = chipText.GetPreferredValues(text).x + t.Number(Turn + "chip.font[3]") + t.Number(Turn + "chip.padPx");
            chip.rectTransform.sizeDelta = new Vector2(width, t.Number(Turn + "chip.heightPx"));
            chip.rectTransform.anchoredPosition = new Vector2(panelWidth - t.Number(Turn + "chip.rightPx") - width, -t.Number(Turn + "chip.yPx"));
        }
    }
}
