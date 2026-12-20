using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın sonucunun tam ekran karartması, açıklığı ve parıltısı (Ek5-E12a): tek dörtgen, çizimi <c>OutcomeDim.shader</c>'da. Değerleri
    /// <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.outcomeDim</c>), yerini ve paylarını çağıran verir (<see cref="Show"/>). Tuvalin
    /// TexCoord1–3 kanalları açık olmalıdır.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RaidOutcomeShade : Graphic
    {
        const string Key = "hud.ek5.outcomeDim.";

        Vector2 centre;
        float dim = 1, open = 1;

        /// <summary>Açıklığın merkezi (yerel), karartmanın ve açıklığın payı (testler).</summary>
        public Vector2 Centre => centre;
        public float Dark => dim;
        public float Opening => open;

        /// <param name="at">Açıklığın merkezi, bu şeklin yerel uzayında.</param>
        /// <param name="dark">Karartmanın payı: 0 yok, 1 tam.</param>
        /// <param name="opening">Açıklığın ve parıltının payı: 0 kapalı, 1 tam yarıçap.</param>
        public void Show(Vector2 at, float dark, float opening)
        {
            if (centre == at && dim == dark && open == opening) return;
            centre = at; dim = dark; open = opening;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var t = RaidTheme.Active;
            var box = GetPixelAdjustedRect();
            if (t == null || box.width <= 0 || box.height <= 0) return;
            float Number(string key) => t.Number(Key + key);

            var v = UIVertex.simpleVert;
            v.color = color;
            v.uv1 = new Vector4(Number("alpha") * dim, Number("glow.alpha") * open, Pack(t.Get(Key + "color")), Pack(t.Get(Key + "glow.color")));
            v.uv2 = new Vector4(Number("stops[1][0]"), open > 0 ? Number("stops[0][1]") : 0, Number("stops[1][1]"), Number("stops[2][1]"));
            v.uv3 = new Vector4(Number("fit[0]"), Number("fit[1]"));
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(i < 2 ? box.xMin : box.xMax, i == 0 || i == 3 ? box.yMin : box.yMax);
                v.position = p;
                v.uv0 = new Vector4(p.x - centre.x, p.y - centre.y, Number("radiusPx") * open, Number("glow.radiusPx") * open);
                vh.AddVert(v);
            }
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
        }

        /// <summary>sRGB rengi 24 bit tam sayı olarak (arayüzün 8 bit doğrusal köşe rengi koyu tonu yuvarlardı).</summary>
        static float Pack(Color c) { Color32 b = c; return b.r * 65536 + b.g * 256 + b.b; }
    }
}
