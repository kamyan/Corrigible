using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'unun paneli (SonSalter_BaskinYenileme PROMPT §5; telsiz kutusunun dili): düz koyu yüzey, yumuşak gölge ve solda türünü söyleyen
    /// renkli çizgi; köşe, çerçeve, perçin yok. Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.panel</c>), kutu
    /// RectTransform'dan. Çizim yolu <see cref="SteelGraphic"/>'te.
    /// </summary>
    public sealed class SteelPanelGraphic : SteelGraphic
    {
        /// <summary>Soldaki çizgi: Guide seçili kişi ve rehber (sarı), Alert makine, onay ve olay (kırmızı), Team ekip (yeşil), Neutral nesne, kural
        /// kartı ve duraklatma (gri); Rule <see cref="StripColor"/>. Serileştirilir: yeni tür yalnız sona eklenir.</summary>
        public enum StripKind { None, Guide, Alert, Rule, Team, Neutral }

        const string Key = "hud.ek5.panel.";

        [Tooltip("Seçili: sarı, kalın çerçeve.")]
        [SerializeField] bool selected;
        [SerializeField] StripKind strip;
        [Tooltip("Rule çizgisinin rengi: kuralın rengi, tema değil çağıran verir.")]
        [SerializeField] Color stripColor = Color.white;

        float opacity = 1;
        /// <summary>Bütün panelin saydamlığı (kapalı GERİ AL; alfa doğrusal karışımda). Serileştirilmez.</summary>
        public float Opacity { get => opacity; set { if (opacity == value) return; opacity = value; SetVerticesDirty(); } }

        public bool Selected { get => selected; set { if (selected == value) return; selected = value; SetVerticesDirty(); } }
        public StripKind Strip { get => strip; set { if (strip == value) return; strip = value; SetVerticesDirty(); } }
        public Color StripColor { get => stripColor; set { if (stripColor == value) return; stripColor = value; SetVerticesDirty(); } }

        /// <summary>Çizginin rengi; çizgisi olmayanda saydam.</summary>
        public Color Line(RaidTheme t) => strip switch
        {
            StripKind.None => Color.clear, StripKind.Rule => stripColor, StripKind.Guide => t.Get(Key + "strip.selected"), StripKind.Alert => t.Get(Key + "strip.ai"),
            StripKind.Team => t.Get(Key + "strip.team"), _ => t.Get(Key + "strip.neutral"),
        };

        protected override void Draw(VertexHelper vh, RaidTheme t, Rect box)
        {
            // Gölge: gövdenin biçimi, aşağı kaymış ve bulanık (tuvalin shadowBlur'u B: σ = B / 2)
            var shadow = t.Get(Key + "shadow");
            float sigma = t.Number(Key + "shadowBlurPx") / 2, radius = t.Number(Key + "radiusPx");
            var fallen = new Rect(box.x, box.y - t.Number(Key + "shadowOffsetYPx"), box.width, box.height);
            Add(vh, fallen, 3 * sigma, new Vector4(radius, sigma, 0, Shade), shadow, shadow, shadow, t.Number(Key + "shadowLinearK"), shadow.a * opacity);

            var fill = t.Get(PanelFill);
            Add(vh, box, Feather, new Vector4(radius, 0, 0, Body), fill, fill, fill, 1, t.Number(Key + "fillAlpha") * opacity);

            if (strip != StripKind.None)
            {
                Color c = Line(t);
                Add(vh, new Rect(box.x, box.y, t.Number(Key + "strip.widthPx"), box.height), Feather, Vector4.zero, c, c, c, 1, opacity);
            }
            if (selected)
            {
                var edge = t.Get(Key + "edgeSel"); float width = t.Number(Key + "edgeSel.width");
                Add(vh, box, Feather, new Vector4(radius, width, width / 2, Outline), edge, edge, edge, 1, 1);
            }
        }
    }
}
