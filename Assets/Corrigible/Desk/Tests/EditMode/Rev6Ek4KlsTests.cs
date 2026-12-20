using System.IO;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E4 adım 5 (KLS): 5a tasarımın KLS kamerası (<c>cameras.KLS</c>; Ek 3 şalterine göre tasarımın pozu: tabela dörtgeni ve titreme
    /// yaylarının merkezleri tasarım pikselinde), 5b poz 11'in iki yeni ışığı (<c>lastSwitch.lights</c>: <c>switchKey</c> gölgeli,
    /// <c>switchFill</c> gölgesiz; yalnız poz 11'de yanar, 13 girişte ve bağlarda, sahnede kapalı; ışık katmanı yalnız son şalterin
    /// renderer'larında), 5d titreme yayları (<see cref="LastSwitchShake"/>: <c>SiginakHud/Last switch shake</c>, etiketin altında, şalterin
    /// <c>Denied</c>'ını dinler, tık almaz, altı yay). Boş sahne açıkken koşar (DeskGame eklemeli açılır, kaydedilmeden kapanır).
    /// </summary>
    public sealed class Rev6Ek4KlsTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string RecipePath = "Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset";

        static JObject tok;
        static JObject Tok => tok ??= JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        static JToken At(string path) => path.Split('.').Aggregate((JToken)Tok, (n, k) => n?[k]);
        static float F(string path) => (float)At(path);
        static Vector3 V3(string path) { var a = At(path); return new Vector3((float)a[0], (float)a[1], (float)a[2]); }

        static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();
        static Object Ref(Object owner, string field) => new SerializedObject(owner).FindProperty(field).objectReferenceValue;
        static Transform Room(Scene scene) => scene.GetRootGameObjects().Single(g => g.name == "SiginakRoom").transform;

        static void InScene(System.Action<Scene> check)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Rig'in KLS yuvasının ölçüm kamerası (fiziksel, dikey kapı; 1920 × 1080).</summary>
        static Camera KlsCamera(Scene scene)
        {
            var rig = One<SiginakCameraRig>(scene);
            Assert.IsTrue(rig.TryGetPose(SiginakPose.LastSwitch, out var slot), "KLS yuvası");
            var sensor = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
            var cam = new GameObject("E4 5 KLS ölçü") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.usePhysicalProperties = true;
            cam.sensorSize = sensor;
            cam.gateFit = Camera.GateFitMode.Vertical;
            cam.focalLength = Camera.FieldOfViewToFocalLength(slot.fieldOfView, sensor.y);
            cam.lensShift = new Vector2(0, slot.lensShiftY);
            cam.nearClipPlane = slot.nearClip > 0 ? slot.nearClip : 0.03f;
            cam.transform.SetPositionAndRotation(slot.anchor.position, slot.anchor.rotation);
            return cam;
        }

        static void Destroy(Camera cam)
        {
            if (cam == null) return;
            var rt = cam.targetTexture;
            cam.targetTexture = null;
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            Object.DestroyImmediate(cam.gameObject);
        }

        static Vector2 Px(Camera cam, Vector3 world) { var s = cam.WorldToScreenPoint(world); return new Vector2(s.x, 1080 - s.y); }

        // ---------------------------------------------------------------- 5a · kamera

        [Test]
        public void KlsCamera_IsDesignPose_TabelaAndArcCentresInDesignPixels() => InScene(scene =>
        {
            var rig = One<SiginakCameraRig>(scene);
            Assert.IsTrue(rig.TryGetPose(SiginakPose.LastSwitch, out var slot));
            Assert.AreEqual("KLS", slot.anchor.name);
            Assert.Less(Vector3.Distance(V3("cameras.KLS.pos"), slot.anchor.position), 1e-3f, "Poses/KLS = cameras.KLS.pos");
            Assert.Less(Vector3.Angle(slot.anchor.forward, V3("cameras.KLS.target") - slot.anchor.position), 0.1f, "bakış cameras.KLS.target'a");
            Assert.AreEqual(F("cameras.KLS.fovV"), slot.fieldOfView, 1e-3f, "fovV = token (45,754)");
            Assert.AreEqual(45.754f, slot.fieldOfView, 1e-3f, "tasarımın odağı f 1279,8 px");
            var e = slot.anchor.eulerAngles;
            Assert.AreEqual(24.08f, e.x, 0.05f, "eğim (salter_kls.md §2.4)");
            Assert.AreEqual(-9.89f, e.y > 180 ? e.y - 360 : e.y, 0.05f, "sapma");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0, e.z), 0.01f, "yuvarlanma yok");
            Assert.AreEqual(44f, (float)Tok["_was_1_5"]["cameras.KLS.fovV"], 1e-4f, "1.4 değeri _was_1_5'te");
            CollectionAssert.Contains(((JArray)Tok["_changed_1_5"]).Select(x => (string)x).ToList(), "cameras.KLS.fovV");

            var sw = Room(scene).Find("Shell/Last switch");
            var cam = KlsCamera(scene);
            try
            {
                // Tabela dörtgeni: köşe izdüşümlerinin ortalaması tasarımın plate2 dörtgeninin merkezinde (köşe artığı yapısal: plate2 2B)
                var c = sw.position + V3("lastSwitch.model.tabela.centerLocal");
                var size = At("lastSwitch.model.tabela.sizeM");
                float hx = (float)size[0] / 2, hy = (float)size[1] / 2;
                var corners = new[] { new Vector3(-hx, hy, 0), new Vector3(hx, hy, 0), new Vector3(hx, -hy, 0), new Vector3(-hx, -hy, 0) }.Select(o => Px(cam, c + o)).ToArray();
                var quad = (JArray)At("lastSwitch.plate.quadPxKLS");
                var design = new Vector2(quad.Sum(q => (float)q[0]) / 4, quad.Sum(q => (float)q[1]) / 4);
                var mine = new Vector2(corners.Average(p => p.x), corners.Average(p => p.y));
                Assert.Less(Vector2.Distance(design, mine), 6f, "tabela tasarımın dörtgeninde: " + mine + " ↔ " + design);
                for (int i = 0; i < 4; i++)
                    Assert.Less(Vector2.Distance(corners[i], new Vector2((float)quad[i][0], (float)quad[i][1])), 30f, "köşe " + i + " (plate2 iç dörtgen, artık ≤ 30 px)");
                // Titreme yaylarının merkezleri: kls.js shake(770, 1140, 600)
                Assert.Less(Vector2.Distance(new Vector2(770, 600), Px(cam, sw.position + V3("lastSwitch.shake.leftLocal"))), 3f, "sol yay merkezi");
                Assert.Less(Vector2.Distance(new Vector2(1140, 600), Px(cam, sw.position + V3("lastSwitch.shake.rightLocal"))), 3f, "sağ yay merkezi");
            }
            finally { Destroy(cam); }
        });

        // ---------------------------------------------------------------- 5b · ışık

        [Test]
        public void KlsLights_OnlyInPose11_BoundSavedOff_LayerOnlyOnLastSwitch() => InScene(scene =>
        {
            const string L = "lastSwitch.lights.";
            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            Assert.AreEqual(13, recipe.Entries.Count, "13 poz");
            var room = Room(scene);
            var sw = room.Find("Shell/Last switch");
            var lighting = room.GetComponentsInChildren<PoseLighting>(true).Single();
            uint bit = 1u << (int)F(L + "renderingLayer");
            Assert.IsTrue(recipe.TryGet(SiginakPose.LastSwitch, out var kls));
            Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(kls), 4, "poz 11'de en çok dört gölgeli");
            foreach (var key in new[] { "key", "fill" })
            {
                string id = (string)At(L + key + ".id");
                bool shadow = key == "key";
                foreach (var e in recipe.Entries)
                {
                    var s = e.lights.Where(x => x.id == id).ToList();
                    Assert.AreEqual(1, s.Count, e.pose + ": " + id + " bir kez");
                    Assert.AreEqual(e.pose == SiginakPose.LastSwitch, s[0].on, e.pose + ": " + id + " yalnız poz 11'de yanar");
                    Assert.AreEqual(e.pose == SiginakPose.LastSwitch && shadow, s[0].shadows, e.pose + ": " + id + " gölgesi");
                }
                var state = kls.lights.Single(x => x.id == id);
                Assert.AreEqual(F(L + key + ".urpI"), state.intensity, 1e-4f, id + ": tarif şiddeti = urpI");

                Light light = null;
                for (int i = 0; i < lighting.BindingCount; i++) if (lighting.BindingAt(i).id == id) light = lighting.BindingAt(i).light;
                Assert.IsNotNull(light, id + " PoseLighting.bindings'te");
                Assert.AreEqual((string)At(L + key + ".object"), light.name);
                Assert.AreSame(room, light.transform.parent, id + " SiginakRoom'un altında");
                Assert.IsFalse(light.enabled, id + " sahnede kapalı kayıtlı (poz 0'da sönük)");
                Assert.AreEqual(LightType.Spot, light.type);
                Assert.AreEqual(shadow, light.shadows != LightShadows.None, id + " gölge");
                ColorUtility.TryParseHtmlString((string)At(L + key + ".color"), out var col);
                Assert.Less(Vector4.Distance(col, light.color), 1e-3f, id + " rengi");
                Assert.AreEqual(state.intensity, light.intensity, 1e-4f, id + " sahne şiddeti = poz 11");
                Assert.AreEqual(F(L + key + ".outer"), light.spotAngle, 1e-3f);
                var pos = sw.position + V3(L + key + ".dirFromRoot").normalized * F(L + key + ".distM");
                Assert.Less(Vector3.Distance(pos, light.transform.position), 1e-3f, id + " konumu kök + yön × uzaklık");
                Assert.Less(Vector3.Angle(light.transform.forward, sw.position - light.transform.position), 0.1f, id + " köke bakar");
                var u = light.GetComponent<UniversalAdditionalLightData>();
                Assert.IsNotNull(u);
                Assert.AreEqual(bit, (uint)u.renderingLayers, id + " yalnız son şalterin katmanı");
                Assert.IsFalse(u.customShadowLayers, id + " gölgeyi de yalnız o katman atar");
            }
            foreach (var r in sw.GetComponentsInChildren<Renderer>(true))
                Assert.AreNotEqual(0u, r.renderingLayerMask & bit, r.name + " son şalterin ışık katmanında");
            var outside = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => !r.transform.IsChildOf(sw) && (r.renderingLayerMask & bit) != 0).Select(r => r.name).ToList();
            Assert.IsEmpty(outside, "katman yalnız son şalterde");
            // Poz 0'da (K1) ikisi sönük: K1 kalibrasyonu değişmez
            Assert.IsTrue(recipe.TryGet(SiginakPose.Desk, out var k1));
            Assert.IsFalse(k1.lights.Any(x => (x.id == "switchKey" || x.id == "switchFill") && x.on));
            // 5b kalibrasyonu (lastSwitch.lights._kalib, SORU-5-C): kapak ön yüzü crtLeak'in ayna yönünde → poz 11'de crtLeak 0,1, öbür pozlar 0,3;
            // kapak ön yüzünde speküler parlama kapalı
            foreach (var e in recipe.Entries)
            {
                var crt = e.lights.Single(x => x.id == "crtLeak");
                if (e.pose == SiginakPose.LastSwitch) Assert.IsTrue(crt.on, "poz 11'de crtLeak yanar (kısık)");
                Assert.AreEqual(e.pose == SiginakPose.LastSwitch ? 0.1f : 0.3f, crt.intensity, 1e-4f, e.pose + ": crtLeak şiddeti");
            }
            var front = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter/Materials/e4_salter_kapak_on.mat");
            Assert.IsNotNull(front);
            Assert.AreEqual(0f, front.GetFloat("_SpecularHighlights"), 1e-5f, "kapak ön yüzü: speküler parlama kapalı");
            Assert.IsTrue(front.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF"));
            Assert.IsTrue(sw.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Contains(front)), "kapak ön yüzü son şalterde");
        });

        // ---------------------------------------------------------------- 5d · titreme yayları

        [Test]
        public void LastSwitchShake_WiredUnderHud_DrawsSixArcsAtDesignCentres() => InScene(scene =>
        {
            var shake = One<LastSwitchShake>(scene);
            var room = Room(scene);
            var hud = room.Find("SiginakHud");
            Assert.AreEqual("Last switch shake", shake.name);
            Assert.AreSame(hud, shake.transform.parent, "SiginakHud'un altında");
            Assert.Less(shake.transform.GetSiblingIndex(), hud.Find("Hover tag").GetSiblingIndex(), "etiketin altında çizilir");
            var sw = room.Find("Shell/Last switch");
            Assert.AreSame(sw, shake.Anchor, "kök Shell/Last switch");
            Assert.AreSame(One<SiginakLastSwitch>(scene).Switch, shake.Source, "Denied'ı veren son şalter");
            Assert.AreSame(One<SiginakCameraRig>(scene).GetComponent<Camera>(), shake.View, "oda kamerası");
            Assert.IsNotNull(shake.Arcs);
            Assert.AreSame(shake.gameObject, shake.Arcs.gameObject);
            Assert.IsFalse(shake.Arcs.raycastTarget, "tık almaz");
            Assert.IsFalse(shake.Arcs.enabled, "kapalı kayıtlı");
            var rt = (RectTransform)shake.transform;
            Assert.AreEqual(Vector2.zero, rt.anchorMin);
            Assert.AreEqual(Vector2.one, rt.anchorMax);
            Assert.AreEqual(0.6f, LastSwitchShake.Duration, 1e-4f, "lastSwitch.shake.s");

            var cam = KlsCamera(scene);
            var keep = (shake.Anchor, shake.Source, shake.View, shake.Arcs);
            try
            {
                shake.Configure(keep.Anchor, keep.Source, cam, keep.Arcs);
                shake.Play();
                Assert.IsTrue(shake.Visible, "tıkta görünür");
                Assert.AreEqual(6, shake.Arcs.PathCount, "iki yanda üçer yay");
                Assert.Less(Vector2.Distance(new Vector2(770, 600), shake.LeftPx), 3f, "sol merkez " + shake.LeftPx);
                Assert.Less(Vector2.Distance(new Vector2(1140, 600), shake.RightPx), 3f, "sağ merkez " + shake.RightPx);
                Assert.AreEqual(F("lastSwitch.shake.strokePx"), shake.Arcs.Thickness, 1e-4f, "3 px");
                Assert.Less(Vector4.Distance(SiginakTheme.Active.ColorOf("lastSwitch.shake.color"), shake.Arcs.color), 1e-3f, "rgba(236,230,214,0,85)");
                Assert.AreEqual(0.85f, shake.Arcs.color.a, 1e-3f);
                shake.Stop();
                Assert.IsFalse(shake.Visible, "süre bitince kalkar");
                shake.Preview = true;
                shake.Refresh();
                Assert.IsTrue(shake.Visible, "kare önizlemesi");
                shake.Preview = false;
                shake.Refresh();
                Assert.IsFalse(shake.Visible);
            }
            finally
            {
                shake.Preview = false;
                shake.Configure(keep.Anchor, keep.Source, keep.View, keep.Arcs);
                Destroy(cam);
            }
        });
    }
}
