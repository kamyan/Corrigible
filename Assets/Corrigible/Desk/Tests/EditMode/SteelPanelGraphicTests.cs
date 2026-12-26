using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;
using Strip = Corrigible.Desk.SteelPanelGraphic.StripKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskın HUD'unun şekilleri (SonSalter_BaskinYenileme PROMPT §5): düz koyu panel (<see cref="SteelPanelGraphic"/>), düz kutular
    /// (<see cref="SteelPlateGraphic"/>), kendi biçimi olan parçalar (<see cref="SteelPartGraphic"/>) ve saydamlaşan şerit (<see cref="SoftBandGraphic"/>).
    /// Beklenen sayılar <c>veri/hud_olculer.json</c>'dan elle yazılıdır. Sahnesiz; çizim testleri pikselleri tasarımın tuval kuralıyla (sRGB karışımı)
    /// karşılaştırır.
    /// </summary>
    public class SteelPanelGraphicTests
    {
        const string Panel = "hud.ek5.panel.";
        const int W = 200, H = 120;

        /// <summary>Bir şeklin köşe verisi (dört köşe bir şekil; düzen SteelPanel.shader'ın başında).</summary>
        struct Shape
        {
            public Vector2 Center, Half, Reach;
            /// <summary>Çizilen dörtgen; şeklin kendisi (gidecek karenin şeritleri) bundan taşabilir.</summary>
            public Rect Area;
            public float Radius, EdgeOrSigma, Inset, Kind, LinearK, Alpha, Turn;
            public string A, B, C, Gleam, Tint;
            public Vector3 GleamAt;
            public override string ToString() => $"{Center} {Half} {Reach} {Area} {Radius} {EdgeOrSigma} {Inset} {Kind} {LinearK} {Alpha} {Turn:F2} {A} {B} {C} {Gleam} {Tint} {GleamAt:F3}";
        }

        static void WithPanel(Action<SteelPanelGraphic, Canvas> body)
        {
            var canvas = new GameObject("Panel tuvali", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                var p = New(canvas.transform);
                body(p, canvas);
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        static SteelPanelGraphic New(Transform parent) => New<SteelPanelGraphic>(parent, W, H);

        static T New<T>(Transform parent, float w, float h) where T : MaskableGraphic
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<T>();
            p.rectTransform.sizeDelta = new Vector2(w, h);
            return p;
        }

        static SteelPartGraphic New(Transform parent, Part kind, float w, float h) { var p = New<SteelPartGraphic>(parent, w, h); p.Kind = kind; return p; }

        static string Hex(float packed) { int v = (int)packed; Assert.AreEqual(v, packed, "renk 24 bit tam sayı"); return v.ToString("X6"); }
        static Color Ink(string hex, float alpha = 1) { Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + hex, out var c)); c.a = alpha; return c; }

        static Mesh Rebuilt(Graphic g) { g.SetVerticesDirty(); g.Rebuild(CanvasUpdate.PreRender); return g.canvasRenderer.GetMesh(); }

        static List<Shape> Shapes(SteelGraphic p)
        {
            var mesh = Rebuilt(p);
            var list = new List<Shape>();
            if (mesh == null) return list;
            var uv = new List<Vector4>[4];
            for (int i = 0; i < 4; i++) { uv[i] = new List<Vector4>(); mesh.GetUVs(i, uv[i]); }
            var pos = mesh.vertices; var col = mesh.colors32;
            Assert.AreEqual(pos.Length / 4 * 6, mesh.triangles.Length, "dört köşe, iki üçgen");
            for (int n = 0; n < pos.Length; n += 4)
            {
                Vector2 min = pos[n], max = pos[n + 2], from = (Vector2)uv[0][n + 2] - (Vector2)uv[0][n], to = max - min;
                float turn = Mathf.Atan2(from.x * to.y - from.y * to.x, Vector2.Dot(from, to)) * Mathf.Rad2Deg; var back = Quaternion.Euler(0, 0, turn);
                Vector2 center = min - (Vector2)(back * (Vector2)uv[0][n]);
                for (int k = 0; k < 4; k++)
                {
                    Assert.AreEqual(uv[1][n], uv[1][n + k]); Assert.AreEqual(uv[2][n], uv[2][n + k]); Assert.AreEqual(uv[3][n], uv[3][n + k]);
                    Assert.Less(Vector2.Distance((Vector2)pos[n + k] - center, back * (Vector2)uv[0][n + k]), 1e-3f, "yerel yer şeklin ortasından");
                }
                list.Add(new Shape
                {
                    Center = center, Reach = from / 2, Area = Rect.MinMaxRect(min.x, min.y, max.x, max.y), Turn = turn, Half = new Vector2(uv[0][n].z, uv[0][n].w), Radius = uv[1][n].x, EdgeOrSigma = uv[1][n].y, Inset = uv[1][n].z, Kind = uv[1][n].w,
                    A = Hex(uv[2][n].x), B = Hex(uv[2][n].y), C = Hex(uv[2][n].z), LinearK = uv[2][n].w, Alpha = col[n].a / 255f, Tint = ColorUtility.ToHtmlStringRGB(col[n]), Gleam = Hex(uv[3][n].x), GleamAt = new Vector3(uv[3][n].y, uv[3][n].z, uv[3][n].w),
                });
            }
            return list;
        }

        static void AssertBox(Shape s, float x, float y, float w, float h, string what, float boxW = W, float boxH = H)
        {
            // Tasarımın ekseni: sol üst köşe 0, y aşağı
            Assert.AreEqual(x, s.Center.x - s.Half.x + boxW / 2, 1e-3f, what + " x"); Assert.AreEqual(y, boxH / 2 - s.Center.y - s.Half.y, 1e-3f, what + " y");
            Assert.AreEqual(w, 2 * s.Half.x, 1e-3f, what + " en"); Assert.AreEqual(h, 2 * s.Half.y, 1e-3f, what + " boy");
        }

        /// <summary>Düz dolu dikdörtgen: köşesiz, çerçevesiz, parlamasız, tek renk.</summary>
        static void AssertFlat(Shape s, string hex, string what, float alpha = 1)
        {
            Assert.AreEqual((0f, 0f, 0f), (s.Kind, s.Radius, s.EdgeOrSigma), what); Assert.AreEqual(Vector3.zero, s.GleamAt, what + ": parlama yok"); Assert.AreEqual(0f, s.Turn, 1e-3f, what);
            Assert.AreEqual((hex, hex), (s.A, s.B), what + " rengi"); Assert.AreEqual(alpha, s.Alpha, 2e-3f, what + " alfası");
        }

        /// <summary>Çerçeve: bütünüyle kutunun içinde (yolu yarı kalınlık içeride), keskin köşeli, düz çizgi.</summary>
        static void AssertInnerFrame(Shape s, string hex, float width, string what)
        {
            Assert.AreEqual((3f, 0f), (s.Kind, s.Radius), what); Assert.AreEqual(width, s.EdgeOrSigma, 1e-5f, what + " kalınlığı"); Assert.AreEqual(width / 2, s.Inset, 1e-5f, what + " içeride");
            Assert.AreEqual(hex, s.A, what + " rengi"); Assert.AreEqual(1f, s.Alpha, what); Assert.AreEqual(Vector3.zero, s.GleamAt, what + ": düz çizgi");
        }

        /// <summary>Panel gölge ve gövdedir; çizgi ve seçim çerçevesi birer şekil ekler. Boyu olmayan panel çizilmez.</summary>
        [Test]
        public void ShapeCount_FollowsTheState()
        {
            WithPanel((p, _) =>
            {
                Assert.AreEqual(2, Shapes(p).Count, "gölge ve gövde; vida, çerçeve, parlama yok");
                p.Strip = Strip.Alert; Assert.AreEqual(3, Shapes(p).Count, "çizgili");
                p.Selected = true; Assert.AreEqual(4, Shapes(p).Count, "çizgili, seçili");
                p.Strip = Strip.None; Assert.AreEqual(3, Shapes(p).Count, "seçili");
                p.rectTransform.sizeDelta = Vector2.zero; Assert.AreEqual(0, Shapes(p).Count, "boyu olmayan panel çizilmez");
            });
        }

        /// <summary>Düz koyu yüzey: #141A1C, köşesiz, çerçevesiz (%93'ün doğrusal karışımdaki karşılığı 0,985); gölge 0 10 30, siyah %45.</summary>
        [Test]
        public void Panel_IsAFlatDarkSurface()
        {
            WithPanel((p, _) =>
            {
                var s = Shapes(p);
                AssertBox(s[0], 0, 10, W, H, "gölge");
                Assert.AreEqual((1f, 0f, 15f, 0f, "000000"), (s[0].Kind, s[0].Radius, s[0].EdgeOrSigma, s[0].Inset, s[0].A), "bulanıklık 30: σ 15"); Assert.AreEqual(.45f, s[0].Alpha, 2e-3f); Assert.AreEqual(2.2f, s[0].LinearK, 1e-5f);
                Assert.GreaterOrEqual(s[0].Reach.x - s[0].Half.x, 45f, "bulanıklık 3σ'ya dek çizilir");
                AssertBox(s[1], 0, 0, W, H, "gövde"); AssertFlat(s[1], "141A1C", "gövde", .985f);
            });
        }

        /// <summary>Seçili: en üste 2,6 px #F5D646 çerçeve gelir, kutudan taşmaz; öbür şekiller değişmez.</summary>
        [Test]
        public void Selected_AddsOnlyTheFrame()
        {
            WithPanel((p, _) =>
            {
                p.Strip = Strip.Team;
                var off = Shapes(p); p.Selected = true; var on = Shapes(p);
                Assert.AreEqual(off.Count + 1, on.Count);
                for (int i = 0; i < off.Count; i++) Assert.AreEqual(off[i].ToString(), on[i].ToString(), "şekil " + i);
                AssertBox(on.Last(), 0, 0, W, H, "çerçeve"); AssertInnerFrame(on.Last(), "F5D646", 2.6f, "seçim çerçevesi");
            });
        }

        /// <summary>Soldaki çizgi 5 px, panelin boyunca: seçili kişi ve rehber sarı, makine ve onay kırmızı, ekip yeşil, nesne gri.</summary>
        [TestCase(Strip.Guide, "F5D646")]
        [TestCase(Strip.Alert, "FF5C4A")]
        [TestCase(Strip.Team, "87E7AB")]
        [TestCase(Strip.Neutral, "A9B3B2")]
        public void Strip_AtTheLeftEdge(Strip kind, string hex)
        {
            WithPanel((p, _) =>
            {
                p.Strip = kind;
                var s = Shapes(p).Last();
                AssertBox(s, 0, 0, 5, H, "çizgi"); AssertFlat(s, hex, "çizgi");
                Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(p.Line(RaidTheme.Active)), "çizgisinin rengini söyler (resmin ışığı ondan)");
            });
        }

        /// <summary>Kuralın çizgisi: yeri ve boyu öbürlerinki, rengi çağıranın verdiği; öbür türler o renge bakmaz.</summary>
        [Test]
        public void Strip_TakesTheRulesColour()
        {
            WithPanel((p, _) =>
            {
                p.StripColor = Ink("9B6BE6"); Assert.AreEqual(2, Shapes(p).Count, "çizgisi olmayanda renk çizilmez"); Assert.AreEqual(0f, p.Line(RaidTheme.Active).a);
                p.Strip = Strip.Rule; var s = Shapes(p).Last();
                AssertBox(s, 0, 0, 5, H, "çizgi"); AssertFlat(s, "9B6BE6", "kuralın çizgisi");
                p.StripColor = Ink("E87A2E"); Assert.AreEqual("E87A2E", Shapes(p).Last().A, "rengi değişince yeniden çizilir");
                p.Strip = Strip.Alert; Assert.AreEqual("FF5C4A", Shapes(p).Last().A, "öbür çizgiler temadan");
            });
        }

        /// <summary>Kapalı düğmenin saydamlığı (GERİ AL, 0,42) gölgeyi, gövdeyi ve çizgiyi birlikte soldurur; renkler ve yerler aynı.</summary>
        [Test]
        public void Opacity_FadesTheWholePanel()
        {
            WithPanel((p, _) =>
            {
                p.Strip = Strip.Guide; var full = Shapes(p); p.Opacity = .42f; var faded = Shapes(p);
                Assert.AreEqual(full.Count, faded.Count);
                for (int i = 0; i < full.Count; i++)
                {
                    Assert.AreEqual(full[i].Alpha * .42f, faded[i].Alpha, 5e-3f, "şekil " + i); Assert.AreEqual((full[i].A, full[i].Center, full[i].Half), (faded[i].A, faded[i].Center, faded[i].Half), "şekil " + i);
                }
            });
        }

        /// <summary>
        /// Bütün değerler tokendan: <c>hud.ek5.panel</c>'in her sayısı ve rengi tek tek değiştirildiğinde panelin çizimi değişir; kodda ya da
        /// malzemede kalan sabit burada kırılır. Yeni eklenen ama okunmayan token da kırılır.
        /// </summary>
        [Test]
        public void EveryToken_ReachesTheDrawing()
        {
            WithPanel((p, _) => EveryTokenIsDrawn(new[] { Panel }, 7, 7, () =>
            {
                var all = new List<Shape>();
                foreach (bool sel in new[] { false, true })
                    foreach (Strip strip in Enum.GetValues(typeof(Strip))) { p.Selected = sel; p.Strip = strip; all.AddRange(Shapes(p)); }
                return all;
            }));
        }

        /// <summary>Parçaların her token'ı (düğme, rozet, can kareleri, çizgiler, damgalar, sekme, sıradaki işin işaretleri) bir parçanın çizimine ulaşır.</summary>
        [Test]
        public void EveryPartToken_ReachesTheDrawing()
        {
            var keys = new[]
            {
                "key.", "go.", "badge.", "pips.team$", "pips.ai$", "pips.empty", "pips.going", "divider.", "strike.", "ink.off$", "mark.", "guide.action.line.linearK", "result.stamp.edgeWidthPx", "result.stamp.inner",
                "result.stamp.linearK", "cue.edgeColor", "cue.rowFramePx", "cue.rowHaloPx", "cue.end", "cue.linearK", "card.stamp.fill", "card.stamp.edge", "panel.fill$",
            }.Select(k => "hud.ek5." + k).Concat(new[] { "labels.ek5.guide.fill", "labels.ek5.tag.shadow$", "labels.ek5.tag.shadowBlurPx", "labels.ek5.tag.shadowLinearK" }).ToArray();
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 60, 40);
                EveryTokenIsDrawn(keys, 26, 19, () =>
                {
                    var all = new List<Shape>();
                    foreach (Part kind in Enum.GetValues(typeof(Part))) { part.Kind = kind; all.AddRange(Shapes(part)); }
                    return all;
                });
            });
        }

        static void EveryTokenIsDrawn(string[] keys, int numberCount, int colorCount, Func<List<Shape>> shapes)
        {
            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            // Sonu $ olan anahtar tek token'dır, öbürleri önek
            bool Ours(string key) => keys.Any(k => k.EndsWith("$") ? key + "$" == k : key.StartsWith(k));
            try
            {
                SadeThemeSetup.FillRaid(theme, File.ReadAllText(SadeThemeSetup.RaidTokensPath));
                Assert.AreEqual(numberCount, theme.numbers.Count(n => Ours(n.key)), "sayılar: " + string.Join(", ", theme.numbers.Where(n => Ours(n.key)).Select(n => n.key)));
                Assert.AreEqual(colorCount, theme.colors.Count(c => Ours(c.key)), "renkler: " + string.Join(", ", theme.colors.Where(c => Ours(c.key)).Select(c => c.key)));
                string Draw() { RaidTheme.Active = theme; theme.Invalidate(); return string.Join("\n", shapes().Select(s => s.ToString())); }
                var first = Draw();
                for (int i = 0; i < theme.numbers.Count; i++)
                {
                    var n = theme.numbers[i]; if (!Ours(n.key)) continue;
                    theme.numbers[i] = new TokenTheme.NamedFloat { key = n.key, value = n.value + 1 };
                    Assert.AreNotEqual(first, Draw(), n.key + " çizime ulaşmıyor"); theme.numbers[i] = n;
                }
                for (int i = 0; i < theme.colors.Count; i++)
                {
                    var c = theme.colors[i]; if (!Ours(c.key)) continue;
                    theme.colors[i] = new TokenTheme.NamedColor { key = c.key, color = new Color(1 - c.color.r, c.color.g, c.color.b, c.color.a) };
                    Assert.AreNotEqual(first, Draw(), c.key + " çizime ulaşmıyor"); theme.colors[i] = c;
                }
                Assert.AreEqual(first, Draw(), "eski değerlerle aynı çizim");
            }
            finally { RaidTheme.Active = null; Object.DestroyImmediate(theme); }
        }

        static Vector3 Rgb(string hex) { var c = Ink(hex); return new Vector3(c.r, c.g, c.b) * 255; }

        /// <summary>Tek renkli parçalar kutusunu düz doldurur: dolu can kareleri, panelin üstünde karışmış ayırıcı (%14), üstü çizme; rozet kutuyu
        /// dolduran daire. Alt çizginin rengi çağırandan.</summary>
        [Test]
        public void FlatParts_FillTheirBox()
        {
            WithPanel((_, canvas) =>
            {
                Shape One(Part kind, float w, float h)
                {
                    var s = Shapes(New(canvas.transform, kind, w, h)).Single(); AssertBox(s, 0, 0, w, h, kind.ToString(), w, h); return s;
                }
                AssertFlat(One(Part.Pip, 18, 18), "87E7AB", "ekibin canı"); AssertFlat(One(Part.PipAi, 18, 18), "FF5C4A", "makinenin canı");
                AssertFlat(One(Part.Rule, 344, 1), "333738", "ayırıcı"); AssertFlat(One(Part.Strike, 80, 2), "6B7473", "üstü çizme");
                var badge = One(Part.Badge, 26, 26); Assert.AreEqual((0f, 13f, 0f, "FF5C4A", "FF5C4A", 1f), (badge.Kind, badge.Radius, badge.EdgeOrSigma, badge.A, badge.B, badge.Alpha), "rozet daire");
                var line = New(canvas.transform, Part.Underline, 60, 2); line.color = Ink("F5D646"); var under = Shapes(line).Single();
                AssertFlat(under, "FFFFFF", "alt çizgi"); Assert.AreEqual("F5D646", under.Tint, "rengi çağırandan");
            });
        }

        /// <summary>Boş can karesi: 2,5 px iç çerçeve, #F3EBE1 %26 panelin üstünde karışmış (#4E504F).</summary>
        [Test]
        public void LostPip_IsAFaintInnerFrame()
        {
            WithPanel((_, canvas) =>
            {
                var s = Shapes(New(canvas.transform, Part.PipLost, 18, 18)).Single();
                AssertBox(s, 0, 0, 18, 18, "boş kare", 18, 18); AssertInnerFrame(s, "4E504F", 2.5f, "boş kare");
            });
        }

        /// <summary>Gidecek can karesi: #5A1D18 zeminde sol üstten sağ alta ilerleyen 4 px #FF5C4A şeritler, 4 px arayla; kutunun dışına çizilmez, karşı
        /// köşeye dek sürer.</summary>
        [Test]
        public void GoingPip_IsStripedInsideItsBox()
        {
            WithPanel((_, canvas) =>
            {
                var s = Shapes(New(canvas.transform, Part.PipGoing, 18, 18));
                AssertBox(s[0], 0, 0, 18, 18, "zemin", 18, 18); AssertFlat(s[0], "5A1D18", "zemin");
                Assert.AreEqual(5, s.Count, "köşegen 25,5 px: dört şerit");
                var along = new Vector2(1, -1).normalized;
                for (int i = 1; i < s.Count; i++)
                {
                    Assert.AreEqual("FF5C4A", s[i].A); Assert.AreEqual(2f, s[i].Half.x, 1e-4f, "4 px"); Assert.GreaterOrEqual(s[i].Half.y, 18 / Mathf.Sqrt(2), "karşı kenara yeter"); Assert.AreEqual(-45f, s[i].Turn, 1e-2f);
                    Assert.AreEqual(2 + 8 * (i - 1), Vector2.Dot(s[i].Center - new Vector2(-9, 9), along), 1e-3f, "şerit " + i);
                    Assert.AreEqual(new Rect(-9, -9, 18, 18), s[i].Area, "kutunun içinde kesilir");
                }
            });
        }

        /// <summary>Yeşil düğme: düz, köşesiz, çerçevesiz, #45DB94 → #22AE6D; basılıyken 1,22 kat parlak (taşan kanal beyazda kalır).</summary>
        [Test]
        public void Go_IsAFlatGradient_AndBrightensWhenPressed()
        {
            WithPanel((_, canvas) =>
            {
                var part = New(canvas.transform, Part.Go, 372, 104);
                var s = Shapes(part).Single(); AssertBox(s, 0, 0, 372, 104, "düğme", 372, 104);
                Assert.AreEqual((0f, 0f, 0f, 1f), (s.Kind, s.Radius, s.EdgeOrSigma, s.Alpha)); Assert.AreEqual(Vector3.zero, s.GleamAt); Assert.AreEqual(("45DB94", "22AE6D"), (s.A, s.B));
                part.Light = 1.22f; s = Shapes(part).Single(); Assert.AreEqual(("54FFB5", "29D485"), (s.A, s.B), "basılı");
                part.Light = 1; s = Shapes(part).Single(); Assert.AreEqual(("45DB94", "22AE6D"), (s.A, s.B), "bırakılınca");
            });
        }

        /// <summary>Kişi kartının damgası: panelin renginde dolgu (%90), 3 px #FF5C4A düz çerçeve. Sonuç damgası: dolgusuz iki çerçeve, dıştaki 3 px kutunun
        /// kenarında, içteki 1,5 px 7 px içeride; rengi çağırandan.</summary>
        [Test]
        public void Stamps_HaveTheDesignsFrames()
        {
            WithPanel((_, canvas) =>
            {
                var s = Shapes(New(canvas.transform, Part.Stamp, 180, 50)); Assert.AreEqual(2, s.Count);
                AssertBox(s[0], 0, 0, 180, 50, "damganın dolgusu", 180, 50); AssertFlat(s[0], "141A1C", "damganın dolgusu"); AssertBox(s[1], 0, 0, 180, 50, "damganın çerçevesi", 180, 50); AssertInnerFrame(s[1], "FF5C4A", 3, "damganın çerçevesi");
                var part = New(canvas.transform, Part.ResultStamp, 464, 64); part.color = Ink("5AA2F0"); s = Shapes(part); Assert.AreEqual(2, s.Count, "dolgusuz");
                AssertBox(s[0], 0, 0, 464, 64, "dış çerçeve", 464, 64); AssertBox(s[1], 7, 7, 450, 50, "iç çerçeve", 464, 64);
                Assert.AreEqual((3f, 0f, 3f, 0f), (s[0].Kind, s[0].Radius, s[0].EdgeOrSigma, s[0].Inset)); Assert.AreEqual((3f, 0f, 1.5f, 0f), (s[1].Kind, s[1].Radius, s[1].EdgeOrSigma, s[1].Inset));
                foreach (var f in s) { Assert.AreEqual(("FFFFFF", "5AA2F0"), (f.A, f.Tint)); Assert.AreEqual(Vector3.zero, f.GleamAt, "düz çizgi"); }
                Assert.GreaterOrEqual(s[0].Reach.x - s[0].Half.x, 1.5f, "taşan yarısı kesilmez");
            });
        }

        /// <summary>Sıradaki işin işaretleri #FF992E: kutuda 3 px çerçeve içeride (hale 22), EMRİ İLET'te 4 px çerçeve düğmenin dışında (hale 34). Hale yalnız
        /// çerçevenin dışını boyar.</summary>
        [TestCase(Part.CueRow, 0f, 3f, 9f)]
        [TestCase(Part.CueEnd, 4f, 4f, 14f)]
        public void Cue_HasAFrameAndAHalo(Part kind, float outside, float width, float sigma)
        {
            WithPanel((_, canvas) =>
            {
                var s = Shapes(New(canvas.transform, kind, 86, 80)); Assert.AreEqual(2, s.Count);
                foreach (var f in s) AssertBox(f, -outside, -outside, 86 + 2 * outside, 80 + 2 * outside, kind.ToString(), 86, 80);
                Assert.AreEqual((1f, 0f, sigma, 2f, "FF992E"), (s[0].Kind, s[0].Radius, s[0].EdgeOrSigma, s[0].Inset, s[0].A), "hale kutunun içini boyamaz"); Assert.AreEqual(.75f, s[0].Alpha, 2e-3f);
                Assert.GreaterOrEqual(s[0].Reach.x - s[0].Half.x, 2.5f * sigma - 1e-3f, "hale kesilmez"); AssertInnerFrame(s[1], "FF992E", width, "çerçeve");
            });
        }

        /// <summary>Rehberin sekmesi tahtadakiyle aynı: #F5D646, keskin köşeli, ofsetsiz gölge (bulanıklık 8). Olay şeridinin baklavası 45° dönük kare,
        /// rengi çağırandan.</summary>
        [Test]
        public void GuideTabAndEventMark_KeepTheirShape()
        {
            WithPanel((_, canvas) =>
            {
                var s = Shapes(New(canvas.transform, Part.GuideTab, 120, 32)); Assert.AreEqual(2, s.Count);
                AssertBox(s[0], 0, 0, 120, 32, "sekmenin gölgesi", 120, 32); Assert.AreEqual((1f, 0f, 4f, 0f, "000000"), (s[0].Kind, s[0].Radius, s[0].EdgeOrSigma, s[0].Inset, s[0].A)); Assert.AreEqual(.5f, s[0].Alpha, 3e-3f);
                AssertBox(s[1], 0, 0, 120, 32, "sekme", 120, 32); AssertFlat(s[1], "F5D646", "sekme");
                var mark = New(canvas.transform, Part.EventMark, 10, 10); mark.color = Ink("E87A2E"); var m = Shapes(mark).Single();
                Assert.AreEqual(45f, m.Turn, 1e-2f); Assert.AreEqual(new Vector2(5, 5), m.Half); Assert.Less(m.Center.magnitude, 1e-3f, "kendi ortasında"); Assert.AreEqual(("FFFFFF", "E87A2E"), (m.A, m.Tint));
            });
        }

        /// <summary>Düz kutu (yetenek kutusu, tur kutusu, tabak): ışık, dolgu, alt çubuk, iç çerçeve bu sırayla; saydam bölüm çizilmez.</summary>
        [Test]
        public void Plate_DrawsOnlyWhatItIsGiven()
        {
            WithPanel((_, canvas) =>
            {
                var p = New<SteelPlateGraphic>(canvas.transform, 86, 80);
                Assert.IsEmpty(Shapes(p), "verilmeden çizilmez");
                p.Fill = Ink("F5D646"); var s = Shapes(p).Single(); AssertBox(s, 0, 0, 86, 80, "dolgu", 86, 80); AssertFlat(s, "F5D646", "dolgu");
                p.SetEdge(Ink("D7D0C7"), 2); s = Shapes(p).Last(); AssertBox(s, 0, 0, 86, 80, "çerçeve", 86, 80); AssertInnerFrame(s, "D7D0C7", 2, "çerçeve");
                p.SetEdge(Ink("A9B3B2"), 2, new Vector2(6, 5)); s = Shapes(p).Last(); Assert.AreEqual((3f, 2f, 1f, "A9B3B2"), (s.Kind, s.EdgeOrSigma, s.Inset, s.A)); Assert.AreEqual(new Vector3(6, 5, 0), s.GleamAt, "kesik");
                p.SetBar(Ink("9B6BE6"), 4); p.SetGlow(Ink("FF5C4A", .4f), 40);
                var all = Shapes(p); Assert.AreEqual(4, all.Count);
                Assert.AreEqual((1f, 20f, "FF5C4A"), (all[0].Kind, all[0].EdgeOrSigma, all[0].A), "ışık en altta"); Assert.AreEqual(.4f, all[0].Alpha, 2e-3f); AssertFlat(all[1], "F5D646", "dolgu");
                AssertBox(all[2], 0, 76, 86, 4, "alttaki çubuk", 86, 80); AssertFlat(all[2], "9B6BE6", "çubuk"); Assert.AreEqual(3f, all[3].Kind, "çerçeve en üstte");
                p.Fill = Color.clear; p.SetBar(Color.clear, 4); p.SetGlow(Color.clear, 40); Assert.AreEqual(3f, Shapes(p).Single().Kind, "yalnız çerçeve");
                p.ClearEdge(); Assert.IsEmpty(Shapes(p), "boşalınca");
            });
        }

        /// <summary>Panelin üstündeki yarı saydam renk opak yazılır: tasarımın sRGB karışımı (#F3EBE1 %7 → #24292A).</summary>
        [Test]
        public void OnPanel_MixesLikeTheDesignsCanvas()
        {
            var t = RaidTheme.Active;
            Color c = SteelGraphic.OnPanel(t, Ink("F3EBE1", .07f)); Assert.AreEqual("24292A", ColorUtility.ToHtmlStringRGB(c)); Assert.AreEqual(1f, c.a);
            Assert.AreEqual("24292A", ColorUtility.ToHtmlStringRGB(SteelGraphic.OnPanel(t, Ink("F3EBE1", .14f), .5f)), "saydamlıklar çarpılır");
            Assert.AreEqual("F3EBE1", ColorUtility.ToHtmlStringRGB(SteelGraphic.OnPanel(t, Ink("F3EBE1"))), "opak renk aynı");
        }

        /// <summary>Evre ışığı üstten aşağı, evre bandı soldan sağa: her durak kenardan uzaklığında, kendi alfasıyla; renk çağırandan. Duraksız çizilmez.</summary>
        [Test]
        public void SoftBand_PutsEachStopAtItsDistance()
        {
            WithPanel((_, canvas) =>
            {
                var band = New<SoftBandGraphic>(canvas.transform, W, H); band.color = new Color(1, 1, 1, .5f);
                Assert.IsTrue(Rebuilt(band) == null || Rebuilt(band).vertexCount == 0, "duraksız");
                var stops = new[] { new Vector2(0, 1), new Vector2(5, 1), new Vector2(5, .6f), new Vector2(31, 0) };
                foreach (bool along in new[] { false, true })
                {
                    band.Set(along, stops); CollectionAssert.AreEqual(stops, band.Stops);
                    var mesh = Rebuilt(band); var pos = mesh.vertices; var col = mesh.colors32;
                    Assert.AreEqual(8, pos.Length); Assert.AreEqual(18, mesh.triangles.Length, "duraklar arası iki üçgen");
                    for (int i = 0; i < stops.Length; i++)
                    {
                        string name = (along ? "yatay " : "dikey ") + i; float d = stops[i].x;
                        Assert.AreEqual(along ? new Vector3(d - W / 2, -H / 2) : new Vector3(-W / 2, H / 2 - d), pos[2 * i], name); Assert.AreEqual(along ? new Vector3(d - W / 2, H / 2) : new Vector3(W / 2, H / 2 - d), pos[2 * i + 1], name);
                        foreach (int k in new[] { 0, 1 }) Assert.AreEqual(.5f * stops[i].y, col[2 * i + k].a / 255f, 3e-3f, name + " alfası");
                    }
                }
                band.Set(true, null); Assert.IsEmpty(band.Stops); Assert.IsTrue(Rebuilt(band) == null || Rebuilt(band).vertexCount == 0, "boşalınca");
            });
        }

        /// <summary>Tek malzeme ve doku (birlikte çizilebilir), maskede de ortak; panel tuvalin kanallarını açar; malzemede panel değeri yok.</summary>
        [Test]
        public void Panels_ShareOneMaterial_AndOpenTheCanvasChannels()
        {
            WithPanel((p, canvas) =>
            {
                var q = New(canvas.transform); q.Selected = true; q.Strip = Strip.Guide;
                foreach (Part kind in Enum.GetValues(typeof(Part)))
                {
                    var part = New(canvas.transform, kind, 26, 26);
                    Assert.AreSame(p.materialForRendering, part.materialForRendering, kind + ": panelle aynı malzeme"); Assert.AreSame(p.mainTexture, part.mainTexture);
                }
                var plate = New<SteelPlateGraphic>(canvas.transform, 86, 80); Assert.AreSame(p.materialForRendering, plate.materialForRendering, "düz kutu da"); Assert.AreSame(p.mainTexture, plate.mainTexture);
                var m = RaidTheme.Active.steelPanel;
                Assert.IsNotNull(m, "RaidTheme.asset › steelPanel"); Assert.AreEqual("Corrigible/UI/SteelPanel", m.shader.name); Assert.IsFalse(ShaderUtil.ShaderHasError(m.shader), "shader hatası");
                Assert.AreSame(m, p.materialForRendering); Assert.AreSame(m, q.materialForRendering); Assert.AreSame(p.mainTexture, q.mainTexture);
                for (int i = 0; i < m.shader.GetPropertyCount(); i++)
                {
                    var name = m.shader.GetPropertyName(i);
                    Assert.IsTrue(name == "_MainTex" || name == "_ColorMask" || name.StartsWith("_Stencil") || name == "_UseUIAlphaClip", name + ": değer köşe verisinde olmalı");
                }
                const AdditionalCanvasShaderChannels need = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
                Assert.AreEqual(need, canvas.additionalShaderChannels & need);
                // Sonradan başka tuvale taşınan panel de
                var other = new GameObject("Öteki tuval", typeof(Canvas)).GetComponent<Canvas>();
                try { q.transform.SetParent(other.transform, false); Assert.AreEqual(need, other.additionalShaderChannels & need); }
                finally { Object.DestroyImmediate(other.gameObject); }
            });
        }

        /// <summary>Mesh yalnız değişince kurulur: aynı değeri yazmak ve boş kareler kirletmez.</summary>
        [Test]
        public void Mesh_IsRebuiltOnlyOnChange()
        {
            WithPanel((p, _) =>
            {
                Canvas.ForceUpdateCanvases();
                int dirty = 0; p.RegisterDirtyVerticesCallback(() => dirty++);
                for (int i = 0; i < 3; i++) { p.Selected = false; p.Opacity = 1; p.Strip = Strip.None; p.StripColor = Color.white; Canvas.ForceUpdateCanvases(); }
                Assert.AreEqual(0, dirty, "değişmeyen panel");
                p.Selected = true; p.Opacity = .42f; p.Strip = Strip.Rule; p.StripColor = Color.red; Assert.AreEqual(4, dirty, "her değişiklik bir kez");

                var part = New<SteelPartGraphic>(p.transform, 26, 26); part.Kind = Part.Go; Canvas.ForceUpdateCanvases();
                dirty = 0; part.RegisterDirtyVerticesCallback(() => dirty++);
                part.Kind = Part.Go; part.Light = 1; Assert.AreEqual(0, dirty, "aynı tür, aynı parlaklık"); part.Light = 1.22f; Assert.AreEqual(1, dirty, "basılı"); part.Kind = Part.Pip; Assert.AreEqual(2, dirty, "yeni tür");

                var plate = New<SteelPlateGraphic>(p.transform, 86, 80);
                void Paint() { plate.Fill = Color.black; plate.SetEdge(Color.white, 2, new Vector2(6, 5)); plate.SetBar(Color.red, 4); plate.SetGlow(Color.red, 22); }
                Paint(); Canvas.ForceUpdateCanvases();
                dirty = 0; plate.RegisterDirtyVerticesCallback(() => dirty++);
                Paint(); Assert.AreEqual(0, dirty, "aynı kutu");
                plate.Fill = Color.white; plate.SetEdge(Color.white, 2); plate.SetBar(Color.red, 5); plate.SetGlow(Color.red, 34); Assert.AreEqual(4, dirty, "kutunun her değişikliği bir kez");
            });
        }

        /// <summary>Tıklamayı kutu alır; gölgenin payı almaz (GraphicRaycaster'ın ölçütleri). raycastTarget kapalıyken panel de almaz.</summary>
        [Test]
        public void HitTest_TheBoxOnly_NotTheShadow()
        {
            WithPanel((p, canvas) =>
            {
                bool Hit(float x, float y)
                {
                    var at = RectTransformUtility.WorldToScreenPoint(null, p.rectTransform.TransformPoint(new Vector3(x, y)));
                    return GraphicRegistry.GetRaycastableGraphicsForCanvas(canvas).Contains(p) && RectTransformUtility.RectangleContainsScreenPoint(p.rectTransform, at, null, p.raycastPadding) && p.Raycast(at, null);
                }
                Assert.IsTrue(Hit(0, 0), "orta"); Assert.IsTrue(Hit(-W / 2f + 1, H / 2f - 1), "köşe");
                Assert.IsFalse(Hit(0, -H / 2f - 6), "alttaki gölge"); Assert.IsFalse(Hit(W / 2f + 6, 0), "sağdaki gölge");
                p.raycastTarget = false; Assert.IsFalse(Hit(0, 0), "kapalı");
            });
        }

        /// <summary>
        /// Çizilmiş panel, tasarımın tuvalinin vereceği renkte (koyu masa ve açık plaka üstünde): %93 yüzey, köşeye dek süren çizgi ve gölge. Tuval sRGB'de
        /// karıştırır; yüzeyin ve gölgenin doğrusal karşılığı iki zeminde de birkaç düzeyi aşmaz.
        /// </summary>
        [TestCase(0x13, 0x15, 0x17)]
        [TestCase(0xDA, 0xDC, 0xD7)]
        public void Drawing_MatchesTheDesignsCanvas(int r, int g, int b)
        {
            Drawn(new Color32((byte)r, (byte)g, (byte)b, 255), canvas => { var p = New(canvas); p.Strip = Strip.Guide; return p; }, at =>
            {
                void Near(int x, int y, Vector3 want, float tolerance, string what) => AssertNear(at(x, y), want, tolerance, what);
                var ground = new Vector3(r, g, b); var yellow = Rgb("F5D646");
                // Yüzey: altındaki zemin gölgenin altında (y'de 10 px aşağı kaymış, σ 15)
                float Under(int y) => .45f * (Phi((y + .5f - 10) / 15) - Phi((y + .5f - 10 - H) / 15));
                foreach (int y in new[] { 2, 20, H / 2, H - 20, H - 3 }) Near(W / 2, y, Vector3.Lerp(ground * (1 - Under(y)), Rgb("141A1C"), .93f), 3.5f, "yüzey y " + y);
                foreach (int y in new[] { 0, H / 2, H - 1 }) { Near(0, y, yellow, 1.5f, "çizgi, sol kenar y " + y); Near(4, y, yellow, 1.5f, "çizginin son pikseli y " + y); }
                Assert.Less(at(5, H / 2).r, 60, "çizginin sağı yüzey");
                // Gölge: kenarların ortasında tek boyutlu Gauss
                float Fall(float d) => .45f * (1 - Phi(d / 15));
                foreach (int d in new[] { 0, 5, 12, 20, 30 }) Near(W / 2, H + d, ground * (1 - Fall(d + .5f - 10)), 6, "alttaki gölge " + d);
                foreach (int d in new[] { 0, 8, 20 }) Near(W + d, H / 2, ground * (1 - Fall(d + .5f)), 6, "sağdaki gölge " + d);
                Near(-38, H / 2, ground, 1.5f, "gölgenin dışı");
            });
        }

        /// <summary>
        /// Kullanılamaz kutunun kesik çerçevesi (86 × 80, 2 px, 6 dolu 5 boş): üst kenarın solundan başlar, saat yönünde yürür, köşede sıfırlanmaz. Dört
        /// kenarın tam dolu ve tam boş pikselleri.
        /// </summary>
        [Test]
        public void DashedPlate_RunsClockwiseFromTheTopLeft()
        {
            Drawn(Ink("141A1C"), canvas => { var p = New<SteelPlateGraphic>(canvas, 86, 80); p.SetEdge(Ink("A9B3B2"), 2, new Vector2(6, 5)); return p; }, at =>
            {
                void Run(string side, Func<int, (int x, int y)> pixel, int[] full, int[] empty)
                {
                    foreach (int i in full) { var (x, y) = pixel(i); AssertNear(at(x, y), Rgb("A9B3B2"), 10, side + " dolu " + i); }
                    foreach (int i in empty) { var (x, y) = pixel(i); AssertNear(at(x, y), Rgb("141A1C"), 10, side + " boş " + i); }
                }
                foreach (int line in new[] { 0, 1 })
                {
                    Run("üst", i => (i, line), new[] { 3, 6, 12, 17, 23, 28, 78, 82 }, new[] { 7, 11, 18, 22, 29, 73, 77 });
                    Run("sağ", i => (85 - line, i), new[] { 5, 10, 16, 21, 71, 76 }, new[] { 3, 4, 11, 15, 22, 66, 70 });
                    Run("alt", i => (i, 79 - line), new[] { 3, 4, 10, 15, 21, 76, 81 }, new[] { 5, 9, 16, 20, 71, 75, 82 });
                    Run("sol", i => (line, i), new[] { 3, 5, 11, 16, 22, 66, 71 }, new[] { 6, 10, 17, 21, 72, 76 });
                }
                AssertNear(at(43, 40), Rgb("141A1C"), 1.5f, "içi boş");
            });
        }

        /// <summary>Düğme, can kareleri, baklava ve sıradaki işin halesi çizilmiş hâliyle: köşeye dek dolu, kutudan taşmaz.</summary>
        [Test]
        public void Parts_AreDrawnInTheDesignsColours()
        {
            Color32 dark = new Color32(9, 9, 9, 255); var empty = new Vector3(9, 9, 9);
            Drawn(dark, canvas => New(canvas, Part.Go, W, H), at =>
            {
                foreach (int y in new[] { 0, 4, H / 2, H - 1 }) AssertNear(at(W / 2, y), Vector3.Lerp(Rgb("45DB94"), Rgb("22AE6D"), (y + .5f) / H), 1.5f, "geçiş y " + y);
                AssertNear(at(0, 0), Rgb("45DB94"), 1.5f, "keskin köşe"); AssertNear(at(W - 1, H - 1), Rgb("22AE6D"), 1.5f, "keskin köşe"); AssertNear(at(W / 2, -1), empty, 1.5f, "parıltısız"); AssertNear(at(W, H / 2), empty, 1.5f, "taşmaz");
            });
            Drawn(dark, canvas => New(canvas, Part.PipLost, 18, 18), at =>
            {
                foreach (int i in new[] { 0, 1, 9, 17 }) { AssertNear(at(i, 0), Rgb("4E504F"), 1.5f, "boş kare, üst " + i); AssertNear(at(0, i), Rgb("4E504F"), 1.5f, "boş kare, sol " + i); }
                AssertNear(at(9, 9), empty, 1.5f, "içi boş"); AssertNear(at(3, 9), empty, 1.5f, "çerçeve 2,5 px");
            });
            // Şeridin yeri köşegen boyunca (x + y + 1) / √2: 0–4 ve 8–12 kırmızı, arası koyu
            Drawn(dark, canvas => New(canvas, Part.PipGoing, 18, 18), at =>
            {
                foreach (var (x, y) in new[] { (0, 0), (2, 1), (7, 7), (0, 14), (14, 0) }) AssertNear(at(x, y), Rgb("FF5C4A"), 1.5f, "şerit " + x + "; " + y);
                foreach (var (x, y) in new[] { (3, 4), (0, 7), (7, 0), (10, 9) }) AssertNear(at(x, y), Rgb("5A1D18"), 1.5f, "şeridin arası " + x + "; " + y);
                foreach (var (x, y) in new[] { (-1, 0), (0, -1), (18, 9), (9, 18) }) AssertNear(at(x, y), empty, 1.5f, "kutunun dışı " + x + "; " + y);
            });
            Drawn(dark, canvas => { var p = New(canvas, Part.EventMark, 10, 10); p.color = Ink("9B6BE6"); return p; }, at =>
            {
                AssertNear(at(5, 5), Rgb("9B6BE6"), 2, "baklavanın ortası"); AssertNear(at(5, -1), Rgb("9B6BE6"), 2, "yarı köşegen 7,07: ucu kutuyu geçer"); AssertNear(at(0, 0), empty, 2, "kutunun köşesi boş");
            });
            Drawn(dark, canvas => New(canvas, Part.CueEnd, W, H), at =>
            {
                AssertNear(at(W / 2, H / 2), empty, 1.5f, "düğmenin üstü boyanmaz"); AssertNear(at(W / 2, 1), empty, 1.5f, "düğmenin kenarı boyanmaz");
                AssertNear(at(W / 2, -1), Rgb("FF992E"), 1.5f, "çerçeve düğmenin dışında"); AssertNear(at(W / 2, -4), Rgb("FF992E"), 1.5f, "4 px");
                Assert.Greater(at(W / 2, -7).r, at(W / 2, -20).r, "hale uzaklaştıkça söner"); Assert.Greater(at(W / 2, -20).r, 9, "hale çerçevenin dışında");
            });
        }

        static void AssertNear(Color32 c, Vector3 want, float tolerance, string what) =>
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(c.r - want.x), Mathf.Abs(c.g - want.y), Mathf.Abs(c.b - want.z)), tolerance, $"{what}: {c} ↔ {want}");

        /// <summary>Tek şekli düz zeminde 1:1 çizer; <paramref name="check"/> pikselleri kutunun sol üst köşesinden okur (y aşağı).</summary>
        static void Drawn(Color32 ground, Func<Transform, SteelGraphic> make, Action<Func<int, int, Color32>> check)
        {
            const int TW = 280, TH = 200, X = 40, Y = 30;
            var made = new List<Object>();
            try
            {
                var camera = new GameObject("Panel kamerası").AddComponent<Camera>(); made.Add(camera.gameObject);
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                camera.orthographic = true; camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor; camera.allowHDR = false; camera.allowMSAA = false;
                camera.backgroundColor = ground;
                var rt = new RenderTexture(TW, TH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); made.Add(rt); camera.targetTexture = rt;
                var canvas = new GameObject("Panel tuvali", typeof(Canvas)).GetComponent<Canvas>(); made.Insert(0, canvas.gameObject);
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5;
                var box = make(canvas.transform).rectTransform; box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1); box.anchoredPosition = new Vector2(X, -Y);
                Canvas.ForceUpdateCanvases(); camera.Render();
                var old = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(TW, TH, TextureFormat.RGB24, false); made.Add(tex); tex.ReadPixels(new Rect(0, 0, TW, TH), 0, 0); tex.Apply();
                RenderTexture.active = old; camera.targetTexture = null;
                check((x, y) => tex.GetPixel(X + x, TH - 1 - (Y + y)));
            }
            finally { foreach (var o in made) Object.DestroyImmediate(o); }
        }

        /// <summary>Normal dağılımın birikimli değeri (sayısal toplam).</summary>
        static float Phi(float z) { double s = 0; const int n = 400; for (int i = 0; i < n; i++) { double x = z * (i + .5) / n; s += Math.Exp(-x * x / 2); } return (float)(.5 + s * z / n / Math.Sqrt(2 * Math.PI)); }
    }
}
