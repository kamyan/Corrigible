using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G4a · şart işareti dokusu (PROMPT_rev6_ek5.md §7.3; Ek5-S36 (a)): tasarımın tuval üreticisinin
    /// (<c>Docs/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5/kaynak/three/b8/aboard8.js</c> <c>ruleTex</c> / <c>rulePat</c> / <c>ruleIcon</c>)
    /// CPU taşıması. Her oda ve boyut için aynı çizimi üretir: w × d kare, karede <see cref="RaidRuleStyle.MarkTextureStyle.PxPerUnit"/>
    /// (256) px. Tuvalin sırası aynen: dolgu, tarama, desen, çerçeve, iç çerçeve, simgenin yuvarlağı, simge; yürüyen yolda oklar ve
    /// şeritler. Her çizim tuvaldeki gibi ayrı bir işlemdir (kaplaması, renk × alfa, önceki üstüne "source-over"); bileştirme sRGB
    /// değerlerinde yapılır (tuval öyle karıştırır), düzlemin opaklığına üs uygulanmaz (rules.marks._).
    /// <para>Kenar yumuşatma: her işlemin kaplaması piksel başına <see cref="RaidRuleStyle.MarkTextureStyle.Supersample"/> ×
    /// Supersample alt örnekten (4 × 4); tamamen içteki ya da dıştaki piksel örneklenmez. Aynı işlemin parçaları birleşimdir (tuvalin
    /// tek yolu gibi), ayrı işlemler üst üste karışır. Harf simgesi TMP'nin SDF atlasından (Plex Mono 700, <see cref="RaidRuleMarks.letters"/>)
    /// alt örnek başına eşikle.</para>
    /// <para>Ölçüler <c>rules.marks.texture</c> ve hâl düğümlerinden (<see cref="RaidRuleStyle.FillAt"/>, <see cref="RaidRuleStyle.LineAt"/>,
    /// <see cref="RaidRuleStyle.ChevronAt"/>, <see cref="RaidRuleStyle.StateStyle"/>); simgelerin biçimi (kanca, alev, varil, girdap, kar,
    /// durmaz, damla, darbe, bulut) tasarımın çizimidir ve burada durur (Ek5-V325).</para>
    /// <para>Çıktı: düz (önçarpımsız) RGBA32, sRGB; tamamen saydam pikselin rengi 0 (tuvalin PNG'si gibi). Satır 0 dokunun ALTI
    /// (Unity): tuvalin üst satırı dokunun en üst satırıdır, UV (0, 0) tuvalin sol alt köşesi. Önbellek: <see cref="Key"/> (hâl, desen,
    /// simge, w, d, şerit, yön, simgenin yuvarlağı); domain reload'dan önce boşalır.</para>
    /// </summary>
    public static class RaidRuleMarkTexture
    {
        /// <summary>
        /// Bir işaretin tarifi (tasarımın <c>ruleTex(o)</c> nesnesi): hâl (<c>k</c>), kare sayısı (<c>w</c>, <c>d</c>; z yönündeki işarette
        /// tuval döndürülmüş boyla çizilir, düzlem döner), desen (<c>pat</c>: wave2, lines3, dots), simge (<c>icon</c>: hook, flame, barrel,
        /// swirl, snow, nostop, drop, strike, cloud ya da 1–2 harf), akış yönü (<c>dir</c>; yalnız yürüyen yolda) ve simgenin beyaz
        /// yuvarlağı (<c>iconA: 0</c> ise yok; A11'in çapa robotu).
        /// </summary>
        public struct Spec
        {
            public string State, Pattern, Icon;
            public int W, D, Dir;
            public bool IconDisc;

            public Spec(string state, int w = 1, int d = 1, string pattern = null, string icon = null, int dir = 1, bool iconDisc = true)
            {
                State = state; W = w; D = d; Pattern = pattern; Icon = icon; Dir = dir; IconDisc = iconDisc;
            }

            public override string ToString() =>
                State + " " + W + "×" + D + (string.IsNullOrEmpty(Pattern) ? "" : " " + Pattern) + (string.IsNullOrEmpty(Icon) ? "" : " " + Icon + (IconDisc ? "" : " (yuvarlaksız)")) + " yön " + Dir;
        }

        /// <summary>
        /// Önbellek anahtarı: hâl, desen, simge, w, d, şerit (ailenin adı ve üç rengi), yön ve simgenin yuvarlağı. Çizime etkisi olmayan
        /// alanlar normalleşir: yön yalnız yürüyen yolda, desen ve simge yalnız kare işaretinde, yuvarlak yalnız simgede, harf fontu yalnız harf
        /// simgesinde anahtara girer. Ölçü nesnesi (<see cref="RaidRuleStyle.MarkTexture"/>) başvurusuyla karşılaştırılır: tema yeniden
        /// okununca eski dokular yeniden kullanılmaz.
        /// </summary>
        public readonly struct Key : IEquatable<Key>
        {
            public readonly string State, Pattern, Icon, Lane;
            public readonly int W, D, Dir, LetterFont;
            public readonly bool IconDisc;
            readonly RaidRuleStyle.MarkTextureStyle metrics;

            public Key(string state, string pattern, string icon, int w, int d, string lane, int dir, bool iconDisc, int letterFont, RaidRuleStyle.MarkTextureStyle metrics)
            {
                State = state; Pattern = pattern; Icon = icon; W = w; D = d; Lane = lane; Dir = dir; IconDisc = iconDisc; LetterFont = letterFont; this.metrics = metrics;
            }

            public bool Equals(Key o) => State == o.State && Pattern == o.Pattern && Icon == o.Icon && Lane == o.Lane && W == o.W && D == o.D && Dir == o.Dir
                                         && IconDisc == o.IconDisc && LetterFont == o.LetterFont && ReferenceEquals(metrics, o.metrics);

            public override bool Equals(object obj) => obj is Key k && Equals(k);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = State?.GetHashCode() ?? 0;
                    h = h * 31 + (Pattern?.GetHashCode() ?? 0);
                    h = h * 31 + (Icon?.GetHashCode() ?? 0);
                    h = h * 31 + (Lane?.GetHashCode() ?? 0);
                    h = h * 31 + W; h = h * 31 + D; h = h * 31 + Dir; h = h * 31 + (IconDisc ? 1 : 0); h = h * 31 + LetterFont;
                    return h;
                }
            }

            public override string ToString() => State + "_" + W + "x" + D + "_" + (Pattern ?? "-") + "_" + (Icon ?? "-") + (IconDisc ? "" : "0") + "_" + Lane + "_" + Dir;
        }

        static readonly Dictionary<Key, Texture2D> Cache = new Dictionary<Key, Texture2D>();
        /// <summary>Önbellekten verilen (isabet) ve yeni üretilen doku sayısı (<see cref="Clear"/>'a dek).</summary>
        public static int Hits { get; private set; }
        public static int Misses { get; private set; }
        /// <summary>Önbellekteki doku sayısı.</summary>
        public static int Count => Cache.Count;

        /// <summary>Önbelleği boşaltır, dokuları yok eder, sayaçları sıfırlar; çizim tamponlarını ve harf atlasının kopyasını bırakır.</summary>
        public static void Clear()
        {
            foreach (var t in Cache.Values)
                if (t != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                    else UnityEngine.Object.DestroyImmediate(t);
                }
            Cache.Clear();
            Hits = Misses = 0;
            Painter.Release();
            Atlases.Clear();
        }

#if UNITY_EDITOR
        /// <summary>DontSave dokular domain reload'da sahipsiz kalmasın (G3a'nın ağ önbelleği notu).</summary>
        [UnityEditor.InitializeOnLoadMethod]
        static void HookReload() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Clear;
#endif

        static bool IsBelt(RaidRuleStyle style, string state) => style.State(state).Chevron != null;

        /// <summary>Tarifin anahtarı (bkz. <see cref="Key"/>); stil ya da ölçüler yoksa ya da hâl yoksa (null) <c>default</c>.</summary>
        public static Key KeyOf(RaidRuleStyle style, Spec spec, TMP_FontAsset letters = null)
        {
            if (style?.MarkTexture == null || string.IsNullOrEmpty(spec.State)) return default;
            bool belt = IsBelt(style, spec.State);
            string pattern = belt || string.IsNullOrEmpty(spec.Pattern) ? null : spec.Pattern;
            string icon = belt || string.IsNullOrEmpty(spec.Icon) ? null : spec.Icon;
            bool letter = icon != null && !IsShape(icon);
            string lane = style.Family + ":" + ColorUtility.ToHtmlStringRGBA(style.Ink) + ColorUtility.ToHtmlStringRGBA(style.Mark) + ColorUtility.ToHtmlStringRGBA(style.Fill);
            return new Key(spec.State, pattern, icon, Math.Max(1, spec.W), Math.Max(1, spec.D), lane, belt ? (spec.Dir < 0 ? -1 : 1) : 0,
                icon == null || spec.IconDisc, letter && letters != null ? letters.GetInstanceID() : 0, style.MarkTexture);
        }

        /// <summary>
        /// Tarifin dokusu (önbellekten ya da yeni üretilir). Stil, ölçüler ya da hâl yoksa null (tahta vektör çizime düşer). Doku sRGB,
        /// mip'li, kenarda kenetli, DontSave; okunamaz (CPU kopyası bırakılır). Pikseller için <see cref="Render"/>.
        /// </summary>
        public static Texture2D Get(RaidRuleStyle style, Spec spec, TMP_FontAsset letters = null)
        {
            var key = KeyOf(style, spec, letters);
            if (key.State == null) return null;
            if (Cache.TryGetValue(key, out var tex) && tex != null) { Hits++; return tex; }
            var px = Render(style, spec, letters, out int w, out int h);
            if (px == null) return null;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                name = "sart_" + key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            Cache[key] = tex;
            Misses++;
            return tex;
        }

        // ------------------------------------------------------------------ çizim

        /// <summary>
        /// Tarifin pikselleri (Unity satır sırası: satır 0 altta), <paramref name="width"/> × <paramref name="height"/>. Stil, ölçüler ya da
        /// hâl yoksa null. <paramref name="letters"/> yoksa harf simgesi çizilmez (yuvarlağı çizilir).
        /// </summary>
        public static Color32[] Render(RaidRuleStyle style, Spec spec, TMP_FontAsset letters, out int width, out int height)
        {
            width = height = 0;
            var m = style?.MarkTexture;
            if (m == null || string.IsNullOrEmpty(spec.State) || m.PxPerUnit <= 0) return null;
            int S = m.PxPerUnit, w = Math.Max(1, spec.W), d = Math.Max(1, spec.D);
            width = S * w; height = S * d;
            var p = new Painter(width, height, m.Supersample);
            var st = style.State(spec.State);
            if (st.Chevron != null) Belt(p, style, st, spec, S, w);
            else Tile(p, style, st, spec, S, letters);
            return p.Pixels();
        }

        /// <summary>Yürüyen yol (ruleTex belt / beltStop): karede iki köşeli ok (dolgu ve ink konturu), iki yanda işaret renginde şerit.</summary>
        static void Belt(Painter p, RaidRuleStyle style, RaidRuleStyle.StateStyle st, Spec spec, int S, int w)
        {
            var c = st.Chevron;
            var fill = style.ChevronAt(spec.State);
            float W2 = p.W, H2 = p.H;
            int dir = spec.Dir < 0 ? -1 : 1;
            float hw = c.HalfWidth * S, hh = c.HalfHeight * S, th = c.Thickness * S;
            var local = new[] { new Vector2(-hw, -hh), new Vector2(hw, 0), new Vector2(-hw, hh), new Vector2(-hw - th, hh), new Vector2(hw - th, 0), new Vector2(-hw - th, -hh) };
            for (int i = 0; i < w; i++)
                foreach (var f in c.At)
                {
                    float cx = (i + (dir > 0 ? f : 1 - f)) * S, cy = H2 / 2;
                    var poly = new Vector2[local.Length];
                    for (int k = 0; k < local.Length; k++) poly[k] = new Vector2(cx + dir * local[k].x, cy + local[k].y);
                    p.Polygon(new List<Vector2[]> { poly });
                    p.Composite(fill, fill.a);
                    if (c.Outline > 0)
                    {
                        p.Polyline(poly, c.Outline * S / 2, true);
                        p.Composite(style.Ink, fill.a);
                    }
                }
            if (st.Stripe is { } s)
            {
                float inset = s.Inset * S, end = s.End * S, sh = s.Height * S;
                foreach (var yy in new[] { inset, H2 - inset - sh })
                {
                    p.Rect(end, yy, W2 - end, yy + sh);
                    p.Composite(style.Mark, s.Alpha);
                }
            }
        }

        /// <summary>Kare işareti (ruleTex): dolgu, tarama, desen, çerçeve, iç çerçeve, simge.</summary>
        static void Tile(Painter p, RaidRuleStyle style, RaidRuleStyle.StateStyle st, Spec spec, int S, TMP_FontAsset letters)
        {
            var m = style.MarkTexture;
            float W2 = p.W, H2 = p.H;
            string k = spec.State;

            // dolgu
            if (st.Fill > 0) { p.Rect(0, 0, W2, H2); p.Composite(style.Fill, st.Fill); }

            // tarama: olayda çapraz (iki yön), kalıcıda tek yön; kırpma clipPx içeride
            bool cross = st.Hatch == "cross";
            if ((cross || st.HatchAlpha > 0) && m.HatchWidthPx.TryGetValue(k, out var hatchW) && m.HatchSpacingPx > 0)
            {
                float a = m.HatchAlpha.TryGetValue(k, out var ha) ? ha : st.HatchAlpha;
                float clip = m.HatchClipPx;
                p.Hatch(clip, clip, W2 - clip, H2 - clip, m.HatchSpacingPx, hatchW / 2, false, H2);
                p.Composite(style.Ink, a);
                if (cross)
                {
                    p.Hatch(clip, clip, W2 - clip, H2 - clip, m.HatchSpacingPx, hatchW / 2, true, H2);
                    p.Composite(style.Ink, a);
                }
            }

            // desen (rulePat)
            if (!string.IsNullOrEmpty(spec.Pattern)) Pattern(p, style, spec.Pattern, k == "next" ? m.PatternNextAlpha : m.PatternAlpha, S);

            // çerçeve: hâlin rengiyle (önizlemede işaret rengi), kesik hâlde tam px'e yuvarlanmış kesik
            if (st.Frame != "none")
            {
                float lw = m.LineWidth(k), ins = m.InsetPx;
                float on = 0, off = 0;
                if (st.Frame == "dash") { on = Mathf.Round(st.DashOn * S); off = Mathf.Round(st.DashOff * S); }
                p.FrameRect(ins, ins, W2 - ins, H2 - ins, lw / 2, on, off);
                p.Composite(style.LineAt(k), 1);
                if (st.Frame == "double" && m.InnerWidthPx > 0)
                {
                    float ii = ins + m.InnerInsetPx;
                    p.FrameRect(ii, ii, W2 - ii, H2 - ii, m.InnerWidthPx / 2, 0, 0);
                    p.Composite(style.LineAt(k), 1);
                }
            }

            // simge: önce beyaz yuvarlak (iconA: 0 ise yok), sonra mürekkeple simge
            if (!string.IsNullOrEmpty(spec.Icon))
            {
                float cx = W2 / 2, cy = H2 / 2, s = m.IconSizeOfTile * S;
                if (spec.IconDisc && m.DiscRadiusOfTile > 0)
                {
                    p.Disc(cx, cy, m.DiscRadiusOfTile * S);
                    p.Composite(m.DiscColor, m.DiscColor.a * m.DiscOpacity);
                }
                Icon(p, style, m, spec.Icon, cx, cy, s, letters);
            }
        }

        /// <summary>rulePat: wave2 (SU), lines3 (SOĞUK), dots (BULUT); mürekkeple, gelecek hâlde soluk.</summary>
        static void Pattern(Painter p, RaidRuleStyle style, string pat, float alpha, int S)
        {
            var m = style.MarkTexture;
            float W = p.W, H = p.H, mg = S * m.PatternMarginOfTile, hw = S * m.PatternLineOfTile / 2;
            int rows = Mathf.RoundToInt(H / S);
            if (pat == "wave2")
            {
                int n = Mathf.RoundToInt((W - 2 * mg) / m.WaveStepPx);
                for (int j = 0; j < rows; j++)
                    foreach (var fy in m.WaveRows)
                    {
                        var pts = new Vector2[n + 1];
                        for (int i = 0; i <= n; i++)
                        {
                            float px = mg + i * m.WaveStepPx;
                            float py = (j + fy) * S + Mathf.Sin((px - mg) / S * Mathf.PI * 2 * m.WaveCyclesPerTile) * S * m.WaveAmplitudeOfTile;
                            pts[i] = new Vector2(px, py);
                        }
                        p.Polyline(pts, hw, false);
                        p.Composite(style.Ink, alpha);
                    }
            }
            else if (pat == "lines3")
            {
                for (int j = 0; j < rows; j++)
                    foreach (var fy in m.LineRows)
                    {
                        p.Capsule(mg, (j + fy) * S, W - mg, (j + fy) * S, hw);
                        p.Composite(style.Ink, alpha);
                    }
            }
            else if (pat == "dots")
            {
                float sp = S * m.DotSpacingOfTile, r = S * m.DotRadiusOfTile;
                if (sp <= 0) return;
                for (float yy = mg + sp / 2; yy < H - mg; yy += sp)
                    for (float xx = mg + sp / 2; xx < W - mg; xx += sp)
                    {
                        p.Disc(xx, yy, r);
                        p.Composite(style.Ink, alpha);
                    }
            }
        }

        static readonly string[] Shapes = { "hook", "flame", "barrel", "swirl", "snow", "nostop", "drop", "strike", "cloud" };

        /// <summary>Simge adı çizim mi (harf değil).</summary>
        public static bool IsShape(string icon) => Array.IndexOf(Shapes, icon) >= 0;

        /// <summary>ruleIcon: s simgenin boyu, çizgi s × strokeOfIcon, yuvarlak uç ve köşe; 1–2 harf Plex Mono 700'le.</summary>
        static void Icon(Painter p, RaidRuleStyle style, RaidRuleStyle.MarkTextureStyle m, string kind, float cx, float cy, float s, TMP_FontAsset letters)
        {
            var ink = style.Ink;
            float hw = s * m.IconStrokeOfIcon / 2;
            const float PI = Mathf.PI;
            switch (kind)
            {
                case "hook":
                {
                    var path = new PathBuilder();
                    path.MoveTo(cx, cy - s * 0.5f); path.LineTo(cx, cy + s * 0.05f); path.Arc(cx - s * 0.18f, cy + s * 0.05f, s * 0.18f, 0, PI);
                    StrokePath(p, path, hw); p.Composite(ink, 1);
                    p.Rect(cx - s * 0.2f, cy - s * 0.58f, cx + s * 0.2f, cy - s * 0.46f); p.Composite(ink, 1);
                    break;
                }
                case "flame":
                {
                    var path = new PathBuilder();
                    path.MoveTo(cx, cy - s * 0.55f);
                    path.BezierTo(cx + s * 0.45f, cy - s * 0.1f, cx + s * 0.35f, cy + s * 0.45f, cx, cy + s * 0.45f);
                    path.BezierTo(cx - s * 0.35f, cy + s * 0.45f, cx - s * 0.45f, cy - s * 0.05f, cx - s * 0.1f, cy - s * 0.2f);
                    path.BezierTo(cx - s * 0.05f, cy, cx + s * 0.05f, cy - s * 0.3f, cx, cy - s * 0.55f);
                    p.Polygon(path.Contours); p.Composite(ink, 1);
                    break;
                }
                case "barrel":
                {
                    // strokeRect (yuvarlak köşe: lineJoin round) ve iki çember çizgisi ayrı işlemler
                    float x0 = cx - s * 0.28f, y0 = cy - s * 0.42f, x1 = x0 + s * 0.56f, y1 = y0 + s * 0.84f;
                    p.Polyline(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }, hw, true); p.Composite(ink, 1);
                    p.Capsule(x0, cy - s * 0.14f, x1, cy - s * 0.14f, hw);
                    p.Capsule(x0, cy + s * 0.14f, x1, cy + s * 0.14f, hw);
                    p.Composite(ink, 1);
                    break;
                }
                case "swirl":
                {
                    var pts = new Vector2[61];
                    for (int i = 0; i <= 60; i++)
                    {
                        float t = i / 60f, a = t * PI * 3.2f, r = s * 0.06f + t * s * 0.42f;
                        pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
                    }
                    p.Polyline(pts, hw, false); p.Composite(ink, 1);
                    break;
                }
                case "snow":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * PI / 3, ex = Mathf.Cos(a) * s * 0.45f, ey = Mathf.Sin(a) * s * 0.45f;
                        p.Capsule(cx - ex, cy - ey, cx + ex, cy + ey, hw); p.Composite(ink, 1);
                    }
                    break;
                case "nostop":
                    p.Ring(cx, cy, s * 0.38f, hw); p.Composite(ink, 1);
                    p.Capsule(cx - s * 0.27f, cy - s * 0.27f, cx + s * 0.27f, cy + s * 0.27f, hw); p.Composite(ink, 1);
                    break;
                case "drop":
                {
                    var path = new PathBuilder();
                    path.MoveTo(cx, cy - s * 0.48f);
                    path.BezierTo(cx + s * 0.3f, cy - s * 0.1f, cx + s * 0.34f, cy + s * 0.1f, cx + s * 0.34f, cy + s * 0.18f);
                    path.Arc(cx, cy + s * 0.18f, s * 0.34f, 0, PI);
                    path.BezierTo(cx - s * 0.34f, cy + s * 0.1f, cx - s * 0.3f, cy - s * 0.1f, cx, cy - s * 0.48f);
                    p.Polygon(path.Contours); p.Composite(ink, 1);
                    break;
                }
                case "strike":
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * PI / 4, r0 = s * (i % 2 == 1 ? 0.16f : 0.1f), r1 = s * (i % 2 == 1 ? 0.34f : 0.48f);
                        p.Capsule(cx + Mathf.Cos(a) * r0, cy + Mathf.Sin(a) * r0, cx + Mathf.Cos(a) * r1, cy + Mathf.Sin(a) * r1, hw); p.Composite(ink, 1);
                    }
                    p.Disc(cx, cy, s * 0.08f); p.Composite(ink, 1);
                    break;
                case "cloud":
                {
                    // üç yay tek yolda (tuval yayları çizgiyle bağlar, yol kapanır; dolgu sıfır olmayan kuralla)
                    var path = new PathBuilder();
                    path.Arc(cx - s * 0.2f, cy + s * 0.06f, s * 0.17f, 0, 7);
                    path.Arc(cx + s * 0.02f, cy - s * 0.1f, s * 0.22f, 0, 7);
                    path.Arc(cx + s * 0.24f, cy + s * 0.07f, s * 0.16f, 0, 7);
                    p.Polygon(path.Contours); p.Composite(ink, 1);
                    p.Rect(cx - s * 0.2f, cy + s * 0.06f, cx + s * 0.24f, cy + s * 0.23f); p.Composite(ink, 1);
                    break;
                }
                default:
                    if (kind.Length <= 2 && letters != null && p.Text(letters, kind, cx, cy + s * m.LetterDyOfIcon, s * m.LetterSizeOfIcon, m.LetterMiddleEm))
                        p.Composite(ink, 1);
                    break;
            }
        }

        /// <summary>Yolun her alt yolu ayrı çizgi (yuvarlak uç ve köşe), hepsi tek işlemde.</summary>
        static void StrokePath(Painter p, PathBuilder path, float hw)
        {
            foreach (var c in path.Contours) p.Polyline(c, hw, false);
        }

        // ------------------------------------------------------------------ yol (tuvalin moveTo / lineTo / bezierCurveTo / arc'ı)

        /// <summary>Tuvalin yol anlamıyla düzleştirilmiş yol: yay, açık yolda başlangıcına çizgiyle bağlanır; 2π ve üstü yay tam çember (başı ve sonu aynı nokta).</summary>
        sealed class PathBuilder
        {
            readonly List<Vector2[]> done = new List<Vector2[]>();
            List<Vector2> cur;

            /// <summary>Alt yollar (açık olan da; dolguda her biri kapanır).</summary>
            public List<Vector2[]> Contours { get { Flush(); return done; } }

            public void MoveTo(float x, float y) { Flush(); cur = new List<Vector2> { new Vector2(x, y) }; }

            public void LineTo(float x, float y)
            {
                if (cur == null) { MoveTo(x, y); return; }
                cur.Add(new Vector2(x, y));
            }

            public void BezierTo(float c1x, float c1y, float c2x, float c2y, float x, float y)
            {
                var p0 = cur[cur.Count - 1];
                var c1 = new Vector2(c1x, c1y); var c2 = new Vector2(c2x, c2y); var p3 = new Vector2(x, y);
                float len = (c1 - p0).magnitude + (c2 - c1).magnitude + (p3 - c2).magnitude;
                int n = Mathf.Clamp(Mathf.CeilToInt(len / 1.5f), 8, 256);
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n, u = 1 - t;
                    cur.Add(u * u * u * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * p3);
                }
            }

            /// <summary>Saat yönünde (ekranda; açı artarak) yay.</summary>
            public void Arc(float cx, float cy, float r, float a0, float a1)
            {
                float sweep = a1 - a0;
                if (sweep >= 2 * Mathf.PI) sweep = 2 * Mathf.PI;
                var start = new Vector2(cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r);
                if (cur == null) MoveTo(start.x, start.y); else LineTo(start.x, start.y);
                // sehim ≤ 0,02 px
                float step = 2 * Mathf.Acos(Mathf.Clamp(1 - 0.02f / Mathf.Max(r, 0.05f), -1, 1));
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(sweep) / Mathf.Max(step, 1e-3f)), 8, 1024);
                for (int i = 1; i <= n; i++)
                {
                    float a = a0 + sweep * i / n;
                    cur.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
                }
            }

            void Flush()
            {
                if (cur != null && cur.Count > 1) done.Add(cur.ToArray());
                cur = null;
            }
        }

        // ------------------------------------------------------------------ boyacı

        /// <summary>
        /// Tuval: önçarpımlı sRGB RGBA, kanal başına bayt (tuval gibi 8 bit; y aşağı). Her şekil işlemin alt örnek maskesine yazar
        /// (birleşim); <see cref="Composite"/> kaplamayı (maskedeki örnek payı) renk × alfa ile önceki üstüne karıştırır ve maskeyi boşaltır.
        /// Tamponlar iş parçacığı başına bir kez ayrılır ve büyür (her dokuda yeni 1,5 + 3 MB ayırmak sayfa hatasıyla kare süresini
        /// katlıyordu); <see cref="Release"/> bırakır.
        /// </summary>
        sealed class Painter
        {
            [ThreadStatic] static byte[] sBuf;
            [ThreadStatic] static ulong[] sMask;

            /// <summary>Bu iş parçacığının tamponlarını bırakır.</summary>
            public static void Release() { sBuf = null; sMask = null; }

            public readonly int W, H;
            readonly int n;
            readonly byte[] buf;
            readonly ulong[] mask;
            readonly ulong full;
            readonly float[] off;
            readonly float reach; // pikselin merkezinden köşesine (alt örneğe) en büyük uzaklık
            int bx0, by0, bx1, by1;

            public Painter(int w, int h, int supersample)
            {
                W = w; H = h; n = Mathf.Clamp(supersample, 1, 8);
                if (sBuf == null || sBuf.Length < w * h * 4) sBuf = new byte[w * h * 4];
                else Array.Clear(sBuf, 0, w * h * 4);
                if (sMask == null || sMask.Length < w * h) sMask = new ulong[w * h];
                else Array.Clear(sMask, 0, w * h);   // her işlem kendi maskesini boşaltır; yarıda kalan çizimden artık kalmasın
                buf = sBuf; mask = sMask;
                full = n * n == 64 ? ulong.MaxValue : (1UL << (n * n)) - 1;
                off = new float[n];
                for (int i = 0; i < n; i++) off[i] = (i + 0.5f) / n;
                reach = 0.7072f;
                ResetBox();
            }

            void ResetBox() { bx0 = W; by0 = H; bx1 = 0; by1 = 0; }

            /// <summary>Piksel aralığı [x0, x1) × [y0, y1) (kenetli); işlemin kutusuna eklenir.</summary>
            bool Box(float fx0, float fy0, float fx1, float fy1, out int x0, out int y0, out int x1, out int y1)
            {
                x0 = Math.Max(0, (int)Math.Floor(fx0)); y0 = Math.Max(0, (int)Math.Floor(fy0));
                x1 = Math.Min(W, (int)Math.Ceiling(fx1)); y1 = Math.Min(H, (int)Math.Ceiling(fy1));
                if (x0 >= x1 || y0 >= y1) return false;
                if (x0 < bx0) bx0 = x0; if (y0 < by0) by0 = y0; if (x1 > bx1) bx1 = x1; if (y1 > by1) by1 = y1;
                return true;
            }

            /// <summary>Eksene paralel dikdörtgen [x0, x1) × [y0, y1).</summary>
            public void Rect(float x0, float y0, float x1, float y1)
            {
                if (!Box(x0, y0, x1, y1, out int px0, out int py0, out int px1, out int py1)) return;
                // sütun maskesi bütün alt satırlara yayılmış, satır maskesi bütün alt sütunlara: örnek = ikisinin kesişimi
                var colRep = new ulong[px1 - px0];
                for (int px = px0; px < px1; px++)
                {
                    ulong cols = 0;
                    for (int j = 0; j < n; j++) { float sx = px + off[j]; if (sx >= x0 && sx < x1) cols |= 1UL << j; }
                    ulong rep = 0;
                    for (int k = 0; k < n; k++) rep |= cols << (k * n);
                    colRep[px - px0] = rep;
                }
                ulong rowAll = (1UL << n) - 1;
                for (int py = py0; py < py1; py++)
                {
                    ulong rows = 0;
                    for (int k = 0; k < n; k++) { float sy = py + off[k]; if (sy >= y0 && sy < y1) rows |= rowAll << (k * n); }
                    if (rows == 0) continue;
                    int row = py * W;
                    for (int px = px0; px < px1; px++) mask[row + px] |= colRep[px - px0] & rows;
                }
            }

            /// <summary>
            /// strokeRect: çerçeve çizgisi (yarı kalınlık <paramref name="hw"/>, sivri köşe), isteğe bağlı kesik (<paramref name="on"/> /
            /// <paramref name="off"/>, sol üstten saat yönünde; kesik köşeyi aşıyorsa köşe dolu; kapalı yolun son ve ilk kesiği birleşir).
            /// </summary>
            public void FrameRect(float x0, float y0, float x1, float y1, float hw, float on, float offLen)
            {
                float lt = x1 - x0, lr = y1 - y0, P = 2 * (lt + lr);
                // kenarlar: üst (→), sağ (↓), alt (←), sol (↑); s yol üzerindeki uzaklık
                float[] cs = { 0, lt, lt + lr, 2 * lt + lr, P };
                var spans = new List<(float a, float b)>();
                if (on <= 0 || offLen <= 0) spans.Add((-hw, P + hw)); // düz: her köşe birleşik
                else
                {
                    float period = on + offLen;
                    for (float a = 0; a < P; a += period) spans.Add((a, Math.Min(a + on, P)));
                    // kapalı yol: son kesik sonda bitiyor ve ilk kesik başta başlıyorsa birleşir (köşe dolu)
                    if (spans.Count > 1 && spans[spans.Count - 1].b >= P && spans[0].a <= 0)
                    {
                        var last = spans[spans.Count - 1];
                        spans.RemoveAt(spans.Count - 1);
                        spans.Add((last.a, P + spans[0].b));
                        spans.RemoveAt(0);
                    }
                }
                foreach (var (a, b) in spans)
                {
                    // aralığın kenarlarla kesişimi; yol çevresi tekrarlanır (birleşen kesik başı aşar)
                    for (int lap = 0; lap < 2; lap++)
                        for (int e = 0; e < 4; e++)
                        {
                            float e0 = cs[e] + lap * P, e1 = cs[e + 1] + lap * P;
                            float s0 = Math.Max(a, e0), s1 = Math.Min(b, e1);
                            if (s1 <= s0) continue;
                            // köşeyi içeriden geçiyorsa (aralık köşeden önce başlayıp sonra bitiyor) o uç hw kadar uzar: sivri köşe
                            float ext0 = a < e0 && s0 == e0 ? hw : 0, ext1 = b > e1 && s1 == e1 ? hw : 0;
                            float t0 = s0 - e0 - ext0, t1 = s1 - e0 + ext1;
                            switch (e)
                            {
                                case 0: Rect(x0 + t0, y0 - hw, x0 + t1, y0 + hw); break;
                                case 1: Rect(x1 - hw, y0 + t0, x1 + hw, y0 + t1); break;
                                case 2: Rect(x1 - t1, y1 - hw, x1 - t0, y1 + hw); break;
                                default: Rect(x0 - hw, y1 - t1, x0 + hw, y1 - t0); break;
                            }
                        }
                }
            }

            /// <summary>Yuvarlak uçlu çizgi parçası (yarı kalınlık hw).</summary>
            public void Capsule(float ax, float ay, float bx, float by, float hw)
            {
                if (!Box(Math.Min(ax, bx) - hw - 1, Math.Min(ay, by) - hw - 1, Math.Max(ax, bx) + hw + 1, Math.Max(ay, by) + hw + 1,
                        out int px0, out int py0, out int px1, out int py1)) return;
                var sd = new SegSdf { ax = ax, ay = ay, dx = bx - ax, dy = by - ay, hw = hw };
                sd.ll = sd.dx * sd.dx + sd.dy * sd.dy;
                Fill(px0, py0, px1, py1, ref sd);
            }

            /// <summary>Çoklu çizgi: her parça yuvarlak uçlu (yuvarlak köşe); kapalıysa son nokta ilkine bağlanır.</summary>
            public void Polyline(IList<Vector2> pts, float hw, bool closed)
            {
                int cnt = pts.Count;
                if (cnt == 1) { Capsule(pts[0].x, pts[0].y, pts[0].x, pts[0].y, hw); return; }
                for (int i = 0; i + 1 < cnt; i++) Capsule(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, hw);
                if (closed && cnt > 2) Capsule(pts[cnt - 1].x, pts[cnt - 1].y, pts[0].x, pts[0].y, hw);
            }

            /// <summary>Dolu daire.</summary>
            public void Disc(float cx, float cy, float r)
            {
                if (!Box(cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1, out int px0, out int py0, out int px1, out int py1)) return;
                var sd = new RingSdf { cx = cx, cy = cy, r = r, hw = -1 };
                Fill(px0, py0, px1, py1, ref sd);
            }

            /// <summary>Çember çizgisi (yarıçap r, yarı kalınlık hw).</summary>
            public void Ring(float cx, float cy, float r, float hw)
            {
                float R = r + hw;
                if (!Box(cx - R - 1, cy - R - 1, cx + R + 1, cy + R + 1, out int px0, out int py0, out int px1, out int py1)) return;
                var sd = new RingSdf { cx = cx, cy = cy, r = r, hw = hw };
                Fill(px0, py0, px1, py1, ref sd);
            }

            /// <summary>
            /// Tarama (kırpma [x0, x1) × [y0, y1) içinde): ters bölü çizgileri x − y + H ≡ 0, bölü çizgileri x + y ≡ 0 (mod aralık); yarı kalınlık hw.
            /// Tuvalin her çizgisi ayrı işlem; aynı yöndekiler üst üste binmediği için tek işlem aynı sonucu verir.
            /// </summary>
            public void Hatch(float x0, float y0, float x1, float y1, float spacing, float hw, bool slash, float H2)
            {
                if (!Box(x0, y0, x1, y1, out int px0, out int py0, out int px1, out int py1)) return;
                // örnek (j, k)'nin köşegen değeri pikselin değeri + (j ± k) / n: aynı (j ± k)'daki örnekler birlikte içte ya da dışta
                int nd = 2 * n - 1;
                var diag = new ulong[nd];
                var dv = new float[nd];
                for (int k = 0; k < n; k++)
                    for (int j = 0; j < n; j++)
                    {
                        int d = slash ? j + k : j - k + n - 1;
                        diag[d] |= 1UL << (k * n + j);
                        dv[d] = slash ? off[j] + off[k] : off[j] - off[k];
                    }
                float band = hw * Mathf.Sqrt(2);  // çizginin köşegen değerindeki yarı genişliği
                float edge = band + 2;           // bundan uzak pikselin bütün örnekleri aynı tarafta
                var colRep = new ulong[px1 - px0];
                for (int px = px0; px < px1; px++)
                {
                    ulong cols = 0;
                    for (int j = 0; j < n; j++) { float sx = px + off[j]; if (sx >= x0 && sx < x1) cols |= 1UL << j; }
                    ulong rep = 0;
                    for (int k = 0; k < n; k++) rep |= cols << (k * n);
                    colRep[px - px0] = rep;
                }
                for (int py = py0; py < py1; py++)
                {
                    // kırpma piksele oturur (tam sayı): satırın örnekleri kırpmanın içinde mi
                    ulong rowsIn = 0;
                    for (int k = 0; k < n; k++) { float sy = py + off[k]; if (sy >= y0 && sy < y1) rowsIn |= ((1UL << n) - 1) << (k * n); }
                    if (rowsIn == 0) continue;
                    for (int px = px0; px < px1; px++)
                    {
                        float v0 = slash ? px + py : px - py + H2;
                        float r = v0 - spacing * (float)Math.Floor(v0 / spacing);
                        float dist = Math.Min(r, spacing - r);
                        ulong bits;
                        if (dist > edge) continue;
                        if (dist + 2 < band) bits = full;
                        else
                        {
                            bits = 0;
                            for (int d = 0; d < nd; d++)
                            {
                                float v = r + dv[d];
                                float rr = v >= spacing ? v - spacing : v < 0 ? v + spacing : v;   // r ∈ [0, aralık), |dv| < 2
                                if (Math.Min(rr, spacing - rr) <= band) bits |= diag[d];
                            }
                        }
                        mask[py * W + px] |= bits & rowsIn & colRep[px - px0];
                    }
                }
            }

            interface ISdf { float D(float x, float y); }

            /// <summary>Yuvarlak uçlu parça: uzaklık − yarı kalınlık.</summary>
            struct SegSdf : ISdf
            {
                public float ax, ay, dx, dy, ll, hw;
                public float D(float x, float y)
                {
                    float t = ll > 0 ? ((x - ax) * dx + (y - ay) * dy) / ll : 0;
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    float qx = ax + t * dx - x, qy = ay + t * dy - y;
                    return (float)Math.Sqrt(qx * qx + qy * qy) - hw;
                }
            }

            /// <summary>Daire (hw &lt; 0) ya da çember çizgisi (yarı kalınlık hw).</summary>
            struct RingSdf : ISdf
            {
                public float cx, cy, r, hw;
                public float D(float x, float y)
                {
                    float d = (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
                    return hw < 0 ? d : Math.Abs(d) - hw;
                }
            }

            /// <summary>İşaretli uzaklıkla (içeride ≤ 0) maske: merkezin uzaklığı yarı köşegenden büyükse piksel tamamen içte ya da dışta.</summary>
            void Fill<T>(int px0, int py0, int px1, int py1, ref T sd) where T : struct, ISdf
            {
                for (int py = py0; py < py1; py++)
                    for (int px = px0; px < px1; px++)
                    {
                        int i = py * W + px;
                        ulong had = mask[i];
                        if (had == full) continue;   // aynı işlemin önceki parçası doldurmuş
                        float c = sd.D(px + 0.5f, py + 0.5f);
                        if (c > reach) continue;
                        if (c < -reach) { mask[i] = full; continue; }
                        ulong bits = 0;
                        for (int k = 0; k < n; k++)
                            for (int j = 0; j < n; j++)
                            {
                                ulong bit = 1UL << (k * n + j);
                                if ((had & bit) == 0 && sd.D(px + off[j], py + off[k]) <= 0) bits |= bit;
                            }
                        mask[i] = had | bits;
                    }
            }

            /// <summary>Çokgen dolgusu (sıfır olmayan kural; her alt yol kapanır): alt satır başına kesişimler.</summary>
            public void Polygon(List<Vector2[]> contours)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var c in contours)
                    foreach (var v in c) { minX = Math.Min(minX, v.x); minY = Math.Min(minY, v.y); maxX = Math.Max(maxX, v.x); maxY = Math.Max(maxY, v.y); }
                if (!Box(minX, minY, maxX, maxY, out int px0, out int py0, out int px1, out int py1)) return;
                var xs = new List<(float x, int w)>();
                for (int py = py0; py < py1; py++)
                    for (int k = 0; k < n; k++)
                    {
                        float sy = py + off[k];
                        xs.Clear();
                        foreach (var c in contours)
                            for (int i = 0, cnt = c.Length; i < cnt; i++)
                            {
                                var a = c[i]; var b = c[(i + 1) % cnt];
                                if (a.y == b.y) continue;
                                bool up = a.y < b.y;
                                float lo = up ? a.y : b.y, hi = up ? b.y : a.y;
                                if (sy < lo || sy >= hi) continue;
                                xs.Add((a.x + (sy - a.y) * (b.x - a.x) / (b.y - a.y), up ? 1 : -1));
                            }
                        if (xs.Count < 2) continue;
                        xs.Sort((p, q) => p.x.CompareTo(q.x));
                        int wind = 0;
                        for (int i = 0; i < xs.Count - 1; i++)
                        {
                            wind += xs[i].w;
                            if (wind == 0) continue;
                            float xa = xs[i].x, xb = xs[i + 1].x;
                            // alt sütun c (genel): örneğin x'i (c + 0,5) / n; [xa, xb) içindekiler
                            int c0 = Math.Max(px0 * n, (int)Math.Ceiling(xa * n - 0.5f));
                            int c1 = Math.Min(px1 * n - 1, (int)Math.Ceiling(xb * n - 0.5f) - 1);
                            for (int col = c0; col <= c1; col++)
                                mask[py * W + col / n] |= 1UL << (k * n + col % n);
                        }
                    }
            }

            /// <summary>
            /// fillText (textAlign center, textBaseline middle): metnin ilerleme genişliği x'te ortalanır, taban çizgisi y + middleEm × punto.
            /// Glif TMP'nin SDF atlasından (glifin dörtgeni ve UV'si TMP'deki gibi), alt örnek başına 0,5 eşiği. Atlası okunamazsa false.
            /// </summary>
            public bool Text(TMP_FontAsset font, string text, float x, float y, float size, float middleEm)
            {
                if (font == null || font.faceInfo.pointSize <= 0) return false;
                float k = size / font.faceInfo.pointSize, pad = font.atlasPadding;
                var glyphs = new List<UnityEngine.TextCore.Glyph>();
                float total = 0;
                foreach (char ch in text)
                {
                    if (!font.characterLookupTable.TryGetValue(ch, out var tc) || tc.glyph == null) continue;
                    glyphs.Add(tc.glyph);
                    total += tc.glyph.metrics.horizontalAdvance * k;
                }
                if (glyphs.Count == 0) return false;
                float pen = x - total / 2, baseline = y + middleEm * size;
                bool any = false;
                foreach (var g in glyphs)
                {
                    var atlas = Atlas(font, g.atlasIndex);
                    if (atlas == null) { pen += g.metrics.horizontalAdvance * k; continue; }
                    var r = g.glyphRect; var gm = g.metrics;
                    // dörtgen (tuval px, y aşağı) ve UV'si (atlas texel, y yukarı)
                    float qx0 = pen + (gm.horizontalBearingX - pad) * k, qx1 = qx0 + (gm.width + 2 * pad) * k;
                    float qy0 = baseline - (gm.horizontalBearingY + pad) * k, qy1 = baseline - (gm.horizontalBearingY - gm.height - pad) * k;
                    float u0 = r.x - pad, u1 = r.x + r.width + pad, v0 = r.y + r.height + pad, v1 = r.y - pad;
                    if (Box(qx0, qy0, qx1, qy1, out int px0, out int py0, out int px1, out int py1))
                    {
                        float Sdf(float sx, float sy)
                        {
                            float u = u0 + (sx - qx0) / (qx1 - qx0) * (u1 - u0), v = v0 + (sy - qy0) / (qy1 - qy0) * (v1 - v0);
                            return atlas.Sample(u - 0.5f, v - 0.5f);
                        }
                        for (int py = py0; py < py1; py++)
                            for (int px = px0; px < px1; px++)
                            {
                                ulong bits = 0;
                                for (int kk = 0; kk < n; kk++)
                                    for (int j = 0; j < n; j++)
                                        if (Sdf(px + off[j], py + off[kk]) >= 0.5f) bits |= 1UL << (kk * n + j);
                                mask[py * W + px] |= bits;
                            }
                        any = true;
                    }
                    pen += gm.horizontalAdvance * k;
                }
                return any;
            }

            /// <summary>
            /// İşlemi bitirir: kaplama × alfa ile önçarpımlı "source-over"; maske boşalır. <paramref name="alpha"/> boyanın son alfası
            /// (globalAlpha × rengin alfası; <paramref name="color"/>'ın alfası okunmaz). Tuval gibi 8 bit: boyanın alfası 1/255'e, rengi o
            /// alfayla önçarpılıp 1/255'e yuvarlanır, sonuç her işlemden sonra 1/255'e (düşük alfalı dolgunun rengi bundan kayar: kalıcı
            /// hâlin 0,26'lık dolgusu #C7A8F0 değil #C9A6F0 olarak saklanır).
            /// </summary>
            public void Composite(Color color, float alpha)
            {
                float a8 = Mathf.Round(Mathf.Clamp01(alpha) * 255);
                if (a8 <= 0) { ClearMask(); return; }
                float sa = a8 / 255;
                // 0–255 ölçeğinde önçarpımlı kaynak
                float sr = Mathf.Round(Mathf.Round(Mathf.Clamp01(color.r) * 255) * a8 / 255);
                float sg = Mathf.Round(Mathf.Round(Mathf.Clamp01(color.g) * 255) * a8 / 255);
                float sb = Mathf.Round(Mathf.Round(Mathf.Clamp01(color.b) * 255) * a8 / 255);
                int nn = n * n;
                var tr = new float[nn + 1]; var tg = new float[nn + 1]; var tb = new float[nn + 1]; var ta = new float[nn + 1]; var tk = new float[nn + 1];
                for (int c = 0; c <= nn; c++)
                {
                    float cov = c / (float)nn;
                    tr[c] = sr * cov + 0.5f; tg[c] = sg * cov + 0.5f; tb[c] = sb * cov + 0.5f; ta[c] = a8 * cov + 0.5f; tk[c] = 1 - sa * cov;
                }
                for (int py = by0; py < by1; py++)
                    for (int px = bx0; px < bx1; px++)
                    {
                        int i = py * W + px;
                        ulong bits = mask[i];
                        if (bits == 0) continue;
                        mask[i] = 0;
                        int c = bits == full ? nn : PopCount(bits);
                        int o = i * 4;
                        float keep = tk[c];
                        // önçarpımlı değer alfasını aşmaz, alfa 255'i: yuvarlama kenetsiz
                        buf[o] = (byte)(tr[c] + buf[o] * keep);
                        buf[o + 1] = (byte)(tg[c] + buf[o + 1] * keep);
                        buf[o + 2] = (byte)(tb[c] + buf[o + 2] * keep);
                        buf[o + 3] = (byte)(ta[c] + buf[o + 3] * keep);
                    }
                ResetBox();
            }

            void ClearMask()
            {
                for (int py = by0; py < by1; py++)
                    for (int px = bx0; px < bx1; px++) mask[py * W + px] = 0;
                ResetBox();
            }

            static int PopCount(ulong v)
            {
                v -= (v >> 1) & 0x5555555555555555UL;
                v = (v & 0x3333333333333333UL) + ((v >> 2) & 0x3333333333333333UL);
                v = (v + (v >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
                return (int)((v * 0x0101010101010101UL) >> 56);
            }

            /// <summary>Düz RGBA32 (önçarpımsız, tuvalin PNG'si gibi: c = yuvarla(c' × 255 / α); saydam piksel 0), Unity satır sırası (satır 0 altta).</summary>
            public Color32[] Pixels()
            {
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    int dst = (H - 1 - y) * W;
                    for (int x = 0; x < W; x++)
                    {
                        int o = (y * W + x) * 4;
                        int a8 = buf[o + 3];
                        if (a8 == 0) continue;   // saydam: 0, 0, 0, 0
                        int h = a8 / 2;
                        int r = (buf[o] * 255 + h) / a8, g = (buf[o + 1] * 255 + h) / a8, b = (buf[o + 2] * 255 + h) / a8;
                        px[dst + x] = new Color32((byte)(r > 255 ? 255 : r), (byte)(g > 255 ? 255 : g), (byte)(b > 255 ? 255 : b), (byte)a8);
                    }
                }
                return px;
            }

        }

        // ------------------------------------------------------------------ SDF atlası

        /// <summary>TMP atlasının alfa baytları (Alpha8, okunabilir); okunamazsa null. Statik atlas değişmez, dinamik atlas her çağrıda okunur.</summary>
        sealed class AtlasData
        {
            readonly byte[] data;
            readonly int w, h;

            AtlasData(byte[] data, int w, int h) { this.data = data; this.w = w; this.h = h; }

            public static AtlasData From(Texture2D tex)
            {
                if (tex == null || !tex.isReadable) return null;
                if (tex.format == TextureFormat.Alpha8) return new AtlasData(tex.GetPixelData<byte>(0).ToArray(), tex.width, tex.height);
                var px = tex.GetPixels32();
                var a = new byte[px.Length];
                for (int i = 0; i < px.Length; i++) a[i] = px[i].a;
                return new AtlasData(a, tex.width, tex.height);
            }

            /// <summary>İkili doğrusal örnek (texel merkezleri tam sayıda), 0–1; atlas dışı 0.</summary>
            public float Sample(float x, float y)
            {
                int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
                float fx = x - x0, fy = y - y0;
                float a = At(x0, y0), b = At(x0 + 1, y0), c = At(x0, y0 + 1), d = At(x0 + 1, y0 + 1);
                return ((a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy) / 255f;
            }

            float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : data[y * w + x];
        }

        static readonly Dictionary<(int, int), AtlasData> Atlases = new Dictionary<(int, int), AtlasData>();

        static AtlasData Atlas(TMP_FontAsset font, int index)
        {
            var textures = font.atlasTextures;
            if (textures == null || index < 0 || index >= textures.Length) return null;
            bool stat = font.atlasPopulationMode == AtlasPopulationMode.Static;
            var key = (font.GetInstanceID(), index);
            if (stat && Atlases.TryGetValue(key, out var cached)) return cached;
            var data = AtlasData.From(textures[index]);
            if (stat) Atlases[key] = data;
            return data;
        }
    }
}
