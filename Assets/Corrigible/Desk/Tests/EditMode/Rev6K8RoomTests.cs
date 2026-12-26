using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Desk.EditorTools.Rev6;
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
    /// Rev6 Aşama 3 · k8-mekan (3.14, 3.15): kaydedilmiş DeskGame'de kapının mekânı. Belge çekmecesi (Docs/UI_Rev6/SonSalter_BelgeCekmecesi,
    /// 25 Aralık 2026: belge_cekmecesi.glb, duvarın önünde kapalı kutu, mille bağlı kol; açıları ve ışıkları tokendan), pervaz ile kaydırılmış
    /// tezgâh arasında kesişmesiz; çekmece spotu (R10) Spot 52°, gölgeli, tarifte yalnız Door'da yanık; kapı kanadı koridora açılır (Kararlar
    /// 8) ve 0–95° boyunca odaya girmez, çekmeceye değmez; ziyaretçi yuvaları ve yakın koridor lambası kanattan uzakta; KABUL mavisi ile
    /// seçim mavisinin ΔE00'ı kayıtlı. Ek 4 · E3 8 (K31, K32, cevap Q10): çekmece kökü <c>admission.docDrawer.rootPos</c>'ta; interkom ve buğu camı
    /// silindi; spotun açısı, rengi ve yeri tokendan. Sahneyi tek seferlik <c>Rev6A3K8MekanOnce</c> kurar; testler ona bağlı
    /// değildir. Sahne testleri kullanıcının açık DeskGame'ine dokunmaz (<c>Assert.Ignore</c>); boş sahnede koş.
    /// </summary>
    public sealed class Rev6K8RoomTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string StringsPath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const string RecipePath = "Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset";
        const float Mm = 0.001f, WallX = 2.2f;

        Scene scene, previous;
        bool opened;
        GameObject[] roots;
        readonly List<Object> spawned = new List<Object>();

        static SiginakTheme Theme => SiginakTheme.Active;

        void Open()
        {
            if (opened) return;
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            roots = scene.GetRootGameObjects();
            opened = true;
        }

        [TearDown]
        public void DestroySpawned()
        {
            foreach (var o in spawned) if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            opened = false;
        }

        T One<T>() where T : Component
        {
            var all = roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToList();
            Assert.AreEqual(1, all.Count, typeof(T).Name + " sayısı");
            return all[0];
        }

        PassDrawer Drawer => One<PassDrawer>();
        DoorProp Door => One<DoorProp>();
        AdmissionStation Station => One<AdmissionStation>();
        Transform Room => roots.Single(g => g.name == "SiginakRoom").transform;

        // ---------------------------------------------------------------- geometri

        static Bounds WorldBounds(Transform t, Bounds local)
        {
            var b = new Bounds(t.TransformPoint(local.center), Vector3.zero);
            foreach (var c in Corners(local)) b.Encapsulate(t.TransformPoint(c));
            return b;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        /// <summary>Alt ağaçtaki mesh'lerin dünya kutuları (pasifler dahil, yazılar hariç; <paramref name="skip"/> alt ağaçları atlanır).</summary>
        static List<(Bounds b, string name)> Meshes(Transform under, params Transform[] skip) =>
            under.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.GetComponent<TMP_Text>() == null && f.GetComponent<Renderer>() != null && !skip.Any(s => s != null && f.transform.IsChildOf(s)))
                .Select(f => (WorldBounds(f.transform, f.sharedMesh.bounds), Rev3SceneRefAudit.PathOf(f.transform))).ToList();

        static Bounds Union(IEnumerable<Bounds> all)
        {
            var list = all.ToList();
            Assert.IsNotEmpty(list, "kutu yok");
            var b = list[0];
            foreach (var x in list.Skip(1)) b.Encapsulate(x);
            return b;
        }

        static bool InBand(Bounds b) => b.max.y >= 0.8f && b.min.y <= 1.3f;

        /// <summary>İnterkom kutusu (Ek 4 · E3 8d'den beri sahnede yok: null; cevap Q10).</summary>
        Transform Intercom => Door.GetComponentsInChildren<Rev3Model>(true).SingleOrDefault(m => m.ModelName == "IntercomBox")?.transform;

        /// <summary>Kapının (kanat ve interkom hariç) odaya taşan, y bandındaki kutuları: pervaz.</summary>
        List<(Bounds b, string name)> DoorFrame() =>
            Meshes(Door.transform, Door.Leaf, Intercom).Where(x => InBand(x.b) && x.b.size.x <= 2f && x.b.size.y <= 2f && x.b.size.z <= 2f && x.b.min.x < WallX - 0.003f).ToList();

        Bounds DrawerBox() => Union(Meshes(Drawer.transform).Select(x => x.b));

        /// <summary>
        /// Yerel noktaların kutusu (<paramref name="local"/>'ın AABB'si, <paramref name="toWorld"/> ile dönmüş) dünya kutusuyla kesişiyor mu:
        /// ayırıcı eksen sınaması (iki kutunun altı ekseni ve dokuz çapraz çarpımı). Ayırıcı eksen varsa false.
        /// </summary>
        static bool ObbIntersectsAabb(List<Vector3> local, Matrix4x4 toWorld, Bounds box)
        {
            Vector3 lmin = local[0], lmax = local[0];
            foreach (var q in local) { lmin = Vector3.Min(lmin, q); lmax = Vector3.Max(lmax, q); }
            var a = Corners(new Bounds((lmin + lmax) * 0.5f, lmax - lmin)).Select(c => toWorld.MultiplyPoint3x4(c)).ToList();
            var b = Corners(box).ToList();
            var axes = new List<Vector3> { Vector3.right, Vector3.up, Vector3.forward,
                toWorld.MultiplyVector(Vector3.right).normalized, toWorld.MultiplyVector(Vector3.up).normalized, toWorld.MultiplyVector(Vector3.forward).normalized };
            for (int i = 0; i < 3; i++)
                for (int j = 3; j < 6; j++)
                {
                    var c = Vector3.Cross(axes[i], axes[j]);
                    if (c.sqrMagnitude > 1e-8f) axes.Add(c.normalized);
                }
            foreach (var axis in axes)
            {
                float aMin = a.Min(q => Vector3.Dot(q, axis)), aMax = a.Max(q => Vector3.Dot(q, axis));
                float bMin = b.Min(q => Vector3.Dot(q, axis)), bMax = b.Max(q => Vector3.Dot(q, axis));
                if (aMax < bMin || bMax < aMin) return false;
            }
            return true;
        }

        /// <summary>Kanadın köşe noktaları, kanadın yerelinde (her mesh'in kutu köşeleri).</summary>
        static List<Vector3> LeafLocalCorners(Transform leaf) =>
            leaf.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .SelectMany(f => Corners(f.sharedMesh.bounds).Select(c => leaf.InverseTransformPoint(f.transform.TransformPoint(c)))).ToList();

        static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var c), hex);
            return c;
        }

        static T Reference<T>(Object owner, string field) where T : Object
        {
            var p = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(p, owner.GetType().Name + "." + field);
            var r = p.objectReferenceValue as T;
            Assert.IsNotNull(r, owner.GetType().Name + "." + field);
            return r;
        }

        // ================================================================== 1 · model

        const string DrawerPrefab = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Oda/belge_cekmecesi.prefab";

        /// <summary>Çekmecenin modelindeki düğüm (paketin adları korunur, mesh'ler birleşmez).</summary>
        Transform Node(string name) => Drawer.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        /// <summary>Bir düğümün mesh'lerinin çekmece kökündeki kutusu (o anki pozla).</summary>
        Bounds InRoot(Transform under)
        {
            var root = Drawer.transform;
            var points = under.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<TMP_Text>() == null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => root.InverseTransformPoint(f.transform.TransformPoint(v)))).ToList();
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var q in points) b.Encapsulate(q);
            return b;
        }

        /// <summary>Model belge_cekmecesi.glb'nin prefab örneği, kökte dönüşsüz; kök yerinde (rootPos, yaw 90, ölçek 0,93); eski parça kalmadı.</summary>
        [Test]
        public void DocDrawer_ModelReplacesTheOldParts()
        {
            Open();
            var root = Drawer.transform;
            Assert.AreEqual("Belge çekmecesi", root.name);
            Assert.AreEqual("SiginakRoom", root.parent.name);
            Assert.Less(Vector3.Distance(Theme.Vector("admission.docDrawer.rootPos"), root.position), Mm, "kök: " + root.position.ToString("F4"));
            Assert.AreEqual(0f, Mathf.DeltaAngle(root.eulerAngles.y, 90f), 0.01f, "yaw 90");
            Assert.Less(Vector3.Distance(Vector3.one * Theme.NumberOf("admission.docDrawer.scale", -1f), root.localScale), 1e-5f, "ölçek");
            var model = root.GetComponentsInChildren<Transform>(true).Single(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject));
            Assert.AreEqual(DrawerPrefab, AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject)));
            Assert.AreSame(root, model.parent);
            Assert.Less(model.localPosition.magnitude + Quaternion.Angle(model.localRotation, Quaternion.identity) + (model.localScale - Vector3.one).magnitude, 1e-4f, "kökte dönüşsüz");
            foreach (string name in new[] { "Govde", "Perde", "Tup", "levha", "isik_ic", "isik_on", "isik_kol", "Tabla", "belge", "Kapak", "Cam", "Kol", "tutamak",
                         "Ok_1", "Ok_2", "Ok_3", "Ok_4", "Ok_5", "Ok_6" }) Assert.IsNotNull(Node(name), name);
            foreach (string gone in new[] { "DocDrawer6", "Tabla gövdesi", "Ön kapak", "Kulp", "Lamba", "Lamba gövdesi", "Lamba ışığı", "Şalter", "Kutu", "Kol gövdesi" })
                Assert.IsFalse(root.GetComponentsInChildren<Transform>(true).Any(t => t.name == gone), "eski parça kaldı: " + gone);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<TMP_Text>() == null))
                foreach (var m in r.sharedMaterials) Assert.IsNotNull(m, r.name + ": malzeme");
        }

        /// <summary>BELGE yazısı <c>levha</c> düğümünde, levhanın içinde (0,250 × 0,036): ışıklı 3B TMP (URP Lit), kaynağı "BELGE", EN "DOCUMENT".</summary>
        [Test]
        public void DocDrawer_PlateText_BELGE()
        {
            Open();
            var plate = Node("levha").GetComponentInChildren<TextMeshPro>(true);
            Assert.IsNotNull(plate, "3B TMP");
            Assert.AreEqual(new Vector2(0.25f, 0.036f), plate.rectTransform.sizeDelta);
            Assert.Less(plate.transform.localPosition.magnitude, 1e-5f, "levhanın ortasında");
            var loc = plate.GetComponent<DeskLocText>();
            Assert.IsNotNull(loc, "DeskLocText");
            Assert.AreEqual("BELGE", loc.Source);
            StringAssert.Contains("URP Lit", plate.fontSharedMaterial.name, "ışıklı TMP malzemesi");
            var english = Corrigible.Core.Loc.ParseTable(File.ReadAllText(StringsPath))[Corrigible.Core.Loc.English];
            Assert.IsTrue(english.TryGetValue("BELGE", out var en), "strings.txt: BELGE");
            Assert.AreEqual("DOCUMENT", en);
            foreach (string word in new[] { "BELGE", en }) Assert.LessOrEqual(plate.GetPreferredValues(word).x, 0.25f, word + " levhaya sığar");
        }

        /// <summary>
        /// Hareketli parçalar tokendan (tabla 0 → −trayOutM, kol lever.downDeg → upDeg; kapalı kaydedilir), ışıklar düğümlerinde, gölgesiz ve
        /// kapalı; iki belge çapası <c>Tabla/belge</c>'de 18° yatık.
        /// </summary>
        [Test]
        public void DocDrawer_Parts_FromTokens()
        {
            Open();
            var d = Drawer;
            Assert.AreSame(Node("Tabla"), d.Drawer.transform);
            Assert.AreEqual(PartKind.Slide, d.Drawer.Kind);
            Assert.AreEqual(PartAxis.Z, d.Drawer.Axis);
            Assert.AreEqual(0f, d.Drawer.Rest, 1e-5f, "dinlenmede kapalı");
            Assert.AreEqual(-Theme.NumberOf("admission.docDrawer.trayOutM", -1), d.Drawer.RangeTo, 1e-4f, "trayOutM");
            Assert.AreSame(Node("Kol"), d.Lever.transform);
            Assert.AreEqual(PartKind.Rotate, d.Lever.Kind);
            Assert.AreEqual(PartAxis.X, d.Lever.Axis);
            Assert.AreEqual(PassDrawer.LeverDownDeg, d.Lever.RangeFrom, 1e-4f);
            Assert.AreEqual(PassDrawer.LeverUpDeg, d.Lever.RangeTo, 1e-4f);
            var w = d.Wired;
            Assert.AreSame(Node("Kapak"), w.flap);
            Assert.AreSame(Node("Cam"), w.glass.transform);
            Assert.AreSame(Node("Tup"), w.tube.transform);
            CollectionAssert.AreEqual(Enumerable.Range(1, 6).Select(i => "Ok_" + i), w.arrows.Select(r => r.name), "oklar yukarıdan aşağı");
            foreach (var r in w.arrows.Append(w.glass).Append(w.tube)) Assert.IsTrue(r.sharedMaterial.IsKeywordEnabled("_EMISSION"), r.name + ": ışıma açık");
            foreach (var (light, node) in new[] { (w.inside, "isik_ic"), (w.front, "isik_on"), (w.leverLight, "isik_kol") })
            {
                Assert.AreSame(Node(node), light.transform);
                Assert.AreEqual(LightType.Point, light.type);
                Assert.AreEqual(LightShadows.None, light.shadows, node + ": gölgesiz");
                Assert.IsFalse(light.enabled, node + ": kapalı kaydedilir");
            }
            foreach (var name in new[] { "Olay tutanağı kapıda", "Sunucu ödülü kapıda" })
            {
                var a = Node(name);
                Assert.AreSame(Node("belge"), a.parent, name);
                Assert.AreEqual(18f, Vector3.Angle(-a.forward, d.transform.forward) - 90f, 0.5f, name + ": 18° yatık, yüzü yukarı ve odaya");
                Assert.Greater(Vector3.Dot(a.up, d.transform.forward), 0.9f, name + ": üst kenarı perdeye");
            }
            CollectionAssert.AreEqual(new[] { d.transform.Find("drawerSpot").gameObject }, d.OpenOnly.ToArray(), "açıkken yanan tek ek ışık drawerSpot");
        }

        /// <summary>
        /// Tıklanan üç alan (modeller.json › carpistirici_onerisi): görünen parçalarını sarar, birbirine ve tezgâha girmez. Kolun alanı iki
        /// uçtaki tutamağı da içerir.
        /// </summary>
        [Test]
        public void DocDrawer_ClickAreas()
        {
            Open();
            var d = Drawer;
            var root = d.transform;
            Bounds Area(DeskTarget t)
            {
                var c = t.GetComponent<BoxCollider>();
                var b = new Bounds(root.InverseTransformPoint(t.transform.TransformPoint(c.center)), Vector3.zero);
                foreach (var q in Corners(new Bounds(c.center, c.size))) b.Encapsulate(root.InverseTransformPoint(t.transform.TransformPoint(q)));
                return b;
            }
            CollectionAssert.AreEquivalent(new[] { d.DrawerTarget.gameObject, d.BoxTarget.gameObject, d.SwitchTarget.gameObject },
                d.GetComponentsInChildren<Collider>(true).Select(c => c.gameObject), "çarpıştırıcı yalnız tıklanan üç alanda");
            Assert.IsTrue(d.DrawerTarget.transform.IsChildOf(d.Drawer.transform), "ön tablayla gider");
            Assert.IsFalse(d.BoxTarget.transform.IsChildOf(d.Drawer.transform));
            Bounds front = Area(d.DrawerTarget), box = Area(d.BoxTarget), lever = Area(d.SwitchTarget);
            Assert.IsFalse(lever.Intersects(front) || lever.Intersects(box), "kolun alanı çekmeceninkine girmez");
            var world = d.SwitchTarget.GetComponent<BoxCollider>();
            var leverWorld = WorldBounds(world.transform, new Bounds(world.center, world.size));
            var view = Station.GetComponentInChildren<CandidateGroupView>(true).transform;
            foreach (var (b, name) in Meshes(Station.transform, view)) Assert.IsFalse(b.Intersects(leverWorld), "kolun alanı tezgâhta: " + name);
            foreach (float deg in new[] { PassDrawer.LeverDownDeg, PassDrawer.LeverUpDeg })
            {
                var hinge = d.Lever.transform;
                var grip = root.InverseTransformPoint(hinge.parent.TransformPoint(hinge.localPosition + Quaternion.Euler(deg, 0, 0) * Node("tutamak").localPosition));
                Assert.IsTrue(lever.Contains(grip), "tutamak kolun alanında, " + deg + "°: " + grip.ToString("F3"));
            }
            foreach (var t in new[] { d.DrawerTarget, d.BoxTarget, d.SwitchTarget }) Assert.IsNotNull(t.Tag, t.name + ": üstüne gelme etiketi");

            // Açık çekmecede ön kapağın alanı görünen kâğıdın üstüne taşmaz: K8'den kâğıdın ortasına giden ışın kâğıda varır
            var poses = Room.GetComponentsInChildren<Transform>(true).Single(t => t.name == "K8" && t.parent != null && t.parent.name == "Poses");
            float outM = Theme.NumberOf("admission.docDrawer.trayOutM", 0.24f);
            var frontBox = d.DrawerTarget.GetComponent<BoxCollider>();
            var inTray = new Bounds(frontBox.center, frontBox.size);
            foreach (var paper in d.Drawer.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("kapıda")))
            {
                // Tablanın yerelinde: tabla açıkken kamera ona outM kadar içeriden bakar
                Vector3 eye = d.Drawer.transform.InverseTransformPoint(poses.position) + new Vector3(0, 0, outM), at = d.Drawer.transform.InverseTransformPoint(paper.position);
                Assert.IsFalse(inTray.IntersectRay(new Ray(eye, at - eye), out float hit) && hit < (at - eye).magnitude, paper.name + ": ortasını ön kapağın alanı örtmez");
            }
        }

        /// <summary>
        /// Hiçbir şey hiçbir şeyin içinden geçmez: kapalı çekmecede kâğıt perde ile cam arasında, açıkken perdenin önünde; kapak katlanırken
        /// kâğıda değmez; kol bütün yolunda pervaza ve tezgâha girmez.
        /// </summary>
        [Test]
        public void DocDrawer_PaperAndLever_ClearOfEverything()
        {
            Open();
            var d = Drawer;
            var root = d.transform;
            float curtain = InRoot(Node("Perde")).min.z;
            var flap = Node("Kapak");
            float outM = Theme.NumberOf("admission.docDrawer.trayOutM", 0.24f);
            var papers = roots.SelectMany(r => r.GetComponentsInChildren<ShelterEventPaperView>(true)).ToList();
            Assert.AreEqual(2, papers.Count);
            Vector3 lever0 = d.Lever.transform.localEulerAngles;
            var frame = DoorFrame();
            var view = Station.GetComponentInChildren<CandidateGroupView>(true).transform;
            var counter = Meshes(Station.transform, view);
            try
            {
                foreach (var paper in papers)
                {
                    var hit = (BoxCollider)paper.HitArea;
                    var size = Vector3.Scale(hit.size, hit.transform.lossyScale) / root.lossyScale.x;
                    var a = paper.DoorAnchor;
                    var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }
                        .Select(c => root.InverseTransformPoint(a.position) + root.InverseTransformDirection(a.right) * c.x * size.x / 2 + root.InverseTransformDirection(a.up) * c.y * size.y / 2).ToList();
                    float back = corners.Max(c => c.z), front = corners.Min(c => c.z);
                    float glass = InRoot(Node("Cam")).max.z;
                    Assert.Greater(front, glass, paper.name + ": kapalıyken camın arkasında");
                    var tray = InRoot(Node("Tabla"));
                    Assert.Greater(corners.Min(c => c.x), tray.min.x, paper.name + ": tablanın içinde");
                    Assert.Less(corners.Max(c => c.x), tray.max.x, paper.name + ": tablanın içinde");
                    Assert.Less(back - outM, curtain, paper.name + ": açıkken perdenin önünde");
                    for (float k = 0; k <= 1.001f; k += 0.05f)
                    {
                        // Kapağın alt kenarı kâğıdın üstünden geçer
                        float deg = PassDrawer.FlapOpenDeg * Mathf.Clamp01(k / PassDrawer.FlapAt);
                        flap.localRotation = Quaternion.Euler(deg, 0, 0);
                        var g = InRoot(flap);
                        foreach (var c in corners)
                        {
                            float z = c.z - outM * k;
                            if (z > g.min.z && z < g.max.z) Assert.Less(c.y, g.min.y, paper.name + ": kapak kâğıda değiyor, yol " + k.ToString("F2"));
                        }
                    }
                }
                for (float deg = PassDrawer.LeverDownDeg; deg <= PassDrawer.LeverUpDeg; deg += 5)
                {
                    d.Lever.transform.localRotation = Quaternion.Euler(deg, 0, 0);
                    foreach (var (b, _) in Meshes(d.Lever.transform))
                    {
                        foreach (var (f, name) in frame) Assert.IsFalse(f.Intersects(b), deg + "°: kol pervaza değiyor: " + name);
                        foreach (var (f, name) in counter) Assert.IsFalse(f.Intersects(b), deg + "°: kol tezgâha değiyor: " + name);
                    }
                }
            }
            finally
            {
                flap.localRotation = Quaternion.identity;
                d.Lever.transform.localEulerAngles = lever0;
            }
        }

        // ================================================================== 2 · yer

        /// <summary>
        /// y bandında (0,8–1,3 m) çekmece (kolu dahil) ne kapının pervazıyla ne kaydırılmış tezgâhla kesişir; pervaza bitişik
        /// (aradaki ≤ 50 mm); tezgâh K8A ile aynı z'de.
        /// </summary>
        [Test]
        public void DocDrawer_BetweenDoorAndCounter()
        {
            Open();
            var drawer = DrawerBox();
            var frame = DoorFrame();
            Assert.IsNotEmpty(frame, "kapı pervazı bulunamadı");
            float zDoorMin = frame.Min(x => x.b.min.z);
            foreach (var (b, name) in frame) Assert.IsFalse(b.Intersects(drawer), "çekmece pervaza değiyor: " + name);
            var view = Station.GetComponentInChildren<CandidateGroupView>(true).transform;
            foreach (var (b, name) in Meshes(Station.transform, view).Where(x => InBand(x.b)))
                Assert.IsFalse(b.Intersects(drawer), "çekmece tezgâha değiyor: " + name + " " + b.min.ToString("F3") + "…" + b.max.ToString("F3"));
            Assert.GreaterOrEqual(zDoorMin - drawer.max.z, 0f, "çekmece pervazın −z yanında");
            Assert.LessOrEqual(zDoorMin - drawer.max.z, 0.05f, "çekmece pervaza bitişik (kare): ara " + (zDoorMin - drawer.max.z).ToString("F3") + " m");
            Assert.AreEqual(Theme.Vector("cameras.K8A.pos").z, Station.transform.position.z, Mm, "tezgâh K8A ile aynı z");
            Assert.Less(drawer.max.x, WallX + 0.4f, "çekmecenin tüneli duvarın içinde");
            Assert.Greater(drawer.min.x, WallX - 0.25f, "kapalı çekmece duvardan en çok 250 mm taşar (inik kol dahil)");
        }

        // ================================================================== 3 · ışık (R10)

        /// <summary>
        /// Çekmece spotu: Spot, Unity koni <c>lights.drawerSpot.unitySpotAngle</c> ve iç koni <c>unityInnerSpotAngle</c> (1.4'te 52° / 20,8°;
        /// Ek 4 · E3 8f turu 5 ve adım 8 düzeltmesi), renk <c>lights.drawerSpot.color</c> (8e), 3,2 m, gölgeli, <c>shadowNearPlane</c> ≥ 0,1,
        /// kapalı kaydedilmiş; çekmece yerelinde <c>drawerLocalPos</c>'ta (E3 8c: çekmece kalkınca spot dünyada aynı yükseklikte kalır, yerel y
        /// tokendan), yönü çekmece yerelinde <c>drawerLocalEuler</c> (adım 8 düzeltmesi: eğim koniyle bağlı çift); PoseLighting bağı
        /// <c>drawerSpot</c>; tarifte Door'da yanık ve gölgeli (şiddet <c>urpIntensity</c>), öteki pozlarda (DocRead hariç) sönük; Door en çok
        /// 4 gölgeli.
        /// </summary>
        [Test]
        public void DrawerSpot_R10()
        {
            Open();
            var root = Drawer.transform;
            var spotT = root.Find("drawerSpot");
            Assert.IsNotNull(spotT, "Belge çekmecesi/drawerSpot");
            var light = spotT.GetComponent<Light>();
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Spot, light.type);
            Assert.AreEqual(Theme.NumberOf("lights.drawerSpot.unitySpotAngle", -1f), light.spotAngle, 0.01f, "lights.drawerSpot.unitySpotAngle");
            Assert.AreEqual(Theme.NumberOf("lights.drawerSpot.unityInnerSpotAngle", -1f), light.innerSpotAngle, 0.01f, "lights.drawerSpot.unityInnerSpotAngle");
            Assert.LessOrEqual(light.innerSpotAngle, light.spotAngle, "iç koni dış koninin içinde");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Theme.ColorOf("lights.drawerSpot.color")), ColorUtility.ToHtmlStringRGB(light.color), "lights.drawerSpot.color");
            Assert.AreEqual(3.2f, light.range, 1e-3f);
            Assert.AreNotEqual(LightShadows.None, light.shadows, "gölgeli");
            Assert.GreaterOrEqual(light.shadowNearPlane, 0.1f);
            Assert.IsFalse(light.enabled, "kapalı kaydedilir (PoseLighting açar)");
            // Kayıt 28 (21 Aralık 2026): nesne yalnız çekmece kapalı değilken etkin (PassDrawer.openOnly); sahne kapalı çekmeceyle kaydedilir
            Assert.IsFalse(spotT.gameObject.activeSelf, "çekmece kapalıyken drawerSpot kapalı");
            CollectionAssert.Contains(Drawer.OpenOnly.ToArray(), spotT.gameObject, "PassDrawer.openOnly drawerSpot'u açar");
            var want = root.TransformPoint(Theme.Vector("lights.drawerSpot.drawerLocalPos"));
            Assert.AreEqual(want.x, spotT.position.x, Mm, "spot x");
            Assert.AreEqual(want.z, spotT.position.z, Mm, "spot z");
            Assert.LessOrEqual(spotT.position.y, want.y + Mm, "spot y (tavana göre inebilir)");
            Assert.AreEqual(want.y, spotT.position.y, Mm, "spot y = drawerLocalPos (E3 8c: dünyada sabit, token yerel y 1,212)");
            Assert.Greater(Vector3.Dot(spotT.forward, Vector3.down), 0.5f, "spot aşağı, çekmeceye bakar");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(Theme.Vector("lights.drawerSpot.drawerLocalEuler")), spotT.localRotation), 0.01f,
                "spot yönü drawerLocalEuler (yerel " + spotT.localEulerAngles.ToString("F3") + ")");

            var lighting = One<PoseLighting>();
            var bindings = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).ToList();
            Assert.AreSame(light, bindings.Single(b => b.id == "drawerSpot").light, "PoseLighting drawerSpot");

            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            Assert.IsTrue(recipe.TryGet(SiginakPose.Door, out var k8));
            var s = k8.lights.Single(l => l.id == "drawerSpot");
            Assert.IsTrue(s.on && s.shadows, "K8: çekmece spotu yanık ve gölgeli");
            Assert.AreEqual(Theme.NumberOf("lights.drawerSpot.urpIntensity", 9f), s.intensity, 1e-4f, "lights.drawerSpot.urpIntensity");
            Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(k8), PoseLightRecipe.MaxShadowed, "K8 en çok 4 gölgeli");
            bool hasDocRead = Enum.TryParse("DocRead", out SiginakPose docRead);
            foreach (var e in recipe.Entries.Where(x => x.pose != SiginakPose.Door && !(hasDocRead && x.pose == docRead)))
            {
                Assert.IsTrue(e.lights.Any(l => l.id == "drawerSpot"), e.pose + ": tarifte drawerSpot (sönük) yok");
                Assert.IsFalse(e.lights.Single(l => l.id == "drawerSpot").on, e.pose + ": çekmece spotu sönük");
            }
        }

        /// <summary>
        /// BELGE levhasının eski dolgusu (<c>lights.belgeFill</c>) kapalı (25 Aralık 2026): levha yeni modelin parçası, onu çekmecenin kendi
        /// ışığı aydınlatır. Nesne ve tarifteki satır durur, hiçbir pozda yanmaz ve çekmece açılınca etkinleşmez.
        /// </summary>
        [Test]
        public void BelgeFill_IsOffEverywhere()
        {
            Open();
            var t = Drawer.transform.Find("BELGE levhası dolgusu");
            Assert.IsNotNull(t);
            Assert.IsFalse(t.gameObject.activeSelf);
            CollectionAssert.DoesNotContain(Drawer.OpenOnly.ToArray(), t.gameObject);
            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            foreach (var e in recipe.Entries) Assert.IsFalse(e.lights.Single(l => l.id == "belgeFill").on, e.pose + ": levha dolgusu sönük");
        }

        /// <summary>
        /// Ek 4 · E4 adım 6 düzeltmesi (SORU-3-B (iii), adım 6 denetiminin 7. bulgusu): köşe borusu kafes lambasından ışık almaz. URP Forward+'ta
        /// <c>Light.cullingMask</c> nesne başına uygulanmadığı için ışık katmanıyla: borunun renderer'ı yalnız <c>layout3d.cornerPipe.lightLayer</c>
        /// bitinde (Default ve K9 gölge katmanı 3 yok); borunun menzilindeki, Default'u aydınlatan her ışık o biti de taşır (ek verisi sahnede), kafes
        /// lambası (KnockLight) taşımaz.
        /// </summary>
        [Test]
        public void CornerPipe_NotLitByKnockLamp_SORU3B()
        {
            Open();
            uint bit = 1u << (int)Theme.NumberOf("layout3d.cornerPipe.lightLayer", -1f);
            Assert.AreEqual(32u, bit, "layout3d.cornerPipe.lightLayer = 5");
            var pipe = Room.Find("Shell/Corner pipe").GetComponent<Renderer>();
            Assert.AreEqual(bit, pipe.renderingLayerMask, "boru yalnız kendi ışık katmanında");
            var knock = Door.transform.Find("KnockLamp/KnockLight").GetComponent<Light>();
            var knockData = knock.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            Assert.IsNotNull(knockData, "kafes lambasının ek verisi");
            Assert.AreEqual(0u, (uint)knockData.renderingLayers & bit, "kafes lambası boruyu aydınlatmaz");
            Assert.AreNotEqual(0u, (uint)knockData.renderingLayers & 1u, "kafes lambası odanın geri kalanını aydınlatır");
            var b = pipe.bounds;
            int n = 0;
            foreach (var l in roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            {
                if (l == knock) continue;
                if (l.type != LightType.Directional && Mathf.Sqrt(b.SqrDistance(l.transform.position)) >= l.range) continue;
                var u = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                string what = Rev3SceneRefAudit.PathOf(l.transform);
                Assert.IsNotNull(u, what + ": ek veri sahnede (Play'de varsayılanla eklenirse boruyu aydınlatmaz)");
                if (((uint)u.renderingLayers & 1u) == 0) continue;
                Assert.AreNotEqual(0u, (uint)u.renderingLayers & bit, what + ": boruyu da aydınlatır");
                n++;
            }
            Assert.GreaterOrEqual(n, 10, "borunun menzilindeki oda ışıkları");
        }

        // ================================================================== 4 · kapı (Kararlar 8)

        /// <summary>Kanat koridora açılır: 0…95° (5°'de bir) kanadın köşeleri odaya (dünya −x) 5 mm'den fazla girmez ve çekmeceye değmez.</summary>
        [Test]
        public void Door_SwingsOut_NeverEntersRoom()
        {
            Open();
            var door = Door;
            Assert.IsTrue(door.SwingsOut, "DoorProp dış menteşesi yazılı ve layout3d.door.swingOut açık");
            Assert.AreNotEqual(0f, Theme.NumberOf("layout3d.door.swingOut", 1f), "token açık");
            var leaf = door.Leaf;
            var parent = leaf.parent;
            var corners = LeafLocalCorners(leaf);
            Assert.IsNotEmpty(corners);
            var drawer = DrawerBox();
            door.LeafPose(0f, out var restPos, out var restRot);
            Assert.Less(Vector3.Distance(leaf.localPosition, restPos), 1e-4f, "0°: dinlenme konumu");
            Assert.Less(Quaternion.Angle(leaf.localRotation, restRot), 0.01f, "0°: dinlenme dönüşü");
            float restMinX = corners.Min(c => parent.TransformPoint(restPos + restRot * c).x);
            for (int a = 0; a <= 95; a += 5)
            {
                door.LeafPose(a, out var p, out var r);
                var world = corners.Select(c => parent.TransformPoint(p + r * c)).ToList();
                float minX = world.Min(w => w.x);
                Assert.GreaterOrEqual(minX, restMinX - 0.005f, a + "°: kanat odaya girdi (" + (restMinX - minX).ToString("F3") + " m)");
                // Kanadın kendi eksenlerindeki kutusu (dönmüş kanadın dünya AABB'si 95°'de çekmeceye taşar ama kanat değmez): ayırıcı eksen
                Assert.IsFalse(ObbIntersectsAabb(corners, parent.localToWorldMatrix * Matrix4x4.TRS(p, r, Vector3.one), drawer), a + "°: kanat çekmeceye değiyor");
            }
            door.LeafPose(90f, out var open, out _);
            Assert.Greater(Vector3.Distance(open, restPos), 0.01f, "dışa açılışta kanadın pivotu dış menteşe etrafında döner");
        }

        /// <summary>
        /// Ek 4 · E4 S73 (kapi.md §1): kafes (vuruş) lambasının sahnedeki şiddeti 1,2 → 0,28 (planın 0,32'si hazard probunu L 49,4'te
        /// bıraktı; izinli tur aralığının alt ucu 0,28: L 47,3 ↔ hedef 43,8 ± 3, adim_6.md). Parlama ve ölümcül çarpanları ve kodun
        /// varsayılanı aynı (davranış: oranlar korunur).
        /// </summary>
        [Test]
        public void Door_KnockLampIntensity_E4S73()
        {
            Open();
            var so = new SerializedObject(Door);
            Assert.AreEqual(0.28f, so.FindProperty("lampIntensity").floatValue, 1e-4f, "E4 S73: kafes lambası 0,28");
            Assert.AreEqual(2.2f, so.FindProperty("flashBoost").floatValue, 1e-4f, "parlama çarpanı aynı");
            Assert.AreEqual(1.8f, so.FindProperty("fatalBoost").floatValue, 1e-4f, "ölümcül çarpanı aynı");
        }

        /// <summary>Sentetik: dış menteşe yazılmamışsa <c>LeafPose</c> eski içe açılıştır (konum aynı, rest × Euler(0, a, 0)); yazılınca 0° yine
        /// dinlenme ve menteşe çizgisindeki nokta yerinde kalır.</summary>
        [Test]
        public void Door_LeafPose_LegacyWhenNoOutHinge()
        {
            var root = new GameObject("Kapı (test)");
            spawned.Add(root);
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(root.transform, false);
            leaf.localPosition = new Vector3(-0.54f, -0.006f, 0.014f);
            leaf.localRotation = Quaternion.Euler(10f, 20f, 30f);
            var door = root.AddComponent<DoorProp>();
            var so = new SerializedObject(door);
            so.FindProperty("leaf").objectReferenceValue = leaf;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsFalse(door.SwingsOut, "menteşe yazılmamış");
            var rest = leaf.localRotation;
            door.LeafPose(30f, out var p, out var r);
            Assert.Less(Vector3.Distance(leaf.localPosition, p), 1e-6f, "eski yol: konum değişmez");
            Assert.Less(Quaternion.Angle(rest * Quaternion.Euler(0f, 30f, 0f), r), 1e-3f, "eski yol: rest × Euler(0, a, 0)");

            var hinge = new Vector3(-1f, 0f, -0.05f);
            door.ConfigureSwingOut(true, hinge, -1f);
            Assert.IsTrue(door.SwingsOut);
            door.LeafPose(0f, out var p0, out var r0);
            Assert.Less(Vector3.Distance(leaf.localPosition, p0), 1e-5f, "0°: dinlenme");
            Assert.Less(Quaternion.Angle(rest, r0), 1e-3f);
            // Menteşe çizgisindeki bir nokta (ebeveyn yerelinde) her açıda yerinde kalır
            var onHinge = Quaternion.Inverse(rest) * (hinge - leaf.localPosition);
            foreach (float a in new[] { 30f, 60f, 95f })
            {
                door.LeafPose(a, out var pa, out var ra);
                Assert.Less(Vector3.Distance(hinge, pa + ra * onHinge), 1e-4f, a + "°: menteşe çizgisi sabit");
            }
        }

        /// <summary>Ziyaretçi yuvaları kanadın süpürmesinin dışında (min x &gt; menteşe x + yarıçap); yakın koridor lambası kapı merkezine göre
        /// aynalı (dünya z &gt; 1,2: açık kanat ışığını kesmez).</summary>
        [Test]
        public void Corridor_VisitorsAndNearLamp_ClearOfLeaf()
        {
            Open();
            var door = Door;
            var leaf = door.Leaf;
            var hingeLocal = new SerializedObject(door).FindProperty("outHinge").vector3Value;
            var hinge = leaf.parent.TransformPoint(hingeLocal);
            float radius = LeafLocalCorners(leaf).Select(c => leaf.parent.InverseTransformPoint(leaf.TransformPoint(c)))
                .Max(c => new Vector2(c.x - hingeLocal.x, c.z - hingeLocal.z).magnitude);
            var silhouette = Reference<VisitorSilhouette>(door, "silhouette");
            var slots = new SerializedObject(silhouette).FindProperty("slots");
            Assert.Greater(slots.arraySize, 0, "ziyaretçi yuvaları");
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                Assert.IsNotNull(slot, "yuva " + i);
                Assert.Greater(slot.position.x, hinge.x + radius, "yuva " + i + " kanadın süpürmesinde (x " + slot.position.x.ToString("F3") + ")");
            }
            var near = Room.Find("Corridor/CorridorLamp near");
            Assert.IsNotNull(near, "Corridor/CorridorLamp near");
            Assert.Greater(near.position.z, 1.2f, "yakın koridor lambası kapının öbür yanında");
        }

        /// <summary>
        /// Ek 4 · E3 8d (K32, cevap Q10; S40'ın ilkesi): tasarımın K8'inde olmayan interkom kutusu (anteniyle) ve kanattaki buğu camı ('BUĞU CAMI'
        /// plakasıyla) sahnede yok; <c>DoorProp.intercomLed</c> boş (null-güvenli), gözetleme kapağı (<c>peepCover</c>) kanatta boş dönüşüm
        /// olarak kalır; sahnede İNTERKOM ya da BUĞU CAMI yazısı yok. Prefab varlıkları (IntercomBox, ColdGlass) değişmez.
        /// </summary>
        [Test]
        public void Door_IntercomAndBreathGlass_Removed()
        {
            Open();
            var door = Door;
            Assert.IsNull(Intercom, "interkom kutusu silindi");
            Assert.IsFalse(roots.SelectMany(r => r.GetComponentsInChildren<Rev3Model>(true)).Any(m => m.ModelName == "IntercomBox" || m.ModelName == "ColdGlass"),
                "sahnede IntercomBox ya da ColdGlass örneği yok");
            var ps = new SerializedObject(door);
            Assert.IsNull(ps.FindProperty("intercomLed").objectReferenceValue, "DoorProp.intercomLed boş");
            var peep = Reference<Transform>(door, "peepCover");
            Assert.IsTrue(peep.IsChildOf(door.Leaf), "gözetleme kapağı kanatta");
            Assert.IsNull(peep.GetComponent<Renderer>(), "gözetleme kapağı boş dönüşüm");
            // 3B plakalar (ışıklı TMP): kapının 2B kartındaki "İNTERKOM" gözlem bloğu (eski kapı akışı) bu silmenin kapsamı dışında
            foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<TextMeshPro>(true)))
            {
                var loc = t.GetComponent<DeskLocText>();
                foreach (var word in new[] { "BUĞU CAMI", "İNTERKOM" })
                    Assert.IsFalse(t.text == word || loc != null && loc.Source == word, Rev3SceneRefAudit.PathOf(t.transform) + ": '" + word + "' yazısı kaldı");
            }
            foreach (var path in new[] { "Assets/Corrigible/Desk/Prefabs/Rev3/door/IntercomBox.prefab", "Assets/Corrigible/Desk/Prefabs/Rev3/admission/ColdGlass.prefab" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(path), "prefab varlığı yerinde: " + path);
        }

        // ================================================================== 5 · renk kaydı

        /// <summary>KABUL mavisi (#2C4C8E) ile seçim mavisi (#1A4789) neredeyse aynı (ΔE00 ≈ 2,42): kayıt. Anlamı damgadaki sözcük ve biçim
        /// taşır (renk tek başına anlam taşımaz); token tasarımdan.</summary>
        [Test]
        public void AdmitBlue_vs_SelectionBlue_DeltaE00()
        {
            Assert.AreEqual(2.418, ColorDE00.DeltaE00("#2C4C8E", "#1A4789"), 0.01);
            Assert.AreEqual("2C4C8E", ColorUtility.ToHtmlStringRGB(Theme.ColorOf("admission.readCard.admitInk")));
            Assert.AreEqual(Hex("#2C4C8E"), Hex("#2c4c8e"));
        }
    }
}
