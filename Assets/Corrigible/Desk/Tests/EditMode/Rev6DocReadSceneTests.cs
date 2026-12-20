using System.Linq;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.18 (K8D, olay belgesi okuma) kaydedilmiş DeskGame: <c>Poses/K8D</c> çapası ve rig'in DocRead yuvası (fov
    /// <c>cameras.K8D.fovV</c>, lens kaydırması 0), çapa belge çekmecesinin kökünden ve <c>cameras.K8D.*</c> tokenlarından hesaplanan pozla
    /// aynı (çekmece sonradan kayarsa yakalar); ışık tarifinde DocRead girişi Door'un kopyası (gölgeli ≤ 4); sunucu ödülünün yüzünde
    /// RİSK başlığı kapalı, tutanakta açık; K8 ↔ K8D geçişi <c>admission.motion.readS</c>.
    /// Sahne gerektiren testler kullanıcının açık DeskGame'ine dokunmaz (<c>Assert.Ignore</c>); boş sahnede koş.
    /// </summary>
    public sealed class Rev6DocReadSceneTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string RecipePath = "Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset";

        Scene scene, previous;
        bool opened;

        void Open()
        {
            if (opened) return;
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            opened = true;
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            opened = false;
        }

        T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        static SiginakTheme Theme => SiginakTheme.Active;

        [Test]
        public void K8D_Anchor_FromDrawerAndTokens()
        {
            Open();
            var rig = All<SiginakCameraRig>().Single();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.DocRead, out var slot), "rig'de DocRead (K8D) yuvası");
            Assert.AreEqual("K8D", slot.anchor.name);
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Door, out var k8), "K8 yuvası");
            Assert.AreSame(k8.anchor.parent, slot.anchor.parent, "K8D çapası Poses altında");
            Assert.AreEqual(Theme.NumberOf("cameras.K8D.fovV", -1), slot.fieldOfView, 1e-4f, "fov cameras.K8D.fovV");
            Assert.Greater(slot.fieldOfView, 30f, "Ek 4 · E3 9e: fov tokenla değişti (40 → ≈ 38)");
            Assert.AreEqual(0f, slot.lensShiftY, 1e-6f, "lens kaydırması yok");

            var drawer = All<PassDrawer>().Single().transform;
            Assert.AreEqual("Belge çekmecesi", drawer.name);
            var lp = Theme.Vector("cameras.K8D.drawerLocalPos");
            var lt = Theme.Vector("cameras.K8D.drawerLocalTarget");
            var pos = drawer.position + drawer.rotation * lp;
            var rot = Quaternion.LookRotation(drawer.position + drawer.rotation * lt - pos, Vector3.up);
            Assert.Less(Vector3.Distance(pos, slot.anchor.position), 0.01f, "çapa çekmeceye göre yerinde (Rev6A3K8OkumaOnce yeniden koşulmalı)");
            Assert.Less(Quaternion.Angle(rot, slot.anchor.rotation), 0.5f, "çapa çekmeceye bakıyor");
            Assert.AreEqual(k8.anchor.parent.GetComponentsInChildren<Transform>(true).Count(t => t.name == "K8D"), 1, "tek K8D çapası");
        }

        /// <summary>
        /// K8D (DocRead) tarifinin sözleşmesi. Rev6 A3'te K8'in bire bir kopyasıydı (+ okuma dolgusu); Ek 4 · E3 8f (§14 K49) kapı pozunun
        /// (K8) kendi ışık turlarıyla ayrıldı; 9. adımda (K8R, 9c/9f) eldeki kâğıt PostWorld'de ışıksız çizildiği için (9 düzeltmesi: ele
        /// gelirken ve dönerken de) okuma dolgusu (envFill) ve tezgâh lambası (counterSpot) gerekmez (tasarımda sağ tezgâh karanlık). Kalan
        /// sözleşme (tasarım kuralı değil, Rev3 sözleşmesi): tek DocRead girişi; K8 ile aynı ışık kimlikleri aynı sırada; dolgu açıksa
        /// gölgesiz; çekmece spotu iki pozda da yanık ve gölgeli; iki pozda da gölgeli ışık ≤ 4; K8D'de tezgâh lambası kapalı ya da ≤ 0,3.
        /// (Eski adı <c>K8D_LightRecipe_IsTheDoorCopy_PlusReadingFill</c>; 9 düzeltmesinde sözleşmeye göre yeniden adlandırıldı.)
        /// </summary>
        [Test]
        public void K8D_LightRecipe_SameIdsAsDoor_DrawerSpotLit_CounterOff()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            Assert.IsNotNull(recipe, RecipePath);
            Assert.IsTrue(recipe.TryGet(SiginakPose.Door, out var door), "Door girişi");
            Assert.IsTrue(recipe.TryGet(SiginakPose.DocRead, out var read), "DocRead girişi");
            Assert.AreEqual(1, recipe.Entries.Count(e => e.pose == SiginakPose.DocRead), "tek DocRead girişi");
            CollectionAssert.AreEqual(door.lights.Select(l => l.id).ToArray(), read.lights.Select(l => l.id).ToArray(), "aynı ışık kimlikleri, aynı sıra");
            var fill = read.lights.Single(l => l.id == "envFill");
            Assert.IsFalse(fill.on && fill.shadows, "dolgu açıksa gölgesiz");
            foreach (var e in new[] { door, read })
            {
                var spot = e.lights.Single(l => l.id == "drawerSpot");
                Assert.IsTrue(spot.on && spot.shadows && spot.intensity > 0f, e.pose + ": çekmece spotu yanık ve gölgeli");
                Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(e), PoseLightRecipe.MaxShadowed, e.pose + ": gölgeli ışık ≤ 4");
            }
            var counter = read.lights.Single(l => l.id == "counterSpot");
            Assert.IsFalse(counter.on && counter.intensity > 0.3f, "Ek 4 · E3 9f: K8D'de tezgâh lambası kapalı ya da ≤ 0,3 (tasarımda sağ tezgâh karanlık)");
        }

        [Test]
        public void ServerReward_HasNoRiskHeader_EventPaperDoes()
        {
            Open();
            var reward = (ShelterEventPaperView)new SerializedObject(All<SiginakServerReward>().Single()).FindProperty("view").objectReferenceValue;
            var paper = (ShelterEventPaperView)new SerializedObject(All<SiginakShelterEvent>().Single()).FindProperty("view").objectReferenceValue;
            Assert.IsNotNull(reward?.Face, "ödül yüzü");
            Assert.IsNotNull(paper?.Face, "tutanak yüzü");
            Assert.IsFalse(reward.Face.ShowRiskHeader, "ödülde üçüncü sütun girdi satırıdır (başlıksız)");
            Assert.IsTrue(paper.Face.ShowRiskHeader, "tutanakta RİSK başlığı");
            Assert.IsNotNull(reward.Face.ColRisk, "ödülün RİSK başlığı bağlı (gizli)");
            Assert.AreEqual("RİSK", paper.Face.ColRisk.GetComponent<DeskLocText>().Source);
            Assert.AreEqual(new Vector2(240, Theme.NumberOf("shelterEvent.paper.heightMm", -1)), paper.Face.SizeMm, "Ek 4 · E3 9b: 240 × 145,2");
        }

        [Test]
        public void K8D_PoseSeconds_IsReadS()
        {
            var go = new GameObject("Camera", typeof(Camera));
            try
            {
                var rig = go.AddComponent<SiginakCameraRig>();
                rig.Configure(go.GetComponent<Camera>(), null, new SiginakCameraRig.PoseSlot[0], new Vector2(36, 20.25f), 0.45f, 0.15f);
                float read = Theme.NumberOf("admission.motion.readS", -1);
                Assert.AreEqual(read, rig.PoseSeconds(SiginakPose.Door, SiginakPose.DocRead), 1e-6f, "K8 → K8D");
                Assert.AreEqual(read, rig.PoseSeconds(SiginakPose.DocRead, SiginakPose.Door), 1e-6f, "K8D → K8");
                Assert.AreEqual(read, rig.PoseSeconds(SiginakPose.Admission, SiginakPose.DocRead), 1e-6f, "K8A → K8D");
                Assert.AreEqual(12, (int)SiginakPose.DocRead, "sayı asset'lerde saklı: sonda");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void K8D_HandLayout_LeftOfScreen()
        {
            var centre = DocReadFocus.Centre;
            Assert.Less(centre.x, 0.45f, "kâğıt ekranın solunda (açık tabla sağda)");
            Assert.Greater(DocReadFocus.Fraction, 0.5f);
            Assert.AreEqual(1080f * DocReadFocus.Fraction / ShelterEventPaperFace.HeightMm, ShelterEventPaperFace.PxPerMm, 1e-4f,
                "yüzün punto tabanı el kesriyle aynı tokendan");
        }
    }
}
