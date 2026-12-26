using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · K4 (3.24 + S73) kaydedilmiş DeskGame: büyüyen pano (iç alan 1430 × 820 mm) odaya sığar ve K4 kamerasında bütün olarak
    /// teleks şeridinin üstünde (≈ 1,235 px/mm); EĞİTİM ve fazla kit yığını kalıntıları silindi; KARAKTER GELİŞTİRME bandı ve iki yuvası, iş emrinin
    /// dört girdi yuvası ve çıktı kutusu bağlı ve yerlerinde; kart prefab'larının kit simgeleri KitKinds sırasında. Yazılar örnek veriyle
    /// ölçülür: gelişim kâğıtları ve plakalar K4'te, iş emri formu "K4 yakın"da ≥ 14 px (SiginakTextScan kuralı). Sahne boş sahnede
    /// eklemeli açılır, kaydedilmeden kapanır.
    /// </summary>
    public sealed class Rev6K4SceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string CardDir = "Assets/Corrigible/Desk/Prefabs/Rev3Board/";
        // Rev6A3K4PanoOnce'ın yazdığı asset'ler (script koşulduktan sonra silinir; yollar burada sabit). Ek 4 · E3 11a: "Pano ekleri" eski
        // mesh'in kara tahta, pervaz ve üst sıra bantları çıkarılmış kopyasını gösterir (Rev6Ek4RoomMeshes.BuildK4Inserts; alt mesh sırası aynı)
        static string InsertsPath => Rev6Ek4RoomMeshes.MeshDir + "/" + Rev6Ek4RoomMeshes.K4InsertsMesh + ".asset";
        const string StringsPath = "Assets/Corrigible/Resources/Localization/strings.txt";
        Scene scene, previous;
        GameObject[] roots;
        Transform boardRoot;
        Rev3Model model;
        readonly List<Object> made = new List<Object>();

        [OneTimeSetUp]
        public void OpenSavedScene()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            roots = scene.GetRootGameObjects();
            boardRoot = roots.Single(r => r.name == "SiginakRoom").transform.Find("Planning board");
            Assert.IsNotNull(boardRoot, "SiginakRoom/Planning board");
            model = boardRoot.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "PlanningBoard");
        }

        [OneTimeTearDown]
        public void CloseSavedSceneWithoutSaving()
        {
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        static Transform Under(Component parent, string name) => parent.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        [TearDown]
        public void Clean()
        {
            foreach (var o in made)
            {
                if (o is Camera cam && cam.targetTexture != null) { var rt = cam.targetTexture; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); }
                if (o != null) Object.DestroyImmediate(o is Component c ? c.gameObject : o);
            }
            made.Clear();
        }

        T One<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

        static T Ref<T>(Object owner, string field) where T : Object => new SerializedObject(owner).FindProperty(field)?.objectReferenceValue as T;

        Vector2 Mm(Vector3 world) => BoardLayout.LocalToMm(model.transform.InverseTransformPoint(world));

        /// <summary>RectTransform'un pano mm dikdörtgeni (dört dünya köşesinden).</summary>
        Rect RectMm(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var mm = c.Select(Mm).ToArray();
            return Rect.MinMaxRect(mm.Min(p => p.x), mm.Min(p => p.y), mm.Max(p => p.x), mm.Max(p => p.y));
        }

        static bool Inside(Rect outer, Rect inner, float tol) =>
            inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;

        /// <summary>Rig'in fiziksel kamerasıyla aynı (sensör, dikey kapı, FOV), 1920 × 1080 hedefli ölçüm kamerası (SiginakTextScan.MakeCamera gibi).</summary>
        Camera MeasureCamera(string name, float fov, Vector3 position, Quaternion rotation)
        {
            var rig = One<SiginakCameraRig>();
            var sensor = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            made.Add(cam);
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.usePhysicalProperties = true;
            cam.sensorSize = sensor;
            cam.gateFit = Camera.GateFitMode.Vertical;
            cam.focalLength = Camera.FieldOfViewToFocalLength(fov, sensor.y);
            cam.nearClipPlane = 0.03f;
            go.transform.SetPositionAndRotation(position, rotation);
            return cam;
        }

        /// <summary>Mesh'in UV ortasında ışık payı (doku okunabilir değil: kopyası ekran kartından okunur).</summary>
        Color ShareAt(Mesh mesh, Texture2D share)
        {
            var uv = mesh.uv;
            var at = new Vector2(uv.Average(p => p.x), uv.Average(p => p.y));
            var rt = RenderTexture.GetTemporary(share.width, share.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var active = RenderTexture.active;
            Graphics.Blit(share, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(share.width, share.height, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
            made.Add(copy);
            copy.ReadPixels(new Rect(0, 0, share.width, share.height), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            return copy.GetPixelBilinear(at.x, at.y);
        }

        /// <summary>Token düğümü <c>board.k4v8</c>.</summary>
        static Newtonsoft.Json.Linq.JToken BoardTokens() =>
            Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(SiginakThemeSetup.TokensPath)).SelectToken("board.k4v8");

        Camera K4(float zoom = 1f)
        {
            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Shelf, out var k4));
            return MeasureCamera("K4 ölçü " + zoom, k4.fieldOfView * zoom, k4.anchor.position, k4.anchor.rotation);
        }

        // ================================================================ silinenler

        /// <summary>Panodan kalkan nesneler sahnede, varlıkları diskte yok. Ek5-F10: KAYIPLAR ile Ek 4'ün pano giysisi (mesh, malzeme, doku, sprite).
        /// Ek 4'ten yalnız koyu vida, defterin bezi ve gövdesi kaldı; kalkan malzemenin token kaydı kaldırıldı işaretlidir, kurucu onu yeniden üretmez.</summary>
        [Test]
        public void EgitRemnantsAndKit5_Gone()
        {
            Assert.IsFalse(boardRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name.Contains("KAYIPLAR")), "Planning board/KAYIPLAR");
            string[] Files(string dir, string pattern) => System.IO.Directory.GetFiles(dir, pattern).Where(f => !f.EndsWith(".meta")).Select(System.IO.Path.GetFileNameWithoutExtension).ToArray();
            CollectionAssert.AreEquivalent(new[] { "e3_k4_defter_govde" }, Files(Rev6Ek4RoomMeshes.MeshDir, "e3_k4_*"), "Ek 4 pano mesh'leri");
            CollectionAssert.AreEquivalent(new[] { "e3_k4_vida", "e3_k4_defter_bez" }, Files(Rev6Ek4RoomMaterials.Dir, "e3_k4_*"), "Ek 4 pano malzemeleri");
            const string art = "Assets/Corrigible/Desk/Art/";
            foreach (var gone in new[] { Rev6Ek4RoomMaterials.Dir + "/e4_kayip_kagit.mat", Rev6Ek4RoomMeshes.TextureDir + "/e3_k4_bakalit_degrade.png",
                         art + "Rev6/Ek5/Siginak/Materials/e5_k4_baslik_kagidi.mat", art + "Rev6/Ek5/Siginak/Textures/e5_k4_baslik.png",
                         art + "Siginak/Materials/Text/BSS-ExtraBold SDF URP Lit K4Hurda.mat", art + "Rev3/SceneMaterials/board/CardFace Person.mat", art + "Rev3/Textures/board/tx_card_person.png",
                         art + "Rev3/SceneMaterials/board/CardFace Material.mat", art + "Rev3/SceneMaterials/board/CardFace Chip.mat",
                         art + "Rev3/Textures/board/tx_card_material.png", art + "Rev3/Textures/board/tx_card_chip.png",
                         art + "Rev6/SceneMeshes/Board/PersonPortraitQuad.asset" }
                         .Concat(new[] { "Kit", "Armor", "Aid" }.SelectMany(s => new[] { art + "Rev3/SceneMaterials/board/CardFace Item " + s + ".mat", art + "Rev3/Textures/board/tx_card_item_" + s.ToLowerInvariant() + ".png" }))
                         .Concat(new[] { "stamp_frame_dashed", "pip_reserved", "pip_ring", "pip_fill", "frame_selected", "corner_lost", "pip_sq_fill", "pip_sq_ring", "stamp_frame" }.Select(s => art + "Rev3/Sprites/board/" + s + ".png")))
                Assert.IsFalse(System.IO.File.Exists(gone) || System.IO.File.Exists(gone + ".meta"), gone + " silindi");
            var built = Rev6Ek4RoomMaterials.Paths();
            CollectionAssert.AreEquivalent(new[] { "k4Vida", "k4DefterBez", "k4Pano", "k4Cerceve" }, built.Keys.Where(k => k.StartsWith("k4")), "kurucunun pano malzemeleri");
            foreach (var path in built.Values) Assert.IsTrue(System.IO.File.Exists(path), path + " kurucunun listesinde ama yok");

            var names = model.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
            foreach (var gone in new[] { "Slot_egit", "TXT_P_egit", "TXT_S_egit", "Topics", "TXT_Topics", "Kit_4", "TXT_Count_4", "Kit_5", "TXT_Count_5" })
                CollectionAssert.DoesNotContain(names, gone, gone + " silindi");
            Assert.IsTrue(model.Slots.All(s => s != null), "Rev3Model.slots'ta boş öğe yok");
            Assert.IsTrue(model.Anchors.All(a => a != null), "Rev3Model.anchors'ta boş öğe yok");
            Assert.IsFalse(PrefabUtility.IsPartOfPrefabInstance(model.gameObject), "PlanningBoard örneği paketten çıkarıldı (Rev3 prefab'ı değişmedi)");
            var sm = model.transform.Cast<Transform>().Single(t => t.name.StartsWith("SM_Board"));
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(sm.gameObject), "SM_Board (1) iç içe prefab örneği kaldı");
            var view = One<BoardView3D>();
            var so = new SerializedObject(view);
            foreach (var field in new[] { "staticColliders", "watchParts" })
            {
                var p = so.FindProperty(field);
                for (int i = 0; i < p.arraySize; i++) Assert.IsNotNull(p.GetArrayElementAtIndex(i).objectReferenceValue, field + "[" + i + "]");
            }
        }

        // ================================================================ KARAKTER GELİŞTİRME

        [Test]
        public void DevelopBand_BoundAndInsidePockets()
        {
            var view = One<BoardView3D>();
            var band = One<DevelopmentBandView>();
            Assert.AreSame(band, view.DevelopBand, "BoardView3D.developBand");
            Assert.AreSame(boardRoot, band.transform.parent, "Planning board/Gelişim sahneye ait");
            CollectionAssert.AreEquivalent(band.Slots.Select(s => s.transform), band.transform.Cast<Transform>(), "bandın sağında ipucu yok (Ek5-F9)");
            Assert.AreEqual(2, band.Slots.Length);
            var jobs = new[] { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp };
            for (int i = 0; i < 2; i++)
            {
                var slot = band.Slots[i];
                Assert.IsNotNull(slot, "yuva " + i);
                Assert.AreEqual(jobs[i], slot.Job, "yuva " + i + " görevi ([0] HAREKET, [1] CAN)");
                var anchor = model.Anchor("Slot_" + BoardLayout.SlotOfJob(jobs[i]));
                Assert.IsNotNull(anchor, "çapa Slot_" + BoardLayout.SlotOfJob(jobs[i]));
                Assert.Less(Vector2.Distance(BoardLayout.CardCentre(jobs[i]), Mm(anchor.position)), 0.5f, jobs[i] + ": çapa kart merkezinde");
                // Ek5-F9: kâğıt ve içindekiler panoda duran parçalar; yerleri Rev6Ek5K4LayoutTests.Develop_SitsOnDesignPx'te
                Assert.IsEmpty(slot.GetComponentsInChildren<Canvas>(true), jobs[i] + ": tuval yok");
                Assert.IsEmpty(slot.GetComponentsInChildren<Collider>(true), jobs[i] + ": çarpıştırıcı yok (bırakma alanı BoardLayout.Pocket)");
                Assert.Less(model.transform.InverseTransformPoint(slot.Title.transform.position).z, BoardLayout.FaceZ, "kâğıt yüzün önünde");
                Assert.Greater(model.transform.InverseTransformPoint(slot.Title.transform.position).z, BoardLayout.CardZ(BoardLayout.DevelopLevel), "kâğıt ve yazıları kişi fişinin arkasında");
                // Yuvadaki fiş kâğıdın yazılarını ve sayacını örtmez
                var card = new Rect(BoardLayout.CardCentre(jobs[i]) - BoardLayout.PersonSizeMm / 2, BoardLayout.PersonSizeMm);
                foreach (var t in new Component[] { slot.Title, slot.ValueFrom, slot.ValueTo, slot.Arrow, slot.Note }.Concat(slot.Boxes))
                    Assert.IsFalse(card.Contains(Mm(t.transform.position)), jobs[i] + ": " + t.name + " fişin altında kalmaz " + Mm(t.transform.position));
                foreach (var t in slot.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.IsNull(t.GetComponent<DeskLocText>(), t.name + ": dinamik yazı");
                    Assert.IsFalse(t.enableAutoSizing, t.name + ": otomatik punto yok");
                    Assert.IsNotNull(t.font, t.name);
                }
            }

            foreach (var gone in new[] { "Gelişim bandı", "Gelişim panelleri" })
                Assert.IsFalse(model.GetComponentsInChildren<Transform>(true).Any(t => t.name == gone), gone + " kalktı (Ek5-F9)");
            var bandGo = model.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "Bant · gelis");
            Assert.IsNotNull(bandGo, "Body/Cepler ve bantlar/Bant · gelis");
            Assert.IsTrue(bandGo.gameObject.activeInHierarchy, "bant görünür");
            var want = BoardLayout.DevelopBand;
            var wp = new SerializedObject(One<BoardView3D>()).FindProperty("watchParts");
            var watch = Enumerable.Range(0, wp.arraySize).Select(i => wp.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            CollectionAssert.DoesNotContain(watch, bandGo.gameObject, "gelişim bandı GÖZETİM parçası değil");

            var plate = model.Slot("TXT_P_gelis");
            Assert.IsNotNull(plate, "TXT_P_gelis Rev3Model.slots'ta");
            Assert.AreEqual("KARAKTER GELİŞTİRME", plate.Sample);
            Assert.AreEqual("CHARACTER DEVELOPMENT", plate.SampleEn);
            Assert.AreEqual("KARAKTER GELİŞTİRME", plate.Text.GetComponent<DeskLocText>().Source);
            Assert.IsTrue(plate.gameObject.activeSelf);
            Assert.IsTrue(want.Contains(Mm(plate.transform.position)), "plaka bandın üstünde");
        }

        // ================================================================ İŞ EMRİ

        [Test]
        public void WorkOrder_FormInItsPlace()
        {
            // Ek5-F6: form kâğıdı, iki iğne, çizgi, başlık, dört yuva, ok, boş tarif yeri, damga; yazısız ve damgasız kaydedilir
            var order = One<WorkOrderView>();
            var sheet = Under(order, "Form kâğıdı");
            Assert.Less(Vector2.Distance(BoardLayout.Sheet.center, Mm(sheet.position)), 0.1f, "form kâğıdının yeri");
            Assert.Less(Vector2.Distance(BoardLayout.Sheet.size / 1000f, sheet.localScale), 1e-4f, "form kâğıdının boyu");
            Assert.AreEqual(BoardLayout.PaperLiftMm, (BoardLayout.FaceZ - model.transform.InverseTransformPoint(sheet.position).z) * 1000f, 1e-3f, "kâğıt mantarda (geri pay yok)");
            Assert.AreEqual(BoardLayout.OrderSlotCount, order.Slots.Count);
            for (int i = 0; i < BoardLayout.OrderSlotCount; i++)
            {
                var slot = order.Slots[i];
                Assert.IsNotNull(slot, "yuva " + i);
                int used = i < 3 ? 3 : 4;
                Assert.Less(Vector2.Distance(BoardLayout.OrderSlot(i, used).center, Mm(slot.transform.position)), 0.1f, "yuva " + i + " yeri");
                Assert.AreEqual(i < 3, slot.gameObject.activeSelf, "boş form: üç yuva açık, dördüncü kapalı");
                Assert.IsFalse(slot.Paper.gameObject.activeSelf, "yuva " + i + " boş kaydedilir");
                foreach (var t in slot.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.IsEmpty(t.text, t.name + " boş kaydedilir");
                    Assert.IsNull(t.GetComponent<DeskLocText>(), t.name + " dinamik");
                }
            }
            Assert.IsTrue(order.RecipePlace.activeSelf && !order.Arrow.activeSelf && !order.Stamp.activeSelf, "boş form: tarif yeri açık, ok ve damga kapalı");
            Assert.Less(Vector2.Distance(BoardLayout.Recipe, Mm(order.RecipePlace.transform.position)), 0.1f, "boş tarif yeri kartın yerinde");
            Assert.Less(Vector2.Distance(BoardLayout.OrderMissing.center, Mm(order.Stamp.transform.position)), 0.1f, "damga");
            Assert.AreEqual(2.9f, Mathf.DeltaAngle(0, order.Stamp.transform.localEulerAngles.z), 0.01f, "damga tasarımda −2,9° (Unity'de +z)");
            var hit = (BoxCollider)order.Hit;
            Assert.Less(Vector2.Distance(BoardLayout.Sheet.center, Mm(hit.transform.TransformPoint(hit.center))), 0.1f, "üstüne gelme kutusu formun üstünde");
            Assert.Less(Vector2.Distance(BoardLayout.Sheet.size, hit.size * 1000f), 0.1f, "üstüne gelme kutusu form kadar");
            Assert.IsFalse(hit.enabled, "yalnız K4'te açılır");
            float front = model.transform.InverseTransformPoint(hit.transform.TransformPoint(hit.center - new Vector3(0, 0, hit.size.z / 2))).z;
            Assert.Greater(front, BoardLayout.CardZ(BoardLayout.RecipeLevel), "kutu kartların arkasında");
            Assert.Less(front, BoardLayout.FaceZ, "kutu pano yüzünün önünde");
            var cols = new SerializedObject(One<BoardView3D>()).FindProperty("staticColliders");
            Assert.AreEqual(1, Enumerable.Range(0, cols.arraySize).Count(i => cols.GetArrayElementAtIndex(i).objectReferenceValue == hit), "kutuyu pano açar ve kapatır");
            Assert.Less(Vector2.Distance(BoardLayout.Recipe, Mm(model.Anchor("Order_Recipe").position)), 0.5f, "Order_Recipe");
            Assert.Less(Vector2.Distance(BoardLayout.Inputs.center, Mm(model.Anchor("Order_Inputs").position)), 0.5f, "Order_Inputs");

            var inserts = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Pano ekleri");
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4InsertsMesh, inserts.sharedMesh.name);
            Assert.AreEqual(InsertsPath, AssetDatabase.GetAssetPath(inserts.sharedMesh));
            Assert.AreEqual(6, inserts.sharedMesh.subMeshCount);
            var v = inserts.sharedMesh.vertices;
            // Ek 4 · E3 11b: eski form kâğıdı, iş emri / dosya / depo bantları ve kit sayaç plakaları çıktı (alt mesh 2, 4, 5 boş)
            foreach (int sm in new[] { 0, 1, 2, 4, 5 }) Assert.AreEqual(0, inserts.sharedMesh.GetTriangles(sm).Length, "Pano ekleri alt mesh " + sm + " boş");
            // Ek 4 · E3 11.11: eski galvaniz hurda gövdesi de çıktı (alt mesh 3 boş); hurda kutusu kendi mesh'inde (Ek5-F9b: e5_k4_hurda)
            Assert.AreEqual(0, inserts.sharedMesh.GetTriangles(3).Length, "Pano ekleri alt mesh 3 (eski hurda gövdesi) boş");
            var hurdaBox = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.sharedMesh != null && f.sharedMesh.name == Rev6Ek5BoardProps.ScrapMesh);
            var (hx0, hx1, hy0, hy1, hzf, hzb) = Rev6Ek4RoomMeshes.HurdaBody();
            var hb = hurdaBox.sharedMesh.GetTriangles(0).Select(i => hurdaBox.sharedMesh.vertices[i]).ToList();
            Assert.AreEqual(hx0, hb.Min(p => p.x), 1e-4f, "kutunun gövdesi board.k4.hurda.body (sol)");
            Assert.AreEqual(hzf, hb.Min(p => p.z), 1e-4f, "kutunun ön yüzü board.k4.hurda.body.z[0]");
        }

        // ================================================================ K4 ışığı (Ek 4 · E3 11.11b)

        /// <summary>
        /// Ek 4 · E3 11.11b (k4.md §6, plan §12): pano lambası (BoardLamp) tokenlardaki yerde ve eğimde (<c>board.lamp.modelPos</c>, <c>tiltDeg</c>),
        /// rengi <c>board.lamp.color</c> (#FFE6C4; E3'te #FFDCAE (K57), E4C C3 Yol B'de Y korunarak #FFE6C4 / 8,834, Ek4-S116), çerezi <c>e3_k4_pano_cerezi</c> (256², doğrusal, Clamp, mip yok), koni 116°. Poz 2 (Shelf)
        /// tarifi <c>board.lamp.k4Recipe</c>: ortam × 0,25, ampul 0,6 / dolgu 0,4, masa lambası sönük, ortam dolgusu 0,1 (okuma pozları), pano
        /// lambası tek gölgeli.
        /// </summary>
        [Test]
        public void BoardLamp_K4Light_FollowsTokens()
        {
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            float N(string k) => theme.NumberOf(k, float.NaN);
            var lamp = model.LightPoint("BoardLamp");
            Assert.IsNotNull(lamp, "BoardLamp");
            var pos = model.transform.InverseTransformPoint(lamp.transform.position);
            Assert.Less(Vector3.Distance(new Vector3(N("board.lamp.modelPos[0]"), N("board.lamp.modelPos[1]"), N("board.lamp.modelPos[2]")), pos), 1e-4f, "lambanın yeri " + pos.ToString("F4"));
            var fwd = model.transform.InverseTransformDirection(lamp.transform.forward);
            Assert.AreEqual(N("board.lamp.tiltDeg"), Mathf.Atan2(-fwd.y, fwd.z) * Mathf.Rad2Deg, 0.05f, "lambanın eğimi (aşağı)");
            Assert.AreEqual(0f, fwd.x, 1e-4f, "lamba panoya dik düzlemde");
            Assert.AreEqual("FFE6C4", ColorUtility.ToHtmlStringRGB(lamp.color), "renk #FFE6C4 (E4C C3 Yol B; E3'te #FFDCAE, K57)");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(theme.ColorOf("board.lamp.color")), ColorUtility.ToHtmlStringRGB(lamp.color), "renk tokendan");
            Assert.AreEqual(116f, lamp.spotAngle, 0.01f);
            Assert.IsNotNull(lamp.cookie, "çerez");
            Assert.AreEqual(theme.Text("board.lamp.cookie"), AssetDatabase.GetAssetPath(lamp.cookie), "çerez tokendaki doku");
            var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(lamp.cookie));
            Assert.IsFalse(ti.sRGBTexture, "çerez doğrusal");
            Assert.IsFalse(ti.mipmapEnabled, "çerezde mip yok");
            Assert.AreEqual(TextureWrapMode.Clamp, ti.wrapMode, "çerez Clamp");
            Assert.AreEqual(256, lamp.cookie.width, "256²");

            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.IsTrue(recipe.TryGet(SiginakPose.Shelf, out var e), "poz 2");
            Assert.AreEqual(N("board.lamp.k4Recipe.ambientScale"), e.ambientScale, 1e-4f, "ortam");
            foreach (var id in new[] { "bulbSpot", "bulbFill", "deskLamp", "envFill", "boardLamp" })
            {
                var l = e.lights.Single(x => x.id == id);
                float want = N("board.lamp.k4Recipe." + id);
                Assert.AreEqual(want > 0, l.on, id + " açık/sönük");
                if (want > 0) Assert.AreEqual(want, l.intensity, 1e-4f, id + " şiddeti");
            }
            Assert.IsTrue(e.lights.Single(x => x.id == "boardLamp").shadows, "pano lambası gölgeli");
            Assert.AreEqual(1, PoseLightRecipe.ShadowedCount(e), "K4: tek gölgeli ışık");
        }

        // ================================================================ oda ve K4

        [Test]
        public void Board_FitsRoom_AndK4Frames()
        {
            var room = boardRoot.parent;
            var lod = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Board_LOD0");
            float minX = float.MaxValue, maxZ = float.MinValue;
            foreach (var vtx in lod.sharedMesh.vertices)
            {
                var p = room.InverseTransformPoint(lod.transform.TransformPoint(vtx));
                minX = Mathf.Min(minX, p.x);
                maxZ = Mathf.Max(maxZ, p.z);
            }
            // Ek 4 · E2 1a (K7): pano sol duvara yaslı (yaw 270°); parçalarının ve çarpıştırıcılarının sol ucu duvarın iç yüzünden 5 mm içeride
            // (Rev6Ek4RoomLayoutTests), mantar levha (SM_Board) ondan da içeride. Eski kural (2 cm) eğik panonundu. Ek 4 · E3 1c (Ek4-S38): duvar
            // 16 cm sola gitti, iç yüz sabit yerine layout3d.shell.leftWallX'ten (E2'de −2,196, bugün −2,356)
            float wallX = SiginakTheme.Active.NumberOf("layout3d.shell.leftWallX", float.NaN);
            Assert.IsFalse(float.IsNaN(wallX), "layout3d.shell.leftWallX");
            Assert.Greater(minX, wallX + 0.003f, "pano sol duvarın iç yüzünün (x " + wallX.ToString("0.000") + ") önünde");
            Assert.Less(maxZ, 2.28f, "pano arka duvarın (z 2,3) en az 2 cm içinde");

            var cam = K4();
            Vector3 Vp(Vector2 mm) => cam.WorldToViewportPoint(model.transform.TransformPoint(BoardLayout.MmToLocal(mm, BoardLayout.FaceZ)));
            foreach (var corner in new[] { Vector2.zero, new Vector2(BoardLayout.InnerWidthMm, 0), new Vector2(0, BoardLayout.InnerHeightMm),
                         new Vector2(BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm) })
            {
                var p = Vp(corner);
                Assert.That(p.x, Is.InRange(0f, 1f), "K4 kadrajında x: " + corner);
                Assert.That(p.y, Is.InRange(56f / 1080f, 1f), "K4'te teleks şeridinin (56 px) üstünde: " + corner);
            }
            var centre = new Vector2(BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm) / 2;
            float pxPerMm = (cam.WorldToScreenPoint(model.transform.TransformPoint(BoardLayout.MmToLocal(centre, BoardLayout.FaceZ))).y
                             - cam.WorldToScreenPoint(model.transform.TransformPoint(BoardLayout.MmToLocal(centre + new Vector2(0, 100), BoardLayout.FaceZ))).y) / 100f;
            // Ek 4 · E3 11.1 (cevap Q1 C): pano × 0,918, kamera 10,65 cm geri: 1,132 px/mm. Ek 5 · F3: kişi fişi tasarımda 200 × 116 px
            Assert.AreEqual(1.132f, pxPerMm, 0.02f, "K4'te pano düzleminde px/mm");
            Assert.AreEqual(200f, BoardLayout.PersonSizeMm.x * pxPerMm, 1f, "kişi fişinin eni (tasarım 200 px)");
            Assert.AreEqual(116f, BoardLayout.PersonSizeMm.y * pxPerMm, 1f, "kişi fişinin boyu (tasarım 116 px)");
            // Çerçevenin dış kenarları tasarımın karesinde 173 / 1746 × 18 / 1061 px (± 3): SM_Board LOD0'ın ön yüz köşeleri
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var vtx in lod.sharedMesh.vertices)
            {
                var local = model.transform.InverseTransformPoint(lod.transform.TransformPoint(vtx));
                if (Mathf.Abs(local.z - BoardLayout.FaceZ) > 0.0015f) continue;
                var sp = cam.WorldToScreenPoint(lod.transform.TransformPoint(vtx));
                float v = 1080f - sp.y;
                u0 = Mathf.Min(u0, sp.x); u1 = Mathf.Max(u1, sp.x); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
            }
            Assert.AreEqual(173f, u0, 3f, "çerçevenin sol dış kenarı (px)");
            Assert.AreEqual(1746f, u1, 3f, "çerçevenin sağ dış kenarı (px)");
            Assert.AreEqual(18f, v0, 3f, "çerçevenin üst dış kenarı (px)");
            Assert.AreEqual(1061f, v1, 3f, "çerçevenin alt dış kenarı (px)");
            // Okuma pozları kamerayla birlikte taşındı: kameraya göre yerleri aynı (ekrandaki boyları değişmedi)
            var camLocal = model.transform.InverseTransformPoint(cam.transform.position);
            Assert.AreEqual(0.315f, RecipeBookView.ReadPoseLocal.position.z - camLocal.z, 1e-3f, "defter okuma pozu kameraya 0,315 m");
            Assert.AreEqual(camLocal.x, RecipeBookView.ReadPoseLocal.position.x, 1e-3f, "defter okuma pozu kameranın ekseninde");
        }

        // ================================================================ üst sıra (Ek 4 · E3 11a)

        /// <summary>
        /// Ek 4 · E3 11.3–11.6: üst sıranın yazıları K4'te ≥ 14 px (SiginakTextScan kuralı; çizilen puntoyla), örnek veriyle; TR ve EN metinleri
        /// kutularına sığar (tercih edilen genişlik ≤ RectTransform genişliği + 0,5 mm). GÖZETİM parçaları ölçüm için açılır; sahne kaydedilmez.
        /// Not: sonraki bölümlerin yazıları (iş emri, depo, gelişim, dosya) Legibility_DevelopOrderAndPlates_AtK4'te; onlar 11b/11c'ye dek
        /// 1,132 px/mm'de eşiğin altında (beklenen kırmızı).
        /// </summary>
        [Test]
        public void Legibility_TopRow_AtK4_AndEnglishFits()
        {
            var k4 = new List<(string, Camera)> { ("K4", K4()) };
            var tables = Corrigible.Core.Loc.ParseTable(System.IO.File.ReadAllText(StringsPath));
            Assert.IsTrue(tables.TryGetValue("en", out var en), "strings.txt EN sütunu");
            var body = model.transform.Find("Body");
            var top = One<BoardTopRowView>();
            var watch = new SerializedObject(One<BoardView3D>()).FindProperty("watchParts");
            for (int i = 0; i < watch.arraySize; i++) ((GameObject)watch.GetArrayElementAtIndex(i).objectReferenceValue).SetActive(true);
            var deck = One<BostaDeckView>();
            deck.Backs.SetActive(true);
            var samples = new List<(TMP_Text t, string tr, string enText)>();
            void Add(TMP_Text t, string tr, string enText) { Assert.IsNotNull(t, tr); samples.Add((t, tr, enText)); }
            string Src(TMP_Text t) { var l = t.GetComponent<DeskLocText>(); Assert.IsNotNull(l, t.name + ": DeskLocText"); return l.Source; }
            string En(string tr) { Assert.IsTrue(en.TryGetValue(tr, out var e), "EN satırı: " + tr); return e; }
            foreach (var n in new[] { "BackSign/TXT_Back", "Flap/TXT_FlapA", "TXT_Title", "TXT_P_bosta", "TXT_P_tek", "TXT_P_emp", "TXT_P_ana", "TXT_P_uret",
                         "TXT_P_mutf", "TXT_P_gozet", "TXT_FieldBand" })
            {
                var t = body.Find(n).GetComponent<TMP_Text>();
                Add(t, Src(t), En(Src(t)));
            }
            var flapB = body.Find("Flap/TXT_FlapB").GetComponent<TMP_Text>();
            Add(flapB, Src(flapB), En(Src(flapB)));
            foreach (var n in new[] { top.SquadCount, top.CraftCount, top.CookCount }) Add(n, BoardTopRowView.CountLine(3, 3), BoardTopRowView.CountLine(3, 3));
            Add(body.Find("TXT_Header").GetComponent<TMP_Text>(), "V.014 · erzak 22 (−2,5) · 10/10 kişi", "S.014 · rations 22 (−2.5) · 10/10 people");
            Add(deck.Digit, "10", "10");
            var problems = new List<string>();
            foreach (var (t, tr, enText) in samples)
            {
                foreach (var (lang, s) in new[] { ("TR", tr), ("EN", enText) })
                {
                    t.text = s;
                    t.ForceMeshUpdate();
                    // Çizilen genişlik (mürekkep; harf aralığı dahil, son harfin ilerlemesi hariç)
                    float wMm = t.textBounds.size.x * 1000f;
                    float boxMm = t.rectTransform.sizeDelta.x * 1000f;
                    // Sürüm şeridi uzun başlıkta en çok minScale'e dek küçülür (BoardView3D.SetHeaderText): sığabilmesi yeter
                    float fit = t.name == "TXT_Header" ? SiginakTheme.Active.NumberOf("board.k4.slate.text.minScale", 1f) : 1f;
                    if (!s.Contains("\n") && wMm * fit > boxMm + 0.5f) problems.Add($"{t.name} {lang}: '{s}' {wMm:0.0} mm > kutu {boxMm:0.0} mm");
                }
                t.text = tr;
                t.ForceMeshUpdate();
                var (px, pose) = SiginakTextScan.MeasureWorld(t, k4, true, true);
                if (px < SiginakTextScan.Minimum) problems.Add($"{t.name}: {px:0.0} px · {pose}");
            }
            Assert.AreEqual(17, samples.Count, "üst sıranın yazıları bulundu (Ek 5 · F4: boş kit yuvaları yazısız; F5: destenin sayısı, PAFTA çipi ve hayaletler yok)");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// Ek5-F11: en uzun sürüm şeridi (açlık, yarım tayın, karartma; TR ve EN) levhanın içinde kalır, ≥ 14 px, harf kaybı yok. Tek satıra sığan
        /// başlık yerinden oynamaz; uzun başlıktan sonra kısa başlık eski yerine ve puntosuna döner.
        /// </summary>
        [Test]
        public void Header_LongStatus_StaysOnTheSlate()
        {
            var view = One<BoardView3D>();
            var header = Ref<TMP_Text>(view, "header");
            var set = typeof(BoardView3D).GetMethod("SetHeaderText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var cam = K4();
            string was = header.text;
            float size = header.fontSize;
            var home = header.transform.localPosition;
            Rect Px()
            {
                header.ForceMeshUpdate(true, true);
                var b = header.textBounds;
                var c = new[] { b.min, b.max }.Select(p => cam.WorldToScreenPoint(header.transform.TransformPoint(p))).ToArray();
                return Rect.MinMaxRect(c[0].x, 1080 - c[1].y, c[1].x, 1080 - c[0].y);
            }
            string Letters(string s) => new string(s.Where(c => !char.IsWhiteSpace(c) && c != '·').ToArray());
            try
            {
                foreach (var (text, lines) in new[]
                {
                    ("V.014 · erzak 4 (−2,5) · 8/10 kişi", 1), ("S.014 · rations 4 (−2.5) · 8/10 people · HUNGRY 1", 1),
                    ("V.365 · erzak 60 (−12,5) · 10/10 kişi · AÇ 10 · YARIM TAYIN 3 V · KARARTMA", 2),
                    ("S.365 · rations 60 (−12.5) · 10/10 people · HUNGRY 10 · HALF RATIONS 3 S · BLACKOUT", 2),
                    ("S.365 · rations 60 (−12.5) · 10/10 people · HALF RATIONS 3 S", 2), ("V.014 · erzak 4 (−2,5) · 8/10 kişi", 1),
                })
                {
                    set.Invoke(view, new object[] { text });
                    var r = Px();
                    Assert.AreEqual(lines, header.textInfo.lineCount, text + ": satır");
                    Assert.AreEqual(Letters(text), Letters(header.text), "harfler aynı");
                    Assert.GreaterOrEqual(header.fontSize * 100f * BoardLayout.PxPerMm, 14f, text + ": punto px");
                    // levha 914–1431 × 56–121 px (TopRowPlates_SitOnDesignPx_InOneMaterial); sağdaki vida 1427
                    Assert.IsTrue(r.xMin >= 925 && r.xMax <= 1424 && r.yMin >= 62 && r.yMax <= 116, text + ": levhanın içinde " + r);
                    if (lines > 1) { Assert.AreEqual(88.5f, r.center.y, 3f, text + ": levhada dikey ortada"); continue; }
                    Assert.AreEqual(home, header.transform.localPosition, text + ": tek satır sahnedeki yerinde");
                }
                Assert.AreEqual(size, header.fontSize, 1e-5f, "kısa başlık eski puntosunda");
            }
            finally { header.text = was; header.fontSize = size; header.transform.localPosition = home; }
        }

        /// <summary>
        /// Ek5-F11: kilit çubuğu (<c>board.k4.flap.lockRodLocal</c>) üst sıranın levhalarıyla cep etiketlerinin arasında durur. Kilitliyken çubuk, asma
        /// kilit ve kâğıt etiketi panonun hiçbir sabit yazısına, dosya kâğıdının satırlarına ve fişlerin yerlerine değmez.
        /// </summary>
        [Test]
        public void LockRod_CoversNoText()
        {
            var body = model.transform.Find("Body");
            var rod = body.Find("LockRod");
            var at = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(SiginakThemeSetup.TokensPath)).SelectToken("board.k4.flap.lockRodLocal");
            Assert.AreEqual((float)at[0], rod.localPosition.x, 1e-4f, "x token");
            Assert.AreEqual((float)at[1], rod.localPosition.y, 1e-4f, "y token");
            Assert.AreEqual(rod.localPosition, rod.GetComponent<PartDriver>().PivotLocal, "pivot");
            var cam = K4();
            Vector2 At(Transform t, Vector3 local) { Vector2 p = cam.WorldToScreenPoint(t.TransformPoint(local)); p.y = 1080 - p.y; return p; }
            Rect Box(params Vector2[] p) => Rect.MinMaxRect(p.Min(q => q.x), p.Min(q => q.y), p.Max(q => q.x), p.Max(q => q.y));
            // Çubuk ve asma kilit tek mesh: üçgen üçgen (çubuğun üçgenleri yatay ve ince)
            var metal = new List<Rect>();
            foreach (var f in rod.GetComponentsInChildren<MeshFilter>(true).Where(f => f.GetComponent<TMP_Text>() == null && f.sharedMesh != null))
            {
                var v = f.sharedMesh.vertices.Select(p => At(f.transform, p)).ToArray();
                var tri = f.sharedMesh.triangles;
                for (int i = 0; i < tri.Length; i += 3) metal.Add(Box(v[tri[i]], v[tri[i + 1]], v[tri[i + 2]]));
            }
            Assert.IsNotEmpty(metal);
            Assert.GreaterOrEqual(metal.Min(r => r.yMin), 120.5f, "üst sıranın levhalarının altında (alt kenar 121 px)");
            foreach (string job in new[] { "tek", "emp", "ana", "watch", "craft", "cook" })
            {
                var card = At(model.transform, BoardLayout.MmToLocal(BoardLayout.CardCentre(job), BoardLayout.FaceZ));
                Assert.IsFalse(metal.Any(r => r.Overlaps(new Rect(card.x - 100, card.y - 58, 200, 116 + 90))), job + ": fişin ve üç kitinin yeri çubuğun dışında");
            }
            int n = 0;
            foreach (var t in boardRoot.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.transform.IsChildOf(rod) || string.IsNullOrWhiteSpace(t.text) || !t.gameObject.activeInHierarchy) continue;
                t.ForceMeshUpdate(true, true);
                if (t.textBounds.size.x <= 0 || t.textBounds.size.x > 1e4f) continue;
                var r = Box(At(t.transform, t.textBounds.min), At(t.transform, t.textBounds.max));
                n++;
                foreach (var m in metal) Assert.IsFalse(m.Overlaps(r), t.name + " '" + t.text + "' " + r + " kilidin altında " + m);
            }
            Assert.Greater(n, 20, "ölçülen yazı");
        }

        // ================================================================ kart prefab'ları

        /// <summary>
        /// Ek 4 · E4 7c (S89'un okuma maddesi): tarif defterinin sayfaları DeskGame'de oda kopyalarıyla (<c>e4_tarif_sayfa_L/R</c>,
        /// <c>materials.room.e4.tarifSayfa*</c>; beyaz boya, Rev3 dokusu ve aynalaması aynı); Rev3 <c>Recipe page L/R.mat</c> değişmez
        /// (Rev3RecipeBookTests) ve sahnede artık kullanılmaz. Kapak ve gövdenin 2. yuvası prefab örneğinin geçersiz kılması, iki yaprak
        /// sahnenin kendi Quad'ı.
        /// </summary>
        [Test]
        public void RecipeBook_PagesUseRoomCopies()
        {
            const string Dir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/Materials/";
            const string Rev3Dir = "Assets/Corrigible/Desk/Art/Rev3/SceneMaterials/board/";
            var l = AssetDatabase.LoadAssetAtPath<Material>(Dir + "e4_tarif_sayfa_L.mat");
            var r = AssetDatabase.LoadAssetAtPath<Material>(Dir + "e4_tarif_sayfa_R.mat");
            var rl = AssetDatabase.LoadAssetAtPath<Material>(Rev3Dir + "Recipe page L.mat");
            var rr = AssetDatabase.LoadAssetAtPath<Material>(Rev3Dir + "Recipe page R.mat");
            Assert.IsNotNull(l, "e4_tarif_sayfa_L");
            Assert.IsNotNull(r, "e4_tarif_sayfa_R");
            // Boya materials.room.e4.tarifSayfa*.hex (#FFFFFF; tema malzeme tokenlarını almaz, Rev6Ek4RoomMaterials JSON'dan yazar)
            var tokens = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(SiginakThemeSetup.TokensPath));
            foreach (var (m, src, key) in new[] { (l, rl, "tarifSayfaL"), (r, rr, "tarifSayfaR") })
            {
                Assert.AreEqual(Color.white, m.GetColor("_BaseColor"), m.name + ": beyaz boya (kurucunun değeri)");
                Assert.AreEqual(m.GetColor("_BaseColor"), m.GetColor("_Color"), m.name + ": _Color aynı");
                Assert.AreSame(src.shader, m.shader, m.name + ": Rev3'ün gölgelendiricisi");
                Assert.AreSame(src.GetTexture("_BaseMap"), m.GetTexture("_BaseMap"), m.name + ": Rev3'ün dokusu");
                Assert.AreEqual(src.GetTextureScale("_BaseMap"), m.GetTextureScale("_BaseMap"), m.name + ": aynalama");
                Assert.AreEqual(src.GetTextureOffset("_BaseMap"), m.GetTextureOffset("_BaseMap"), m.name);
                // Ek 4 · E4 7c: beyaz boyayla Play'de boş bant L* 64,8 / 63,5 (< 70) → nötr ışıma (E4-K2), doğrusal, ışıma haritasız
                var em = (Newtonsoft.Json.Linq.JArray)tokens.SelectToken("materials.room.e4." + key + ".emission");
                Assert.IsNotNull(em, key + ".emission");
                Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), m.name + ": ışıma açık");
                var got = m.GetColor("_EmissionColor");
                Assert.AreEqual((float)em[0], got.r, 1e-4f, m.name + ": ışıma r (doğrusal)");
                Assert.AreEqual((float)em[1], got.g, 1e-4f, m.name + ": ışıma g");
                Assert.AreEqual((float)em[2], got.b, 1e-4f, m.name + ": ışıma b");
                Assert.IsTrue(got.r == got.g && got.g == got.b, m.name + ": nötr ışıma");
                Assert.IsNull(m.GetTexture("_EmissionMap"), m.name + ": ışıma haritası yok");
            }
            Assert.IsFalse(rl.IsKeywordEnabled("_EMISSION") || rr.IsKeywordEnabled("_EMISSION"), "Rev3 sayfa malzemeleri ışımasız kalır");
            var book = boardRoot.Find("Tarif defteri/Body");
            Assert.IsNotNull(book, "Planning board/Tarif defteri/Body");
            Assert.AreSame(r, book.GetComponent<MeshRenderer>().sharedMaterials[2], "gövdenin sağ sayfası");
            Assert.AreSame(l, book.Find("Cover").GetComponent<MeshRenderer>().sharedMaterials[2], "kapağın iç (sol) sayfası");
            Assert.AreSame(r, book.Find("Leaf/Yaprak ön/Kâğıt").GetComponent<MeshRenderer>().sharedMaterials[0], "yaprağın önü");
            Assert.AreSame(l, book.Find("Leaf/Yaprak arka/Kâğıt").GetComponent<MeshRenderer>().sharedMaterials[0], "yaprağın arkası");
            foreach (var mr in roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
                foreach (var m in mr.sharedMaterials)
                    Assert.IsFalse(m == rl || m == rr, mr.name + ": Rev3 sayfa malzemesi sahnede kullanılmaz");
        }

        /// <summary>
        /// Ek5-F10 (Ek5-S1): KAYIPLAR nesnesi yok. Ek 4 · E4 7d ona ayrı bir sayfa malzemesi vermişti (<c>e4_kayip_kagit</c>, silindi); modelini aldığı kişi
        /// dosyası Rev3 manila ve paper.mat'te kalır (sayfaları uGUI yüzle örtülü), Rev3 paper.mat değişmez.
        /// </summary>
        [Test]
        public void LostFolder_IsGone_DossierKeepsRev3Paper()
        {
            Assert.IsNull(boardRoot.Find("KAYIPLAR"), "Planning board/KAYIPLAR");
            Assert.IsNull(new SerializedObject(One<BoardView3D>()).FindProperty("lostEnvelope"), "BoardView3D.lostEnvelope alanı yok");
            var paper = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev3/Materials/paper.mat");
            var manila = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev3/Materials/manila.mat");
            Assert.AreEqual(new Color(0.9372549f, 0.9019608f, 0.8156863f, 1f), paper.GetColor("_BaseColor"), "Rev3 paper.mat değişmez (#EFE6D0)");
            var file = boardRoot.Find("Kişi dosyası/Body");
            Assert.IsNotNull(file, "Planning board/Kişi dosyası/Body");
            CollectionAssert.AreEqual(new[] { manila, paper }, file.GetComponent<MeshRenderer>().sharedMaterials, "kişi dosyası Rev3 manila ve paper'da");
        }

        /// <summary>
        /// Ek 5 · F9b (Ek 4 · E4 8c'nin yerine): HURDA şablonu (<c>TXT_P_hurda</c>) K4'ün kendi ışıklı TMP kopyasında; kopyanın çarpanı
        /// <c>board.k4v8.textMaterials.stencilScrap.faceMul</c>, yüzünde aşınma dokusu (alfa = kalan boya; yazının kutusuna yayılır, harf çifti
        /// daraltması kapalı). Paylaşımlı "BSS-ExtraBold SDF URP Lit" beyaz ve dokusuz kalır (öbür yazılar ve Giris değişmez).
        /// </summary>
        [Test]
        public void HurdaStencil_OwnLitCopy_WornFaceFromToken()
        {
            var t = BoardTokens();
            var row = t["textMaterials"]["stencilScrap"];
            var copy = AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)row["file"] + ".mat");
            var shared = AssetDatabase.LoadAssetAtPath<Material>((string)row["from"]);
            Assert.IsNotNull(copy, (string)row["file"]);
            Assert.IsNotNull(shared, "BSS-ExtraBold SDF URP Lit");
            float mul = (float)row["faceMul"];
            var face = copy.GetColor("_FaceColor");
            foreach (float c in new[] { face.r, face.g, face.b }) Assert.AreEqual(mul, c, 1e-4f, "_FaceColor = faceMul");
            Assert.AreEqual(1f, face.a, 1e-4f, "_FaceColor.a 1");
            Assert.AreEqual((string)t["scrap"]["stencilWear"]["texture"], System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(copy.GetTexture("_FaceTex"))), "aşınma dokusu");
            Assert.AreEqual(Color.white, shared.GetColor("_FaceColor"), "paylaşımlı BSS Lit değişmez");
            Assert.IsNull(shared.GetTexture("_FaceTex"), "paylaşımlı BSS Lit dokusuz kalır");

            var text = model.Slot("TXT_P_hurda").Text;
            Assert.AreSame(copy, text.fontSharedMaterial, "TXT_P_hurda kopyayı kullanır");
            Assert.AreSame(copy, text.GetComponent<MeshRenderer>().sharedMaterial, "MeshRenderer yuvası da kopya");
            Assert.AreEqual((string)t["scrap"]["text"]["stencil"]["ink"], "#" + ColorUtility.ToHtmlStringRGB(text.color), "köşe rengi scrap.text.stencil.ink");
            Assert.AreEqual(TextureMappingOptions.Paragraph, text.horizontalMapping, "aşınma yazının bütününe yayılır");
            Assert.IsEmpty(text.fontFeatures, "harf çifti daraltması yok (hedefte D ile A arası öbür harflerle aynı)");
        }

        /// <summary>
        /// Ek 5 · F9b: defterin ve HURDA'nın tasarım parçaları kendi üst nesnelerinin çocuğu (halka ve kâğıtlar kapakla, hurda parçaları kutunun
        /// kapağıyla döner), çarpıştırıcısız; yalnız kancada görünenler <see cref="RecipeBookView"/>'e bağlı. Çizilmiş gölgeler pano lambasınındır:
        /// yalnız K4'te görünür (<see cref="BoardPoseLight"/>), kayıtlı hâlleri kapalı; kutu, kapak, ip ve defter öbür pozlarda gerçek gölge atar.
        /// </summary>
        [Test]
        public void BookAndHurda_PartsMoveWithTheirLids_WithoutColliders()
        {
            var book = One<RecipeBookView>();
            var cover = Ref<PartDriver>(book, "cover").transform;
            var body = model.transform.Find("Body");
            var lid = model.Part("HurdaLid").transform;
            void Part(Transform parent, string name, string mesh, Material mat, bool casts = false)
            {
                var t = parent.Find(name);
                Assert.IsNotNull(t, parent.name + "/" + name);
                Assert.AreEqual(mesh, t.GetComponent<MeshFilter>().sharedMesh.name, name);
                Assert.IsEmpty(t.GetComponentsInChildren<Collider>(true), name + ": çarpıştırıcısız");
                var r = t.GetComponent<MeshRenderer>();
                Assert.IsTrue(r.sharedMaterials.All(m => m == mat), name + ": malzeme " + mat.name);
                Assert.AreEqual(casts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, name + (casts ? ": öbür pozlarda gerçek gölge" : ": küçük parça gölge atmaz"));
            }
            Material paint = Rev6Ek5BoardProps.Book, steel = Rev6Ek5BoardProps.Scrap;
            Assert.IsNotNull(paint, "defterin malzemesi");
            Assert.IsNotNull(steel, "HURDA'nın malzemesi");
            Part(cover, "Kapak giysisi", Rev6Ek5BoardProps.BookCoverMesh, paint);
            Part(cover, "Kâğıtlar", Rev6Ek5BoardProps.BookPapersMesh, paint);
            Part(cover, "Halka", Rev6Ek5BoardProps.BookRingMesh, paint);
            Part(cover.parent, "Sırt", Rev6Ek5BoardProps.BookSpineMesh, paint);
            Part(cover.parent, "Kenar", Rev6Ek5BoardProps.BookEdgeMesh, paint);
            Part(body, "Defter ipi", Rev6Ek5BoardProps.BookHookMesh, paint, true);
            Part(body, "Hurda kutusu", Rev6Ek5BoardProps.ScrapMesh, steel, true);
            Part(lid, "Hurda parçaları", Rev6Ek5BoardProps.ScrapPiecesMesh, steel);
            Assert.AreSame(body.Find("Defter ipi").GetComponent<Renderer>(), book.HookString, "ip yalnız defter kancadayken");
            CollectionAssert.AreEquivalent(new[] { "Kenar", "Sırt" }, book.HungParts.Select(r => r.name), "yalnız kancada görünenler");
            CollectionAssert.AreEquivalent(new[] { "Body", "Cover", "Leaf" }, book.ShadowCasters.Select(r => r.name), "yalnız açıkken gölge atanlar");
            foreach (var r in book.ShadowCasters) Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, r.shadowCastingMode, r.name + ": K4 dışında gerçek gölge");
            // Çizilmiş gölgeler: kayıtlı hâlleri kapalı, ağırlığı BoardPoseLight yazar
            var light = One<BoardPoseLight>();
            foreach (var (r, name, mesh) in new[] { (book.HungShadow, "Defter gölgesi", Rev6Ek5BoardProps.BookShadowMesh), (light.PaintedShadow, "Hurda gölgesi", Rev6Ek5BoardProps.ScrapShadowMesh) })
            {
                Assert.AreSame(body.Find(name).GetComponent<Renderer>(), r, name);
                Assert.AreEqual(mesh, r.GetComponent<MeshFilter>().sharedMesh.name, name);
                Assert.IsFalse(r.enabled, name + ": kayıtlı hâli kapalı (öbür pozlarda çizilmez)");
                Assert.AreEqual(1f, r.sharedMaterial.GetFloat(BoardPoseLight.WallProperty), name + ": ortak malzemede ağırlık 1, K4 dışını blok ve görünürlük taşır");
            }
            // Ek5-F9c: dikmeler ve üst sıranın levhaları da (gölgeleri mantarın payında ve "Hurda gölgesi"nde)
            CollectionAssert.AreEquivalent(new[] { "Hurda kutusu", "HurdaLid", "Defter ipi", "Dikmeler", "BackSign", "K4 üst sıra", "Flap" }, light.ShadowCasters.Select(r => r.name), "K4'te gölgesi çizili olanlar");
            foreach (var r in light.ShadowCasters) Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, r.shadowCastingMode, r.name + ": kayıtlı hâli gerçek gölge");
            Assert.AreSame(book, Ref<RecipeBookView>(light, "book"), "defterin gölgesi defterden");
            // Sekmelerin yeri kurucudan; malzemeleri açılımla değişen üç boya
            for (int i = 0; i < 3; i++)
            {
                var tab = book.SpreadTabs[i];
                Assert.Less(Vector3.Distance(Rev6Ek5BoardProps.TabLocal(i), tab.transform.localPosition), 1e-4f, "sekme " + (i + 1));
                Assert.IsNull(tab.GetComponent<Collider>(), "sekme " + (i + 1) + " tıklanmaz");
            }
            // Işık payı sekmenin rengini taşımaz (renk malzemede): pay üç sekmede yakın, kanalların oranı aynı; taşırsa açılım değişince renk bozulur
            var shares = book.SpreadTabs.Select(r => ShareAt(r.GetComponent<MeshFilter>().sharedMesh, (Texture2D)paint.GetTexture("_ShareMap"))).ToArray();
            foreach (var s in shares)
            {
                Assert.AreEqual(shares[0].r / shares[0].g, s.r / s.g, 0.06f, "sekme payı kırmızı / yeşil");
                Assert.AreEqual(shares[0].b / shares[0].g, s.b / s.g, 0.12f, "sekme payı mavi / yeşil");
                Assert.AreEqual(1f, s.g / shares[0].g, 0.35f, "sekme payının parlaklığı");
            }
            // Kapak açılınca kutunun içi karanlık: üst yüz kapalı, yutulan kart yarıktan iner
            var (x0, x1, _, y1, zf, zb) = Rev6Ek4RoomMeshes.HurdaBody();
            var slot = model.Anchor("Hurda_Slot").localPosition;
            Assert.IsTrue(slot.x > x0 && slot.x < x1 && slot.z > zf && slot.z < zb && slot.y > y1, "yarık çapası kapağın üstünde");
        }

        /// <summary>
        /// Ek 5 · F9b (Ek5-S133 (a)): kapağın alt satırı tasarımdaki gibi TEK satır ve etikete sığar; İngilizcesi dar etiketin kısaltması
        /// (bağlamlı kaynak, tabloda). Başlık iki dilde iki satır; HURDA'nın şablonu ve plakası ön yüze sığar.
        /// </summary>
        [Test]
        public void BookAndHurda_TextsFitTheirLabels_InBothLanguages()
        {
            var t = BoardTokens();
            var view = new Rev6Ek5BoardProps.View((Newtonsoft.Json.Linq.JObject)t.Root);
            var en = System.IO.File.ReadAllLines(StringsPath).Where(l => l.Contains('	')).GroupBy(l => l.Split('	')[0]).ToDictionary(g => g.Key, g => g.Last().Split('	')[1]);
            var cover = Ref<PartDriver>(One<RecipeBookView>(), "cover").transform;
            var sub = Object.Instantiate(cover.Find("Alt satır").gameObject, cover).GetComponent<TMP_Text>();
            var title = Object.Instantiate(cover.Find("TXT_Cover").gameObject, cover).GetComponent<TMP_Text>();
            var stencil = Object.Instantiate(model.Slot("TXT_P_hurda").Text.gameObject, model.Slot("TXT_P_hurda").Text.transform.parent).GetComponent<TMP_Text>();
            made.AddRange(new Object[] { sub.gameObject, title.gameObject, stencil.gameObject });
            string source = sub.GetComponent<DeskLocText>().Source;
            Assert.AreEqual("SIĞINAK 07 · ÜRETİM@@defter", source);
            Assert.AreEqual("SIĞINAK 07 · ÜRETİM", sub.text, "kayıtlı yazı bağlamsız Türkçe");
            Assert.AreEqual("SHELTER 07 · PROD.", en[source], "dar etiketin İngilizcesi");
            Rect Px(TMP_Text text)
            {
                text.ForceMeshUpdate(true);
                var b = text.textBounds;
                Vector2 a = view.Px(model.transform.InverseTransformPoint(text.transform.TransformPoint(b.min))), c = view.Px(model.transform.InverseTransformPoint(text.transform.TransformPoint(b.max)));
                return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
            }
            var label = Rect.MinMaxRect(237f, 675f, 366f, 756f);   // etiketin hedefteki kutusu (K4 px)
            foreach (bool english in new[] { false, true })
            {
                string lang = english ? "EN " : "TR ";
                sub.text = english ? en[source] : "SIĞINAK 07 · ÜRETİM";
                title.text = english ? en["TARİF DEFTERİ"] : "TARİF DEFTERİ";
                stencil.text = english ? en["HURDA"] : "HURDA";
                var s = Px(sub); var h = Px(title); var m = Px(stencil);
                Assert.AreEqual(1, sub.textInfo.lineCount, lang + "alt satır tek satır");
                Assert.AreEqual(2, title.textInfo.lineCount, lang + "başlık iki satır");
                Assert.IsTrue(Inside(label, s, -3f), lang + "alt satır etikette, kenarda en az 3 px: " + s);
                Assert.IsTrue(Inside(label, h, -3f), lang + "başlık etikette, kenarda en az 3 px: " + h);
                Assert.Less(h.yMax, s.yMin + 2f, lang + "başlık alt satıra binmez: " + h + " " + s);
                Assert.IsTrue(m.xMin > 1529f + 8f && m.xMax < 1764f - 8f, lang + "şablon ön yüzde: " + m);
            }
            Assert.AreEqual((float)t["book"]["text"]["sub"]["em"], 11f, 1e-4f, "alt satır 11 px (Ek5-S133 (a); SiginakTextScan adıyla istisna sayar)");
        }

        [Test]
        public void KitIcons_MatchKitKinds()
        {
            foreach (var (prefab, type, field) in new[]
                     {
                         ("RecipeCard", typeof(RecipeCardFace), "icons"), ("RecipeBookPage", typeof(RecipeBookPage), "icons"),
                     })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(CardDir + prefab + ".prefab");
                Assert.IsNotNull(go, prefab);
                var comp = go.GetComponentInChildren(type, true);
                var p = new SerializedObject(comp).FindProperty(field);
                Assert.AreEqual(BoardLayout.KitKinds.Length, p.arraySize, prefab + "." + field + " dört eleman");
                for (int i = 0; i < p.arraySize; i++)
                {
                    var sprite = p.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(sprite, prefab + "." + field + "[" + i + "]");
                    Assert.AreEqual("picto_" + BoardLayout.KitKinds[i], sprite.name, prefab + "." + field + "[" + i + "]: çıktı kendi piktogramıyla");
                }
            }
        }

        // ================================================================ okunurluk (örnek veriyle)

        /// <summary>
        /// Gelişim kâğıtları ve pano plakaları K4'te, iş emri formu "K4 yakın"da (FOV × zoomLimit.x, SiginakTextScan.BoardNearPose) en kötü
        /// örnekle: her yazı ≥ 14 px, dört köşesi kadrajda, çizilen puntoyla (SiginakTextScan.MeasureWorld).
        /// </summary>
        [Test]
        public void Legibility_DevelopOrderAndPlates_AtK4()
        {
            var k4 = new List<(string, Camera)> { ("K4", K4()) };
            var rig = One<SiginakCameraRig>();
            float zoom = new SerializedObject(rig).FindProperty("zoomLimit").vector2Value.x;
            var near = new List<(string, Camera)> { ("K4 yakın", K4(zoom)) };
            var problems = new List<string>();
            void Check(TMP_Text t, List<(string, Camera)> cams, string what)
            {
                if (t == null) { problems.Add(what + ": yok"); return; }
                var (px, pose) = SiginakTextScan.MeasureWorld(t, cams, true, true);
                if (px < SiginakTextScan.Minimum) problems.Add($"{what} ({t.name}): {px:0.0} px · {pose}");
            }

            // Gelişim: boş ve dolu yuva, uzun metinler
            var band = One<DevelopmentBandView>();
            var empty = new DevelopmentData { Title = "HAREKET +1", EmptyHint = "kişi sürükle", Need = 3 };
            var filled = new DevelopmentData { Title = "CAN +1", PersonId = "x", ValueFrom = "CAN 4", ValueTo = "5", Note = "bu vardiya çalışmaz", Done = 1, Need = 3 };
            band.Slots[0].Bind(empty);
            band.Slots[1].Bind(filled);
            Canvas.ForceUpdateCanvases();
            foreach (var slot in band.Slots)
                foreach (var t in slot.GetComponentsInChildren<TMP_Text>(false))
                    if (!string.IsNullOrEmpty(t.text)) Check(t, k4, "gelişim");

            // İş emri: dört yuva (en küçük punto) ve damga (K4 ve K4 yakın, büyüğü)
            // Formun kopyası doldurulur (sahne bütün sınıf için bir kez açılır; asıl formu doldurmak WorkOrder_FormInItsPlace'in
            // "boş kaydedilir" iddialarını bozar). Kopya aynı ebeveynde, aynı yerel dönüşümle: ölçü aynı; TearDown siler.
            var source = One<WorkOrderView>();
            var order = Object.Instantiate(source.gameObject, source.transform.parent).GetComponent<WorkOrderView>();
            order.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            order.transform.localScale = source.transform.localScale;
            made.Add(order.gameObject);
            var d = new OrderData { State = OrderState.Missing, Status = "eksik: 2 metal + 1 kumaş", Stamp = "EKSİK" };
            foreach (var (kind, label, state) in new[] { ("metal", "METAL", OrderSlotState.Empty), ("metal", "METAL", OrderSlotState.Empty),
                         ("kimyasal", "KİMYASAL", OrderSlotState.Missing), ("kumas", "KUMAŞ", OrderSlotState.Empty) })
                d.Slots.Add(new OrderSlotData { Kind = kind, KindLabel = label, State = state });
            order.SetSheet(d);
            var both = k4.Concat(near).ToList();
            foreach (var t in order.GetComponentsInChildren<TMP_Text>(false))
                if (!string.IsNullOrEmpty(t.text)) Check(t, both, "iş emri");

            // Plakalar (K4). Ek 4 · E3 11.9: kit yığınının sayısı kit kartının yüzünde (SiginakTextScan BoardCards); eski TXT_Count_i kapalı
            foreach (var s in model.Slots.Where(s => s != null && s.SlotName.StartsWith("TXT_P_") && s.gameObject.activeInHierarchy && s.SlotName != "TXT_P_hurda"))
                Check(s.Text, k4, "plaka");
            for (int i = 0; i < BoardLayout.KitKinds.Length; i++)
                Assert.IsFalse(model.Slot("TXT_Count_" + i).gameObject.activeSelf, "TXT_Count_" + i + " kapalı (sayı kart yüzünde)");

            // Ek 5 · Ek5-F7: KİŞİ DOSYASI kâğıdı (K4): ad, meslek, damga, satırlar ve beş ustalık; seçim yokken yalnız ipucu
            var paper = One<PersonFilePaperView>();
            var f = new FolderData { PersonId = "x", Name = "Bartholomew", Profession = "Sağlık çalışanı" };
            f.PaperRows.Add(new FolderLine("KAYIT", "V.006 · kefil: Bartholomew"));
            f.PaperRows.Add(new FolderLine("KARAR", "V.009 · kabul · tam erişim"));
            f.PaperRows.Add(new FolderLine("İZLER", "Bağımsız bulgu: 2"));
            f.PaperRows.Add(new FolderLine("USTALIK", null));
            foreach (string skill in new[] { "Teknisyen", "EMP", "Analist", "Üretim", "Mutfak" }) f.Skills.Add(new FolderSkill(skill, 2));
            f.Stamp = "TECRİT · KARAR";
            paper.Bind(f, "");
            foreach (var t in paper.GetComponentsInChildren<TMP_Text>(false))
                if (!string.IsNullOrEmpty(t.text)) Check(t, k4, "dosya kâğıdı");
            Assert.IsTrue(paper.Photo.activeSelf && paper.Stamp.activeSelf, "seçim varken fotoğraf ve damga açık");
            paper.Bind(null, "— kart seç —");
            Check(paper.HintText, k4, "dosya ipucu");
            Assert.IsFalse(paper.Photo.activeSelf || paper.Stamp.activeSelf, "seçim yokken fotoğraf ve damga gizli");
            Assert.AreEqual(1, paper.GetComponentsInChildren<TMP_Text>(false).Count(t => !string.IsNullOrEmpty(t.text)), "seçim yokken yalnız ipucu yazar");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
