using System.Collections.Generic;
using System.Linq;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 Aşama 2 (komuta odası temeli): model parçalarına bağlanan sunum bileşenleri (sayaç tamburu, tebeşir çetelesi,
    /// teleks kâğıdının dört yuvası, telsiz defterinin sayfası) ve poz ışığı tarifi (pozda en çok 4 gölgeli ışık, tarifteki her
    /// ışık sahnede bağlı).
    /// </summary>
    public class Rev3RoomTests
    {
        const string ScenePath = DeskSpriteManifest.Root + "/Scenes/DeskGame.unity";
        const string RecipePath = DeskSpriteManifest.Root + "/Data/Rev3/PoseLightRecipe.asset";
        const string EntrancePath = DeskSpriteManifest.Root + "/Scenes/Giris.unity";

        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        static void Wire(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void CounterWheel_TurnsTheModelDrum36DegreesPerDigit()
        {
            var go = Make("Wheel");
            go.AddComponent<MeshRenderer>();   // CounterWheel bir Renderer ister (tamburun kendi ağı)
            var drum = go.AddComponent<PartDriver>();
            drum.Configure("Wheel", PartKind.Rotate, PartAxis.X, -3600, 3600, 0, Vector3.zero);
            var wheel = go.AddComponent<CounterWheel>();
            wheel.ConfigureDrum(drum);
            for (int d = 0; d < 10; d++)
            {
                wheel.Set(d);
                Assert.AreEqual(36f * d, drum.Value, 0.01f, "rakam " + d);
                Assert.AreEqual(d, wheel.Digit);
            }
        }

        [Test]
        public void ChalkTally_EachMarkShowsAGroupOfFiveAndTheLastOneStaysFull()
        {
            Assert.AreEqual(0, ChalkTally.CellFor(0, 0, 16));
            Assert.AreEqual(3, ChalkTally.CellFor(3, 0, 16));
            Assert.AreEqual(5, ChalkTally.CellFor(7, 0, 16));
            Assert.AreEqual(2, ChalkTally.CellFor(7, 1, 16));
            Assert.AreEqual(0, ChalkTally.CellFor(7, 2, 16));
            Assert.AreEqual(5, ChalkTally.CellFor(80, 15, 16), "80 vardiya: son yer dolu");
            Assert.AreEqual(5, ChalkTally.CellFor(95, 15, 16), "80'den sonra son yer dolu kalır");
        }

        static TMP_Text Tmp(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(0.22f, 0.03f);
            t.fontSize = 0.2f;
            return t;
        }

        [Test]
        public void Teleprinter_WritesTheFourPaperSlots()
        {
            var go = Make("Teleprinter");
            var printer = go.AddComponent<Teleprinter>();
            var code = Tmp(go, "Code"); var status = Tmp(go, "Status"); var message = Tmp(go, "Message"); var prev = Tmp(go, "Prev");
            Wire(printer, "frontCode", code); Wire(printer, "frontStatus", status);
            Wire(printer, "frontMessage", message); Wire(printer, "frontPrev", prev);
            var lines = new List<TelexLine>
            {
                new TelexLine { code = "001/00", status = "HAT AÇIK", message = "Analog hat açık." },
                new TelexLine { code = "001/01", status = "KAYIT VAR", message = "Üstüne yazılır." },
            };
            printer.Show(lines, false);
            StringAssert.Contains("001/01", code.text);
            StringAssert.Contains("KAYIT VAR", status.text);
            Assert.AreEqual("Üstüne yazılır.", message.text);
            StringAssert.Contains("001/00  HAT AÇIK", prev.text, "önceki satır kodu ve durumuyla");
            printer.Show(new List<TelexLine>(), false);
            Assert.AreEqual("", status.text);
            Assert.AreEqual("", prev.text);
        }

        [Test]
        public void RadioLogBook_PageListsEntriesWithAHangingIndent()
        {
            var go = Make("Radio log");
            var book = go.AddComponent<RadioLogBook>();
            var page = Tmp(go, "Page");
            Wire(book, "page", page);
            book.Show(new List<(string, string)> { ("014/01", "Alfa hazır"), ("014/02", "Alfa döndü · B. Avrupa 01 alındı") });
            var rows = page.text.Split('\n');
            Assert.AreEqual(2, rows.Length);
            StringAssert.Contains("014/01", rows[0]);
            StringAssert.Contains("<indent=", rows[1]);
            StringAssert.Contains("Alfa döndü", rows[1]);
            book.Show(null);
            Assert.AreEqual("", page.text);
        }

        [Test]
        public void PoseLightRecipe_AtMostFourShadowedLightsPerPose()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath);
            Assert.IsNotNull(recipe, RecipePath);
            foreach (SiginakPose pose in System.Enum.GetValues(typeof(SiginakPose)))
            {
                Assert.IsTrue(recipe.TryGet(pose, out var e), "tarifte poz yok: " + pose);
                Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(e), PoseLightRecipe.MaxShadowed, pose.ToString());
                Assert.AreEqual(e.lights.Length, e.lights.Select(l => l.id).Distinct().Count(), "aynı ışık iki kez: " + pose);
            }
            // Ek 4 · E2 adım 1a (K26): planlama panosu sol duvarda, K1 kadrajının dışında; pano lambası K1'de kapalı. Gölgeli ışık sayısı
            // token lightsRecipe.K1'in "· N gölgeli" sonundan (bugün 2: ampul, masa lambası), kural yine en çok 4
            recipe.TryGet(SiginakPose.Desk, out var k1);
            var k1Text = SiginakTheme.Active != null ? SiginakTheme.Active.Text("lightsRecipe.K1") : null;
            Assert.IsNotNull(k1Text, "token lightsRecipe.K1");
            var k1Count = System.Text.RegularExpressions.Regex.Match(k1Text, @"(\d+)\s+gölgeli\s*$");
            Assert.IsTrue(k1Count.Success, "lightsRecipe.K1 '· N gölgeli' ile biter: " + k1Text);
            Assert.AreEqual(int.Parse(k1Count.Groups[1].Value), PoseLightRecipe.ShadowedCount(k1), "K1 gölgeli ışık sayısı tarifte ve tokenda aynı: " + k1Text);
            Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(k1), PoseLightRecipe.MaxShadowed, "K1 en çok 4 gölgeli");
            Assert.IsFalse(k1.lights.Single(l => l.id == "boardLamp").on, "K1'de pano lambası kapalı (pano kadraj dışında, K26)");
            // Ek 4 · E2 2c (K26): KURTARILAN BÖLGELER'in çerezli spotu bütün pozların tarifinde, yalnız K1'de açık, gölgesiz (sayıyı değiştirmez)
            foreach (var e in recipe.Entries)
            {
                var freed = e.lights.Single(l => l.id == "freedBoardLamp");
                Assert.AreEqual(e.pose == SiginakPose.Desk, freed.on, "freedBoardLamp yalnız K1'de: " + e.pose);
                Assert.IsFalse(freed.shadows, "freedBoardLamp gölgesiz: " + e.pose);
            }
            recipe.TryGet(SiginakPose.Shelf, out var k4);
            Assert.AreEqual(1, PoseLightRecipe.ShadowedCount(k4), "K4: yalnız pano lambası");
            Assert.IsTrue(k4.lights.Single(l => l.id == "boardLamp").shadows);
            // Ek 4 · E3 7e (§14 K49; tarif sözleşmesi turlardan önce güncellendi): K6 (ShiftClose) artık K6a'nın (Shift) kopyası değil, kendi
            // turlarıyla (hedef/K6.png; adim_7.md). Kalan sözleşme: 2 gölgeli (ampul spotu + masa lambası), pano lambası kapalı (pano E2'de sol
            // duvarda, K6 kadrajında değil), ortam dolgusu açık, kabul ve çekmece spotları sönük.
            recipe.TryGet(SiginakPose.ShiftClose, out var k6);
            Assert.AreEqual(2, PoseLightRecipe.ShadowedCount(k6), "K6: ampul ve masa lambası");
            CollectionAssert.AreEquivalent(new[] { "bulbSpot", "deskLamp" }, k6.lights.Where(l => l.shadows).Select(l => l.id).ToArray());
            Assert.IsTrue(k6.lights.Where(l => l.id == "boardLamp").All(l => !l.on || l.intensity == 0), "K6: pano lambası kapalı (7e)");
            Assert.IsTrue(k6.lights.Single(l => l.id == "envFill").on, "K6: ortam dolgusu açık");
            Assert.IsFalse(k6.lights.Single(l => l.id == "counterSpot").on, "K6: tezgâh lambası sönük");
            Assert.IsFalse(k6.lights.Single(l => l.id == "drawerSpot").on, "K6: çekmece spotu sönük");
            // Ek 4 · E4 adım 10 R12a (plan §11): telsiz kadranı K6'da sönük (maskeli L* 45,17 → 44,29)
            Assert.IsFalse(k6.lights.Single(l => l.id == "radioDial").on, "K6: telsiz kadranı sönük (E4 adım 10)");
            // Revizyon 3 · Aşama 6 (PLAN §1.5, §2.2 #11): K8G ve eski K8R (poz 9, 10) 3 gölgeli = ampul spotu + masa lambası + tezgâh lambası
            // (counterSpot); K8 aday varken de tezgâh lambası yanar (koridor ışığı yalnız kanat açılınca gelir, DoorProp sürer; kartlı oyunda kabulde kapı açılmaz)
            foreach (var pose in new[] { SiginakPose.BreathGlass, SiginakPose.AdmissionRead })
            {
                recipe.TryGet(pose, out var e);
                Assert.AreEqual(3, PoseLightRecipe.ShadowedCount(e), pose + ": ampul, masa lambası, tezgâh lambası");
                CollectionAssert.AreEquivalent(new[] { "bulbSpot", "deskLamp", "counterSpot" }, e.lights.Where(l => l.on && l.shadows).Select(l => l.id).ToArray(), pose.ToString());
            }
            // Ek 4 · E3 10h (§0.5, §14 K49; turlardan önce güncellendi): K8A (poz 8) kendi turlarıyla (hedef/K8A.png; adim_10.md): tezgâh lambası
            // yanık ve gölgeli, en çok 4 gölgeli; KABUL levhasının görünmez dolgusu (signFill) gölgesiz ve yalnız K8A'da yanık
            recipe.TryGet(SiginakPose.Admission, out var k8a);
            Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(k8a), 4, "K8A en çok 4 gölgeli");
            Assert.IsTrue(k8a.lights.Single(l => l.id == "counterSpot").on && k8a.lights.Single(l => l.id == "counterSpot").shadows, "K8A: tezgâh lambası gölgeli");
            // turların sonucu (adim_10.md): masa lambasını kapatma turu K8A'da görünür etki yapmadığı için geri alındı. Ek 4 · E4 6d (kapi.md
            // §2.1; sözleşme turdan önce): masa lambası yanık (3,26) ama gölgesiz (kapalı K1↔K8A geçişinde masayı kararta kararta söndürürdü)
            // → 2 gölgeli
            CollectionAssert.AreEquivalent(new[] { "bulbSpot", "counterSpot" }, k8a.lights.Where(l => l.on && l.shadows).Select(l => l.id).ToArray(), "K8A gölgelileri");
            Assert.IsTrue(k8a.lights.Single(l => l.id == "deskLamp").on, "K8A: masa lambası yanık (gölgesiz)");
            Assert.IsTrue(k8a.lights.Single(l => l.id == "signFill").on, "K8A: KABUL levhası dolgusu yanık");
            // Ek 4 · E4 6e (S78) ve 6h: keçenin sol ucunun görünmez dolgusu (feltFill) yalnız K8A'da, K8D'nin yönlü sıcak dolgusu (drawerFill)
            // yalnız DocRead'de (K8D/K8R); ikisi de gölgesiz ve bütün pozların tarifinde (öbür pozlarda sönük). E4 6g düzeltmesi: BELGE levhasının
            // çerezli dolgusu (belgeFill) yalnız Door'da (K8-amber/K8-yeşil; levhanın emisyonu sıfır, karanlık pozlarda parlamaz). Ek 4 · E4 adım 10
            // (§0.5; sözleşme turlardan önce): K1'in kapsamlı dolguları wallWash (yalnız arka duvar, Light Layer 2) ve rackFill (yalnız sayaç
            // rafının gövdesi, Light Layer 1) yalnız Desk'te (poz 0); katmanlar Rev6Ek4RoomLayoutTests.K1_ScopedFills_LayersAndPoses'ta.
            // Ek 4 · E4C C5b W2 (cevap 3 (b)): duvar yaması wallPatch (çerezli, yalnız arka duvar, Light Layer 6) da yalnız Desk'te, gölgesiz
            foreach (var (id, only) in new[] { ("signFill", SiginakPose.Admission), ("feltFill", SiginakPose.Admission), ("drawerFill", SiginakPose.DocRead), ("belgeFill", SiginakPose.Door),
                         ("wallWash", SiginakPose.Desk), ("rackFill", SiginakPose.Desk), ("wallPatch", SiginakPose.Desk) })
                foreach (var e in recipe.Entries)
                {
                    var fill = e.lights.Where(l => l.id == id).ToList();
                    Assert.AreEqual(1, fill.Count, id + " bütün pozların tarifinde (öbür pozlarda sönsün): " + e.pose);
                    Assert.IsFalse(fill[0].shadows, id + " gölgesiz: " + e.pose);
                    if (e.pose != only) Assert.IsFalse(fill[0].on, id + " yalnız " + only + "'da: " + e.pose);
                    else Assert.IsTrue(fill[0].on && fill[0].intensity > 0, id + " " + only + "'da yanık");
                }
            // Rev6 Aşama 3 (3.15 R10): K8'de çekmece spotu (drawerSpot) da gölgeli: ampul, masa, tezgâh lambası, çekmece spotu = en çok 4
            // (kanat açıkken, eski kapı yolu: tezgâh lambası söner, koridor lambası gelir: yine 4). drawerSpot öteki pozlarda sönük.
            recipe.TryGet(SiginakPose.Door, out var k8);
            Assert.LessOrEqual(PoseLightRecipe.ShadowedCount(k8), 4, "K8 en çok 4 gölgeli (token lightsRecipe.K8; çekmece spotu R10)");
        }

        [Test]
        public void DeskGameScene_PoseLightingBindsEveryRecipeLight()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var room = scene.GetRootGameObjects().Single(g => g.name == "SiginakRoom").transform;
                var lighting = room.GetComponentsInChildren<PoseLighting>(true).Single();
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<PoseLightRecipe>(RecipePath), lighting.Recipe);
                var so = new SerializedObject(lighting);
                Assert.IsNotNull(so.FindProperty("rig").objectReferenceValue, "rig");
                Assert.IsNotNull(so.FindProperty("bulb").objectReferenceValue, "ampul kırpışması");
                var bound = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).ToList();
                Assert.IsTrue(bound.All(b => b.light != null), "boş bağlama");
                Assert.AreEqual(bound.Count, bound.Select(b => b.light).Distinct().Count(), "bir ışık iki kimlikte");
                var ids = lighting.Recipe.Entries.SelectMany(e => e.lights).Select(l => l.id).Distinct();
                foreach (var id in ids) Assert.IsTrue(bound.Any(b => b.id == id), "tarifteki ışık bağlı değil: " + id);
                // Kaydedilen hâl K1: gölgeli ışıklar en çok 4
                int shadowed = room.GetComponentsInChildren<Light>(true).Count(l => l.enabled && l.gameObject.activeInHierarchy && l.shadows != LightShadows.None);
                Assert.LessOrEqual(shadowed, PoseLightRecipe.MaxShadowed, "sahnede açık gölgeli ışık");
                var boardLamp = bound.Single(b => b.id == "boardLamp").light;
                Assert.AreEqual(LightType.Spot, boardLamp.type);
                Assert.AreEqual(116, boardLamp.spotAngle, 0.01f, "token board.lamp 58° (three.js yarım açısı) → Unity koni 116°");
                var env = bound.Single(b => b.id == "envFill").light;
                Assert.AreEqual(LightShadows.None, env.shadows, "ortam dolgusu gölgesiz");
                Assert.AreEqual(env, new SerializedObject(lighting).FindProperty("cameraFill").objectReferenceValue, "ortam dolgusu kamerayı izler");
                // R19: EVRAK hedef ışığı poz tarifinde yok (şiddetini tarif ezmesin; PLAN §1.7), kapalı ve gölgesiz kaydedilir
                var tray = room.GetComponentsInChildren<EvrakTray>(true).Single();
                var target = (Light)new SerializedObject(tray).FindProperty("targetLight").objectReferenceValue;
                Assert.IsNotNull(target, "EvrakTray.targetLight");
                Assert.IsFalse(bound.Any(b => b.light == target), "EVRAK hedef ışığı PoseLighting'e bağlı olmamalı");
                Assert.IsFalse(target.enabled, "EVRAK hedef ışığı kapalı kaydedilir");
                Assert.AreEqual(LightShadows.None, target.shadows, "EVRAK hedef ışığı gölgesiz");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // Revizyon 3 · Aşama 10 (PLAN §2.2 F3): tarif testi yalnız asset'i, yukarıdaki sayım yalnız edit modda açık ışıkları görür. Oyunda
        // sonradan yanan bir ışık (kapı açılınca koridor lambası) Point + gölge ise 6 atlas dilimi yer; kural kapalı ışıkları da kapsar.
        [TestCase(ScenePath)]
        [TestCase(EntrancePath)]
        public void Scene_EveryShadowedLightIsASpot_EvenWhenDisabled(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var lights = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)).ToList();
                Assert.IsNotEmpty(lights, path);
                var wrong = lights.Where(l => l.shadows != LightShadows.None && l.type != LightType.Spot)
                    .Select(l => Rev3SceneRefAudit.PathOf(l.transform) + " (" + l.type + ")").ToList();
                Assert.IsEmpty(wrong, "gölgeyi yalnız spot taşır (küp gölge 6 dilim)");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // Aşama 10 (F1, D7 = a): URP "Custom" kademesinde m_CustomResolution'ı değil Light.shadowResolution'ı okur; −1 kalınca 65535 px ister
        // ve atlas yarıya inerek küçülür (tezgâh lambası 32 px'e düşüyordu).
        [TestCase("bulbSpot")]
        [TestCase("deskLamp")]
        [TestCase("boardLamp")]
        public void DeskGameScene_MainShadowLightsAskFor2048(string id)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var lighting = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PoseLighting>(true)).Single();
                var light = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).Single(b => b.id == id).light;
                Assert.AreEqual(2048, (int)light.shadowResolution, id);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
