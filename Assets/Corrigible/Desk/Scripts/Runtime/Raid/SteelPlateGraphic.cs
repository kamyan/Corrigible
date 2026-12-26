using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'unun düz parçası (SonSalter_BaskinYenileme PROMPT §5): dolgu, iç çerçeve (düz ya da kesik), alt çubuk ve yumuşak ışık; tur kutusu,
    /// hamle kutusu, istasyon tabağı, makine dilimi, portrenin çerçevesi. Rengi ve ölçüyü çağıran verir (raid_tokens <c>hud.ek5</c>); panelin
    /// üstündeki yarı saydam renk <see cref="SteelGraphic.OnPanel"/> ile karışmış, opak gelir. Saydam (alfası 0) bölüm çizilmez.
    /// </summary>
    public sealed class SteelPlateGraphic : SteelGraphic
    {
        [SerializeField] Color fill = Color.clear, edge = Color.clear, bar = Color.clear, glow = Color.clear;
        [SerializeField] float edgeWidth, barHeight, glowPx;
        [Tooltip("Kesik çerçeve: çizgi ve boşluk (px); boşsa düz.")]
        [SerializeField] Vector2 dash;

        public Color Fill { get => fill; set => Set(ref fill, value); }
        public Color Edge => edge;
        public float EdgeWidth => edgeWidth;
        public Vector2 Dash => dash;
        public Color Bar => bar;

        public void SetEdge(Color color, float width, Vector2 dashes = default)
        {
            if (edge == color && edgeWidth == width && dash == dashes) return;
            edge = color; edgeWidth = width; dash = dashes; SetVerticesDirty();
        }

        public void ClearEdge() => SetEdge(Color.clear, 0);

        /// <summary>Alt kenardaki çubuk.</summary>
        public void SetBar(Color color, float height)
        {
            if (bar == color && barHeight == height) return;
            bar = color; barHeight = height; SetVerticesDirty();
        }

        /// <summary>Kutunun biçiminde yumuşak ışık; <paramref name="soft"/> yayıldığı uzaklık (px).</summary>
        public void SetGlow(Color color, float soft)
        {
            if (glow == color && glowPx == soft) return;
            glow = color; glowPx = soft; SetVerticesDirty();
        }

        void Set(ref Color field, Color value) { if (field == value) return; field = value; SetVerticesDirty(); }

        protected override void Draw(UnityEngine.UI.VertexHelper vh, RaidTheme t, Rect box)
        {
            if (glow.a > 0 && glowPx > 0) Add(vh, box, 1.5f * glowPx, new Vector4(0, glowPx / 2, 1, Shade), glow, glow, glow, 1, glow.a);
            if (fill.a > 0) Add(vh, box, Feather, Vector4.zero, fill, fill, fill, 1, fill.a);
            if (bar.a > 0 && barHeight > 0) Add(vh, new Rect(box.x, box.y, box.width, barHeight), Feather, Vector4.zero, bar, bar, bar, 1, bar.a);
            if (edge.a > 0 && edgeWidth > 0) Add(vh, box, Feather, new Vector4(0, edgeWidth, edgeWidth / 2, Outline), edge, edge, edge, 1, edge.a, new Vector4(0, dash.x, dash.y, 0));
        }
    }
}
