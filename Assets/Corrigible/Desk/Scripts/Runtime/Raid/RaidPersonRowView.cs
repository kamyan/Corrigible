using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Seçili kişi kartının bir hamle kutusu (SonSalter_BaskinYenileme PROMPT §5): hamlenin simgesi (<see cref="RaidCardRow.Move"/> adıyla), altında
    /// kısa adı, sağ üstte erimi (<see cref="RaidCardRow.Reach"/>, yalnız sayı). Hâlleri: kurulu (sarı dolu), üstünde durulan (açık çerçeve),
    /// harcanmış (soluk, üstü çizili), kullanılamıyor (soluk, kesik çerçeve). Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens
    /// <c>hud.ek5.card.box</c>). Kutuları <see cref="RaidPersonCardView"/> dizer.
    /// </summary>
    public sealed class RaidPersonRowView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const string Box = "hud.ek5.card.box.", Ink = "hud.ek5.ink.";

        [SerializeField] SteelPlateGraphic face, strike;
        [SerializeField] Button button;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label, value;

        public Button Button => button;
        public SteelPlateGraphic Face => face;
        /// <summary>Gösterilen satır (hamle penceresi okur).</summary>
        public RaidCardRow Data { get; private set; }
        /// <summary>İmleç kutunun üstünde mi (kapalı kutuda da; hamle penceresi).</summary>
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData e) { Over = true; Ground(RaidTheme.Active); }
        public void OnPointerExit(PointerEventData e) { Over = false; Ground(RaidTheme.Active); }
        void OnDisable() => Over = false;

        public void Render(RaidTheme t, RaidCardRow row, RaidThumbLibrary icons, bool interactable)
        {
            Data = row;
            button.interactable = interactable;
            bool dim = row.Used && !row.Armed, struck = dim && row.Spent;
            float seen = struck ? t.Number(Box + "spent.alpha") : dim ? t.Number(Box + "blocked.alpha") : 1;
            Color ink = row.Armed ? t.Get(Box + "armed.ink") : SteelGraphic.OnPanel(t, t.Get(Ink + "ink"), seen);
            Color note = row.Armed ? ink : SteelGraphic.OnPanel(t, t.Get(Ink + "mute"), seen);
            Ground(t);

            icon.sprite = icons != null ? icons.Find(row.Move) ?? icons.Find("guc") : null;
            icon.color = ink;
            string reach = row.Reach;
            value.gameObject.SetActive(!string.IsNullOrEmpty(reach));
            value.text = reach ?? string.Empty; t.steelText.Paint(value, note);
            label.text = string.IsNullOrEmpty(row.Label) ? row.Text : row.Label; t.steelText.Paint(label, ink);
            Name(t);
            strike.gameObject.SetActive(struck);
            if (struck) strike.Fill = ink;
        }

        /// <summary>Ad tek satırdır; en küçük boyda da sığmazsa simge küçülüp yukarı çıkar, ad iki satıra bölünür.</summary>
        void Name(RaidTheme t)
        {
            float most = t.Number(Box + "label.maxPx"), size = t.Number(Box + "label.font[2]"), least = t.Number(Box + "label.minFontPx");
            var place = label.rectTransform;
            label.textWrappingMode = TextWrappingModes.NoWrap; label.lineSpacing = 0;
            RaidPersonCardView.Fit(label, size, most);
            bool two = label.fontSize < least && label.text.IndexOf(' ') > 0;
            string at = Box + (two ? "twoLine." : "");
            if (two)
            {
                // İki satır birbirine en yakın uzunlukta bölünür
                string text = label.text; int cut = -1;
                for (int i = text.IndexOf(' '); i > 0; i = text.IndexOf(' ', i + 1)) if (cut < 0 || Mathf.Max(i, text.Length - i - 1) < Mathf.Max(cut, text.Length - cut - 1)) cut = i;
                label.text = text.Substring(0, cut) + "\n" + text.Substring(cut + 1);
                RaidPersonCardView.Fit(label, least, most);
                string step = t.Number(Box + "twoLine.stepPx").ToString(System.Globalization.CultureInfo.InvariantCulture);
                label.text = "<line-height=" + step + ">" + label.text;
            }
            place.anchoredPosition = new Vector2(place.anchoredPosition.x, -t.Number(two ? Box + "twoLine.baselinePx" : Box + "label.baselinePx"));
            float side = t.Number(at + "iconPx");
            icon.rectTransform.sizeDelta = new Vector2(side, side);
            icon.rectTransform.anchoredPosition = new Vector2((t.Number(Box + "sizePx[0]") - side) / 2, -t.Number(at + "iconYPx"));
        }

        void Ground(RaidTheme t)
        {
            if (t == null || Data == null) return;
            bool dim = Data.Used && !Data.Armed, struck = dim && Data.Spent, over = Over && !dim && !Data.Armed;
            var fill = t.Get(Box + (over ? "hover.fill" : "fill"));
            if (dim) fill.a *= t.Number(Box + (struck ? "spent.alpha" : "blocked.alpha"));
            face.Fill = Data.Armed ? t.Get(Box + "armed.fill") : SteelGraphic.OnPanel(t, fill);
            if (over) face.SetEdge(SteelGraphic.OnPanel(t, t.Get(Box + "hover.edge"), t.Number(Box + "hover.edgeAlpha")), t.Number(Box + "hover.edge.width"));
            else if (dim && !struck) face.SetEdge(SteelGraphic.OnPanel(t, t.Get(Box + "blocked.edge"), t.Number(Box + "blocked.alpha")), t.Number(Box + "blocked.edge.width"),
                new Vector2(t.Number(Box + "blocked.dashPx[0]"), t.Number(Box + "blocked.dashPx[1]")));
            else face.ClearEdge();
        }
    }
}
