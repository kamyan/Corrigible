using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Where = Corrigible.Desk.ShiftReceiptPaper.Where;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 K6 ekran kâğıdının Play yardımcıları (<see cref="HeldSlipPlayTests"/> ve <see cref="ShiftClosePlayTests"/>): katman, kesik çerçeve,
    /// elde gösterim iddiası ve katman üzerinden (kâğıdın 9 dilimli dokusuna) tık ve sürükleme. Olaylar EventSystem'in sırasıyla, işleyici
    /// hiyerarşide yukarı aranarak (<c>ExecuteEvents.GetEventHandler</c>) gönderilir.
    /// </summary>
    public static class HeldSlipPlayKit
    {
        public static HeldSlipOverlay Overlay => ShiftPlayKit.Paper != null ? ShiftPlayKit.Paper.Held : null;
        public static EvrakDropFrame Frame => BoardPlayKit.Find<EvrakDropFrame>();
        /// <summary>CanvasScaler yüksekliğe eşler: ekran pikseli / 1080p referans pikseli.</summary>
        public static float Scale => Screen.height / 1080f;

        /// <summary>Katmanın kök dikdörtgeni ekran pikselinde (dönükse AABB; sol alt orijin).</summary>
        public static Rect RootScreenRect()
        {
            var corners = new Vector3[4];
            Overlay.Root.GetWorldCorners(corners);   // Screen Space Overlay: dünya = ekran pikseli
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        /// <summary>Kâğıdın dokusunun (ışın hedefi) ekrandaki merkezi.</summary>
        public static Vector2 PaperCentre()
        {
            var corners = new Vector3[4];
            Overlay.PaperImage.rectTransform.GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        /// <summary>
        /// Ekran kâğıdı gösteriliyor: kök 1080p referansında handAtPx sol üstte, handPx genişliğinde, en az handPx yüksekliğinde (± 1 px), handRotDeg dönük;
        /// dünya görünüşü ve kâğıdın çarpıştırıcısı kapalı; EVRAK lambası canlı fişte sabit yanık, arşiv fişinde sönük.
        /// </summary>
        public static void AssertOnScreen(string what)
        {
            var paper = ShiftPlayKit.Paper;
            var o = Overlay;
            Assert.IsNotNull(o, what + ": Physical receipt.held bağlı (Rev6A3K6DevirOnce.Run2)");
            Assert.IsTrue(o.Shown, what + ": ekran kâğıdı gösteriliyor (" + paper.State + ")");
            Assert.IsTrue(paper.OnScreen, what + ": kâğıt ekran kâğıdında");
            Assert.IsFalse(o.Dragging, what + ": sürüklenmiyor");
            var root = o.Root;
            Assert.IsTrue(root.gameObject.activeInHierarchy, what + ": kök açık");
            // Ek 4 · E3 7c (tasarım K6, kenar ölçümü): handAtPx (27,6; 33,4), handPx 560 × 731 (en çok handMaxPx 987), handRotDeg 1,8°
            var at = HeldSlipOverlay.HandAtPx; var hand = HeldSlipOverlay.HandPx;
            Assert.AreEqual(at.x, root.anchoredPosition.x, 1f, what + ": sol (" + at.x + " px)");
            Assert.AreEqual(-at.y, root.anchoredPosition.y, 1f, what + ": üst (" + at.y + " px)");
            Assert.AreEqual(hand.x, root.sizeDelta.x, 1f, what + ": genişlik " + hand.x + " px");
            Assert.GreaterOrEqual(root.sizeDelta.y, hand.y - 1f, what + ": yükseklik ≥ " + hand.y + " px");
            Assert.LessOrEqual(root.sizeDelta.y, HeldSlipOverlay.HandMaxPx + 1f, what + ": yükseklik ≤ handMaxPx");
            Assert.AreEqual(HeldSlipOverlay.RotationDeg, Mathf.DeltaAngle(0, root.localEulerAngles.z), 0.01f, what + ": handRotDeg dönük");
            var rect = RootScreenRect();
            Assert.AreEqual(at.x * Scale, rect.xMin, 1f + at.x * Scale * 0.01f + root.sizeDelta.y * Scale * 0.035f, what + ": ekranda sol kenar");
            Assert.LessOrEqual(Screen.height - rect.yMax, (at.y + 1) * Scale, what + ": ekranda üst kenar");
            var visual = ShiftPlayKit.Get<GameObject>(paper, "worldVisual");
            Assert.IsNotNull(visual);
            Assert.IsFalse(visual.activeSelf, what + ": dünya görünüşü kapalı");
            var hit = ShiftPlayKit.Get<Collider>(paper, "hitArea");
            Assert.IsFalse(hit.enabled, what + ": dünya kâğıdının çarpıştırıcısı kapalı");
            var expected = paper.ReadOnly ? EvrakTray.LampMode.Off : EvrakTray.LampMode.Held;
            Assert.AreEqual(expected, ShiftPlayKit.Tray.Lamp, what + ": EVRAK lambası");
        }

        static GameObject Handler<T>() where T : IEventSystemHandler => ExecuteEvents.GetEventHandler<T>(Overlay.PaperImage.gameObject);

        /// <summary>Ekran kâğıdına sürüklemesiz sol tık (dokuya; işleyici katman).</summary>
        public static void ClickHeld()
        {
            var go = Handler<IPointerClickHandler>();
            Assert.IsNotNull(go, "ekran kâğıdının tık işleyicisi");
            var ped = BoardPlayKit.Pointer(Overlay.PaperImage.gameObject, PaperCentre());
            ExecuteEvents.ExecuteHierarchy(Overlay.PaperImage.gameObject, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.ExecuteHierarchy(Overlay.PaperImage.gameObject, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(Overlay.PaperImage.gameObject, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.ExecuteHierarchy(Overlay.PaperImage.gameObject, ped, ExecuteEvents.pointerExitHandler);
        }

        /// <summary>
        /// Ekran kâğıdını sürükler (<see cref="ShiftPlayKit.DragSlip"/>'in sırası; olaylar katmana, katman kâğıda iletir): dokunun
        /// merkezinden <paramref name="legs"/> noktalarına, her biri <paramref name="framesPerLeg"/> karede; sonda <paramref name="holdFrames"/>
        /// kare bekler ve bırakır. <paramref name="onFrame"/> her karede (o anki bacak ve imleç) çağrılır.
        /// </summary>
        public static IEnumerator DragHeld(IReadOnlyList<Vector2> legs, int framesPerLeg, int holdFrames, Action<int, Vector2> onFrame = null, float holdSeconds = 0)
        {
            var source = Overlay.PaperImage.gameObject;
            var go = Handler<IDragHandler>();
            Assert.IsNotNull(go, "ekran kâğıdının sürükleme işleyicisi");
            var from = PaperCentre();
            var ped = BoardPlayKit.Pointer(source, from);
            ExecuteEvents.ExecuteHierarchy(source, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.ExecuteHierarchy(source, ped, ExecuteEvents.pointerDownHandler);
            ped.pointerDrag = go;
            ExecuteEvents.Execute(go, ped, ExecuteEvents.initializePotentialDrag);
            yield return null;
            BoardPlayKit.TrackFrame();
            framesPerLeg = Mathf.Max(1, framesPerLeg);
            var last = from;
            bool begun = false;
            for (int leg = 0; leg < legs.Count; leg++)
            {
                for (int i = 1; i <= framesPerLeg; i++)
                {
                    var p = Vector2.Lerp(last, legs[leg], i / (float)framesPerLeg);
                    ped.delta = p - ped.position;
                    ped.position = p;
                    if (!begun)
                    {
                        begun = true;
                        ped.dragging = true;
                        ped.eligibleForClick = false;
                        ExecuteEvents.Execute(go, ped, ExecuteEvents.beginDragHandler);
                    }
                    ExecuteEvents.Execute(go, ped, ExecuteEvents.dragHandler);
                    yield return null;
                    BoardPlayKit.TrackFrame();
                    onFrame?.Invoke(leg, p);
                }
                last = legs[leg];
            }
            // Tutma: en az holdFrames kare ve (verildiyse) en az holdSeconds gerçek süre (oyun karesi Editor'de çok kısa olabilir)
            float holdUntil = Time.unscaledTime + holdSeconds;
            for (int i = 0; i < holdFrames || Time.unscaledTime < holdUntil; i++)
            {
                ped.delta = Vector2.zero;
                ExecuteEvents.Execute(go, ped, ExecuteEvents.dragHandler);
                yield return null;
                BoardPlayKit.TrackFrame();
                onFrame?.Invoke(legs.Count, ped.position);
            }
            ped.delta = Vector2.zero;
            ExecuteEvents.ExecuteHierarchy(source, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.endDragHandler);
            ped.dragging = false;
            ped.pointerDrag = null;
            ExecuteEvents.ExecuteHierarchy(source, ped, ExecuteEvents.pointerExitHandler);
        }

        /// <summary>Dünya noktalarının K6 kamerasındaki ekran AABB'si (piksel, sol alt orijin).</summary>
        public static Rect ScreenBounds(IEnumerable<Vector3> world)
        {
            var cam = ShiftPlayKit.Cam;
            var pts = world.Select(w => cam.WorldToScreenPoint(w)).ToList();
            return Rect.MinMaxRect(pts.Min(p => p.x), pts.Min(p => p.y), pts.Max(p => p.x), pts.Max(p => p.y));
        }

        public static IEnumerable<Vector3> BoxCorners(BoxCollider box)
        {
            for (int i = 0; i < 8; i++)
                yield return box.transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
        }
    }

    /// <summary>
    /// Rev6 K6 (3.13) DeskGame'de Play: elde ekran kâğıdı sol üstte, şalteri, tepsiyi ve plakayı örtmez; ekran kâğıdı sürüklenince %45'e
    /// küçülüp imleci izler, tepsinin üstünde mavi kesik çerçeve ve "EVRAK · BIRAK" sekmesi; bırakış bugünkü dosyalamayı yapar (gün tam bir
    /// kez); dışarı bırakış ve tık fişi daktiloya döndürür (komut yok); dil değişince ekran kâğıdı yeniden yazılır; arşiv fişi ekran
    /// kâğıdında salt okunur. Kapanışın karar akışı (<see cref="SiginakShiftClose"/>) ve makinenin dosyalama yolu değişmez.
    /// </summary>
    public sealed class HeldSlipPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (DeskLoc.Instance.Lang != DeskLang.Tr) DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return ShiftPlayKit.End();
        }

        static IEnumerator ToHand()
        {
            yield return ShiftPlayKit.Begin();
            yield return ShiftPlayKit.PrintToTongue();
            yield return ShiftPlayKit.TakeToHand();
            yield return BoardPlayKit.WaitSeconds(0.25f);   // belirme (motion.shiftClose.slipShowS 0,12 s) bitsin
        }

        [UnityTest]
        public IEnumerator Hand_ScreenSlip_TopLeft_TrayAndSwitchClear()
        {
            yield return ToHand();
            HeldSlipPlayKit.AssertOnScreen("elde");
            var slip = HeldSlipPlayKit.RootScreenRect();
            var sw = ShiftPlayKit.Switch;
            var model = sw.GetComponentsInChildren<Rev3Model>(true).First(m => m.ModelName == "ShiftSwitch");
            var b = model.ManifestBounds;
            var switchCorners = Enumerable.Range(0, 8).Select(i => model.transform.TransformPoint(b.center + Vector3.Scale(b.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            var regions = new List<(string, Rect)>
            {
                ("şalter", HeldSlipPlayKit.ScreenBounds(switchCorners)),
            };
            // Ek 4 · E3 7a/7b: alçak tepsi K1 öncelikli; yeni K6'da EVRAK kutusunun sol-arka alt köşesi kâğıdın sağ kenarının altına girer (tasarımda
            // da kâğıt ile bırakma çerçevesi bitişik). Ölçüt: kutunun ekran AABB'sinin ortası kâğıdın sağında, örtüşme kutu genişliğinin ≤ %15'i
            // (kâğıdın dönük kenarı AABB'yle ölçülür).
            var trayRect = HeldSlipPlayKit.ScreenBounds(HeldSlipPlayKit.BoxCorners((BoxCollider)ShiftPlayKit.DropArea));
            Assert.Greater(trayRect.center.x, slip.xMax, "EVRAK kutusunun ortası kâğıdın sağında: " + trayRect + " / " + slip);
            Assert.LessOrEqual(Mathf.Max(0, slip.xMax - trayRect.xMin), 0.15f * trayRect.width, "EVRAK kutusunun yalnız sol kenarı kâğıdın altında: " + trayRect + " / " + slip);
            foreach (var t in new[] { model.Slot("TXT_Plate").Text, ShiftPlayKit.Get<TMP_Text>(ShiftPlayKit.Plate, "line2") })
            {
                var corners = new Vector3[4];
                t.rectTransform.GetWorldCorners(corners);
                regions.Add(("plaka " + t.name, HeldSlipPlayKit.ScreenBounds(corners)));
            }
            foreach (var (what, r) in regions)
                Assert.IsFalse(r.Overlaps(slip), what + " ekran kâğıdıyla örtüşüyor: " + r + " / " + slip);

            var face = HeldSlipPlayKit.Overlay.Face;
            Assert.IsNotNull(face.Facts, "ekran kâğıdı canlı fişin verisiyle bağlı");
            Assert.AreEqual(ShiftPlayKit.Sim.Board.ReceiptId, face.Facts.receiptId);
            Assert.AreEqual("GÖREVLER", face.DutiesLabel.text);
            Assert.AreEqual("İYİLEŞME", face.HealingLabel.text);
            Assert.AreEqual("ERZAK", face.RationsLabel.text);
            if (face.Warnings.Count > 0) Assert.AreEqual("UYARILAR", face.WarningsLabel.text);
            Assert.IsFalse(face.Overflowing, "ekran kâğıdı taşmaz");
            foreach (var t in face.NameTexts)
                Assert.GreaterOrEqual(t.fontSize * t.rectTransform.lossyScale.x / HeldSlipPlayKit.Scale, 17.9f, t.name + ": ad ≥ 18 px");
        }

        [UnityTest]
        public IEnumerator Hand_DragOverlay_ToTray_ShowsFrame_FilesOneDay()
        {
            yield return ToHand();
            var close = ShiftPlayKit.Close;
            var tray = ShiftPlayKit.Tray;
            var frame = HeldSlipPlayKit.Frame;
            Assert.IsNotNull(frame, "Evrak drop frame");
            var overlay = HeldSlipPlayKit.Overlay;
            int day = ShiftPlayKit.Sim.S.Day;
            var target = ShiftPlayKit.TrayScreen();
            float minScale = 1;
            bool framed = false;
            var problems = new List<string>();
            // Küçülme motion.shiftClose.slipPickS (0,1 s) sürer: tepsinin üstünde en az 0,3 s tutulur
            yield return HeldSlipPlayKit.DragHeld(new[] { target }, 8, 2, holdSeconds: 0.3f, onFrame: (leg, pointer) =>
            {
                minScale = Mathf.Min(minScale, overlay.Scale);
                if (!overlay.Shown) problems.Add("sürüklerken ekran kâğıdı gizli");
                // imleç dokunun üstünde kalır (tutulan nokta imlecin altında)
                var corners = new Vector3[4];
                overlay.PaperImage.rectTransform.GetWorldCorners(corners);
                var paperRect = Rect.MinMaxRect(corners.Min(c => c.x) - 2, corners.Min(c => c.y) - 2, corners.Max(c => c.x) + 2, corners.Max(c => c.y) + 2);
                if (!paperRect.Contains(pointer)) problems.Add("kâğıt imleci izlemiyor: " + pointer + " / " + paperRect);
                if (tray.ReceiptTargetLit)
                {
                    if (!frame.Shown) problems.Add("tepsinin üstünde çerçeve yok");
                    else
                    {
                        framed = true;
                        Assert.IsTrue(EvrakDropFrame.ScreenRect(ShiftPlayKit.Cam, (BoxCollider)ShiftPlayKit.DropArea, out var r));
                        if (Mathf.Abs(r.xMin - frame.LastRectPx.xMin) > 2 || Mathf.Abs(r.yMax - frame.LastRectPx.yMax) > 2) problems.Add("çerçeve kutunun AABB'si değil");
                        if (frame.TabText != null && frame.TabText.text != "EVRAK · BIRAK") problems.Add("sekme metni '" + frame.TabText.text + "'");
                    }
                }
                else if (frame.Shown) problems.Add("tepsi dışında çerçeve görünüyor");
            });
            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct()));
            Assert.IsTrue(framed, "tepsinin üstünde kesik çerçeve göründü");
            Assert.AreEqual(ShiftPlayKit.TokenOr("shiftClose.slip.dragScale", 0.45f), minScale, 0.02f, "ekran kâğıdı dragScale'e küçüldü");
            Assert.IsTrue(close.Filing, "EVRAK'a bırakılan fiş dosyalanır");
            Assert.IsFalse(overlay.Shown, "bırakışta ekran kâğıdı kalkar");
            yield return ShiftPlayKit.WatchUntil(null, () => !close.Filing && !ShiftPlayKit.Switch.Moving, 3, "dosyalama bitmedi");
            Assert.AreEqual(day + 1, ShiftPlayKit.Sim.S.Day, "gün tam bir kez");
            yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(frame.Shown, "çerçeve söndü");
            Assert.AreEqual(EvrakTray.LampMode.Off, tray.Lamp, "lamba söndü");
        }

        [UnityTest]
        public IEnumerator Hand_DragOverlay_Outside_NoFrame_ReturnsToTongue()
        {
            yield return ToHand();
            var frame = HeldSlipPlayKit.Frame;
            var paper = ShiftPlayKit.Paper;
            var mark = ShiftPlayKit.Mark();
            int day = ShiftPlayKit.Sim.S.Day;
            var outside = ShiftPlayKit.OutsidePoint(HeldSlipPlayKit.PaperCentre(), 8);
            bool everShown = false;
            yield return HeldSlipPlayKit.DragHeld(new[] { outside }, 8, 2, (leg, pointer) => everShown |= frame.Shown);
            Assert.IsFalse(everShown, "tepsi dışında çerçeve hiç görünmez");
            Assert.That(paper.State == Where.Returning || paper.State == Where.Tongue, "dışarı bırakılan fiş daktiloya döner (" + paper.State + ")");
            yield return BoardPlayKit.WaitFor(() => paper.State == Where.Tongue, 2, "fiş dile dönmedi");
            Assert.AreEqual(day, ShiftPlayKit.Sim.S.Day, "gün aynı");
            ShiftPlayKit.AssertUnchanged(mark, "dışarı bırakış");
            Assert.IsFalse(HeldSlipPlayKit.Overlay.Shown);
        }

        [UnityTest]
        public IEnumerator Hand_ClickOverlay_PutsBack_ThenK1()
        {
            yield return ToHand();
            var paper = ShiftPlayKit.Paper;
            var mark = ShiftPlayKit.Mark();
            HeldSlipPlayKit.ClickHeld();
            Assert.That(paper.State == Where.Returning || paper.State == Where.Tongue, "ekran kâğıdına tık fişi daktiloya döndürür (" + paper.State + ")");
            Assert.IsFalse(HeldSlipPlayKit.Overlay.Shown, "ekran kâğıdı kalktı");
            yield return BoardPlayKit.WaitFor(() => paper.State == Where.Tongue, 2, "fiş dile dönmedi");
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk);
            ShiftPlayKit.AssertUnchanged(mark, "ekran kâğıdına tık");
        }

        [UnityTest]
        public IEnumerator Hand_EnglishSwitch_RewritesOverlay()
        {
            yield return ToHand();
            var face = HeldSlipPlayKit.Overlay.Face;
            Assert.AreEqual("GÖREVLER", face.DutiesLabel.text);
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual("DUTIES", face.DutiesLabel.text, "GÖREVLER@@slip");
            Assert.AreEqual("RATIONS", face.RationsLabel.text);
            HeldSlipPlayKit.AssertOnScreen("EN elde");
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual("GÖREVLER", face.DutiesLabel.text, "TR'ye dönüş");
        }

        [UnityTest]
        public IEnumerator EvrakRead_ArchivedOnScreen_NotDraggable()
        {
            yield return ShiftPlayKit.Begin();
            yield return ShiftPlayKit.PrintToTongue();
            yield return ShiftPlayKit.FileOnEvrak();
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk);
            var paper = ShiftPlayKit.Paper;
            BoardPlayKit.Click(ShiftPlayKit.TrayTarget.gameObject);
            Assert.IsTrue(paper.ReadOnly, "EVRAK'a tık son fişi salt okunur açar");
            Assert.IsFalse(HeldSlipPlayKit.Overlay.Shown, "hareket sürerken dünya kâğıdı");
            yield return BoardPlayKit.WaitFor(() => HeldSlipPlayKit.Overlay.Shown, 2, "arşiv fişi ekran kâğıdında görünmedi");
            yield return BoardPlayKit.Frames(2);
            HeldSlipPlayKit.AssertOnScreen("arşiv");
            var mark = ShiftPlayKit.Mark();
            yield return HeldSlipPlayKit.DragHeld(new[] { ShiftPlayKit.TrayScreen() }, 6, 1);
            Assert.AreEqual(Where.Reading, paper.State, "arşiv fişi sürüklenmez");
            Assert.IsFalse(ShiftPlayKit.Close.Filing);
            ShiftPlayKit.AssertUnchanged(mark, "arşiv fişini sürükleme");
            HeldSlipPlayKit.ClickHeld();
            yield return BoardPlayKit.WaitFor(() => paper.State == Where.Hidden, 2, "arşiv fişi tepsiye dönmedi (" + paper.State + ")");
            Assert.IsFalse(HeldSlipPlayKit.Overlay.Shown);
        }
    }
}
