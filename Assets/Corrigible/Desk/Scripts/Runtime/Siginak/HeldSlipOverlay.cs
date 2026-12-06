using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 K6: elde tutulan devir fişinin ekran kâğıdı (<c>SiginakHud/Held slip</c>). Fiş elde (Hand), arşivden okunurken (varışta) ve
    /// sürüklenirken dünya kâğıdı gizlenir, bu katman 1080p referansında sol üstte (<c>shiftClose.slip.handAtPx</c>, 580 px genişlik,
    /// 1,5° dönük) dik bir kâğıt gösterir; yüzü <see cref="HandoverSlipFace"/> (<c>HeldSlipFace</c> prefab örneği, ölçek 4,8) yazar,
    /// içerik sığmazsa kâğıt <c>handMaxPx</c>'e dek aşağı uzar. Sürüklerken kâğıt <c>dragScale</c>'e küçülüp imleci izler.
    /// <para>
    /// Karar vermez: tık ve sürükleme olaylarını kâğıdın (<see cref="ShiftReceiptPaper"/>) işleyicilerine iletir; tıkın, Esc'in ve sağ
    /// tıkın anlamını köprü (<c>SiginakShiftClose</c>), bırakışın kabulünü <see cref="ShiftReceiptMachine"/> verir. Gösterilip
    /// gizlenmesini kâğıt yazar (<see cref="SetShown"/>). Kâğıttan (100) sonra koşar.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class HeldSlipOverlay : MonoBehaviour, IPointerClickHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] ShiftReceiptPaper paper;
        [Tooltip("Ekran kâğıdının kökü (sol üst pivot; gizliyken kapalı).")]
        [SerializeField] RectTransform root;
        [SerializeField] CanvasGroup group;
        [Tooltip("9 dilimli kâğıt (gölge payı 12 px; ışın hedefi bu).")]
        [SerializeField] Image paperImage;
        [Tooltip("Ekran yüzü (HeldSlipFace prefab örneği).")]
        [SerializeField] HandoverSlipFace face;
        [Tooltip("Ekran → tuval çevirisinin tuvali (SiginakHud kökü).")]
        [SerializeField] RectTransform canvasRect;

        const float ShowScale = 0.96f;

        bool shown, dragging, grabSet;
        float showT, scale = 1f;
        Vector2 grab;

        public bool Shown => shown;
        public HandoverSlipFace Face => face;
        public RectTransform Root => root;
        public Image PaperImage => paperImage;
        public ShiftReceiptPaper Paper => paper;
        public CanvasGroup Group => group;
        /// <summary>Sürükleme kipinde (kâğıt imleci izliyor).</summary>
        public bool Dragging => dragging;
        /// <summary>Kökün şu anki ölçeği (sürüklerken <see cref="DragScale"/>'e iner).</summary>
        public float Scale => scale;

        // ------------------------------------------------------------------ tema

        static float Num(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        /// <summary>Kâğıdın 1080p referans boyu (px): genişlik ve en az yükseklik.</summary>
        public static Vector2 HandPx => new Vector2(Num("shiftClose.slip.handPx[0]", 580), Num("shiftClose.slip.handPx[1]", 740));
        /// <summary>Sol üst köşe (referans px; ekranın sol üstünden, y aşağı).</summary>
        public static Vector2 HandAtPx => new Vector2(Num("shiftClose.slip.handAtPx[0]", 30), Num("shiftClose.slip.handAtPx[1]", 20));
        /// <summary>En kötü fişte uzayabileceği yükseklik (referans px).</summary>
        public static float HandMaxPx => Num("shiftClose.slip.handMaxPx", 1000);
        /// <summary>Düzlem içi dönüş (derece; uGUI z+, saat yönünün tersi).</summary>
        public static float RotationDeg => Num("shiftClose.slip.handRotDeg", 1.5f);
        /// <summary>Sürüklerken ölçek.</summary>
        public static float DragScale => Mathf.Clamp(Num("shiftClose.slip.dragScale", 0.45f), 0.05f, 1f);
        static float ShowS => Num("motion.shiftClose.slipShowS", 0.12f);
        static float PickS => Num("motion.shiftClose.slipPickS", 0.1f);

        /// <summary>Kâğıdın referans yüksekliği (px): yüzün son yerleşiminden, [handPx.y, handMaxPx] aralığında.</summary>
        public float HeightRefPx
        {
            get
            {
                float min = HandPx.y, max = Mathf.Max(min, HandMaxPx);
                float h = face != null && face.HeightMm > 0 ? face.HeightMm * HandoverSlipMetrics.PxPerMm : min;
                return Mathf.Clamp(h, min, max);
            }
        }

        // ------------------------------------------------------------------ saf yardımcılar

        /// <summary>Dinlenme dikdörtgeni (1920 × 1080 referans px; sol üst köşe, y aşağı).</summary>
        public static Rect RestRectRef(float heightRefPx) => new Rect(HandAtPx.x, HandAtPx.y, HandPx.x, heightRefPx);

        /// <summary>Dinlenme dikdörtgeni ekran pikselinde (sol alt orijin): CanvasScaler yüksekliğe eşler (s = ekran yüksekliği / 1080).</summary>
        public Rect RestRectPx(float screenW, float screenH)
        {
            var r = RestRectRef(HeightRefPx);
            float s = screenH / 1080f;
            return new Rect(r.x * s, screenH - (r.y + r.height) * s, r.width * s, r.height * s);
        }

        /// <summary>
        /// Dünya kâğıdının el çapası: <paramref name="rectPx"/> dikdörtgeninin merkezinin altında, genişliği ekran kâğıdınınkine eşit
        /// olacak uzaklıkta (piksel odak uzaklığından), yüzü kameraya dönük, düzlem içinde <paramref name="rotDeg"/>. Lens kaydırması yok
        /// sayılır (K6'da 0). Saf.
        /// </summary>
        public static Pose AnchorPose(Vector3 camPos, Quaternion camRot, float fovV, float screenW, float screenH, Rect rectPx, float slipWidthM, float rotDeg)
        {
            float f = screenH * 0.5f / Mathf.Tan(Mathf.Clamp(fovV, 1, 179) * 0.5f * Mathf.Deg2Rad);   // piksel odak uzaklığı
            float d = slipWidthM * f / Mathf.Max(1f, rectPx.width);                                    // genişlik ekran kâğıdınınkine eşit
            var c = rectPx.center;
            var local = new Vector3((c.x - screenW * 0.5f) / f * d, (c.y - screenH * 0.5f) / f * d, d);
            return new Pose(camPos + camRot * local, camRot * Quaternion.Euler(0, 0, rotDeg));
        }

        // ------------------------------------------------------------------ kurulum ve yaşam döngüsü

        /// <summary>Tek seferlik sahne script'i ve testler.</summary>
        public void Configure(ShiftReceiptPaper slip, RectTransform slipRoot, CanvasGroup canvasGroup, Image paperGraphic, HandoverSlipFace slipFace, RectTransform canvas)
        {
            paper = slip; root = slipRoot; group = canvasGroup; paperImage = paperGraphic; face = slipFace; canvasRect = canvas;
        }

        /// <summary>Ekran yüzünü bağlar (gizliyken de; açılınca yerleşir).</summary>
        public void Bind(HandoverSlipFacts f)
        {
            if (face) face.Bind(f);
        }

        /// <summary>Kâğıt yazar: elde göster ya da gizle. Açılışta belirme yeniden başlar.</summary>
        public void SetShown(bool on)
        {
            shown = on;
            if (root != null && root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
            if (!on) { dragging = false; grabSet = false; scale = 1f; return; }
            showT = 0;
            dragging = false;
            grabSet = false;
            scale = 1f;
            if (face) face.EnsureLaidOut();
            Layout(0);
        }

        void LateUpdate()
        {
            if (shown) Layout(Time.unscaledDeltaTime);
        }

        void OnDisable()
        {
            dragging = false;
            grabSet = false;
        }

        /// <summary>Kökü yerleştirir (oyunda her kare; EditMode testleri doğrudan çağırır).</summary>
        public void Layout(float dt)
        {
            if (root == null) return;
            if (face) face.EnsureLaidOut();
            var hand = HandPx;
            var size = new Vector2(hand.x, HeightRefPx);
            var corner = new Vector2(0, 1);
            if (root.anchorMin != corner) root.anchorMin = corner;
            if (root.anchorMax != corner) root.anchorMax = corner;
            if (root.pivot != corner) root.pivot = corner;
            if (root.sizeDelta != size) root.sizeDelta = size;

            bool drag = paper != null && paper.IsDragging;
            if (drag)
            {
                if (!dragging)
                {
                    dragging = true;
                    if (!grabSet) grab = new Vector2(size.x * 0.5f, -size.y * 0.5f);   // dünyadan (dilden) başlayan sürükleme: ortadan
                }
                float pick = PickS;
                scale = pick > 0 ? Mathf.MoveTowards(scale, DragScale, (1f - DragScale) * Mathf.Max(0, dt) / pick) : DragScale;
                var at = root.anchoredPosition;
                if (canvasRect != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, paper.DragScreen, null, out var local))
                {
                    // tuvalin sol üstüne göre (kökün çapası tuvalin sol üstü)
                    var r = canvasRect.rect;
                    var fromTopLeft = new Vector2(local.x - r.xMin, local.y - r.yMax);
                    at = fromTopLeft - grab * scale;
                }
                if (root.anchoredPosition != at) root.anchoredPosition = at;
                if (root.localRotation != Quaternion.identity) root.localRotation = Quaternion.identity;
                SetScale(scale);
                if (group != null) { if (group.alpha != 1f) group.alpha = 1f; if (group.blocksRaycasts) group.blocksRaycasts = false; }
                return;
            }
            if (dragging)
            {
                dragging = false;
                grabSet = false;
                scale = 1f;
            }

            var rest = new Vector2(HandAtPx.x, -HandAtPx.y);
            if (root.anchoredPosition != rest) root.anchoredPosition = rest;
            var rot = Quaternion.Euler(0, 0, RotationDeg);
            if (root.localRotation != rot) root.localRotation = rot;
            showT += Mathf.Max(0, dt);
            float s = ShowS;
            float alpha = s > 0 ? Mathf.Clamp01(showT / s) : 1f;
            SetScale(Mathf.Lerp(ShowScale, 1f, alpha));
            if (group != null) { if (group.alpha != alpha) group.alpha = alpha; if (!group.blocksRaycasts) group.blocksRaycasts = true; }
        }

        /// <summary>Ölçek değişmediyse dokunmaz (tuval her kare yeniden kurulmasın).</summary>
        void SetScale(float k)
        {
            var v = new Vector3(k, k, 1f);
            if (root.localScale != v) root.localScale = v;
        }

        // ------------------------------------------------------------------ girdi (kâğıda iletilir)

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            if (e != null) e.useDragThreshold = true;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (paper) paper.OnPointerClick(e);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e != null && root != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, null, out var local))
            {
                // kökün pivotu sol üst: yerel nokta tutma noktasıdır (x sağa, y yukarı; aşağısı eksi)
                grab = local;
                grabSet = true;
            }
            if (paper) paper.OnBeginDrag(e);
            if (paper == null || !paper.IsDragging) grabSet = false;
        }

        public void OnDrag(PointerEventData e)
        {
            if (paper) paper.OnDrag(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (paper) paper.OnEndDrag(e);
        }
    }
}
