using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.19 K9, 3.20 KLS, 3.22 FIN. K9: ayarlar dolabının MENÜYE DÖN'ü kapaklı mantar düğme (şeffaf kapak 60° açılır,
    /// düğme panele 8 mm basar) ve dolaba dik, fov 24 kadraj. KLS: son şalter plakasının birinci satırı KLS pozunda 52 px, ikinci satır
    /// 366 px'e 40 → 26 px sığar, 26 px'te sığmayan metin iki satıra kırılır. FIN (Ek 4 · E3 adım 6, tasarım FIN, cevap Q9): MENÜYE DÖN
    /// (açık) YENİDEN BAŞLA'nın solunda ve dolabın menüye dönüş yoluna bağlı; yazı sınıfları (gövde 18, ikincil ≥ 14); altı uzun an sağ
    /// sütuna sığar, iki anda tasarımın yerleri; en uzun SİCİL gövdeye sığar; kayıp sonlarının üst bölümü ızgaranın üstünde. Boş sahne
    /// açıkken koşar (DeskGame eklemeli açılır, kaydedilmeden kapanır).
    /// </summary>
    public sealed class Rev6K9KlsFinTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string CabinetPrefab = "Assets/Corrigible/Desk/Prefabs/Siginak/SettingsCabinet.prefab";
        const string ButtonPrefab = "Assets/Corrigible/Desk/Prefabs/Rev6/cabinet/CabMenuButton.prefab";

        static void Language(bool en) => Loc.SetLanguage(en ? Loc.English : Loc.Turkish,
            en ? Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English] : null);

        [TearDown] public void Restore() => Loc.SetLanguage(Loc.Turkish);

        static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();
        static Object Ref(Object owner, string field) => new SerializedObject(owner).FindProperty(field).objectReferenceValue;

        static void InScene(System.Action<Scene> check)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static Camera TempCamera(float fov, Transform at)
        {
            var cam = new GameObject("Rev6K9 ölçü") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(at.position, at.rotation);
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

        static Bounds WorldBounds(BoxCollider c)
        {
            var t = c.transform;
            var h = c.size / 2;
            var b = new Bounds(t.TransformPoint(c.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(t.TransformPoint(c.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
            return b;
        }

        // ---------------------------------------------------------------- 3.19 · K9

        [Test]
        public void CabinetPrefab_ExitIsCoveredMushroomButton()
        {
            var root = PrefabUtility.LoadPrefabContents(CabinetPrefab);
            try
            {
                var cab = root.GetComponent<SettingsCabinet>();
                var sw = cab.Exit;
                Assert.IsNotNull(sw, "odadaki dolabın MENÜYE DÖN düğmesi");
                Assert.IsFalse(sw.ShiftCloseMode, "eski kip: 1. tık kapak, 2. tık düğme");
                var so = new SerializedObject(sw);
                Assert.IsNull(so.FindProperty("lever").objectReferenceValue, "kol yok");
                var push = (Transform)so.FindProperty("pushButton").objectReferenceValue;
                var hinge = (Transform)so.FindProperty("coverHinge").objectReferenceValue;
                Assert.AreEqual("Head", push.name);
                Assert.AreEqual("Cover hinge", hinge.name);
                Assert.IsNotNull(so.FindProperty("lockBand").objectReferenceValue, "KİLİTLİ bandı");
                var theme = SiginakTheme.Active;
                Assert.AreEqual(theme.NumberOf("cabinet.controls.menuButton.coverDeg[1]", 60), so.FindProperty("coverOpenDeg").floatValue, 0.01f);
                Assert.AreEqual(theme.NumberOf("cabinet.controls.menuButton.travelMm", 8) / 1000f, so.FindProperty("buttonTravel").floatValue, 0.0001f);

                var children = sw.transform.Cast<Transform>().ToList();
                string Source(Transform t) => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)
                    ? AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) : "";
                Assert.AreEqual(0, children.Count(t => Source(t) == ButtonPrefab), "Ek 4 · E4 2c: CabMenuButton örneği kalktı (K9 GLB düğümleri; prefab dosyası kalır)");
                Assert.IsFalse(children.Any(t => Source(t).EndsWith("/CabMenuLever.prefab")), "eski kol kalktı");
                Assert.IsTrue(push.IsChildOf(sw.transform) && hinge.IsChildOf(sw.transform));

                // Düğme panele basar: basış ekseninin −y'si Exit lever'ın +z'si
                Assert.Greater(Vector3.Dot(push.parent.TransformDirection(Vector3.down), sw.transform.forward), 0.99f);
                var cover = hinge.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Cover");
                Assert.AreEqual(theme.NumberOf("cabinet.controls.menuButton.coverAlpha", 0.28f), cover.sharedMaterial.GetColor("_BaseColor").a, 0.01f, "şeffaf kapak");
                Assert.AreEqual(ShadowCastingMode.Off, cover.shadowCastingMode);
                var head = push.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(0.054f, head.bounds.size.x, 0.002f, "Ø54 baş");
                var bas = sw.transform.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Base").sharedMesh;
                Assert.AreEqual(0.066f, bas.bounds.size.x, 0.002f, "66 mm taban (Ek 4 · E4 2c: K9 düğüm 111)");
                Assert.AreEqual(24, cab.CameraFieldOfView, 0.01f, "K9 fov 24");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void DeskScene_K9Framing_Fov24() => InScene(scene =>
        {
            var cab = One<SettingsCabinet>(scene);
            var rig = One<SiginakCameraRig>(scene);
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Cabinet, out var slot));
            Assert.AreEqual(24, slot.fieldOfView, 0.01f, "rig Cabinet pozu");
            Assert.AreEqual(24, cab.CameraFieldOfView, 0.01f);
            Assert.AreSame(cab.CameraAnchor, slot.anchor);
            // Ek 4 · E4 2e (PROMPT §8.1): çapa dik bakmaz; Euler (0,76; 0,25; 0) ve dünya konumu tokendan
            var theme = SiginakTheme.Active;
            var euler = Quaternion.Euler(theme.NumberOf("cameras.K9.euler[0]", -1), theme.NumberOf("cameras.K9.euler[1]", -1), theme.NumberOf("cameras.K9.euler[2]", -1));
            Assert.Less(Quaternion.Angle(cab.CameraAnchor.rotation, cab.transform.rotation * euler), 0.05f, "K9 çapası cameras.K9.euler'de");
            var pos = new Vector3(theme.NumberOf("cameras.K9.pos[0]"), theme.NumberOf("cameras.K9.pos[1]"), theme.NumberOf("cameras.K9.pos[2]"));
            Assert.Less(Vector3.Distance(pos, cab.CameraAnchor.position), 0.001f, "K9 çapası cameras.K9.pos'ta: " + cab.CameraAnchor.position.ToString("F4"));
            Assert.AreEqual(theme.NumberOf("cameras.K9.nearM", -1), slot.nearClip, 1e-4f, "rig Cabinet yuvasının nearClip'i cameras.K9.nearM");
            var box = WorldBounds(((DeskTarget)Ref(cab, "closedTarget")).GetComponent<BoxCollider>());
            var fwd = cab.transform.forward;
            float half = Mathf.Abs(fwd.x) * box.extents.x + Mathf.Abs(fwd.y) * box.extents.y + Mathf.Abs(fwd.z) * box.extents.z;
            float distance = Vector3.Dot(box.center - cab.CameraAnchor.position, fwd) - half;
            Assert.GreaterOrEqual(distance, 1.6f, "çapa dolabın önünden en az 1,6 m");
            Assert.LessOrEqual(distance, 2.26f);
        });

        // ---------------------------------------------------------------- 3.20 · KLS plakası

        [TestCase(false)] [TestCase(true)]
        public void LastSwitchPlate_Line1Is52px_Line2Fits366px(bool en) => InScene(scene =>
        {
            Language(en);
            var plate = One<LastSwitchPlate>(scene);
            Assert.Greater(plate.FontPerPx, 0, "KLS ölçek oranı (tek seferlik script)");
            Assert.Greater(plate.RectPerPx, 0);
            Assert.IsNull(plate.Line2.GetComponent<DeskLocText>());
            var rig = One<SiginakCameraRig>(scene);
            Assert.IsTrue(rig.TryGetPose(SiginakPose.LastSwitch, out var slot));
            var cam = TempCamera(slot.fieldOfView, slot.anchor);
            try
            {
                var cams = new[] { ("KLS", cam) };
                var theme = SiginakTheme.Active;
                float fit = theme.NumberOf("lastSwitch.plate.line2FitPx", 366), min = theme.NumberOf("lastSwitch.plate.line2Px[1]", 26);
                plate.Show(ShiftPhase.Locked, Loc.F("mühürlü · {0}/{1} bölge", 12, 12), null, null, null, false);
                Assert.AreEqual(theme.NumberOf("lastSwitch.plate.line1Px", 52), SiginakTextScan.MeasureWorld(plate.Line1, cams, false, false).px, 2, "SON ŞALTER");
                float px2 = SiginakTextScan.MeasureWorld(plate.Line2, cams, false, false).px;
                Assert.That(px2, Is.InRange(min - 1, theme.NumberOf("lastSwitch.plate.line2Px[0]", 40) + 1), "ikinci satır 40 → 26 px");
                plate.Line2.ForceMeshUpdate(true, true);
                Assert.LessOrEqual(plate.Line2.textBounds.size.x / plate.RectPerPx, fit + 3, "366 px'e sığar");
                Assert.AreEqual(TextWrappingModes.NoWrap, plate.Line2.textWrappingMode, "tek satır");

                // 26 px'te de sığmayan metin iki satıra kırılır
                plate.Show(ShiftPhase.Locked, Loc.F("{0} · {1}", Loc.T("BAĞLANTI · kolu indir"), Loc.T("BAĞLANTI · kolu indir")), null, null, null, false);
                Assert.AreEqual(min * plate.FontPerPx, plate.Line2.fontSize, 0.005f * min * plate.FontPerPx);
                Assert.AreEqual(TextWrappingModes.Normal, plate.Line2.textWrappingMode);
            }
            finally { Destroy(cam); }
        });

        // ---------------------------------------------------------------- 3.22 · FIN (Ek 4 · E3 adım 6: tasarım FIN, cevap Q9)

        /// <summary>Zafer raporu (KosFinalReportTests'in "Mars açılmadan zafer" kurulumu: beşinci vardiya, son işaretlenir).</summary>
        static FinalReportData Victory()
        {
            var sim = KosDeskKit.New();
            KosDeskKit.CloseTo(sim, 5);
            sim.S.Ending = "silme";
            return FinalReportBuilder.Build(sim);
        }

        static float Num(string key) => SiginakTheme.Active.NumberOf(key, float.NaN);

        /// <summary>Yazının kâğıt-yerel ilk ve son tabanı (kutu sol üste dayalı, Baseline hizalı: kutunun dikey ortası ilk taban).</summary>
        static (float first, float last, int lines) Baselines(TMP_Text t)
        {
            t.ForceMeshUpdate(true, true);
            var rt = t.rectTransform;
            var row = rt.parent as RectTransform;
            float first = -rt.anchoredPosition.y;
            // An satırı: yazı satır kökünü kaplar; taban kökün yerinden
            if (rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one && row != null) first = -row.anchoredPosition.y;
            int n = Mathf.Max(1, t.textInfo.lineCount);
            float step = n > 1 ? t.textInfo.lineInfo[0].baseline - t.textInfo.lineInfo[1].baseline : 0;
            return (first, first + (n - 1) * step, n);
        }

        [Test]
        public void FinalReportBuilder_HasMenuAction()
        {
            var d = Victory();
            Assert.AreEqual(Loc.T("MENÜYE DÖN"), d.MenuAction);
            Assert.AreEqual(Loc.T("YENİDEN BAŞLA"), d.Action);
            Assert.AreEqual("report.stampInk", FinalReportView.StampInk(FinalOutcome.Won), "Ek 4 · E3 OP-S4: KAZANILDI raporun soluk laciverti");
            Assert.AreEqual("stamp.lost", FinalReportView.StampInk(FinalOutcome.Lost));
            Assert.AreEqual(Loc.T("KYGA · SON RAPOR"), d.Head);
            Assert.AreEqual(Loc.F("SIĞINAK 07 · V.{0:000}", 5), d.Number);
        }

        /// <summary>
        /// Ek 4 · E4 7a (S65): FIN'in çift başlık çizgisi ortak sözleşmede (OP'nin yöntemi): yumuşak kenarlı dolgu (<c>ui_fill_r0_aa</c>
        /// Sliced), mürekkep (<c>report.head.rule.ink</c>); kalının kutusu kalın × <c>papers.op.rule.boxPerInk</c> (4/3), incenin ince ×
        /// <c>report.head.rule.boxPerInkThin</c> (FIN'e özel <c>papers.fin.rule.boxPerInkThin</c> varsa o); merkezler kâğıdın üstünden
        /// <c>papers.fin.rule.thickCenter</c> / <c>thinCenter</c> (59,2 / 64,6 px), x ve genişlik <c>papers.fin.rule.x/w</c>.
        /// </summary>
        [Test]
        public void FinalReport_HeadRule_SharedContract() => InScene(scene =>
        {
            RectTransform Rule(string name) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true)).Single(t =>
                t.name == name && t.parent != null && t.parent.name == "Sheet" && t.parent.parent != null && t.parent.parent.name == "Panel"
                && t.parent.parent.parent != null && t.parent.parent.parent.name == "FinalReport");
            float CentreFromTop(RectTransform r) => -(r.anchoredPosition.y + r.sizeDelta.y * (1f - r.pivot.y)) + r.sizeDelta.y / 2f;
            var t = SiginakTheme.Active;
            float perInk = Num("papers.op.rule.boxPerInk");
            float perThin = t.NumberOf("papers.fin.rule.boxPerInkThin", Num("report.head.rule.boxPerInkThin"));
            Assert.AreEqual(4f / 3f, perInk, 1e-3f);
            Assert.That(perThin, Is.InRange(1.6f, 2.6f), "incenin oranı taramanın içinde");
            var thick = Rule("Rule top");
            var thin = Rule("Rule bottom");
            Assert.AreEqual(Num("report.head.rule.thick") * perInk, thick.sizeDelta.y, 0.01f, "kalın çizgi kutusu");
            Assert.AreEqual(Num("report.head.rule.thin") * perThin, thin.sizeDelta.y, 0.01f, "ince çizgi kutusu");
            foreach (var r in new[] { thick, thin })
            {
                Assert.AreEqual(new Vector2(0, 1), r.anchorMin, r.name + ": sol üste bağlı");
                Assert.AreEqual(r.anchorMin, r.anchorMax, r.name);
                Assert.AreEqual(Num("papers.fin.rule.x"), r.anchoredPosition.x - r.sizeDelta.x * r.pivot.x, 0.01f, r.name + ": x");
                Assert.AreEqual(Num("papers.fin.rule.w"), r.sizeDelta.x, 0.01f, r.name + ": genişlik");
                var img = r.GetComponent<Image>();
                Assert.AreEqual("ui_fill_r0_aa", img.sprite.name, r.name + ": yumuşak kenar");
                Assert.AreEqual(Image.Type.Sliced, img.type, r.name);
                Assert.AreEqual(t.ColorOf("report.head.rule.ink"), img.color, r.name + ": mürekkep");
            }
            Assert.AreEqual(Num("papers.fin.rule.thickCenter"), CentreFromTop(thick), 0.01f, "kalının merkezi");
            Assert.AreEqual(Num("papers.fin.rule.thinCenter"), CentreFromTop(thin), 0.01f, "incenin merkezi");
        });

        [Test]
        public void FinalReport_TwoButtons_MenuLeftOfRestart_AndWired() => InScene(scene =>
        {
            var fin = One<FinalReportView>(scene);
            foreach (var f in new[] { "menuAction", "menuHover", "menuFace", "menuShadow", "menuLabel" })
                Assert.IsNotNull(Ref(fin, f), "FinalReportView." + f);
            var menuButton = (Button)Ref(fin, "menuAction");
            Assert.AreEqual(0, menuButton.onClick.GetPersistentEventCount(), "kopyalanan düğme yeniden başlatmaz");
            var menu = (RectTransform)menuButton.transform;
            var action = (RectTransform)((Component)Ref(fin, "action")).transform;
            Assert.AreSame(action.parent, menu.parent);
            Assert.Less(menu.anchoredPosition.x + menu.sizeDelta.x * (1 - menu.pivot.x), action.anchoredPosition.x - action.sizeDelta.x * action.pivot.x, "MENÜYE DÖN solda");
            Assert.AreEqual(action.anchoredPosition.y, menu.anchoredPosition.y, 0.5f, "aynı satırda");
            // Görünen yüzler tasarımın (sprite'ın 1 px saydam halkası RT'de): MENÜYE DÖN 260 × 58, YENİDEN BAŞLA 320 × 58
            float ring = Num("papers.fin.buttons.ringPx");
            Assert.AreEqual(new Vector2(Num("papers.fin.buttons.menu[2]") + 2 * ring, Num("papers.fin.buttons.menu[3]") + 2 * ring), menu.sizeDelta);
            Assert.AreEqual(new Vector2(Num("papers.fin.buttons.restart[2]") + 2 * ring, Num("papers.fin.buttons.restart[3]") + 2 * ring), action.sizeDelta);
            Assert.AreEqual(-(Num("papers.fin.buttons.menu[1]") - ring), menu.anchoredPosition.y, 0.01f);
            Assert.Greater(-menu.anchoredPosition.y, Num("papers.fin.columns.labelBaselines[3]") + 20, "düğmeler HAREKÂT / SİCİL satırlarının altında");
            Assert.AreSame(One<SiginakCabinet>(scene), Ref(One<SiginakFinal>(scene), "cabinet"), "SiginakFinal.cabinet");

            var d = Victory();
            fin.Bind(d);
            try
            {
                Assert.IsTrue(menuButton.gameObject.activeSelf);
                Assert.AreEqual(d.MenuAction, ((TMP_Text)Ref(fin, "menuLabel")).text);
            }
            finally { fin.Bind(null); }
        });

        /// <summary>
        /// İnceleme (29 Kasım 2026): MENÜYE DÖN bir kez basılır; karartma sürerken Enter ya da YENİDEN BAŞLA yeni oyunu açıp
        /// menüye dönüşün karartmasını yarıda kesiyordu (oda kilitli kalıyordu). Basıştan sonra iki seçim de yok sayılır; rapor
        /// kapanıp yeniden açılınca düğmeler geri gelir.
        /// </summary>
        [Test]
        public void FinalReport_MenuPressedOnce_BlocksRestartUntilClosed() => InScene(scene =>
        {
            var fin = One<FinalReportView>(scene);
            int menu = 0, restart = 0;
            System.Action onMenu = () => menu++, onRestart = () => restart++;
            fin.MenuClicked += onMenu;
            fin.RestartClicked += onRestart;
            try
            {
                fin.Bind(Victory());
                fin.PressMenu();
                fin.PressMenu();
                fin.PressRestart();
                Assert.AreEqual(1, menu, "MENÜYE DÖN bir kez");
                Assert.AreEqual(0, restart, "menüye dönerken YENİDEN BAŞLA yok sayılır");
                Assert.IsTrue(fin.LeavingMenu);
                Assert.IsFalse(((Button)Ref(fin, "action")).interactable, "YENİDEN BAŞLA kapalı");
                Assert.IsFalse(((Button)Ref(fin, "menuAction")).interactable, "MENÜYE DÖN kapalı");
                fin.Bind(null);
                fin.Bind(Victory());
                Assert.IsFalse(fin.LeavingMenu, "yeniden açılınca sıfır");
                fin.PressRestart();
                Assert.AreEqual(1, restart, "yeniden açılan raporda YENİDEN BAŞLA çalışır");
            }
            finally
            {
                fin.MenuClicked -= onMenu;
                fin.RestartClicked -= onRestart;
                fin.Bind(null);
            }
        });

        /// <summary>
        /// Ek 4 · E3 adım 6 (K26, FIN-S8/S9): yazı sınıfları ayrı. Gövde (sütun etiketleri, SİCİL sayfasının gövdeleri) 18 px; ikincil yazılar
        /// (ton satırı 17, lejant ve olay notu 15, an satırları 15, kanat satırı ve değerler 16, ızgara adları ve eksen 14, başlıklar 14–15) en az
        /// 14 px ve rolün tokenıyla aynı.
        /// </summary>
        [Test]
        public void FinalReport_TextClasses_Body18_SecondaryAtLeast14() => InScene(scene =>
        {
            var fin = One<FinalReportView>(scene);
            var so = new SerializedObject(fin);
            var theme = SiginakTheme.Active;
            void Role(TMP_Text t, string role, float min)
            {
                Assert.IsNotNull(t, role);
                Assert.IsTrue(theme.TryType(role, out var st), role);
                Assert.AreEqual(st.size, t.fontSize, 0.01f, t.name + " = " + role);
                Assert.GreaterOrEqual(t.fontSize, min, t.name + " ≥ " + min);
                Assert.AreSame(DeskTheme.Active.Font(st.font), t.font, t.name + " fontu " + role);
            }
            foreach (var col in new[] { "campaignColumn", "recordColumn" })
            {
                var c = so.FindProperty(col);
                Role((TMP_Text)c.FindPropertyRelative("title").objectReferenceValue, "finLabel", 14);
                for (int i = 0; i < 4; i++)
                {
                    Role((TMP_Text)c.FindPropertyRelative("labels").GetArrayElementAtIndex(i).objectReferenceValue, "finStatLabel", 18);
                    Role((TMP_Text)c.FindPropertyRelative("values").GetArrayElementAtIndex(i).objectReferenceValue, "finStatValue", 16);
                }
            }
            var rec = so.FindProperty("record");
            for (int i = 0; i < rec.arraySize; i++)
            {
                Role((TMP_Text)rec.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue, "finRecordBody", 18);
                Role((TMP_Text)rec.GetArrayElementAtIndex(i).FindPropertyRelative("title").objectReferenceValue, "finRecordTitle", 14);
            }
            Role((TMP_Text)Ref(fin, "toneLine"), "finTone", 14);
            Role((TMP_Text)Ref(fin, "number"), "finNumber", 14);
            Role((TMP_Text)Ref(fin, "head"), "opHead", 14);
            Role((TMP_Text)Ref(fin, "gridTitle"), "finLabel", 14);
            Role((TMP_Text)Ref(fin, "legendOccupied"), "finLegend", 14);
            Role((TMP_Text)Ref(fin, "marsTitle"), "finMarsTitle", 14);
            Role((TMP_Text)Ref(fin, "momentsTitle"), "finLabel", 14);
            foreach (var (arr, role) in new[] { ("gridRowLabels", "finCaps"), ("gridAxisLabels", "finCaps"), ("wingLabels", "finWing") })
            {
                var p = so.FindProperty(arr);
                for (int i = 0; i < p.arraySize; i++) Role((TMP_Text)p.GetArrayElementAtIndex(i).objectReferenceValue, role, 14);
            }
            var ev = so.FindProperty("events");
            for (int i = 0; i < ev.arraySize; i++) Role((TMP_Text)ev.GetArrayElementAtIndex(i).FindPropertyRelative("region").objectReferenceValue, "finLegend", 14);
            var rows = so.FindProperty("rows");
            for (int i = 0; i < rows.arraySize; i++)
                Assert.GreaterOrEqual(((TMP_Text)rows.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue).fontSize, 15, "an satırı");
        });

        /// <summary>Kırılma anının uzun Core metinleri (TR/EN): karşı saldırı, kapı kararı, ilk bölge, şalter, çekirdek, kaybın nedeni.</summary>
        static List<FinalMoment> LongMoments(bool mars)
        {
            string counter(int i) => Loc.F("YZ karşı saldırısı: {0} {1:00} yeniden işgal", "HEADWATER", i);
            var texts = mars
                ? new[] { Loc.F("{0} özgür, ilk bölge", "HEADWATER"), counter(1), counter(2), counter(3), Loc.F("Son şalter çekildi · {0} uyandı", "LODESTAR"),
                    Loc.F("{0}'ın çekirdeği düştü · Mars susuyor", "LODESTAR") }
                : new[] { Loc.F("{0} özgür, ilk bölge", "HEADWATER"), counter(1), Loc.F("Kapı: {0} · “{1}” · güven {2}", Loc.T("Telsiz görevlisi"), Loc.T("Teknisyeni sığınaktan çıkar"), DeskFormat.Signed(-3, 0)),
                    counter(2), Loc.F("Baskında {0} telsiz istasyonu yıkıldı · güven {1}", 12, DeskFormat.Signed(-3, 0)), Loc.T("Güven 0 · sığınak dağıldı") };
            return texts.Select((t, i) => new FinalMoment { Shift = 10 + i, Text = t }).ToList();
        }

        /// <summary>
        /// Cevap Q9: KIRILMA ANLARI altıya dek, Mars olsa da. Altı uzun an (TR/EN; Mars kutusu ve bir olayla ya da Mars'sız üç olayla) sağ
        /// sütuna sığar: son taban SİCİL başlık çizgisinin en az 12 px üstünde (<c>papers.fin.right.limit</c>), satırlar birbirine binmez,
        /// sütunun sağ kenarını (kâğıdın sağ payı) aşmaz.
        /// </summary>
        [Test]
        public void FinalReport_RightColumn_SixLongMoments_FitAboveRecordRule([Values(false, true)] bool en, [Values(false, true)] bool mars) => InScene(scene =>
        {
            Language(en);
            var fin = One<FinalReportView>(scene);
            var so = new SerializedObject(fin);
            var d = Victory();
            d.Moments = LongMoments(mars);
            d.Events = Enumerable.Range(0, mars ? 1 : 3).Select(i => new FinalGridEvent { Region = "HEADWATER", From = 31 + 4 * i, To = 33 + 4 * i, Span = OccupationGridBuilder.Span(31 + 4 * i, 33 + 4 * i) }).ToList();
            d.MarsTitle = mars ? Loc.T("FİNAL · MARS") : null;
            d.Wings = mars ? Enumerable.Range(1, 3).Select(i => new FinalWing { Index = i, Shift = 45 + 2 * i, Done = true, Text = Loc.F("KANAT {0} · V.{1:000} ✓", i, 45 + 2 * i) }).ToList() : new List<FinalWing>();
            fin.Bind(d);
            try
            {
                float limit = Num("papers.fin.right.limit"), right = Num("papers.fin.right.x") + Num("papers.fin.right.width");
                Assert.AreEqual(Num("papers.fin.columns.rules[0]") - 12, limit, 0.01f, "sınır: SİCİL başlık çizgisinin 12 px üstü");
                var rows = so.FindProperty("rows");
                float prevLast = 0;
                for (int i = 0; i < 6; i++)
                {
                    var t = (TMP_Text)rows.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue;
                    Assert.IsTrue(t.gameObject.activeInHierarchy, "an " + i);
                    var (first, last, lines) = Baselines(t);
                    Assert.LessOrEqual(t.textBounds.size.x, Num("papers.fin.right.width") + 0.5f, t.text + ": sütuna sığar");
                    if (i > 0) Assert.GreaterOrEqual(first - prevLast, t.fontSize + 2.9f, t.text + ": önceki anın son satırına binmez (adım ≥ punto + 3)");
                    prevLast = last;
                    TestContext.WriteLine($"an {i}: {lines} satır, taban {first:0.0} → {last:0.0} · {t.text}");
                }
                Assert.LessOrEqual(prevLast, limit + 0.01f, "son an tabanı SİCİL başlık çizgisinin ≥ 12 px üstünde");
                var title = (TMP_Text)Ref(fin, "momentsTitle");
                Assert.Less(Baselines(title).first, prevLast);
                if (mars)
                {
                    var wl = so.FindProperty("wingLabels");
                    float wingLast = Baselines((TMP_Text)wl.GetArrayElementAtIndex(2).objectReferenceValue).first;
                    Assert.Less(wingLast + 14, Baselines(title).first, "KIRILMA ANLARI kanatların altında");
                }
                TestContext.WriteLine($"{(en ? "EN" : "TR")} · Mars {mars}: son taban {prevLast:0.0} (sınır {limit})");
            }
            finally { fin.Bind(null); }
        });

        /// <summary>An sayısı ≤ 2 iken sağ sütun tasarımın yerlerinde (kls.js finMars: lejant, olay, FİNAL · MARS, kanatlar, KIRILMA ANLARI, iki an).</summary>
        [Test]
        public void FinalReport_RightColumn_TwoMoments_DesignBaselines() => InScene(scene =>
        {
            var fin = One<FinalReportView>(scene);
            var so = new SerializedObject(fin);
            var d = Victory();
            d.Moments = LongMoments(true).Skip(4).ToList();
            d.Events = new List<FinalGridEvent> { new FinalGridEvent { Region = "QUORUM", From = 31, To = 33, Span = OccupationGridBuilder.Span(31, 33) } };
            d.MarsTitle = Loc.T("FİNAL · MARS");
            d.Wings = Enumerable.Range(1, 3).Select(i => new FinalWing { Index = i, Shift = 45 + 2 * i, Done = true, Text = Loc.F("KANAT {0} · V.{1:000} ✓", i, 45 + 2 * i) }).ToList();
            fin.Bind(d);
            try
            {
                float y = Num("papers.fin.right.legendFirst");
                Assert.AreEqual(y, Baselines((TMP_Text)Ref(fin, "legendOccupied")).first, 0.01f, "işgal");
                Assert.AreEqual(y += Num("papers.fin.right.legendStep"), Baselines((TMP_Text)Ref(fin, "legendFree")).first, 0.01f, "özgür");
                var ev = so.FindProperty("events").GetArrayElementAtIndex(0);
                Assert.AreEqual(y += Num("papers.fin.right.groupGap"), Baselines((TMP_Text)ev.FindPropertyRelative("region").objectReferenceValue).first, 0.01f, "olay bölgesi");
                Assert.AreEqual(y += Num("papers.fin.right.eventStep"), Baselines((TMP_Text)ev.FindPropertyRelative("span").objectReferenceValue).first, 0.01f, "olay aralığı");
                Assert.AreEqual(y += Num("papers.fin.right.marsGap"), Baselines((TMP_Text)Ref(fin, "marsTitle")).first, 0.01f, "FİNAL · MARS");
                Assert.AreEqual(331.7f, y, 0.5f, "kls.js (1212; 378) → yerel 331,7");
                var wl = so.FindProperty("wingLabels");
                for (int i = 0; i < 3; i++)
                    Assert.AreEqual(y += i == 0 ? Num("papers.fin.right.wingFirst") : Num("papers.fin.right.wingStep"), Baselines((TMP_Text)wl.GetArrayElementAtIndex(i).objectReferenceValue).first, 0.01f, "kanat " + i);
                Assert.AreEqual(399.6f, y, 0.5f, "üçüncü kanat (kls.js 446)");
                Assert.AreEqual(y += Num("papers.fin.right.momentsGap"), Baselines((TMP_Text)Ref(fin, "momentsTitle")).first, 0.01f, "KIRILMA ANLARI");
                var rows = so.FindProperty("rows");
                Assert.AreEqual(y += Num("papers.fin.right.momentFirst"), Baselines((TMP_Text)rows.GetArrayElementAtIndex(0).FindPropertyRelative("text").objectReferenceValue).first, 0.01f, "an 1");
                Assert.AreEqual(y += Num("papers.fin.right.momentStep[0]"), Baselines((TMP_Text)rows.GetArrayElementAtIndex(1).FindPropertyRelative("text").objectReferenceValue).first, 0.01f, "an 2");
                Assert.AreEqual(472.7f, y, 0.5f, "ikinci an (kls.js 519)");
                var third = (CanvasGroup)rows.GetArrayElementAtIndex(2).FindPropertyRelative("group").objectReferenceValue;
                Assert.IsFalse(third.gameObject.activeSelf, "üçüncü an satırı kapalı");
            }
            finally { fin.Bind(null); }
        });

        /// <summary>SİCİL sayfası (Q9): en uzun SİCİL (ad listeleri bütçe sınırında, sekiz ifşa adımı ve kesim, dört gizli sızmacı) TR/EN gövdeye sığar ve düğmelere inmez.</summary>
        [Test]
        public void FinalReport_RecordPage_LongestRecord_FitsTheBody([Values(false, true)] bool en) => InScene(scene =>
        {
            Language(en);
            var fin = One<FinalReportView>(scene);
            var so = new SerializedObject(fin);
            var d = Victory();
            var names = new[] { "Bartholomew", "Gwendolyn", "Maximilian", "Anastasia", "Cornelius", "Evangeline", "Theodora", "Leopold", "Wilhelmina", "Sebastian", "Josephine", "Augustine" }.ToList();
            string list(int max) => FinalReportBuilder.Names(names, max);
            var shelter = string.Join("\n", new[]
            {
                Loc.F("{0} ({1}): {2}", Loc.T("Kalanlar"), names.Count, list(FinalReportBuilder.RecordNamesMaxChars)),
                Loc.F("Kayıplar ({0}): {1}", names.Count, list(FinalReportBuilder.RecordNamesMaxChars)),
                Loc.F("Ayrılanlar ({0}): {1}", names.Count, list(FinalReportBuilder.RecordNamesMaxChars)),
            });
            var door = string.Join("\n", new[]
            {
                Loc.F("Alınan aday: {0}", 14), Loc.F("Yollanan: {0} ({1} insan: {2})", 9, 6, list(FinalReportBuilder.DoorNamesMaxChars)),
                Loc.F("Sökülen: {0}", 4), Loc.F("Geri çevrilen: {0} ({1} sızmacı)", 33, 10),
            });
            var lines = new List<string>();
            for (int i = 0; i < FinalReportBuilder.MaxExposureLines - 1; i++)
                lines.Add(Loc.F("{0} · {1} · {2} · {3}", Loc.F("V.{0:000}", 40 + i), FinalReportBuilder.Cause("ikinci_iz"), "Bartholomew", DeskFormat.Signed(1, 0)));
            lines.Insert(lines.Count / 2, Loc.F("… +{0}", 7));
            lines.Add(Loc.F("= {0} / eşik {1}", 6, 6));
            lines.Add(string.Empty);
            for (int i = 0; i < FinalReportBuilder.MaxHiddenLines; i++)
                lines.Add(Loc.F("{0} · kabul {1} · {2} iz ({3} görmezden gelindi) · {4}", "Maximilian", Loc.F("V.{0:000}", 12), 3, 2, Loc.T("açlıktan ayrıldı")));
            lines.Add(Loc.F("… +{0}", 2));
            d.Record = new List<FinalSection>
            {
                new FinalSection { Title = Loc.T("SIĞINAK"), Body = shelter },
                new FinalSection { Title = Loc.T("KAPI"), Body = door },
                new FinalSection { Title = Loc.T("İFŞA VE ORTAYA ÇIKMAMIŞ"), Body = string.Join("\n", lines), Alert = true },
            };
            fin.Bind(d);
            try
            {
                fin.ShowPage(1);
                Assert.AreEqual(1, fin.Page, "SİCİL sayfası");
                Assert.AreEqual(0, ((CanvasGroup)Ref(fin, "mainPage")).alpha, "ana sayfa gizli");
                float top = Num("papers.fin.record.bodyTop"), bottom = Num("papers.fin.record.bodyBottom");
                float buttons = Num("papers.fin.buttons.menu[1]");
                Assert.Less(bottom, buttons - 8, "gövde düğmelerin üstünde biter");
                var rec = so.FindProperty("record");
                for (int i = 0; i < rec.arraySize; i++)
                {
                    var b = (TMP_Text)rec.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue;
                    b.ForceMeshUpdate(true, true);
                    float h = b.GetPreferredValues(b.text, b.rectTransform.rect.width, 0).y;
                    TestContext.WriteLine($"{(en ? "EN" : "TR")} SİCİL {i}: {b.textInfo.lineCount} satır, {h:0.0} px (gövde {bottom - top})");
                    Assert.LessOrEqual(h, bottom - top, b.name + ": gövdeye sığar");
                    Assert.AreEqual(-top, b.rectTransform.anchoredPosition.y, 0.01f);
                }
                fin.ShowPage(0);
                Assert.AreEqual(0, ((CanvasGroup)Ref(fin, "recordPage")).alpha);
            }
            finally { fin.Bind(null); }
        });

        /// <summary>
        /// Kayıp sonlarının üst bölümü (TR/EN): KAYBEDİLDİ damgası genişleyince manşet damganın sağına kayar; manşet, ikinci satır ve ton satırı
        /// ızgaranın üstündeki sınırda biter (gerekirse manşet küçülür); neden damgası manşete ve ızgara başlığına binmez. Gölgeli ton italik ve koyu kırmızı.
        /// </summary>
        [Test]
        public void FinalReport_LostHeader_StaysAboveTheGrid([Values(false, true)] bool en) => InScene(scene =>
        {
            Language(en);
            var fin = One<FinalReportView>(scene);
            foreach (var ending in new[] { "dusus", "terk", "dagilma", "vuruldu", "sizma", "topluluk" })
            {
                var sim = KosDeskKit.New();
                KosDeskKit.CloseTo(sim, 3);
                sim.S.Ending = ending;
                var d = FinalReportBuilder.Build(sim);
                fin.Bind(d);
                try
                {
                    var stamp = (RectTransform)Ref(fin, "stamp");
                    var head = (TMP_Text)Ref(fin, "headline");
                    var corners = new Vector3[4];
                    stamp.GetLocalCorners(corners);
                    float stampRight = corners.Max(c => ((Vector2)(stamp.localRotation * c) + stamp.anchoredPosition).x);
                    Assert.GreaterOrEqual(head.rectTransform.anchoredPosition.x, stampRight + Num("papers.fin.lead.stampGap") - 0.01f, ending + ": manşet damganın sağında");
                    Assert.GreaterOrEqual(head.fontSize, Num("papers.fin.lead.headlineMinPx"), ending);
                    float bottom = 0;
                    foreach (var t in new[] { head, (TMP_Text)Ref(fin, "sub"), (TMP_Text)Ref(fin, "toneLine") })
                        if (t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text)) bottom = Mathf.Max(bottom, Baselines(t).last);
                    TestContext.WriteLine($"{(en ? "EN" : "TR")} {ending}: manşet {head.fontSize} px, x {head.rectTransform.anchoredPosition.x:0.0}, son taban {bottom:0.0}");
                    Assert.LessOrEqual(bottom, Num("papers.fin.lead.bottom") + 0.01f, ending + ": üst bölüm ızgaranın üstünde biter");
                    var reason = (RectTransform)Ref(fin, "reason");
                    Assert.IsTrue(reason.gameObject.activeSelf, ending + ": kayıpta neden damgası");
                    reason.GetLocalCorners(corners);
                    var pts = corners.Select(c => (Vector2)(reason.localRotation * c) + reason.anchoredPosition).ToArray();
                    Assert.LessOrEqual(pts.Max(p => p.x), head.rectTransform.anchoredPosition.x, ending + ": neden damgası manşete binmez");
                    Assert.LessOrEqual(-pts.Min(p => p.y), Num("papers.fin.grid.title.baseline") - 14, ending + ": neden damgası ızgara başlığına binmez");
                    // Neden damgası sonuç damgasının yazısına binmez (iki damga paralel): yazının alt köşeleri neden damgasının yerel uzayında
                    // kutunun üstünde ya da yanında
                    var st = (TMP_Text)Ref(fin, "stampText");
                    st.ForceMeshUpdate(true, true);
                    var b = st.textBounds;
                    var rr = reason.rect;
                    foreach (var corner in new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y), new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y) })
                    {
                        var lp = reason.InverseTransformPoint(st.transform.TransformPoint(corner));
                        Assert.IsTrue(lp.y >= rr.yMax - 0.5f || lp.x <= rr.xMin + 0.5f || lp.x >= rr.xMax - 0.5f,
                            ending + ": neden damgası sonuç damgasının yazısına binmez (" + lp + " / " + rr + ")");
                    }
                }
                finally { fin.Bind(null); }
            }
            // Zaferde neden damgası yok; gölgeli ton italik, koyu kırmızı
            var won = Victory();
            won.ToneKey = "golgeli";
            fin.Bind(won);
            try
            {
                Assert.IsFalse(((RectTransform)Ref(fin, "reason")).gameObject.activeSelf, "kazanınca neden damgası gizli (Q9 varsayılanı)");
                var tone = (TMP_Text)Ref(fin, "toneLine");
                Assert.AreEqual(FontStyles.Italic, tone.fontStyle & FontStyles.Italic);
                Assert.AreEqual(SiginakTheme.Active.ColorOf("report.fin.toneShadow"), tone.color);
            }
            finally { fin.Bind(null); }
        });
    }
}
