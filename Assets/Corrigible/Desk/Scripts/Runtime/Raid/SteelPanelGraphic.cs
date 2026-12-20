using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'unun çelik paneli (Ek5-E2a; PROMPT_rev6_ek4.md §6.4 "Panel dili", tasarımın <c>th_celik.js</c> U.panel'i): dikey geçişli gövde,
    /// çerçeve, üst parlama, yumuşak gölge; isteğe bağlı dört yarıklı vida (tasarımın <c>small</c>'u vidasız) ve sol şerit (<c>ui7.js</c>).
    /// Ölçü ve renkler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.panel</c>), kutu RectTransform'dan. Çizim yolu <see cref="SteelGraphic"/>'te.
    /// </summary>
    public sealed class SteelPanelGraphic : SteelGraphic
    {
        /// <summary>Sol şerit: rehber notu sarı; son tur onayı ve olay şeridi kırmızı; kuralın kartı <see cref="StripColor"/>'da (Ek5-E6a).
        /// Serileştirilir: yeni tür yalnız sona eklenir.</summary>
        public enum StripKind { None, Guide, Alert, Rule }

        const string Key = "hud.ek5.panel.";

        [Tooltip("Seçili: sarı, kalın çerçeve.")]
        [SerializeField] bool selected;
        [Tooltip("Köşelerde dört vida (tasarımda küçük panellerde yok).")]
        [SerializeField] bool screws = true;
        [SerializeField] StripKind strip;
        [Tooltip("Rule şeridinin rengi: kuralın rengi, tema değil çağıran verir.")]
        [SerializeField] Color stripColor = Color.white;

        public bool Selected { get => selected; set { if (selected == value) return; selected = value; SetVerticesDirty(); } }
        public bool Screws { get => screws; set { if (screws == value) return; screws = value; SetVerticesDirty(); } }
        public StripKind Strip { get => strip; set { if (strip == value) return; strip = value; SetVerticesDirty(); } }
        public Color StripColor { get => stripColor; set { if (stripColor == value) return; stripColor = value; SetVerticesDirty(); } }

        protected override void Draw(VertexHelper vh, RaidTheme t, Rect box)
        {
            float radius = t.Number(Key + "radiusPx");
            Color top = t.Get(Key + "fill.top"), bottom = t.Get(Key + "fill.bottom");

            // Gölge: gövdenin biçimi, aşağı kaymış ve bulanık (tuvalin shadowBlur'u B: σ = B / 2)
            var shadow = t.Get(Key + "shadow");
            float sigma = t.Number(Key + "shadowBlurPx") / 2;
            var fallen = new Rect(box.x, box.y - t.Number(Key + "shadowOffsetYPx"), box.width, box.height);
            Add(vh, fallen, 3 * sigma, new Vector4(radius, sigma, 0, Shade), shadow, shadow, shadow, t.Number(Key + "shadowLinearK"), shadow.a);

            // Gövde, çerçeve ve üst parlama: çerçevenin yolu kutunun biraz içinde, kalınlığı yolun iki yanında. Parlama gövdenin üstünde yarı
            // saydam ince çizgidir; zemini belli olduğundan karışmış rengiyle yazılır
            float y = t.Number(Key + "highlightYPx");
            var gleam = new Vector4(Pack(Over(Color.Lerp(top, bottom, y / box.height), t.Get(Key + "highlight"))), y, t.Number(Key + "highlightPx") / 2, t.Number(Key + "highlightInsetPx"));
            float edge = t.Number(Key + (selected ? "edgeSel.width" : "edge.width")), inset = t.Number(Key + "edgePathInsetPx");
            Add(vh, box, EdgeMargin(edge, inset), new Vector4(radius, edge, inset, Body), top, bottom,
                t.Get(Key + (selected ? "edgeSel" : "edge")), t.Number(Key + (selected ? "edgeSelLinearK" : "edgeLinearK")), 1, gleam);

            if (screws) AddScrews(vh, t, box, t.Get(Key + "screw.color"), t.Number(Key + "screw.linearK"));

            if (strip != StripKind.None)
            {
                float cut = t.Number(Key + "strip.insetYPx");
                Color c = strip == StripKind.Rule ? stripColor : t.Get(Key + (strip == StripKind.Guide ? "strip.guide" : "strip.alert"));
                Add(vh, new Rect(box.x, box.y + cut, t.Number(Key + "strip.widthPx"), box.height - 2 * cut), Feather, Vector4.zero, c, c, c, t.Number(Key + "strip.linearK"), 1);
            }
        }
    }
}
