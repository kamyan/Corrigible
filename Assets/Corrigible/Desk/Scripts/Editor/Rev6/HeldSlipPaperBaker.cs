using System.IO;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 K6: elde gösterilen devir fişinin ekran kâğıdı dokusu (<c>SiginakHud/Held slip/Slip/Paper</c>, 9 dilimli). Kalıcı doku
    /// üretici (sahne kurucusu değil): deterministik; değerler tokendan.
    /// <para>Ek 4 · E3 7c (tasarım K6, kenar ölçümü): kâğıt <c>shiftClose.slip.handPx</c> (560 × 731) + her yanda <see cref="Margin"/> px
    /// gölge payı; renk <c>materials.telexPaper</c> (#EFE4BC); kenar çizgisi yok. Üst kenar taraklı (<c>shiftClose.slip.paper.comb</c>:
    /// derinlik 11, diş 10, boşluk 4, adım 14, ilk dişin başı 1,25 px; boşluklar alfa 0, gölge de girmez). Gölge sert
    /// (<c>shiftClose.slip.paper.shadow</c>: siyah α 0,45, bulanıklık 2 px, ofset 3 px sağa, 7 px aşağı). Dış halka saydam: ekran kâğıdı
    /// 1,8° dönükken kenar basamaklanmaz (doku içi çift doğrusal süzme). İçe aktarma: Sprite, 100 PPU, dilim kenarı (sol 14, alt 16, sağ
    /// 14, üst pay + tarak bandı + 1 = 24; tarak üst kenarda kalır, yalnız orta şerit dikey uzar), Clamp, mip yok, sıkıştırmasız, sRGB.</para>
    /// <para>Aynı üretici yüzün desenli çizgilerini de yazar (<c>shiftClose.slip.rules</c>): noktalı görev ayracı
    /// (<see cref="DotsPath"/>, 1 açık / 1 kapalı) ve alt kesik çizgi (<see cref="DashesPath"/>, 3 / 2); 3 texel yüksek, orta satır opak,
    /// üst ve alt satır saydam (dönük kâğıtta yumuşak kenar), yatayda Repeat; yüzde Tiled, 1 texel = 1 px
    /// (<c>pixelsPerUnitMultiplier</c> 4,8).</para>
    /// </summary>
    public static class HeldSlipPaperBaker
    {
        public const string Path = "Assets/Corrigible/Desk/Art/Rev6/Textures/held_slip_paper.png";
        public const string DotsPath = "Assets/Corrigible/Desk/Art/Rev6/Textures/held_slip_dots.png";
        public const string DashesPath = "Assets/Corrigible/Desk/Art/Rev6/Textures/held_slip_dashes.png";
        /// <summary>Gölge payı (px, her yan).</summary>
        public const int Margin = 12;
        /// <summary>Kâğıdın boyu (px; <c>shiftClose.slip.handPx</c>, yuvarlanmış).</summary>
        public static int PaperW => Mathf.RoundToInt(Num("shiftClose.slip.handPx[0]", 560));
        public static int PaperH => Mathf.RoundToInt(Num("shiftClose.slip.handPx[1]", 731));
        public static int Width => PaperW + 2 * Margin;
        public static int Height => PaperH + 2 * Margin;
        /// <summary>Tarak: derinlik (px), diş genişliği, boşluk, adım, ilk dişin başı (kâğıdın sol kenarından).</summary>
        public static float CombDepth => Num("shiftClose.slip.paper.comb.depth", 11);
        public static float CombTooth => Num("shiftClose.slip.paper.comb.tooth", 10);
        public static float CombStep => Num("shiftClose.slip.paper.comb.step", 14);
        public static float CombFirst => Num("shiftClose.slip.paper.comb.first", 1.25f);
        /// <summary>9 dilim kenarı (px): sol, alt, sağ, üst (Unity <c>spriteBorder</c> sırası); üst = pay + tarak bandı + 1.</summary>
        public static Vector4 Border => new Vector4(Margin + 2, Margin + 4, Margin + 2, Margin + Mathf.CeilToInt(CombDepth) + 1);

        static float ShadowAlpha => Num("shiftClose.slip.paper.shadow.alpha", 0.45f);
        static float ShadowBlur => Mathf.Max(0.01f, Num("shiftClose.slip.paper.shadow.blur", 2f));
        static float ShadowDx => Num("shiftClose.slip.paper.shadow.offset[0]", 3);
        static float ShadowDy => Num("shiftClose.slip.paper.shadow.offset[1]", 7);   // aşağı

        [MenuItem("Corrigible/Rev6/Elde devir fişi kâğıdını üret")]
        static void Menu() => Debug.Log(Bake());

        /// <summary>Dokuları yazar ve içe aktarma ayarlarını uygular; özet döner.</summary>
        public static string Bake()
        {
            Write(Path, Pixels(), Width, Height);
            var ti = (TextureImporter)AssetImporter.GetAtPath(Path);
            if (ti == null) return "içe aktarıcı yok: " + Path;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.spriteBorder = Border;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            string dots = BakePattern(DotsPath, Mathf.RoundToInt(Num("shiftClose.slip.rules.dot[0]", 1)), Mathf.RoundToInt(Num("shiftClose.slip.rules.dot[1]", 1)));
            string dashes = BakePattern(DashesPath, Mathf.RoundToInt(Num("shiftClose.slip.rules.dash[0]", 3)), Mathf.RoundToInt(Num("shiftClose.slip.rules.dash[1]", 2)));
            return $"{Path} {Width}×{Height} (kâğıt {PaperW}×{PaperH}, pay {Margin}), dilim {Border}; {dots}; {dashes}";
        }

        static void Write(string path, Color32[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(px);
                tex.Apply();
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(tex); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>Kâğıdın x aralığındaki kapsama (0–1): <paramref name="x"/> texel'inin [a, b) aralığıyla kesişimi.</summary>
        static float Cover(float x, float a, float b) => Mathf.Clamp01(Mathf.Min(x + 1, b) - Mathf.Max(x, a));

        /// <summary>Tarak bandında (<c>ly</c> &lt; derinlik) kâğıt-yerel texel'in diş kapsaması (0–1).</summary>
        public static float ToothCover(int lx)
        {
            float first = CombFirst, tooth = CombTooth, step = CombStep;
            float c = 0;
            int k0 = Mathf.Max(0, Mathf.FloorToInt((lx - first - tooth) / step)), k1 = Mathf.CeilToInt((lx + 1 - first) / step);
            for (int k = k0; k <= k1; k++)
            {
                float a = first + k * step, b = Mathf.Min(a + tooth, PaperW);
                if (b > a) c += Cover(lx, a, b);
            }
            return Mathf.Clamp01(c);
        }

        /// <summary>Piksel dizisi (Unity sırası: satır 0 en alttadır). Saf ve deterministik (testler doğrudan okur).</summary>
        public static Color32[] Pixels()
        {
            var paper = Token("materials.telexPaper", new Color32(0xEF, 0xE4, 0xBC, 0xFF));
            int pw = PaperW, ph = PaperH, w = Width, h = Height;
            var px = new Color32[w * h];
            int left = Margin, top = Margin;
            float depth = CombDepth, blur = ShadowBlur, alpha = ShadowAlpha, dx = ShadowDx, dy = ShadowDy;
            int depthRows = Mathf.CeilToInt(depth);
            // kâğıdın her texel'i için kapsama (tarak bandında diş kapsaması), gölge kâğıdın ofsetli kopyası
            float PaperCover(int lx, int ly)
            {
                if (lx < 0 || lx >= pw || ly < 0 || ly >= ph) return 0;
                if (ly >= depthRows) return 1;
                float rowCover = Mathf.Clamp01(Mathf.Min(ly + 1, ph) - Mathf.Max(ly, depth)) ;   // tarak bandının alt kenarı kesirliyse
                return Mathf.Max(ToothCover(lx), rowCover);
            }
            for (int y = 0; y < h; y++)          // y yukarıdan aşağı (CSS)
            {
                int row = h - 1 - y;             // Unity satırı
                for (int x = 0; x < w; x++)
                {
                    int lx = x - left, ly = y - top;
                    float cover = PaperCover(lx, ly);
                    // gölge: kâğıt dikdörtgeninin (tarak bandının altı) ofsetli kopyasına uzaklık; bulanıklık boyunca sıfıra iner
                    float sx = lx - dx, sy = ly - dy;
                    float ddx = Mathf.Max(0 - sx, 0, sx - (pw - 1)), ddy = Mathf.Max(depth - sy, 0, sy - (ph - 1));
                    float d = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    float shadow = alpha * Mathf.Clamp01(1f - d / blur);
                    // tarak boşlukları saydam kalır (gölge de girmez); dış halka doku kenarına 3 px kala sıfıra iner
                    bool combGap = lx >= 0 && lx < pw && ly >= 0 && ly < depthRows;
                    if (combGap) shadow = 0;
                    int toEdge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    shadow *= Mathf.Clamp01(toEdge / 3f);
                    // kâğıt gölgenin üstünde (önceden çarpılmamış alfa: renk kâğıt, alfa birleşik)
                    float a = cover + shadow * (1 - cover);
                    Color c = a > 0 ? new Color(paper.r * cover / a, paper.g * cover / a, paper.b * cover / a, a) : new Color(0, 0, 0, 0);
                    px[row * w + x] = c;
                }
            }
            return px;
        }

        /// <summary>Desen dokusu: <paramref name="on"/> açık + <paramref name="off"/> kapalı texel, 3 satır (orta opak beyaz).</summary>
        public static Color32[] PatternPixels(int on, int off)
        {
            int w = Mathf.Max(1, on + off), h = 3;
            var px = new Color32[w * h];
            for (int x = 0; x < w; x++) px[1 * w + x] = x < on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            for (int x = 0; x < w; x++) { px[x] = new Color32(255, 255, 255, 0); px[2 * w + x] = new Color32(255, 255, 255, 0); }
            return px;
        }

        static string BakePattern(string path, int on, int off)
        {
            int w = Mathf.Max(1, on + off);
            Write(path, PatternPixels(on, off), w, 3);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return "içe aktarıcı yok: " + path;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.spriteBorder = Vector4.zero;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return $"{System.IO.Path.GetFileName(path)} {w}×3 ({on}/{off})";
        }

        static float Num(string key, float fallback)
        {
            var theme = SiginakTheme.Active;
            return theme != null ? theme.NumberOf(key, fallback) : fallback;
        }

        static Color Token(string key, Color fallback)
        {
            var theme = SiginakTheme.Active;
            return theme != null && theme.TryGet(key, out var c) ? new Color(c.r, c.g, c.b, 1) : fallback;
        }
    }
}
