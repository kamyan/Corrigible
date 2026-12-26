using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Seçili kişi kartının bir yetenek satırı (Ek5-E5a; PROMPT_rev6_ek5.md §3.7, tasarımın <c>ui7.js</c>'i): simge, ad, tuş başlığı ve sağda kısa
    /// değer. Hâlleri: açık kip (yeşil çerçeve, ad 700), kullanılabilir, kullanılmış (gri, üstü çizili, değersiz), kullanılamıyor (gri, kesik çerçeve).
    /// Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.card.row</c>). Satırları <see cref="RaidPersonCardView"/> dizer.
    /// </summary>
    public sealed class RaidPersonRowView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>Satırın simgesi: yürüyüş, yetenek ve hamle, ekipman.</summary>
        public enum Glyph { Move, Ability, Gear }

        const string Row = "hud.ek5.card.row.", Ink = "hud.ek5.ink.", Cap = "hud.ek5.buttons.key.";

        [SerializeField] SteelPartGraphic face;
        [SerializeField] Button button;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label, value, keyText;
        [SerializeField] SteelPartGraphic key, strike;
        [Tooltip("Simge dokuları, Glyph sırasıyla.")]
        [SerializeField] Sprite[] glyphs = System.Array.Empty<Sprite>();

        public Button Button => button;
        /// <summary>Çelik zemini kartın geçişine göre boyanan yüz (kartın boyu değişince yeniden çizilir).</summary>
        public SteelPartGraphic Face => face;
        /// <summary>Gösterilen satır (hamle penceresi okur).</summary>
        public RaidCardRow Data { get; private set; }
        /// <summary>İmleç satırın üstünde mi (kapalı satırda da; hamle penceresi).</summary>
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData e) => Over = true;
        public void OnPointerExit(PointerEventData e) => Over = false;
        void OnDisable() => Over = false;

        /// <param name="shortcut">Satırın tuşu; yoksa null.</param>
        public void Render(RaidTheme t, RaidCardRow row, Glyph glyph, string shortcut, bool interactable)
        {
            Data = row;
            bool on = row.Armed, dim = row.Used && !on, struck = dim && row.Spent;
            face.Kind = on ? SteelPartGraphic.PartKind.RowOn : dim && !struck ? SteelPartGraphic.PartKind.RowOff : SteelPartGraphic.PartKind.Row;
            button.interactable = interactable;
            Color off = t.Get(Ink + "off"), second = t.Get(Ink + "ink2");
            icon.sprite = glyphs[(int)glyph];
            // Şimşek renkli dokudur, hâlin rengini almaz (tasarımda da)
            icon.color = glyph == Glyph.Ability ? Color.white : on ? t.Get(Row + "on.edge") : dim ? off : second;

            float rowWidth = ((RectTransform)transform).rect.width, right = rowWidth - t.Number(Row + "value.rightPx"), x = t.Number(Row + "name.xPx");
            value.gameObject.SetActive(!string.IsNullOrEmpty(row.Value) && !struck);
            if (value.gameObject.activeSelf)
            {
                value.text = row.Value; t.steelText.Paint(value, dim ? off : second);
                right -= value.GetPreferredValues(row.Value).x + t.Number(Row + "value.gapPx");
            }
            key.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));
            float gap = t.Number(Row + "key.gapPx"), cap = 0;
            if (key.gameObject.activeSelf)
            {
                keyText.text = shortcut; t.steelText.Paint(keyText, dim && !struck ? off : t.Get(Ink + "mute"));
                cap = Mathf.Max(t.Number(Cap + "minWidthPx"), keyText.GetPreferredValues(shortcut).x + t.Number(Cap + "padPx"));
                key.rectTransform.sizeDelta = new Vector2(cap, t.Number(Cap + "heightPx"));
                right -= cap + gap;
            }

            label.font = DeskTheme.Active.Font(on ? DeskFont.LfBold : DeskFont.LfSemiBold);
            label.text = string.IsNullOrEmpty(row.Label) ? row.Text : row.Label;
            t.steelText.Paint(label, dim ? off : t.Get(Ink + "ink"));
            float width = RaidPersonCardView.Fit(label, t.Number(Row + "name.font[2]"), right - x);
            if (key.gameObject.activeSelf) key.rectTransform.anchoredPosition = new Vector2(x + width + gap, -t.Number(Row + "key.yPx"));
            strike.gameObject.SetActive(struck);
            if (struck) strike.rectTransform.sizeDelta = new Vector2(width + t.Number(Row + "strike.padPx"), t.Number(Row + "strike.heightPx"));
        }
    }
}
