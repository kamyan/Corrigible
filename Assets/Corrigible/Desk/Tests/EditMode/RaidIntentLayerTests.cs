using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Kind = Corrigible.Game.Raid.RaidIntentLayer.Kind;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-D3: niyet okları (PROMPT_rev6_ek5.md §3.6; tasarımın <c>sr7.js</c> ve <c>sa8.js</c> intent()'i). Beklenen sayılar tasarımın
    /// çiziminden elle yazılıdır; sahnedeki değerlerin token'larla eşliği <c>RaidLabelFocusTests</c>'te. Katman 1920 × 1080 bir hedefe bakan
    /// kamerayla sahnesiz kurulur; türlerin tahtadaki yolu Baskin sahnesinde. Boş sahne açıkken koşar.
    /// </summary>
    public class RaidIntentLayerTests
    {
        const string Red = "EF4B3C", Brown = "854005", White = "FFFFFF", Blue = "6FA6FF", Yellow = "F5D646", Ribbon = "E8402E", Cream = "F4EAD8";
        static readonly Vector3 From = new Vector3(2.5f, 0, 2.5f), To = new Vector3(5.5f, 0, 4.5f);

        /// <summary>Tahtanın kamerası (45° / 45°, 114,905 px/birim) ve ekran katmanı; kendi değerleriyle (tasarımın değerleri).</summary>
        static void WithLayer(Action<RaidIntentLayer, Camera> body)
        {
            var rt = new RenderTexture(1920, 1080, 16);
            var camera = new GameObject("Niyet kamerası").AddComponent<Camera>();
            var canvas = new GameObject("Niyet tuvali", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                camera.targetTexture = rt; camera.orthographic = true; camera.orthographicSize = 540 / 114.905f;
                camera.transform.rotation = Quaternion.Euler(45, 45, 0); camera.transform.position = new Vector3(4, 0, 4) - camera.transform.forward * 20;
                var layer = new GameObject("Niyet", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RaidIntentLayer>();
                layer.transform.SetParent(canvas.transform, false);
                var r = layer.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero;
                layer.Bind(camera);
                body(layer, camera);
            }
            finally { camera.targetTexture = null; Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject); Object.DestroyImmediate(rt); }
        }

        static RaidIntentLayer.Arrow Arrow(Kind kind, float curve = 0) => new RaidIntentLayer.Arrow { Kind = kind, From = From, To = To, Curve = curve };

        /// <summary>Dünya noktasının katmandaki yeri (tuvalin ölçeği 1 px = 1 birim).</summary>
        static Vector2 At(RaidIntentLayer layer, Camera camera, Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer.rectTransform, camera.WorldToScreenPoint(world), null, out var p);
            return p;
        }

        static List<(string ink, float alpha, Vector2 at)> Mesh(RaidIntentLayer layer)
        {
            using (var vh = new VertexHelper())
            {
                typeof(RaidIntentLayer).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null).Invoke(layer, new object[] { vh });
                var list = new List<(string, float, Vector2)>();
                var v = default(UIVertex);
                for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); list.Add((ColorUtility.ToHtmlStringRGB(v.color), v.color.a / 255f, v.position)); }
                return list;
            }
        }

        /// <summary>Bir rengin dolu köşeleri (yumuşatılan kenarın dışı α 0'dır).</summary>
        static Vector2[] Solid(List<(string ink, float alpha, Vector2 at)> mesh, string ink) => mesh.Where(v => v.ink == ink && v.alpha > 0).Select(v => v.at).ToArray();
        static float[] Alphas(List<(string ink, float alpha, Vector2 at)> mesh, string ink) => mesh.Where(v => v.ink == ink && v.alpha > 0).Select(v => v.alpha).Distinct().ToArray();
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Ucun üçgeni: tepesi yolun sonundan <paramref name="lead"/> px ileride, kenarı <paramref name="size"/> px, yarı açısı 0,42.</summary>
        static void AssertHead(Vector2[] solid, Vector2 end, Vector2 dir, float lead, float size, string what)
        {
            var side = new Vector2(-dir.y, dir.x);
            foreach (var corner in new[] { end + dir * lead, end + dir * (lead - size * Mathf.Cos(0.42f)) + side * (size * Mathf.Sin(0.42f)), end + dir * (lead - size * Mathf.Cos(0.42f)) - side * (size * Mathf.Sin(0.42f)) })
                Assert.Less(solid.Min(p => (p - corner).magnitude), 0.51f, what + ": köşe " + corner);
            Assert.AreEqual(lead, solid.Max(p => Vector2.Dot(p - end, dir)), 0.51f, what + ": tepe");
        }

        static void AssertStroke(Vector2[] solid, List<Vector2> path, Vector2 dir, float width, string what)
        {
            // Yarım piksel yumuşatma: dolu kenar yarım kalınlıktan 0,5 px içeride
            var mid = solid.Where(p => Vector2.Dot(p - path[0], dir) < 1 && Vector2.Dot(p - path[0], dir) > -width).ToArray();
            Assert.AreEqual(width / 2 - 0.5f, mid.Max(p => Mathf.Abs(Cross(dir, p - path[0]))), 0.02f, what + " kalınlığı");
        }

        [Test]
        public void Path_IsTrimmedAndCurvedLikeTheDesign()
        {
            WithLayer((layer, camera) =>
            {
                var a = At(layer, camera, From + Vector3.up * 0.34f); var b = At(layer, camera, To + Vector3.up * 0.06f);
                Assert.AreEqual(0.34f * 81.25f, (a - At(layer, camera, From)).magnitude, 0.05f, "başlangıç makinenin 0,34 birim üstünde (ölçek 1)");
                // Düz ok: baştan 30, sondan 14 px
                int i = layer.Add(Arrow(Kind.Shield));
                var line = layer.Path(i);
                Assert.AreEqual(2, line.Count);
                Assert.AreEqual(30, (line[0] - a).magnitude, 0.05f, "baştan kısaltma"); Assert.AreEqual(14, (line[1] - b).magnitude, 0.05f, "sondan kısaltma");
                Assert.AreEqual(0, Cross((b - a).normalized, line[0] - a), 0.05f, "doğrunun üstünde");
                // Eğri: kontrol noktası ortanın kavis × 80 px üstü, 24 parça
                foreach (float curve in new[] { 0.5f, 2.4f })
                {
                    var pts = layer.Path(layer.Add(Arrow(Kind.Shield, curve)));
                    var m = (a + b) / 2 + Vector2.up * (curve * 80);
                    var whole = Enumerable.Range(0, 25).Select(k => k / 24f).Select(t => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * m + t * t * b).ToList();
                    foreach (var p in pts.Skip(1).Take(pts.Count - 2)) Assert.Less(whole.Min(q => (q - p).magnitude), 0.02f, curve + ": ara noktalar 24 parçalı Bezier'de");
                    float Length(IReadOnlyList<Vector2> r) => Enumerable.Range(1, r.Count - 1).Sum(k => (r[k] - r[k - 1]).magnitude);
                    Assert.AreEqual(Length(whole) - 44, Length(pts), 0.05f, curve + ": yol boyunca 30 + 14 px kısa");
                    Assert.AreEqual(curve * 40, whole[12].y - ((a + b) / 2).y, 0.02f); Assert.Less(pts.Min(p => (p - whole[12]).magnitude), 0.02f, curve + ": tepe noktası yolda (" + curve * 40 + " px)");
                }
                // Nokta hedef (telsiz istasyonu, R10): 0,3 birim yukarıda biter
                var relay = Arrow(Kind.Shield); relay.Point = true;
                Assert.AreEqual(14, (layer.Path(layer.Add(relay))[1] - At(layer, camera, To + Vector3.up * 0.3f)).magnitude, 0.05f, "nokta hedef");
            });
        }

        [Test]
        public void Shield_IsWhiteUnderBrown_WithASingleHead()
        {
            WithLayer((layer, camera) =>
            {
                int i = layer.Add(Arrow(Kind.Shield));
                var path = layer.Path(i); var dir = (path[1] - path[0]).normalized;
                var mesh = Mesh(layer);
                CollectionAssert.AreEqual(new[] { White, Brown }, mesh.Select(v => v.ink).Distinct(), "altlık önce, çizgi ve uç üstünde");
                CollectionAssert.AreEqual(new[] { 0.92f }, Alphas(mesh, White).Select(a => Mathf.Round(a * 100) / 100)); CollectionAssert.AreEqual(new[] { 1f }, Alphas(mesh, Brown));
                AssertStroke(Solid(mesh, White), path, dir, 10, "altlık"); AssertStroke(Solid(mesh, Brown), path, dir, 5.5f, "çizgi");
                AssertHead(Solid(mesh, Brown), path[1], dir, 11, 22, "uç");
                Assert.Less(Solid(mesh, White).Max(p => Vector2.Dot(p - path[1], dir)), 5.01f, "altlığın ucu yok");
                Assert.IsTrue(Uv(layer).All(u => u.w == 0), "akış şeridi yalnız saldırıda ve itmede");
            });
        }

        // ------------------------------------------------------------------ SonSalter_BaskinYenileme §4 · şerit ok
        /// <summary>Katmanın köşelerinin uv0'ı (şeridin gövdesinde baştan px, kesitte −1..1, boy, 1).</summary>
        static List<Vector4> Uv(RaidIntentLayer layer)
        {
            using (var vh = new VertexHelper())
            {
                typeof(RaidIntentLayer).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null).Invoke(layer, new object[] { vh });
                var list = new List<Vector4>(); var v = default(UIVertex);
                for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); list.Add(v.uv0); }
                return list;
            }
        }

        /// <summary>Saldırı: hedefe açılan kırmızı gövde (akış bilgisi uv0'da) ve krem kenarlı tek uç. Düz ok zemine yatık, havadan inen tam genişlikte.</summary>
        [Test]
        public void Attack_IsAFlowingRibbon_WideningToItsHead()
        {
            WithLayer((layer, camera) =>
            {
                foreach (var (curve, wide) in new[] { (0f, 0.68f), (2.4f, 1f) })
                {
                    layer.Clear();
                    var path = layer.Path(layer.Add(Arrow(Kind.Attack, curve)));
                    var mesh = Mesh(layer); var uv = Uv(layer);
                    CollectionAssert.AreEqual(new[] { Ribbon, Cream }, mesh.Select(v => v.ink).Distinct(), curve + ": gövde, krem uç, içinde kırmızı");
                    var body = Enumerable.Range(0, mesh.Count).Where(k => uv[k].w == 1).ToArray();
                    Assert.IsTrue(body.All(k => mesh[k].ink == Ribbon), "gövde kırmızı"); Assert.Greater(mesh.Count, body.Length, "uçta akış yok");
                    float length = uv[body[0]].z;
                    Assert.AreEqual(0, body.Min(k => uv[k].x), 1e-3f); Assert.AreEqual(length, body.Max(k => uv[k].x), 1e-2f, "baştan px");
                    CollectionAssert.AreEquivalent(new[] { -1f, 1f }, body.Select(k => uv[k].y).Distinct());
                    float Wide(float at) { var ends = body.Where(k => Mathf.Abs(uv[k].x - at) < 1e-2f).ToArray(); return (mesh[ends[0]].at - mesh[ends[1]].at).magnitude / 2 - 0.5f; }
                    Assert.AreEqual(5.4f * wide, Wide(0), 0.05f, curve + ": başta"); Assert.AreEqual(12 * wide, Wide(length), 0.05f, curve + ": uçta");
                    var tip = path[path.Count - 1];
                    Assert.Less(Solid(mesh, Cream).Min(p => (p - tip).magnitude), 7, curve + ": krem ucun tepesi yolun sonunda");
                }
                // Kısaltma: baştan ve sondan 50 px; komşu karede ikisi birlikte küçülür, ok 40 px'ten kısa kalmaz
                var a = At(layer, camera, From + Vector3.up * 0.06f); var b = At(layer, camera, To + Vector3.up * 0.06f);
                var line = layer.Path(layer.Add(Arrow(Kind.Attack)));
                Assert.AreEqual(50, (line[0] - a).magnitude, 0.05f, "baştan"); Assert.AreEqual(50, (line[1] - b).magnitude, 0.05f, "sondan");
                var near = Arrow(Kind.Attack); near.To = near.From + Vector3.right;
                var shortLine = layer.Path(layer.Add(near));
                Assert.GreaterOrEqual((shortLine[1] - shortLine[0]).magnitude, 39.9f, "komşu karede");
                // Telsiz istasyonu: havadan inen ok gövdesinde biter, düz ok kare kısaltmasıyla
                var relay = Arrow(Kind.Attack, 2.4f); relay.Point = true;
                var drop = layer.Path(layer.Add(relay));
                Assert.AreEqual(0, (drop[drop.Count - 1] - At(layer, camera, To + Vector3.up * 0.61f)).magnitude, 0.05f, "istasyonun gövdesi");
            });
        }

        /// <summary>Yeteneğin itmesi: aynı şerit, mavi; kural okları gibi grubuyla silinir.</summary>
        [Test]
        public void Push_IsABlueRibbon_ClearedWithItsGroup()
        {
            WithLayer((layer, camera) =>
            {
                layer.AddRule(new RaidIntentLayer.RuleArrow { Shape = RaidIntentLayer.RuleShape.Push, Group = 1, From = From, To = From + Vector3.right });
                CollectionAssert.AreEqual(new[] { "2F8FE0", Cream }, Mesh(layer).Select(v => v.ink).Distinct());
                Assert.IsTrue(Uv(layer).Any(u => u.w == 1), "akar");
                layer.ClearRules(1);
                Assert.IsEmpty(Mesh(layer));
            });
        }

        // ------------------------------------------------------------------ Ek5-G6 · kural okları (sa8.js rArrow / arc, astates8.js A10B, A11, A12)
        const string Lane = "2C6E73";
        static readonly Color LaneInk = new Color(0x2C / 255f, 0x6E / 255f, 0x73 / 255f);

        static RaidRuleStyle.PathStyle RuleArrowStyle() => new RaidRuleStyle.PathStyle
        {
            Height = 0.03f, TrimStart = 20, TrimEnd = 16, UnderPixels = 14, LinePixels = 8, Under = new Color(1, 1, 1, .95f),
            HeadPixels = new Vector2(33, 25), HeadLead = new Vector2(13, 10), DashOn = 14, DashOff = 9,
        };

        static RaidIntentLayer.RuleArrow Rule(RaidIntentLayer.RuleShape shape, RaidRuleStyle.PathStyle path, bool dashed = false, int group = 0) =>
            new RaidIntentLayer.RuleArrow { Shape = shape, Group = group, From = From, To = To, Mark = LaneInk, Path = path, Dashed = dashed };

        /// <summary>Düz kural oku: uçlar 0,03 yükseklikte, baştan 20 sondan 16 px kısa; altlık beyaz 14 α .95, şerit 8 şeridin renginde, iki uç
        /// (beyaz 33 öne 13 tam opak, şerit 25 öne 10). Kesikli (A10B) şerit 14 / 9 parçalara bölünür, altlık ve uçlar aynı.</summary>
        [Test]
        public void RuleArrow_TrimmedWhiteUnderLaneAndTwoHeads_DashedSplits()
        {
            WithLayer((layer, camera) =>
            {
                var style = RuleArrowStyle();
                layer.AddRule(Rule(RaidIntentLayer.RuleShape.Arrow, style));
                var path = layer.RulePath(0);
                var a = At(layer, camera, From + Vector3.up * 0.03f); var e = At(layer, camera, To + Vector3.up * 0.03f); var dir = (e - a).normalized;
                Assert.AreEqual(2, path.Count);
                Assert.Less((path[0] - (a + dir * 20)).magnitude, 0.05f, "baştan 20"); Assert.Less((path[1] - (e - dir * 16)).magnitude, 0.05f, "sondan 16");
                var mesh = Mesh(layer);
                CollectionAssert.AreEquivalent(new[] { White, Lane }, mesh.Select(v => v.ink).Distinct());
                CollectionAssert.AreEquivalent(new[] { 0.95f, 1f }, Alphas(mesh, White).Select(x => Mathf.Round(x * 100) / 100).Distinct(), "altlık α .95, beyaz uç tam opak");
                AssertStroke(Solid(mesh, White), path, dir, 14, "altlık"); AssertStroke(Solid(mesh, Lane), path, dir, 8, "şerit");
                AssertHead(Solid(mesh, Lane), path[1], dir, 10, 25, "şeridin ucu");
                Assert.AreEqual(13, Solid(mesh, White).Max(p => Vector2.Dot(p - path[1], dir)), 0.51f, "beyaz ucun tepesi");
                int solid = Solid(mesh, Lane).Length;

                layer.ClearRules(0);
                layer.AddRule(Rule(RaidIntentLayer.RuleShape.Arrow, style, dashed: true));
                var dashed = Mesh(layer);
                float length = (path[1] - path[0]).magnitude;
                // Kesik: her parça ayrı şerit, parçaların uçları yolun 0, 14, 23, 37 … px'inde; düz okta ara nokta yok
                bool Vertex(List<(string ink, float alpha, Vector2 at)> m, float d) => m.Any(v => v.ink == Lane && v.alpha > 0 && (v.at - (path[0] + dir * d)).magnitude < 0.05f);
                Assert.Greater(length, 46, "kurulum: ok en az iki kesik boyu");
                Assert.IsTrue(Vertex(dashed, 14) && Vertex(dashed, 23) && Vertex(dashed, 37), "14 px çizgi, 9 px boşluk");
                Assert.IsFalse(Vertex(dashed, 18.5f), "boşlukta parça ucu yok");
                Assert.IsFalse(Vertex(mesh, 14), "düz okta ara nokta yok");
                Assert.Greater(Solid(dashed, Lane).Length, solid, "kesik daha çok parça");
                AssertHead(Solid(dashed, Lane), path[1], dir, 10, 25, "kesikte uç");
            });
        }

        /// <summary>Kavis (A5): ikinci derece Bezier, kontrol iki ucun ortasının x'inde, yukarıdaki uçtan 50 px yukarıda, 40 parça; şerit hep
        /// kesik (16 / 10); uçların yönü sondan iki önceki noktadan (pts[n−3]).</summary>
        [Test]
        public void RuleArc_BulgesUpAndPointsAlongTheCurve()
        {
            WithLayer((layer, camera) =>
            {
                var style = new RaidRuleStyle.PathStyle
                {
                    Height = 0.5f, CurvePixels = 50, Segments = 40, UnderPixels = 11, LinePixels = 6, Under = new Color(1, 1, 1, .9f),
                    HeadPixels = new Vector2(28, 21), HeadLead = new Vector2(10, 7), DashOn = 16, DashOff = 10, HeadBack = 2,
                };
                layer.AddRule(Rule(RaidIntentLayer.RuleShape.Arc, style));
                var pts = layer.RulePath(0);
                var a = At(layer, camera, From + Vector3.up * 0.5f); var e = At(layer, camera, To + Vector3.up * 0.5f);
                var m = new Vector2((a.x + e.x) / 2, Mathf.Max(a.y, e.y) + 50);
                Assert.AreEqual(41, pts.Count);
                Assert.Less((pts[0] - a).magnitude, 0.05f); Assert.Less((pts[40] - e).magnitude, 0.05f, "kavis duraktan durağa, kırpmasız");
                Assert.Less((pts[20] - (0.25f * a + 0.5f * m + 0.25f * e)).magnitude, 0.05f, "orta nokta");
                Assert.Greater(pts.Max(p => p.y), Mathf.Max(a.y, e.y) + 5, "yukarı bombeli: yukarıdaki ucun da üstüne çıkar");
                var dir = (pts[40] - pts[38]).normalized;
                var mesh = Mesh(layer);
                // Ucun çevresi (kavisin başı ucun yönünde de ileride olabilir)
                AssertHead(Solid(mesh, Lane).Where(p => (p - pts[40]).magnitude < 30).ToArray(), pts[40], dir, 7, 21, "şeridin ucu kavisin yönünde");
                CollectionAssert.AreEquivalent(new[] { 0.9f, 1f }, Alphas(mesh, White).Select(x => Mathf.Round(x * 100) / 100).Distinct());
            });
        }

        /// <summary>Dönüş yayı (A12): merkezden 1,3 birim, ilk yönden sonrakine saat yönünde (Core'un kolu: K → D → G → B), iki uçtan 0,2 radyan
        /// bırakılır, 30 parça; yay 0,03 yükseklikte.</summary>
        [Test]
        public void RuleTurn_ClockwiseQuarterWithInsets()
        {
            WithLayer((layer, camera) =>
            {
                var style = new RaidRuleStyle.PathStyle
                {
                    Height = 0.03f, Radius = 1.3f, Inset = 0.2f, Segments = 30, UnderPixels = 12, LinePixels = 6.5f, Under = new Color(1, 1, 1, .95f),
                    HeadPixels = new Vector2(28, 21), HeadLead = new Vector2(9, 7), HeadBack = 2,
                };
                var c = new Vector3(4, 0, 4);
                var arm = new RaidIntentLayer.RuleArrow { Shape = RaidIntentLayer.RuleShape.Turn, Center = c, From = c + Vector3.forward, To = c + Vector3.right, Mark = LaneInk, Path = style };
                layer.AddRule(arm);
                var pts = layer.RulePath(0);
                Vector3 On(float t) => c + new Vector3(Mathf.Cos(t) * 1.3f, 0.03f, -Mathf.Sin(t) * 1.3f);
                Assert.AreEqual(31, pts.Count);
                Assert.Less((pts[0] - At(layer, camera, On(-Mathf.PI / 2 + 0.2f))).magnitude, 0.05f, "kuzeyden 0,2 radyan sonra");
                Assert.Less((pts[30] - At(layer, camera, On(-0.2f))).magnitude, 0.05f, "doğudan 0,2 radyan önce");
                Assert.Less((pts[15] - At(layer, camera, On(-Mathf.PI / 4))).magnitude, 0.05f, "kuzeydoğudan geçer (saat yönü)");
                // Doğudan kuzeye: saat yönünde dört çeyreğin üçü
                arm.From = c + Vector3.right; arm.To = c + Vector3.forward;
                layer.ClearRules(0); layer.AddRule(arm);
                Assert.Less((layer.RulePath(0)[15] - At(layer, camera, On(3 * Mathf.PI / 4))).magnitude, 0.05f, "güneybatıdan geçer");
            });
        }

        /// <summary>Kenar oku (A11): okun yerinden yönüne köşeli ok, yarı en 9, yarı boy 15, kalınlık 9; beyaz 6 px çevre altta, şerit dolgu
        /// üstte; gelecek turun oku soluk (niyetin soluk kuralı).</summary>
        [Test]
        public void RuleEdge_ChevronOutlinedAndFadedForNextTurn()
        {
            WithLayer((layer, camera) =>
            {
                var edge = new RaidRuleStyle.EdgeArrowStyle { HalfWidth = 9, HalfHeight = 15, Thickness = 9, OutlinePixels = 6, Outline = Color.white };
                var r = new RaidIntentLayer.RuleArrow { Shape = RaidIntentLayer.RuleShape.Edge, From = From, To = From + Vector3.right, Mark = LaneInk, Edge = edge };
                layer.AddRule(r);
                var pts = layer.RulePath(0);
                var dir = (pts[1] - pts[0]).normalized; var side = new Vector2(-dir.y, dir.x);
                var mesh = Mesh(layer);
                var fill = Solid(mesh, Lane);
                Assert.AreEqual(9, fill.Max(p => Vector2.Dot(p - pts[0], dir)), 0.51f, "tepe 9 px önde");
                Assert.AreEqual(-18, fill.Min(p => Vector2.Dot(p - pts[0], dir)), 0.51f, "arka uçlar 9 + 9 geride");
                Assert.AreEqual(15, fill.Max(p => Vector2.Dot(p - pts[0], side)), 0.51f, "yarı boy 15");
                Assert.AreEqual(9 + 2.5f, Solid(mesh, White).Max(p => Vector2.Dot(p - pts[0], dir)), 0.35f, "beyaz çevre 3 px dışarıda (yumuşatmanın yarısı içeride)");
                CollectionAssert.AreEqual(new[] { 1f }, Alphas(mesh, Lane));
                r.Faded = true; layer.ClearRules(0); layer.AddRule(r);
                Assert.IsTrue(Alphas(Mesh(layer), Lane).All(x => x < 0.6f && x > 0.2f), "gelecek turda soluk");
            });
        }

        /// <summary>Gruplar ayrı silinir (tahtada 0 olayın katmanı, 1 önizleme, 2 niyetin itmesi); niyet okları kural oklarına dokunmaz.</summary>
        [Test]
        public void RuleGroups_ClearSeparately()
        {
            WithLayer((layer, camera) =>
            {
                for (int g = 0; g < 3; g++) layer.AddRule(Rule(RaidIntentLayer.RuleShape.Arrow, RuleArrowStyle(), group: g));
                layer.Add(Arrow(Kind.Attack));
                layer.ClearRules(1);
                CollectionAssert.AreEqual(new[] { 0, 2 }, Enumerable.Range(0, layer.RuleCount).Select(i => layer.Rule(i).Group));
                layer.Clear();
                Assert.AreEqual(2, layer.RuleCount, "niyetlerin silinmesi kural oklarını silmez"); Assert.AreEqual(0, layer.Count);
            });
        }

        /// <summary>Oynamış niyet soluk ve çarpısız; iptalde ayrıca mavi kesik çarpı; sırası gelende sarı şerit ve parıltısı (tasarımda R04).</summary>
        [Test]
        public void FadedBeamAndCancel()
        {
            WithLayer((layer, camera) =>
            {
                var arrow = Arrow(Kind.Shield, 0.5f);
                int i = layer.Add(arrow);
                arrow.Faded = true; layer.Set(i, arrow);
                var mesh = Mesh(layer);
                CollectionAssert.AreEqual(new[] { White, Brown }, mesh.Select(v => v.ink).Distinct(), "uygulanmış niyet çarpısız");
                float white = Alphas(mesh, White).Single(), red = Alphas(mesh, Brown).Single();
                Assert.AreEqual(1 - Mathf.Pow(1 - 0.36f * 0.92f, 0.35f), white, 3e-3f, "soluk altlık");
                Assert.AreEqual(1 - Mathf.Pow(1 - 0.36f, 1.1f), red, 3e-3f, "soluk çizgi ve uç");
                // Tasarımın tuvali sRGB'de, oyun doğrusal karıştırır: ikisi R04'ün açık karesinde de robotun koyu halkasında da yakın (L*)
                float Linear(float c) => Mathf.LinearToGammaSpace(Mathf.Lerp(Mathf.GammaToLinearSpace(c), 1, white));
                float Light(Func<float, float> mix, Color32 floor)
                {
                    float y = 0.2126f * Mathf.GammaToLinearSpace(mix(floor.r / 255f)) + 0.7152f * Mathf.GammaToLinearSpace(mix(floor.g / 255f)) + 0.0722f * Mathf.GammaToLinearSpace(mix(floor.b / 255f));
                    return y > 0.008856f ? 116 * Mathf.Pow(y, 1 / 3f) - 16 : 903.3f * y;
                }
                foreach (var floor in new[] { new Color32(220, 219, 213, 255), new Color32(30, 24, 20, 255) })
                    Assert.AreEqual(Light(c => Mathf.Lerp(c, 1, 0.36f * 0.92f), floor), Light(Linear, floor), 6, "altlığın açıklığı, zemin " + floor);

                // Hedefte birim: yalnız uç kendi üssüyle (koyu tabanda; Ek5-D7a), çizgi ve altlık aynı
                arrow.OnUnit = true; layer.Set(i, arrow);
                var onUnit = Mesh(layer);
                Assert.AreEqual(white, Alphas(onUnit, White).Single(), 1e-6f, "altlık değişmez");
                var heads = Alphas(onUnit, Brown).ToList();
                Assert.AreEqual(2, heads.Count, "çizgi ve uç"); Assert.AreEqual(red, heads.Max(), 1e-6f, "çizgi değişmez");
                Assert.AreEqual(1 - Mathf.Pow(1 - 0.36f, 0.5f), heads.Min(), 3e-3f, "birimin üstündeki uç");
                arrow.OnUnit = false;

                arrow.Cancel = true; layer.Set(i, arrow);
                var path = layer.Path(i); var mid = path[path.Count / 2];
                mesh = Mesh(layer);
                var cross = Solid(mesh, Blue).Select(p => p - mid).ToArray();
                Assert.AreEqual(1, Alphas(mesh, Blue).Single(), "çarpı solmaz");
                float reach = 13 + 1.5f / Mathf.Sqrt(2);
                foreach (var v in new[] { cross.Max(p => p.x), -cross.Min(p => p.x), cross.Max(p => p.y), -cross.Min(p => p.y) }) Assert.AreEqual(reach, v, 0.9f, "kollar ±13 px (4 px kalın, yuvarlak uçlu)");
                // Kol 36,8 px: 5 px kesik, 3 px boşluk → beş kesik; boşluğun ortası kolun üstünde boş
                var arm = cross.Where(p => Mathf.Abs(p.x + p.y) < 0.05f).Select(p => (p - new Vector2(-13, 13)).magnitude).ToArray();
                foreach (float start in new[] { 0f, 8f, 16f, 24f, 32f }) Assert.Less(arm.Min(d => Mathf.Abs(d - start)), 0.05f, "kesik " + start);

                // Şerit de aynı kuralla soluk (gövde ve uç)
                int r = layer.Add(new RaidIntentLayer.Arrow { Kind = Kind.Attack, From = From, To = To, Faded = true });
                mesh = Mesh(layer);
                Assert.AreEqual(red, Alphas(mesh, Ribbon).Single(), 3e-3f, "soluk şerit"); Assert.AreEqual(red, Alphas(mesh, Cream).Single(), 3e-3f, "soluk şeridin kenarı");
                layer.Clear(); i = layer.Add(arrow);

                arrow.Cancel = arrow.Faded = false; arrow.Beam = true; layer.Set(i, arrow);
                mesh = Mesh(layer);
                CollectionAssert.AreEqual(new[] { Yellow, White, Brown }, mesh.Select(v => v.ink).Distinct(), "şerit okun altında");
                Assert.AreEqual(0.55f, Alphas(mesh, Yellow).Max(), 3e-3f, "şerit");
                var first = path[0]; var dir = (path[1] - path[0]).normalized; var side = new Vector2(-dir.y, dir.x);
                float Width(float alpha) => mesh.Where(v => v.ink == Yellow && Mathf.Abs(v.alpha - alpha) < 3e-3f && Mathf.Abs(Vector2.Dot(v.at - first, dir)) < 0.05f).Max(v => Mathf.Abs(Vector2.Dot(v.at - first, side)));
                Assert.AreEqual(9.5f, Width(0.55f), 0.02f, "şerit 20 px");
                // Parıltı: 16 px bulanıklık (σ 8), 0,8 × 0,55; şeridin kenarında yarısı, 34 px'te biter
                var glow = mesh.Where(v => v.ink == Yellow && v.alpha > 0 && v.alpha < 0.5f).ToList();
                Assert.AreEqual(1 - Mathf.Pow(1 - 0.44f * 0.79f, 0.5f), glow.Max(v => v.alpha), 0.02f, "parıltının ortası (üs 0,5; Ek5-D7a)");
                Assert.Less(mesh.Where(v => v.ink == Yellow).Max(v => path.Min(p => (p - v.at).magnitude)), 34.01f, "parıltının dışı");
            });
        }

        [Test]
        public void Copy_IsDottedAndInTheAir()
        {
            WithLayer((layer, camera) =>
            {
                foreach (float curve in new[] { 0, 0.5f })
                {
                    layer.Clear();
                    int i = layer.Add(Arrow(Kind.Copy, curve));
                    var path = layer.Path(i); var dots = layer.DotCentres(path);
                    float length = Enumerable.Range(1, path.Count - 1).Sum(k => (path[k] - path[k - 1]).magnitude);
                    Assert.AreEqual(Mathf.FloorToInt(length / 14) + 1, dots.Count, "yol boyunca 14 px'te bir");
                    Assert.AreEqual(path[0], dots[0], "ilk nokta yolun başında");
                    for (int k = 1; k < dots.Count; k++) Assert.AreEqual(14, (dots[k] - dots[k - 1]).magnitude, 0.5f, "adım " + k);
                    var mesh = Mesh(layer);
                    CollectionAssert.AreEqual(new[] { White, Brown }, mesh.Select(v => v.ink).Distinct(), "iki renk: beyaz halka, kahverengi iç");
                    foreach (var (ink, radius) in new[] { (White, 6f), (Brown, 3.8f) })
                    {
                        Assert.AreEqual(1, Alphas(mesh, ink).Single(), ink);
                        // Ucu ayır: noktaların çevresindeki dolu köşeler yarıçapın 0,5 px içinde
                        foreach (var d in dots.Take(dots.Count - 3))
                            Assert.AreEqual(radius - 0.5f, Solid(mesh, ink).Where(p => (p - d).magnitude < 7).Max(p => (p - d).magnitude), 0.02f, ink + " yarıçapı");
                    }
                    var end = path[path.Count - 1]; var dir = (end - path[path.Count - 2]).normalized;
                    AssertHead(Solid(mesh, White), end, dir, 12, 27, "beyaz uç"); AssertHead(Solid(mesh, Brown), end, dir, 10, 20, "kahverengi uç");
                }
                // Havada: baştaki nokta zeminden değil 0,34 birimden kalkar, uç 0,06'da
                var start = At(layer, camera, From + Vector3.up * 0.34f);
                layer.Clear();
                Assert.AreEqual(30, (layer.Path(layer.Add(Arrow(Kind.Copy)))[0] - start).magnitude, 0.05f);
                Assert.Greater((start - At(layer, camera, From)).magnitude, 27);
            });
        }

        [Test]
        public void Shield_IsBrown_InTheAttacksShape()
        {
            WithLayer((layer, camera) =>
            {
                int i = layer.Add(Arrow(Kind.Shield));
                var path = layer.Path(i); var dir = (path[1] - path[0]).normalized;
                var mesh = Mesh(layer);
                CollectionAssert.AreEqual(new[] { White, Brown }, mesh.Select(v => v.ink).Distinct(), "#854005");
                Assert.AreEqual(0.92f, Alphas(mesh, White).Single(), 3e-3f);
                AssertStroke(Solid(mesh, White), path, dir, 10, "altlık"); AssertStroke(Solid(mesh, Brown), path, dir, 5.5f, "çizgi");
                AssertHead(Solid(mesh, Brown), path[1], dir, 11, 22, "uç");
            });
        }

        /// <summary>Ek5-S23: yürüme katmanın türlerinde durur ama çizilmez.</summary>
        [Test]
        public void Move_IsNotDrawn()
        {
            WithLayer((layer, camera) =>
            {
                layer.Add(Arrow(Kind.Move));
                Assert.AreEqual(1, layer.Count); Assert.IsEmpty(Mesh(layer));
                layer.Add(Arrow(Kind.Attack));
                Assert.IsNotEmpty(Mesh(layer));
                layer.Hidden = true; Assert.IsEmpty(Mesh(layer), "sonuç kartında gizli");
            });
        }

        [Test]
        public void IntentKinds_PickTheArrowAndItsCurve()
        {
            foreach (var kind in new[] { "clone", "shield", "shoot", "melee", "lob", "lock", "flame", "ram", "frost", "pull", "thrust", "build" }) Assert.IsTrue(RaidBoard3D.OverlayKind(kind), kind);
            foreach (var kind in new[] { "seal", "repair", "blast" }) Assert.IsFalse(RaidBoard3D.OverlayKind(kind), kind + " 3B'de kalır");
            // Ek5-S111: montajcının kurması da kopya oku (tasarımın A12'si)
            Assert.AreEqual(Kind.Copy, RaidIntentLayer.KindOf("clone")); Assert.AreEqual(Kind.Copy, RaidIntentLayer.KindOf("build")); Assert.AreEqual(Kind.Shield, RaidIntentLayer.KindOf("shield"));
            foreach (var kind in new[] { "shoot", "melee", "lob", "lock", "flame", "ram", "frost", "pull", "thrust" }) Assert.AreEqual(Kind.Attack, RaidIntentLayer.KindOf(kind), kind);
            // SonSalter_BaskinYenileme (hedef/ekran_1): saldırı düz, yalnız havan aşırtır; kalkan dronunun yardımı komşu kareye düz (Ek5-S110)
            var look = new RaidIntentLayer.Look();
            foreach (var (kind, curve, near) in new[] { ("melee", 0f, 0f), ("shoot", 0f, 0f), ("shield", 0.5f, 0f), ("frost", 0f, 0f), ("thrust", 0f, 0f), ("lob", 2.4f, 2.4f), ("lock", 0f, 0f), ("flame", 0f, 0f),
                         ("ram", 0f, 0f), ("pull", 0f, 0f), ("clone", 0f, 0f), ("build", 0f, 0f) })
            { Assert.AreEqual(curve, look.CurveFor(kind, false), 1e-6f, kind); Assert.AreEqual(near, look.CurveFor(kind, true), 1e-6f, kind + ", komşu kare"); }
        }

        /// <summary>Tahtada: kalkan, kopya, montajcının kurması (hurdaya) ve atış ekran katmanında; 3B oku, ikinci çizgisi ve rozeti yok. Dron komşu kareye
        /// ve iki kare öteye düz atar. Onarım 3B'de, rozetiyle. Katman etiketlerin ve HUD'un altında (karartmanın 8'i Ek5-E12a'da).</summary>
        [Test]
        public void Board_DrawsShieldAndCopyOnTheScreenLayer()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            RaidBoard3D board = null;
            try
            {
                T One<T>() where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();
                var live = One<LiveRaidDataSource>(); board = One<RaidBoard3D>();
                var order = board.IntentLayer.canvas.rootCanvas;
                var labels = (Canvas)new SerializedObject(board).FindProperty("screenLabelCanvas").objectReferenceValue;
                Assert.AreEqual((RenderMode.ScreenSpaceOverlay, 9), (order.renderMode, order.sortingOrder), "oklar");
                Assert.AreEqual((RenderMode.ScreenSpaceOverlay, 10), (labels.renderMode, labels.sortingOrder), "etiketler");

                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityMovesTestKit.Floor(B); FacilityMovesTestKit.Plain(B); FacilityDeskKit.Calm(B);
                FacilityMovesTestKit.Park(B);
                // №1 niyetli; hedefi aynı hattaki №2 (far kare ötede), boş kare (kopya) ya da hurda (kurma)
                var pair = B.Units.Where(u => u.Side == 'e').Take(2).ToArray();
                var spot = Enumerable.Range(0, 64).Where(k => k % 8 > 0 && k % 8 < 6).First(k => Enumerable.Range(0, 3).All(d => Baskin.CellAt(B, k % 8 + d, k / 8) is var c && c.T == "floor" && c.O == null && Baskin.UnitAt(B, k % 8 + d, k / 8) == null));
                void Stage(string type, string kind, bool neighbour, int far = 1, bool scrap = false)
                {
                    foreach (var u in pair) { u.Dead = true; u.Intent = null; }
                    Baskin.CellAt(B, spot % 8 + 1, spot / 8).O = scrap ? new Baskin.Obj { K = "hurda", Hp = 1, Max = 1 } : null;
                    var a = pair[0]; a.Dead = false; a.Type = type; a.Hp = a.Max = 2; a.X = spot % 8; a.Y = spot / 8;
                    int dir = Enumerable.Range(0, 4).First(d => { a.Intent = new Baskin.Intent { Kind = kind, Dir = d, Range = 1 }; if (neighbour) { var b = pair[1]; b.Dead = false; b.Type = "bakim"; b.Max = 2; b.Hp = 1; b.X = a.X + far; b.Y = a.Y; }
                        var i = Baskin.Intents(B).Single(); return i.HasTarget && !i.TargetNone && i.TargetX == a.X + far && i.TargetY == a.Y; });
                    a.Intent.Dir = dir;
                    board.Build(B);
                    FacilityMovesTestKit.Republish(live);
                }
                Transform[] Shown(string name) => board.GetComponentsInChildren<Transform>(false).Concat(labels.GetComponentsInChildren<Transform>(false)).Where(t => t.name == name).ToArray();
                int Drawn(string name) => Shown(name).Count(t => t.GetComponent<MeshRenderer>() is { enabled: true });

                foreach (var (type, kind, expected, curve, far) in new[] { ("kalkan", "shield", Kind.Shield, 0f, 1), ("cogalt", "clone", Kind.Copy, 0f, 1), ("montaj", "build", Kind.Copy, 0f, 1),
                             ("dron", "shoot", Kind.Attack, 0f, 1), ("dron", "shoot", Kind.Attack, 0f, 2) })
                {
                    Stage(type, kind, kind == "shield" || kind == "shoot", far, kind == "build");
                    Assert.AreEqual(1, board.IntentLayer.Count, kind + ": ekran katmanında tek ok");
                    var arrow = board.IntentLayer[board.IntentOverlay[pair[0].Id]];
                    Assert.AreEqual((expected, curve, false), (arrow.Kind, arrow.Curve, arrow.Point), kind);
                    Assert.AreEqual(new Vector3(far, 0, 0), arrow.To - arrow.From, kind + ": makineden hedef kareye");
                    Assert.AreEqual(0, Drawn("Intent") + Drawn("Intent shadow") + Drawn("Intent extra"), kind + ": 3B ok, gölge ve ikinci çizgi çizilmez");
                    Assert.IsEmpty(Shown("Intent badge"), kind + ": rozet yok");
                }
                Stage("bakim", "repair", true);
                Assert.AreEqual(0, board.IntentLayer.Count, "onarım ekran katmanında değil");
                Assert.Greater(Drawn("Intent"), 0, "onarımın 3B oku çizilir"); Assert.IsNotEmpty(Shown("Intent badge"), "onarımın rozeti");
            }
            finally
            {
                board?.DesignLayer?.Release();
                var body = board != null && board.SteelBoard != null && board.SteelBoard.Body != null ? board.SteelBoard.Body.sharedMesh : null;
                if (body != null && !AssetDatabase.Contains(body)) Object.DestroyImmediate(body);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
