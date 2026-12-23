using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Audio;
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
    /// KOS aşama 6: kaydedilmiş <c>DeskGame</c>'de tek seferlik sahne script'inin kurduğu bağlar. İFŞA kutusu (altı hücre ve kapakları,
    /// tepe lambası ve ışığı, sayı penceresi, çarpıştırıcı ↔ DeskTarget; Ek 4 · E2 2e'den beri YZ ALARMI'nın yanında), son şalter (R19 kipi, <c>lastSwitch</c> açıları, gerekçe plakası, mühür bandı, DeskLocText'ler), KLS pozu,
    /// dosyasız emir kâğıdı, köprünün ve yüzeyin bağları, son raporunun yeni yuvaları ve <c>Cue.ExposureStep</c>'in klibi. Sahne açıkken
    /// (kullanıcının sahnesi) atlanır; sahne kaydedilmeden kapatılır.
    /// </summary>
    public sealed class Rev3KosStage6SceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string SoundBankPath = "Assets/Corrigible/Settings/SoundBank.asset";

        Scene scene, previous;
        bool userScene, opened;

        [OneTimeSetUp]
        public void Prepare()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            userScene = existing.IsValid() && existing.isLoaded;
            previous = SceneManager.GetActiveScene();
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        void RequireScene()
        {
            if (userScene) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            if (opened) return;
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            opened = true;
        }

        T One<T>() where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();
        static Object Ref(Object o, string field) => new SerializedObject(o).FindProperty(field).objectReferenceValue;

        [Test]
        public void ExposurePanel_Wired_SixCells_AndTarget()
        {
            RequireScene();
            var panel = One<ExposurePanel>();
            Assert.AreEqual("Exposure panel", panel.name);
            Assert.AreSame(panel, Ref(One<SiginakDesk>(), "exposure"), "SiginakDesk.exposure");
            Assert.AreEqual(6, panel.CellCount, "altı hücre");
            var so = new SerializedObject(panel);
            for (int i = 0; i < 6; i++) Assert.IsNotNull(so.FindProperty("cells").GetArrayElementAtIndex(i).objectReferenceValue, "hücre " + i);
            foreach (var n in new[] { "cellEmpty", "cellEmptyHigh", "cellLow", "cellHigh", "lampOn", "lampOff", "beacon", "target" })
                Assert.IsNotNull(so.FindProperty(n).objectReferenceValue, n);
            var alarm = One<AlarmPanel>();
            // Ek 4 · E3 3b (Ek4-S41): İFŞA kendi ışımalı merceğini alır (e3_ifsa_mercek); YZ ALARMI'nın ortak malzemesi (alarmStepRed) değişmez
            Assert.AreEqual("alarmStepRed", Ref(alarm, "cellHigh").name, "YZ ALARMI'nın malzemesi değişmez");
            Assert.AreEqual("e3_ifsa_mercek", so.FindProperty("cellHigh").objectReferenceValue.name, "İFŞA'nın yanık merceği kendi malzemesi");
            Assert.AreNotSame(Ref(alarm, "cellHigh"), so.FindProperty("cellHigh").objectReferenceValue, "İFŞA YZ ALARMI'nın merceğini paylaşmaz");
            // Q14: alarm bölgesi ve eşik hücresi boşken kesik kırmızı kenarla ayırt edilir (kırmızı kenarlı boş mercek yerine; iki kırmızı
            // işaret üst üste çizilmez): altı kenar bağlı, bayrak açık
            Assert.AreSame(so.FindProperty("cellEmpty").objectReferenceValue, so.FindProperty("cellEmptyHigh").objectReferenceValue,
                "boş mercek tek malzeme (e3_ifsa_mercek_bos); ayrımı kesik kenar yapar");
            Assert.AreEqual(6, panel.AlarmRimCount, "altı kesik kenar");
            Assert.IsTrue(so.FindProperty("alarmRimsEnabled").boolValue, "kesik kenarlar açık (Q14)");
            var labels = panel.GetComponentsInChildren<TMP_Text>(true);
            // Ek 4 · E2 2e (K32): KONUM lambası kutunun tepesindeki kubbe; ışığı kubbenin çocuğu; "KONUM" levhası kapalı (tasarımda yok)
            var beacon = (Renderer)so.FindProperty("beacon").objectReferenceValue;
            Assert.AreEqual("Kubbe", beacon.name, "beacon tepe lambasının kubbesi");
            Assert.AreEqual("Tepe lambası", beacon.transform.parent.name);
            var glow = (Light)so.FindProperty("glow").objectReferenceValue;
            Assert.IsNotNull(glow, "glow");
            Assert.AreSame(beacon.transform, glow.transform.parent, "ışık kubbenin çocuğu");
            Assert.IsFalse(glow.enabled, "ışık uyarıda yanar, sahnede kapalı");
            var beaconLabel = labels.FirstOrDefault(t => t.name == "TXT_BeaconLabel");
            Assert.IsTrue(beaconLabel == null || !beaconLabel.gameObject.activeInHierarchy, "KONUM levhası kapalı");
            // K30: hücre başına mercek ve kapak; K29: sayı penceresi
            var caps = so.FindProperty("caps");
            Assert.AreEqual(6, caps.arraySize, "altı kapak");
            for (int i = 0; i < 6; i++)
            {
                var cap = (Renderer)caps.GetArrayElementAtIndex(i).objectReferenceValue;
                var lens = (Renderer)so.FindProperty("cells").GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsNotNull(cap, "kapak " + i);
                Assert.AreNotSame(lens, cap, "mercek ve kapak ayrı renderer");
                Assert.AreSame(lens.transform.parent.parent.parent, cap.transform.parent, "kapak ve mercek aynı hücrede " + i);
            }
            var count = (TMP_Text)so.FindProperty("count").objectReferenceValue;
            Assert.IsNotNull(count, "sayı penceresi");
            Assert.IsNull(count.GetComponent<DeskLocText>(), "veri yazısı DeskLocText taşımaz");
            var note = labels.FirstOrDefault(t => t.name == "TXT_Note");
            if (note != null)
            {
                Assert.IsNull(note.GetComponent<DeskLocText>(), "kapalı not çevrilmez");
                Assert.IsTrue(string.IsNullOrEmpty(note.text), "kapalı notta Balance'ın kopyası eşik sayıları yok: " + note.text);
            }
            Assert.IsNotNull(panel.GetComponent<Collider>().GetComponent<DeskTarget>(), "çarpıştırıcı ↔ DeskTarget");
            Assert.AreEqual("İFŞA", panel.Target.Title);
            var title = panel.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "TXT_Title");
            Assert.AreEqual("İFŞA", title.GetComponent<DeskLocText>().Source);
            // Ek 4 · E2 2d/2e: yan yana (tasarım K1): kutular x'te ayrık, İFŞA sağda, görünen merkezlerin y farkı ≤ 5 mm; kökler token
            var tokens = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(Corrigible.Desk.EditorTools.SiginakThemeSetup.TokensPath));
            Vector3 V3(string path) { var a = tokens.SelectToken(path); return new Vector3((float)a[0], (float)a[1], (float)a[2]); }
            Assert.Less(Vector3.Distance(V3("layout3d.alarmBoard.pos"), alarm.transform.position), 0.001f, "alarm kökü layout3d.alarmBoard.pos");
            Assert.Less(Vector3.Distance(V3("layout3d.exposureBoard.pos"), panel.transform.position), 0.001f, "İFŞA kökü layout3d.exposureBoard.pos");
            var alarmB = alarm.transform.Find("AlarmBoard/Body").GetComponent<Renderer>().bounds;
            var rimB = panel.transform.Find("ExposureBoard/Frame/Rim").GetComponentInChildren<Renderer>().bounds;
            Assert.Greater(rimB.min.x, alarmB.max.x, "İFŞA alarmın sağında, x'te ayrık");
            Assert.AreEqual(alarmB.center.y, rimB.center.y, 0.005f, "aynı satırda: merkez y farkı ≤ 5 mm");
        }

        [Test]
        public void LastSwitch_Wired_R19_TokensPlateBand_AndPose()
        {
            RequireScene();
            var bridge = One<SiginakLastSwitch>();
            var sw = (ShiftSwitch)Ref(bridge, "lastSwitch");
            Assert.IsNotNull(sw);
            Assert.AreEqual("Last switch", sw.name);
            Assert.IsTrue(sw.ShiftCloseMode, "R19 kipi");
            Assert.AreEqual("lastSwitch", sw.StateTokens);
            Assert.IsNull(sw.Plate, "masa şalterinin plakası yok; gerekçe plakası ayrı");
            var plate = (LastSwitchPlate)Ref(bridge, "plate");
            Assert.AreSame(sw.gameObject, plate.gameObject);
            Assert.AreEqual("TXT_PlateEN", plate.Line2.name, "ikinci satır gerekçe plakası");
            Assert.IsNull(plate.Line2.GetComponent<DeskLocText>(), "dinamik satır DeskLocText taşımaz");
            var name = sw.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "TXT_PlateTR");
            Assert.AreSame(name, plate.Line1, "birinci satır (şalterin adı) köprüden yazılır");
            Assert.IsNull(name.GetComponent<DeskLocText>(), "şalterin adı DeskLocText'le çevrilmez (kendi anahtarı \"son şalter\"; oyunun adı CORRIGIBLE ayrı)");
            Assert.AreEqual("SON ŞALTERİ ÇEK", sw.Target.Title, "üzerine gelme başlığı kendi anahtarıyla");
            // Ek 4 · E4 4c: Ek 3 modelinde HAZIR yazısı yok; lambanın yanındaki dokuya basılı HAT etiketi TMP + DeskLocText ("HAT" → "LINE")
            Assert.AreEqual("HAT", sw.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "TXT_Lamp").GetComponent<DeskLocText>().Source);
            // Ek 4 · E4 4b: bandın, mührün ve lamba camının sahibi LastSwitchLook; ShiftSwitch.lockBand ve readyLamp boş (iki bileşen aynı nesneye yazmaz)
            Assert.IsNull((GameObject)Ref(sw, "lockBand"), "ShiftSwitch.lockBand boş: bandın sahibi LastSwitchLook");
            Assert.IsNull((Renderer)Ref(sw, "readyLamp"), "ShiftSwitch.readyLamp boş: lamba camının sahibi LastSwitchLook");
            var look = (LastSwitchLook)Ref(bridge, "look");
            Assert.IsNotNull(look, "SiginakLastSwitch.look");
            Assert.IsTrue(look.transform.IsChildOf(sw.transform), "görünüş son şalterin modelinde");
            Assert.IsNotEmpty(look.BandParts, "mühür bandı");
            Assert.IsTrue(look.BandParts.All(b => b != null && b.transform.IsChildOf(sw.transform)), "bant son şalterde");
            Assert.IsNotNull(look.LampGlass, "lamba camı");
            Assert.IsNotNull(sw.GetComponent<Collider>().GetComponent<DeskTarget>());
            Assert.AreSame(sw.Target, plate.Target);
            Assert.AreNotSame(sw, Ref(One<SiginakDesk>(), "shiftSwitch"), "vardiya şalterinden ayrı nesne");

            foreach (var f in new[] { "game", "surface", "rig", "order", "telex", "shiftClose", "shelterEvent", "admission", "briefing" })
                Assert.IsNotNull(Ref(bridge, f), "SiginakLastSwitch." + f);
            Assert.AreSame(bridge, Ref(One<LiberationDeskView>(), "lastSwitch"), "LiberationDeskView.lastSwitch");
            var order = (BriefingView)Ref(bridge, "order");
            Assert.AreEqual("Withdrawal order", order.name);
            Assert.IsFalse(order.gameObject.activeSelf, "emir kâğıdı kapalı başlar");
            Assert.AreNotSame(order, Ref(One<SiginakBriefing>(), "view"), "açılış belgesinden ayrı");

            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.LastSwitch, out var slot), "KLS pozu");
            Assert.AreEqual("KLS", slot.anchor.name);
            // Ek 4 · E4 5a: tasarımın KLS kamerası (cameras.KLS.fovV 45,754; 1.4 değeri 44 _was_1_5'te)
            Assert.AreEqual(SiginakTheme.Active.NumberOf("cameras.KLS.fovV", float.NaN), slot.fieldOfView, 0.01f, "KLS dikey FOV = token");
            Assert.AreEqual(SiginakPose.Desk, SiginakDesk.SavedPose(SiginakPose.LastSwitch), "kayıttan devam masaya döner");
        }

        [Test]
        public void FinalReport_NewSlots_Wired()
        {
            RequireScene();
            var view = One<FinalReportView>();
            foreach (var f in new[] { "toneLine", "mainTab", "recordTab", "mainTabLabel", "recordTabLabel", "mainPage", "recordPage" })
                Assert.IsNotNull(Ref(view, f), "FinalReportView." + f);
            var so = new SerializedObject(view);
            Assert.AreEqual(3, so.FindProperty("record").arraySize);
            // Ek 4 · E3 adım 6 (cevap Q9): ölçüt kutusu, göstergeler ve işgal oranı çizgisi görünümden kalktı; Ek 4 · E4 adım 11: kapalı ağaçları,
            // alanları ve anların diski ile kodu sahneden ve görünümden, E6'da verisi FinalReportData'dan silindi
            foreach (var f in new[] { "criteriaRoot", "criteria", "indicators", "chart", "chartTitle", "chartRange", "xLabels", "yLabels", "markers", "reasonOffset", "typeCharSeconds" })
                Assert.IsNull(so.FindProperty(f), "FinalReportView." + f + " silindi");
            var row = so.FindProperty("rows").GetArrayElementAtIndex(0);
            foreach (var f in new[] { "ring", "fill", "number", "code" })
                Assert.IsNull(row.FindPropertyRelative(f), "an satırının " + f + " yuvası silindi");
            var left = view.GetComponentsInChildren<Transform>(true).Select(t => t.name)
                .Where(n => n == "Criteria" || n == "Chart" || n == "Chart title" || n == "Chart range" || n == "Y0" || n == "Y1" || n == "Y2" || n == "Num" || n == "Code"
                    || n.StartsWith("Indicator")).ToList();
            Assert.IsEmpty(left, "kalkan öğeler sahnede yok: " + string.Join(", ", left));
            // SİCİL ikinci sayfa, sekmeler ve sayfa grupları bağlı; ana sayfanın yeni yuvaları (ızgara, bölge adları, eksen, lejant, olay notları,
            // FİNAL · MARS, HAREKÂT / SİCİL sütunları)
            foreach (var f in new[] { "grid", "gridTitle", "legendOccupied", "legendFree", "marsTitle" })
                Assert.IsNotNull(Ref(view, f), "FinalReportView." + f);
            Assert.AreEqual(12, so.FindProperty("gridRowLabels").arraySize);
            Assert.AreEqual(20, so.FindProperty("gridAxisLabels").arraySize);
            Assert.AreEqual(3, so.FindProperty("events").arraySize);
            Assert.AreEqual(3, so.FindProperty("wingLabels").arraySize);
            foreach (var col in new[] { "campaignColumn", "recordColumn" })
                foreach (var arr in new[] { "labels", "values", "rules" })
                {
                    var p = so.FindProperty(col).FindPropertyRelative(arr);
                    Assert.AreEqual(4, p.arraySize, col + "." + arr);
                    for (int i = 0; i < 4; i++) Assert.IsNotNull(p.GetArrayElementAtIndex(i).objectReferenceValue, col + "." + arr + "[" + i + "]");
                }
            var action = (RectTransform)((Component)Ref(view, "action")).transform;
            var lastRule = (RectTransform)((Component)so.FindProperty("recordColumn").FindPropertyRelative("rules").GetArrayElementAtIndex(3).objectReferenceValue).transform;
            Assert.Less(action.anchoredPosition.y, lastRule.anchoredPosition.y - 40, "YENİDEN BAŞLA SİCİL sütununun son satırının altında");
            var recordTab = (RectTransform)((Component)Ref(view, "recordTab")).transform;
            Assert.Less(recordTab.anchoredPosition.x + recordTab.sizeDelta.x, ((RectTransform)((Component)Ref(view, "menuAction")).transform).anchoredPosition.x,
                "sekmeler düğme satırının solunda");
            // Adım 6 düzeltmesi: sekmelerin alt çizgisi dönük kâğıtta yumuşak kenarlı (boş sprite sert kenarlıdır) ve etkin sekmenin
            // mürekkebiyle (eskiden beyaz: krem kâğıtta görünmüyordu); kod da ShowPage'de aynı mürekkebi verir
            foreach (var f in new[] { "mainTabLine", "recordTabLine" })
            {
                var line = (UnityEngine.UI.Image)Ref(view, f);
                Assert.IsNotNull(line, "FinalReportView." + f);
                Assert.IsNotNull(line.sprite, f + ": sprite (boş sprite sert kenarlı)");
                StringAssert.EndsWith(Corrigible.Desk.EditorTools.SiginakSpriteManifest.SoftSuffix, line.sprite.name, f);
                Assert.AreEqual(0, Vector4.Distance(SiginakTheme.Active.ColorOf("report.page.tabActiveInk"), line.color), 1e-3f, f + ": report.page.tabActiveInk");
            }
        }

        [Test]
        public void ExposureStep_HasPlaceholderClip_AndNoMissingScripts()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankPath);
            Assert.IsNotNull(bank.Cue(Cue.ExposureStep).clip, "Cue.ExposureStep (129) yer tutucu klibi");
            RequireScene();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Exposure panel" || t.name == "Last switch" || t.name == "Last switch controller" || t.name == "Withdrawal order")
                        Assert.IsFalse(t.GetComponents<Component>().Any(c => c == null), "Missing Script: " + t.name);
        }
    }
}
