using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// İşaretin kutusu (SonSalter_IlkSaatler PROMPT §3, §4, §8): soluk amber dolgu, düz kenar ve dışına doğru sönen hale; tek dokusuz ağ. Fişteki
    /// düğmenin çevresi, panonun boş yuvası ve açılan göstergenin kenarı bunu kullanır. Ölçüler kutunun kendi biriminde (<see cref="Shape"/>); kenar
    /// dikdörtgenin <b>içinde</b> ya da dışında durur, hale hep kenarın dışındadır. Nabız ağı yeniden kurmaz, çizerin alfasını sürer.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CueBox : MaskableGraphic
    {
        [Tooltip("Dolgunun payı (0: yalnız kenar ve hale).")]
        [SerializeField, Range(0, 1)] float fill;
        [Tooltip("Kenarın ve halenin kalınlığı (kutunun birimi).")]
        [SerializeField, Min(0)] float edge = 4, halo = 13;
        [Tooltip("Kenarın köşesi (dış yarıçap).")]
        [SerializeField, Min(0)] float radius;
        [Tooltip("Kenar dikdörtgenin dışında: içindeki yazıyı ve kâğıdı örtmez.")]
        [SerializeField] bool outside;
        [Tooltip("Halenin kenardaki alfası.")]
        [SerializeField, Range(0, 1)] float haloAlpha = 0.55f;

        [Tooltip("Bir ekran pikselinin (1080p) kutunun biriminde karşılığı: HUD'da 1, dünya tuvallerinde bakışın uzaklığına göre.")]
        [SerializeField, Min(0.01f)] float unitsPerPx = 1;

        /// <summary>Halenin katları ve köşenin dilimleri.</summary>
        const int Rings = 6, Corner = 5;

        float level;
        bool paper;

        public float Level => level;
        public float Fill => fill;
        public float Edge => edge;
        public float Halo => halo;

        /// <summary>Kenar ve hale ekran pikselinde (<c>deskCue.*Px</c>); dolgu payı olduğu gibi kalır.</summary>
        public void ShapePx(float edgePx, float haloPx) => Shape(fill, edgePx * unitsPerPx, haloPx * unitsPerPx);

        public void Shape(float fillShare, float edgeWidth, float haloWidth)
        {
            if (Mathf.Approximately(fill, fillShare) && Mathf.Approximately(edge, edgeWidth) && Mathf.Approximately(halo, haloWidth)) return;
            fill = fillShare; edge = edgeWidth; halo = haloWidth;
            SetVerticesDirty();
        }

        /// <summary>Dolgu yazılı kâğıdın üstünde: amberle çarpılır, kâğıt ısınır ama koyu yazısı koyu kalır (yalnız <c>Cue Box World</c>).</summary>
        public void OverPaper(bool on)
        {
            if (paper == on) return;
            paper = on;
            SetVerticesDirty();
        }

        public void SetLevel(float value)
        {
            level = value;
            canvasRenderer.SetAlpha(value);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            canvasRenderer.cullTransparentMesh = true; // sönükken çizilmez (cull kullanılmaz: kesilen çizerin ağı hiç kurulmaz)
            SetLevel(level);
        }

        protected override void UpdateGeometry()
        {
            base.UpdateGeometry();
            canvasRenderer.SetAlpha(level);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var t = SiginakTheme.Active;
            if (t == null) return;
            Color inner = t.ColorOf("deskCue.color"), line = t.ColorOf("deskCue.frameColor");
            var r = rectTransform.rect;
            // Kenarın iç ve dış yüzü; dolgu iç yüzün içinde
            float grow = outside ? edge : 0;
            var outer = Grow(r, grow);
            var hole = Grow(r, grow - edge);
            float rim = Mathf.Min(radius, Mathf.Min(outer.width, outer.height) / 2);
            float inside = Mathf.Max(0, rim - edge);
            if (fill > 0) { inner.a = fill; Disc(vh, hole, inside, inner); }
            if (edge > 0) Ring(vh, hole, inside, outer, rim, line, line);
            for (int i = 0; i < Rings && halo > 0; i++)
            {
                float a = (float)i / Rings, b = (float)(i + 1) / Rings;
                Ring(vh, Grow(outer, a * halo), rim + a * halo, Grow(outer, b * halo), rim + b * halo, At(line, a), At(line, b));
            }
        }

        Color At(Color c, float k) { c.a = haloAlpha * (1 - k) * (1 - k); return c; }

        static Rect Grow(Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + 2 * by, r.height + 2 * by);

        /// <summary>Yuvarlak köşeli dikdörtgenin çevresi, sağ üst köşeden saatin tersine.</summary>
        static Vector2 Rim(Rect r, float radius, int i)
        {
            int side = i / (Corner + 1);
            float a = (side + (float)(i % (Corner + 1)) / Corner) * Mathf.PI / 2;
            var c = new Vector2(side == 0 || side == 3 ? r.xMax - radius : r.xMin + radius, side < 2 ? r.yMax - radius : r.yMin + radius);
            return c + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        void Ring(VertexHelper vh, Rect a, float ra, Rect b, float rb, Color ca, Color cb)
        {
            const int n = 4 * (Corner + 1);
            int at = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                vh.AddVert(Rim(a, ra, i), ca * color, Vector4.zero);
                vh.AddVert(Rim(b, rb, i), cb * color, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int p = at + 2 * i, q = at + 2 * ((i + 1) % n);
                vh.AddTriangle(p, p + 1, q + 1);
                vh.AddTriangle(p, q + 1, q);
            }
        }

        void Disc(VertexHelper vh, Rect r, float radius, Color c)
        {
            const int n = 4 * (Corner + 1);
            int at = vh.currentVertCount;
            for (int i = 0; i < n; i++) vh.AddVert(Rim(r, radius, i), c * color, new Vector4(paper ? 1 : 0, 0));
            for (int i = 2; i < n; i++) vh.AddTriangle(at, at + i - 1, at + i);
        }
    }
}
