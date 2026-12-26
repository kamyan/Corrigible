using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Seçili kişi kartı (SonSalter_BaskinYenileme PROMPT §5): solda büyük dikdörtgen portre (kişisizde harf), sağında ad, kit, can kareleri ve
    /// zırh kalkanı, adım (HAR) ve güç simgeyle; altında hamlelerin kutuları (<see cref="RaidPersonRowView"/>): Çık, kit yetenekleri, ekipman, şartı
    /// sağlanan hamleler. Dörtten fazlası alta geçer ve kart uzar. İkmal yükü can karelerinin satırında. Kilitli kişide kutuların üstünde eğik
    /// damga. Kimse seçili değilken ve aynı köşede saha günlüğü açıkken (Ek5-V215) kapalıdır. Köpekte ve tutsakta güç yok, köpekte adım da yok.
    /// <para>Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.card</c>); sabit yerler ve fontlar prefab'da, aynı değerlerde. Kutular
    /// prefab'da hazırdır, fazlası kapanır. Yalnız <see cref="RaidViewModel"/>'i gösterir; kuralı bilmez. Kutuya basmak tuşuyla aynı komuttur.</para>
    /// </summary>
    public sealed class RaidPersonCardView : MonoBehaviour
    {
        const string Card = "hud.ek5.card.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPanelGraphic panel;
        [Header("Kimlik")]
        [SerializeField] SteelPlateGraphic portraitBack, portraitFrame;
        [SerializeField] TMP_Text letter;
        [Tooltip("Kişinin portresi (PortraitLibrary'den, adıyla); yoksa ya da kişisizde harf görünür.")]
        [SerializeField] RawImage portrait;
        [SerializeField] PortraitLibrary portraits;
        [SerializeField] TMP_Text person, role;
        [SerializeField] Image loadIcon;
        [SerializeField] TMP_Text loadLabel;
        [Header("Can ve sayılar")]
        [SerializeField] SteelPartGraphic[] pips = System.Array.Empty<SteelPartGraphic>();
        [SerializeField] Image shield, moveIcon, powerIcon;
        [SerializeField] TMP_Text move, power;
        [Header("Hamle kutuları (soldan sağa, sonra alt satır)")]
        [SerializeField] RaidPersonRowView[] rows = System.Array.Empty<RaidPersonRowView>();
        [Tooltip("Kutuların işareti (ilk saatler planı, aşama 2), kutularla aynı sırada.")]
        [SerializeField] CueGlow[] cues = System.Array.Empty<CueGlow>();
        [SerializeField] RaidThumbLibrary icons;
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

        /// <summary>Üstünde durulan kutunun satırı; yoksa null (<see cref="RaidMovePopupView"/>).</summary>
        public RaidCardRow Hovered
        {
            get
            {
                if (isActiveAndEnabled) foreach (var row in rows) if (row.isActiveAndEnabled && row.Over) return row.Data;
                return null;
            }
        }

        /// <summary>Hamlesi <paramref name="move"/> olan kutuyu (<see cref="RaidCardRow.Move"/>) yakar, öbürlerini söndürür; null hepsini. Kutu
        /// kartta yoksa ya da basılamıyorsa false.</summary>
        public bool ShowCue(string move, float level)
        {
            int at = move == null || !isActiveAndEnabled ? -1 : System.Array.FindIndex(rows, r => r.isActiveAndEnabled && r.Data != null && r.Data.Move == move && r.Button.interactable);
            for (int i = 0; i < cues.Length; i++) if (cues[i] != null) cues[i].SetLevel(i == at ? level : 0);
            return at >= 0;
        }

        /// <summary>Yanan kutu titrer.</summary>
        public void NudgeCue() { foreach (var c in cues) if (c != null && c.Level > 0) c.Nudge(); }

        public System.Collections.Generic.IReadOnlyList<CueGlow> Cues => cues;

        public RectTransform Panel => panel.rectTransform;

        public void Unbind() { foreach (var row in rows) row.Button.onClick.RemoveAllListeners(); }

        public void Render(RaidViewModel vm)
        {
            var unit = vm.FieldLog == null ? vm.UnitCard : null; var t = RaidTheme.Active;
            gameObject.SetActive(unit != null);
            if (unit == null || t == null) return;
            float width = Boxes(t, vm, unit);
            Identity(t, unit, Stats(t, unit, width));
            Health(t, unit, width);
            Stamp(t, unit);
        }

        /// <param name="right">Sayıların başladığı yer: ad ona değmez.</param>
        void Identity(RaidTheme t, RaidTeamModel unit, float right)
        {
            var face = portraits != null && !string.IsNullOrEmpty(unit.PortraitKey) ? portraits.TextureFor(PortraitLibrary.KeyOf(unit.PortraitKey)) : null;
            portrait.gameObject.SetActive(face != null);
            if (face != null) { portrait.texture = face; portrait.uvRect = Crop(face, portrait.rectTransform.rect.size); }
            portraitBack.Fill = t.Get(Card + "portrait.back");
            portraitFrame.SetEdge(SteelGraphic.OnPanel(t, t.Get(Card + "portrait.edge"), t.Number(Card + "portrait.edgeAlpha")), t.Number(Card + "portrait.edge.width"));
            letter.gameObject.SetActive(face == null);
            letter.text = string.IsNullOrEmpty(unit.Initial) ? unit.Letter.ToString() : unit.Initial; t.steelText.Paint(letter, t.Get(Card + "portrait.letter.ink"));

            person.text = string.IsNullOrEmpty(unit.Person) ? unit.Name : unit.Person; t.steelText.Paint(person, t.Get(Ink + "ink"));
            Fit(person, t.Number(Card + "name.font[2]"), right - t.Number(Card + "name.gapPx") - t.Number(Card + "name.xPx"));
            role.text = unit.Role; t.steelText.Paint(role, t.Get(Ink + "mute"));
            Fit(role, t.Number(Card + "role.font[2]"), panel.rectTransform.sizeDelta.x - t.Number(Card + "role.rightPx") - t.Number(Card + "role.xPx"));
        }

        /// <summary>Portrenin (kendi çerçevesi dışarıda) kutunun oranındaki en büyük parçası, yanlardan ortalı, üstten hizalı.</summary>
        static Rect Crop(Texture face, Vector2 box)
        {
            Vector2 at = PortraitLibrary.CropOffset, span = PortraitLibrary.CropScale;
            if (face.width <= 0 || box.x <= 0 || box.y <= 0) return new Rect(at, span);
            float have = face.width * span.x / (face.height * span.y), want = box.x / box.y;
            if (have > want) { float w = span.x * want / have; return new Rect(at.x + (span.x - w) / 2, at.y, w, span.y); }
            float h = span.y * have / want;
            return new Rect(at.x, at.y + span.y - h, span.x, h);
        }

        /// <summary>Adım ve güç, sağa dayalı; sayıların başladığı yeri döndürür.</summary>
        float Stats(RaidTheme t, RaidTeamModel unit, float width)
        {
            float x = width - t.Number(Card + "stats.rightPx");
            Pair(t, powerIcon, power, unit.Power, !unit.Dog && unit.Power > 0, ref x);
            Pair(t, moveIcon, move, unit.MoveRange, !unit.Dog, ref x);
            return x;
        }

        static void Pair(RaidTheme t, Image icon, TMP_Text text, int value, bool shown, ref float x)
        {
            icon.gameObject.SetActive(shown); text.gameObject.SetActive(shown);
            if (!shown) return;
            text.text = value.ToString(); t.steelText.Paint(text, t.Get(Ink + "ink")); icon.color = t.Get(Ink + "mute");
            x -= text.GetPreferredValues(text.text).x;
            text.rectTransform.anchoredPosition = new Vector2(x, text.rectTransform.anchoredPosition.y);
            x -= t.Number(Card + "stats.iconGapPx") + t.Number(Card + "stats.iconPx");
            icon.rectTransform.anchoredPosition = new Vector2(x, icon.rectTransform.anchoredPosition.y);
            x -= t.Number(Card + "stats.gapPx");
        }

        void Health(RaidTheme t, RaidTeamModel unit, float width)
        {
            float size = t.Number(Card + "pips.sizePx"), gap = t.Number(Card + "pips.gapPx"), x = t.Number(Card + "pips.xPx");
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < unit.Max);
                pips[i].Kind = i < unit.Hp ? SteelPartGraphic.PartKind.Pip : SteelPartGraphic.PartKind.PipLost;
            }
            x += Mathf.Min(unit.Max, pips.Length) * (size + gap);
            shield.gameObject.SetActive(unit.Armor > 0); shield.color = t.Get("hud.ek5.pips.shield");
            shield.rectTransform.anchoredPosition = new Vector2(x + gap, shield.rectTransform.anchoredPosition.y);

            loadIcon.gameObject.SetActive(unit.Carrying); loadLabel.gameObject.SetActive(unit.Carrying);
            if (!unit.Carrying) return;
            loadLabel.text = Loc.T("YÜK"); t.steelText.Paint(loadLabel, t.Get(Card + "load.ink")); loadIcon.color = t.Get(Card + "load.ink");
            x = width - t.Number(Card + "load.rightPx") - loadLabel.GetPreferredValues(loadLabel.text).x;
            loadLabel.rectTransform.anchoredPosition = new Vector2(x, loadLabel.rectTransform.anchoredPosition.y);
            loadIcon.rectTransform.anchoredPosition = new Vector2(x - t.Number(Card + "load.gapPx") - t.Number(Card + "load.iconPx"), loadIcon.rectTransform.anchoredPosition.y);
        }

        /// <summary>Kutuları yazar ve kartın boyunu verir; kartın enini döndürür.</summary>
        float Boxes(RaidTheme t, RaidViewModel vm, RaidTeamModel unit)
        {
            exitCount = vm.ExitRow != null ? 1 : 0; unitCount = vm.UnitRows.Length; gearCount = vm.GearRows.Length;
            int shown = Mathf.Min(rows.Length, exitCount + unitCount + gearCount + vm.ActionRows.Length), most = Mathf.Max(1, Mathf.RoundToInt(t.Number(Card + "maxBoxes")));
            var size = new Vector2(t.Number(Card + "baseWidthPx") + Mathf.Clamp(shown, t.Number(Card + "minBoxes"), most) * (t.Number(Card + "box.sizePx[0]") + t.Number(Card + "box.gapPx")),
                t.Number(Card + "heightPx") + Mathf.Max(0, (shown - 1) / most) * t.Number(Card + "box.stepYPx"));
            if (panel.rectTransform.sizeDelta != size) panel.rectTransform.sizeDelta = size;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].gameObject.SetActive(i < shown);
                if (i >= shown) continue;
                int k = i - exitCount, gear = k - unitCount, action = gear - gearCount;
                if (k < 0) rows[i].Render(t, vm.ExitRow, icons, !vm.Locked && !vm.ExitRow.Used);
                else if (gear < 0) rows[i].Render(t, vm.UnitRows[k], icons, unit.Ability && !vm.Locked && !vm.UnitRows[k].Used);
                else if (action < 0) rows[i].Render(t, vm.GearRows[gear], icons, !vm.Locked && !vm.GearRows[gear].Used);
                else rows[i].Render(t, vm.ActionRows[action], icons, !vm.Locked && !vm.ActionRows[action].Used);
            }
            return size.x;
        }

        /// <summary>Kişinin damgası (KİLİTLİ; hangisi olduğuna veri kaynağı karar verir): ilk kutuların üstünde, eğik.</summary>
        void Stamp(RaidTheme t, RaidTeamModel unit)
        {
            bool shown = !string.IsNullOrEmpty(unit.Stamp);
            stamp.gameObject.SetActive(shown);
            if (!shown) return;
            stampText.text = unit.Stamp; t.steelText.Paint(stampText, t.Get(Card + "stamp.ink"));
            // Kutuların alanına sığar: uzun damga (İngilizce) küçülür
            float left = t.Number(Card + "box.xPx"), room = panel.rectTransform.sizeDelta.x - left - t.Number(Card + "stats.rightPx"), padX = t.Number(Card + "stamp.padPx[0]");
            float wide = Fit(stampText, t.Number(Card + "stamp.font[2]"), room - 2 * padX);
            stamp.rectTransform.sizeDelta = new Vector2(wide + 2 * padX, stampText.fontSize + 2 * t.Number(Card + "stamp.padPx[1]"));
            stamp.rectTransform.anchoredPosition = new Vector2(left + room / 2, stamp.rectTransform.anchoredPosition.y);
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
