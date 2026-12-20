using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>Taktik harita sunumu: kamera izdüşümü, birim etiketi, Baskin sahnesinin katmanları.</summary>
    public class SadeRaidBoardTests
    {
        const string Root = "Assets/Corrigible/Desk";
        static T Ref<T>(Object owner, string field) where T : Object => new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;

        /// <summary>
        /// Ek 5 · Ek5-B1 (PROMPT_rev6_ek5.md §3.2): baskın kamerası raid_tokens › camera'dan kadrajlanır
        /// (<see cref="SadeRaidCameraFraming.Frame"/>, bileşenin yolu). Tasarımın ızgara formülü 1080p'de ± 0,5 px: ızgara (u, yükseklik, v)
        /// → Unity (u − 4, yükseklik, 4 − v); x = 310 + (u + v)·81,25; y = 532 + (v − u)·57,45 − z·81,25 (G6'nın merkezi (6,5; 0; 2,5)
        /// formülden). 16:10 ve 21:9'da Expand ölçeğiyle (s = min(W/1920, H/1080)): x = W/2 + (x₁₀₈₀ − 960)·s, y = H/2 + (y₁₀₈₀ − 540)·s.
        /// </summary>
        [TestCase(1920, 1080)]
        [TestCase(1920, 1200)]
        [TestCase(3440, 1440)]
        public void Camera_ProjectsGridAndHeightToReferencePixels(int width, int height)
        {
            var theme = RaidTheme.Active;
            Assert.IsNotNull(theme, "Resources/RaidTheme");
            var go = new GameObject("Kamera izdüşüm testi");
            var camera = go.AddComponent<Camera>();
            var target = new RenderTexture(width, height, 16);
            camera.targetTexture = target;
            try
            {
                SadeRaidCameraFraming.Frame(camera, theme, Vector3.zero);
                float scale = Mathf.Min(width / 1920f, height / 1080f);
                Assert.IsTrue(camera.orthographic, "dik izdüşüm");
                Assert.AreEqual(45f, camera.transform.eulerAngles.x, 1e-3f, "Euler x 45");
                Assert.AreEqual(45f, camera.transform.eulerAngles.y, 1e-3f, "Euler y 45");
                Assert.AreEqual(height / scale / (2 * 114.905f), camera.orthographicSize, 1e-4f, "boy (1080p'de 4,69954)");
                Assert.AreEqual(20f, Vector3.Dot(-camera.transform.position, camera.transform.forward), 1e-3f, "uzaklık 20 (Ek4-V156)");
                foreach (var (u, h, v, x1080, y1080) in new[]
                         {
                             (0f, 0f, 0f, 310f, 532f), (1f, 0f, 0f, 391.25f, 474.55f), (0f, 0f, 1f, 391.25f, 589.45f), (8f, 0f, 8f, 1610f, 532f),
                             (0f, 1f, 0f, 310f, 450.75f), (4f, 0f, 4f, 960f, 532f), (6.5f, 0f, 2.5f, 1041.25f, 302.2f),
                         })
                {
                    Vector3 actual = camera.WorldToScreenPoint(new Vector3(u - 4, h, 4 - v));
                    float expectedX = width / 2f + (x1080 - 960) * scale, expectedTop = height / 2f + (y1080 - 540) * scale;
                    string at = "(" + u + ", " + h + ", " + v + ") @ " + width + "×" + height;
                    Assert.AreEqual(expectedX, actual.x, 0.5f, "x izdüşümü " + at);
                    Assert.AreEqual(expectedTop, height - actual.y, 0.5f, "üstten y izdüşümü " + at);
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(target); }
        }

        /// <summary>
        /// Ek5-B1 kabulü (PROMPT_rev6_ek5.md §3.2 "Denetim noktaları"; sahne/R01.json › kamera.izdusum): altı nokta 1080p'de ± 0,5 px. Noktalar
        /// Ek 5'in Unity dünyasında; tahta dünyası = o − (4; 0; −4) (Ek5-V14). 2560 × 1440 ve 3440 × 1440'ta Expand ölçeği 4/3: boy yine
        /// 4,69954 × 1080 / (H / ölçek), noktalar ölçekle büyür.
        /// </summary>
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3440, 1440)]
        public void Camera_Ek5ControlPoints_AtThreeResolutions(int width, int height)
        {
            var theme = RaidTheme.Active;
            Assert.IsNotNull(theme, "Resources/RaidTheme");
            var go = new GameObject("Ek 5 kamera testi");
            var camera = go.AddComponent<Camera>();
            var target = new RenderTexture(width, height, 16);
            camera.targetTexture = target;
            try
            {
                SadeRaidCameraFraming.Frame(camera, theme, Vector3.zero);
                float scale = Mathf.Min(width / 1920f, height / 1080f);
                Assert.AreEqual(4.69954f * 1080f / (height / scale), camera.orthographicSize, 1e-4f, "boy");
                Assert.Less(Quaternion.Angle(Quaternion.Euler(45, 45, 0), camera.transform.rotation), 1e-3f, "Euler (45; 45; 0)");
                foreach (var (name, x, y, z, px, py) in new[]
                         {
                             ("A8 köşesi", 0f, 0f, 0f, 310f, 532f), ("H8 köşesi", 8f, 0f, 0f, 960f, 72.4f), ("A1 köşesi", 0f, 0f, -8f, 960f, 991.6f),
                             ("H1 köşesi", 8f, 0f, -8f, 1610f, 532f), ("merkez", 4f, 0f, -4f, 960f, 532f), ("yükseklik", 0f, 1f, 0f, 310f, 450.7f),
                         })
                {
                    Vector3 actual = camera.WorldToScreenPoint(new Vector3(x - 4, y, z + 4));
                    // Ekran pikseli → 1080p referans pikseli (üstten), tasarımın birimi
                    float refX = 960 + (actual.x - width / 2f) / scale, refY = 540 + (height / 2f - actual.y) / scale;
                    Assert.AreEqual(px, refX, 0.5f, name + " x @ " + width + "×" + height);
                    Assert.AreEqual(py, refY, 0.5f, name + " y @ " + width + "×" + height);
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(target); }
        }

        /// <summary>Ek5-B1: yay yüksekliği pikselden (<c>RaidBoard3D.RisePx</c>) 45°'de 1,4142 × yatay birim; kavisin tepesi ekranda istenen
        /// referans px (× <c>markScale</c>, bütün işaretlerin payı) kadar yükselir. Oran kameradan türer.</summary>
        [Test]
        public void ArcRise_MatchesScreenPixelsAt45Degrees()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            var target = new RenderTexture(1920, 1080, 16);
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).ToArray();
                var board = components.OfType<RaidBoard3D>().Single();
                board.Camera.targetTexture = target;
                components.OfType<SadeRaidCameraFraming>().Single().Refresh();
                const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var rise = typeof(RaidBoard3D).GetMethod("RisePx", Hidden);
                float pixel = (float)typeof(RaidBoard3D).GetProperty("PixelWorld", Hidden).GetValue(board);
                float scale = new SerializedObject(board).FindProperty("markScale").floatValue;
                foreach (float px in new[] { 20f, 90f })
                {
                    float world = (float)rise.Invoke(board, new object[] { px });
                    Assert.AreEqual(1.4142f, world / (pixel * px), 1e-3f, "oran 1,4142");
                    float up = board.Camera.WorldToScreenPoint(Vector3.up * world).y - board.Camera.WorldToScreenPoint(Vector3.zero).y;
                    Assert.AreEqual(px * scale, up, 0.1f, "ekranda " + px + " × " + scale + " px yükselir");
                }
                board.Camera.targetTexture = null;
            }
            finally { EditorSceneManager.CloseScene(scene, true); Object.DestroyImmediate(target); }
        }

        /// <summary>
        /// Ek 4 · E5 B2 (kamera.md §2): kare adı iki yanda aynı kuralla, sq(u, v) = 'ABCDEFGH'[u] + (8 − v) (sstates.js:4), Core (x, y) = tasarım
        /// (u, v); G6 = (6, 2). Kare merkezi tasarım dünyasında (u + 0,5; 0; −(v + 0,5)) = Unity <see cref="RaidBoard3D.W"/> + (4; 0; −4).
        /// </summary>
        [Test]
        public void CellNames_MatchDesignSquares()
        {
            for (int u = 0; u < 8; u++)
            for (int v = 0; v < 8; v++)
            {
                Assert.AreEqual("ABCDEFGH"[u] + (8 - v).ToString(), RaidBoard3D.CellName(u, v), "(" + u + ", " + v + ")");
                var design = RaidBoard3D.W(u, v) + new Vector3(4, -RaidBoard3D.TileTop, -4);
                Assert.Less(Vector3.Distance(new Vector3(u + 0.5f, 0, -(v + 0.5f)), design), 1e-5f, "kare merkezi (" + u + ", " + v + ")");
            }
            Assert.AreEqual("G6", RaidBoard3D.CellName(6, 2));
        }

        [Test]
        public void MachineWalk_FollowsCoreMoveRules()
        {
            // Core robotu yeni plana doğrudan taşır; tahta yürüyüşü aynı kuralla kurar: komşu kareler, duvar/nesne/ekip yok, menzil içinde
            int walks = 0;
            foreach (int seed in new[] { 11, 731, 2024 })
            {
                var b = Baskin.Create(new RaidParams { Seed = seed, Compute = 5 });
                for (int turn = 0; turn < 4 && b.Phase == "player"; turn++)
                {
                    var before = b.Units.Where(u => u.Side == 'e' && !u.Dead).ToDictionary(u => u.Id, u => (u.X, u.Y));
                    Baskin.EndTurn(b);
                    var pushed = new HashSet<int>(b.FxList.Where(f => f.K == "push" || f.K == "pull").Select(f => f.Unit));
                    foreach (var u in b.Units.Where(u => u.Side == 'e' && !u.Dead && before.ContainsKey(u.Id) && !pushed.Contains(u.Id)))
                    {
                        var at = before[u.Id];
                        if (at == (u.X, u.Y)) continue;
                        var path = RaidBoard3D.MachinePath(b, at, (u.X, u.Y));
                        Assert.AreEqual((u.X, u.Y), path.Last(), "yeni karesinde biter");
                        Assert.LessOrEqual(path.Count, Baskin.UnitTypes[u.Type].Move + b.EnemyMove, "menzil içinde");
                        foreach (var step in path)
                        {
                            Assert.AreEqual(1, Mathf.Abs(step.x - at.Item1) + Mathf.Abs(step.y - at.Item2), "komşu kare");
                            var cell = Baskin.CellAt(b, step.x, step.y);
                            Assert.AreNotEqual("wall", cell.T);
                            Assert.IsNull(cell.O);
                            Assert.AreNotEqual('p', Baskin.UnitAt(b, step.x, step.y)?.Side ?? 'e', "ekip üyesinin içinden geçmez");
                            at = step;
                        }
                        walks++;
                    }
                }
            }
            Assert.Greater(walks, 5);
        }

        [Test]
        public void TilePrefabs_CollidersReachWhatTheyShow()
        {
            // Kare görünen gövdesinin her yerinden tıklanır: duvar bloğunun tepesine tıklayan arkadaki kareyi seçmemeli. Giydirmenin
            // (RaidTileSkin) bütün çocukları açıkken de: köprüler, el çarkı, kanalın kolları, kenarları, bağlantısı ve kuyusu
            foreach (var name in new[] { "Floor", "Cable", "Wall" })
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Prefabs/Raid/" + name + ".prefab"));
                try
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                    var box = go.GetComponent<BoxCollider>();
                    float top = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds.max.y).DefaultIfEmpty(0).Max();
                    Assert.GreaterOrEqual(box.center.y + box.size.y / 2, top - 0.05f, name + " çarpıştırıcısı görünen tepesine uzanır");
                    Assert.AreEqual(1, box.size.x, 1e-3, name); Assert.AreEqual(1, box.size.z, 1e-3, name);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void LabelPrefab_ShowsPipsAndTargetArmorWithoutHealthText()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(Root + "/Prefabs/Sade/Raid/RaidScreenLabel.prefab");
            Assert.IsNotNull(prefab);
            var canvasObject = new GameObject("Etiket testi", typeof(RectTransform), typeof(Canvas));
            var cameraObject = new GameObject("Kamera", typeof(Camera));
            try
            {
                var label = Object.Instantiate(prefab, canvasObject.transform);
                label.Configure(cameraObject.GetComponent<Camera>(), canvasObject.GetComponent<Canvas>(), DeskTheme.Active.cpBold);
                label.ShowHealth(3, 4, Color.red, true, true);
                Assert.AreEqual(3, label.Health); Assert.AreEqual(4, label.Maximum);
                Assert.IsTrue(label.HasTarget); Assert.IsTrue(label.HasArmor);
                Assert.IsFalse(Ref<TMPro.TMP_Text>(label, "caption").gameObject.activeSelf);
                var array = new SerializedObject(label).FindProperty("pips");
                Assert.AreEqual(4, Enumerable.Range(0, array.arraySize).Count(i => ((Image)array.GetArrayElementAtIndex(i).objectReferenceValue).gameObject.activeSelf));
                label.ShowHealth(1, 2, Color.black, false, false);
                Assert.IsFalse(label.HasTarget); Assert.IsFalse(label.HasArmor);
                // Ek 5 (Ek5-D2b): makinede simge ve zırh, uzmanda yalnız harf; can sayısı yazıyla söylenmez
                label.ShowMachine(label.Style.crate, 3, 4, true);
                Assert.AreEqual(3, label.Health); Assert.IsTrue(label.HasTarget); Assert.IsTrue(label.HasArmor); Assert.IsFalse(Ref<TMPro.TMP_Text>(label, "caption").gameObject.activeSelf);
                label.ShowPawn("E", 2, 4);
                Assert.AreEqual(2, label.Health); Assert.AreEqual(4, label.Maximum); Assert.IsFalse(label.HasTarget); Assert.IsFalse(label.HasArmor);
                Assert.AreEqual("E", Ref<TMPro.TMP_Text>(label, "caption").text);
            }
            finally { Object.DestroyImmediate(canvasObject); Object.DestroyImmediate(cameraObject); }
        }

        [Test]
        public void BaskinScene_UsesCameraBackgroundAndOverlayLabels()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).ToArray();
                var board = components.OfType<RaidBoard3D>().Single();
                Assert.IsNotNull(Ref<RaidScreenLabel>(board, "screenLabelPrefab"));
                var labels = Ref<Canvas>(board, "screenLabelCanvas");
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, labels.renderMode);
                var background = components.OfType<BoardBackgroundView>().Single();
                var canvas = Ref<Canvas>(background, "background");
                Assert.AreEqual(RenderMode.ScreenSpaceCamera, canvas.renderMode); Assert.AreSame(board.Camera, canvas.worldCamera);
                Assert.AreEqual(1, components.OfType<SadeRaidCameraFraming>().Count());
                // Ek 4 · E5 B2 (Ek4-S7): kadraj raid_tokens'ın temasını okur (SadeTheme değil); yakın/uzak düzlem tokendan (0,1 / 200)
                var framing = components.OfType<SadeRaidCameraFraming>().Single();
                Assert.AreSame(RaidTheme.Active, Ref<RaidTheme>(framing, "theme"), "kadraj Resources/RaidTheme'i okur");
                Assert.AreSame(board.Camera, framing.Camera, "kadraj tahtanın kamerasını sürer");
                Assert.AreEqual(RaidTheme.Active.Number("camera.nearFar[0]"), board.Camera.nearClipPlane, 1e-5f, "yakın düzlem");
                Assert.AreEqual(RaidTheme.Active.Number("camera.nearFar[1]"), board.Camera.farClipPlane, 1e-3f, "uzak düzlem");
                // Ek5-B1 (PROMPT_rev6_ek5.md §3.2): düzlemler 0,1 / 200, düz renk arka plan #0C0E0F (table.cameraBg)
                Assert.AreEqual(0.1f, board.Camera.nearClipPlane, 1e-5f);
                Assert.AreEqual(200f, board.Camera.farClipPlane, 1e-3f);
                Assert.AreEqual(CameraClearFlags.SolidColor, board.Camera.clearFlags);
                Assert.AreEqual("0C0E0F", ColorUtility.ToHtmlStringRGB(board.Camera.backgroundColor), "arka plan");
                Assert.AreEqual("0C0E0F", ColorUtility.ToHtmlStringRGB(RaidTheme.Active.Get("table.cameraBg")), "arka planın tokenı");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
