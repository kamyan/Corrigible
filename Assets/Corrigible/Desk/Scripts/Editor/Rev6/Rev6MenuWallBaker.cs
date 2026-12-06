using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 Aşama 2 · menü sahanlığının dokuları (rtex.js concrete() ve rmenu2.js :153–187 tarifinin C# karşılığı): tek
    /// beton duvar (kalıp paneli ton farkı ve derzleri, bağ delikleri, derzden su izleri, kelepçe ve vidalardan pas akıntısı,
    /// yükselen nem bandı ve kireç, tavan kiri, lamba isi, cihaz arkası kir, eski dübel yamaları) ve emaye levhanın yüzü
    /// (krem boya, kenar aşınması, çerçeve, vida delikleri, pas). Başlık ve yazılar TMP'dedir (çevrilir), dokuya basılmaz.
    /// Rev3TextureBaker emsali: sahne kurmaz, yalnız doku üretir.
    /// </summary>
    public static class Rev6MenuWallBaker
    {
        /// <summary>Duvar (duvar çerçevesinde, m): x −2,5 … 2,7; y 0,53 … 3,13 (tokens › menu.rev6.wall).</summary>
        public const float WallX0 = -2.5f, WallW = 5.2f, WallY0 = 0.53f, WallH = 2.6f;
        public const int Ppm = 640;
        const float RunY = 2.12f;

        [MenuItem("Corrigible/Rev6/Menü dokularını fırınla")]
        static void Menu() => Debug.Log("[Rev6] " + BakeAll());

        public static string BakeAll()
        {
            Directory.CreateDirectory(Rev6MenuModels.TexDir);
            var t0 = DateTime.Now;
            string a = BakeWall();
            string b = BakePlate();
            AssetDatabase.Refresh();
            Import(Rev6MenuModels.TexDir + "/tx_menuWall_BC.png", false, 4096);
            Import(Rev6MenuModels.TexDir + "/tx_menuWall_N.png", true, 4096);
            Import(Rev6MenuModels.TexDir + "/tx_menuPlate_BC.png", false, 1024);
            Rev6MenuModels.Materials();
            AssetDatabase.SaveAssets();
            return $"{a}; {b} ({(DateTime.Now - t0).TotalSeconds:F1} s)";
        }

        static void Import(string path, bool normal, int max)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return;
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !normal;
            imp.maxTextureSize = max;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ gürültü (rtex.js)

        sealed class Rng
        {
            uint s;
            public Rng(int seed) { s = unchecked((uint)seed * 2654435761u); if (s == 0) s = 1; }
            public float Next()
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return s / 4294967296f;
            }
        }

        sealed class Noise
        {
            readonly int[] p = new int[512];
            readonly float[] val = new float[256];

            public Noise(int seed)
            {
                var r = new Rng(seed);
                var perm = new int[256];
                for (int i = 0; i < 256; i++) perm[i] = i;
                for (int i = 255; i > 0; i--) { int j = (int)(r.Next() * (i + 1)); (perm[i], perm[j]) = (perm[j], perm[i]); }
                for (int i = 0; i < 512; i++) p[i] = perm[i & 255];
                for (int i = 0; i < 256; i++) val[i] = r.Next();
            }

            public float At(float x, float y)
            {
                int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
                float xf = x - xi, yf = y - yi;
                int X = xi & 255, Y = yi & 255;
                float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
                float a = val[p[p[X] + Y]], b = val[p[p[X + 1] + Y]], c = val[p[p[X] + Y + 1]], d = val[p[p[X + 1] + Y + 1]];
                return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
            }

            public float Fbm(float x, float y, int oct = 5, float lac = 2.03f, float g = 0.5f)
            {
                float s = 0, a = 1, f = 1, nm = 0;
                for (int i = 0; i < oct; i++) { s += a * At(x * f + i * 17.3f, y * f - i * 9.1f); nm += a; a *= g; f *= lac; }
                return s / nm;
            }
        }

        static float Sstep(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }

        // ------------------------------------------------------------------ katman (RGBA float, sol üst köşe orijin)

        sealed class Layer
        {
            public readonly int W, H;
            public readonly float[] R, G, B, A;

            public Layer(int w, int h) { W = w; H = h; R = new float[w * h]; G = new float[w * h]; B = new float[w * h]; A = new float[w * h]; }

            public void Over(int i, float r, float g, float b, float a)
            {
                if (a <= 0) return;
                float na = a + A[i] * (1 - a);
                if (na <= 0) return;
                R[i] = (r * a + R[i] * A[i] * (1 - a)) / na;
                G[i] = (g * a + G[i] * A[i] * (1 - a)) / na;
                B[i] = (b * a + B[i] * A[i] * (1 - a)) / na;
                A[i] = na;
            }

            /// <summary>Dışbükey çokgeni (piksel) doldurur; renk ve alfa piksel başına (y'ye bağlı degrade için) işlevle.</summary>
            public void Poly(IList<Vector2> pts, Func<float, float, Color> paint)
            {
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var p in pts) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
                int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(maxY));
                var xs = new List<float>();
                for (int y = y0; y <= y1; y++)
                {
                    float sy = y + 0.5f;
                    xs.Clear();
                    for (int i = 0; i < pts.Count; i++)
                    {
                        var a = pts[i];
                        var b = pts[(i + 1) % pts.Count];
                        if ((a.y <= sy && b.y > sy) || (b.y <= sy && a.y > sy)) xs.Add(a.x + (sy - a.y) / (b.y - a.y) * (b.x - a.x));
                    }
                    xs.Sort();
                    for (int k = 0; k + 1 < xs.Count; k += 2)
                    {
                        int xa = Mathf.Max(0, Mathf.CeilToInt(xs[k] - 0.5f)), xb = Mathf.Min(W - 1, Mathf.FloorToInt(xs[k + 1] - 0.5f));
                        for (int x = xa; x <= xb; x++)
                        {
                            var c = paint(x + 0.5f, sy);
                            Over(y * W + x, c.r, c.g, c.b, c.a);
                        }
                    }
                }
            }

            public void Rect(float x, float y, float w, float h, Func<float, float, Color> paint) =>
                Poly(new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, paint);

            public void Ellipse(float cx, float cy, float rx, float ry, Func<float, float, Color> paint, int seg = 40)
            {
                var pts = new Vector2[seg];
                for (int i = 0; i < seg; i++) { float a = i / (float)seg * Mathf.PI * 2; pts[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry); }
                Poly(pts, paint);
            }

            public void Stroke(Vector2 a, Vector2 b, float width, Color c)
            {
                var d = (b - a).normalized;
                var n = new Vector2(-d.y, d.x) * width / 2;
                Poly(new[] { a + n, b + n, b - n, a - n }, (_, __) => c);
            }

            /// <summary>Üç geçişli kutu bulanıklığı (Gauss yaklaşığı), sigma piksel.</summary>
            public void Blur(float sigma)
            {
                if (sigma < 0.5f) return;
                int r = Mathf.Max(1, Mathf.RoundToInt(sigma * 0.85f));
                for (int pass = 0; pass < 3; pass++)
                {
                    BlurPremul(r, true);
                    BlurPremul(r, false);
                }
            }

            void BlurPremul(int r, bool horizontal)
            {
                int n = horizontal ? W : H, lines = horizontal ? H : W;
                var line = new float[4, n];
                for (int l = 0; l < lines; l++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        int idx = horizontal ? l * W + i : i * W + l;
                        float a = A[idx];
                        line[0, i] = R[idx] * a; line[1, i] = G[idx] * a; line[2, i] = B[idx] * a; line[3, i] = a;
                    }
                    for (int ch = 0; ch < 4; ch++)
                    {
                        float acc = 0;
                        var outv = new float[n];
                        for (int i = -r; i <= r; i++) acc += line[ch, Mathf.Clamp(i, 0, n - 1)];
                        for (int i = 0; i < n; i++)
                        {
                            outv[i] = acc / (2 * r + 1);
                            acc += line[ch, Mathf.Min(n - 1, i + r + 1)] - line[ch, Mathf.Max(0, i - r)];
                        }
                        for (int i = 0; i < n; i++) line[ch, i] = outv[i];
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int idx = horizontal ? l * W + i : i * W + l;
                        float a = line[3, i];
                        A[idx] = a;
                        if (a > 1e-5f) { R[idx] = line[0, i] / a; G[idx] = line[1, i] / a; B[idx] = line[2, i] / a; }
                    }
                }
            }

            /// <summary>Bu katmanı <paramref name="target"/>'ın üstüne bindirir.</summary>
            public void Onto(Layer target)
            {
                for (int i = 0; i < A.Length; i++) target.Over(i, R[i], G[i], B[i], A[i]);
            }
        }

        static Color Rgba(float r, float g, float b, float a) => new(r / 255f, g / 255f, b / 255f, a);

        // ------------------------------------------------------------------ duvar

        // rmenu2 yerleşimi (duvar çerçevesi, m)
        const float RackL = -1.02f, Clock = -0.59f, RackR = -0.16f, Ayar = 0.37f, Cikis = 0.93f, LampL = -0.59f, LampR = 0.62f;
        static readonly float[] PlateXs = { -0.88f, -0.34f, 0.35f, 0.89f };
        const float PlateY = 0.952f, PlateW = 0.52f, PlateH = 0.15f;

        static string BakeWall()
        {
            int w = Mathf.RoundToInt(WallW * Ppm), h = Mathf.RoundToInt(WallH * Ppm);
            float yTop = WallY0 + WallH;
            float PX(float mx) => (mx - WallX0) * Ppm;
            float PY(float my) => (yTop - my) * Ppm;

            // Cihazlar: (x, y merkez, g, y)
            var dev = new[]
            {
                (RackL, 1.39f, 0.22f, 0.42f), (RackR, 1.39f, 0.22f, 0.42f), (Clock, 1.475f, 0.53f, 0.72f), (Ayar, 1.49f, 0.54f, 0.74f), (Cikis, 1.5f, 0.42f, 0.52f),
                (0f, RunY, 0.16f, 0.16f), (LampL, RunY, 0.34f, 0.15f), (LampR, RunY, 0.34f, 0.15f)
            };
            float LR = LampR - 0.175f, LL = LampL + 0.175f, TE = Ayar - 0.12f, CD = Clock - 0.212f;
            var nd = new Noise(61);
            float Damp(float mx) => 0.86f + 0.16f * (nd.Fbm(mx * 2.2f, 0.5f, 4) - 0.5f);

            // --- Kir (koyulaşma; yalnız alfa kullanılır)
            var dirt = new Layer(w, h);
            {
                var l = new Layer(w, h);
                foreach (var (cx, cy, dw, dh) in dev) l.Rect(PX(cx - dw / 2 - 0.006f), PY(cy + dh / 2 + 0.006f), (dw + 0.012f) * Ppm, (dh + 0.012f) * Ppm, (_, __) => new Color(0, 0, 0, 0.5f));
                foreach (float px in PlateXs) l.Rect(PX(px - PlateW / 2), PY(PlateY + PlateH / 2), PlateW * Ppm, PlateH * Ppm, (_, __) => new Color(0, 0, 0, 0.5f));
                l.Blur(0.016f * Ppm);
                l.Onto(dirt);
            }
            for (int d = 0; d < 5; d++)
            {
                var (cx, cy, dw, dh) = dev[d];
                var l = new Layer(w, h);
                float top = PY(cy - dh / 2), len = 0.3f * Ppm;
                l.Rect(PX(cx - dw * 0.4f), top, dw * 0.8f * Ppm, len, (_, y) => new Color(0, 0, 0, 0.2f * (1 - Mathf.Clamp01((y - top) / len))));
                l.Blur(0.025f * Ppm);
                l.Onto(dirt);
            }
            {
                var l = new Layer(w, h);
                var soot = new Color(0, 0, 0, 0.35f);
                float lw = 0.03f * Ppm;
                l.Stroke(new Vector2(PX(LL), PY(RunY)), new Vector2(PX(LR), PY(RunY)), lw, soot);
                l.Stroke(new Vector2(PX(TE), PY(RunY)), new Vector2(PX(TE), PY(1.86f)), lw, soot);
                l.Stroke(new Vector2(PX(LampL - 0.18f), PY(RunY)), new Vector2(PX(CD), PY(RunY)), lw, soot);
                l.Stroke(new Vector2(PX(CD), PY(RunY)), new Vector2(PX(CD), PY(1.84f)), lw, soot);
                foreach (float cxx in new[] { Cikis - 0.035f, Cikis + 0.045f }) l.Stroke(new Vector2(PX(cxx), PY(3.2f)), new Vector2(PX(cxx), PY(1.76f)), lw, soot);
                l.Blur(0.008f * Ppm);
                l.Onto(dirt);
            }
            {
                // Kalıp panelleri arası ton farkı
                var r = new Rng(23);
                for (int i = -3; i <= 4; i++)
                for (int j = -1; j <= 1; j++)
                {
                    float a = r.Next() * 0.07f;
                    dirt.Rect(PX(0.6f + i * 1.2f - 1.2f), PY(0.5f + j * 2.4f + 2.4f), 1.2f * Ppm, 2.4f * Ppm, (_, __) => new Color(0, 0, 0, a));
                }
            }
            {
                // Tavan kiri
                float end = PY(2.8f);
                dirt.Rect(0, 0, w, end, (_, y) => new Color(0, 0, 0, 0.34f * (1 - y / end)));
            }
            {
                // Derzden su izleri
                var l = new Layer(w, h);
                var r = new Rng(37);
                for (int i = 0; i < 95; i++)
                {
                    float sx = WallX0 + r.Next() * WallW;
                    bool seam = r.Next() < 0.4f;
                    float mx = seam ? 0.6f + Mathf.Round((sx - 0.6f) / 1.2f) * 1.2f + (r.Next() - 0.5f) * 0.08f : sx;
                    float y0s = r.Next() < 0.6f ? 2.9f + (r.Next() - 0.5f) * 0.02f : yTop;
                    float L = 0.12f + Mathf.Pow(r.Next(), 1.8f) * 1.4f, wd = 0.006f + r.Next() * 0.03f, a = 0.06f + r.Next() * 0.17f;
                    float j1 = (r.Next() - 0.5f) * 0.01f, j2 = (r.Next() - 0.5f) * 0.01f;
                    float top = PY(y0s), bottom = PY(y0s - L);
                    l.Poly(new[]
                    {
                        new Vector2(PX(mx - wd / 2), top), new Vector2(PX(mx + wd / 2), top), new Vector2(PX(mx + wd * 0.2f + j1), bottom), new Vector2(PX(mx - wd * 0.2f + j2), bottom)
                    }, (_, y) =>
                    {
                        float t = Mathf.Clamp01((y - top) / Mathf.Max(1, bottom - top));
                        float al = t < 0.6f ? Mathf.Lerp(a, a * 0.6f, t / 0.6f) : Mathf.Lerp(a * 0.6f, 0, (t - 0.6f) / 0.4f);
                        return new Color(0, 0, 0, al);
                    });
                }
                l.Blur(0.003f * Ppm);
                l.Onto(dirt);
            }
            foreach (float lx in new[] { LampL, LampR })
            {
                // Lamba isi
                float cx = PX(lx), cy = PY(RunY + 0.2f), rr = 0.26f * Ppm;
                dirt.Ellipse(cx, cy, rr, rr * 1.5f, (x, y) =>
                {
                    float dx = (x - cx) / rr, dy = (y - cy) / (rr * 1.5f);
                    return new Color(0, 0, 0, 0.26f * Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy)));
                });
            }
            {
                // Yükselen nem bandı ve sınır çizgisi
                var l = new Layer(w, h);
                var pts = new List<Vector2> { new Vector2(0, PY(0.4f)) };
                for (float mx = WallX0; mx <= WallX0 + WallW + 0.02f; mx += 0.02f) pts.Add(new Vector2(PX(mx), PY(Damp(mx))));
                pts.Add(new Vector2(PX(WallX0 + WallW + 0.02f), PY(0.4f)));
                FillStrips(l, pts, new Color(0, 0, 0, 0.2f));
                for (int i = 1; i + 1 < pts.Count - 1; i++) l.Stroke(pts[i], pts[i + 1], 0.008f * Ppm, new Color(0, 0, 0, 0.24f));
                l.Blur(0.004f * Ppm);
                l.Onto(dirt);
            }

            // --- Boya (renkli: pas, kireç, dübel yamaları)
            var paint = new Layer(w, h);
            {
                var rust = new Layer(w, h);
                var r = new Rng(91);
                var points = RustPoints();
                for (int i = 0; i < points.Count; i++)
                    Rust(rust, PX(points[i].x), PY(points[i].y), (0.06f + r.Next() * 0.24f) * Ppm, (0.01f + r.Next() * 0.012f) * Ppm, 0.16f + r.Next() * 0.16f, 300 + i);
                rust.Blur(0.0016f * Ppm);
                rust.Onto(paint);
            }
            {
                var l = new Layer(w, h);
                foreach (var (mx, my, rw, rh, s) in new[] { (-1.56f, 1.72f, 0.13f, 0.08f, 3), (1.52f, 1.08f, 0.1f, 0.07f, 5) })
                {
                    var r = new Rng(s);
                    var pts = new Vector2[14];
                    for (int k = 0; k < 14; k++)
                    {
                        float a = k / 14f * Mathf.PI * 2, rr = 0.75f + r.Next() * 0.35f;
                        pts[k] = new Vector2(PX(mx + Mathf.Cos(a) * rw / 2 * rr), PY(my + Mathf.Sin(a) * rh / 2 * rr));
                    }
                    l.Poly(pts, (_, __) => Rgba(150, 146, 137, 0.2f));
                }
                l.Blur(0.002f * Ppm);
                l.Onto(paint);
            }
            {
                // Kireçlenme (nem çizgisinin hemen üstü)
                var l = new Layer(w, h);
                var n = new Noise(57);
                for (float mx = WallX0; mx < WallX0 + WallW; mx += 0.01f)
                {
                    float a = Mathf.Min(0.42f, 0.08f + 0.9f * Mathf.Max(0, n.Fbm(mx * 6, 1.3f, 3) - 0.47f));
                    l.Rect(PX(mx), PY(Damp(mx) + 0.006f), 0.012f * Ppm, 0.034f * Ppm, (_, __) => Rgba(212, 208, 196, a));
                }
                l.Blur(0.006f * Ppm);
                l.Onto(paint);
            }

            // --- Beton (rtex.js concrete)
            Color baseC = Rev6MenuModels.Hex("#8B8881");
            var n1 = new Noise(17); var n2 = new Noise(118); var n3 = new Noise(219); var n4 = new Noise(320); var n5 = new Noise(421);
            var col = new Color32[w * h];
            var hgt = new float[w * h];
            const float pw = 1.2f, ph = 2.4f, offX = 0.6f, offY = 0.5f;
            var ties = new List<Vector2>();
            foreach (float x in new[] { -2.1f, -1.5f, -0.9f, -0.3f, 0.3f, 0.9f, 1.5f, 2.1f, 2.7f }) { ties.Add(new Vector2(x, 2.845f)); ties.Add(new Vector2(x, 0.835f)); }
            for (int j = 0; j < h; j++)
            {
                float my = yTop - j / (float)Ppm;
                for (int i = 0; i < w; i++)
                {
                    float mx = WallX0 + i / (float)Ppm;
                    int k = j * w + i;
                    float lv = n1.Fbm(mx * 0.55f, my * 0.55f, 4), mv = n2.Fbm(mx * 4.2f, my * 4.2f, 4), fine = n3.At(mx * 160, my * 160), fine2 = n5.At(mx * 60, my * 60);
                    float pn = n4.At(mx * 120, my * 120), pn2 = n4.At(mx * 38 + 50, my * 38 - 40);
                    float pore = (pn < 0.04f ? (0.04f - pn) / 0.04f : 0) + (pn2 < 0.02f ? (0.02f - pn2) / 0.02f * 0.8f : 0);
                    float hv = 0.55f + 0.22f * (mv - 0.5f) + 0.06f * (fine - 0.5f) + 0.05f * (fine2 - 0.5f) - 0.55f * pore;
                    float shade = 0.80f + 0.34f * (lv - 0.5f) * 2 * 0.5f + 0.10f * (mv - 0.5f) + 0.06f * (fine - 0.5f) - 0.42f * pore;
                    float streak = n5.Fbm(mx * 9, my * 0.35f, 3);
                    shade *= 1 - 0.12f * Sstep(0.55f, 0.85f, streak);
                    // Kalıp paneli derzi
                    float fx = (mx - offX) / pw, fy = (my - offY) / ph;
                    float dx = Mathf.Abs(fx - Mathf.Round(fx)) * pw, dy = Mathf.Abs(fy - Mathf.Round(fy)) * ph;
                    const float sw = 0.0035f;
                    float seamD = Mathf.Min(dx, dy);
                    if (seamD < sw) { float t = 1 - seamD / sw; hv -= 0.22f * t; shade *= 1 - 0.22f * t; }
                    else if (seamD < sw * 2.6f) { float t = 1 - (seamD - sw) / (sw * 1.6f); hv += 0.05f * t; shade *= 1 + 0.04f * t; }
                    foreach (var tie in ties)
                    {
                        float ex = mx - tie.x, ey = my - tie.y;
                        if (Mathf.Abs(ex) > 0.025f || Mathf.Abs(ey) > 0.025f) continue;
                        float rr = Mathf.Sqrt(ex * ex + ey * ey);
                        if (rr < 0.0105f) { float t = 1 - rr / 0.0105f; hv -= 0.55f * Sstep(0, 0.5f, t); shade *= 0.5f + 0.5f * (1 - Sstep(0.15f, 0.7f, t)); }
                        else if (rr < 0.021f) { float t = 1 - (rr - 0.0105f) / 0.0105f; shade *= 1 + 0.07f * t; hv += 0.03f * t; }
                    }
                    shade *= 1 - 0.75f * dirt.A[k];
                    float r = baseC.r * shade, g = baseC.g * shade, b = baseC.b * shade;
                    float pa = paint.A[k];
                    if (pa > 0)
                    {
                        float wear = (Sstep(0.5f, 0.72f, n3.Fbm(mx * 30, my * 30, 3)) * 0.7f + pore * 1.1f) * (my < 2.36f ? 0.25f : 0.7f);
                        float a = Mathf.Clamp01(pa * (1 - wear)) * 0.92f;
                        r += (paint.R[k] - r) * a; g += (paint.G[k] - g) * a; b += (paint.B[k] - b) * a;
                        hv += 0.02f * a;
                    }
                    // Doku satırları Unity'de alttan başlar
                    int ui = (h - 1 - j) * w + i;
                    col[ui] = new Color32((byte)(Mathf.Clamp01(r) * 255), (byte)(Mathf.Clamp01(g) * 255), (byte)(Mathf.Clamp01(b) * 255), 255);
                    hgt[ui] = hv;
                }
            }
            Write(Rev6MenuModels.TexDir + "/tx_menuWall_BC.png", w, h, col);
            Write(Rev6MenuModels.TexDir + "/tx_menuWall_N.png", w, h, NormalFromHeight(hgt, w, h, 3.4f));
            return $"duvar {w}×{h}";
        }

        /// <summary>Dışbükey olmayan "nem" çokgeni: her sütunda üst sınırdan alta dikey şerit.</summary>
        static void FillStrips(Layer l, List<Vector2> pts, Color c)
        {
            float bottom = pts[0].y;
            for (int i = 1; i + 1 < pts.Count - 1; i++)
            {
                var a = pts[i];
                var b = pts[i + 1];
                l.Poly(new[] { new Vector2(a.x, a.y), new Vector2(b.x, b.y), new Vector2(b.x, bottom), new Vector2(a.x, bottom) }, (_, __) => c);
            }
        }

        /// <summary>Pas akıntısı (rmenu2 rust()): noktadan aşağı dört ince, solan iz.</summary>
        static void Rust(Layer l, float px, float py, float len, float wd, float a, int seed)
        {
            var r = new Rng(seed);
            for (int i = 0; i < 4; i++)
            {
                float ox = (r.Next() - 0.5f) * wd * 0.7f, L = len * (0.4f + r.Next() * 0.6f), ww = wd * (0.3f + r.Next() * 0.5f), dx = (r.Next() - 0.5f) * ww * 0.6f;
                float al = a * (0.5f + r.Next() * 0.5f);
                l.Poly(new[]
                {
                    new Vector2(px + ox - ww / 2, py), new Vector2(px + ox + ww / 2, py), new Vector2(px + ox + dx + ww * 0.2f, py + L), new Vector2(px + ox + dx - ww * 0.2f, py + L)
                }, (_, y) =>
                {
                    float t = Mathf.Clamp01((y - py) / Mathf.Max(1, L));
                    return t < 0.3f ? Color.Lerp(Rgba(96, 62, 40, al), Rgba(90, 62, 44, al * 0.6f), t / 0.3f) : Color.Lerp(Rgba(90, 62, 44, al * 0.6f), Rgba(84, 62, 48, 0), (t - 0.3f) / 0.7f);
                });
            }
        }

        static List<Vector2> RustPoints()
        {
            float CD = Clock - 0.212f;
            var list = new List<Vector2>
            {
                new(0.14f, RunY - 0.01f), new(0.19f, RunY - 0.01f), new(-0.275f, RunY - 0.01f), new(-0.225f, RunY - 0.01f), new(CD - 0.025f, 1.963f), new(CD + 0.025f, 1.963f)
            };
            foreach (float lx in new[] { LampL, LampR }) { list.Add(new(lx - 0.152f, RunY - 0.006f)); list.Add(new(lx + 0.152f, RunY - 0.006f)); }
            list.Add(new(-0.058f, RunY - 0.082f)); list.Add(new(0.058f, RunY - 0.082f));
            foreach (float cx in new[] { Cikis - 0.035f, Cikis + 0.045f })
            foreach (float yy in new[] { 2.02f, 2.38f, 2.74f })
            {
                list.Add(new(cx - 0.026f, yy - 0.006f)); list.Add(new(cx + 0.026f, yy - 0.006f));
            }
            foreach (float px in PlateXs) { list.Add(new(px - PlateW / 2 + 0.02f, PlateY - PlateH / 2)); list.Add(new(px + PlateW / 2 - 0.02f, PlateY - PlateH / 2)); }
            list.AddRange(new Vector2[]
            {
                new(RackL - 0.09f, 1.17f), new(RackL + 0.09f, 1.17f), new(RackR - 0.09f, 1.17f), new(RackR + 0.09f, 1.17f), new(Clock - 0.2f, 1.137f), new(Clock + 0.21f, 1.137f),
                new(Ayar - 0.22f, 1.118f), new(Ayar + 0.12f, 1.118f), new(Cikis - 0.16f, 1.238f), new(Cikis + 0.1f, 1.238f)
            });
            return list;
        }

        static Color32[] NormalFromHeight(float[] hgt, int w, int h, float strength)
        {
            var o = new Color32[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float L = hgt[j * w + Mathf.Max(i - 1, 0)], R = hgt[j * w + Mathf.Min(i + 1, w - 1)];
                // Unity satırları alttan: j+1 yukarı
                float U = hgt[Mathf.Min(j + 1, h - 1) * w + i], D = hgt[Mathf.Max(j - 1, 0) * w + i];
                var n = new Vector3((L - R) * strength, (D - U) * strength, 1).normalized;
                o[j * w + i] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            return o;
        }

        static void Write(string path, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        // ------------------------------------------------------------------ levha yüzü (rmenu2 plateSet() + rtex paintedPanel())

        static string BakePlate()
        {
            const int w = 1028, h = 288;
            var n1 = new Noise(71); var n2 = new Noise(78); var n3 = new Noise(84);
            Color baseC = Rev6MenuModels.Hex("#E2D8BD"), chipC = Rev6MenuModels.Hex("#3B3934");
            var l = new Layer(w, h);
            float S = Mathf.Max(w, h), ew = 0.012f * S;
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int k = j * w + i;
                float u = i / S, v = j / S;
                float mott = n1.Fbm(u * 6, v * 6, 4), fine = n2.At(u * 220, v * 220);
                float eDist = Mathf.Min(Mathf.Min(i, j), Mathf.Min(w - 1 - i, h - 1 - j));
                float shade = 0.94f + 0.10f * (mott - 0.5f) + 0.03f * (fine - 0.5f);
                float chipN = n3.Fbm(u * 40, v * 40, 4), edgeF = 1 - Sstep(0, ew * 2.4f, eDist);
                float chip = 0.3f * Sstep(0.52f - 0.3f * edgeF, 0.6f - 0.3f * edgeF, chipN) * (edgeF > 0.02f ? 1 : 0.15f * Sstep(0.7f, 0.8f, chipN));
                float gr = 0.45f * Sstep(0.55f, 1, j / (float)h) * 0.18f * n1.Fbm(u * 12, v * 3, 3) + 0.45f * 0.06f * Sstep(0.62f, 0.8f, n2.Fbm(u * 5, v * 18, 3));
                var c = baseC * shade * (1 - gr);
                if (chip > 0) c = Color.Lerp(c, chipC, chip);
                l.R[k] = c.r; l.G[k] = c.g; l.B[k] = c.b; l.A[k] = 1;
            }
            {
                // Çizikler
                var r = new Rng(170);
                for (int i = 0; i < 8; i++)
                {
                    float x0 = r.Next() * w, y0 = r.Next() * h, an = (r.Next() - 0.5f) * 1.2f + (r.Next() < 0.5f ? 0 : Mathf.PI / 2), L = (0.02f + r.Next() * 0.08f) * S;
                    l.Stroke(new Vector2(x0, y0), new Vector2(x0 + Mathf.Cos(an) * L, y0 + Mathf.Sin(an) * L), 0.6f + r.Next() * 0.9f, Rgba(210, 210, 200, 0.10f + r.Next() * 0.18f));
                }
            }
            // Çerçeve (iç 22 px, 4 px)
            var ink = Rgba(50, 46, 38, 0.85f);
            l.Rect(20, 20, w - 40, 4, (_, __) => ink);
            l.Rect(20, h - 24, w - 40, 4, (_, __) => ink);
            l.Rect(20, 20, 4, h - 40, (_, __) => ink);
            l.Rect(w - 24, 20, 4, h - 40, (_, __) => ink);
            // Vida delikleri: pas halesi ve koyu delik; iki vidadan pas akıntısı
            foreach (var (sx, sy) in new[] { (40f, 40f), (w - 40f, 40f), (40f, h - 40f), (w - 40f, h - 40f) })
            {
                float cx = sx, cy = sy + 5;
                l.Ellipse(cx, cy, 30, 30, (x, y) => Rgba(120, 64, 30, 0.26f * Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / 30)));
                l.Ellipse(sx, sy, 15, 15, (_, __) => Rgba(20, 18, 15, 0.6f));
            }
            var rustL = new Layer(w, h);
            Rust(rustL, 40, 52, 60, 9, 0.24f, 71);
            Rust(rustL, w - 40, 52, 50, 8, 0.2f, 76);
            rustL.Blur(1);
            rustL.Onto(l);
            {
                float cx = w * 0.5f, cy = h * 0.95f, rx = w * 0.45f, ry = 34;
                l.Ellipse(cx, cy, rx, ry, (x, y) =>
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry;
                    return Rgba(28, 24, 20, 0.1f * Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy)));
                });
            }
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int k = j * w + i;
                px[(h - 1 - j) * w + i] = new Color32((byte)(Mathf.Clamp01(l.R[k]) * 255), (byte)(Mathf.Clamp01(l.G[k]) * 255), (byte)(Mathf.Clamp01(l.B[k]) * 255), 255);
            }
            Write(Rev6MenuModels.TexDir + "/tx_menuPlate_BC.png", w, h, px);
            return $"levha {w}×{h}";
        }
    }
}
