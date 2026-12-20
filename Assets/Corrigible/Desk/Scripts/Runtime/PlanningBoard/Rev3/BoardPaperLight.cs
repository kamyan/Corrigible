using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4 kâğıtlarının ışık hesabı (Ek 5 · Ek5-F1; token <c>board.k4v8.light</c>). Pano lambası yeni kâğıtların altında 48 kata varan bir
    /// dağılım verir, tasarımın kâğıtları ise köşelere doğru en çok %16 kararır. Işık ve pano değişmediği için farkı kâğıdın albedosu taşır:
    /// iç alanın tamamına yayılan bir harita (<c>_BaseMap</c>, açık ve koyu tonlar için iki tane) kâğıdın yerinden örneklenir
    /// (<see cref="BoardPaper"/>), yazının köşe rengi de aynı haritadan hesaplanır (<see cref="Ink(Color, Vector2, Texture2D, float)"/>).
    /// Saf hesap: sahneye dokunmaz.
    /// </summary>
    public static class BoardPaperLight
    {
        static float N(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        /// <summary>Malzeme tabanının böleni: <c>_BaseColor</c> = T⁻¹(tasarım) / Scale, harita değeri × Scale. Taban 0–1'de kalsın diye.</summary>
        public static float Scale => N("board.k4v8.light.scale", 3f);
        /// <summary>Işıklı TMP yazısının (Smoothness 0) etkin albedosu = <see cref="TextFloor"/> + <see cref="TextSlope"/> · köşe rengi (doğrusal).</summary>
        public static float TextSlope => N("board.k4v8.light.textSlope", 0.64f);
        public static float TextFloor => N("board.k4v8.light.textFloor", 0.0075f);

        // ---------------------------------------------------------------- ton eğrisi (URP Neutral; K4 pozunda etkin)

        static float Curve(float x)
        {
            const float a = 0.2f, b = 0.29f, c = 0.24f, d = 0.272f, e = 0.02f, f = 0.3f;
            return (x * (a * x + c * b) + d * e) / (x * (a * x + b) + d * f) - e / f;
        }

        /// <summary>URP'nin Neutral ton eğrisi (kanal başına, doğrusal): sahne ışıması → ekran.</summary>
        public static float Tonemap(float x)
        {
            float white = 1f / Curve(5.3f);
            return Mathf.Clamp01(Curve(Mathf.Max(0, x) * white) * white);
        }

        /// <summary><see cref="Tonemap"/>'in tersi (ikiye bölme; ekran ≥ 1 ise üst sınır).</summary>
        public static float InverseTonemap(float y)
        {
            float lo = 0, hi = 16;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Tonemap(mid) < y) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>Tasarım rengini (sRGB) veren sahne ışıması / <see cref="Scale"/>, doğrusal.</summary>
        public static Color BaseLinear(Color design)
        {
            var l = design.linear;
            float s = Mathf.Max(1e-4f, Scale);
            return new Color(InverseTonemap(l.r) / s, InverseTonemap(l.g) / s, InverseTonemap(l.b) / s, design.a);
        }

        // ---------------------------------------------------------------- yer

        /// <summary>
        /// Kâğıdın pano mm'sindeki dikdörtgeninden <c>_BaseMap_ST</c> (iç alanda yer) ve <c>_DetailAlbedoMap_ST</c> (kâğıdın kendi 0–1'i; URP Lit
        /// ayrıntı UV'sini temel haritanın dönüşmüş UV'sinden aldığı için temelin tersi). Mesh'in UV0'ı kâğıtta 0–1, v yukarı.
        /// </summary>
        public static void TilingOf(Rect mm, out Vector4 map, out Vector4 shade)
        {
            float w = Mathf.Max(0.01f, mm.width) / BoardLayout.InnerWidthMm, h = Mathf.Max(0.01f, mm.height) / BoardLayout.InnerHeightMm;
            float x = mm.x / BoardLayout.InnerWidthMm, y = 1f - (mm.y + mm.height) / BoardLayout.InnerHeightMm;
            map = new Vector4(w, h, x, y);
            shade = new Vector4(1f / w, 1f / h, -x / w, -y / h);
        }

        /// <summary>Haritanın pano mm'sindeki değeri (doğrusal; okunabilir doku).</summary>
        public static Color ShareAt(Texture2D map, Vector2 mm) =>
            map == null ? Color.white : map.GetPixelBilinear(mm.x / BoardLayout.InnerWidthMm, 1f - mm.y / BoardLayout.InnerHeightMm);

        // ---------------------------------------------------------------- mürekkep

        /// <summary>
        /// Işıklı yazının köşe rengi: <paramref name="design"/> (§2.3 rengi) <paramref name="mm"/> noktasında ekranda tasarımın gölgelenmiş rengini
        /// versin. <paramref name="darkMap"/>: token <c>board.k4v8.light.mapDark</c>. 1'i aşan kanal 1'e kırpılır (açık yazı karanlık köşede);
        /// yükseltilmiş yüz renkli malzemede (<c>_FaceColor</c>) katsayı <paramref name="face"/>'tir (<see cref="BoardInk"/>).
        /// </summary>
        public static Color Ink(Color design, Vector2 mm, Texture2D darkMap, float face = 1f)
        {
            var need = InkNeed(BaseLinear(design), mm, darkMap) / Mathf.Max(1e-3f, face);
            return new Color(Mathf.Clamp01(need.r), Mathf.Clamp01(need.g), Mathf.Clamp01(need.b), design.a).gamma;
        }

        /// <summary>Yüz rengi 1 iken gereken köşe rengi, doğrusal ve kırpılmamış (<paramref name="baseLinear"/>: <see cref="BaseLinear"/>).
        /// <paramref name="glow"/>: yazının <c>_Emission</c>'ı; yazı ayrıca köşe rengi × glow kadar ışır (eksi: söner).</summary>
        public static Color InkNeed(Color baseLinear, Vector2 mm, Texture2D darkMap, float glow = 0)
        {
            var share = ShareAt(darkMap, mm);
            float slope = Mathf.Max(1e-3f, TextSlope), floor = TextFloor, scale = Mathf.Max(1e-4f, Scale);
            float Need(float want, float part) => (want * part - floor) / (slope + glow * part / scale);
            return new Color(Need(baseLinear.r, share.r), Need(baseLinear.g, share.g), Need(baseLinear.b, share.b), baseLinear.a);
        }

        /// <summary>Koyu yazının yere bağlı ek harf ağırlığı (<c>_IsoPerimeter.x</c>): doğrusal kenar yumuşatması, kâğıt beyaza yaklaştıkça harfi
        /// inceltir. Pay 1'in altındayken (lambanın en parlak yeri) <c>board.k4v8.light.textBright</c> · (1 − pay); açık yazıda 0.</summary>
        public static float BrightWeight(Color baseLinear, Vector2 mm, Texture2D darkMap) =>
            baseLinear.grayscale > 0.05f ? 0 : N("board.k4v8.light.textBright", 0.12f) * Mathf.Max(0, 1 - ShareAt(darkMap, mm).r);
    }
}
