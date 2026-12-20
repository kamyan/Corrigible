using System.Collections.Generic;
using System.Linq;
using Corrigible.Desk.EditorTools.Rev6;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Where = Corrigible.Desk.ShiftReceiptPaper.Where;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 K6 (3.13): elde ekran kâğıdı (<see cref="HeldSlipOverlay"/>), EVRAK lambası (<see cref="EvrakTray.Lamp"/>) ve kesik çerçeve
    /// (<see cref="EvrakDropFrame"/>). Sahne açılmaz: teleks daktilosunun fiş çapaları, EVRAK tepsisi ve K6 token kamerası
    /// <c>Rev3SlipMotionTests</c> kalıbıyla boş nesnelerden kurulur; katman tuvalsiz bir RectTransform'un altındadır (1920 × 1080, sol alt
    /// köşe ekranın sol altı). Zaman <c>Advance</c>/<c>Layout</c> ile ilerler. Durum makinesi ve dosyalama kararı değişmez (makine verir).
    /// </summary>
    public class HeldSlipOverlayTests
    {
        const string Id = "vardiya-0";

        readonly List<Object> created = new List<Object>();
        readonly List<Camera> cameras = new List<Camera>();

        [TearDown]
        public void Clean()
        {
            foreach (var c in cameras) if (c != null) c.targetTexture = null;
            cameras.Clear();
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        // ------------------------------------------------------------------ kurulum

        static SiginakTheme Theme
        {
            get
            {
                var t = SiginakTheme.Active;
                Assert.IsNotNull(t, "Resources/SiginakTheme");
                return t;
            }
        }

        GameObject Make(string name, Transform parent = null, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            if (parent != null) go.transform.SetParent(parent, false);
            else created.Add(go);
            return go;
        }

        sealed class Bench
        {
            public Transform exit, start, over, visual;
            public EvrakTray tray;
            public BoxCollider trayBox;
            public Camera cam;
            public ShiftReceiptPaper paper;
            public BoxCollider hit;
            public ShiftReceiptMachine machine;
            public HeldSlipOverlay overlay;
            public RectTransform canvas, root;
            public MeshRenderer lamp;
            public Material lampOff, lampOn;
            public readonly List<string> filed = new List<string>();

            public Vector2 TrayScreen => cam.WorldToScreenPoint(tray.transform.TransformPoint(0, 0.045f, 0));
            public Vector2 Outside => new Vector2(60, 60);
        }

        Camera K6Camera()
        {
            var go = Make("K6 kamera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            var texture = new RenderTexture(1920, 1080, 0);
            created.Add(texture);
            cameras.Add(cam);
            cam.targetTexture = texture;
            cam.aspect = 16f / 9f;
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = Theme.NumberOf("cameras.K6.fovV", 42);
            var pos = Theme.Vector("cameras.K6.pos");
            var target = Theme.Vector("cameras.K6.target");
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos, Vector3.up));
            return cam;
        }

        Material Mat(string name)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var m = new Material(shader) { name = name };
            created.Add(m);
            return m;
        }

        /// <summary>Daktilo çapaları, EVRAK tepsisi (lambasıyla), K6 kamerası, fiş (dünya görünüşü çocuğuyla), makine ve (istenirse) ekran katmanı.</summary>
        Bench Build(bool withOverlay = true)
        {
            var b = new Bench();
            var printer = Make("Teleprinter");
            // Ek 4 · E2 3c/3d: daktilo ve tepsi sahnedeki yerlerinde (layout3d.teleprinter, layout3d.paperTray)
            printer.transform.SetPositionAndRotation(Theme.Vector("layout3d.teleprinter.pos"), Quaternion.Euler(0, Theme.NumberOf("layout3d.teleprinter.yawDeg"), 0));
            var euler = Quaternion.Euler(Theme.Vector("shiftClose.slip.typewriterLocalEuler"));
            b.exit = Make("SlipExit", printer.transform).transform;
            b.exit.localPosition = Theme.Vector("shiftClose.slip.typewriterLocalExit");
            b.exit.localRotation = euler;
            b.start = Make("SlipStart", printer.transform).transform;
            b.start.localPosition = Theme.Vector("shiftClose.slip.typewriterLocalStart");
            b.start.localRotation = euler;

            var trayGo = Make("Paper tray");
            trayGo.transform.SetPositionAndRotation(Theme.Vector("layout3d.paperTray.pos"), Quaternion.Euler(0, Theme.NumberOf("layout3d.paperTray.yawDeg"), 0));
            b.trayBox = trayGo.AddComponent<BoxCollider>();
            // Ek 4 · E3 7b: alçak tepsinin kutusu (layout3d.paperTray.model.collider)
            b.trayBox.center = Theme.Vector("layout3d.paperTray.model.collider.center");
            b.trayBox.size = Theme.Vector("layout3d.paperTray.model.collider.size");
            b.tray = trayGo.AddComponent<EvrakTray>();
            var sheet = Make("Report sheet", trayGo.transform);
            sheet.transform.localPosition = new Vector3(-0.012f, 0.0285f + Theme.NumberOf("layout3d.paperTray.model.block.topDelta"), 0.008f);
            sheet.SetActive(false);
            b.over = Make("Slip over", trayGo.transform).transform;
            b.over.localPosition = new Vector3(0, 0.10f, 0);
            b.over.rotation = trayGo.transform.rotation * Quaternion.Euler(77.39f, 0f, 4.58f);
            var lightGo = Make("Slip target light", trayGo.transform);
            lightGo.transform.localPosition = new Vector3(0, 0.11f, -0.02f);
            var light = lightGo.AddComponent<Light>();
            light.enabled = false;
            b.tray.Configure(sheet, null);
            b.tray.ConfigureReceiptDrop(b.trayBox);
            b.tray.ConfigureSlip(light, b.over, null);
            var lampGo = Make("EVRAK lamp", trayGo.transform);
            lampGo.transform.localPosition = Theme.Vector("shiftClose.evrakLamp.localPos");
            b.lamp = lampGo.AddComponent<MeshRenderer>();
            b.lampOff = Mat("jewelAmberOff");
            b.lampOn = Mat("jewelAmberOn");
            b.tray.ConfigureLamp(b.lamp, b.lampOff, b.lampOn);

            b.cam = K6Camera();

            var paperGo = Make("Physical receipt");
            b.hit = paperGo.AddComponent<BoxCollider>();
            b.hit.size = new Vector3(0.26f, 0.225f, 0.006f);
            b.hit.center = new Vector3(0, 0, -0.003f);
            b.visual = Make("HandoverSlipView", paperGo.transform).transform;
            b.paper = paperGo.AddComponent<ShiftReceiptPaper>();
            b.paper.Configure(b.exit, b.over, b.hit, null, null, b.cam);
            b.paper.ConfigureSlip(b.start, null, b.tray);
            paperGo.SetActive(false);

            var machineGo = Make("Machine");
            b.machine = machineGo.AddComponent<ShiftReceiptMachine>();
            b.machine.Configure(null, b.paper, b.tray, b.cam, b.exit, null);
            b.machine.ReceiptFiled += id => b.filed.Add(id);

            if (withOverlay)
            {
                // Tuval yerine ekranı birebir karşılayan RectTransform (sol alt köşe 0, 0): ekran noktası = yerel nokta + (960, 540)
                b.canvas = (RectTransform)Make("SiginakHud", null, typeof(RectTransform)).transform;
                b.canvas.pivot = new Vector2(0.5f, 0.5f);
                b.canvas.sizeDelta = new Vector2(1920, 1080);
                b.canvas.position = new Vector3(960, 540, 0);
                var heldGo = Make("Held slip", b.canvas, typeof(RectTransform));
                var held = (RectTransform)heldGo.transform;
                held.anchorMin = Vector2.zero;
                held.anchorMax = Vector2.one;
                held.offsetMin = held.offsetMax = Vector2.zero;
                b.root = (RectTransform)Make("Slip", held, typeof(RectTransform), typeof(CanvasGroup)).transform;
                var paperImage = Make("Paper", b.root, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                b.root.gameObject.SetActive(false);
                b.overlay = heldGo.AddComponent<HeldSlipOverlay>();
                b.overlay.Configure(b.paper, b.root, b.root.GetComponent<CanvasGroup>(), paperImage, null, b.canvas);
                b.paper.ConfigureHeld(b.overlay, b.visual.gameObject);
            }
            Physics.SyncTransforms();
            return b;
        }

        static HandoverSlipFacts Facts(int shift) => new HandoverSlipFacts { receiptId = "vardiya-" + (shift - 1), shift = shift, alive = 8, capacity = 10, healKnown = true };

        static PointerEventData Pointer(Vector2 position) => new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = position };

        /// <summary>Fiş daktiloda (anında), sonra ele (0,25 s) ve varış.</summary>
        static void ToHand(Bench b)
        {
            b.machine.Present(Id, Facts(1), false);
            Assert.AreEqual(Where.Tongue, b.paper.State);
            b.paper.TakeToHand();
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Hand, b.paper.State);
        }

        // ------------------------------------------------------------------ saf yardımcılar

        /// <summary>K6 token kamerasında el çapası: merkezin izdüşümü dinlenme dikdörtgeninin merkezinde, 260 mm'lik genişlik dikdörtgenin genişliğinde, dönüş z handRotDeg (1,8°).</summary>
        [Test]
        public void AnchorPose_CentersUnderRect_WidthMatches()
        {
            var b = Build();
            var cam = b.cam;
            Assert.AreEqual(1920, cam.pixelWidth);
            Assert.AreEqual(1080, cam.pixelHeight);
            var rect = b.overlay.RestRectPx(cam.pixelWidth, cam.pixelHeight);
            float widthM = Theme.NumberOf("shiftClose.slip.sizeMm[0]", 260) * 0.001f;
            var pose = HeldSlipOverlay.AnchorPose(cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.pixelWidth, cam.pixelHeight, rect, widthM,
                HeldSlipOverlay.RotationDeg);
            var c = cam.WorldToScreenPoint(pose.position);
            Assert.AreEqual(rect.center.x, c.x, 1f, "merkez x");
            Assert.AreEqual(rect.center.y, c.y, 1f, "merkez y");
            var l = cam.WorldToScreenPoint(pose.position - pose.rotation * Vector3.right * widthM * 0.5f);
            var r = cam.WorldToScreenPoint(pose.position + pose.rotation * Vector3.right * widthM * 0.5f);
            Assert.AreEqual(rect.width, Vector2.Distance(l, r), rect.width * 0.01f, "genişlik ekran kâğıdınınki");
            var local = Quaternion.Inverse(cam.transform.rotation) * pose.rotation;
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 0, HeldSlipOverlay.RotationDeg), local), 0.01f, "yüz kameraya dönük, düzlem içinde 1,8°");
            Assert.AreEqual(1.8f, HeldSlipOverlay.RotationDeg, 1e-6f, "token handRotDeg (Ek 4 · E3 7c: kenar ölçümü)");
            // Kâğıdın el hedefi bu çapadır
            b.paper.gameObject.SetActive(true);
            var hand = b.paper.HandTarget;
            Assert.Less(Vector3.Distance(pose.position, hand.position), 1e-4f, "HandTarget = AnchorPose");
            Assert.Less(Quaternion.Angle(pose.rotation, hand.rotation), 0.01f);
        }

        [Test]
        public void RestRectPx_ScalesWithHeight()
        {
            var b = Build();
            // Ek 4 · E3 7c (tasarım K6, kenar ölçümü): 560 × 731 px, sol üst (27,6; 33,4), 1,8°
            Assert.AreEqual(new Vector2(560, 731), HeldSlipOverlay.HandPx, "token handPx");
            Assert.AreEqual(27.6f, HeldSlipOverlay.HandAtPx.x, 1e-4f, "token handAtPx x");
            Assert.AreEqual(33.4f, HeldSlipOverlay.HandAtPx.y, 1e-4f, "token handAtPx y");
            Assert.AreEqual(987, HeldSlipOverlay.HandMaxPx, 1e-4f, "token handMaxPx (E3 7c: 33,4 + 987 teleks şeridinin üstünde)");
            Assert.AreEqual(731, b.overlay.HeightRefPx, 1e-4f, "yüz yokken en az yükseklik");
            AssertRect(new Rect(27.6f, 33.4f, 560, 987), HeldSlipOverlay.RestRectRef(987), "referans");
            AssertRect(new Rect(27.6f, 1080 - 33.4f - 731, 560, 731), b.overlay.RestRectPx(1920, 1080), "1920 × 1080");
            AssertRect(new Rect(27.6f, 1080 - 33.4f - 731, 560, 731), b.overlay.RestRectPx(1440, 1080), "1440 × 1080 (yüksekliğe eşler)");
            AssertRect(new Rect(55.2f, 2160 - 66.8f - 1462, 1120, 1462), b.overlay.RestRectPx(3840, 2160), "3840 × 2160 iki katı");
        }

        // ------------------------------------------------------------------ elde gösterim

        [Test]
        public void HandState_ShowsOverlay_HidesWorldAndCollider()
        {
            var b = Build();
            b.machine.Present(Id, Facts(1), false);
            Assert.IsFalse(b.overlay.Shown, "daktiloda: dünya kâğıdı");
            Assert.IsTrue(b.visual.gameObject.activeSelf);
            Assert.IsTrue(b.hit.enabled);
            b.paper.TakeToHand();
            Assert.AreEqual(Where.ToHand, b.paper.State);
            Assert.IsFalse(b.overlay.Shown, "ele gelirken dünya kâğıdı hareket eder");
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Hand, b.paper.State);
            Assert.IsTrue(b.overlay.Shown, "elde ekran kâğıdı");
            Assert.IsTrue(b.paper.OnScreen);
            Assert.IsTrue(b.root.gameObject.activeSelf);
            Assert.IsFalse(b.visual.gameObject.activeSelf, "dünya görünüşü gizli");
            Assert.IsFalse(b.hit.enabled, "dünya kâğıdının çarpıştırıcısı kapalı (tık katmana)");
            Assert.Less(Vector3.Distance(b.paper.HandTarget.position, b.paper.transform.position), 1e-4f, "dünya kâğıdı gizliyken el çapasında");

            // Belirme: alfa 0 → 1 (motion.shiftClose.slipShowS), ölçek 0,96 → 1
            var group = b.root.GetComponent<CanvasGroup>();
            Assert.AreEqual(0f, group.alpha, 1e-4f, "belirme başı");
            b.overlay.Layout(1f);
            Assert.AreEqual(1f, group.alpha, 1e-4f);
            Assert.AreEqual(1f, b.root.localScale.x, 1e-4f);
            Assert.Less(Vector2.Distance(new Vector2(27.6f, -33.4f), b.root.anchoredPosition), 1e-4f, "sol üst (27,6; 33,4)");
            Assert.AreEqual(HeldSlipOverlay.RotationDeg, b.root.localEulerAngles.z, 1e-3f, "1,8° dönük");
            Assert.AreEqual(new Vector2(560, 731), b.root.sizeDelta);

            var from = b.paper.transform.position;
            b.paper.PutBack();
            Assert.AreEqual(Where.Returning, b.paper.State);
            Assert.IsFalse(b.overlay.Shown, "dönüşte ekran kâğıdı kalkar");
            Assert.IsFalse(b.root.gameObject.activeSelf);
            Assert.IsTrue(b.visual.gameObject.activeSelf, "dünya görünüşü açık");
            Assert.IsTrue(b.hit.enabled, "çarpıştırıcı açık");
            b.paper.Advance(0.001f);
            Assert.Less(Vector3.Distance(from, b.paper.transform.position), 0.01f, "dönüş el çapasından başlar");
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Tongue, b.paper.State);
            Assert.IsFalse(b.overlay.Shown);
        }

        [Test]
        public void Reading_ShowsOverlayOnlyAfterArrival()
        {
            var b = Build();
            var from = new Pose(b.tray.transform.TransformPoint(0, 0.03f, 0), b.tray.transform.rotation);
            b.paper.ReadArchived(Facts(3), from);
            Assert.AreEqual(Where.Reading, b.paper.State);
            Assert.IsTrue(b.paper.ReadOnly);
            Assert.IsFalse(b.overlay.Shown, "hareket sürerken dünya kâğıdı");
            b.paper.Advance(0.1f);
            Assert.IsFalse(b.overlay.Shown);
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Reading, b.paper.State);
            Assert.IsTrue(b.overlay.Shown, "varışta ekran kâğıdı");
            Assert.IsFalse(b.visual.gameObject.activeSelf);
            Assert.AreEqual(EvrakTray.LampMode.Off, b.tray.Lamp, "salt okunur fiş lambayı yakmaz");
            b.paper.OnBeginDrag(Pointer(b.TrayScreen));
            Assert.AreEqual(Where.Reading, b.paper.State, "arşiv fişi sürüklenmez");
            b.paper.PutBack();
            Assert.AreEqual(Where.Returning, b.paper.State);
            Assert.IsFalse(b.overlay.Shown);
            Assert.IsTrue(b.visual.gameObject.activeSelf);
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Hidden, b.paper.State);
            Assert.IsFalse(b.overlay.Shown);
        }

        // ------------------------------------------------------------------ girdi iletimi

        [Test]
        public void OverlayDrag_ForwardsToPaper_FilesOnTray()
        {
            var b = Build();
            b.machine.CanFile = _ => true;
            ToHand(b);
            b.overlay.Layout(1f);
            var screen = b.TrayScreen;
            b.overlay.OnInitializePotentialDrag(Pointer(screen));
            b.overlay.OnBeginDrag(Pointer(screen));
            Assert.AreEqual(Where.Dragging, b.paper.State, "katman sürüklemeyi kâğıda iletir");
            Assert.IsTrue(b.paper.IsDragging);
            Assert.IsTrue(b.overlay.Shown, "sürüklerken ekran kâğıdı");
            Assert.IsFalse(b.hit.enabled);
            b.overlay.OnDrag(Pointer(screen));
            Assert.IsTrue(b.tray.ReceiptTargetLit, "tepsinin üstünde: hedef yanık");
            Assert.AreEqual(EvrakTray.LampMode.Held, b.tray.Lamp, "sürüklerken lamba sabit");
            b.overlay.Layout(0.05f);
            Assert.IsTrue(b.overlay.Dragging);
            Assert.Less(b.overlay.Scale, 1f, "kâğıt küçülür");
            Assert.AreEqual(0f, b.root.localEulerAngles.z, 1e-3f, "sürüklerken düz");
            Assert.IsFalse(b.root.GetComponent<CanvasGroup>().blocksRaycasts, "sürüklerken ışını geçirir");
            for (int i = 0; i < 10; i++) b.overlay.Layout(0.05f);
            Assert.AreEqual(HeldSlipOverlay.DragScale, b.overlay.Scale, 1e-4f, "dragScale");

            b.overlay.OnEndDrag(Pointer(screen));
            CollectionAssert.AreEqual(new[] { Id }, b.filed, "makine bir kez dosyalar");
            Assert.AreEqual(Where.ToTray, b.paper.State);
            Assert.IsFalse(b.overlay.Shown, "bırakışta ekran kâğıdı kalkar");
            Assert.IsTrue(b.visual.gameObject.activeSelf, "dünya kâğıdı tepsiye iner");
            Assert.AreEqual(EvrakTray.LampMode.Off, b.tray.Lamp);
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Tray, b.paper.State);
            Assert.AreEqual(1, b.filed.Count);
        }

        [Test]
        public void OverlayDrag_Outside_ReturnsToTongue()
        {
            var b = Build();
            b.machine.CanFile = _ => true;
            ToHand(b);
            b.overlay.OnBeginDrag(Pointer(b.Outside));
            b.overlay.OnDrag(Pointer(b.Outside));
            Assert.IsFalse(b.tray.ReceiptTargetLit);
            b.overlay.OnEndDrag(Pointer(b.Outside));
            Assert.IsEmpty(b.filed);
            Assert.AreEqual(Where.Returning, b.paper.State);
            Assert.IsFalse(b.overlay.Shown);
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Tongue, b.paper.State);
        }

        [Test]
        public void OverlayClick_ForwardsClicked()
        {
            var b = Build();
            int clicks = 0;
            b.paper.Clicked += () => clicks++;
            ToHand(b);
            b.overlay.OnPointerClick(Pointer(new Vector2(300, 700)));
            Assert.AreEqual(1, clicks, "tık kâğıda");
            Assert.AreEqual(Where.Hand, b.paper.State, "anlamını köprü verir (burada yok)");
            b.paper.Interactable = false;
            b.overlay.OnPointerClick(Pointer(new Vector2(300, 700)));
            Assert.AreEqual(1, clicks, "etkileşim kapalıyken tık yok");
        }

        [Test]
        public void NoOverlay_KeepsLegacyHandPose()
        {
            var b = Build(withOverlay: false);
            Assert.IsNull(b.paper.Held);
            b.machine.Present(Id, Facts(1), false);
            var cam = b.cam.transform;
            float height = Theme.NumberOf("shiftClose.slip.sizeMm[1]", 225) * 0.001f;
            var legacy = ShiftReceiptPaper.HandPose(cam.position, cam.rotation, b.cam.fieldOfView, 0.67f, height, ShiftReceiptPaper.DefaultHandOffset,
                ShiftReceiptPaper.DefaultHandEuler);
            var hand = b.paper.HandTarget;
            Assert.Less(Vector3.Distance(legacy.position, hand.position), 1e-5f, "held boşken eski %67 pozu");
            Assert.Less(Quaternion.Angle(legacy.rotation, hand.rotation), 0.01f);
            b.paper.TakeToHand();
            b.paper.Advance(1f);
            Assert.AreEqual(Where.Hand, b.paper.State);
            Assert.IsTrue(b.visual.gameObject.activeSelf, "katman yokken dünya kâğıdı elde görünür");
            Assert.IsTrue(b.hit.enabled);
            Assert.IsFalse(b.paper.OnScreen);
        }

        // ------------------------------------------------------------------ EVRAK lambası

        [Test]
        public void TrayLamp_HeldSteady_AttentionBlinks_OffOtherwise()
        {
            var b = Build();
            Assert.AreEqual(EvrakTray.LampMode.Off, b.tray.Lamp);
            Assert.AreSame(b.lampOff, b.lamp.sharedMaterial);
            b.machine.Present(Id, Facts(1), false);
            Assert.IsFalse(ShiftReceiptMachine.HoldsSlip(b.paper), "daktilodaki fiş yakmaz");
            Assert.AreEqual(EvrakTray.LampMode.Off, b.tray.Lamp);
            b.paper.TakeToHand();
            Assert.IsTrue(ShiftReceiptMachine.HoldsSlip(b.paper), "ele gelirken");
            Assert.AreEqual(EvrakTray.LampMode.Held, b.tray.Lamp);
            Assert.IsTrue(b.tray.LampLit);
            Assert.AreSame(b.lampOn, b.lamp.sharedMaterial, "sabit yanık");
            b.paper.Advance(1f);
            Assert.AreEqual(EvrakTray.LampMode.Held, b.tray.Lamp, "elde");
            b.tray.SetAttention(true);
            Assert.AreEqual(EvrakTray.LampMode.Held, b.tray.Lamp, "fiş eldeyken bekleyen belge nabzı ezilir (sabit)");
            Assert.AreSame(b.lampOn, b.lamp.sharedMaterial);
            b.paper.PutBack();
            Assert.AreEqual(EvrakTray.LampMode.Attention, b.tray.Lamp, "fiş bırakılınca bekleyen belge nabzı");
            b.tray.SetAttention(false);
            Assert.AreEqual(EvrakTray.LampMode.Off, b.tray.Lamp);
            Assert.AreSame(b.lampOff, b.lamp.sharedMaterial);

            // Saf nabız: 1 Hz'de yarım periyot yanık
            Assert.IsTrue(EvrakTray.LampOn(EvrakTray.LampMode.Attention, 0.1f, 1f));
            Assert.IsFalse(EvrakTray.LampOn(EvrakTray.LampMode.Attention, 0.6f, 1f));
            Assert.IsTrue(EvrakTray.LampOn(EvrakTray.LampMode.Attention, 1.2f, 1f));
            Assert.IsFalse(EvrakTray.LampOn(EvrakTray.LampMode.Attention, 0.3f, 2f), "2 Hz: 0,25 s'de söner");
            foreach (float t in new[] { 0f, 0.3f, 0.6f, 0.9f }) Assert.IsTrue(EvrakTray.LampOn(EvrakTray.LampMode.Held, t, 1f), "elde sabit");
            foreach (float t in new[] { 0f, 0.3f, 0.6f, 0.9f }) Assert.IsFalse(EvrakTray.LampOn(EvrakTray.LampMode.Off, t, 1f));

            // Arşiv okuması yakmaz
            var c = Build();
            c.paper.ReadArchived(Facts(2), new Pose(c.tray.transform.position, c.tray.transform.rotation));
            c.paper.Advance(1f);
            Assert.IsFalse(ShiftReceiptMachine.HoldsSlip(c.paper));
            Assert.AreEqual(EvrakTray.LampMode.Off, c.tray.Lamp);
        }

        // ------------------------------------------------------------------ kesik çerçeve

        [Test]
        public void DropFrame_ScreenRect_MatchesTrayBox()
        {
            var b = Build();
            Assert.IsTrue(EvrakDropFrame.ScreenRect(b.cam, b.trayBox, out var r));
            var pts = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                var local = b.trayBox.center + Vector3.Scale(b.trayBox.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                pts.Add(b.cam.WorldToScreenPoint(b.trayBox.transform.TransformPoint(local)));
            }
            Assert.AreEqual(pts.Min(p => p.x), r.xMin, 1e-3f);
            Assert.AreEqual(pts.Max(p => p.x), r.xMax, 1e-3f);
            Assert.AreEqual(pts.Min(p => p.y), r.yMin, 1e-3f);
            Assert.AreEqual(pts.Max(p => p.y), r.yMax, 1e-3f);
            TestContext.WriteLine($"K6 tepsi AABB x {r.xMin:0}–{r.xMax:0}, y(üstten) {1080 - r.yMax:0}–{1080 - r.yMin:0}");
            // Ekran kâğıdı (dinlenme dikdörtgeni, en uzun hâl) bırakma hedefini örtmez. Ek 4 · E3 7a/7b: tasarımın K6'sında kâğıdın sağ kenarı
            // (588–610) bırakma çerçevesine (605) bitişik; yeni K6 kamerası ve alçak tepsiyle (K1 öncelikli) kutunun sol-arka alt köşesi
            // kâğıdın sağ kenarının ≈ 33 px altına giriyor. Ölçüt: kutunun ekran AABB'sinin ortası ve ön yüzü kâğıdın sağında, örtüşme
            // kutunun genişliğinin ≤ %10'u.
            var slip = HeldSlipOverlay.RestRectRef(HeldSlipOverlay.HandMaxPx);
            var trayDown = Rect.MinMaxRect(r.xMin, 1080 - r.yMax, r.xMax, 1080 - r.yMin);
            Assert.Greater(trayDown.center.x, slip.xMax, "tepsinin ortası kâğıdın sağında");
            float overlap = Mathf.Max(0, slip.xMax - trayDown.xMin);
            Assert.LessOrEqual(overlap, 0.1f * trayDown.width, "ekran kâğıdı tepsinin yalnız sol kenarına biner: " + overlap.ToString("0.0") + " px");
            var frontLeft = b.cam.WorldToScreenPoint(b.trayBox.transform.TransformPoint(b.trayBox.center + Vector3.Scale(b.trayBox.size * 0.5f, new Vector3(-1, 1, -1))));
            Assert.Greater(frontLeft.x, slip.xMax, "tepsinin ön sol üst köşesi kâğıdın sağında");

            b.cam.transform.rotation = Quaternion.LookRotation(-b.cam.transform.forward, Vector3.up);
            Assert.IsFalse(EvrakDropFrame.ScreenRect(b.cam, b.trayBox, out _), "kamera arkasında: yok");
            Assert.IsFalse(EvrakDropFrame.ScreenRect(b.cam, null, out _));
        }

        [Test]
        public void DropFrame_ShownOnlyWhileTargetLit()
        {
            var b = Build();
            var frameGo = Make("Evrak drop frame", b.canvas, typeof(RectTransform));
            var frameRoot = (RectTransform)frameGo.transform;
            frameRoot.anchorMin = Vector2.zero;
            frameRoot.anchorMax = Vector2.one;
            frameRoot.offsetMin = frameRoot.offsetMax = Vector2.zero;
            var frame = (RectTransform)Make("Frame", frameGo.transform, typeof(RectTransform), typeof(Image)).transform;
            var tab = (RectTransform)Make("Tab", frameGo.transform, typeof(RectTransform), typeof(Image)).transform;
            frame.gameObject.SetActive(false);
            tab.gameObject.SetActive(false);
            var drop = frameGo.AddComponent<EvrakDropFrame>();
            drop.Configure(b.tray, b.cam, frame, tab, null, b.canvas);
            drop.Refresh();
            Assert.IsFalse(drop.Shown, "hedef sönükken yok");
            Assert.IsFalse(frame.gameObject.activeSelf);

            b.tray.SetReceiptTarget(true);
            drop.Refresh();
            Assert.IsTrue(drop.Shown, "fiş tepsinin üstündeyken");
            Assert.IsTrue(frame.gameObject.activeSelf);
            Assert.IsTrue(tab.gameObject.activeSelf);
            Assert.IsTrue(EvrakDropFrame.ScreenRect(b.cam, b.trayBox, out var r));
            Assert.AreEqual(r, drop.LastRectPx);
            float pad = Theme.NumberOf("shiftClose.evrakTarget.padPx", 6);
            Assert.AreEqual(r.xMin - pad, frame.anchoredPosition.x, 0.5f, "çerçeve kutunun AABB'si + pay (x)");
            Assert.AreEqual(r.yMin - pad, frame.anchoredPosition.y, 0.5f, "(y, sol alt)");
            Assert.AreEqual(r.width + 2 * pad, frame.sizeDelta.x, 0.5f);
            Assert.AreEqual(r.height + 2 * pad, frame.sizeDelta.y, 0.5f);
            Assert.AreEqual(new Vector2(1, 0), tab.pivot, "sekme sağ alt pivotlu");
            Assert.Less(Vector2.Distance(frame.anchoredPosition + frame.sizeDelta, tab.anchoredPosition), 0.01f, "sekme çerçevenin sağ üst köşesinin üstünde");
            Color stroke = Theme.TryGet("shiftClose.evrakTarget.stroke", out var s) ? s : (Color)new Color32(0x2C, 0x4C, 0x8E, 0xFF);
            Assert.AreEqual(stroke.b, frame.GetComponent<Image>().color.b, 0.01f, "mavi kesik çizgi");

            b.tray.SetReceiptTarget(false);
            drop.Refresh();
            Assert.IsFalse(drop.Shown);
            Assert.IsFalse(frame.gameObject.activeSelf);
            drop.Preview = true;
            drop.Refresh();
            Assert.IsTrue(drop.Shown, "kare kompozisyonu için önizleme");
        }

        // ------------------------------------------------------------------ kâğıt dokusu

        /// <summary>
        /// Ek 4 · E3 7c (tasarım K6, kenar ölçümü): kâğıt 560 × 731 + her yanda 12 px pay; kenar çizgisi yok; üst kenarda 11 px tarak (diş 10,
        /// adım 14, ilk dişin başı 1,25 px; boşluklar alfa 0, gölge girmez); sert gölge α 0,45, ofset (3; 7); dış halka saydam; dilim üstü
        /// pay + tarak bandı + 1 = 24. Noktalı ve kesik çizginin desen dokuları (1/1, 3/2).
        /// </summary>
        [Test]
        public void PaperTexture_SoftRing_Comb_HardShadow()
        {
            var px = HeldSlipPaperBaker.Pixels();
            int w = HeldSlipPaperBaker.Width, h = HeldSlipPaperBaker.Height, m = HeldSlipPaperBaker.Margin;
            Assert.AreEqual(560 + 24, w);
            Assert.AreEqual(731 + 24, h);
            Assert.AreEqual(w * h, px.Length);
            Color32 At(int x, int yTop) => px[(h - 1 - yTop) * w + x];
            for (int x = 0; x < w; x += 7)
            {
                Assert.AreEqual(0, At(x, 0).a, "üst halka saydam");
                Assert.AreEqual(0, At(x, h - 1).a, "alt halka saydam");
            }
            for (int y = 0; y < h; y += 7)
            {
                Assert.AreEqual(0, At(0, y).a, "sol halka saydam");
                Assert.AreEqual(0, At(w - 1, y).a, "sağ halka saydam");
            }
            var paper = At(300, 400);
            Assert.AreEqual(255, paper.a);
            Assert.AreEqual(0xEF, paper.r, 2, "kâğıt #EFE4BC");
            Assert.AreEqual(0xE4, paper.g, 2);
            Assert.AreEqual(0xBC, paper.b, 2);
            Assert.AreEqual(paper.r, At(m, 400).r, 2, "kenar çizgisi yok (sol kenar kâğıt rengi)");
            Assert.AreEqual(255, At(m, 400).a);
            // tarak: dişler 10 px, boşluklar 4 px (adım 14), derinlik 11 px; boşlukta gölge de yok
            int depth = Mathf.CeilToInt(HeldSlipPaperBaker.CombDepth);
            Assert.AreEqual(11, depth);
            for (int k = 0; k < 39; k++)
            {
                int toothX = m + 1 + 14 * k + 5, gapX = m + 1 + 14 * k + 12;
                Assert.AreEqual(255, At(toothX, m + 3).a, "diş " + k);
                Assert.AreEqual(0, At(gapX, m + 3).a, "boşluk " + k + " saydam");
                Assert.AreEqual(0, At(gapX, m + depth - 1).a, "boşluğun dibi saydam " + k);
                Assert.AreEqual(255, At(gapX, m + depth + 1).a, "boşluğun altı kâğıt " + k);
            }
            // sert gölge: alt 7 px'te α 0,45, sağda 3 px
            Assert.AreEqual(115, At(300, m + 731 + 3).a, 2, "alt gölge α 0,45");
            Assert.AreEqual(0, At(300, m + 731 + 10).a, "gölge 7 px + bulanıklık 2'den sonra biter");
            Assert.AreEqual(115, At(m + 560 + 1, 400).a, 2, "sağ gölge");
            Assert.AreEqual(0, At(m + 560 + 6, 400).a, "sağ gölge 3 px + bulanıklık");

            var ti = AssetImporter.GetAtPath(HeldSlipPaperBaker.Path) as TextureImporter;
            if (ti == null) Assert.Ignore("held_slip_paper.png yok (HeldSlipPaperBaker.Bake koşulmadı)");
            Assert.AreEqual(TextureImporterType.Sprite, ti.textureType);
            Assert.AreEqual(HeldSlipPaperBaker.Border, ti.spriteBorder, "9 dilim kenarı");
            Assert.AreEqual(new Vector4(14, 16, 14, 24), HeldSlipPaperBaker.Border, "üst dilim: pay 12 + tarak 11 + 1");
            Assert.IsFalse(ti.mipmapEnabled);
            Assert.AreEqual(TextureWrapMode.Clamp, ti.wrapMode);
            Assert.IsTrue(ti.sRGBTexture);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(HeldSlipPaperBaker.Path);
            Assert.AreEqual(w, tex.width, "doku boyu (kalıcı üretici yeniden koştu)");
            Assert.AreEqual(h, tex.height);

            foreach (var (path, on, off) in new[] { (HeldSlipPaperBaker.DotsPath, 1, 1), (HeldSlipPaperBaker.DashesPath, 3, 2) })
            {
                var pat = HeldSlipPaperBaker.PatternPixels(on, off);
                Assert.AreEqual((on + off) * 3, pat.Length, path);
                for (int x = 0; x < on + off; x++)
                {
                    Assert.AreEqual(x < on ? 255 : 0, pat[(on + off) + x].a, path + " orta satır " + x);
                    Assert.AreEqual(0, pat[x].a, path + " alt satır saydam");
                    Assert.AreEqual(0, pat[2 * (on + off) + x].a, path + " üst satır saydam");
                }
                var pti = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.IsNotNull(pti, path);
                Assert.AreEqual(TextureWrapMode.Repeat, pti.wrapMode, path + ": Tiled");
            }
        }

        static void AssertRect(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-3f, what + " x");
            Assert.AreEqual(expected.y, actual.y, 1e-3f, what + " y");
            Assert.AreEqual(expected.width, actual.width, 1e-3f, what + " genişlik");
            Assert.AreEqual(expected.height, actual.height, 1e-3f, what + " yükseklik");
        }
    }
}
