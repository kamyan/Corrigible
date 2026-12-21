using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using Corrigible.Game.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ayarlar dolabı ve menü sahnesi (Docs/AYARLAR-DOLABI-VE-MENU.md): sürgünün değer hesabı, prefab'ın parçaları, DeskGame'deki
    /// bağlantılar (K9 pozu, bağlayıcı, eski kartın kalkması), menü sahnesinin bağlantıları ve build sırası.
    /// </summary>
    public class SettingsCabinetTests
    {
        const string DeskScene = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string EntranceScene = "Assets/Corrigible/Desk/Scenes/Giris.unity";
        const string PrefabPath = "Assets/Corrigible/Desk/Prefabs/Siginak/SettingsCabinet.prefab";

        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        static SerializedProperty P(Object owner, string field) => new SerializedObject(owner).FindProperty(field);
        static Object Ref(Object owner, string field) => P(owner, field).objectReferenceValue;

        /// <summary>
        /// Ek 4 · E4 2b: K9 dolabında eski düzen (Rev3 modeli, eski iç parçalar) GameObject düzeyinde kapalıdır (eski Body ve Rev3 Cab*
        /// örnekleri adım 11'de silindi); Interior ise kapalı dolapta kapalıdır (açılınca SetActive). Nesne, Interior'a ya da köke dek atalarının
        /// hepsi açıksa sayılır.
        /// </summary>
        static bool Live(Transform t, GameObject interior)
        {
            for (; t != null; t = t.parent)
            {
                if (t.gameObject == interior) return true;
                if (!t.gameObject.activeSelf) return false;
            }
            return true;
        }

        static void InScene(string path, System.Action<Scene> check)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { check(scene); }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void Fader_QuantizesToFivePercentSteps()
        {
            Assert.AreEqual(0.55f, CabinetFader.Quantize(0.53f), 1e-5f);
            Assert.AreEqual(0.5f, CabinetFader.Quantize(0.52f), 1e-5f);
            Assert.AreEqual(0f, CabinetFader.Quantize(-0.2f), 1e-5f);
            Assert.AreEqual(1f, CabinetFader.Quantize(1.3f), 1e-5f);
            Assert.AreEqual(0f, CabinetFader.Quantize(0.024f), 1e-5f);
        }

        [Test]
        public void Fader_ValueFollowsTheHandleAlongTheSlot()
        {
            Assert.AreEqual(0f, CabinetFader.ValueAt(-0.08f, -0.08f, 0.08f), 1e-5f);
            Assert.AreEqual(1f, CabinetFader.ValueAt(0.08f, -0.08f, 0.08f), 1e-5f);
            Assert.AreEqual(0.5f, CabinetFader.ValueAt(0f, -0.08f, 0.08f), 1e-5f);
            Assert.AreEqual(1f, CabinetFader.ValueAt(0.3f, -0.08f, 0.08f), 1e-5f, "yarığın dışı kıstırılır");
        }

        [Test]
        public void Fader_DetentEveryTenPercent_HalfDetentAtFive()
        {
            Assert.AreEqual(false, CabinetFader.DetentBetween(0.50f, 0.55f), "%5: yarım çentik");
            Assert.AreEqual(true, CabinetFader.DetentBetween(0.55f, 0.60f), "%10: büyük çentik");
            Assert.IsNull(CabinetFader.DetentBetween(0.6f, 0.6f));
        }

        [Test]
        public void Briefing_FromTheEntrance_HasNoDossier()
        {
            Assert.IsFalse(BriefingBuilder.Build(false, null, false).NoDossier);
            Assert.IsTrue(BriefingBuilder.Build(false, null, false, false).NoDossier);
        }

        [Test]
        public void GameLaunch_IntentIsReadOnce()
        {
            GameLaunch.Pending = GameLaunch.Mode.Continue;
            Assert.AreEqual(GameLaunch.Mode.Continue, GameLaunch.Take());
            Assert.AreEqual(GameLaunch.Mode.None, GameLaunch.Take());
        }

        /// <summary>
        /// Öğretici Ö1 (21 Aralık 2026): menüden gelen YENİ HAREKÂT'ın rehber seçimi geçerlidir; doğrudan açılışta bilgisayar başına anahtar
        /// (1: rehbersiz) karar verir; niyet okununca seçim varsayılana (rehberli) döner. Denge asset'inde harekât rehbersizdir (0).
        /// </summary>
        [Test]
        public void GameLaunch_GuidedChoice_MenuWins_DirectOpenFollowsTheKey()
        {
            string key = GameLaunch.DirectUnguidedKey;
            bool had = PlayerPrefs.HasKey(key);
            int old = PlayerPrefs.GetInt(key);
            try
            {
                GameLaunch.Pending = GameLaunch.Mode.NewCampaign;
                PlayerPrefs.SetInt(key, 0);
                GameLaunch.Guided = false;
                Assert.IsFalse(GameLaunch.ResolveGuided(), "menü: rehbersiz");
                GameLaunch.Guided = true;
                PlayerPrefs.SetInt(key, 1);
                Assert.IsTrue(GameLaunch.ResolveGuided(), "menü: rehberli (doğrudan açılış anahtarı işlemez)");
                GameLaunch.Guided = false;
                GameLaunch.Take();
                Assert.IsTrue(GameLaunch.Guided, "okununca varsayılana döner");
                Assert.IsFalse(GameLaunch.ResolveGuided(), "doğrudan açılış, anahtar 1: rehbersiz");
                PlayerPrefs.SetInt(key, 0);
                Assert.IsTrue(GameLaunch.ResolveGuided(), "doğrudan açılış, anahtar 0: rehberli");
                var asset = AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/Corrigible/Settings/BalanceConfig.asset");
                Assert.AreEqual(0, asset.balance.guidedCampaign, "asset'te harekât rehbersiz; seçim çalışma kopyasına yazılır");
            }
            finally
            {
                GameLaunch.Pending = GameLaunch.Mode.None;
                GameLaunch.Guided = true;
                if (had) PlayerPrefs.SetInt(key, old); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void CabinetPrefab_HasTheControlsAndTheirParts()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var cabinet = prefab.GetComponent<SettingsCabinet>();
            foreach (var f in new[] { "closedTarget", "leafTarget", "leafHinge", "latch", "interior", "bulb", "bulbGlass", "bulbOn", "bulbOff", "cameraAnchor", "sound", "language", "resolution", "exit" })
                Assert.IsNotNull(Ref(cabinet, f), f);
            var channels = P(cabinet, "channels");
            Assert.AreEqual(4, channels.arraySize, "genel, müzik, ortam, efekt");
            for (int i = 0; i < 4; i++)
            {
                var fader = (CabinetFader)channels.GetArrayElementAtIndex(i).objectReferenceValue;
                foreach (var f in new[] { "target", "handle", "needle", "lamp", "lampOn", "lampOff" }) Assert.IsNotNull(Ref(fader, f), fader.name + "." + f);
                Assert.AreEqual(0, P(fader, "digits").arraySize, fader.name + ": Rev6 S7, kanal sayaçları kalktı");
                Assert.AreEqual("e4k9_MAT16_lamba_yesil", ((Material)Ref(fader, "lampOn")).name, fader.name + " lambası yeşil (Ek 4 · E4 2c: K9 GLB'nin malzemesi)");
                Assert.Greater(P(fader, "travelMax").floatValue, P(fader, "travelMin").floatValue, fader.name);
            }
            Assert.AreEqual(2, P(Ref(cabinet, "language"), "angles").arraySize, "Türkçe, English");
            // Her tıklanır parçanın üzerine gelme başlığı var (çeviri aracı toplar)
            foreach (var t in prefab.GetComponentsInChildren<DeskTarget>(true))
                Assert.IsNotEmpty(P(t, "title").stringValue, t.name);
            // Dil kademe anahtarının yazıları kendi dillerinde ve sabit (Ek 4 · E4 2b: eski düzen GameObject düzeyinde kapalı, sayılmaz)
            var interior = (GameObject)Ref(cabinet, "interior");
            var labels = prefab.GetComponentsInChildren<TMPro.TMP_Text>(true).Where(l => Live(l.transform, interior)).ToArray();
            foreach (var fixedText in new[] { "TÜRKÇE", "ENGLISH", "DİL · LANGUAGE" })
            {
                var t = labels.Single(l => l.text == fixedText);
                Assert.IsNull(t.GetComponent<DeskLocText>(), fixedText + " çevrilmez");
            }
            Assert.IsNotNull(labels.Single(l => l.text == "MÜZİK").GetComponent<DeskLocText>());
            // Rev6 S7: SES döner düğme (KAPALI solda, AÇIK sağda; switch bağlamıyla çevrilir) ve yanında yeşil lamba; sayaç yok
            var sound = (CabinetToggle)Ref(cabinet, "sound");
            Assert.IsTrue(P(sound, "rotary").boolValue);
            Assert.AreEqual("KAPALI", ((TMPro.TMP_Text)Ref(sound, "offLabel")).text);
            Assert.AreEqual("AÇIK", ((TMPro.TMP_Text)Ref(sound, "onLabel")).text);
            Assert.AreEqual(PartAxis.Z, ((PartDriver)Ref(sound, "handlePart")).Axis, "döner düğme");
            Assert.IsNotNull(Ref(sound, "lampPart"));
            Assert.IsFalse(prefab.GetComponentsInChildren<Rev3Model>(true).Any(m => m.ModelName == "CabCounter"), "kanal sayaçları kalktı");
            // Ek 4 · E4 adım 11 (temizlik): kapalı ve bağsız eski Body ile Rev3 Cab* örnekleri oda prefab'ından silindi (Cab*.prefab dosyaları kalır)
            Assert.IsNull(prefab.transform.Find("Body"), "eski Body silindi");
            var cab = prefab.GetComponentsInChildren<Rev3Model>(true).Where(m => (m.ModelName ?? "").StartsWith("Cab")).Select(m => m.ModelName).ToList();
            Assert.IsEmpty(cab, "Rev3 Cab* örnekleri silindi: " + string.Join(", ", cab));
            Assert.AreEqual(-118, P(cabinet, "leafOpenDeg").floatValue, "S3: kapak 118°");
        }

        [Test]
        public void DeskGameScene_CabinetIsWired()
        {
            InScene(DeskScene, scene =>
            {
                var cabinet = All<SettingsCabinet>(scene).Single();
                Assert.IsInstanceOf<HoverTag>(Ref(cabinet, "hoverTag"), "sahnenin etiketi dolaba bağlı");
                Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(cabinet), "dolap prefab'ın örneği");
                var rig = All<SiginakCameraRig>(scene).Single();
                Assert.IsTrue(rig.TryGetPose(SiginakPose.Cabinet, out var slot), "K9 pozu");
                Assert.AreSame(cabinet.CameraAnchor, slot.anchor);
                Assert.AreSame(cabinet, Ref(All<DeskPresenter>(scene).Single(), "settingsCabinet"));
                var bridge = All<SiginakCabinet>(scene).Single();
                foreach (var f in new[] { "cabinet", "rig", "settings", "game", "surface", "telex", "briefing", "opening", "view" })
                    Assert.IsNotNull(Ref(bridge, f), f);
                Assert.AreSame(bridge, Ref(All<LiberationDeskView>(scene).Single(), "siginakCabinet"));
                Assert.IsNotNull(Ref(cabinet, "exit"), "odada MENÜYE DÖN kolu var");
                // Model entegrasyonu 2: odadaki dolap kullanıcının kutu modeli; iç düzen (mesh sınırları) kapalı hedef kutusunun içinde,
                // yanlardan en az 1,5 cm payla; kutu modelinde çarpıştırıcı yok, yalnız LOD0 görünür (açık kapakta LOD1+ kapalı kutuyu gösterirdi)
                var box = (BoxCollider)((DeskTarget)Ref(cabinet, "closedTarget")).GetComponent<Collider>();
                var interior = (GameObject)Ref(cabinet, "interior");
                foreach (var mf in interior.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null && Live(f.transform, interior)))
                {
                    var b = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var l = box.transform.InverseTransformPoint(mf.transform.TransformPoint(c)) - box.center;
                        Assert.LessOrEqual(Mathf.Abs(l.x), box.size.x / 2 - 0.015f, mf.name + " iç düzen kutunun yan duvarına değiyor");
                        Assert.LessOrEqual(Mathf.Abs(l.y), box.size.y / 2 - 0.015f, mf.name + " iç düzen kutunun tavanına/tabanına değiyor");
                        Assert.LessOrEqual(Mathf.Abs(l.z), box.size.z / 2, mf.name + " iç düzen kutunun dışında");
                    }
                }
                var boxModel = cabinet.GetComponentsInChildren<LODGroup>(true).SingleOrDefault();
                if (boxModel != null)
                {
                    Assert.IsEmpty(boxModel.GetComponentsInChildren<Collider>(true), "kutu modeli çarpıştırıcı taşımaz");
                    Assert.IsFalse(boxModel.enabled, "kutu LODGroup kapalı");
                    foreach (var r in boxModel.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.EndsWith("_LOD0")))
                        Assert.IsFalse(r.gameObject.activeInHierarchy, r.name + " kapalı");
                }
                Assert.IsFalse(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name == "SettingsCard"),
                    "eski ayarlar kartı kalktı");
                // Ekranda AYARLAR düğmesi yok: kenar satırında çip yok, sağ üstteki plaka yalnız ATLA
                var hud = All<HoverTag>(scene).Single().transform;
                Assert.IsFalse(hud.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text.Trim() == "AYARLAR"), "ekranda AYARLAR yazısı");
                var plaque = All<SettingsPlaque>(scene).Single();
                Assert.IsFalse(((GameObject)Ref(plaque, "plaque")).activeSelf, "plaka açılışta gizli (yalnız dizide ATLA)");
            });
        }

        [Test]
        public void EntranceScene_IsWired_AndOpensFirst()
        {
            var scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            Assert.AreEqual(EntranceScene, scenes[0], "menü sahnesi build'de ilk");
            CollectionAssert.Contains(scenes, DeskScene);
            CollectionAssert.Contains(scenes, "Assets/Corrigible/Scenes/Baskin.unity");
            Assert.AreEqual(GameLaunch.EntranceScene, System.IO.Path.GetFileNameWithoutExtension(EntranceScene));
            Assert.AreEqual(GameLaunch.DeskScene, System.IO.Path.GetFileNameWithoutExtension(DeskScene));
            InScene(EntranceScene, scene =>
            {
                var ctrl = All<EntranceController>(scene).Single();
                foreach (var f in new[] { "cam", "instruments", "cabinet", "settings", "clock", "mainSwitch", "fade", "plateContinue", "plateNew", "plateSettings", "plateExit" })
                    Assert.IsNotNull(Ref(ctrl, f), f);
                foreach (var f in new[] { "overview", "clockPose", "switchPose", "cabinetPose" })
                {
                    Assert.IsNotNull(P(ctrl, f).FindPropertyRelative("anchor").objectReferenceValue, f + " çapası");
                    Assert.Greater(P(ctrl, f).FindPropertyRelative("fieldOfView").floatValue, 0, f + " FOV");
                }
                Assert.AreEqual(2, P(ctrl, "rightLamp").arraySize, "sağ lamba: spot + dolgu");
                Assert.AreEqual(2, P(ctrl, "leftLamp").arraySize, "sol lamba: spot + dolgu");
                // Ek 4 E1 adım 7: başlık lekesi ve uzak dolgu ayrı gruplar (M3'te ayrı anlarda söner)
                Assert.AreEqual(1, P(ctrl, "titleLights").arraySize, "başlık lekesi");
                Assert.AreEqual(1, P(ctrl, "fillLights").arraySize, "uzak dolgu");
                Assert.IsNotNull(Ref(ctrl, "ghostTitle"), "hayalet başlık");
                var cabinet = (SettingsCabinet)Ref(ctrl, "cabinet");
                Assert.IsInstanceOf<HoverTag>(Ref(cabinet, "hoverTag"));
                Assert.IsNull(Ref(cabinet, "exit"), "menüde MENÜYE DÖN yok");
                Assert.IsFalse(cabinet.transform.Find("Interior/Exit lever").gameObject.activeSelf);
                // Ek 4 · E1: dolap kökü Menu wall'un orijininde; sesler dolabın görünen merkezinden (kapalı hedefin kutusu) panlanır
                var soundAt = (Transform)Ref(ctrl, "cabinetSoundAt");
                Assert.IsNotNull(soundAt, "dolap seslerinin çapası");
                Assert.IsTrue(soundAt.IsChildOf(cabinet.transform));
                var closedBox = (BoxCollider)cabinet.GetComponent<Collider>();
                Assert.Less(Vector3.Distance(closedBox.transform.TransformPoint(closedBox.center), soundAt.position), 0.01f, "ses çapası dolabın ortasında");
                var clock = (TimeClock)Ref(ctrl, "clock");
                foreach (var f in new[] { "clockTarget", "cardTarget", "card", "cardSummary", "cardTilt", "voidTag", "voidText", "stackTarget", "blank", "clip", "slotAbove", "slotIn", "plunger",
                    "guideChoice", "guidedTarget", "unguidedTarget", "guidedText", "unguidedText" })
                    Assert.IsNotNull(Ref(clock, f), f);
                Assert.AreEqual(8, P(clock, "stampRows").arraySize, "Ek 4 · K10: kartın sekiz damga satırı");
                Assert.AreEqual(3, P(clock, "windows").arraySize, "Ek 4 · K9: saatin üç penceresi");
                Assert.IsEmpty(All<DoorProp>(scene), "Rev6: menüde kapı yok");
                var sw = (ShiftSwitch)Ref(ctrl, "mainSwitch");
                foreach (var f in new[] { "coverHinge", "lever", "target" }) Assert.IsNotNull(Ref(sw, f), "ÇIKIŞ " + f);
                Assert.AreEqual(68.75f, P(sw, "coverOpenDeg").floatValue, .1f, "kilit dili 1,2 rad");
                Assert.IsFalse(P(sw, "shiftClose").boolValue);
                // Ek 4 · E1 3d: ÇIKIŞ gövdesi GLB (cikis_govde örneği etkin); gösterge lambaları onun Node-3/5/7'si (yeşil, kırmızı, sarı)
                var lamps = P(Ref(ctrl, "instruments"), "exitLamps");
                Assert.AreEqual(3, lamps.arraySize, "ÇIKIŞ'ın üç gösterge lambası");
                var govde = ((Renderer)lamps.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
                Assert.AreEqual("cikis_govde", govde.name);
                Assert.IsTrue(govde.gameObject.activeInHierarchy, "cikis_govde örneği etkin");
                Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Menu/cikis_govde.prefab", AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(govde.gameObject)));
                for (int i = 0; i < 3; i++)
                {
                    var lamp = (Renderer)lamps.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(lamp, "exitLamps " + i);
                    Assert.AreSame(govde, lamp.transform.parent);
                    Assert.AreEqual("Node-" + (3 + 2 * i), lamp.name);
                    Assert.IsTrue(lamp.enabled && lamp.gameObject.activeInHierarchy, lamp.name + " görünür");
                    Assert.IsTrue(lamp.sharedMaterial.IsKeywordEnabled("_EMISSION"), lamp.name + " ışıyor (K43)");
                }
                // 8d tur 15: kapalı dolabın üç gösterge lambası da aynı MaterialPropertyBlock yolundan yanar (malzeme yolu HDR ışımayı
                // doğrusala çevirmiyor; EntranceInstruments sınıf notu). Malzemeleri ÇIKIŞ'ınkilerle aynı sırada (yeşil, kırmızı, sarı)
                var cabinetLamps = P(Ref(ctrl, "instruments"), "cabinetLamps");
                Assert.AreEqual(3, cabinetLamps.arraySize, "kapalı dolabın üç gösterge lambası");
                for (int i = 0; i < 3; i++)
                {
                    var lamp = (Renderer)cabinetLamps.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(lamp, "cabinetLamps " + i);
                    Assert.AreEqual("Node-" + (3 + 2 * i), lamp.name);
                    Assert.AreEqual("ayarlar_dolabi", lamp.transform.parent.name);
                    Assert.AreEqual("Dolap · kapalı", lamp.transform.parent.parent.parent.name, "kapalı model");
                    var exit = (Renderer)lamps.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.AreSame(exit.sharedMaterial, lamp.sharedMaterial, lamp.name + ": ÇIKIŞ'la aynı malzeme (K43)");
                }
                var director = All<AudioDirector>(scene).Single();
                Assert.IsNotNull(Ref(director, "bank"));
                Assert.IsNull(Ref(director, "game"), "menüde oyun yok: drone ve uğultu");
                Assert.AreEqual(1, All<UnityEngine.EventSystems.EventSystem>(scene).Length);
                Assert.AreEqual(1, All<Camera>(scene).Length);
                foreach (var t in All<DeskTarget>(scene))
                {
                    Assert.IsNotEmpty(P(t, "title").stringValue, t.name);
                    if (t.GetComponentInParent<SettingsCabinet>() == null) Assert.IsNotNull(Ref(t, "hoverTag"), t.name + " etiketi");
                }
            });
        }
    }
}
