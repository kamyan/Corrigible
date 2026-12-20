using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'unun çelik şekillerinin ortak tabanı (Ek5-E2a, E2b, E3): <see cref="SteelPanelGraphic"/> paneli, <see cref="SteelPartGraphic"/> tuş
    /// başlığını, tur hücresini, evre çipini ve yeşil düğmeyi çizer.
    /// <para>
    /// Dokusuzdur: şekilleri <see cref="RaidTheme.steelPanel"/> malzemesinin shader'ı uzaklıktan çizer, bütün değerler köşe verisindedir. Bu yüzden
    /// aynı tuvaldeki panel ve parçalar tek malzemeyle birlikte çizilir; mesh yalnız boy ya da durum değişince yeniden kurulur. Tuvalin TexCoord1–3
    /// kanalları açık olmalıdır, şekil eksikse açar. Tıklamayı yalnız kutu (RectTransform) alır; gölge, parıltı ve taşan çerçeve almaz.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class SteelGraphic : MaskableGraphic
    {
        /// <summary>Shader'ın şekil türleri (SteelPanel.shader, TEXCOORD1.w).</summary>
        protected const float Body = 0, Shade = 1, Screw = 2, Outline = 3;

        const AdditionalCanvasShaderChannels Channels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
        const string ScrewKey = "hud.ek5.panel.screw.";

        /// <summary>Temanın panel malzemesi; tema yoksa arayüzün kendi malzemesi (şekiller görünmez, düz dörtgen kalır).</summary>
        public override Material defaultMaterial
        {
            get { var t = RaidTheme.Active; return t != null && t.steelPanel != null ? t.steelPanel : base.defaultMaterial; }
        }

        protected override void OnEnable() { base.OnEnable(); OpenChannels(); }
        protected override void OnCanvasHierarchyChanged() { base.OnCanvasHierarchyChanged(); OpenChannels(); }
        protected override void OnTransformParentChanged() { base.OnTransformParentChanged(); OpenChannels(); }

        void OpenChannels()
        {
            var c = isActiveAndEnabled ? canvas : null;
            if (c != null && (c.additionalShaderChannels & Channels) != Channels) c.additionalShaderChannels |= Channels;
        }

        protected sealed override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var t = RaidTheme.Active;
            var box = GetPixelAdjustedRect();
            if (t != null && box.width > 0 && box.height > 0) Draw(vh, t, box);
        }

        /// <summary>Şekilleri arkadan öne ekler (<see cref="Add"/>).</summary>
        protected abstract void Draw(VertexHelper vh, RaidTheme t, Rect box);

        /// <summary>Kenar yumuşatmaya kalan pay (yerel px): yarım boy ölçekte bile bir ekran pikseli.</summary>
        protected const float Feather = 2;

        /// <summary>Tek şekil, dört köşe: kutusu <paramref name="r"/>, çizim alanı <paramref name="margin"/> kadar geniş; veri düzeni shader'ın başında.
        /// <paramref name="turnDeg"/>: şekil kendi ortasında döner (çipin baklavası).</summary>
        protected void Add(VertexHelper vh, Rect r, float margin, Vector4 form, Color a, Color b, Color c, float linearK, float alpha, Vector4 extra = default, float turnDeg = 0)
        {
            Vector2 half = r.size / 2, reach = half + new Vector2(margin, margin);
            var v = UIVertex.simpleVert;
            var tint = color; tint.a *= alpha;
            v.color = tint; v.uv1 = form; v.uv2 = new Vector4(Pack(a), Pack(b), Pack(c), linearK); v.uv3 = extra;
            int n = vh.currentVertCount; var turn = Quaternion.Euler(0, 0, turnDeg);
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(i == 0 || i == 1 ? -reach.x : reach.x, i == 0 || i == 3 ? -reach.y : reach.y);
                v.position = (Vector3)r.center + turn * p; v.uv0 = new Vector4(p.x, p.y, half.x, half.y);
                vh.AddVert(v);
            }
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }

        /// <summary>Köşelerdeki dört yarıklı vida (tasarımın <c>screws</c>'u): yeri, boyu ve yarığı <c>hud.ek5.panel.screw</c>'dan, rengi çağırandan.</summary>
        protected void AddScrews(VertexHelper vh, RaidTheme t, Rect box, Color steel, float linearK)
        {
            float r = t.Number(ScrewKey + "radiusPx"), d = t.Number(ScrewKey + "insetPx");
            var slot = Over(steel, t.Get(ScrewKey + "slot"));
            var form = new Vector4(t.Number(ScrewKey + "slotWidthPx") / 2, t.Number(ScrewKey + "slotHalfPx[0]"), t.Number(ScrewKey + "slotHalfPx[1]"), Screw);
            for (int i = 0; i < 4; i++)
            {
                var c = new Vector2(i % 2 == 0 ? box.xMin + d : box.xMax - d, i < 2 ? box.yMax - d : box.yMin + d);
                Add(vh, new Rect(c.x - r, c.y - r, 2 * r, 2 * r), Feather, form, steel, slot, steel, linearK, 1);
            }
        }

        /// <summary>Çerçevenin kutudan taşan yarısı (yol kutunun <paramref name="inset"/> kadar içinde) ve kenar yumuşatma payı.</summary>
        protected static float EdgeMargin(float width, float inset) => Mathf.Max(0, width / 2 - inset) + Feather;

        /// <summary>sRGB rengi 24 bit tam sayı olarak (float tam taşır; arayüzün 8 bit doğrusal köşe rengi koyu tonları yuvarlardı).</summary>
        protected static float Pack(Color c) { Color32 b = c; return b.r * 65536 + b.g * 256 + b.b; }

        /// <summary>Yarı saydam rengin opak zemin üstündeki sonucu (tasarımın tuvali gibi sRGB'de).</summary>
        protected static Color Over(Color ground, Color ink) { var c = Color.Lerp(ground, ink, ink.a); c.a = 1; return c; }
    }
}
