using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-F1: K4 panosunun yeni ölçü tabanı (token <c>board.k4v8</c>, PROMPT_rev6_ek5.md §2.2–§2.4). Pano parçaları F2–F9'da yeni yerine
    /// geçti (bekleyen kayıt Ek5-F10'da bitti); testler canlı yolu tasarımın pikselleriyle karşılaştırır.
    /// </summary>
    public sealed class Rev6Ek5K4LayoutTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string MaterialPrefix = "e5_k4_";

        Scene scene, previous;
        Transform body, camera;
        JObject root;
        JToken v8;

        [OneTimeSetUp]
        public void Load()
        {
            SiginakTheme.Active = null;
            root = JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
            v8 = root.SelectToken("board.k4v8");
            Assert.IsNotNull(v8, "token board.k4v8");
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "Cam_K4");
            body = camera.parent;
        }

        [OneTimeTearDown]
        public void Unload()
        {
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        // ---------------------------------------------------------------- yardımcılar

        /// <summary>Panonun okuduğu yolun token değeri.</summary>
        JToken Next(string path) => root.SelectToken(path);

        static Rect R(JToken t) => new Rect((float)t[0], (float)t[1], (float)t[2], (float)t[3]);
        static Vector2 V(JToken t) => new Vector2((float)t[0], (float)t[1]);
        Rect Px(string path) => R(v8["px"].SelectToken(path));
        static Rect Shift(Rect r, float x, float y = 0) => new Rect(r.x + x, r.y + y, r.width, r.height);
        static Rect In(Rect paper, JToken inner) { var r = R(inner); return new Rect(paper.x + r.x, paper.y + r.y, r.width, r.height); }

        IEnumerable<(string name, Rect px)> Group(string group) => ((JObject)v8["px"][group]).Properties().Select(p => (group + "." + p.Name, R(p.Value)));

        IEnumerable<(string name, Rect px)> Row(string path, string step, string count)
        {
            var first = Px(path);
            float s = (float)v8["px"].SelectToken(step);
            for (int i = 0; i < (int)v8["px"].SelectToken(count); i++) yield return (path + "[" + i + "]", Shift(first, s * i));
        }

        /// <summary>Doğrudan mantara oturan, birbirine değmeyen kâğıtlar ve cepler.</summary>
        List<(string name, Rect px)> Ground()
        {
            var list = Group("pocket").ToList();
            list.AddRange(new[] { "band.field", "band.material", "band.kit", "band.develop", "order.paper", "folder.paper", "develop.har", "develop.can" }.Select(p => (p, Px(p))));
            list.AddRange(Row("material.card", "material.step", "material.count"));
            list.AddRange(Row("kit.card", "kit.step", "kit.count"));
            return list;
        }

        /// <summary>İçinde durdukları kâğıda (ya da cebe) göre öğeler.</summary>
        IEnumerable<(string name, Rect px, string host, Rect hostPx)> Nested()
        {
            foreach (var (name, px) in Group("slip"))
            {
                string key = name.Substring(5);
                string host = key.StartsWith("gelis_") ? "develop." + key.Substring(6) : "pocket." + key;
                yield return (name, px, host, Px(host));
            }
            foreach (var (name, px) in Group("kitPaper")) { string host = "pocket." + name.Substring(9, 3); yield return (name, px, host, Px(host)); }
            yield return ("deck.top", Px("deck.top"), "pocket.bosta", Px("pocket.bosta"));
            foreach (var (name, px) in Row("watch.first", "watch.step", "watch.count")) yield return (name, px, "pocket.gozet", Px("pocket.gozet"));
            foreach (var (name, px) in Row("order.slot", "order.slotStep", "order.slotCount")) yield return (name, px, "order.paper", Px("order.paper"));
            yield return ("order.recipe", Px("order.recipe"), "order.paper", Px("order.paper"));
            yield return ("folder.portrait", Px("folder.portrait"), "folder.paper", Px("folder.paper"));
            yield return ("folder.stamp", Px("folder.stamp"), "folder.paper", Px("folder.paper"));
            foreach (var (name, px) in Row("folder.button", "folder.buttonStep", "folder.buttonCount")) yield return (name, px, "folder.paper", Px("folder.paper"));
            foreach (var key in new[] { "har", "can" })
            {
                var paper = Px("develop." + key);
                yield return ("develop." + key + ".slot", In(paper, v8["px"]["develop"]["slot"]), "develop." + key, paper);
                // Dolu yuvada değerin altında, boş yuvada (boxYEmpty) yukarıda
                var box = In(paper, v8["px"]["develop"]["box"]);
                if (key == "can") box.y = paper.y + (float)v8["px"]["develop"]["boxYEmpty"];
                for (int i = 0; i < (int)v8["px"]["develop"]["boxCount"]; i++)
                    yield return ("develop." + key + ".box[" + i + "]", Shift(box, (float)v8["px"]["develop"]["boxStep"] * i), "develop." + key, paper);
            }
        }

        static bool Contains(Rect outer, Rect inner, float tolerance = 0.01f) =>
            inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance && inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;

        static float Overlap(Rect a, Rect b) =>
            Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        static void NearPx(Vector2 want, Vector2 got, string what)
        {
            Assert.AreEqual(want.x, got.x, 1f, what + " x px");
            Assert.AreEqual(want.y, got.y, 1f, what + " y px");
        }

        static void NearPx(Rect want, Rect mm, string what)
        {
            NearPx(want.min, BoardLayout.MmToPx(mm.min), what + " sol üst");
            NearPx(want.max, BoardLayout.MmToPx(mm.max), what + " sağ alt");
        }

        // ---------------------------------------------------------------- ölçü

        /// <summary>Kayıtlı sahnedeki Cam_K4'ün ışını kâğıt düzleminde tokenın px ↔ mm çevrimini verir (±1 px; ölçülen ≤ 0,08) ve plan formülüne uyar.</summary>
        [Test]
        public void PxToMm_MatchesCamK4_AndPlanFormula()
        {
            var go = new GameObject("Ek5_F1_olcum") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(1920, 1080, 0);
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = rt;
                cam.fieldOfView = 41f;
                cam.transform.SetPositionAndRotation(camera.position, camera.rotation);
                var plane = new Plane(body.TransformDirection(Vector3.back), body.TransformPoint(new Vector3(0, 0, BoardLayout.PaperZ)));
                float worst = 0, worstFormula = 0;
                for (int x = 190; x <= 1730; x += 70)
                for (int y = 31; y <= 1015; y += 82)
                {
                    var ray = cam.ScreenPointToRay(new Vector3(x, 1080 - y));
                    Assert.IsTrue(plane.Raycast(ray, out float d));
                    var mm = BoardLayout.LocalToMm(body.InverseTransformPoint(ray.GetPoint(d)));
                    var px = new Vector2(x, y);
                    worst = Mathf.Max(worst, (BoardLayout.MmToPx(mm) - px).magnitude, (BoardLayout.MmToPx(BoardLayout.PxToMm(px)) - px).magnitude);
                    worstFormula = Mathf.Max(worstFormula, (new Vector2(190.0f + 1.1323f * mm.x, 30.4f + 1.1323f * mm.y) - px).magnitude);
                }
                TestContext.WriteLine($"Cam_K4 ↔ token azami {worst:F3} px; ↔ plan formülü {worstFormula:F3} px");
                Assert.LessOrEqual(worst, 1f, "Cam_K4 ↔ board.k4v8.pxPerMm / originPx");
                Assert.LessOrEqual(worstFormula, 1f, "plan formülü px = 190,0 + 1,1323·x; py = 30,4 + 1,1323·y");
            }
            finally
            {
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        /// <summary>Panonun okuduğu (ya da okuyacağı) mm değerleri tasarımın piksellerine ±1 px uyar.</summary>
        [Test]
        public void BoardMm_FollowsDesignPx()
        {
            const string l = "board.layoutMm.", s = "cards.sizesMm.";
            foreach (var job in new[] { "tek", "emp", "ana", "uret", "mutf", "gozet" })
            {
                NearPx(Px("pocket." + job), R(Next(l + "pockets." + job)), "cep " + job);
                NearPx(Px("slip." + job).center, BoardLayout.MmToPx(V(Next(l + "cardCentres." + job))), "fiş " + job);
            }
            NearPx(Px("pocket.bosta"), R(Next(l + "bosta")), "bosta");
            foreach (var deck in new[] { "deck", "deckNoWatch" }) NearPx(Px("deck.top").center, BoardLayout.MmToPx(V(Next(l + deck))), deck);
            foreach (var key in new[] { "har", "can" })
            {
                NearPx(Px("develop." + key), R(Next(l + "pockets.gelis_" + key)), "gelişim kâğıdı " + key);
                NearPx(Px("slip.gelis_" + key).center, BoardLayout.MmToPx(V(Next(l + "cardCentres.gelis_" + key))), "gelişim fişi " + key);
            }
            NearPx(Px("order.paper"), R(Next(l + "order")), "order");
            NearPx(Px("order.paper"), R(Next(l + "sheet")), "sheet");
            NearPx(Px("order.recipe").center, BoardLayout.MmToPx(V(Next(l + "recipe"))), "recipe");
            var missing = R(Next(l + "orderMissing"));
            NearPx(V(v8["px"]["order"]["missing"]["centre"]), BoardLayout.MmToPx(missing.center), "EKSİK merkezi");
            var slot = Px("order.slot");
            for (int i = 0; i < 3; i++)
                NearPx(Shift(slot, (float)v8["px"]["order"]["slotStep"] * i),
                    new Rect(new Vector2((float)Next(l + "orderSlotsX")[i], (float)Next(l + "orderSlotY")), V(Next(l + "orderSlotSize"))), "yuva " + i);
            NearPx(Px("folder.paper"), R(Next(l + "folder")), "folder");
            NearPx(Px("band.material"), R(Next(l + "materialBand")), "HAMMADDE bandı");
            NearPx(Px("band.kit"), R(Next(l + "kitBand")), "KİTLER bandı");
            NearPx(Px("band.develop"), R(Next(l + "develop.band")), "gelişim bandı");
            foreach (var (name, px) in Row("material.card", "material.step", "material.count"))
                NearPx(px.center, BoardLayout.MmToPx(new Vector2((float)Next(l + "materialsX")[int.Parse(name.Substring(14, 1))], (float)Next(l + "materialsY"))), name);
            NearPx(Px("kit.card").center, BoardLayout.MmToPx(new Vector2((float)Next(l + "kitsX")[0], (float)Next(l + "kitsY"))), "ilk kit kartı");
            Assert.AreEqual((float)v8["px"]["kit"]["step"], (float)Next(l + "kitStepMax") * BoardLayout.PxPerMm, 1f, "kit adımı px");
            var column = Next(l + "itemColumn");
            foreach (var job in new[] { "tek", "emp", "ana" })
                for (int i = 0; i < 2; i++)
                    NearPx(Px("kitPaper." + job + i).center,
                        BoardLayout.MmToPx(V(Next(l + "cardCentres." + job)) + new Vector2((float)column[0], (float)column[1] + (float)column[2] * i)), "kit kâğıdı " + job + i);

            void Size(string path, Rect px)
            {
                var got = V(Next(path)) * BoardLayout.PxPerMm;
                Assert.AreEqual(px.width, got.x, 1f, path + " en px");
                Assert.AreEqual(px.height, got.y, 1f, path + " boy px");
            }
            Size(s + "person", Px("slip.tek"));
            Size(s + "itemChip", Px("kitPaper.tek0"));
            Size(s + "material", Px("material.card"));
            Size(s + "itemDepot", Px("kit.card"));
            Size(s + "recipeStrip", Px("order.recipe"));
        }

        /// <summary>PROMPT §2.2'nin her öğesi mantar alanının (1360 × 870 mm) içinde; kâğıt üstündekiler kendi kâğıdının içinde.</summary>
        [Test]
        public void EveryElement_InsideTheBoard_AndItsPaper()
        {
            var inner = new Rect(0, 0, BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm);
            int n = 0;
            foreach (var (name, px) in Ground().Concat(Group("band")))
            {
                Assert.IsTrue(Contains(inner, BoardLayout.PxToMm(px)), name + " iç alanın dışında: " + BoardLayout.PxToMm(px));
                n++;
            }
            foreach (var (name, px, host, hostPx) in Nested())
            {
                Assert.IsTrue(Contains(hostPx, px), name + " " + px + " taşıyor: " + host + " " + hostPx);
                n++;
            }
            TestContext.WriteLine(n + " öğe");
            Assert.GreaterOrEqual(n, 50, "öğe sayısı (eksik okuma)");
        }

        /// <summary>Mantara oturan kâğıtlar ve cepler çakışmaz; aynı kâğıdın üstündekiler de; bir bant yalnız kendi cebinin üst kenarına biner.</summary>
        [Test]
        public void Elements_DoNotOverlap()
        {
            void Free(IList<(string name, Rect px)> list, string what)
            {
                for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                    Assert.AreEqual(0f, Overlap(list[i].px, list[j].px), 0.01f, what + ": " + list[i].name + " × " + list[j].name);
            }
            var ground = Ground();
            Free(ground, "zemin");
            Free(Group("band").ToList(), "bantlar");
            foreach (var host in Nested().GroupBy(x => x.host)) Free(host.Where(x => !x.name.StartsWith("slip.gelis_")).Select(x => (x.name, x.px)).ToList(), host.Key);
            foreach (var (name, px) in Group("band"))
            {
                string own = "pocket." + name.Substring(5);
                foreach (var g in ground)
                {
                    if (g.name == name) continue;
                    float over = Overlap(px, g.px);
                    if (g.name == own) Assert.LessOrEqual(px.yMax - g.px.yMin, 4.01f, name + " kendi cebine en çok 4 px biner");
                    else Assert.AreEqual(0f, over, 0.01f, name + " × " + g.name);
                }
                foreach (var slip in Group("slip")) Assert.AreEqual(0f, Overlap(px, slip.px), 0.01f, name + " × " + slip.name);
            }
        }

        // ---------------------------------------------------------------- kâğıt

        float OnPaperMm => (float)v8["liftMm"]["onPaper"];
        float StackStepMm => (float)v8["liftMm"]["stackStep"];

        /// <summary>K4'ün kâğıt malzemesini (<c>board.k4v8.paper.*.file</c>) taşıyan çizicilerin <see cref="BoardPaper"/>'ları; bileşeni olmayan kâğıt hatadır.</summary>
        List<BoardPaper> PapersIn(Transform parent)
        {
            var files = new HashSet<string>(Rev6Ek5BoardPapers.PaperPaths().Values);
            var found = new List<BoardPaper>();
            foreach (var r in parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.sharedMaterials.Any(m => m != null && files.Contains(AssetDatabase.GetAssetPath(m)))) continue;
                var paper = r.GetComponent<BoardPaper>();
                Assert.IsNotNull(paper, parent.name + "/" + r.name + ": " + r.sharedMaterial.name + " taşıyor ama BoardPaper'ı yok (ışık haritası yerinden okunmaz)");
                found.Add(paper);
            }
            return found;
        }

        /// <summary>Kâğıdın ön yüzünün <paramref name="frame"/> yerelindeki z'si (izleyiciye doğru eksi).</summary>
        static float FrontZ(BoardPaper paper, Transform frame)
        {
            var b = paper.GetComponent<MeshFilter>().sharedMesh.bounds;
            return frame.InverseTransformPoint(paper.transform.TransformPoint(new Vector3(b.center.x, b.center.y, b.min.z))).z;
        }

        /// <summary>
        /// Panoda kâğıt beklenen her yer ve pano yüzünden uzaklığı (Ek5-V248): mantarda ve cepte <c>paperLiftMm</c>, kâğıt üstünde <c>onPaper</c>,
        /// yığının alttakileri <c>stackStep</c> arayla arkada. <c>scene</c>: kâğıdı sahnede duran öğenin, parçası taşınınca canlıya geçen yolu
        /// (kartlar Play'de kurulur: null).
        /// </summary>
        List<(string name, Rect px, float lift, string scene)> PaperPlaces()
        {
            float board = BoardLayout.PaperLiftMm;
            const string l = "board.layoutMm.";
            var own = new Dictionary<string, string>
            {
                { "band.field", l + "pockets.tek" }, { "band.bosta", l + "bosta" }, { "band.material", l + "materialBand" }, { "band.kit", l + "kitBand" },
                { "band.develop", l + "develop.band" }, { "order.paper", l + "order" }, { "folder.paper", l + "folder" },
                { "develop.har", l + "pockets.gelis_har" }, { "develop.can", l + "pockets.gelis_can" }
            };
            var list = new List<(string, Rect, float, string)>();
            foreach (var (name, px) in Ground().Where(g => !g.name.StartsWith("pocket.") && !g.name.StartsWith("band.")).Concat(Group("band")))
                list.Add((name, px, board, own.TryGetValue(name, out var path) ? path : name.StartsWith("band.") ? l + "pockets." + name.Substring(5) : null));
            foreach (var (name, px, host, _) in Nested()) list.Add((name, px, host.StartsWith("pocket.") ? board : OnPaperMm, name == "deck.top" ? l + "deck" : null));
            for (int i = 1; i < (int)v8["px"]["deck"]["count"]; i++) list.Add(("deck.under[" + i + "]", DeckSheet(i), board - StackStepMm * i, l + "deck"));
            return list;
        }

        Rect DeckSheet(int i) => Shift(Px("deck.top"), (float)v8["px"]["deck"]["step"][0] * i, (float)v8["px"]["deck"]["step"][1] * i);

        /// <summary>
        /// Kâğıt pano yüzünden 0,5 ± 0,05 mm önde: token, BoardLayout ve kâğıt mesh'lerinin z'si; kayıtlı sahnedeki her yeni kâğıt da (F2–F9 bağlar).
        /// Tasarımda yeri olmayan kâğıt, bileşeni eksik kâğıt ve parçası taşındığı hâlde sahnede bulunmayan kâğıt hatadır.
        /// </summary>
        [Test]
        public void Papers_SitHalfMillimetreOffTheBoard()
        {
            Assert.AreEqual(0.5f, BoardLayout.PaperLiftMm, 0.05f, "paperLiftMm");
            Assert.AreEqual(0.5f, (BoardLayout.FaceZ - BoardLayout.PaperZ) * 1000f, 0.05f, "BoardLayout.PaperZ");
            Assert.AreEqual(0.5f, (BoardLayout.FaceZ - (float)Next("board.k4.z.paper")) * 1000f, 0.05f, "board.k4.z.paper");
            var places = PaperPlaces();
            var seen = new HashSet<string>();
            // Ek5-F6: iş emrinin parçaları Body'nin yanında (İş emri); formun dördüncü yuvası tasarımda yok (yalnız dört girdide, Rev3WorkOrderViewTests)
            var fourth = body.GetComponentInParent<PlanningBoardView>(true).GetComponentInChildren<WorkOrderView>(true).Slots[BoardLayout.OrderSlotCount - 1].transform;
            foreach (var paper in PapersIn(body.GetComponentInParent<PlanningBoardView>(true).transform).Where(p => !p.transform.IsChildOf(fourth)))
            {
                var mm = paper.RectMm;
                var hit = places.Select(p => (p.name, p.lift, mm: BoardLayout.PxToMm(p.px)))
                    .Where(p => (p.mm.center - mm.center).magnitude < 2f && Mathf.Abs(p.mm.width - mm.width) < 2f && Mathf.Abs(p.mm.height - mm.height) < 2f)
                    .OrderBy(p => (p.mm.center - mm.center).sqrMagnitude).ToList();
                Assert.IsNotEmpty(hit, paper.name + " " + mm + " mm: board.k4v8.px'te karşılığı yok (yeri yanlış ya da öğe tokena eklenmeli)");
                Assert.AreEqual(hit[0].lift, (BoardLayout.FaceZ - FrontZ(paper, body)) * 1000f, 0.05f, hit[0].name + " (" + paper.name + ") pano yüzüne uzaklık mm");
                seen.Add(hit[0].name);
            }
            foreach (var p in places.Where(p => p.scene != null)) Assert.Contains(p.name, seen.ToList(), p.scene + " taşındı, kâğıdı sahnede yok");
            TestContext.WriteLine("sahnede yeni kâğıt " + seen.Count);
        }

        /// <summary>
        /// Play'de kurulan kartların derinliği (Ek5-V248). Kartın kökü <see cref="BoardLayout.CardZ"/>'de, ön yüzü prefab'ındaki kâğıttadır; toplam
        /// mantarda 0,5, kâğıt üstünde 1,0 mm.
        /// Yeni derinlikte kâğıt, tasarımdaki yerinden ±1 px'ten çok kaymaz.
        /// </summary>
        [Test]
        public void Cards_RestAtPaperDepth_WhenTheirPartMoves()
        {
            const string prefabs = "Assets/Corrigible/Desk/Prefabs/Rev3Board/";
            float board = BoardLayout.PaperLiftMm;
            var slips = Group("slip").ToList();
            Rect[] Slips(bool develop) => slips.Where(x => x.name.StartsWith("slip.gelis_") == develop).Select(x => x.px).ToArray();
            Rect[] Rows(string path, string step, string count) => Row(path, step, count).Select(x => x.px).ToArray();
            var rows = new List<(string name, float level, float want, string prefab, string path, string stage, Rect[] px)>
            {
                ("kişi fişi", BoardLayout.PocketLevel, board, "PersonCard", "cards.sizesMm.person", "F3", Slips(false)),
                ("hammadde kartı", BoardLayout.MaterialLevel, board, "MaterialCard", "cards.sizesMm.material", "F8", Rows("material.card", "material.step", "material.count")),
                ("iş emri yuva kâğıdı", BoardLayout.ChipLevel, OnPaperMm, "ChipCard", "board.layoutMm.orderSlotSize", "F6", Rows("order.slot", "order.slotStep", "order.slotCount")),
                ("tarif kartı", BoardLayout.RecipeLevel, OnPaperMm, "RecipeCard", "cards.sizesMm.recipeStrip", "F6", new[] { Px("order.recipe") }),
                // Gelişim kâğıdı 0,5 mm'de: yuvadaki fiş onun önünde, kendi seviyesinde (Ek5-F3, F9)
                ("gelişim fişi", BoardLayout.DevelopLevel, OnPaperMm, "PersonCard", "cards.sizesMm.person", "F3", Slips(true))
            };
            for (int i = 0; i < 3; i++)
            {
                rows.Add(("kit kâğıdı " + i, BoardLayout.ItemLevel(i), board, "ItemCard", "cards.sizesMm.itemChip", "F4", Group("kitPaper").Select(x => x.px).ToArray()));
                rows.Add(("deste " + i, BoardLayout.DeckClosedLevel(i), board - StackStepMm * i, null, "board.layoutMm.deck", "F5", new[] { DeckSheet(i) }));
                rows.Add(("depo kiti " + i, BoardLayout.KitLevel(i), board - StackStepMm * i, "ItemCard", "cards.sizesMm.itemDepot", "F8", Rows("kit.card", "kit.step", "kit.count")));
            }
            var eye = body.InverseTransformPoint(camera.position);
            float ShiftPx(float lift, Rect[] px)
            {
                float worst = 0, z = BoardLayout.FaceZ - lift / 1000f;
                foreach (var r in px)
                foreach (var corner in new[] { r.min, r.max, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin) })
                {
                    var p = BoardLayout.MmToLocal(BoardLayout.PxToMm(corner), z);
                    var onPaper = eye + (p - eye) * ((BoardLayout.PaperZ - eye.z) / (z - eye.z));
                    worst = Mathf.Max(worst, (BoardLayout.MmToPx(BoardLayout.LocalToMm(onPaper)) - corner).magnitude);
                }
                return worst;
            }
            foreach (var (name, level, want, prefab, path, stage, px) in rows)
            {
                float rootMm = (BoardLayout.FaceZ - BoardLayout.CardZ(level)) * 1000f;
                Assert.Greater(want, 0.1f, name + ": pano yüzünün önünde");
                Assert.LessOrEqual(ShiftPx(want, px), 1f, name + ": yeni derinlikte yer kayması px");
                TestContext.WriteLine($"{name}: kök {rootMm:F2} mm ({ShiftPx(rootMm, px):F2} px) → {want:F2} mm ({ShiftPx(want, px):F2} px) · {stage}");
                var fronts = new List<float> { 0 };
                if (prefab != null)
                {
                    var card = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs + prefab + ".prefab");
                    Assert.IsNotNull(card, prefab);
                    var papers = PapersIn(card.transform);
                    if (papers.Count > 0) fronts = papers.Select(p => -FrontZ(p, card.transform) * 1000f).ToList();
                }
                // Ek5-F3 (F1 devri): parçası taşınmış kartın prefab'ında yeni kâğıt olmalı; yoksa derinlik bakılmadan yeşil kalır
                if (prefab != null) Assert.AreNotEqual(0, PapersIn(AssetDatabase.LoadAssetAtPath<GameObject>(prefabs + prefab + ".prefab").transform).Count,
                    name + " (" + stage + "): " + path + " taşındı, " + prefab + " prefab'ında yeni K4 kâğıdı yok");
                foreach (float front in fronts) Assert.AreEqual(want, rootMm + front, 0.05f, name + " (" + stage + ", " + path + " taşındı): kâğıdın ön yüzü pano yüzünden mm");
            }
        }

        static IEnumerable<Material> NewMaterials() =>
            AssetDatabase.FindAssets(MaterialPrefix + " t:Material", new[] { "Assets/Corrigible/Desk/Art/Rev6/Ek5" })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => Path.GetFileName(p).StartsWith(MaterialPrefix))
                .Select(AssetDatabase.LoadAssetAtPath<Material>);

        /// <summary>Panonun hiçbir yeni malzemesi (F1'in ve F2–F9'un <c>e5_k4_*</c>'ı) ışıksız değil.</summary>
        [Test]
        public void NewMaterials_AreLit()
        {
            var all = NewMaterials().ToList();
            Assert.GreaterOrEqual(all.Count, Rev6Ek5BoardPapers.PaperPaths().Count, "e5_k4_* malzemeleri");
            foreach (var m in all)
            {
                Assert.IsNotNull(m.shader, m.name);
                StringAssert.DoesNotContain("Unlit", m.shader.name, m.name);
                Assert.IsFalse(m.shader.name.Contains("Error"), m.name + ": " + m.shader.name);
            }
            TestContext.WriteLine(all.Count + " malzeme: " + string.Join(", ", all.Select(m => m.name)));
        }

        /// <summary>Kâğıt malzemeleri tokendan: grenli K4 kâğıdı (<c>grain.shader</c>), parlamasız, ışık haritası ve geçiş bağlı; taban = T⁻¹(§2.3 rengi, kâğıdın ortası) / scale.</summary>
        [Test]
        public void PaperMaterials_FollowTokens()
        {
            var light = v8["light"];
            float scale = (float)light["scale"];
            Assert.AreEqual(scale, BoardPaperLight.Scale, 1e-4f);
            foreach (var pair in Rev6Ek5BoardPapers.PaperPaths())
            {
                var spec = v8["paper"][pair.Key];
                bool dark = (bool)spec["dark"];
                var m = AssetDatabase.LoadAssetAtPath<Material>(pair.Value);
                Assert.IsNotNull(m, pair.Value);
                Assert.AreEqual((string)v8["grain"]["shader"], AssetDatabase.GetAssetPath(m.shader), m.name);
                foreach (var k in new[] { "_SPECULARHIGHLIGHTS_OFF", "_ENVIRONMENTREFLECTIONS_OFF" }) Assert.IsTrue(m.IsKeywordEnabled(k), m.name + " " + k);
                Assert.AreEqual((string)light[dark ? "mapDark" : "map"], Path.GetFileName(AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap"))), m.name + " harita");
                Assert.AreEqual((string)(spec["texture"] ?? light[dark ? "shadeDark" : "shade"]), Path.GetFileName(AssetDatabase.GetAssetPath(m.GetTexture("_DetailAlbedoMap"))), m.name + " geçiş");
                Assert.AreEqual((string)v8["colors"][pair.Key], (string)spec["design"], pair.Key + " rengi");
                ColorUtility.TryParseHtmlString((string)spec["design"], out var design);
                ColorUtility.TryParseHtmlString((string)spec["base"], out var want);
                // §2.3: üstte %10 beyaz, altta %10 kahve (90, 60, 20); ortada ikisinin yarısı
                var mid = design * 0.9f + new Color((255 + 90) / 2f, (255 + 60) / 2f, (255 + 20) / 2f) / 255f * 0.1f;
                var got = BoardPaperLight.BaseLinear(mid).gamma;
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(want[i], got[i], 1.5f / 255f, pair.Key + " taban kanal " + i);
                    Assert.AreEqual(want[i], m.GetColor("_BaseColor")[i], 0.6f / 255f, m.name + " _BaseColor kanal " + i);
                }
            }
        }

        /// <summary>Ek5-F12a · gren bütün K4 kâğıtlarında: sahnedeki ve kart prefab'larındaki her kâğıt (kâğıt malzemeli her çizici) ortak dokuyu kâğıdın
        /// kendi köşesinden, K4'te bir nokta bir piksel okur (<see cref="BoardPaper"/> yeri yazar; gren kâğıtla taşınır). Güç tokendaki yoğunluktan;
        /// tasarımın grensiz kâğıtlarında (yuva, tarif, deste) 0.</summary>
        [Test]
        public void Grain_OnEveryK4Paper()
        {
            var g = v8["grain"];
            var keys = Rev6Ek5BoardPapers.PaperPaths();
            var of = keys.ToDictionary(p => p.Value, p => p.Key);
            string map = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)g["file"];
            float perPx = (float)v8["pxPerMm"] / (int)g["size"];
            foreach (var pair in keys)
            {
                var spec = v8["paper"][pair.Key];
                var m = AssetDatabase.LoadAssetAtPath<Material>(pair.Value);
                Assert.AreEqual(map, AssetDatabase.GetAssetPath(m.GetTexture("_GrainMap")), m.name + " ortak gren dokusu");
                var tiling = m.GetVector("_GrainTiling");
                Assert.AreEqual(BoardLayout.InnerWidthMm * perPx, tiling.x, 1e-3f, m.name + " bir nokta bir piksel (x)");
                Assert.AreEqual(BoardLayout.InnerHeightMm * perPx, tiling.y, 1e-3f, m.name + " bir nokta bir piksel (y)");
                ColorUtility.TryParseHtmlString((string)spec["design"], out var design);
                float amount = (float)spec["grain"], shown = (float?)spec["shown"] ?? 1, resample = (float?)spec["resample"] ?? 1;
                var gain = m.GetVector("_GrainGain");
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(Rev6Ek5BoardPapers.GrainGain(design[i] * shown, amount * resample), gain[i], 1e-4f, m.name + " gren gücü, kanal " + i);
                    Assert.AreEqual(amount > 0, gain[i] > 0, m.name + " gren var/yok");
                }
            }
            CollectionAssert.AreEquivalent(new[] { "slot", "deckTop", "deckUnder" }, keys.Keys.Where(k => (float)v8["paper"][k]["grain"] == 0), "tasarımda (k4v8.js) grain() çağrılmayan kâğıtlar");

            var used = new HashSet<string>();
            void Check(IEnumerable<MeshRenderer> renderers, string where)
            {
                foreach (var r in renderers)
                    foreach (var m in r.sharedMaterials.Where(m => m != null))
                    {
                        if (!of.TryGetValue(AssetDatabase.GetAssetPath(m), out var key)) continue;
                        used.Add(key);
                        Assert.IsNotNull(r.GetComponent<BoardPaper>(), where + "/" + r.name + ": kâğıdın yerini BoardPaper yazmalı (gren köşeden sayılır)");
                    }
            }
            Check(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true)), "sahne");
            foreach (var card in new[] { "PersonCard", "ItemCard", "MaterialCard", "ChipCard", "RecipeCard" })
                Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Board/" + card + ".prefab").GetComponentsInChildren<MeshRenderer>(true), card);
            CollectionAssert.AreEquivalent(keys.Keys, used, "her kâğıt türü panoda ya da kartlarda kullanılıyor");

            // Doku: beyaz gürültü (ortası 0,5, düzgün dağılım, komşu ilintisi 0), döşenir, uzakta mip'le söner (kaynama yok)
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(map);
            int n = (int)g["size"];
            Assert.AreEqual(new Vector2Int(n, n), new Vector2Int(tex.width, tex.height));
            Assert.AreEqual(TextureWrapMode.Repeat, tex.wrapMode);
            Assert.Greater(tex.mipmapCount, 1, "mip");
            var v = tex.GetPixels(0).Select(c => (double)c.r - 0.5).ToArray();
            double var0 = v.Sum(x => x * x) / v.Length, next = Enumerable.Range(0, v.Length - 1).Sum(i => v[i] * v[i + 1]) / v.Length / var0;
            Assert.AreEqual(0, v.Average(), 0.01, "ortalama: kâğıdın rengi değişmez");
            Assert.AreEqual(Math.Sqrt(1 / 12.0), Math.Sqrt(var0), 0.01, "düzgün dağılım");
            Assert.AreEqual(0, next, 0.02, "komşu ilintisi");
        }

        /// <summary>
        /// Eğik kâğıtların (kişi fişi, kit kâğıdı) kenarı sürekli yumuşar (Ek5-F12b): dört örnekli yumuşatma 0,2 derecelik kenarda 1 px'lik görünür
        /// kırık veriyordu (K4'te ölçüldü: 12 kâğıdın 24 kenarında ortalama 0,37, en çok 0,64 px; tasarımda 0,10 ve 0,33). Kâğıt 1 px içeride,
        /// çevresindeki şerit kapsamı UV'den hesaplar; şeridin üstüne düşen iki gölge (üst bant, fişin iğnesi) ondan sonra çizilir.
        /// </summary>
        [Test]
        public void TiltedPapers_HaveAnAnalyticEdge()
        {
            var edge = v8["edge"];
            Assert.AreEqual(1f, (float)edge["insetPx"]);
            Assert.GreaterOrEqual((float)edge["reachPx"], 0.5f, "kapsam kenarın yarım piksel dışında biter");
            var tint = Rev6Ek5BoardParts.Tint;
            var over = Rev6Ek5BoardParts.TintOver;
            Assert.AreSame(tint.shader, over.shader);
            Assert.Greater((int)edge["queue"], tint.renderQueue, "şerit kâğıt gölgelerinden sonra");
            Assert.Greater(over.renderQueue, (int)edge["queue"], "kâğıdın üstüne düşen gölge şeritten sonra");
            Assert.Less(over.renderQueue, 3000, "yazılardan önce");
            var cards = new[] { ("person", "PersonCard", "Face/Kâğıt", new Vector2(200, 116)), ("kitPaper", "ItemCard", "Cep yüzü/Kâğıt", new Vector2(200, 26)) };
            CollectionAssert.AreEquivalent(cards.Select(c => c.Item1), edge["papers"].Select(p => (string)p));
            foreach (var (key, prefab, path, px) in cards)
            {
                var card = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Board/" + prefab + ".prefab");
                var paper = card.transform.Find(path).GetComponent<MeshRenderer>();
                Assert.AreEqual(2, paper.sharedMaterials.Length, prefab + ": kâğıt ve kenar şeridi");
                Material sheet = paper.sharedMaterials[0], strip = paper.sharedMaterials[1];
                Assert.AreEqual(Rev6Ek5BoardPapers.PaperPaths()[key], AssetDatabase.GetAssetPath(sheet));
                Assert.AreEqual(Rev6Ek5BoardPapers.EdgePath((JObject)v8, key), AssetDatabase.GetAssetPath(strip));
                Assert.AreSame(sheet.shader, strip.shader);
                foreach (var map in new[] { "_BaseMap", "_DetailAlbedoMap", "_GrainMap" }) Assert.AreSame(sheet.GetTexture(map), strip.GetTexture(map), prefab + " " + map);
                foreach (var value in new[] { "_BaseColor", "_GrainGain", "_GrainTiling" }) Assert.AreEqual(sheet.GetVector(value), strip.GetVector(value), prefab + " " + value);
                Assert.AreEqual(0f, sheet.GetFloat("_Surface"));
                Assert.AreEqual(1f, sheet.GetFloat("_ZWrite"));
                Assert.AreEqual(1f, strip.GetFloat("_Surface"));
                Assert.AreEqual(0f, strip.GetFloat("_ZWrite"));
                Assert.AreEqual((int)edge["queue"], strip.renderQueue);
                Assert.AreEqual(V(edge["power"]), (Vector2)strip.GetVector("_EdgePower"));

                var mesh = paper.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(2, mesh.subMeshCount);
                Assert.AreEqual(new Bounds(Vector3.zero, new Vector3(1, 1, 0)), mesh.bounds, "BoardPaper kâğıdın yerini sınırdan okur");
                var v = mesh.vertices;
                var uv = mesh.uv;
                for (int i = 0; i < v.Length; i++) Assert.AreEqual(0f, ((Vector2)v[i] + Vector2.one * 0.5f - uv[i]).magnitude, 1e-5f, "UV kâğıdın 0–1'i");
                float Half(int sub, bool x) => mesh.GetIndices(sub).Max(i => x ? v[i].x : v[i].y);
                for (int axis = 0; axis < 2; axis++)
                {
                    float size = px[axis];
                    Assert.AreEqual(size / 2 - 1, Half(0, axis == 0) * size, 0.01f, prefab + ": kâğıt 1 px içeride");
                    Assert.AreEqual(size / 2 + (float)edge["reachPx"], Half(1, axis == 0) * size, 0.01f, prefab + ": şerit kâğıttan taşar");
                }
                Assert.IsTrue(mesh.GetIndices(1).All(i => v[i].z < 0), prefab + ": şerit kâğıdın önünde");
            }
            var pin = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Board/PersonCard.prefab").transform.Find("Face/Raptiye gölgesi").GetComponent<MeshRenderer>();
            Assert.AreSame(over, pin.sharedMaterial, "fişin iğne gölgesi şeridin üstünde");
            // Kayıt 28: BASKIN KADROSU bandı eski uzman başlıklarının yerinde, gölgesi kadro fişlerine düşer
            foreach (var job in new[] { "kadro", "gozet", "uret", "mutf" })
                Assert.AreSame(over, body.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Gölge" && r.transform.parent.name == "Bant · " + job).sharedMaterial, job + ": bandın fişe düşen gölgesi şeridin üstünde");
        }

        /// <summary>
        /// Panodan kalkan kart bütün parçalarıyla, altında kalanlardan sonra çizilir (Ek5-F12b düzeltmesi): yoksa gölgesi, daha geç kuyruktaki
        /// kenar şeritlerini karartamaz ve eğik kâğıtların kenarında 1 px'lik açık çizgi kalır. Duran kartların sırası 0'dır (kabul karesi).
        /// </summary>
        [Test]
        public void LiftedCard_DrawsAfterTheCardsBehindIt()
        {
            foreach (var kind in new[] { "PersonCard", "ItemCard", "MaterialCard", "ChipCard", "RecipeCard" })
            {
                var card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Board/" + kind + ".prefab"), body).GetComponent<BoardCardView>();
                try
                {
                    int Order(string when)
                    {
                        var orders = card.GetComponentsInChildren<Renderer>(true).Select(r => r.sortingOrder).Distinct().ToArray();
                        Assert.AreEqual(1, orders.Length, kind + ", " + when + ": bütün parçalar aynı sırada");
                        return orders[0];
                    }
                    Assert.AreEqual(0, Order("prefab"));
                    foreach (var (level, where) in new[] { (BoardLayout.PocketLevel, "cepte"), (BoardLayout.DevelopLevel, "gelişimde"), (BoardLayout.ChipLevel, "iş emrinde"), (BoardLayout.DeckClosedLevel(2), "destede"), (BoardLayout.KitLevel(2), "depoda") })
                    {
                        card.Place(new Vector3(0, 0, BoardLayout.CardZ(level)), 0);
                        Assert.AreEqual(0, Order(where), kind + ", " + where);
                    }
                    card.Place(new Vector3(0, 0, BoardLayout.CardZ(BoardLayout.HandLevel(1, 2))), 0);
                    int under = Order("açık elde");
                    Assert.Greater(under, 0, kind + ": açık el panonun önünde");
                    card.Place(new Vector3(0, 0, BoardLayout.CardZ(BoardLayout.HandLevel(0, 2))), 0);
                    Assert.Greater(Order("açık elin üstünde"), under, kind + ": öndeki kart sonra");
                    card.Place(new Vector3(0, 0, BoardLayout.CardZ(BoardLayout.PocketLevel)), 0);
                    card.SetLift((float)root.SelectToken("cards.hoverLiftMm"), 0, 0);
                    Assert.Greater(Order("elde"), 0, kind + ", elde");
                    card.SetLift(0, 0, 0);
                    Assert.AreEqual(0, Order("bırakıldı"), kind + ", bırakıldı");
                }
                finally { Object.DestroyImmediate(card.gameObject); }
            }
        }

        /// <summary>Işık haritası ölçüldüğü lambaya ait: K4'te lambanın şiddeti, rengi ya da çerezi değişirse harita yeniden ölçülür (adim_Ek5-F1.md).</summary>
        [Test]
        public void LightMap_MeasuredWithTheCurrentLamp()
        {
            var light = v8["light"];
            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.IsTrue(recipe.TryGet(SiginakPose.Shelf, out var entry));
            Assert.AreEqual((float)light["measuredLamp"], entry.lights.Single(x => x.id == "boardLamp").intensity, 1e-3f, "K4 pano lambası şiddeti");
            var lamp = body.GetComponentsInChildren<Light>(true).Single(x => x.name == "BoardLamp");
            Assert.AreEqual((string)light["measuredLampColor"], "#" + ColorUtility.ToHtmlStringRGB(lamp.color), "lamba rengi");
            Assert.AreEqual((string)light["measuredCookie"], lamp.cookie != null ? lamp.cookie.name : null, "çerez");
            using var sha = SHA1.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(AssetDatabase.GetAssetPath(lamp.cookie)))).Replace("-", "").ToLowerInvariant();
            Assert.AreEqual((string)light["measuredCookieSha1"], hash, "çerez dosyası");
        }

        /// <summary>BoardPaper haritayı kâğıdın yerinden, geçişi kâğıdın boyundan örnekletir; kâğıt taşınınca izler.</summary>
        [Test]
        public void BoardPaper_SamplesItsOwnPlace()
        {
            var board = new GameObject("pano");
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            try
            {
                board.transform.SetPositionAndRotation(new Vector3(3, 1, -2), Quaternion.Euler(0, 90, 0));
                go.transform.SetParent(board.transform, false);
                var mm = BoardLayout.PxToMm(Px("order.paper"));
                go.transform.localPosition = BoardLayout.MmToLocal(mm.center, BoardLayout.PaperZ);
                go.transform.localScale = new Vector3(mm.width / 1000f, mm.height / 1000f, 1);
                var paper = go.AddComponent<BoardPaper>();
                paper.Configure(board.transform);
                var got = paper.RectMm;
                Assert.AreEqual(0, (got.center - mm.center).magnitude, 0.05f);
                Assert.AreEqual(mm.width, got.width, 0.05f);
                var block = new MaterialPropertyBlock();
                go.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                var map = block.GetVector("_BaseMap_ST");
                var shade = block.GetVector("_DetailAlbedoMap_ST");
                foreach (var uv in new[] { Vector2.zero, Vector2.one, new Vector2(0.25f, 0.7f) })
                {
                    var onMap = new Vector2(uv.x * map.x + map.z, uv.y * map.y + map.w);
                    Assert.AreEqual((mm.x + uv.x * mm.width) / BoardLayout.InnerWidthMm, onMap.x, 1e-3f, "harita u");
                    Assert.AreEqual(1 - (mm.y + (1 - uv.y) * mm.height) / BoardLayout.InnerHeightMm, onMap.y, 1e-3f, "harita v");
                    Assert.AreEqual(uv.x, onMap.x * shade.x + shade.z, 1e-3f, "geçiş u");
                    Assert.AreEqual(uv.y, onMap.y * shade.y + shade.w, 1e-3f, "geçiş v");
                }
            }
            finally { Object.DestroyImmediate(board); }
        }

        /// <summary>Ton eğrisinin tersi doğru; mürekkep lambanın altında koyulur, karanlık kenarda açılır.</summary>
        [Test]
        public void Ink_FollowsTheLight()
        {
            foreach (float x in new[] { 0f, 0.01f, 0.1f, 0.5f, 1f, 1.8f, 3f }) Assert.AreEqual(x, BoardPaperLight.InverseTonemap(BoardPaperLight.Tonemap(x)), 2e-3f * Mathf.Max(1, x), "T⁻¹(T(" + x + "))");
            Assert.AreEqual(0.6311f, BoardPaperLight.Tonemap(1f), 1e-3f, "URP Neutral, 1,0");
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek5BoardPapers.TexturesDir + "/" + (string)v8["light"]["mapDark"]);
            Assert.IsTrue(map != null && map.isReadable, "koyu harita okunur");
            ColorUtility.TryParseHtmlString((string)v8["colors"]["mute"], out var mute);
            var centre = BoardPaperLight.Ink(mute, BoardLayout.PxToMm(new Vector2(800, 170)), map);
            var edge = BoardPaperLight.Ink(mute, BoardLayout.PxToMm(new Vector2(1660, 200)), map);
            Assert.Less(centre.grayscale, mute.grayscale * 0.75f, "lambanın altında");
            Assert.Greater(edge.grayscale, mute.grayscale * 1.5f, "dosyanın karanlık köşesinde");
        }

        // ---------------------------------------------------------------- Ek5-F2: cepler, bantlar, başlık, parıltı

        /// <summary>Yedi cep §2.2'nin yerinde (±1 px), yüzü mantarın 0,1 mm önünde; dolgu, çerçeve ve gölge tek saydam malzemede; bırakma alanı aynı yerde.</summary>
        [Test]
        public void Pockets_SitOnDesignPx_WithTheirDropZones()
        {
            foreach (var (key, job) in new[] { ("tek", "tek"), ("emp", "emp"), ("ana", "ana"), ("gozet", "watch"), ("uret", "craft"), ("mutf", "cook"), ("bosta", (string)null) })
            {
                var want = BoardLayout.PxToMm(Px("pocket." + key));
                var mesh = body.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Cep · " + key);
                var b = mesh.sharedMesh.bounds;
                var min = BoardLayout.LocalToMm(body.InverseTransformPoint(mesh.transform.TransformPoint(new Vector3(b.min.x, b.max.y, 0))));
                var max = BoardLayout.LocalToMm(body.InverseTransformPoint(mesh.transform.TransformPoint(new Vector3(b.max.x, b.min.y, 0))));
                Assert.AreEqual(0, (min - want.min).magnitude, 0.9f, key + " sol üst mm");
                Assert.AreEqual(0, (max - want.max).magnitude, 0.9f, key + " sağ alt mm");
                Assert.AreEqual((string)v8["tint"]["file"], mesh.GetComponent<MeshRenderer>().sharedMaterial.name, key + " malzemesi");
                var zone = job == null ? BoardLayout.Bosta : BoardLayout.Pocket(job);
                Assert.AreEqual(0, (zone.min - want.min).magnitude + (zone.max - want.max).magnitude, 0.9f, key + " bırakma alanı");
            }
        }

        /// <summary>Bant ve başlık yazılarının rengi tasarımın rengi, köşe rengi ışıktan (BoardInk); karanlık uçta yükseltilmiş malzeme; yazı kâğıdın önünde.</summary>
        [Test]
        public void BandTexts_UseLitInk()
        {
            var want = new Dictionary<string, (string material, string color)>
            {
                ["TXT_P_tek"] = ("courierRaised", "oliveInk"), ["TXT_P_emp"] = ("courierLifted", "oliveInk"), ["TXT_P_ana"] = ("courierOlive", "oliveInk"),
                ["TXT_FieldBand"] = ("courierOlive", "oliveInk"), ["TXT_P_bosta"] = ("courier", "ink"), ["TXT_P_gozet"] = ("courier", "ink"),
                ["TXT_P_uret"] = ("courier", "ink"), ["TXT_P_mutf"] = ("courier", "ink"), ["TXT_P_ham"] = ("courier", "ink"), ["TXT_P_kit"] = ("courier", "ink"),
                ["TXT_P_gelis"] = ("courier", "ink"),
            };
            foreach (var (name, (material, color)) in want)
            {
                var t = body.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(x => x.name == name);
                Assert.AreEqual((string)v8["textMaterials"][material]["file"], t.fontSharedMaterial.name, name + " malzemesi");
                Assert.AreEqual((string)v8["colors"][color], "#" + ColorUtility.ToHtmlStringRGB(t.color), name + " rengi");
                Assert.IsNotNull(t.GetComponent<BoardInk>(), name + " BoardInk");
                Assert.IsNotNull(t.GetComponent<BoardInk>().Map, name + " koyu harita");
                float lift = (BoardLayout.FaceZ - body.InverseTransformPoint(t.transform.position).z) * 1000f;
                Assert.AreEqual(BoardLayout.PaperLiftMm + (float)v8["liftMm"]["ink"], lift, 0.02f, name + " kâğıdın önünde");
            }
            var top = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoardTopRowView>(true)).Single();
            foreach (var (t, color) in new[] { (top.SquadCount, "oliveCount"), (top.CraftCount, "ok"), (top.CookCount, "ok") })
            {
                Assert.AreEqual((string)v8["colors"][color], "#" + ColorUtility.ToHtmlStringRGB(t.color), t.transform.parent.name + " sayısı");
                Assert.IsNotNull(t.GetComponent<BoardInk>(), t.transform.parent.name + " BoardInk");
            }
            Assert.IsNull(body.Find("Başlık alt satırı"), "başlığın alt satırı kalktı");
            Assert.AreEqual((string)v8["top"]["file"], body.Find("Başlık kâğıdı").GetComponent<MeshRenderer>().sharedMaterials.Single().name, "başlık tek kâğıt (Ek5-F9c: alt kenarı kıvrık, kendi mesh'i)");
        }

        /// <summary>
        /// Başlık yazısı tokendan (board.k4.title.text) ve hedefin yerinde (±1 px): sözcüklerin ortası ve taban; kâğıdın kenarları da. Beklenen px hedef/K4.png'den, sözcük
        /// sözcük çapraz ilintiyle ölçüldü (adim_Ek5-F2.md · Düzeltmeler); harf aralığı 0,4 dar kalınca sağ uç 2,4 px kısalıyordu.
        /// </summary>
        [Test]
        public void Title_SitsOnDesignPx()
        {
            var t = body.Find("TXT_Title").GetComponent<TMPro.TMP_Text>();
            var spec = root.SelectToken("board.k4.title.text");
            var at = BoardLayout.LocalToMm(body.InverseTransformPoint(t.transform.position));
            Assert.AreEqual((float)spec["leftMm"], at.x, 0.02f, "sol mm");
            Assert.AreEqual((float)spec["baselineMm"], at.y, 0.02f, "taban mm");
            Assert.AreEqual((float)spec["emMm"] / 100f, t.fontSize, 1e-4f, "em");
            Assert.AreEqual((float)spec["spacing"], t.characterSpacing, 1e-3f, "harf aralığı");
            Assert.AreEqual("VARDİYA PLANI · SIĞINAK 07", t.text);
            t.ForceMeshUpdate();
            var info = t.textInfo;
            Vector2 At(float x, float y) => BoardLayout.MmToPx(BoardLayout.LocalToMm(body.InverseTransformPoint(t.transform.TransformPoint(new Vector3(x, y, 0)))));
            foreach (var (word, centre) in new[] { ("VARDİYA", 503.1f), ("PLANI", 624.6f), ("SIĞINAK", 783.5f), ("07", 878.5f) })
            {
                int from = t.text.IndexOf(word, StringComparison.Ordinal), to = from + word.Length - 1;
                float x = (At(info.characterInfo[from].bottomLeft.x, 0).x + At(info.characterInfo[to].topRight.x, 0).x) / 2;
                Assert.AreEqual(centre, x, 1f, word + " ortası px");
            }
            Assert.AreEqual(87.4f, At(0, info.characterInfo[0].baseLine).y, 1f, "taban px");
            // Kâğıdın kenarları (yarı yükseklik geçişi, hedefte dilimlerin ortancası): üst 433,0–910,2 × 60,0; alt 122,9, sol alt köşe kıvrılıp 430'a açılır (Ek5-F9c)
            var px = MeshPx("Başlık kâğıdı").ToArray();
            NearPx(new Vector2(433.0f, 60.0f), px.OrderBy(p => p.x + p.y).First(), "kâğıt sol üst");
            NearPx(new Vector2(910.2f, 60.0f), px.OrderBy(p => p.y - p.x).First(), "kâğıt sağ üst");
            Assert.AreEqual(122.9f, px.Max(p => p.y), 1f, "kâğıdın alt kenarı px");
            Assert.AreEqual(430f, px.Min(p => p.x), 1f, "kâğıdın kıvrık sol alt köşesi px");
        }

        /// <summary>KİŞİ DOSYASI (Ek5-F7): ad, meslek, etiket ve değerlerin tabanı tasarımın yerinde; satıra sığmayan ustalık bir satır aşağıda,
        /// değerlerin solunda ve "·" olmadan başlar, hiçbir ustalık kâğıdın payını aşmaz.</summary>
        [Test]
        public void Dossier_SitsOnDesignPx_AndSkillsWrap()
        {
            var paper = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PersonFilePaperView>(true)).Single();
            var px = v8.SelectToken("px.folder");
            Vector2 At(Transform t) => BoardLayout.MmToPx(BoardLayout.LocalToMm(body.InverseTransformPoint(t.position)));
            NearPx(V(px["name"]), At(paper.NameText.transform), "ad");
            NearPx(V(px["job"]), At(paper.JobText.transform), "meslek");
            for (int i = 0; i < paper.Labels.Count; i++)
            {
                NearPx(new Vector2((float)px["labelX"], (float)px["rowY"][i]), At(paper.Labels[i].transform), "etiket " + i);
                NearPx(new Vector2((float)px["valueX"], (float)px["rowY"][i]), At(paper.Values[i].transform), "değer " + i);
            }

            var d = new FolderData { Name = "Victor" };
            d.PaperRows.Add(new FolderLine("USTALIK", null));
            foreach (var (name, tier) in new[] { ("Mutfak", 3), ("Üretim", 2), ("Teknisyen", 1), ("EMP", 1), ("Analist", 1) }) d.Skills.Add(new FolderSkill(name, tier));
            paper.Bind(d, null);
            float left = (float)px["valueX"], right = (float)px.SelectToken("skill.right"), row = (float)px["rowY"][0], step = (float)px.SelectToken("skill.lineStep");
            float wide = 2 * (float)px.SelectToken("skill.boxStep") + (float)px.SelectToken("skill.box");
            for (int i = 0; i < paper.Skills.Count; i++)
            {
                var slot = paper.Skills[i];
                bool first = i % 2 == 0;   // iki ustalık bir satıra sığar
                Assert.AreEqual(row + step * (i / 2), At(slot.name.transform).y, 1f, slot.name.text + " satırı");
                if (first) Assert.AreEqual(left, At(slot.name.transform).x, 1f, slot.name.text + " solda başlar");
                Assert.AreEqual(first ? "" : "·", slot.dot.text, slot.name.text + " ayracı");
                Assert.LessOrEqual(At(slot.boxes.transform).x + wide, right + 0.1f, slot.name.text + " payı aşmaz");
            }
        }

        /// <summary>Cep bandının gölgesi alttaki kişi fişinin üst kenarına da düşer (Ek5-F3; tasarımda bant fişin önünde): bandın altından taşan
        /// payı fişin kâğıdının önünde, fişin küçük yazı ve damgalarının arkasında; bandın hizasındaki payı eski yerinde, bandın arkasında.</summary>
        [Test]
        public void BandShadow_FallsOnTheSlipBelow()
        {
            float slip = BoardLayout.CardZ(BoardLayout.PocketLevel), ink = slip - (float)v8["liftMm"]["ink"] / 1000f;
            int bands = 0;
            foreach (var paper in body.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Kâğıt" && f.transform.parent.name.StartsWith("Bant · ")))
            {
                string job = paper.transform.parent.name.Substring("Bant · ".Length);
                bands++;
                var shadow = paper.transform.parent.Find("Gölge").GetComponent<MeshFilter>();
                float bottom = body.InverseTransformPoint(paper.GetComponent<Renderer>().bounds.min).y, front = body.InverseTransformPoint(paper.transform.position).z;
                var at = shadow.sharedMesh.vertices.Select(v => body.InverseTransformPoint(shadow.transform.TransformPoint(v))).ToArray();
                Assert.AreEqual(2, at.Count(v => v.y < bottom - 1e-4f), job + ": gölge bandın altından taşar");
                foreach (var v in at.Skip(4))
                {
                    Assert.Less(v.z, slip - 1e-5f, job + ": taşan pay fişin kâğıdının önünde");
                    Assert.Greater(v.z, ink, job + ": fişin yazısının arkasında");
                }
                foreach (var v in at.Take(4)) Assert.Greater(v.z, front, job + ": bandın hizasındaki pay bandın arkasında");
            }
            Assert.AreEqual(8, bands, "kayıt 28: BASKIN KADROSU (uzman başlıklarının yerinde), dört cep bandı, DEPO'nun iki bandı ve KARAKTER GELİŞTİRME");
        }

        /// <summary>DEPO'nun rafı ve dirsekleri (Ek5-F8) tasarımın yerinde (±1 px): kartların gölgesi üstüne düşer, kartların arkasında; gölge vermez.</summary>
        [Test]
        public void Shelf_SitsBehindTheCards()
        {
            var shelf = body.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Raf");
            var mesh = shelf.sharedMesh;
            var px = mesh.vertices.Select(v => BoardLayout.MmToPx(BoardLayout.LocalToMm(body.InverseTransformPoint(shelf.transform.TransformPoint(v))))).ToArray();
            var want = v8["px"]["shelf"]["brackets"].Append(v8["px"]["shelf"]["rail"]).Select(r => new Rect((float)r[0], (float)r[1], (float)r[2], (float)r[3])).ToArray();
            Assert.AreEqual(4 * want.Length, px.Length, "tahta ve iki dirsek");
            foreach (var r in want)
                foreach (var corner in new[] { r.min, r.max, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin) })
                    Assert.Less(px.Min(p => Vector2.Distance(p, corner)), 0.5f, "rafın köşesi (px) " + corner);
            float lift = (BoardLayout.FaceZ - body.InverseTransformPoint(shelf.transform.position).z) * 1000f;
            Assert.Less(lift, BoardLayout.PaperLiftMm - (float)v8["depot"]["shadowMm"], "kartların ve gölgelerinin arkasında");
            var renderer = shelf.GetComponent<MeshRenderer>();
            Assert.AreSame(Rev6Ek5BoardParts.Shelf, renderer.sharedMaterial);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode);
        }

        /// <summary>KARAKTER GELİŞTİRME (Ek5-F9): bant, iki kâğıt ve içindekiler tasarımın yerinde (±1 px), kâğıdın önünde; fiş yuvayı tam kaplar.</summary>
        [Test]
        public void Develop_SitsOnDesignPx()
        {
            Rect Box(Transform part)
            {
                var b = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector2 a = BoardLayout.LocalToMm(body.InverseTransformPoint(part.TransformPoint(new Vector3(b.min.x, b.max.y)))), z = BoardLayout.LocalToMm(body.InverseTransformPoint(part.TransformPoint(new Vector3(b.max.x, b.min.y))));
                return new Rect(a, z - a);
            }
            Vector2 At(Component c) => BoardLayout.MmToPx(BoardLayout.LocalToMm(body.InverseTransformPoint(c.transform.position)));
            NearPx(Px("band.develop"), Box(body.Find("Cepler ve bantlar/Bant · gelis/Kâğıt")), "bant");
            NearPx(Px("band.develop"), BoardLayout.DevelopBand, "bandın token yeri");
            var px = v8["px"]["develop"];
            foreach (var view in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DevelopmentSlotView>(true)))
            {
                string key = view.Job == Corrigible.Core.PlanningBoardData.DevelopMove ? "har" : "can";
                var paper = Px("develop." + key);
                NearPx(paper, Box(view.transform.Find("Kâğıt")), key + " kâğıdı");
                NearPx(In(paper, px["slot"]), Box(view.EmptyPlace.transform), key + " boş yuvası");
                NearPx(Px("slip.gelis_" + key), BoardLayout.PxToMm(In(paper, px["slot"])), key + ": fiş yuvayı kaplar");
                NearPx(paper.min + V(px["title"]), At(view.Title), key + " başlığı");
                NearPx(paper.min + new Vector2((float)px["valueX"], (float)px["valueY"]), At(view.ValueFrom), key + " değeri");
                NearPx(paper.min + new Vector2((float)px["valueX"], (float)px["noteY"]), At(view.Note), key + " notu");
                var rule = Box(view.transform.Find("Çizgi"));
                NearPx(paper.min + new Vector2(18, 48), BoardLayout.MmToPx(new Vector2(rule.xMin, rule.center.y)), key + " çizgisinin solu");
                NearPx(paper.min + new Vector2(457, 48), BoardLayout.MmToPx(new Vector2(rule.xMax, rule.center.y)), key + " çizgisinin sağı");
                Assert.IsFalse(view.GetComponentsInChildren<Canvas>(true).Any(), key + ": tuval yok");
                foreach (var t in view.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    Assert.IsNotNull(t.GetComponent<BoardInk>(), key + " " + t.name + " BoardInk");
                    Assert.AreEqual(BoardLayout.PaperLiftMm + (float)v8["liftMm"]["ink"], (BoardLayout.FaceZ - body.InverseTransformPoint(t.transform.position).z) * 1000f, 0.02f, key + " " + t.name + " kâğıdın önünde");
                }
            }
        }

        /// <summary>Eski üst sıra mesh'i bölündü: sürüm levhası ve PAFTA çipi (F5) ayrı; boş kit yuvaları Üst sıra'da (F4). Her çerçeve tasarımın kit
        /// kâğıdının yerinde, 200 × 26 px.</summary>
        [Test]
        public void TopRowMesh_IsSplit_AndEmptySlotsSitAtTheKitPapers()
        {
            string[] Names(string node) => body.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == node).sharedMaterials.Select(m => m.name).ToArray();
            CollectionAssert.AreEqual(new[] { (string)v8["top"]["file"] }, Names("K4 üst sıra"));   // Ek5-F9c: boyası ve vidaları tek dokuda
            var top = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoardTopRowView>(true)).Single();
            var papers = Group("kitPaper").ToDictionary(x => x.name.Substring(9), x => x.px);
            Assert.AreEqual(9, top.EmptySlots.Length, "üç kadro cebi, üçer yuva (kayıt 28)");
            for (int i = 0; i < top.EmptySlots.Length; i++)
            {
                var f = top.EmptySlots[i];
                var b = f.sharedMesh.bounds;
                Vector2 a = BoardLayout.LocalToMm(body.InverseTransformPoint(f.transform.TransformPoint(new Vector3(b.min.x, b.max.y)))),
                    z = BoardLayout.LocalToMm(body.InverseTransformPoint(f.transform.TransformPoint(new Vector3(b.max.x, b.min.y))));
                NearPx(papers[BoardLayout.Slots[i / 3] + i % 3], new Rect(a, z - a), f.name);
            }
        }

        /// <summary>K4 parıltısı (Ek5-S124 (b)): profilde yalnız Bloom şiddeti 0; hacim Planning board'da, kapalı ve ağırlığı 0 kaydedilir.</summary>
        [Test]
        public void PoseBloom_OverridesOnlyIntensity_AndRestsDisabled()
        {
            var glow = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoardPoseBloom>(true)).Single();
            Assert.AreEqual("Planning board", glow.transform.parent.name, "SiginakRoom/Planning board altında");
            Assert.IsTrue(body.IsChildOf(glow.transform.parent), "panonun kökünde");
            Assert.AreEqual(0f, glow.Volume.weight, "kayıtlı ağırlık");
            Assert.IsFalse(glow.Volume.enabled, "kayıtlı hacim kapalı");
            Assert.IsTrue(glow.Volume.isGlobal);
            Assert.AreEqual((float)v8["post"]["volumePriority"], glow.Volume.priority);
            var profile = glow.Volume.sharedProfile;
            Assert.AreEqual((string)v8["post"]["profile"], AssetDatabase.GetAssetPath(profile));
            var bloom = (UnityEngine.Rendering.Universal.Bloom)profile.components.Single();
            Assert.AreEqual((float)v8["post"]["bloomIntensity"], bloom.intensity.value);
            Assert.AreEqual(1, bloom.parameters.Count(p => p.overrideState), "yalnız şiddet");
            Assert.IsTrue(bloom.intensity.overrideState && bloom.active);
        }

        // ---------------------------------------------------------------- Ek5-F2b: mantar, çerçeve ve duvardaki iz

        /// <summary>Mantar ve çerçeve (Ek5-S125 (b)): beş LOD da aynı iki malzemede. Ek5-F9c: mantarın dokusu kendinin (ortalaması Ek 4'ün albedosu, öbür
        /// pozlar onu görür; küçük kopyaları var, uzakta kaynamaz), çerçevenin rengi Ek 4'ün malzemesinden; ikisi de mat. Işık payı haritası mantarda
        /// iç alanı, çerçevede dört bandı tam kaplar: UV'den okunan yer, köşenin panodaki yeridir.</summary>
        [Test]
        public void BoardSurface_KeepsItsSource_AndTheShareMapCoversIt()
        {
            Material cork = Rev6Ek5BoardSurface.Cork, frame = Rev6Ek5BoardSurface.Frame, pano = Rev6Ek4RoomMaterials.Load("k4Pano"), cerceve = Rev6Ek4RoomMaterials.Load("k4Cerceve");
            var lods = body.parent.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("SM_Board_LOD")).ToArray();
            Assert.AreEqual(5, lods.Length);
            foreach (var r in lods) CollectionAssert.AreEqual(new[] { frame, cork }, r.sharedMaterials, r.name);
            foreach (var m in new[] { cork, frame }) Assert.AreEqual("Corrigible/K4/BoardLit", m.shader.name, m.name);
            var spec = v8["surface"]["cork"];
            var tex = (Texture2D)cork.GetTexture("_BaseMap");
            Assert.AreEqual((string)spec["texture"], Path.GetFileName(AssetDatabase.GetAssetPath(tex)), "mantarın kendi dokusu");
            Assert.AreNotSame(pano.GetTexture("_BaseMap"), tex, "Ek 4'ün dokusu değil");
            Assert.AreEqual(new Vector2Int((int)spec["size"][0], (int)spec["size"][1]), new Vector2Int(tex.width, tex.height));
            Assert.IsTrue(tex.isDataSRGB, "renk dokusu");
            Assert.Greater(tex.mipmapCount, 5, "küçük kopyalar: uzaktan kaynama yok");
            Assert.GreaterOrEqual(tex.anisoLevel, (int)spec["aniso"], "eğik bakış");
            var file = new Texture2D(2, 2);
            file.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(tex)));
            var texels = file.GetPixels().Select(c => c.linear).ToArray();
            Object.DestroyImmediate(file);
            for (int k = 0; k < 3; k++) Assert.AreEqual((float)spec["base"][k], texels.Average(c => c[k]), 0.03f * (float)spec["base"][k], "ortalama albedo, kanal " + k);
            Assert.IsNull(cork.GetTexture("_BumpMap"), "kabartma ayrı dokuda değil");
            foreach (var m in new[] { cork, frame }) Assert.IsTrue(m.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF") && m.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF"), m.name + " mat");
            Assert.AreEqual(pano.renderQueue, cork.renderQueue, "mantarın çizim sırası");
            Assert.AreEqual(cerceve.GetColor("_BaseColor").ToString("F3"), frame.GetColor("_BaseColor").ToString("F3"));

            foreach (var m in new[] { cork, frame, Rev6Ek5BoardSurface.Wall })
            {
                var map = (Texture2D)m.GetTexture("_ShareMap");
                Assert.IsNotNull(map, m.name + " payı");
                Assert.AreEqual(TextureFormat.RGBAHalf, map.format, map.name);
                Assert.IsFalse(map.isDataSRGB, map.name + " doğrusal");
                Assert.AreEqual(TextureWrapMode.Clamp, map.wrapMode, map.name);
                Assert.IsTrue(map.GetPixels().All(c => c.r > 0 && c.g > 0 && c.b > 0), map.name + ": her yerde pay");
            }
            foreach (var r in lods) Assert.AreEqual(Rev6Ek4RoomMeshes.K4BoardMesh, r.GetComponent<MeshFilter>().sharedMesh.name, r.name + ": beş LOD aynı mesh'te");

            var f = lods.Single(r => r.name == "SM_Board_LOD0").GetComponent<MeshFilter>();
            var v = f.sharedMesh.vertices; var n = f.sharedMesh.normals; var uv = f.sharedMesh.uv;
            for (int slot = 0; slot < 2; slot++)
            {
                var m = lods[0].sharedMaterials[slot];
                // Gölgelendirici payı _BaseMap'in UV'sinden okur
                Vector2 scale = Vector2.Scale(m.GetTextureScale("_ShareMap"), m.GetTextureScale("_BaseMap")),
                    offset = Vector2.Scale(m.GetTextureScale("_ShareMap"), m.GetTextureOffset("_BaseMap")) + m.GetTextureOffset("_ShareMap");
                var front = f.sharedMesh.GetTriangles(slot).Distinct().Where(i => body.InverseTransformDirection(f.transform.TransformDirection(n[i])).z < -0.99f).ToArray();
                Assert.Greater(front.Length, 3, m.name + " ön yüzü");
                var at = front.Select(i => BoardLayout.LocalToMm(body.InverseTransformPoint(f.transform.TransformPoint(v[i])))).ToArray();
                Vector2 min = new Vector2(at.Min(p => p.x), at.Min(p => p.y)), max = new Vector2(at.Max(p => p.x), at.Max(p => p.y));
                if (slot == 0) { StripUv(front.Select(i => (model: (Vector2)body.InverseTransformPoint(f.transform.TransformPoint(v[i])), uv: Vector2.Scale(uv[i], scale) + offset)).ToArray()); continue; }
                for (int k = 0; k < front.Length; k++)
                {
                    var t = Vector2.Scale(uv[front[k]], scale) + offset;
                    Assert.AreEqual(Mathf.InverseLerp(min.x, max.x, at[k].x), t.x, 2e-3f, m.name + " harita u " + at[k]);
                    Assert.AreEqual(1 - Mathf.InverseLerp(min.y, max.y, at[k].y), t.y, 2e-3f, m.name + " harita v " + at[k]);
                }
                TestContext.WriteLine($"{m.name}: ön yüz {min} – {max} mm, {front.Length} köşe");
            }
        }

        /// <summary>Çerçevenin her köşesi haritada kendi bandının yerinde (<see cref="Rev6Ek4RoomMeshes.K4FrameStripUv"/>): boyuna u, kesitte v.</summary>
        static void StripUv((Vector2 model, Vector2 uv)[] at)
        {
            var (o, c) = Rev6Ek4RoomMeshes.K4FrameRects();
            var seen = new HashSet<int>();
            foreach (var (p, uv) in at)
            {
                int band = Mathf.FloorToInt(uv.y * 4);
                seen.Add(band);
                float along = band % 2 == 0 ? Mathf.InverseLerp(o.xMin, o.xMax, p.x) : Mathf.InverseLerp(o.yMin, o.yMax, p.y);
                float across = band == 0 ? Mathf.InverseLerp(o.yMin, c.yMin, p.y) : band == 1 ? Mathf.InverseLerp(o.xMax, c.xMax, p.x)
                    : band == 2 ? Mathf.InverseLerp(o.yMax, c.yMax, p.y) : Mathf.InverseLerp(o.xMin, c.xMin, p.x);
                Assert.Less((Rev6Ek4RoomMeshes.K4FrameStripUv(band, along, across) - uv).magnitude, 2e-3f, "bant " + band + " · " + p);
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, seen, "dört bant");
        }

        /// <summary>Çizilen nesnenin köşeleri K4 pikselinde (kendi derinliğinde).</summary>
        IEnumerable<Vector2> MeshPx(string name)
        {
            var f = body.GetComponentsInChildren<MeshFilter>(true).Single(x => x.name == name);
            var view = new Rev6Ek5BoardProps.View(root);
            var n = f.sharedMesh.normals;   // kameranın gördüğü yüzler (kapağın kilitli yüzü arkada)
            return f.sharedMesh.vertices.Where((_, i) => body.InverseTransformDirection(f.transform.TransformDirection(n[i])).z < 0).Select(p => view.Px(body.InverseTransformPoint(f.transform.TransformPoint(p))));
        }

        /// <summary>
        /// Ek5-F9c (D): üst sıranın levhaları ve başlık kâğıdı kendi mesh'inde, tek boya malzemesinde (<c>top</c>, BoardLit: pay yalnız K4'te) ve hedef
        /// karedeki yerinde (±1 px). MASAYA DÖN'ün ve kapağın parçası, çarpıştırıcısı ve menteşesi değişmedi; yazılar BoardInk'te.
        /// </summary>
        [Test]
        public void TopRowPlates_SitOnDesignPx_InOneMaterial()
        {
            var top = Rev6Ek5BoardProps.Top;
            Assert.AreEqual("Corrigible/K4/BoardLit", top.shader.name);
            Assert.IsNotNull(top.GetTexture("_ShareMap"), "ışık payı");
            foreach (var (name, mesh, px) in new[]
            {
                // Hedef karede ölçülen dış çizgi (adim_Ek5-F9c.md): MASAYA DÖN 219–422 × 58–117, V.014 914–1431 × 56–121, PLAN AÇIK 1442–1697 × 61–115
                ("BackSign", Rev6Ek5BoardProps.BackMesh, Rect.MinMaxRect(219.5f, 58.5f, 422f, 117.2f)),
                ("K4 üst sıra", Rev6Ek5BoardProps.SlateMesh, Rect.MinMaxRect(914.5f, 55.8f, 1431.2f, 121f)),
                ("Flap", Rev6Ek5BoardProps.FlapMesh, Rect.MinMaxRect(1442f, 61f, 1697f, 114.9f)),
            })
            {
                var r = body.GetComponentsInChildren<MeshRenderer>(true).Single(x => x.name == name);
                Assert.AreEqual(mesh, r.GetComponent<MeshFilter>().sharedMesh.name, name);
                Assert.IsTrue(r.sharedMaterials.All(m => m == top), name + ": malzeme");
                var p = MeshPx(name).ToArray();
                NearPx(px.min, new Vector2(p.Min(q => q.x), p.Min(q => q.y)), name + " sol üst");
                NearPx(px.max, new Vector2(p.Max(q => q.x), p.Max(q => q.y)), name + " sağ alt");
            }
            foreach (var path in new[] { "BackSign/TXT_Back", "TXT_Header", "Flap/TXT_FlapA", "Flap/TXT_FlapB" })
            {
                var ink = body.Find(path).GetComponent<BoardInk>();
                Assert.IsNotNull(ink, path + " BoardInk");
                Assert.IsNotNull(ink.Map, path + " koyu harita");
            }
        }

        /// <summary>
        /// Ek5-F9c (C): panonun iki yanındaki çelik dikmeler <c>Planning board</c>'un altında, çarpıştırıcısız. Çerçevenin dışında (arada duvar görünür),
        /// duvara girmez ve duvardan ayrılmaz; HURDA'nın, defterin ve pano yüzünün arkasında. Işık payı yalnız K4'te (BoardLit); K4'te gölgesini çizilmiş
        /// gölge taşır, öbür pozlarda kendisi atar.
        /// </summary>
        [Test]
        public void SidePosts_StandOutsideTheFrame_BehindTheBoard_WithoutColliders()
        {
            var board = body.parent.parent;
            var posts = board.Find("Dikmeler");
            Assert.AreEqual("Planning board", board.name);
            Assert.IsNotNull(posts, "Planning board/Dikmeler");
            Assert.IsEmpty(posts.GetComponentsInChildren<Collider>(true), "çarpıştırıcısız");
            var r = posts.GetComponentsInChildren<MeshRenderer>(true).Single();
            Assert.AreEqual(Rev6Ek5BoardProps.PostsMesh, r.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreSame(Rev6Ek5BoardProps.Posts, r.sharedMaterials.Single());
            Assert.AreEqual("Corrigible/K4/BoardLit", r.sharedMaterial.shader.name, "odanın ışığını alır, payı yalnız K4'te");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, r.shadowCastingMode, "öbür pozlarda gerçek gölge");
            CollectionAssert.Contains(board.GetComponentInChildren<BoardPoseLight>(true).ShadowCasters, r, "K4'te gölgesi çizili");

            var v = posts.GetComponentInChildren<MeshFilter>().sharedMesh.vertices.Select(p => body.InverseTransformPoint(posts.TransformPoint(p))).ToArray();
            var (o, _) = Rev6Ek4RoomMeshes.K4FrameRects();
            foreach (var p in v) Assert.IsTrue(p.x < o.xMin - 0.01f || p.x > o.xMax + 0.01f, "çerçevenin dışında: " + p);
            Assert.IsTrue(v.Any(p => p.x < o.xMin) && v.Any(p => p.x > o.xMax), "iki yanda");
            float wall = (float)v8["posts"]["z"]["wall"], front = v.Min(p => p.z);
            Assert.AreEqual(wall, v.Max(p => p.z), 1e-3f, "arkası duvarın 5 mm önünde (gövde gibi): içine girmez");
            Assert.Greater(front, BoardLayout.FaceZ + 0.005f, "pano yüzünün arkasında");
            Assert.GreaterOrEqual(front, Rev6Ek4RoomMeshes.HurdaBody().zb - 1e-4f, "HURDA kutusunun arkasında");
            Assert.Less(front, Rev6Ek5BoardSurface.WallRect().z, "duvardaki izin önünde");
            var px = MeshPxOf(posts);
            foreach (var (from, to, side) in new[] { (101.6f, 174f, "sol"), (1746f, 1818f, "sağ") })
            {
                var q = px.Where(x => side == "sol" ? x.x < 960 : x.x > 960).ToArray();
                Assert.AreEqual(from, q.Min(x => x.x), 2f, side + " dikmenin sol kenarı px");
                Assert.AreEqual(to, q.Max(x => x.x), 2f, side + " dikmenin sağ kenarı px");
                Assert.IsTrue(q.Min(x => x.y) < 0 && q.Max(x => x.y) > 1080, side + " dikme kareyi boydan boya geçer");
            }
        }

        Vector2[] MeshPxOf(Transform t)
        {
            var view = new Rev6Ek5BoardProps.View(root);
            return t.GetComponentInChildren<MeshFilter>().sharedMesh.vertices.Select(p => view.Px(body.InverseTransformPoint(t.TransformPoint(p)))).ToArray();
        }

        /// <summary>Pay yalnız K4 pozunda: ağırlık genel değerde, düzenleyicide 0. Duvardaki iz kapalı ve ağırlıksız kayıtlı, duvarla çerçevenin ön
        /// yüzü arasında; haritası kenarlarında 1'e söner, yani kenarı görünmez.</summary>
        [Test]
        public void BoardLight_RestsOff_AndTheWallGlowHasNoEdge()
        {
            var light = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoardPoseLight>(true)).Single();
            Assert.AreEqual("Planning board", light.transform.parent.name);
            Assert.AreSame(light.transform.parent.GetComponentInChildren<BoardPoseBloom>(true), light.Pose, "ağırlığın kaynağı K4 parıltısı");
            Assert.AreEqual(0f, Shader.GetGlobalFloat(BoardPoseLight.WeightProperty), "düzenleyicide pay yok");
            var wall = light.Wall;
            Assert.IsFalse(wall.enabled, "kayıtlı iz kapalı");
            Assert.AreSame(Rev6Ek5BoardSurface.Wall, wall.sharedMaterial);
            Assert.AreEqual(0f, wall.sharedMaterial.GetFloat(BoardPoseLight.WallProperty), "malzemede ağırlık 0");
            var (mm, z) = Rev6Ek5BoardSurface.WallRect();
            var at = body.InverseTransformPoint(wall.transform.position);
            Assert.AreEqual(0, (BoardLayout.LocalToMm(at) - mm.center).magnitude, 0.05f, "izin yeri mm");
            Assert.AreEqual(z, at.z, 1e-4f);
            Assert.Greater(at.z, BoardLayout.FaceZ, "pano yüzünün arkasında");
            var map = (Texture2D)wall.sharedMaterial.GetTexture("_ShareMap");
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
                if (x == 0 || x == map.width - 1 || y == map.height - 1) Assert.AreEqual(1f, map.GetPixel(x, y).maxColorComponent, 0.02f, "iz kenarı " + x + ", " + y);

            // Ek5-F9c: sağ dıştaki betonun kabartması izin içinde, yalnız karenin sağ kenarında; kenarlarında çarpan 1 (128), dışında kenar rengi sürer
            var m = wall.sharedMaterial;
            var relief = (Texture2D)m.GetTexture("_ReliefMap");
            var spec = v8["surface"]["wall"]["relief"];
            Assert.AreEqual((string)spec["texture"], Path.GetFileName(AssetDatabase.GetAssetPath(relief)));
            Assert.AreEqual(TextureFormat.R8, relief.format);
            Assert.IsFalse(relief.isDataSRGB, "çarpanın logaritması, renk değil");
            Assert.AreEqual(TextureWrapMode.Clamp, relief.wrapMode);
            Assert.AreEqual((float)spec["range"], m.GetFloat("_ReliefRange"), 1e-4f);
            var dots = relief.GetRawTextureData<byte>();
            for (int y = 0; y < relief.height; y++)
            for (int x = 0; x < relief.width; x++)
                if (x == 0 || y == 0 || x == relief.width - 1 || y == relief.height - 1) Assert.AreEqual(128, dots[y * relief.width + x], "kabartma kenarı " + x + ", " + y);
            Vector2 scale = m.GetTextureScale("_ReliefMap"), shift = m.GetTextureOffset("_ReliefMap");
            var view = new Rev6Ek5BoardProps.View(root);
            for (int k = 0; k < 2; k++)
            {
                var uv = new Vector2((k - shift.x) / scale.x, (1 - k - shift.y) / scale.y);   // kabartmanın sol üstü ve sağ altı, izin UV'sinde
                var px = view.Px(BoardLayout.MmToLocal(new Vector2(mm.xMin + uv.x * mm.width, mm.yMax - uv.y * mm.height), z));
                NearPx(new Vector2((float)spec["px"][2 * k], (float)spec["px"][2 * k + 1]), px, "kabartmanın yeri " + k);
            }
        }
    }
}
