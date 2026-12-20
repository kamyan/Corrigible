using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G5 · zemin örtüleri (<see cref="RaidFloorOverlays"/>, <see cref="RaidFloorOverlayLayer"/>): paketin <c>dokular/yerler</c>'i bayt
    /// bayt kopya, malzemeler ve ölçüler <c>rules.marks.{floor, ice, rail, edge}</c>'in; yerleşim tasarımın <c>dizin.json</c> <c>zemin</c>
    /// satırlarıyla aynı (A1 vinç, A8 buz, A10 iki kenar, AK1 kısa kenar, A12 ve AK2 kart hattı); kısa kenar şeridinin baş ve uç kırpımı
    /// tasarımın kendi dokusunu (AK1_zemin_01) verir. Baskin sahnesinde: buz ve açık kenar vektörün yerine örtüyle, kare başına bir kez;
    /// vinç örtüsü yalnız konteyner asılıyken; örtü malzemesi yoksa eski vektör çizim.
    /// </summary>
    public sealed class RaidFloorOverlaysTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        const string Yerler = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Yerler/";
        const string Package = DocsPaths.Root + "/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5/dokular/yerler/";

        static RaidFloorOverlays Spec()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            Assert.IsNotNull(lib, LibraryPath);
            Assert.IsNotNull(lib.floorOverlays, "floorOverlays");
            Assert.IsTrue(lib.floorOverlays.Ready, "örtülerin malzemeleri ve dokuları bağlı");
            return lib.floorOverlays;
        }

        static float Tok(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), "raid tokenı yok: " + key);
            return v;
        }

        static Texture2D Yer(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Yerler + file);

        [Test]
        public void Library_TexturesMaterialsAndSizes_AreThePackageAndTokens()
        {
            var f = Spec();
            var want = new Dictionary<string, Texture2D>
            {
                ["A1_zemin_01"] = f.craneShadow, ["A1_zemin_02"] = f.railNorth, ["A1_zemin_03"] = f.railSouth,
                ["A8_zemin_01"] = f.iceTile, ["A10_zemin_01"] = f.edgeNorth, ["A10_zemin_02"] = f.edgeSouth,
            };
            foreach (var kv in want) Assert.AreEqual(Yerler + kv.Key + ".png", AssetDatabase.GetAssetPath(kv.Value), kv.Key);

            var files = Directory.GetFiles(Package, "*_zemin_*.png").Select(Path.GetFileName).OrderBy(n => n, System.StringComparer.Ordinal).ToList();
            Assert.AreEqual(14, files.Count, "paketin zemin dokuları");
            foreach (var file in files)
            {
                Assert.IsTrue(File.Exists(Yerler + file), "kopya yok: " + file);
                CollectionAssert.AreEqual(File.ReadAllBytes(Package + file), File.ReadAllBytes(Yerler + file), "bayt bayt kopya: " + file);
                var im = (TextureImporter)AssetImporter.GetAtPath(Yerler + file);
                Assert.IsTrue(im.sRGBTexture, file + " sRGB");
                Assert.IsFalse(im.alphaIsTransparency, file + ": saydam pikseller PNG'deki gibi (tasarım öyle süzer)");
                Assert.IsTrue(im.mipmapEnabled, file + " mip");
                Assert.AreEqual(TextureImporterNPOTScale.None, im.npotScale, file + " boy");
                Assert.AreEqual(TextureWrapMode.Clamp, im.wrapMode, file + " Clamp");
                Assert.AreEqual(8, im.anisoLevel, file + " anizotropi 8 (tasarım gibi)");
                Assert.AreEqual(TextureImporterCompression.Uncompressed, im.textureCompression, file + " sıkıştırmasız");
            }

            foreach (var (slot, key) in new[] { (RaidFloorOverlays.Slot.Floor, "floor"), (RaidFloorOverlays.Slot.Ice, "ice"), (RaidFloorOverlays.Slot.Rail, "rail"), (RaidFloorOverlays.Slot.Edge, "edge") })
            {
                var m = f.MaterialOf(slot);
                Assert.IsNotNull(m, key);
                Assert.AreEqual("Universal Render Pipeline/Unlit", m.shader.name, key);
                Assert.AreEqual(1, m.GetFloat("_Surface"), key + " Transparent");
                Assert.AreEqual(0, m.GetFloat("_ZWrite"), key + " ZWrite kapalı");
                Assert.AreEqual(5, m.GetFloat("_SrcBlend"), key + " SrcAlpha");
                Assert.AreEqual(10, m.GetFloat("_DstBlend"), key + " OneMinusSrcAlpha");
                Assert.AreEqual(3000 + Mathf.RoundToInt(Tok("rules.marks." + key + ".order")), m.renderQueue, key + " kuyruk 3000 + rules.marks." + key + ".order");
                Assert.IsNull(m.GetTexture("_BaseMap"), key + ": doku düzlem başına (MaterialPropertyBlock)");
            }

            Assert.AreEqual(Tok("rules.marks.floor.y"), f.yFloor, 1e-6f, "floor.y");
            Assert.AreEqual(Tok("rules.marks.ice.y"), f.yIce, 1e-6f, "ice.y");
            Assert.AreEqual(Tok("rules.marks.rail.y"), f.yRail, 1e-6f, "rail.y");
            Assert.AreEqual(Tok("rules.marks.edge.y"), f.yEdge, 1e-6f, "edge.y");
            Assert.AreEqual(Tok("rules.marks.rail.depthUnits"), f.railDepth, 1e-6f, "rail.depthUnits");
            Assert.AreEqual(Tok("rules.marks.floor.shadowWidthUnits"), f.shadowWidth, 1e-6f, "floor.shadowWidthUnits");
            Assert.AreEqual(Tok("rules.marks.edge.depthUnits"), f.edgeDepth, 1e-6f, "edge.depthUnits");
            Assert.AreEqual(Tok("rules.marks.edge.lineUnits"), f.edgeLine, 1e-6f, "edge.lineUnits");
            Assert.AreEqual(Tok("rules.marks.edge.capUnits"), f.edgeCap, 1e-6f, "edge.capUnits");
        }

        /// <summary>Tasarımın <c>dizin.json</c>'undaki kartın <c>zemin</c> satırları: dosya, x, z, w, d, y, sıra, opaklık.</summary>
        static List<(string file, float x, float z, float w, float d, float y, int order, float opacity)> Index(string card)
        {
            var json = JObject.Parse(File.ReadAllText(Package + "dizin.json"));
            var rows = json[card]?["zemin"] as JArray;
            Assert.IsNotNull(rows, card + " zemin");
            return rows.Select(r => ((string)r["dosya"], (float)r["three"]["x"], (float)r["three"]["z"], (float)r["three"]["w"], (float)r["three"]["d"],
                (float?)r["three"]["y"] ?? 0.004f, (int?)r["sira"] ?? 1, (float?)r["opaklik"] ?? 1f)).ToList();
        }

        /// <summary>Örtüler tasarımın satırlarını tam karşılar: aynı dikdörtgen (tek parça ya da baş + uç), y, sıra (malzeme kuyruğu),
        /// opaklık; doku aynı dosya ya da piksel piksel aynı dokunun eşi (<paramref name="same"/>).</summary>
        static void AssertMatches(string card, RaidFloorOverlays f, List<RaidFloorOverlays.Overlay> got, Dictionary<string, string> same = null)
        {
            var rows = Index(card);
            Assert.AreEqual(rows.Count, got.Count, card + ": örtü sayısı");
            var left = got.ToList();
            foreach (var r in rows)
            {
                string file = Path.GetFileNameWithoutExtension(r.file);
                string tex = same != null && same.TryGetValue(file, out var s) ? s : file;
                var o = left.FirstOrDefault(c =>
                    Mathf.Abs(c.Quads.Min(q => q.X) - r.x) < 1e-4f && Mathf.Abs(c.Quads.Min(q => q.Z) - r.z) < 1e-4f &&
                    Mathf.Abs(c.Quads.Max(q => q.X + q.W) - (r.x + r.w)) < 1e-4f && Mathf.Abs(c.Quads.Max(q => q.Z + q.D) - (r.z + r.d)) < 1e-4f);
                Assert.IsNotNull(o, card + ": " + r.file + " (" + r.x + ", " + r.z + ", " + r.w + " × " + r.d + ") karşılıksız; örtüler: " +
                    string.Join(" | ", left.Select(c => c.Kind + " " + string.Join(" ", c.Quads))));
                left.Remove(o);
                Assert.AreEqual(tex, o.Texture.name, card + " " + file + " dokusu");
                Assert.AreEqual(r.y, o.Y, 1e-5f, card + " " + file + " y");
                Assert.AreEqual(3000 + r.order, f.MaterialOf(o.Slot).renderQueue, card + " " + file + " sıra");
                Assert.AreEqual(r.opacity, o.Opacity, 1e-5f, card + " " + file + " opaklık");
                float covered = o.Quads.Sum(q => q.W * q.D);
                Assert.AreEqual(r.w * r.d, covered, 1e-4f, card + " " + file + ": parçalar dikdörtgeni boşluksuz örter");
            }
        }

        [Test]
        public void Layout_EqualsTheDesignIndex_A1_A8_A10_AK1_A12_AK2()
        {
            var f = Spec();
            // A1: konteyner F3'e asılı (sütun 5); gölge 5,2'den 0,6 en, iki ray tahtanın iki yanından 0,42 taşar
            var a1 = f.Layout(null, null, 5, 2 * Baskin.N + 5);
            AssertMatches("A1", f, a1);
            Assert.IsTrue(a1.All(o => o.Kind == RaidFloorOverlays.CraneKind && o.Keys.SequenceEqual(new[] { 2 * Baskin.N + 5 })), "vinç örtüsü asılı konteynerin karesine kayıtlı");
            Assert.IsEmpty(f.Layout(null, null, -1), "konteyner yerdeyken vinç örtüsü yok (TK)");

            // A8: C4, D4, E4 buzlu
            var a8 = f.Layout(new[] { (2, 4), (3, 4), (4, 4), (3, 4) }, null, -1);
            AssertMatches("A8", f, a8, new Dictionary<string, string> { ["A8_zemin_02"] = "A8_zemin_01", ["A8_zemin_03"] = "A8_zemin_01" });
            CollectionAssert.AreEqual(new[] { 4 * Baskin.N + 2, 4 * Baskin.N + 3, 4 * Baskin.N + 4 }, a8.SelectMany(o => o.Keys));

            // A10 (ve A10B): kuzey ve güney satırının bütün kareleri
            var full = Enumerable.Range(0, Baskin.N).Select(x => (x, 0, true)).Concat(Enumerable.Range(0, Baskin.N).Select(x => (x, Baskin.N - 1, false))).ToList();
            AssertMatches("A10", f, f.Layout(null, full, -1));
            AssertMatches("A10B", f, f.Layout(null, full, -1), new Dictionary<string, string> { ["A10B_zemin_01"] = "A10_zemin_01", ["A10B_zemin_02"] = "A10_zemin_02" });

            // AK1: güney kenarı E1–H1 (x 4..7): tasarımın kendi kısa dokusu yerine 8 karelik dokunun başı ve ucu
            var ak1 = f.Layout(null, Enumerable.Range(4, 4).Select(x => (x, Baskin.N - 1, false)), -1);
            AssertMatches("AK1", f, ak1, new Dictionary<string, string> { ["AK1_zemin_01"] = "A10_zemin_02" });
            Assert.AreEqual(2, ak1[0].Quads.Count, "kısa şerit: baş ve uç");
            CollectionAssert.AreEqual(Enumerable.Range(4, 4).Select(x => (Baskin.N - 1) * Baskin.N + x), ak1[0].Keys, "şerit kenar karelerine kayıtlı");

            // A12 ve AK2: sarı-siyah hat yalnız kart durumu (Ek5-S39); sıra ve y floor'un
            RaidFloorOverlays.Card C(string file, float x, float z, float w, float d) => new RaidFloorOverlays.Card { Texture = Yer(file + ".png"), X = x, Z = z, W = w, D = d, Opacity = 0.9f };
            AssertMatches("A12", f, f.Layout(null, null, -1, -1, new[] { C("A12_zemin_01", 0, 6.95f, 5.6f, 0.1f), C("A12_zemin_02", 1.95f, 0.5f, 0.1f, 2.4f) }));
            AssertMatches("AK2", f, f.Layout(null, null, -1, -1, new[] { C("AK2_zemin_01", 0, 4.45f, 8, 0.1f) }));
        }

        [Test]
        public void Runs_AndBrinkOf_NorthSouthRowsOnly_SplitAtGaps()
        {
            int n = Baskin.N;
            var runs = RaidFloorOverlays.Runs(new[] { (0, 0, true), (1, 0, true), (3, 0, true), (4, 0, true), (5, 0, true), (2, n - 1, false), (2, n - 1, false), (4, 3, true), (6, 0, false) });
            CollectionAssert.AreEqual(new[] { (true, 0, 2), (true, 3, 6), (false, 2, 3) }, runs, "duvar boşluğunda bölünür; yanlış satır ve yan yok sayılır; tekrar tek");

            Assert.AreEqual((3, 0, true), RaidFloorOverlays.BrinkOf(new Baskin.HazardEdge { X = 3, Y = 0, X2 = 3, Y2 = -1, Kind = "brink" }));
            Assert.AreEqual((3, n - 1, false), RaidFloorOverlays.BrinkOf(new Baskin.HazardEdge { X = 3, Y = n - 1, X2 = 3, Y2 = n, Kind = "brink" }));
            Assert.IsNull(RaidFloorOverlays.BrinkOf(new Baskin.HazardEdge { X = 3, Y = 0, X2 = 3, Y2 = -1, Kind = "edge" }), "turnike kenarı değil");
            Assert.IsNull(RaidFloorOverlays.BrinkOf(new Baskin.HazardEdge { X = 3, Y = 4, X2 = 3, Y2 = 5, Kind = "brink" }), "tahtanın içindeki kenar değil");
            Assert.IsNull(RaidFloorOverlays.BrinkOf(null));
        }

        [Test]
        public void EdgeQuads_FullRunOnePiece_ShortRunHeadAndCap()
        {
            int n = Baskin.N;
            var full = RaidFloorOverlays.EdgeQuads(0, n, true, 0.44f, 0.32f, 0.12f, n);
            Assert.AreEqual(1, full.Count);
            Assert.AreEqual(-0.32f, full[0].Z, 1e-6f, "kuzey: dış kenar tahtanın 0,32 dışında");
            Assert.AreEqual(new Rect(0, 0, 1, 1), full[0].Uv);

            var south = RaidFloorOverlays.EdgeQuads(4, 8, false, 0.44f, 0.32f, 0.12f, n);
            Assert.AreEqual(2, south.Count);
            Assert.AreEqual(n - 0.12f, south[0].Z, 1e-6f, "güney: şerit tahtanın 0,12 içinden");
            Assert.AreEqual(4, south[0].X, 1e-6f); Assert.AreEqual(3.88f, south[0].W, 1e-5f);
            Assert.AreEqual(7.88f, south[1].X, 1e-5f); Assert.AreEqual(0.12f, south[1].W, 1e-5f);
            Assert.AreEqual(0, south[0].Uv.x, 1e-6f); Assert.AreEqual(3.88f / n, south[0].Uv.width, 1e-6f, "baş: dokunun başı, kesik aynı yerden");
            Assert.AreEqual((n - 0.12f) / n, south[1].Uv.x, 1e-6f); Assert.AreEqual(0.12f / n, south[1].Uv.width, 1e-6f, "uç: dokunun ucu");

            var one = RaidFloorOverlays.EdgeQuads(2, 3, true, 0.44f, 0.32f, 0.12f, n);
            Assert.AreEqual(2, one.Count, "tek kare de baş ve uç");
            Assert.AreEqual(0.88f, one[0].W, 1e-5f);
            Assert.IsEmpty(RaidFloorOverlays.EdgeQuads(3, 3, true, 0.44f, 0.32f, 0.12f, n));
        }

        /// <summary>Kısa şeridin baş ve uç kırpımı tasarımın kendi kısa dokusunu verir (AK1_zemin_01, 4 kare): piksel eşlemesi tam sayı
        /// (200 px / birim), ön çarpımlı renk ve alfa ≤ 1/255. Düz kırpım (ucu kesilmiş) uçta yarım tırnak bırakır.</summary>
        [Test]
        public void EdgeCap_Composition_ReproducesTheDesignShortStrip()
        {
            Color32[] Load(string file, out int w, out int h)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    Assert.IsTrue(t.LoadImage(File.ReadAllBytes(Package + file)), file);
                    w = t.width; h = t.height;
                    return t.GetPixels32();
                }
                finally { Object.DestroyImmediate(t); }
            }
            var src = Load("A10_zemin_02.png", out int sw, out int sh);
            var dst = Load("AK1_zemin_01.png", out int dw, out int dh);
            Assert.AreEqual(sh, dh);
            float pxPerUnit = sw / (float)Baskin.N;
            Assert.AreEqual(pxPerUnit, dw / 4f, 1e-4f, "aynı çözünürlük");
            var spec = Spec();
            var quads = RaidFloorOverlays.EdgeQuads(4, 8, false, spec.edgeDepth, spec.edgeLine, spec.edgeCap, Baskin.N);
            int MapCapped(int i)
            {
                float x = 4 + (i + 0.5f) / pxPerUnit;
                var q = quads.First(c => x >= c.X && x < c.X + c.W);
                return Mathf.FloorToInt((q.Uv.x + (x - q.X) / q.W * q.Uv.width) * sw);
            }
            int Diff(System.Func<int, int> map)
            {
                int worst = 0;
                for (int y = 0; y < dh; y++)
                    for (int i = 0; i < dw; i++)
                    {
                        var a = src[y * sw + map(i)]; var b = dst[y * dw + i];
                        worst = Mathf.Max(worst, Mathf.Abs(a.a - b.a));
                        worst = Mathf.Max(worst, Mathf.RoundToInt(Mathf.Abs(a.r * a.a - b.r * b.a) / 255f));
                        worst = Mathf.Max(worst, Mathf.RoundToInt(Mathf.Abs(a.g * a.a - b.g * b.a) / 255f));
                        worst = Mathf.Max(worst, Mathf.RoundToInt(Mathf.Abs(a.b * a.a - b.b * b.a) / 255f));
                    }
                return worst;
            }
            Assert.LessOrEqual(Diff(MapCapped), 1, "baş + uç = tasarımın kısa şeridi");
            Assert.Greater(Diff(i => i), 100, "düz kırpım uçta farklı (yarım tırnak, uç payı yok)");
        }

        static int Active(RaidBoard3D board, string name) => board.GetComponentsInChildren<Transform>(false).Count(t => t.name == name);

        static void WithRoom(string region, System.Action<LiveRaidDataSource, RaidBoard3D, Baskin.BState> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.Reach(79, region);
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Calm(B);
                FacilityMovesTestKit.Republish(live);
                body(live, board, B);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Örtünün parçaları tahtada tasarımın yerinde: parçanın merkezi tahtanın yerelinde (x + w/2 − N/2, y, N/2 − (z + d/2)).</summary>
        static void AssertPlaced(RaidBoard3D board, RaidFloorOverlays f, string kind)
        {
            var block = new MaterialPropertyBlock();
            int seen = 0;
            foreach (var pivot in board.GetComponentsInChildren<Transform>(false).Where(t => t.name == "Floor overlay " + kind))
                foreach (var r in pivot.GetComponentsInChildren<MeshRenderer>(false))
                {
                    seen++;
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, kind + " gölgesiz");
                    Assert.IsFalse(r.receiveShadows, kind);
                    r.GetPropertyBlock(block);
                    Assert.IsNotNull(block.GetTexture("_BaseMap"), kind + " dokusu");
                    var local = board.transform.InverseTransformPoint(r.bounds.center);
                    Assert.Greater(local.y, 0f, kind + " zeminin üstünde");
                    Assert.LessOrEqual(local.y, f.yRail + 1e-3f, kind + " zemine yatık");
                }
            Assert.Greater(seen, 0, kind + " parçası");
        }

        [Test]
        public void Scene_Katar_EdgeStripReplacesVector_OncePerEdgeCell_VectorFallbackWithoutOverlays()
        {
            WithRoom("na", (live, board, B) =>
            {
                Assert.AreEqual("katar", B.Ev?.Id);
                var f = Spec();
                var edges = Baskin.Hazards(B).Edges.Where(e => e.Kind == "brink").ToList();
                Assert.Greater(edges.Count, 0);
                int runs = RaidFloorOverlays.Runs(edges.Select(RaidFloorOverlays.BrinkOf).Where(e => e != null).Select(e => e.Value)).Count;
                Assert.IsNotNull(board.FloorOverlayLayer, "örtü katmanı");
                Assert.AreEqual(runs, Active(board, "Floor overlay brink"), "bitişik kenar kareleri tek şerit");
                Assert.AreEqual(edges.Count, board.HazardShownCount("brink"), "her kenar karesi bir kez");
                Assert.AreEqual(0, Active(board, "Hazard mark"), "kesik grafit çerçeve yok");
                AssertPlaced(board, f, "brink");
                foreach (var r in board.FloorOverlayLayer.Renderers) Assert.AreSame(f.edge, r.sharedMaterial, "kenar malzemesi");

                // Örtü katmanı yok (kütüphanenin kopyasında örtü bağlı değil): eski vektör, kare başına çizgi ve tırnak
                var field = typeof(RaidBoard3D).GetField("lib", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var lib = (RaidPieceLibrary)field.GetValue(board);
                var bare = Object.Instantiate(lib);
                try
                {
                    bare.floorOverlays = new RaidFloorOverlays();
                    field.SetValue(board, bare);
                    board.Build(B);
                    FacilityMovesTestKit.Republish(live);
                    Assert.IsNull(board.FloorOverlayLayer, "örtüsüz katman yok");
                    Assert.AreEqual(0, Active(board, "Floor overlay brink"));
                    Assert.AreEqual(2 * edges.Count, board.HazardShownCount("brink"), "vektör: kare başına kesik çizgi ve tırnak");
                }
                finally { field.SetValue(board, lib); Object.DestroyImmediate(bare); }
            });
        }

        [Test]
        public void Scene_Frost_IceTilePerFrostedCell()
        {
            WithRoom("ru", (live, board, B) =>
            {
                Assert.AreEqual("kirag", B.Signature);
                var cells = new List<(int x, int y)>();
                for (int y = 0; y < Baskin.N && cells.Count < 3; y++)
                    for (int x = 0; x < Baskin.N && cells.Count < 3; x++)
                        if (Baskin.CellAt(B, x, y).T != "wall") cells.Add((x, y));
                foreach (var (x, y) in cells) Baskin.CellAt(B, x, y).FrostUntil = B.Turn + 1;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(3, Baskin.Hazards(B).Marks.Count(m => m.Kind == "frost"));
                Assert.AreEqual(3, Active(board, "Floor overlay frost"), "buzlu kare başına bir karo");
                Assert.AreEqual(3, board.HazardShownCount("frost"), "her kare bir kez");
                AssertPlaced(board, Spec(), "frost");

                foreach (var (x, y) in cells) Baskin.CellAt(B, x, y).FrostUntil = 0;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(0, Active(board, "Floor overlay frost"), "buz çözülünce karo kalkar");
            });
        }

        [Test]
        public void Scene_Crane_RailsAndShadowOnlyWhileHanging_AtTheLandingColumn()
        {
            WithRoom("jk", (live, board, B) =>
            {
                Assert.AreEqual("istif", B.Ev?.Id);
                var f = Spec();
                int hanging = 0, grounded = 0;
                for (int turn = 1; turn <= 4; turn++)
                {
                    B.Turn = turn;
                    FacilityMovesTestKit.Republish(live);
                    var land = Baskin.Hazards(B).Marks.FirstOrDefault(m => m.Kind == "crane_land");
                    bool hangs = board.RuleModels?.HangingOver >= 0;
                    Assert.AreEqual(land != null && board.RuleModels?.Hanging != null, hangs, "tur " + turn + ": asılı");
                    if (!hangs)
                    {
                        grounded++;
                        Assert.AreEqual(0, Active(board, "Floor overlay crane_rail"), "tur " + turn + ": konteyner yerde, vinç örtüsü yok");
                        continue;
                    }
                    hanging++;
                    Assert.AreEqual(3, Active(board, "Floor overlay crane_rail"), "tur " + turn + ": gölge ve iki ray");
                    Assert.AreEqual(3, board.HazardShownCount(RaidFloorOverlays.CraneKind));
                    AssertPlaced(board, f, RaidFloorOverlays.CraneKind);
                    var shadow = board.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name == "Floor overlay quad" && r.transform.parent.name == "Floor overlay crane_rail")
                        .OrderBy(r => r.bounds.size.x).First();
                    float column = board.transform.InverseTransformPoint(shadow.bounds.center).x + Baskin.N / 2f - 0.5f;
                    Assert.AreEqual(land.X, column, 1e-3f, "tur " + turn + ": gölge asılı konteynerin sütununda");
                }
                Assert.Greater(hanging, 0, "dört turda en az bir asılı tur");
                Assert.Greater(grounded, 0, "dört turda en az bir yerde tur");
            });
        }
    }
}
