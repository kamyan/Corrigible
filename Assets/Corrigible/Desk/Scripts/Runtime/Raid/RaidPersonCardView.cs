using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Seçili kişi kartı (Ek5-E5a; PROMPT_rev6_ek5.md §3.7 "Sol alt", tasarımın <c>ui7.js</c>'i): portre diski (kişisizde harf), ad, kitleri (yük
    /// varsa sandık ve YÜK), CAN kareleri ve zırh kalkanı, HAR, GÜÇ; altında tek liste hâlinde satırlar: kitlerin yetenekleri (bitişik kasada
    /// İkmal alma), ekipman, şartı sağlanan hamleler. Kayıt 28 (21 Aralık 2026): Hareket ve plaka satırı, sıra tuşu ve satırların tuş harfleri
    /// kalktı (tuşlar yine çalışır). 22 Aralık 2026: kaçışta kapıda duran kişide listenin başında Çık satırı (<see cref="RaidViewModel.ExitRow"/>). Kapıya yetişemeyen ya da kilitli kişide eğik damga (Ek5-E5b). Kimse seçili değilken ve aynı köşede saha günlüğü açıkken (Ek5-V215) kapalıdır. Kart alt kenarından büyür: boyu satır sayısına göredir. Köpek ve tutsak da aynı kartı alır (köpekte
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
        [Tooltip("Kayıt 28: diskin portresi (kişinin adıyla, PortraitLibrary'den); yoksa ya da kişisizde harf görünür.")]
        [SerializeField] RawImage portrait;
        [SerializeField] PortraitLibrary portraits;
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
        [Tooltip("Satırların işareti (ilk saatler planı, aşama 2), satırlarla aynı sırada.")]
        [SerializeField] CueGlow[] cues = System.Array.Empty<CueGlow>();
        [Header("Damga (en üstte)")]
        [SerializeField] SteelPartGraphic stamp;
        [SerializeField] TMP_Text stampText;

        /// <summary>Son çizimde listenin başındaki Çık (0 ya da 1), uzman ve ekipman satırı sayıları (tık eşlemesi).</summary>
        int exitCount, unitCount, gearCount;

        public void Bind(IRaidCommands commands)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                rows[i].Button.onClick.AddListener(() =>
                {
                    int k = index - exitCount;
                    if (k < 0) commands.EnterGate();
                    else if (k < unitCount) commands.ChooseAbility(k);
                    else if (k < unitCount + gearCount) commands.ChooseGear(k - unitCount);
                    else commands.ChooseAction(k - unitCount - gearCount);
                });
            }
        }

        /// <summary>Üstünde durulan satır; yoksa null (<see cref="RaidMovePopupView"/>).</summary>
        public RaidCardRow Hovered
        {
            get
            {
                if (isActiveAndEnabled) foreach (var row in rows) if (row.isActiveAndEnabled && row.Over) return row.Data;
                return null;
            }
        }

        /// <summary>Hamlesi <paramref name="move"/> olan satırı (<see cref="RaidCardRow.Move"/>) yakar, öbürlerini söndürür; null hepsini. Satır
        /// kartta yoksa ya da basılamıyorsa false.</summary>
        public bool ShowCue(string move, float level)
        {
            int at = move == null || !isActiveAndEnabled ? -1 : System.Array.FindIndex(rows, r => r.isActiveAndEnabled && r.Data != null && r.Data.Move == move && r.Button.interactable);
            for (int i = 0; i < cues.Length; i++) if (cues[i] != null) cues[i].SetLevel(i == at ? level : 0);
            return at >= 0;
        }

        /// <summary>Yanan satır titrer.</summary>
        public void NudgeCue() { foreach (var c in cues) if (c != null && c.Level > 0) c.Nudge(); }

        public System.Collections.Generic.IReadOnlyList<CueGlow> Cues => cues;

        public RectTransform Panel => panel.rectTransform;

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
            var face = portrait != null && portraits != null && !string.IsNullOrEmpty(unit.PortraitKey) ? portraits.TextureFor(PortraitLibrary.KeyOf(unit.PortraitKey)) : null;
            if (portrait != null)
            {
                portrait.gameObject.SetActive(face != null);
                if (face != null) { portrait.texture = face; portrait.uvRect = new Rect(PortraitLibrary.CropOffset, PortraitLibrary.CropScale); }
            }
            letter.gameObject.SetActive(face == null);
            letter.text = string.IsNullOrEmpty(unit.Initial) ? unit.Letter.ToString() : unit.Initial; t.steelText.Paint(letter, t.Get(Card + "disc.letter.ink"));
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

            // 21 Aralık 2026: baskında tuş kısaltmaları gösterilmez (1–3 yine seçer)
            orderKey.gameObject.SetActive(false);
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
            exitCount = vm.ExitRow != null ? 1 : 0; unitCount = vm.UnitRows.Length; gearCount = vm.GearRows.Length;
            int shown = Mathf.Min(rows.Length, exitCount + unitCount + gearCount + vm.ActionRows.Length);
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
            // Satırlar arasındaki boşluk da tutulur: imleç listede inerken hamle penceresi kapanıp açılmaz
            float gap = Mathf.Max(0, t.Number(Card + "row.stepPx") - t.Number(Card + "row.heightPx")) / 2;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].Face.raycastPadding = new Vector4(0, -gap, 0, -gap);
                rows[i].gameObject.SetActive(i < shown);
                if (i >= shown) continue;
                int k = i - exitCount, gear = k - unitCount, action = gear - gearCount;
                if (k < 0) rows[i].Render(t, vm.ExitRow, RaidPersonRowView.Glyph.Move, null, !vm.Locked && !vm.ExitRow.Used);
                else if (gear < 0) rows[i].Render(t, vm.UnitRows[k], RaidPersonRowView.Glyph.Ability, null, unit.Ability && !vm.Locked && !vm.UnitRows[k].Used);
                else if (action < 0) rows[i].Render(t, vm.GearRows[gear], RaidPersonRowView.Glyph.Gear, null, !vm.Locked && !vm.GearRows[gear].Used);
                else rows[i].Render(t, vm.ActionRows[action], RaidPersonRowView.Glyph.Ability, null, !vm.Locked && !vm.ActionRows[action].Used);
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
