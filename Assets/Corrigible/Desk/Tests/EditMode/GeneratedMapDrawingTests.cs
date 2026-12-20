using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Üretilmiş haritanın çizimi (anahtar 1, harita aşama 2 · C3): hücre çokgenleri doğru bölgeye gider ve yıldız biçimli kalır,
    /// kırık kenar iki komşuda aynıdır, kıyı ve sınır zincirleri Core'un kenar listeleriyle birebir tutar; sahnede
    /// <see cref="LiberationMapLayer.RegionAt"/> hücre merkezlerinde doğru bölgeyi verir ve dünya haritasına dönüş sahnedeki
    /// veriyi geri getirir. Harita Core'dan doğrudan (<see cref="WorldMap.Generate"/>) alınır; anahtar asset'te değişmez.
    /// </summary>
    public class GeneratedMapDrawingTests
    {
        const string ScenePath = DeskSpriteManifest.Root + "/Scenes/DeskGame.unity";
        static readonly uint[] Seeds = { 79, 1, 2, 5, 13, 2024 };

        static GeneratedMapGeometry Geometry(uint seed)
        {
            return GeneratedMapRenderer.BuildGeometry(WorldMap.Generate(seed));
        }

        static float EdgeLength(MapCell c) => Vector2.Distance(new Vector2((float)c.X[0], (float)c.Y[0]), new Vector2((float)c.X[1], (float)c.Y[1]));

        [TestCaseSource(nameof(Seeds))]
        public void CellPolygons_GoToTheirRegion_AndStayStarShaped(uint seed)
        {
            var g = Geometry(seed);
            var map = g.Map;
            var probes = new Dictionary<string, RegionMeshGraphic>();
            try
            {
                foreach (var r in map.Regions)
                {
                    var polys = g.RegionPolygons[r.Id];
                    Assert.AreEqual(r.Cells.Count, polys.Length, r.Id + ": hücre başına bir çokgen");
                    for (int i = 0; i < polys.Length; i++)
                    {
                        var cell = map.Cells[r.Cells[i]];
                        var p = polys[i];
                        Assert.AreEqual(GeneratedMapGeometry.RingPoints + 1, p.Vertices.Length);
                        CollectionAssert.AreEqual(new[] { 0, GeneratedMapGeometry.RingPoints }, p.RingOffsets);
                        Assert.AreEqual(GeneratedMapGeometry.Center(cell), p.Vertices[GeneratedMapGeometry.RingPoints], "son köşe hücre merkezi");
                        CollectionAssert.AreEqual(g.CellRing(cell.Index), p.Vertices.Take(GeneratedMapGeometry.RingPoints));
                        // Yelpaze: bütün üçgenler aynı yönde ve alanlı (merkezden yıldız biçimli)
                        for (int t = 0; t + 2 < p.Triangles.Length; t += 3)
                        {
                            Vector2 a = p.Vertices[p.Triangles[t]], b = p.Vertices[p.Triangles[t + 1]], c = p.Vertices[p.Triangles[t + 2]];
                            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                            Assert.Greater(cross, 1f, seed + " hücre " + cell.Index + " üçgen " + t / 3 + ": yelpaze yönü bozuk");
                        }
                        foreach (var v in p.Vertices)
                        {
                            Assert.GreaterOrEqual(v.x, p.Bounds.x); Assert.LessOrEqual(v.x, p.Bounds.z);
                            Assert.GreaterOrEqual(v.y, p.Bounds.y); Assert.LessOrEqual(v.y, p.Bounds.w);
                        }
                    }
                    var probe = new GameObject("Ölçü " + r.Id, typeof(RectTransform)).AddComponent<RegionMeshGraphic>();
                    probe.SetPolygons(polys);
                    probes[r.Id] = probe;
                }
                // Her kara hücresinin merkezi yalnız kendi bölgesinde; deniz hücresinin merkezi hiçbir bölgede
                foreach (var c in map.Cells)
                {
                    var p = GeneratedMapGeometry.Center(c);
                    var owners = probes.Where(kv => kv.Value.ContainsMapPoint(p)).Select(kv => kv.Key).ToList();
                    if (c.Land) CollectionAssert.AreEqual(new[] { c.Region }, owners, seed + " hücre " + c.Index);
                    else CollectionAssert.IsEmpty(owners, seed + " deniz hücresi " + c.Index);
                }
            }
            finally { foreach (var p in probes.Values) Object.DestroyImmediate(p.gameObject); }
        }

        [TestCaseSource(nameof(Seeds))]
        public void BrokenEdges_AreSharedByBothNeighbours_AndStayWithinTheAmplitude(uint seed)
        {
            var g = Geometry(seed);
            var map = g.Map;
            int shared = 0;
            float widest = 0;
            foreach (var c in map.Cells)
            {
                if (!c.Land) continue;
                for (int k = 0; k < 6; k++)
                {
                    var edge = g.EdgePath(c.Index, k);
                    Assert.AreEqual(GeneratedMapGeometry.EdgeSteps + 2, edge.Count);
                    // Halkada aynı noktalar aynı sırada
                    for (int i = 0; i <= GeneratedMapGeometry.EdgeSteps; i++)
                        Assert.AreEqual(edge[i], g.CellRing(c.Index)[k * (GeneratedMapGeometry.EdgeSteps + 1) + i]);
                    // Sapma: kiriş doğrusuna dik uzaklık ≤ genlik × boy (kıyıda kıyı genliği; + köşe sapması payı)
                    Vector2 a = edge[0], b = edge[edge.Count - 1];
                    float len = (b - a).magnitude;
                    float amplitude = g.IsCoastEdge(c.Vertex[k], c.Vertex[(k + 1) % 6]) ? g.CoastAmplitude : g.EdgeAmplitude;
                    Assert.AreEqual(nb0(c, k) < 0 || !map.Cells[nb0(c, k)].Land, g.IsCoastEdge(c.Vertex[k], c.Vertex[(k + 1) % 6]), "kıyı kenarı");
                    for (int i = 1; i < edge.Count - 1; i++)
                    {
                        float d = Mathf.Abs((b.x - a.x) * (edge[i].y - a.y) - (b.y - a.y) * (edge[i].x - a.x)) / len;
                        widest = Mathf.Max(widest, d / len);
                        Assert.LessOrEqual(d, (amplitude + 0.01f) * len, seed + " hücre " + c.Index + " kenar " + k);
                    }
                    int nb = c.Neighbor[k];
                    if (nb < 0 || !map.Cells[nb].Land) continue;
                    var n = map.Cells[nb];
                    int back = Enumerable.Range(0, 6).Single(j => n.Vertex[j] == c.Vertex[(k + 1) % 6] && n.Vertex[(j + 1) % 6] == c.Vertex[k]);
                    var other = g.EdgePath(nb, back);
                    CollectionAssert.AreEqual(edge.Reverse().ToArray(), other.ToArray(), seed + " " + c.Index + "/" + nb + ": komşular aynı kırık çizgiyi görür");
                    shared++;
                }
            }
            Assert.Greater(shared, 100);
            Assert.Greater(widest, 0.05f, "kenarlar gerçekten kırılıyor (düz altıgen değil)");
            Assert.Greater(g.CoastAmplitude, g.EdgeAmplitude, "kıyı iç sınırdan hırçın (tema)");

            int nb0(MapCell cell, int k) => cell.Neighbor[k];
        }

        [TestCaseSource(nameof(Seeds))]
        public void CoastBorderAndCableLines_MatchTheCoreEdges(uint seed)
        {
            var g = Geometry(seed);
            var map = g.Map;
            int step = GeneratedMapGeometry.EdgeSteps + 1;
            // Kıyı halkaları kapalı: nokta sayısı = kenar × (ara + 1)
            Assert.AreEqual(map.Coast.Count * step, g.CoastLoops.Sum(l => l.Count), "kıyı halkaları Core'un kıyı kenarlarını tam bir kez çizer");
            Assert.AreEqual(map.Borders.Count * step, g.BorderPaths.Sum(l => l.Count - 1), "sınır zincirleri Core'un sınır kenarlarını tam bir kez çizer");
            Assert.AreEqual(map.Links.Count(l => l.Cable), g.CablePaths.Count);
            foreach (var r in map.Regions)
            {
                var outline = g.RegionOutlines[r.Id];
                Assert.IsNotEmpty(outline, r.Id);
                // Dış halka bölgenin bütün sınır kenarlarını taşır (hücrelerin bölge dışına bakan kenarları)
                int boundary = r.Cells.Sum(ci => Enumerable.Range(0, 6).Count(k =>
                {
                    int nb = map.Cells[ci].Neighbor[k];
                    return nb < 0 || !map.Cells[nb].Land || map.Cells[nb].Region != r.Id;
                }));
                Assert.AreEqual(boundary * step, outline.Sum(l => l.Count), r.Id);
                Assert.AreEqual(r.Id, Owner(g, g.TeamAnchors[r.Id]), r.Id + " ekip noktası kendi bölgesinde");
            }
            Assert.AreEqual(Simulation.HQ, Owner(g, g.ShelterPoint), "S-07 karargâhta");
            Assert.AreEqual(GeneratedMapGeometry.Center(map.Cells[map.HqCell]), g.ShelterPoint);
        }

        static string Owner(GeneratedMapGeometry g, Vector2 p)
        {
            var probe = new GameObject("Ölçü", typeof(RectTransform)).AddComponent<RegionMeshGraphic>();
            try
            {
                foreach (var kv in g.RegionPolygons)
                {
                    probe.SetPolygons(kv.Value);
                    if (probe.ContainsMapPoint(p)) return kv.Key;
                }
                return null;
            }
            finally { Object.DestroyImmediate(probe.gameObject); }
        }

        [Test]
        public void DeskGameScene_GeneratedMapIsWired_AndHiddenOnTheWorldMap()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var layer = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LiberationMapLayer>(true)).Single();
                var lso = new SerializedObject(layer);
                var gen = (GeneratedMapRenderer)lso.FindProperty("generated").objectReferenceValue;
                Assert.IsNotNull(gen, "LiberationMapLayer.generated");
                Assert.AreSame(layer.transform.Find("S-07"), lso.FindProperty("shelterSlip").objectReferenceValue);
                var so = new SerializedObject(gen);
                foreach (var f in new[] { "paper", "borderUnder", "border", "coast", "cable", "cableEnds" })
                    Assert.IsNotNull(so.FindProperty(f).objectReferenceValue, f);
                Assert.AreEqual(4, so.FindProperty("halo").arraySize);
                var root = layer.transform.parent;
                // Sıra (alttan üste): kâğıt, hale, dolgular, sınır/kıyı/kablo, kâğıt dokusu, işaretler
                int Index(string n) => root.Find(n).GetSiblingIndex();
                Assert.Less(Index("MapBase"), Index("GenPaper"));
                Assert.Less(Index("GenPaper"), Index("GenHalo"));
                Assert.Less(Index("GenHalo"), Index("RegionFills"));
                Assert.Less(Index("Liberation fills"), Index("GenLines"));
                Assert.Less(Index("GenLines"), Index("PaperGrain"));
                // Dünya haritasında (sahnenin hâli) üretilmiş katmanlar kapalı, pişmiş dokular açık
                foreach (var n in new[] { "GenPaper", "GenHalo", "GenLines" }) Assert.IsFalse(root.Find(n).gameObject.activeSelf, n);
                foreach (var n in new[] { "MapBase", "MapLines" }) Assert.IsTrue(root.Find(n).gameObject.activeSelf, n);
                // Hiçbir yeni katman tık almaz (bölge dolgusu ve deniz altta kalır)
                foreach (var n in new[] { "GenPaper", "GenHalo", "GenLines" })
                    foreach (var gr in root.Find(n).GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(gr.raycastTarget, gr.name);
                Assert.IsNotNull(((RawImage)so.FindProperty("paper").objectReferenceValue).texture, "kıyısız kâğıt dokusu");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void DeskGameScene_RegionAt_FindsTheCellsRegion_AndWorldMapComesBack([Values(79u, 5u, 2024u)] uint seed)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var layer = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LiberationMapLayer>(true)).Single();
                var root = layer.transform.parent;
                var shelter = (RectTransform)layer.transform.Find("S-07");
                var sceneShelter = shelter.anchoredPosition;
                var before = layer.Regions.ToDictionary(m => m.RegionId, m => (m.Hit.PolygonCount, m.LabelPoint, m.StampPoint, layer.TeamAnchor(m.RegionId)));
                var map = WorldMap.Generate(seed);

                layer.SetMap(map);
                Assert.AreSame(map, layer.Map);
                Assert.IsNotNull(layer.Geometry);
                foreach (var n in new[] { "GenPaper", "GenHalo", "GenLines" }) Assert.IsTrue(root.Find(n).gameObject.activeSelf, n);
                foreach (var n in new[] { "MapBase", "MapLines" }) Assert.IsFalse(root.Find(n).gameObject.activeSelf, n);
                foreach (var m in layer.Regions)
                {
                    Assert.IsTrue(m.Generated, m.RegionId);
                    Assert.AreEqual(map.Region(m.RegionId).Cells.Count, m.Hit.PolygonCount, m.RegionId);
                    Assert.IsTrue(m.gameObject.activeInHierarchy, m.RegionId + " işaret kökü açık (RegionAt onu sayar)");
                }
                foreach (var c in map.Cells)
                {
                    var world = layer.MapToWorld(GeneratedMapGeometry.Center(c));
                    Assert.AreEqual(c.Land ? c.Region : null, layer.RegionAt(world), seed + " hücre " + c.Index);
                    Assert.AreEqual(GeneratedMapGeometry.Center(c).x, layer.WorldToMap(world).x, 0.01f);
                }
                foreach (var m in layer.Regions)
                    Assert.AreEqual(m.RegionId, layer.RegionAt(layer.MapToWorld(layer.TeamAnchor(m.RegionId))), m.RegionId + " ekip noktası");
                var p = layer.ShelterPoint;
                Assert.AreEqual(new Vector2(p.x, -p.y), shelter.anchoredPosition, "S-07 yerleşimin seçtiği yerde");
                var gen = (GeneratedMapRenderer)new SerializedObject(layer).FindProperty("generated").objectReferenceValue;
                var coast = (UILineGraphic)new SerializedObject(gen).FindProperty("coast").objectReferenceValue;
                Assert.AreEqual(layer.Geometry.CoastLoops.Count, coast.PathCount);

                // Aynı harita ikinci kez kurulmaz
                var g = layer.Geometry;
                layer.SetMap(map);
                Assert.AreSame(g, layer.Geometry);

                // Dünya haritasına dönüş: sahnedeki veri birebir geri gelir
                layer.SetMap(null);
                Assert.IsNull(layer.Geometry);
                foreach (var n in new[] { "GenPaper", "GenHalo", "GenLines" }) Assert.IsFalse(root.Find(n).gameObject.activeSelf, n);
                foreach (var n in new[] { "MapBase", "MapLines" }) Assert.IsTrue(root.Find(n).gameObject.activeSelf, n);
                Assert.AreEqual(sceneShelter, shelter.anchoredPosition);
                foreach (var m in layer.Regions)
                {
                    Assert.IsFalse(m.Generated, m.RegionId);
                    Assert.AreEqual(before[m.RegionId], (m.Hit.PolygonCount, m.LabelPoint, m.StampPoint, layer.TeamAnchor(m.RegionId)), m.RegionId);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        const string KremPaperPath = DeskSpriteManifest.Root + "/Art/Siginak/Map/map_base_krem@2x.png";
        const string MapLabelMaterialPath = DeskSpriteManifest.Root + "/Resources/Fonts & Materials/Sade Map Label.mat";

        /// <summary>
        /// Ek 4 · E4 adım 9a–9b (S57, geliştiricinin 5 Aralık cevabı 3 (b); harita.md §2.3–2.5): haritanın kâğıdı tasarımın kremine.
        /// (1) Yeni kâğıt dokusunun orta %60'ı p75 L* 92,5 ± 1, b* 8 ± 2 (karede çerçeveyle ≈ 10). (2) Karşıtlık tabanları tokenlardan
        /// doğrusal karışımla (harita.md'nin palet_sim modeli, örtüler 9b ölçümüyle düzeltilmiş: tek yön çizgi örtüsü 0,136 / 0,65 = 0,209,
        /// p5 pikselinde 0,571 / 0,65 = 0,878, çünkü K23'te planın α'larıyla işgal p5 L* 80,3 ölçüldü, model 84,6 diyordu; deniz = dokunun p75 rengi):
        /// özgür ↔ işgal ≥ 3,0, özgür ↔ cephe ≥ 2,3, cephe ↔ işgal ≥ 1,0 (desen farkıyla), özgür ↔ deniz ≥ 2,0 ΔE00; tarama çizgisi
        /// ΔL* ≥ 8 (işgal ve cephe); aday yıkaması ↔ kendi durumu ≥ 5; WCAG etiket mürekkebi ≥ 7, ÖZGÜR mavisi ≥ 4,5, ink3 / işgal ≥ 4,5.
        /// (3) Sahnede GenPaper bu dokuyu, lejantın işgal karesi tokenın rengini × hatchGain taşır (StyleLegend iki RawImage'la) ve etiket
        /// malzemesinin halesi colors.map.labelHalo.
        /// </summary>
        [Test]
        public void MapPalette_PaperAndContrast()
        {
            var t = SiginakTheme.Active;
            Assert.IsNotNull(t);
            // (1) Doku: orta %60, 4 pikselde bir örnek
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color sea;
            try
            {
                Assert.IsTrue(ImageConversion.LoadImage(tex, System.IO.File.ReadAllBytes(KremPaperPath)), KremPaperPath);
                Assert.AreEqual(new Vector2Int(3840, 2160), new Vector2Int(tex.width, tex.height), "eski dokuyla aynı boy");
                var px = tex.GetPixels32();
                var samples = new List<(double L, double b, Color32 c)>();
                for (int y = (int)(0.2f * tex.height); y < (int)(0.8f * tex.height); y += 4)
                    for (int x = (int)(0.2f * tex.width); x < (int)(0.8f * tex.width); x += 4)
                    {
                        var c = px[y * tex.width + x];
                        var lab = ColorDE00.FromColor(c);
                        samples.Add((lab.L, lab.B, c));
                    }
                var byL = samples.OrderBy(s => s.L).ToList();
                double P(double q) => byL[(int)(q * (byL.Count - 1))].L;
                double p75 = P(0.75), lo = P(0.70), hi = P(0.80);
                var band = byL.Where(s => s.L >= lo && s.L <= hi).ToList();
                double bMed = band.Select(s => s.b).OrderBy(v => v).ElementAt(band.Count / 2);
                Assert.AreEqual(92.5, p75, 1.0, "kâğıt dokusu p75 L*");
                Assert.AreEqual(8.0, bMed, 2.0, "kâğıt dokusu p75 bandının b*'si");
                byte Med(System.Func<Color32, byte> ch) => band.Select(s => ch(s.c)).OrderBy(v => v).ElementAt(band.Count / 2);
                sea = new Color32(Med(c => c.r), Med(c => c.g), Med(c => c.b), 255);
            }
            finally { Object.DestroyImmediate(tex); }

            // (2) Karşıtlık tabanları (doğrusal karışım; proje renk uzayı Linear). Örtüler K23 ölçümüyle (E4 9b, adim_9.md): taramanın
            // ekrandaki gerçek örtüsü planın modelindekinin ≈ 1 / 0,65 katı; tarama α'ları da aynı oranla indi
            const float Cov = 0.209f, CovP5 = 0.878f;
            float gain = t.NumberOf("mapLiberation.hatchGain", 1);
            Color Mix(Color bg, Color fg, float a)
            {
                a = Mathf.Clamp01(a);
                Color r = bg;
                for (int i = 0; i < 3; i++)
                    r[i] = (float)ColorDE00.ToGamma(ColorDE00.ToLinear(bg[i]) * (1 - a) + ColorDE00.ToLinear(fg[i]) * a);
                r.a = 1;
                return r;
            }
            var landTok = t.ColorOf("mapLiberation.land");
            Color h0 = t.ColorOf("mapLiberation.occupiedHatch[0]"), h1 = t.ColorOf("mapLiberation.occupiedHatch[1]");
            Color hf = t.ColorOf("mapLiberation.frontHatch"), ghost = t.ColorOf("mapLiberation.freeGhost"), cand = t.ColorOf("mapLiberation.candidateFill");
            var land = Mix(sea, landTok, landTok.a);
            var occAvg = Mix(Mix(land, h0, Cov * h0.a * gain), h1, Cov * h1.a * gain);
            var occP5 = Mix(land, h0, CovP5 * h0.a * gain);
            var frAvg = Mix(land, hf, Cov * hf.a * gain);
            var frP5 = Mix(land, hf, CovP5 * hf.a * gain);
            var free = Mix(land, ghost, Cov * ghost.a * gain);
            double L(Color c) => ColorDE00.FromColor(c).L;
            double De(Color a, Color b) => ColorDE00.DeltaE00(a, b);
            double Lum(Color c) => 0.2126 * ColorDE00.ToLinear(c.r) + 0.7152 * ColorDE00.ToLinear(c.g) + 0.0722 * ColorDE00.ToLinear(c.b);
            double Wcag(Color a, Color b) { double x = Lum(a), y = Lum(b); return (System.Math.Max(x, y) + 0.05) / (System.Math.Min(x, y) + 0.05); }
            Assert.GreaterOrEqual(De(free, occAvg), 3.0, "özgür ↔ işgal");
            Assert.GreaterOrEqual(De(free, frAvg), 2.3, "özgür ↔ cephe %66,7");
            Assert.GreaterOrEqual(De(frAvg, occAvg), 1.0, "cephe ↔ işgal (desen farkı ayrıca: tek yön / çapraz)");
            Assert.GreaterOrEqual(De(free, sea), 2.0, "özgür kara ↔ deniz");
            Assert.GreaterOrEqual(L(land) - L(occP5), 8.0, "işgal taramasının çizgisi ΔL*");
            Assert.GreaterOrEqual(L(land) - L(frP5), 8.0, "cephe taramasının çizgisi ΔL*");
            Assert.GreaterOrEqual(De(Mix(frAvg, cand, cand.a), frAvg), 5.0, "aday yıkaması ↔ cephe");
            Assert.GreaterOrEqual(De(Mix(occAvg, cand, cand.a), occAvg), 5.0, "aday yıkaması ↔ işgal");
            Assert.GreaterOrEqual(Wcag(t.ColorOf("map.labelInk"), sea), 7.0, "etiket mürekkebi / kâğıt");
            Assert.GreaterOrEqual(Wcag(t.ColorOf("mapLiberation.freeStamp"), sea), 4.5, "ÖZGÜR mavisi / kâğıt");
            Assert.GreaterOrEqual(Wcag(t.ColorOf("ink3"), occAvg), 4.5, "işgal yüzdesi (ink3) / işgal");

            // (3) Sahne ve malzeme
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MapLabelMaterialPath);
            Assert.IsNotNull(mat, MapLabelMaterialPath);
            Assert.AreEqual(0, Vector4.Distance(t.ColorOf("map.labelHalo"), mat.GetColor("_UnderlayColor")), 2e-3f, "etiket halesi = colors.map.labelHalo");
            var krem = AssetDatabase.LoadAssetAtPath<Texture2D>(KremPaperPath);
            Assert.IsNotNull(krem, KremPaperPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var layer = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LiberationMapLayer>(true)).Single();
                var gen = (GeneratedMapRenderer)new SerializedObject(layer).FindProperty("generated").objectReferenceValue;
                var so = new SerializedObject(gen);
                Assert.AreSame(krem, ((RawImage)so.FindProperty("paper").objectReferenceValue).texture, "GenPaper krem kâğıtta");
                var hatch = so.FindProperty("legendHatch");
                Assert.AreEqual(2, hatch.arraySize, "lejantın işgal karesinin iki taraması");
                var names = new[] { "map_hatch_45_p16", "map_hatch_m45_p16" };
                for (int i = 0; i < 2; i++)
                {
                    var ri = (RawImage)hatch.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(ri, "legendHatch[" + i + "]");
                    Assert.AreEqual(names[i], ri.texture != null ? ri.texture.name : null, "legendHatch[" + i + "] dokusu");
                    var want = GeneratedMapRenderer.LegendHatchColor(t, i);
                    Assert.AreEqual(0, Vector4.Distance(want, ri.color), 2e-3f, "sahnedeki lejant karesi = token × hatchGain (" + i + ")");
                    Assert.AreEqual(Mathf.Min(1, t.ColorOf("mapLiberation.occupiedHatch[" + i + "]").a * gain), want.a, 1e-5f);
                }
                // Ek 4 · E4C C2a (Ek4-S120, cevap 1 (c)): okra daha kırmızıya, #C08C43 → #C8743E (K23 işgal ↔ deniz ΔE00 1,46 → 2,06,
                // p5 L* 83,7; adim_C2.md). Kilit yine okrayı korur: 1.4'ün kırmızı taraması #9A1E14 geri gelmesin.
                Assert.AreEqual("C8743E", ColorUtility.ToHtmlStringRGB(GeneratedMapRenderer.LegendHatchColor(t, 0)), "okra (1.4'ün kırmızısı #9A1E14 değil)");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
