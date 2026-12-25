using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Telsiz kutusunun zemini (SonSalter_TelsizKonusmalari): koyu düz kutu, solda konuşanın rengindeki çubuk ve çubuktan içeri sönen hafif
    /// renk. Tek çizim. Değerler raid_tokens › hud.ek5.radio (<c>ground</c>, <c>bar.*</c>); <see cref="RadioCaptionView"/> verir.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadioBoxGraphic : MaskableGraphic
    {
        [Tooltip("Proje doğrusal uzayda karıştırır: 0,99, tasarımın sRGB'deki 0,93'ünün beyaz karedeki karşılığı (hud.ek5.radio.ground).")]
        [SerializeField] Color ground = new Color32(14, 17, 14, 252);
        [Tooltip("Soldaki çubuğun eni ve satır yazılınca ya da vuruş gelince kalınlaşması (px; bar.widthPx, bar.flashPx).")]
        [SerializeField] float barWidth = 5, barFlash = 5;
        [Tooltip("Çubuktan içeri sönen rengin gücü ve kutunun ne kadarına uzandığı (bar.wash, bar.washReach).")]
        [SerializeField, Range(0, 1)] float wash = .12f, washReach = .5f;
        Color tint = Color.white;
        float flash;

        public Color Ground => ground;
        public float BarWidth => barWidth;

        /// <summary>Tokenlardan gelen ölçüler; değişmediyse yeniden çizmez.</summary>
        public void Configure(Color groundColor, float width, float flashWidth, float washLevel, float washLength)
        {
            if (ground == groundColor && barWidth == width && barFlash == flashWidth && wash == washLevel && washReach == washLength) return;
            ground = groundColor; barWidth = width; barFlash = flashWidth; wash = washLevel; washReach = washLength;
            SetVerticesDirty();
        }

        /// <summary>Konuşanın rengi ve çubuğun parlaması (0–1).</summary>
        public void Set(Color voice, float light)
        {
            if (tint == voice && Mathf.Approximately(flash, light)) return;
            tint = voice; flash = light;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float mid = r.xMin + r.width * washReach, bar = r.xMin + barWidth + barFlash * flash;
            Color near = Color.Lerp(ground, tint, wash + .1f * flash);
            near.a = ground.a;
            Quad(vh, r.xMin, mid, r, near, ground);
            Quad(vh, mid, r.xMax, r, ground, ground);
            Quad(vh, r.xMin, bar, r, tint, tint);
        }

        void Quad(VertexHelper vh, float x0, float x1, Rect r, Color left, Color right)
        {
            left *= color; right *= color;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, r.yMin, 0), left, Vector4.zero);
            vh.AddVert(new Vector3(x0, r.yMax, 0), left, Vector4.zero);
            vh.AddVert(new Vector3(x1, r.yMax, 0), right, Vector4.zero);
            vh.AddVert(new Vector3(x1, r.yMin, 0), right, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
