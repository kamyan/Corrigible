using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E2a, E2b, E3, E4 · baskın HUD'unun çelik paneli (<see cref="SteelPanelGraphic"/>) ve parçaları (<see cref="SteelPartGraphic"/>: tuş başlığı, tur
    /// hücresi, kural çubuğu, evre çipi, yeşil düğme, rozet, SIRA'nın karesi). Beklenen sayılar tasarımın çiziminden elle yazılıdır (<c>kaynak/three/th_celik.js</c> U.panel,
    /// screws, key, cell, chip, go; <c>ui7.js</c> sol şerit ve TUR paneli; PROMPT_rev6_ek4.md §6.4). Sahnesiz; çizim testleri pikselleri tasarımın tuval kuralıyla (sRGB
    /// karışımı) ve kesik çizgiyi R01 karesindeki yerleriyle karşılaştırır.
    /// </summary>
    public class SteelPanelGraphicTests
    {
        const string Panel = "hud.ek5.panel.";
        const int W = 200, H = 120;

        /// <summary>Bir şeklin köşe verisi (dört köşe bir şekil; düzen SteelPanel.shader'ın başında).</summary>
        struct Shape
        {
            public Vector2 Center, Half, Reach;
            public float Radius, EdgeOrSigma, Inset, Kind, LinearK, Alpha, Turn;
            public string A, B, C, Gleam;
            public Vector3 GleamAt;
            public override string ToString() => $"{Center} {Half} {Reach} {Radius} {EdgeOrSigma} {Inset} {Kind} {LinearK} {Alpha} {Turn:F2} {A} {B} {C} {Gleam} {GleamAt:F3}";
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

        static T New<T>(Transform parent, float w, float h) where T : SteelGraphic
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<T>();
            p.rectTransform.sizeDelta = new Vector2(w, h);
            return p;
        }

        static string Hex(float packed) { int v = (int)packed; Assert.AreEqual(v, packed, "renk 24 bit tam sayı"); return v.ToString("X6"); }

        static List<Shape> Shapes(SteelGraphic p)
        {
            p.SetVerticesDirty(); p.Rebuild(CanvasUpdate.PreRender);
            var mesh = p.canvasRenderer.GetMesh();
            var list = new List<Shape>();
            if (mesh == null) return list;
            var uv = new List<Vector4>[4];
            for (int i = 0; i < 4; i++) { uv[i] = new List<Vector4>(); mesh.GetUVs(i, uv[i]); }
            var pos = mesh.vertices; var col = mesh.colors32;
            Assert.AreEqual(pos.Length / 4 * 6, mesh.triangles.Length, "dört köşe, iki üçgen");
            for (int n = 0; n < pos.Length; n += 4)
            {
                Vector2 min = pos[n], max = pos[n + 2];
                float turn = Vector2.SignedAngle((Vector2)uv[0][n + 2] - (Vector2)uv[0][n], max - min); var back = Quaternion.Euler(0, 0, turn);
                for (int k = 0; k < 4; k++)
                {
                    Assert.AreEqual(uv[1][n], uv[1][n + k]); Assert.AreEqual(uv[2][n], uv[2][n + k]); Assert.AreEqual(uv[3][n], uv[3][n + k]);
                    Assert.Less(Vector2.Distance((Vector2)pos[n + k] - (min + max) / 2, back * (Vector2)uv[0][n + k]), 1e-3f, "yerel yer şeklin ortasından");
                }
                list.Add(new Shape
                {
                    Center = (min + max) / 2, Reach = ((Vector2)uv[0][n + 2] - (Vector2)uv[0][n]) / 2, Turn = turn, Half = new Vector2(uv[0][n].z, uv[0][n].w), Radius = uv[1][n].x, EdgeOrSigma = uv[1][n].y, Inset = uv[1][n].z, Kind = uv[1][n].w,
                    A = Hex(uv[2][n].x), B = Hex(uv[2][n].y), C = Hex(uv[2][n].z), LinearK = uv[2][n].w, Alpha = col[n].a / 255f, Gleam = Hex(uv[3][n].x), GleamAt = new Vector3(uv[3][n].y, uv[3][n].z, uv[3][n].w),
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

        /// <summary>Köşe sayısı: gölge ve gövde 2 × 4; vidalar 4 × 4; şerit 4. Seçili durum köşe eklemez.</summary>
        [Test]
        public void VertexCount_ScrewsAndStripAreOptional()
        {
            WithPanel((p, _) =>
            {
                int Count() => Shapes(p).Count * 4;
                Assert.AreEqual(24, Count(), "vidalı (varsayılan)");
                p.Screws = false; Assert.AreEqual(8, Count(), "vidasız");
                p.Strip = SteelPanelGraphic.StripKind.Alert; Assert.AreEqual(12, Count(), "vidasız, şeritli");
                p.Screws = true; p.Selected = true; Assert.AreEqual(28, Count(), "hepsi");
                p.rectTransform.sizeDelta = Vector2.zero; Assert.AreEqual(0, Count(), "boyu olmayan panel çizilmez");
            });
        }

        /// <summary>Şekillerin yeri, boyu ve renkleri tasarımınki (U.panel, screws).</summary>
        [Test]
        public void Shapes_HaveTheDesignsGeometry()
        {
            WithPanel((p, _) =>
            {
                var s = Shapes(p);
                // Gölge: rgba(0,0,0,.55), shadowBlur 16 (σ 8), 5 px aşağı; altta kalır
                AssertBox(s[0], 0, 5, W, H, "gölge");
                Assert.AreEqual(1f, s[0].Kind); Assert.AreEqual(6f, s[0].Radius); Assert.AreEqual(8f, s[0].EdgeOrSigma); Assert.AreEqual("000000", s[0].A); Assert.AreEqual(.55f, s[0].Alpha, 2e-3f);
                Assert.GreaterOrEqual(s[0].Reach.x - s[0].Half.x, 24f, "bulanıklık 3σ'ya dek çizilir");
                // Gövde: köşe 6, #33393D → #25292C; çerçeve 1,5 px, yolu ,75 içeride
                AssertBox(s[1], 0, 0, W, H, "gövde");
                Assert.AreEqual(0f, s[1].Kind); Assert.AreEqual(6f, s[1].Radius); Assert.AreEqual(1.5f, s[1].EdgeOrSigma, 1e-5f); Assert.AreEqual(.75f, s[1].Inset, 1e-5f);
                CollectionAssert.AreEqual(new[] { "33393D", "25292C", "4C555A" }, new[] { s[1].A, s[1].B, s[1].C }); Assert.AreEqual(1f, s[1].Alpha);
                // Parlama: y 2,5'te 1 px, uçlardan 6 px; rgba(255,255,255,.08) gövdenin o satırdaki renginin üstünde
                Assert.AreEqual(new Vector3(2.5f, .5f, 6), s[1].GleamAt, "parlama: yer, yarı kalınlık, uçların payı");
                float t = 2.5f / H; string lit = string.Concat(new[] { (0x33, 0x25), (0x39, 0x29), (0x3D, 0x2C) }.Select(c => Mathf.RoundToInt((c.Item1 + (c.Item2 - c.Item1) * t) * .92f + 255 * .08f).ToString("X2")));
                Assert.AreEqual(lit, s[1].Gleam);
                // Vidalar: köşelerden 9 px, r 3,6, #6B7378; yarık ±(2,6; 1,2), eni 1,2, rgba(0,0,0,.6)
                var at = new[] { new Vector2(9, 9), new Vector2(W - 9, 9), new Vector2(9, H - 9), new Vector2(W - 9, H - 9) };
                for (int i = 0; i < 4; i++)
                {
                    var v = s[2 + i]; AssertBox(v, at[i].x - 3.6f, at[i].y - 3.6f, 7.2f, 7.2f, "vida " + i);
                    Assert.AreEqual(2f, v.Kind); Assert.AreEqual("6B7378", v.A); Assert.AreEqual("2B2E30", v.B, "yarık: #6B7378 × 0,4");
                    Assert.AreEqual(.6f, v.Radius, 1e-5f, "yarığın yarı eni"); Assert.AreEqual(2.6f, v.EdgeOrSigma, 1e-5f); Assert.AreEqual(1.2f, v.Inset, 1e-5f);
                }
            });
        }

        /// <summary>Seçili: yalnız çerçeve değişir (2,6 px #F5D646), ,55 px dışarı taşar.</summary>
        [Test]
        public void Selected_ChangesOnlyTheFrame()
        {
            WithPanel((p, _) =>
            {
                var off = Shapes(p); p.Selected = true; var on = Shapes(p);
                Assert.AreEqual(2.6f, on[1].EdgeOrSigma, 1e-5f); Assert.AreEqual("F5D646", on[1].C);
                Assert.AreEqual(.55f, on[1].Reach.x - off[1].Reach.x, 1e-4f, "taşan çerçeve kesilmez");
                Assert.AreEqual(off[1].Half, on[1].Half); Assert.AreEqual(off[1].A + off[1].B, on[1].A + on[1].B); Assert.AreEqual(off[1].Inset, on[1].Inset);
                for (int i = 0; i < off.Count; i++) if (i != 1) Assert.AreEqual(off[i].ToString(), on[i].ToString(), "şekil " + i);
            });
        }

        /// <summary>Sol şerit 5 px, üstten ve alttan 8 px kısa, en üstte; rehber sarı, onay ve olay kırmızı.</summary>
        [TestCase(SteelPanelGraphic.StripKind.Guide, "F5D646")]
        [TestCase(SteelPanelGraphic.StripKind.Alert, "EF4B3C")]
        public void Strip_AtTheLeftEdge(SteelPanelGraphic.StripKind kind, string hex)
        {
            WithPanel((p, _) =>
            {
                p.Strip = kind;
                var s = Shapes(p).Last();
                AssertBox(s, 0, 8, 5, H - 16, "şerit");
                Assert.AreEqual(hex, s.A); Assert.AreEqual(hex, s.B); Assert.AreEqual(0f, s.Radius, "keskin köşe"); Assert.AreEqual(0f, s.EdgeOrSigma, "çerçevesiz");
            });
        }

        /// <summary>Kuralın şeridi (Ek5-E6a; tasarımın A karelerindeki inceleme kartı): yeri ve boyu öbür şeritlerinki, rengi çağıranın verdiği.</summary>
        [Test]
        public void Strip_TakesTheRulesColour()
        {
            WithPanel((p, _) =>
            {
                p.Strip = SteelPanelGraphic.StripKind.Alert; var alert = Shapes(p).Last();
                p.Strip = SteelPanelGraphic.StripKind.Rule; p.StripColor = new Color32(0x9B, 0x6B, 0xE6, 255); var s = Shapes(p).Last();
                AssertBox(s, 0, 8, 5, H - 16, "şerit"); Assert.AreEqual("9B6BE6", s.A); Assert.AreEqual("9B6BE6", s.B); Assert.AreEqual(alert.LinearK, s.LinearK); Assert.AreEqual(alert.Reach, s.Reach);
                p.StripColor = new Color32(0xE8, 0x7A, 0x2E, 255); Assert.AreEqual("E87A2E", Shapes(p).Last().A, "rengi değişince yeniden çizilir");
                p.Strip = SteelPanelGraphic.StripKind.Alert; Assert.AreEqual("EF4B3C", Shapes(p).Last().A, "öbür şeritler temadan");
            });
        }

        /// <summary>
        /// Bütün değerler tokendan: <c>hud.ek5.panel</c>'in her sayısı ve rengi tek tek değiştirildiğinde panelin çizimi değişir; kodda ya da
        /// malzemede kalan sabit burada kırılır. Yeni eklenen ama okunmayan token da kırılır.
        /// </summary>
        [Test]
        public void EveryToken_ReachesTheDrawing()
        {
            WithPanel((p, _) => EveryTokenIsDrawn(new[] { Panel }, 21, 10, () =>
            {
                var all = new List<Shape>();
                foreach (bool sel in new[] { false, true })
                    foreach (SteelPanelGraphic.StripKind strip in Enum.GetValues(typeof(SteelPanelGraphic.StripKind))) { p.Selected = sel; p.Strip = strip; all.AddRange(Shapes(p)); }
                return all;
            }));
        }

        /// <summary>Parçaların her token'ı (tuş başlığı, hücre ve çubuğu, çip, düğme, rozet, SIRA'nın karesi, kişi kartının diski, can kareleri, satırları ve damgası, rehberin alt çizgisi ve sekmesi) bir parçanın çizimine ulaşır.</summary>
        [Test]
        public void EveryPartToken_ReachesTheDrawing()
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 60, 40);
                var card = new[] { "disc.fill", "disc.edge", "disc.linearK", "pips.full", "pips.lost", "pips.wound", "pips.linearK", "rule.color", "rule.linearK", "row.radiusPx", "row.fill", "row.edge", "row.on.", "row.off.", "row.strike.linearK", "stamp.fill", "stamp.edge", "stamp.dashPx", "stamp.linearK" };
                EveryTokenIsDrawn(new[] { "hud.ek5.key.", "hud.ek5.cell.", "hud.ek5.chip.", "hud.ek5.go.", "hud.ek5.badge.", "hud.ek5.order." }.Concat(new[] { "hud.ek5.inspect.health.pips.full", "hud.ek5.guide.action.line.linearK", "labels.ek5.guide.fill", "labels.ek5.tag.shadow$", "labels.ek5.tag.shadowBlurPx", "labels.ek5.tag.shadowLinearK" }).Concat(card.Select(k => "hud.ek5.card." + k)).ToArray(), 55, 41, () =>
                {
                    var all = new List<Shape>();
                    foreach (SteelPartGraphic.PartKind kind in Enum.GetValues(typeof(SteelPartGraphic.PartKind))) { part.Kind = kind; all.AddRange(Shapes(part)); }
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

        /// <summary>
        /// Tur hücresinin durumları: dolular #E9EDEB / #3B6FD0 (r 3) ve #EF4B3C (keskin köşe); çizgiler kutunun içinde, 2 px #6FA6FF, 2 px kesik
        /// #EF4B3C (5 dolu, 4 boş; r 3) ve 1,5 px #5D676C (keskin köşe). Tür 0 gövde, 3 yalnız çizgi.
        /// </summary>
        [TestCase(SteelPartGraphic.PartKind.CellPast, 3f, 0f, 1.5f, .75f, "5D676C", 0f, 0f)]
        [TestCase(SteelPartGraphic.PartKind.CellCurrent, 0f, 3f, 0f, 0f, "E9EDEB", 0f, 0f)]
        [TestCase(SteelPartGraphic.PartKind.CellHere, 0f, 3f, 0f, 0f, "3B6FD0", 0f, 0f)]
        [TestCase(SteelPartGraphic.PartKind.CellNext, 3f, 3f, 2f, 1f, "6FA6FF", 0f, 0f)]
        [TestCase(SteelPartGraphic.PartKind.CellLast, 3f, 3f, 2f, 1f, "EF4B3C", 5f, 4f)]
        [TestCase(SteelPartGraphic.PartKind.CellCurrentLast, 0f, 0f, 0f, 0f, "EF4B3C", 0f, 0f)]
        public void Cell_HasTheDesignsStates(SteelPartGraphic.PartKind kind, float shape, float radius, float width, float inset, string hex, float on, float off)
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 26, 26); part.Kind = kind;
                var s = Shapes(part).Single();
                AssertBox(s, 0, 0, 26, 26, "hücre", 26, 26);
                Assert.AreEqual(shape, s.Kind); Assert.AreEqual(radius, s.Radius, 1e-5f, "köşe"); Assert.AreEqual(width, s.EdgeOrSigma, 1e-5f, "kalınlık"); Assert.AreEqual(inset, s.Inset, 1e-5f, "yolun payı");
                Assert.AreEqual(hex, s.A); Assert.AreEqual(hex, s.B, "düz renk"); Assert.AreEqual(1f, s.Alpha);
                Assert.AreEqual(new Vector3(on, off, 0), s.GleamAt, "kesik: dolu, boş");
            });
        }

        static Vector3 Rgb(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return new Vector3(c.r, c.g, c.b) * 255; }

        /// <summary>Evre çipinin dolgusu tasarımın tuvalindeki renkte: çeliğin (panelin üstünden <paramref name="y"/> / <paramref name="h"/>) üstünde yarı saydam renk.</summary>
        static Vector3 ChipFill(string hex, float alpha, float y, float h) => Vector3.Lerp(Vector3.Lerp(Rgb("33393D"), Rgb("25292C"), y / h), Rgb(hex), alpha);

        /// <summary>
        /// Evre çipi (U.chip, ui7.js): r 4, çerçeve 1,5 px, yolu ,75 içeride, dolgu %12 / %22 / %5; işaret (18; 15)'te 10 px: daire, 45° dönük kare, kare.
        /// Çip çelik panelin içinde (205; 14), 149 × 30: dolgusu panelin o satırlardaki rengine karışmış.
        /// </summary>
        [TestCase(SteelPartGraphic.PartKind.ChipYours, "3DD68C", "3DD68C", .12f, 5f, 0f)]
        [TestCase(SteelPartGraphic.PartKind.ChipMachines, "EF4B3C", "EF4B3C", .12f, 0f, 45f)]
        [TestCase(SteelPartGraphic.PartKind.ChipLast, "EF4B3C", "EF4B3C", .22f, 0f, 45f)]
        [TestCase(SteelPartGraphic.PartKind.ChipOver, "AEB8BC", "FFFFFF", .05f, 0f, 0f)]
        public void Chip_HasTheDesignsStates(SteelPartGraphic.PartKind kind, string ink, string fill, float alpha, float markRadius, float turn)
        {
            WithPanel((p, _) =>
            {
                p.rectTransform.sizeDelta = new Vector2(370, 116);
                var part = New<SteelPartGraphic>(p.transform, 149, 30); part.Kind = kind;
                var r = part.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(205, -14);
                var s = Shapes(part); Assert.AreEqual(2, s.Count);
                // Kutunun ekseni burada sol üst köşe: AssertBox ortadan okur, farkı kapat
                for (int i = 0; i < 2; i++) { var q = s[i]; q.Center += new Vector2(-74.5f, 15); s[i] = q; }
                AssertBox(s[0], 0, 0, 149, 30, "çip", 149, 30);
                Assert.AreEqual(0f, s[0].Kind); Assert.AreEqual(4f, s[0].Radius); Assert.AreEqual(1.5f, s[0].EdgeOrSigma); Assert.AreEqual(.75f, s[0].Inset); Assert.AreEqual(1f, s[0].Alpha, "opak: rengi karışmış"); Assert.AreEqual(Vector3.zero, s[0].GleamAt);
                foreach (var (got, y) in new[] { (s[0].A, 14f), (s[0].B, 44f) })
                    Assert.Less(Vector3.Distance(ChipFill(fill, alpha, y, 116), Rgb(got)), 1.5f, "dolgu y " + y + ": " + got);
                Assert.AreEqual(ink, s[0].C, "çerçeve");
                AssertBox(s[1], 13, 10, 10, 10, "işaret", 149, 30);
                Assert.AreEqual(0f, s[1].Kind); Assert.AreEqual(markRadius, s[1].Radius, 1e-4f); Assert.AreEqual(turn, s[1].Turn, 1e-2f); Assert.AreEqual(0f, s[1].EdgeOrSigma); Assert.AreEqual(ink, s[1].A); Assert.AreEqual(ink, s[1].B);
            });
        }

        /// <summary>Kural turunun çubuğu düz, keskin köşeli; rengi ve saydamlığı çağırandan (köşe rengi).</summary>
        [Test]
        public void TurnMark_TakesItsColourFromTheGraphic()
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 22, 3.5f); part.Kind = SteelPartGraphic.PartKind.TurnMark; part.color = new Color32(0x9B, 0x6B, 0xE6, 102);
                var s = Shapes(part).Single();
                AssertBox(s, 0, 0, 22, 3.5f, "çubuk", 22, 3.5f);
                Assert.AreEqual("FFFFFF", s.A, "köşe rengiyle çarpılır"); Assert.AreEqual(.4f, s.Alpha, 3e-3f); Assert.AreEqual(0f, s.Radius); Assert.AreEqual(0f, s.EdgeOrSigma);
                Assert.AreEqual(new Color32(0x9B, 0x6B, 0xE6, 102), part.canvasRenderer.GetMesh().colors32[0]);
            });
        }

        /// <summary>TELSİZ'in rozeti kutuyu dolduran daire (r 11), SIRA'nın karesi keskin köşeli; ikisi de #EF4B3C, kare basılıyken #F5D646. Kenarsız, gölgesiz.</summary>
        [TestCase(SteelPartGraphic.PartKind.Badge, 22f, 11f, "EF4B3C")]
        [TestCase(SteelPartGraphic.PartKind.Order, 20f, 0f, "EF4B3C")]
        [TestCase(SteelPartGraphic.PartKind.OrderHeld, 20f, 0f, "F5D646")]
        public void BadgeAndOrderSquare_AreFlat(SteelPartGraphic.PartKind kind, float size, float radius, string hex)
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, size, size); part.Kind = kind;
                var s = Shapes(part).Single();
                AssertBox(s, 0, 0, size, size, kind.ToString(), size, size);
                Assert.AreEqual(0f, s.Kind); Assert.AreEqual(radius, s.Radius); Assert.AreEqual(0f, s.EdgeOrSigma); Assert.AreEqual(1f, s.Alpha); Assert.AreEqual(Vector3.zero, s.GleamAt);
                Assert.AreEqual(hex, s.A); Assert.AreEqual(hex, s.B, "düz renk");
            });
        }

        /// <summary>Seçili kişi kartının düz parçaları (ui7.js, th_celik.js U.disc): disk r 23 #1C9F68, çerçevesi 2,5 px #B9BEC0, yolu kenarda; can karesi
        /// #3DD68C; kaybedilen 2 px #EF4B3C, yolu kenarda, keskin köşeli; üstü çizme #5D676C.</summary>
        [Test]
        public void CardParts_HaveTheDesignsGeometry()
        {
            WithPanel((_, canvas) =>
            {
                Shape One(SteelPartGraphic.PartKind kind, float w, float h)
                {
                    var part = New<SteelPartGraphic>(canvas.transform, w, h); part.Kind = kind; var s = Shapes(part).Single();
                    AssertBox(s, 0, 0, w, h, kind.ToString(), w, h); Assert.AreEqual(1f, s.Alpha); return s;
                }
                var disc = One(SteelPartGraphic.PartKind.Disc, 46, 46);
                Assert.AreEqual((0f, 23f, 2.5f, 0f), (disc.Kind, disc.Radius, disc.EdgeOrSigma, disc.Inset)); CollectionAssert.AreEqual(new[] { "1C9F68", "1C9F68", "B9BEC0" }, new[] { disc.A, disc.B, disc.C });
                var pip = One(SteelPartGraphic.PartKind.Pip, 14, 14); Assert.AreEqual((0f, 0f, 0f, "3DD68C", "3DD68C"), (pip.Kind, pip.Radius, pip.EdgeOrSigma, pip.A, pip.B));
                var ai = One(SteelPartGraphic.PartKind.PipAi, 14, 14); Assert.AreEqual((0f, 0f, 0f, "EF4B3C", "EF4B3C", pip.LinearK), (ai.Kind, ai.Radius, ai.EdgeOrSigma, ai.A, ai.B, ai.LinearK), "inceleme kartının karesi");
                var lost = One(SteelPartGraphic.PartKind.PipLost, 14, 14); Assert.AreEqual((3f, 0f, 2f, 1f, "EF4B3C"), (lost.Kind, lost.Radius, lost.EdgeOrSigma, lost.Inset, lost.A)); Assert.AreEqual(Vector3.zero, lost.GleamAt, "düz çizgi");
                var strike = One(SteelPartGraphic.PartKind.Strike, 80, 1.8f); Assert.AreEqual((0f, 0f, "5D676C"), (strike.Kind, strike.Radius, strike.A));
            });
        }

        /// <summary>
        /// Kartın yarı saydam parçaları çeliğin kendi satırındaki rengine karışmış (U.row; kart 380 × 328): satır r 5, beyaz %3,5 dolgu, 1,2 px beyaz %10
        /// çerçeve; açık kip yeşil %10 dolgu, 2 px #3DD68C; kullanılamayan yalnız 1,5 px beyaz %13 kesik çizgi (5 dolu, 4 boş); ayırıcı beyaz %12; ilk
        /// kaybedilen can %35 kırmızı; damga #181A1C %92 dolgu, 2,4 px #EF4B3C kesik çerçeve (6 dolu, 4 boş), yolu kutunun kenarında, keskin köşeli. Kartın boyu
        /// değişince renkler de değişir.
        /// </summary>
        [Test]
        public void CardParts_BlendIntoTheSteelUnderThem()
        {
            WithPanel((p, _) =>
            {
                p.rectTransform.sizeDelta = new Vector2(380, 328);
                SteelPartGraphic Part(SteelPartGraphic.PartKind kind, float x, float y, float w, float h)
                {
                    var part = New<SteelPartGraphic>(p.transform, w, h); part.Kind = kind; var r = part.rectTransform;
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); return part;
                }
                void Near(string hex, float alpha, float y, string got, string what, float h = 328) => Assert.Less(Vector3.Distance(ChipFill(hex, alpha, y, h), Rgb(got)), 1.5f, what + " " + got);
                var row = Part(SteelPartGraphic.PartKind.Row, 14, 124, 352, 44); var s = Shapes(row).Single();
                Assert.AreEqual((0f, 5f), (s.Kind, s.Radius)); Assert.AreEqual(1.2f, s.EdgeOrSigma, 1e-5f); Assert.AreEqual(.6f, s.Inset, 1e-5f);
                Near("FFFFFF", .035f, 124, s.A, "satırın üstü"); Near("FFFFFF", .035f, 168, s.B, "satırın altı"); Near("FFFFFF", 1 - .965f * .9f, 146, s.C, "çerçeve dolgunun üstünde");
                s = Shapes(Part(SteelPartGraphic.PartKind.RowOn, 14, 174, 352, 44)).Single();
                // Açık kip seçimin sarısıdır; amber yalnız sıradaki işin (SonSalter_IlkSaatler PROMPT §1)
                Assert.AreEqual((0f, 5f, 2f, 1f, "F5D646"), (s.Kind, s.Radius, s.EdgeOrSigma, s.Inset, s.C)); Near("F5D646", .16f, 174, s.A, "açık kip");
                s = Shapes(Part(SteelPartGraphic.PartKind.RowOff, 14, 224, 352, 44)).Single();
                Assert.AreEqual((3f, 5f, 1.5f, 1f), (s.Kind, s.Radius, s.EdgeOrSigma, s.Inset)); Assert.AreEqual(new Vector3(5, 4, 0), s.GleamAt, "kesik"); Near("FFFFFF", .13f, 246, s.A, "kesik çizgi");
                Near("FFFFFF", .12f, 114.5f, Shapes(Part(SteelPartGraphic.PartKind.Rule, 18, 114, 344, 1)).Single().A, "ayırıcı");
                var wound = Shapes(Part(SteelPartGraphic.PartKind.PipWound, 60, 85, 14, 14)); Assert.AreEqual(2, wound.Count);
                Near("EF4B3C", .35f, 92, wound[0].A, "yara"); Assert.AreEqual((3f, "EF4B3C"), (wound[1].Kind, wound[1].A));
                var stamp = Shapes(Part(SteelPartGraphic.PartKind.Stamp, 175, 28, 150, 36)); Assert.AreEqual(2, stamp.Count);
                Assert.AreEqual((0f, 0f, 0f), (stamp[0].Kind, stamp[0].Radius, stamp[0].EdgeOrSigma)); Near("181A1C", .92f, 46, stamp[0].A, "damganın dolgusu"); Assert.AreEqual(new Vector2(75, 18), stamp[1].Half);
                Assert.AreEqual((3f, 0f, 2.4f, 0f, "EF4B3C"), (stamp[1].Kind, stamp[1].Radius, stamp[1].EdgeOrSigma, stamp[1].Inset, stamp[1].A)); Assert.AreEqual(new Vector3(6, 4, 0), stamp[1].GleamAt, "kesik");
                p.rectTransform.sizeDelta = new Vector2(380, 178); Near("FFFFFF", .035f, 124, Shapes(row).Single().A, "kısa kartta", 178);
            });
        }

        /// <summary>Tuş başlığı: #1B1F22, r 3; çerçeve 1,2 px #5B6469, yolu ,6 içeride; gölgesiz, parlamasız, vidasız.</summary>
        [Test]
        public void Key_HasTheDesignsGeometry()
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 37.2f, 24); part.Kind = SteelPartGraphic.PartKind.Key;
                var s = Shapes(part).Single();
                AssertBox(s, 0, 0, 37.2f, 24, "tuş", 37.2f, 24);
                Assert.AreEqual(0f, s.Kind); Assert.AreEqual(3f, s.Radius); Assert.AreEqual(1.2f, s.EdgeOrSigma, 1e-5f); Assert.AreEqual(.6f, s.Inset, 1e-5f);
                CollectionAssert.AreEqual(new[] { "1B1F22", "1B1F22", "5B6469" }, new[] { s.A, s.B, s.C }); Assert.AreEqual(Vector3.zero, s.GleamAt);
            });
        }

        /// <summary>
        /// EMRİ İLET: parıltı gölge şekli (σ 11, kaymasız, rgba(61,214,140,.45), zeminden açık karışır); gövde r 7, #46DD95 → #1FA868, çerçeve 2 px
        /// #0E5A36, yolu 1 içeride; panelin yerinde ve boyunda dört koyu yeşil vida.
        /// </summary>
        [Test]
        public void Go_HasTheDesignsGeometry()
        {
            WithPanel((_, canvas) =>
            {
                var part = New<SteelPartGraphic>(canvas.transform, 272, 88); part.Kind = SteelPartGraphic.PartKind.Go;
                var s = Shapes(part); Assert.AreEqual(6, s.Count);
                AssertBox(s[0], 0, 0, 272, 88, "parıltı", 272, 88);
                Assert.AreEqual(1f, s[0].Kind); Assert.AreEqual(7f, s[0].Radius); Assert.AreEqual(11f, s[0].EdgeOrSigma); Assert.AreEqual(1f, s[0].Inset, "parıltı imi"); Assert.AreEqual("3DD68C", s[0].A); Assert.AreEqual(.45f, s[0].Alpha, 3e-3f);
                AssertBox(s[1], 0, 0, 272, 88, "gövde", 272, 88);
                Assert.AreEqual(0f, s[1].Kind); Assert.AreEqual(7f, s[1].Radius); Assert.AreEqual(2f, s[1].EdgeOrSigma); Assert.AreEqual(1f, s[1].Inset); Assert.AreEqual(Vector3.zero, s[1].GleamAt, "parlama çizgisi yok");
                CollectionAssert.AreEqual(new[] { "46DD95", "1FA868", "0E5A36" }, new[] { s[1].A, s[1].B, s[1].C });
                var at = new[] { new Vector2(9, 9), new Vector2(263, 9), new Vector2(9, 79), new Vector2(263, 79) };
                for (int i = 0; i < 4; i++)
                {
                    var v = s[2 + i]; AssertBox(v, at[i].x - 3.6f, at[i].y - 3.6f, 7.2f, 7.2f, "vida " + i, 272, 88);
                    Assert.AreEqual(2f, v.Kind); Assert.AreEqual("0E5A36", v.A); Assert.AreEqual("062416", v.B, "yarık: #0E5A36 × 0,4");
                }
            });
        }

        /// <summary>Yeşil düğmenin üstünde Enter'in çerçevesi (ui7.js strokeRect; Ek5-E7): 1,6 px, yolu kutunun kenarında, keskin köşeli; #06271A %75, düğmenin o
        /// yükseklikteki yeşiline karışmış opak renk (Enter sağ üstteyken daha açık).</summary>
        [Test]
        public void GoKey_BlendsIntoTheGreenUnderIt()
        {
            WithPanel((_, canvas) =>
            {
                var go = New<SteelPartGraphic>(canvas.transform, 272, 88); go.Kind = SteelPartGraphic.PartKind.Go;
                var key = New<SteelPartGraphic>(go.transform, 56, 24); key.Kind = SteelPartGraphic.PartKind.GoKey; var r = key.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
                foreach (float y in new[] { 36f, 10f })
                {
                    r.anchoredPosition = new Vector2(196, -y); key.SetVerticesDirty(); var s = Shapes(key).Single();
                    Assert.AreEqual((3f, 0f, 1.6f, 0f, 1f), (s.Kind, s.Radius, s.EdgeOrSigma, s.Inset, s.Alpha)); Assert.AreEqual(new Vector2(28, 12), s.Half); Assert.AreEqual(Vector3.zero, s.GleamAt, "düz çizgi");
                    var green = Vector3.Lerp(Rgb("46DD95"), Rgb("1FA868"), (y + 12) / 88); Assert.Less(Vector3.Distance(Vector3.Lerp(green, Rgb("06271A"), .75f), Rgb(s.A)), 1.5f, "y " + y + " " + s.A);
                }
            });
        }

        /// <summary>Tek malzeme ve doku (birlikte çizilebilir), maskede de ortak; panel tuvalin kanallarını açar; malzemede panel değeri yok.</summary>
        [Test]
        public void Panels_ShareOneMaterial_AndOpenTheCanvasChannels()
        {
            WithPanel((p, canvas) =>
            {
                var q = New(canvas.transform); q.Selected = true; q.Strip = SteelPanelGraphic.StripKind.Guide;
                foreach (SteelPartGraphic.PartKind kind in Enum.GetValues(typeof(SteelPartGraphic.PartKind)))
                {
                    var part = New<SteelPartGraphic>(canvas.transform, 26, 26); part.Kind = kind;
                    Assert.AreSame(p.materialForRendering, part.materialForRendering, kind + ": panelle aynı malzeme"); Assert.AreSame(p.mainTexture, part.mainTexture);
                }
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
                for (int i = 0; i < 3; i++) { p.Selected = false; p.Screws = true; p.Strip = SteelPanelGraphic.StripKind.None; Canvas.ForceUpdateCanvases(); }
                Assert.AreEqual(0, dirty, "değişmeyen panel");
                p.Selected = true; p.Screws = false; p.Strip = SteelPanelGraphic.StripKind.Alert; Assert.AreEqual(3, dirty, "her değişiklik bir kez");
                var part = New<SteelPartGraphic>(p.transform, 26, 26); Canvas.ForceUpdateCanvases();
                dirty = 0; part.RegisterDirtyVerticesCallback(() => dirty++);
                part.Kind = SteelPartGraphic.PartKind.Key; Assert.AreEqual(0, dirty, "aynı tür"); part.Kind = SteelPartGraphic.PartKind.CellLast; Assert.AreEqual(1, dirty, "yeni tür");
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
        /// Çizilmiş panel, tasarımın tuvalinin vereceği renkte (koyu masa ve açık plaka üstünde): çerçeve, parlama, geçişin ortası, vida,
        /// şerit ve gölge. Tuval sRGB'de karıştırır; gölgenin doğrusal üssü iki zeminde de 6 düzeyi aşmaz.
        /// </summary>
        [TestCase(0x13, 0x15, 0x17)]
        [TestCase(0xDA, 0xDC, 0xD7)]
        public void Drawing_MatchesTheDesignsCanvas(int r, int g, int b)
        {
            Drawn(new Color32((byte)r, (byte)g, (byte)b, 255), canvas => { var p = New(canvas); p.Strip = SteelPanelGraphic.StripKind.Guide; return p; }, at =>
            {
                void Near(int x, int y, Vector3 want, float tolerance, string what) => AssertNear(at(x, y), want, tolerance, what);
                Vector3 Steel(int y) => Vector3.Lerp(new Vector3(0x33, 0x39, 0x3D), new Vector3(0x25, 0x29, 0x2C), (y + .5f) / H);
                var frame = new Vector3(0x4C, 0x55, 0x5A); var yellow = new Vector3(0xF5, 0xD6, 0x46);
                Near(W / 2, 0, frame, 1.5f, "çerçeve"); Near(W / 2, 1, (frame + Steel(1)) / 2, 1.5f, "çerçevenin yarım pikseli");
                Near(W / 2, 2, Steel(2) * .92f + Vector3.one * 255 * .08f, 1.5f, "parlama"); Near(W / 2, 3, Steel(3), 1.5f, "parlamanın altı");
                foreach (int y in new[] { 20, H / 2, H - 20 }) Near(W / 2, y, Steel(y), 1.5f, "geçiş y " + y);
                Near(W - 11, 7, new Vector3(0x6B, 0x73, 0x78), 1.5f, "vida");
                Near(2, H / 2, yellow, 1.5f, "şerit"); Near(5, H / 2, Steel(H / 2), 1.5f, "şeridin sağı"); Near(0, 7, frame, 1.5f, "şeridin üstü");
                // Gölge: σ 8, 5 px aşağı; kenarların ortasında tek boyutlu Gauss
                var ground = new Vector3(r, g, b);
                float Fall(float d) => .55f * (1 - Phi(d / 8));
                foreach (int d in new[] { 0, 4, 9, 15 }) Near(W / 2, H + d, ground * (1 - Fall(d + .5f - 5)), 6, "alttaki gölge " + d);
                foreach (int d in new[] { 0, 4, 9 }) Near(W + d, H / 2, ground * (1 - Fall(d + .5f)), 6, "sağdaki gölge " + d);
                Near(-38, H / 2, ground, 1.5f, "gölgenin dışı");
            });
        }

        /// <summary>
        /// Son tur hücresinin kesik çizgisi R01 karesindeki yerlerinde (26 px kutu, (310; 86)): üst kenarın solundan başlar, saat yönünde 5 dolu 4 boş
        /// yürür. Karede dört kenarın tam dolu ve tam boş pikselleri; bir pikselde en çok
        /// ,05 px'lik kayma payı.
        /// </summary>
        [Test]
        public void DashedCell_IsDrawnWhereTheDesignDrawsIt()
        {
            Color32 ground = new Color32(0x2B, 0x2F, 0x32, 255);
            Drawn(ground, canvas => { var p = New<SteelPartGraphic>(canvas, 26, 26); p.Kind = SteelPartGraphic.PartKind.CellLast; return p; }, at =>
            {
                void Run(string side, Func<int, (int x, int y)> pixel, int[] full, int[] empty)
                {
                    foreach (int i in full) { var (x, y) = pixel(i); AssertNear(at(x, y), new Vector3(0xEF, 0x4B, 0x3C), 10, side + " dolu " + i); }
                    foreach (int i in empty) { var (x, y) = pixel(i); AssertNear(at(x, y), new Vector3(0x2B, 0x2F, 0x32), 10, side + " boş " + i); }
                }
                foreach (int line in new[] { 0, 1 })
                {
                    Run("üst", i => (i, line), new[] { 4, 5, 6, 7, 8, 13, 14, 15, 16, 17 }, new[] { 9, 10, 11, 12, 18, 19, 20, 21 });
                    Run("sağ", i => (25 - line, i), new[] { 9, 10, 11, 12, 18, 19, 20, 21 }, new[] { 5, 6, 7, 14, 15, 16 });
                    Run("alt", i => (i, 25 - line), new[] { 9, 10, 11, 12, 18, 19, 20, 21 }, new[] { 5, 6, 7, 14, 15, 16, 23 });
                    Run("sol", i => (line, i), new[] { 4, 5, 6, 7, 13, 14, 15, 16 }, new[] { 9, 10, 11, 18, 19, 20 });
                }
                AssertNear(at(13, 13), new Vector3(0x2B, 0x2F, 0x32), 1.5f, "içi boş");
            });
        }

        /// <summary>Geçmiş tur, tuş başlığı ve yeşil düğme çizilmiş hâliyle: köşe, çerçeve, dolgu; düğmenin parıltısı koyu masada yeşile açar.</summary>
        [Test]
        public void Parts_AreDrawnInTheDesignsColours()
        {
            Color32 ground = new Color32(0x09, 0x09, 0x09, 255); var edge = new Vector3(0x0E, 0x5A, 0x36);
            Drawn(ground, canvas => { var p = New<SteelPartGraphic>(canvas, 26, 26); p.Kind = SteelPartGraphic.PartKind.CellPast; return p; }, at =>
            {
                foreach (int i in new[] { 0, 1, 13, 25 }) { AssertNear(at(i, 0), new Vector3(0x5D, 0x67, 0x6C), 1.5f, "geçmiş, üst " + i); AssertNear(at(0, i), new Vector3(0x5D, 0x67, 0x6C), 1.5f, "geçmiş, sol " + i); }
                AssertNear(at(13, 13), new Vector3(9, 9, 9), 1.5f, "geçmişin içi boş"); AssertNear(at(-1, -1), new Vector3(9, 9, 9), 1.5f, "keskin köşe taşmaz");
            });
            Drawn(ground, canvas => { var p = New<SteelPartGraphic>(canvas, 24, 24); p.Kind = SteelPartGraphic.PartKind.Key; return p; }, at =>
            {
                AssertNear(at(12, 0), new Vector3(0x5B, 0x64, 0x69), 1.5f, "tuşun çerçevesi"); AssertNear(at(12, 12), new Vector3(0x1B, 0x1F, 0x22), 1.5f, "tuşun içi");
            });
            Drawn(ground, canvas => { var p = New<SteelPartGraphic>(canvas, W, H); p.Kind = SteelPartGraphic.PartKind.Go; return p; }, at =>
            {
                AssertNear(at(W / 2, 0), edge, 1.5f, "düğmenin çerçevesi"); AssertNear(at(W / 2, 1), edge, 1.5f, "çerçeve 2 px");
                foreach (int y in new[] { 4, H / 2, H - 5 }) AssertNear(at(W / 2, y), Vector3.Lerp(new Vector3(0x46, 0xDD, 0x95), new Vector3(0x1F, 0xA8, 0x68), (y + .5f) / H), 1.5f, "geçiş y " + y);
                AssertNear(at(W - 11, 7), edge, 1.5f, "düğmenin vidası");
                // Parıltı: kenarın ortasında α ,45 × (1 − Φ(d / 11)); tuvalin renginden en çok 12 düzey (üs masa ile çelik arasında ortalanmış)
                foreach (int d in new[] { 2, 8, 16 }) AssertNear(at(W / 2, -1 - d), Vector3.Lerp(new Vector3(9, 9, 9), new Vector3(0x3D, 0xD6, 0x8C), .45f * (1 - Phi((d + .5f) / 11))), 12, "parıltı " + d);
                Assert.Greater(at(W / 2, -3).g, at(W / 2, -17).g, "parıltı uzaklaştıkça söner");
            });
        }

        /// <summary>Evre çipi ve çubuk çizilmiş hâliyle: dolgu ve çerçeve çeliğin üstünde; baklavanın dört ucu (yarı köşegen 7,07 px), karenin ve dairenin
        /// kenarı; çubuk verilen renkte.</summary>
        [Test]
        public void ChipAndTurnMark_AreDrawnInTheDesignsColours()
        {
            SteelPartGraphic Put(Transform canvas, SteelPartGraphic.PartKind kind, float w, float h, out SteelPanelGraphic panel)
            {
                panel = New(canvas); panel.Screws = false; var p = New<SteelPartGraphic>(panel.transform, w, h); p.Kind = kind;
                var r = p.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(30, -14); return p;
            }
            foreach (var (kind, ink, fill, alpha, tip, corner) in new[]
                     {
                         (SteelPartGraphic.PartKind.ChipYours, "3DD68C", "3DD68C", .12f, false, false), (SteelPartGraphic.PartKind.ChipMachines, "EF4B3C", "EF4B3C", .12f, true, false),
                         (SteelPartGraphic.PartKind.ChipLast, "EF4B3C", "EF4B3C", .22f, true, false), (SteelPartGraphic.PartKind.ChipOver, "AEB8BC", "FFFFFF", .05f, false, true),
                     })
                Drawn(new Color32(9, 9, 9, 255), canvas => { Put(canvas, kind, 149, 30, out var panel); return panel; }, at =>
                {
                    Vector3 Fill(int y) => ChipFill(fill, alpha, y + .5f, H);
                    foreach (int y in new[] { 18, 29, 41 }) AssertNear(at(130, y), Fill(y), 2, kind + " dolgusu y " + y);
                    AssertNear(at(100, 14), Rgb(ink), 1.5f, kind + " çerçevesi"); AssertNear(at(30, 29), Rgb(ink), 1.5f, kind + " sol çerçevesi");
                    AssertNear(at(48, 29), Rgb(ink), 1.5f, kind + " işaretin ortası");
                    AssertNear(at(48, 23), tip ? Rgb(ink) : Fill(23), 2, kind + " yalnız baklava yukarı 5 px'i geçer"); AssertNear(at(53, 29), tip ? Rgb(ink) : Fill(29), 2, kind + " ve sağa");
                    AssertNear(at(43, 24), corner ? Rgb(ink) : Fill(24), 2, kind + " yalnız karenin köşesi dolu"); AssertNear(at(39, 29), Fill(29), 2, kind + " işaretin solu");
                });
            Drawn(new Color32(9, 9, 9, 255), canvas => { Put(canvas, SteelPartGraphic.PartKind.TurnMark, 22, 5, out var panel).color = new Color32(0x9B, 0x6B, 0xE6, 255); return panel; }, at =>
            {
                foreach (int y in new[] { 14, 16, 18 }) AssertNear(at(40, y), Rgb("9B6BE6"), 2, "çubuk y " + y);
                AssertNear(at(40, 20), ChipFill("000000", 0, 20.5f, H), 2, "çubuğun altı çelik");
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
