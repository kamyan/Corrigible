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
    /// Rev6 Aşama 3 · k8-mekan (3.14, 3.15): kaydedilmiş DeskGame'de kapının mekânı. Belge çekmecesi DocDrawer6 modeli (468 × 195 mm
    /// çerçeve, 52 mm taşma, BELGE emaye levhası, kafesli lamba ve şalter kutusu; tabla, lamba ve kol tokendan), pervaz ile kaydırılmış
    /// tezgâh arasında kesişmesiz; çekmece spotu (R10) Spot 52°, gölgeli, tarifte yalnız Door'da yanık; kapı kanadı koridora açılır (Kararlar
    /// 8) ve 0–95° boyunca odaya girmez, çekmeceye değmez; ziyaretçi yuvaları ve yakın koridor lambası kanattan uzakta; KABUL mavisi ile
    /// seçim mavisinin ΔE00'ı kayıtlı. Ek 4 · E3 8 (K31, K32, cevap Q10): çekmece kökü <c>admission.docDrawer.rootPos</c>'ta, lambası buzlu
    /// kubbe + kare tabla, şalteri koyu ahşap kutu + siyah mandal (oda mesh'leri, <c>admission.docDrawer.model</c>); interkom ve buğu camı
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

        /// <summary>DocDrawer6: kök ve tabla adları yerinde, gövde prefab örneği; çerçeve 468 × 195 mm, duvardan ≈52 mm taşar; 2.000–3.200
        /// üçgen; çarpıştırıcı yalnız Ön kapak ve Şalter'de (gövde tıkı yutmaz).</summary>
        [Test]
        public void DocDrawer6_Model_Dimensions()
        {
            Open();
            var drawer = Drawer;
            Assert.AreEqual("Belge çekmecesi", drawer.name);
            Assert.AreEqual("SiginakRoom", drawer.transform.parent.name);
            var tabla = drawer.transform.Find("Tabla");
            Assert.IsNotNull(tabla, "Belge çekmecesi/Tabla");
            Assert.AreSame(tabla, drawer.Drawer.transform, "PassDrawer.drawer = Tabla");
            var body = drawer.transform.Find("DocDrawer6");
            Assert.IsNotNull(body, "DocDrawer6 gövdesi");
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(body.gameObject), "gövde prefab örneği");
            Assert.AreEqual(Rev6RoomModels.DrawerPrefab, AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(body.gameObject)));
            var mesh = body.Find("Gövde").GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh, "Gövde mesh'i");
            var b = mesh.bounds;
            Assert.AreEqual(-0.234f, b.min.x, 2 * Mm, "çerçeve 468 mm (sol)");
            Assert.AreEqual(0.234f, b.max.x, 2 * Mm, "çerçeve 468 mm (sağ)");
            Assert.AreEqual(-0.0975f, b.min.y, 2 * Mm, "çerçeve 195 mm (alt)");
            Assert.AreEqual(0.0975f, b.max.y, 2 * Mm, "çerçeve 195 mm (üst)");
            Assert.That(b.min.z, Is.InRange(-0.056f, -0.050f), "çerçeve duvardan ≈52 mm taşar (vida başları dahil)");
            int tris = Rev6RoomModels.DrawerTriangles();
            Assert.That(tris, Is.InRange(2000, 3200), "DocDrawer6 üçgen sayısı (hedef ≈2.600)");
            var colliders = drawer.GetComponentsInChildren<Collider>(true).Select(c => c.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "Ön kapak", "Şalter" }, colliders, "çarpıştırıcı yalnız tıklanan iki hedefte");
            Assert.IsNotNull(drawer.DrawerTarget);
            Assert.AreEqual("Ön kapak", drawer.DrawerTarget.name);
            Assert.AreEqual("Şalter", drawer.SwitchTarget.name);
            foreach (string gone in new[] { "Çerçeve üst", "Çerçeve alt", "Ağız", "Lamba yuvası", "Taban", "Arka dudak", "Şalter kutusu", "Kol çubuğu", "Topuz" })
                Assert.IsFalse(drawer.GetComponentsInChildren<Transform>(true).Any(t => t.name == gone && !t.IsChildOf(body)), "eski primitif kaldı: " + gone);
        }

        /// <summary>BELGE emaye levhası: ışıklı 3B TMP (URP Lit), DeskLocText kaynağı "BELGE", tablodaki EN "DOCUMENT".</summary>
        [Test]
        public void DocDrawer6_PlateText_BELGE()
        {
            Open();
            var plate = Drawer.transform.Find("DocDrawer6/Levha yazısı");
            Assert.IsNotNull(plate, "DocDrawer6/Levha yazısı");
            var t = plate.GetComponent<TextMeshPro>();
            Assert.IsNotNull(t, "3B TMP");
            var loc = plate.GetComponent<DeskLocText>();
            Assert.IsNotNull(loc, "DeskLocText");
            Assert.AreEqual("BELGE", loc.Source);
            Assert.AreEqual("BELGE", t.text);
            Assert.IsNotNull(t.fontSharedMaterial);
            StringAssert.Contains("URP Lit", t.fontSharedMaterial.name, "ışıklı TMP malzemesi");
            var english = Corrigible.Core.Loc.ParseTable(File.ReadAllText(StringsPath))[Corrigible.Core.Loc.English];
            Assert.IsTrue(english.TryGetValue("BELGE", out var en), "strings.txt: BELGE");
            Assert.AreEqual("DOCUMENT", en);
        }

        /// <summary>
        /// Parçalar tokendan: tabla 0 → −trayOutM (200 mm), kol leverRestDeg → leverPulledDeg (+40 → −40) pivotta, lamba Swap 3 malzeme ve
        /// renkleri <c>admission.docDrawer.lamp.off/amber/green</c>; lambanın nokta ışığı gölgesiz ve kapalı kaydedilmiş; iki belge çapası
        /// tablanın altında, yeni tabanın üstünde.
        /// </summary>
        [Test]
        public void DocDrawer6_Parts_FromTokens()
        {
            Open();
            var d = Drawer;
            var tray = d.Drawer;
            Assert.AreEqual(PartKind.Slide, tray.Kind);
            Assert.AreEqual(PartAxis.Z, tray.Axis);
            Assert.AreEqual(0f, tray.RangeFrom, 1e-5f);
            Assert.AreEqual(0f, tray.Rest, 1e-5f, "dinlenmede kapalı");
            Assert.AreEqual(-Theme.NumberOf("admission.docDrawer.trayOutM", 0.2f), tray.RangeTo, 1e-4f, "admission.docDrawer.trayOutM");
            // Ek 4 · E4 S74: aralık yereldir; kök × 0,93 olunca yerel 0,215 dünyada 200 mm'yi korur
            Assert.AreEqual(0.2f, -tray.RangeTo * Theme.NumberOf("admission.docDrawer.scale", 1f), 2e-4f, "tabla dünyada 200 mm (yerel trayOutM × kök ölçeği)");
            var lever = d.Lever;
            Assert.AreEqual(PartKind.Rotate, lever.Kind);
            Assert.AreEqual(PartAxis.X, lever.Axis);
            Assert.AreEqual(Theme.NumberOf("admission.docDrawer.leverRestDeg", 40f), lever.Rest, 1e-4f);
            Assert.AreEqual(Theme.NumberOf("admission.docDrawer.leverRestDeg", 40f), lever.RangeFrom, 1e-4f);
            Assert.AreEqual(Theme.NumberOf("admission.docDrawer.leverPulledDeg", -40f), lever.RangeTo, 1e-4f);
            Assert.AreEqual(40f, lever.Rest, 1e-4f, "kol +40° bekler");
            Assert.AreEqual(-40f, lever.RangeTo, 1e-4f, "kol −40° çekilir");
            Assert.Less(Vector3.Distance(Rev6RoomModels.LeverPivot, lever.PivotLocal), 1e-4f, "kolun pivotu");
            Assert.IsNotNull(lever.transform.Find("Kol gövdesi"), "kolun mesh'i");

            var lamp = d.LampPart;
            Assert.AreEqual(PartKind.Swap, lamp.Kind);
            Assert.AreEqual(3, lamp.SwapCount, "sönük, amber, yeşil");
            var swaps = new SerializedObject(lamp).FindProperty("swapMaterials");
            var keys = new[] { "admission.docDrawer.lamp.off", "admission.docDrawer.lamp.amber", "admission.docDrawer.lamp.green" };
            var hexes = new[] { "3A2A12", "FFB060", "7FE08F" };
            for (int i = 0; i < 3; i++)
            {
                var m = swaps.GetArrayElementAtIndex(i).objectReferenceValue as Material;
                Assert.IsNotNull(m, "lamba malzemesi " + i);
                var want = Theme.ColorOf(keys[i]);
                var got = m.GetColor("_BaseColor");
                Assert.AreEqual(want.r, got.r, 0.01f, keys[i]);
                Assert.AreEqual(want.g, got.g, 0.01f, keys[i]);
                Assert.AreEqual(want.b, got.b, 0.01f, keys[i]);
                Assert.AreEqual(hexes[i], ColorUtility.ToHtmlStringRGB(want), keys[i]);
            }
            var light = d.LampLight;
            Assert.IsNotNull(light, "PassDrawer.lampLight");
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows, "nokta ışığı gölgesiz (küp gölge 6 dilim)");
            Assert.IsFalse(light.enabled, "kapalı kaydedilir (lamba durumu açar)");
            Assert.IsTrue(light.transform.IsChildOf(lamp.transform), "ışık lambanın camında");
            Assert.Greater(Theme.NumberOf("admission.docDrawer.lampLight", 0f), 0f, "admission.docDrawer.lampLight (Ek 4 · E3 8f turlarında kalibre)");
            Assert.Greater(Theme.NumberOf("admission.docDrawer.lampRangeM", 0f), 0f, "admission.docDrawer.lampRangeM");

            foreach (var (name, want) in new[] { ("Olay tutanağı kapıda", new Vector3(0.012f, -0.036f, 0.152f)), ("Sunucu ödülü kapıda", new Vector3(-0.012f, -0.040f, 0.144f)) })
            {
                var a = tray.transform.Find(name);
                Assert.IsNotNull(a, "Tabla/" + name);
                Assert.Less(Vector3.Distance(want, a.localPosition), Mm, name + ": " + a.localPosition.ToString("F4"));
                Assert.Greater(a.localPosition.y, Rev6RoomModels.TrayFloorTop, name + ": tabanın üstünde");
            }
        }

        // ================================================================== 2 · yer

        /// <summary>
        /// y bandında (0,8–1,3 m) çekmece (lamba ve şalter dahil) ne kapının pervazıyla ne kaydırılmış tezgâhla kesişir; pervaza bitişik
        /// (aradaki ≤ 50 mm); tezgâh K8A ile aynı z'de.
        /// </summary>
        [Test]
        public void DocDrawer6_BetweenDoorAndCounter()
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
            Assert.Greater(drawer.min.x, WallX - 0.25f, "çekmece duvardan en çok 250 mm taşar (+40°'deki kol ve topuz dahil)");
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
        /// Ek 4 · E4 6g düzeltmesi (adım 6 denetiminin 1. bulgusu): BELGE emaye levhasının emisyonu sıfır (karanlık pozlarda, K8A/K8R, parlamaz);
        /// levhayı K8'de (Door) görünmez, gölgesiz, çerezli bir spot (<c>lights.belgeFill</c>) aydınlatır: 'Belge çekmecesi' altında, sahnede
        /// kapalı, yeri ve yönü çekmece yerelinde tokendan, konisi ve çerezi <see cref="Rev6Ek4RoomMeshes"/>'ten; PoseLighting bağı ve tarifte
        /// yalnız Door'da yanık (şiddet <c>urpIntensity</c>).
        /// </summary>
        [Test]
        public void BelgeFill_6gFix_PlateLitOnlyAtDoor()
        {
            Open();
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Oda/Materials/e4_belge_emaye.mat");
            Assert.IsNotNull(mat, "e4_belge_emaye");
            var em = mat.IsKeywordEnabled("_EMISSION") ? mat.GetColor("_EmissionColor") : Color.black;
            Assert.LessOrEqual(Mathf.Max(em.r, Mathf.Max(em.g, em.b)), 0.3f, "levha emisyonu ≤ 0,3 (karanlık pozlarda parlamasın)");

            var root = Drawer.transform;
            var t = root.Find("BELGE levhası dolgusu");
            Assert.IsNotNull(t, "Belge çekmecesi/BELGE levhası dolgusu");
            var light = t.GetComponent<Light>();
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Spot, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows, "gölgesiz");
            Assert.IsFalse(light.enabled, "kapalı kaydedilir (PoseLighting açar)");
            Assert.IsFalse(t.gameObject.activeSelf, "kayıt 28: çekmece kapalıyken dolgu nesnesi kapalı");
            CollectionAssert.Contains(Drawer.OpenOnly.ToArray(), t.gameObject, "PassDrawer.openOnly dolguyu açar");
            Assert.AreEqual(Rev6Ek4RoomMeshes.BelgeFillSpotAngle(), light.spotAngle, 0.01f, "koni levhayı çevreler");
            Assert.AreEqual(Rev6Ek4RoomMeshes.BelgeFillInnerSpotAngle(), light.innerSpotAngle, 0.01f, "iç koni");
            Assert.AreEqual(Theme.NumberOf("lights.belgeFill.rangeM", -1f), light.range, 1e-3f, "lights.belgeFill.rangeM");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Theme.ColorOf("lights.belgeFill.color")), ColorUtility.ToHtmlStringRGB(light.color), "lights.belgeFill.color");
            Assert.IsNotNull(light.cookie, "çerez");
            Assert.AreSame(Rev6Ek4RoomMeshes.LoadBelgeCookie(), light.cookie, "lights.belgeFill.cookie");
            Assert.Less(Vector3.Distance(Theme.Vector("lights.belgeFill.drawerLocalPos"), t.localPosition), Mm, "yer drawerLocalPos");
            Assert.Less(Quaternion.Angle(Rev6Ek4RoomMeshes.BelgeFillLocalRotation(), t.localRotation), 0.01f, "levhaya bakar");

            var lighting = One<PoseLighting>();
            var bindings = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).ToList();
            Assert.AreSame(light, bindings.Single(b => b.id == Theme.Text("lights.belgeFill.recipeId")).light, "PoseLighting belgeFill");

            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            Assert.IsTrue(recipe.TryGet(SiginakPose.Door, out var k8));
            var s = k8.lights.Single(l => l.id == "belgeFill");
            Assert.IsTrue(s.on && !s.shadows, "K8: levha dolgusu yanık, gölgesiz");
            Assert.AreEqual(Theme.NumberOf("lights.belgeFill.urpIntensity", 9f), s.intensity, 1e-4f, "lights.belgeFill.urpIntensity");
            foreach (var e in recipe.Entries.Where(x => x.pose != SiginakPose.Door))
                Assert.IsFalse(e.lights.Single(l => l.id == "belgeFill").on, e.pose + ": levha dolgusu sönük");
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

        /// <summary>
        /// Ek 4 · E3 8c, 8d (K31, K32): çekmece kökü <c>admission.docDrawer.rootPos</c>'ta (ölçek 1, yaw 90); lamba (Lamba ve DocDrawer6'nın
        /// 'Lamba gövdesi') yerel y <c>model.lamp.localY</c>'de, mesh'leri oda mesh'i (kubbe Swap camında; kare tabla + bilezik, malzemeleri
        /// <c>model.lamp.materials</c>: dökme m6r_castIron + tel m6r_wire), tablanın alt kenarı çerçevenin üstünde; şalterin kutusu
        /// <c>e3_cekmece_salter_kutu</c> (koyu ahşap oda kopyası e3_kol_ahsap + dökme göbek m6r_castIron; <c>model.lever.materials</c>), kolun
        /// mesh'i kısa siyah mandal (bakalit m6r_bakelite), kolun pivotu kutunun ön yüzünde; şalterin çarpıştırıcısı yeni modele küçüldü ve
        /// tokendan (<c>model.lever.collider</c>: 0,064 × 0,088 × 0,065 m): mandalın ±40° uçlarını ve kutunun ön yüzünün üst kısmını sarar;
        /// DocDrawer6.prefab'ın kendi mesh'leri değişmedi. Ek 4 · E4 S74, S75: kök × <c>admission.docDrawer.scale</c> (0,93); kutu mesh'i
        /// <c>Şalter/Kutu</c>'da (örnekteki 'Şalter kutusu' kaldırıldı), çarpıştırıcı (0,072 × 0,133 × 0,090 m) bütün kutuyu ve mandalın
        /// süpürmesini sarar.
        /// </summary>
        [Test]
        public void DocDrawer6_E3Step8_DomeLampAndWoodenSwitch()
        {
            Open();
            var d = Drawer;
            var root = d.transform;
            Assert.Less(Vector3.Distance(Theme.Vector("admission.docDrawer.rootPos"), root.position), Mm, "kök: " + root.position.ToString("F4"));
            Assert.AreEqual(0f, Mathf.DeltaAngle(root.eulerAngles.y, 90f), 0.01f, "yaw 90");
            // Ek 4 · E4 S74: kök × 0,93 (gövde mesh'i yerelde 468 × 195, dünyada ≈ 435 × 181)
            Assert.AreEqual(0.93f, Theme.NumberOf("admission.docDrawer.scale", -1f), 1e-5f, "admission.docDrawer.scale (E4 S74)");
            Assert.Less(Vector3.Distance(Vector3.one * Theme.NumberOf("admission.docDrawer.scale", -1f), root.localScale), 1e-5f,
                "ölçek admission.docDrawer.scale (gövde 468 × 195 yerel · dünya 435 × 181): " + root.localScale.ToString("F4"));
            float y = Theme.NumberOf("admission.docDrawer.model.lamp.localY", -1f);
            var glass = d.LampPart.transform;
            var housing = root.Find("DocDrawer6/Lamba gövdesi");
            Assert.IsNotNull(housing, "DocDrawer6/Lamba gövdesi");
            Assert.AreEqual(y, glass.localPosition.y, 1e-5f, "Lamba y");
            Assert.AreEqual(y, housing.localPosition.y, 1e-5f, "Lamba gövdesi y");
            Assert.AreEqual(Rev6RoomModels.LampAt.x, housing.localPosition.x, 1e-5f);
            Assert.AreEqual(Theme.NumberOf("admission.docDrawer.model.lamp.glassZ", 0f), glass.localPosition.z - housing.localPosition.z, 1e-5f, "glassZ");
            Mesh M(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(Rev6Ek4RoomMeshes.MeshDir + "/" + name + ".asset");
            Assert.AreSame(M(Rev6Ek4RoomMeshes.DrawerLampDomeMesh), glass.GetComponent<MeshFilter>().sharedMesh, "Lamba: buzlu kubbe");
            Assert.AreEqual(1, glass.GetComponent<MeshFilter>().sharedMesh.subMeshCount, "Swap camı tek yuva");
            Assert.AreSame(M(Rev6Ek4RoomMeshes.DrawerLampBaseMesh), housing.GetComponent<MeshFilter>().sharedMesh, "Lamba gövdesi: kare tabla");
            CollectionAssert.AreEqual(new[] { Theme.Text("admission.docDrawer.model.lamp.materials.base"), Theme.Text("admission.docDrawer.model.lamp.materials.collar") },
                housing.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "-").ToArray(), "tabla ve bilezik malzemeleri");
            var b = Theme.Vector("admission.docDrawer.model.lamp.base");
            Assert.Greater(y - b.y / 2, Rev6RoomModels.FrameH / 2, "tablanın alt kenarı çerçevenin üstünde");
            // Ek 4 · E4 S75: kutu tıklanan parçanın (Şalter) çocuğu; DocDrawer6 örneğindeki 'Şalter kutusu' kaldırılmış GameObject geçersiz kılmasıyla silindi
            Assert.IsNull(root.Find("DocDrawer6/Şalter kutusu"), "DocDrawer6/Şalter kutusu örnekte kaldırıldı (E4 S75)");
            var sw = root.Find("Şalter/Kutu");
            Assert.IsNotNull(sw, "Şalter/Kutu");
            Assert.Less(sw.localPosition.magnitude, 1e-6f, "kutu şalter yerelinin başında (eski PI çocuğuyla aynı yer)");
            Assert.Less(Quaternion.Angle(Quaternion.identity, sw.localRotation), 0.01f);
            Assert.Less(Vector3.Distance(Vector3.one, sw.localScale), 1e-6f);
            Assert.AreSame(M(Rev6Ek4RoomMeshes.DrawerSwitchBoxMesh), sw.GetComponent<MeshFilter>().sharedMesh, "şalter kutusu: ahşap");
            CollectionAssert.AreEqual(new[] { Theme.Text("admission.docDrawer.model.lever.materials.box"), Theme.Text("admission.docDrawer.model.lever.materials.hub") },
                sw.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "-").ToArray(), "kutu ve göbek malzemeleri");
            var box = Theme.Vector("admission.docDrawer.model.lever.box");
            Assert.AreEqual(-box.z, Rev6RoomModels.LeverPivot.z, 1e-4f, "kolun pivotu kutunun ön yüzünde");
            Assert.Less(Rev6RoomModels.SwitchAt.x - box.x / 2, Rev6RoomModels.RightEdge, "kutu şalterin eski sağ kenarının içinde");
            Assert.Greater(Rev6RoomModels.SwitchAt.x - box.x / 2, Rev6RoomModels.FrameW / 2, "kutu çerçeveye değmez");
            var latch = d.Lever.transform.Find("Kol gövdesi");
            Assert.AreSame(M(Rev6Ek4RoomMeshes.DrawerLatchMesh), latch.GetComponent<MeshFilter>().sharedMesh, "kol: siyah mandal");
            CollectionAssert.AreEqual(new[] { Theme.Text("admission.docDrawer.model.lever.materials.latch") },
                latch.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "-").ToArray(), "mandal bakalit");
            // çarpıştırıcı tokendan (E3 8d: kısa mandalla 1.4'teki kutu modelinden 14,7 cm büyük kalıyordu; SiginakRoomTests pay ≤ 5 cm): mandalın
            // ±40° süpürdüğü alanı ve (E4 S75) bütün kutuyu sarar (etkileşim aynı: şaltere tık)
            var hit = d.SwitchTarget.GetComponent<BoxCollider>();
            Assert.Less(Vector3.Distance(Theme.Vector("admission.docDrawer.model.lever.collider.center"), hit.center), 1e-5f, "şalterin çarpıştırıcısı (merkez)");
            Assert.Less(Vector3.Distance(Theme.Vector("admission.docDrawer.model.lever.collider.size"), hit.size), 1e-5f, "şalterin çarpıştırıcısı (ölçü)");
            var hb = new Bounds(hit.center, hit.size);
            float len = Theme.NumberOf("admission.docDrawer.model.lever.latch.length", 0f) + Theme.NumberOf("admission.docDrawer.model.lever.latch.knobDia", 0f) / 2f;
            foreach (float deg in new[] { 40f, -40f })
            {
                var tip = Rev6RoomModels.LeverPivot + Quaternion.Euler(deg, 0, 0) * new Vector3(0, 0, -len);
                Assert.IsTrue(hb.Contains(tip), "mandalın ucu (" + deg + "°) çarpıştırıcının içinde: " + tip.ToString("F4"));
            }
            Assert.IsTrue(hb.Contains(new Vector3(0, box.y / 2f - 0.01f, -box.z)), "kutunun ön yüzünün üst kısmı çarpıştırıcıda");
            // E4 S75 (cevap "bütün kutuyu kaplar"): alt kısmı da; kutu mesh'inin bütün köşeleri çarpıştırıcının içinde
            Assert.IsTrue(hb.Contains(new Vector3(0, -box.y / 2f + 0.01f, -box.z)), "kutunun ön yüzünün alt kısmı çarpıştırıcıda (E4 S75)");
            var kb = sw.GetComponent<MeshFilter>().sharedMesh.bounds;
            foreach (var c in Corners(kb))
                Assert.IsTrue(hb.Contains(hit.transform.InverseTransformPoint(sw.TransformPoint(c))), "kutu mesh'inin köşesi çarpıştırıcıda: " + c.ToString("F4"));
            // prefab varlığı Rev6 mesh'lerinde kaldı
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Rev6RoomModels.DrawerPrefab);
            Assert.AreEqual("DocDrawer6LampHousing_SM", src.transform.Find("Lamba gövdesi").GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual("DocDrawer6SwitchBox_SM", src.transform.Find("Şalter kutusu").GetComponent<MeshFilter>().sharedMesh.name);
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
