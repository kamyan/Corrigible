using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Seçili kişi kartı (Ek5-E5a; PROMPT_rev6_ek5.md §3.7 "Sol alt", tasarımın <c>ui7.js</c>'i): harf diski, ad, rol (yük varsa sandık ve YÜK), sıra
    /// tuşu (1–3), CAN kareleri ve zırh kalkanı, HAR, GÜÇ; altında tek liste hâlinde yetenek satırları: Hareket, yetenek (Q), plaka, ekipman (R),
    /// hamleler (E). Kapıya yetişemeyen ya da kilitli kişide eğik damga (Ek5-E5b). Kimse seçili değilken ve aynı köşede saha günlüğü açıkken (Ek5-V215) kapalıdır. Kart alt kenarından büyür: boyu satır sayısına göredir. Köpek ve tutsak da aynı kartı alır (köpekte
    /// HAR, GÜÇ ve sıra tuşu yok; tutsakta GÜÇ ve sıra tuşu yok).
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.card</c>); sabit yerler ve fontlar prefab'da, aynı değerlerde. Satırlar
    /// prefab'da hazırdır, fazlası kapanır. Yalnız <see cref="RaidViewModel"/>'i gösterir; kuralı bilmez. Satıra basmak tuşuyla aynı komuttur.</para>
    /// </summary>
    public sealed class RaidPersonCardView : MonoBehaviour
    {
        const string Card = "hud.ek5.card.", Ink = "hud.ek5.ink.", Cap = "hud.ek5.buttons.key.";

        [SerializeField] SteelPanelGraphic panel;
        [Header("Kimlik")]
        [SerializeField] TMP_Text letter;
        [SerializeField] TMP_Text person, role;
        [SerializeField] Image loadIcon;
        [SerializeField] TMP_Text loadLabel;
        [SerializeField] SteelPartGraphic orderKey;
        [SerializeField] TMP_Text orderText;
        [Header("Can ve sayılar")]
        [SerializeField] TMP_Text healthLabel;
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();
        [SerializeField] Image shield;
        [SerializeField] TMP_Text move, power;
        [SerializeField] SteelPartGraphic rule;
        [Header("Yetenek satırları (yukarıdan aşağı)")]
        [SerializeField] RaidPersonRowView[] rows = System.Array.Empty<RaidPersonRowView>();
        [Header("Damga (en üstte)")]
        [SerializeField] SteelPartGraphic stamp;
        [SerializeField] TMP_Text stampText;

        /// <summary>Son çizimde listenin başındaki uzman ve ekipman satırı sayıları (tık eşlemesi).</summary>
        int unitCount, gearCount;

        public void Bind(IRaidCommands commands)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                rows[i].Button.onClick.AddListener(() =>
                {
                    if (index < unitCount) { if (index == 1) commands.ArmAbility(); }
                    else if (index < unitCount + gearCount) commands.ChooseGear(index - unitCount);
                    else commands.ChooseAction(index - unitCount - gearCount);
                });
            }
        }

        public void Unbind() { foreach (var row in rows) row.Button.onClick.RemoveAllListeners(); }

        public void Render(RaidViewModel vm)
        {
            var unit = vm.FieldLog == null ? vm.UnitCard : null; var t = RaidTheme.Active;
            gameObject.SetActive(unit != null);
            if (unit == null || t == null) return;
            Identity(t, vm, unit);
            Stats(t, unit);
            Rows(t, vm, unit);
            Stamp(t, unit);
        }

        void Identity(RaidTheme t, RaidViewModel vm, RaidTeamModel unit)
        {
            letter.text = unit.Letter.ToString(); t.steelText.Paint(letter, t.Get(Card + "disc.letter.ink"));
            person.text = string.IsNullOrEmpty(unit.Person) ? unit.Name : unit.Person; t.steelText.Paint(person, t.Get(Ink + "ink"));
            Fit(person, t.Number(Card + "name.font[2]"), t.Number(Card + "name.maxWidthPx"));

            loadIcon.gameObject.SetActive(unit.Carrying); loadLabel.gameObject.SetActive(unit.Carrying);
            float x = t.Number(Card + "role.xPx");
            if (unit.Carrying)
            {
                loadIcon.color = t.Get(Card + "load.ink");
                loadLabel.text = Loc.T("YÜK"); t.steelText.Paint(loadLabel, t.Get(Card + "load.ink"));
                x = Mathf.Max(t.Number(Card + "role.loadedXPx"), t.Number(Card + "load.xPx") + loadLabel.GetPreferredValues(loadLabel.text).x + t.Number(Card + "role.loadGapPx"));
            }
            role.text = unit.Role; t.steelText.Paint(role, t.Get(Ink + "ink2"));
            role.rectTransform.anchoredPosition = new Vector2(x, role.rectTransform.anchoredPosition.y);
            Fit(role, t.Number(Card + "role.font[2]"), t.Number(Card + "widthPx") - t.Number(Card + "role.rightPx") - x);

            int order = OrderKey(vm, unit);
            orderKey.gameObject.SetActive(order > 0);
            if (order > 0) { orderText.text = order.ToString(); t.steelText.Paint(orderText, t.Get(Ink + "mute")); }
        }

        /// <summary>Kişinin sıra tuşu (1–3): kadrodaki yeri. Köpekte ve tutsakta yok (0); köpeği 4 tuşu yine seçer (Ek5-V26).</summary>
        static int OrderKey(RaidViewModel vm, RaidTeamModel unit)
        {
            if (unit.UnitId != 0) return 0;
            int i = System.Array.FindIndex(vm.Team, u => u.UnitId == 0 && u.Letter == unit.Letter);
            return i < 3 ? i + 1 : 0;
        }

        void Stats(RaidTheme t, RaidTeamModel unit)
        {
            healthLabel.text = Loc.T("CAN"); t.steelText.Paint(healthLabel, t.Get(Ink + "mute"));
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < unit.Max);
                // Kaybedilen ilk kare dolgulu (tahtadaki etiketin kuralı)
                pips[i].Kind = i < unit.Hp ? SteelPartGraphic.PartKind.Pip : i == unit.Hp ? SteelPartGraphic.PartKind.PipWound : SteelPartGraphic.PartKind.PipLost;
            }
            shield.gameObject.SetActive(unit.Armor > 0);
            shield.color = t.Get(Ink + "ink2");
            float step = t.Number(Card + "pips.sizePx") + t.Number(Card + "pips.gapPx");
            shield.rectTransform.anchoredPosition = new Vector2(t.Number(Card + "pips.xPx") + Mathf.Min(unit.Max, pips.Length) * step + t.Number(Card + "pips.shield.gapPx") - (shield.rectTransform.sizeDelta.x - t.Number(Card + "pips.sizePx")) / 2,
                shield.rectTransform.anchoredPosition.y);

            move.gameObject.SetActive(!unit.Dog); power.gameObject.SetActive(!unit.Dog && unit.Power > 0);
            move.text = Loc.F("HAR {0}", unit.MoveRange); t.steelText.Paint(move, t.Get(Ink + "ink2"));
            power.text = Loc.F("{0} {1}", Loc.T("GÜÇ"), unit.Power); t.steelText.Paint(power, t.Get(Ink + "ink2"));
        }

        void Rows(RaidTheme t, RaidViewModel vm, RaidTeamModel unit)
        {
            unitCount = vm.UnitRows.Length; gearCount = vm.GearRows.Length;
            int shown = Mathf.Min(rows.Length, unitCount + gearCount + vm.ActionRows.Length);
            var size = new Vector2(t.Number(Card + "widthPx"), t.Number(Card + "headPx") + shown * t.Number(Card + "row.stepPx") + t.Number(Card + "footPx"));
            if (panel.rectTransform.sizeDelta != size)
            {
                panel.rectTransform.sizeDelta = size;
                // Çeliğin geçişi kartın boyuyla uzar: rengini ondan alan parçalar yeniden çizilir
                rule.SetVerticesDirty();
                foreach (var row in rows) row.Face.SetVerticesDirty();
                foreach (var pip in pips) pip.SetVerticesDirty();
                stamp.SetVerticesDirty();
            }
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].gameObject.SetActive(i < shown);
                if (i >= shown) continue;
                int gear = i - unitCount, action = gear - gearCount;
                if (gear < 0) rows[i].Render(t, vm.UnitRows[i], i == 0 ? RaidPersonRowView.Glyph.Move : i == 1 ? RaidPersonRowView.Glyph.Ability : RaidPersonRowView.Glyph.Gear, i == 1 ? "Q" : null, i == 1 && unit.Ability && !vm.Locked);
                else if (action < 0) rows[i].Render(t, vm.GearRows[gear], RaidPersonRowView.Glyph.Gear, gear == vm.GearKey ? "R" : null, !vm.Locked && !vm.GearRows[gear].Used);
                else rows[i].Render(t, vm.ActionRows[action], RaidPersonRowView.Glyph.Ability, action == vm.ActionKey ? "E" : null, !vm.Locked && !vm.ActionRows[action].Used);
            }
        }

        /// <summary>Kişinin damgası (YETİŞEMEZ ya da KİLİTLİ; hangisi olduğuna veri kaynağı karar verir): kartın içeriğinin üstünde, eğik.</summary>
        void Stamp(RaidTheme t, RaidTeamModel unit)
        {
            bool shown = !string.IsNullOrEmpty(unit.Stamp);
            stamp.gameObject.SetActive(shown);
            if (shown) { stampText.text = unit.Stamp; t.steelText.Paint(stampText, t.Get(Card + "stamp.ink")); }
        }

        /// <summary>Yazının eni; yerine sığmayan yazı küçülür (kartın eni değişmez).</summary>
        internal static float Fit(TMP_Text text, float fontSize, float maxWidth)
        {
            text.fontSize = fontSize;
            float width = text.GetPreferredValues(text.text).x;
            if (width <= maxWidth) return width;
            text.fontSize = fontSize * maxWidth / width;
            return maxWidth;
        }
    }
}
