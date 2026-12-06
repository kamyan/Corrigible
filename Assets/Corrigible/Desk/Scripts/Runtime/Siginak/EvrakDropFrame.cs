using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 K6: sürüklenen devir fişi EVRAK tepsisinin üstündeyken (<see cref="EvrakTray.ReceiptTargetLit"/>) tepsinin bırakma kutusunun
    /// ekran AABB'sinde (8 köşe, + <c>shiftClose.evrakTarget.padPx</c>) mavi kesik çerçeve ve sağ üstünde "EVRAK · BIRAK" sekmesi
    /// (<c>SiginakHud/Evrak drop frame</c>; metni <c>DeskLocText</c>). Yalnız sunum: tepsinin hedef durumunu okur, karar vermez.
    /// Renkler <c>shiftClose.evrakTarget.*</c> tokenlarından.
    /// </summary>
    public sealed class EvrakDropFrame : MonoBehaviour
    {
        [SerializeField] EvrakTray tray;
        [SerializeField] Camera view;
        [Tooltip("Kesik çerçeve (Image Tiled, ui_frame_dashed_2px_aa; sol alt çapa).")]
        [SerializeField] RectTransform frame;
        [Tooltip("Sekme (dolgu; sağ alt pivot, çerçevenin sağ üst köşesinin üstünde).")]
        [SerializeField] RectTransform tab;
        [SerializeField] TMP_Text tabText;
        [Tooltip("Ekran → tuval çevirisinin tuvali (SiginakHud kökü).")]
        [SerializeField] RectTransform canvasRect;

        bool coloured;

        public bool Shown { get; private set; }
        /// <summary>Kare kompozisyonu için (Rev6 kare çifti): tepsi hedefi yanık olmasa da gösterir. Yalnız sunum.</summary>
        public bool Preview { get; set; }
        /// <summary>Son çizilen kutu (ekran pikseli, sol alt orijin; pay hariç).</summary>
        public Rect LastRectPx { get; private set; }
        public RectTransform Frame => frame;
        public RectTransform Tab => tab;
        public TMP_Text TabText => tabText;
        public EvrakTray Tray => tray;
        public Camera View => view;

        static float Num(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        static Color Col(string key, Color fallback)
        {
            var t = SiginakTheme.Active;
            return t != null && t.TryGet(key, out var c) ? c : fallback;
        }

        /// <summary>Tek seferlik sahne script'i ve testler.</summary>
        public void Configure(EvrakTray inbox, Camera camera, RectTransform frameRect, RectTransform tabRect, TMP_Text label, RectTransform canvas)
        {
            tray = inbox; view = camera; frame = frameRect; tab = tabRect; tabText = label; canvasRect = canvas;
            coloured = false;
        }

        void Awake() => ApplyColours();

        void OnDisable() => SetShown(false);

        void LateUpdate() => Refresh();

        /// <summary>Çerçeveyi tepsinin o anki durumuna göre gösterir ya da gizler (oyunda her kare; testler doğrudan çağırır).</summary>
        public void Refresh()
        {
            Rect r = default;
            bool on = tray != null && view != null && (Preview || tray.ReceiptTargetLit)
                && ScreenRect(view, tray.ReceiptDropArea as BoxCollider, out r);
            if (on) Place(r);
            SetShown(on);
        }

        /// <summary>
        /// Kutunun 8 köşesinin ekran AABB'si (piksel, sol alt orijin). Kutu yoksa ya da bir köşe kameranın arkasındaysa false. Saf.
        /// </summary>
        public static bool ScreenRect(Camera cam, BoxCollider box, out Rect rectPx)
        {
            rectPx = default;
            if (cam == null || box == null) return false;
            var t = box.transform;
            var c = box.center;
            var h = box.size * 0.5f;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var local = c + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                var s = cam.WorldToScreenPoint(t.TransformPoint(local));
                if (s.z <= 0) return false;
                minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x);
                minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y);
            }
            rectPx = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        void Place(Rect r)
        {
            LastRectPx = r;
            ApplyColours();
            if (frame == null || canvasRect == null) return;
            float pad = Num("shiftClose.evrakTarget.padPx", 6);
            var cam = CanvasCamera();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(r.xMin, r.yMin), cam, out var a)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(r.xMax, r.yMax), cam, out var b)) return;
            var rc = canvasRect.rect;
            // tuval biriminde pay: ekran pikselinden tuval ölçeğine (CanvasScaler)
            float k = r.width > 0.01f ? (b.x - a.x) / r.width : 1f;
            float p = pad * k;
            var min = new Vector2(a.x - rc.xMin - p, a.y - rc.yMin - p);
            var size = new Vector2(b.x - a.x + 2 * p, b.y - a.y + 2 * p);
            var zero = Vector2.zero;
            if (frame.anchorMin != zero) frame.anchorMin = zero;
            if (frame.anchorMax != zero) frame.anchorMax = zero;
            if (frame.pivot != zero) frame.pivot = zero;
            if (frame.anchoredPosition != min) frame.anchoredPosition = min;
            if (frame.sizeDelta != size) frame.sizeDelta = size;

            if (tab == null) return;
            var tabPad = new Vector2(Num("shiftClose.evrakTarget.tabPadPx[0]", 8), Num("shiftClose.evrakTarget.tabPadPx[1]", 4));
            float tw = tabText != null ? tabText.preferredWidth : 80f, th = tabText != null ? tabText.preferredHeight : 16f;
            var tabSize = new Vector2(tw + 2 * tabPad.x, th + 2 * tabPad.y);
            if (tab.anchorMin != zero) tab.anchorMin = zero;
            if (tab.anchorMax != zero) tab.anchorMax = zero;
            var pivot = new Vector2(1, 0);
            if (tab.pivot != pivot) tab.pivot = pivot;
            var tabAt = new Vector2(min.x + size.x, min.y + size.y);
            if (tab.anchoredPosition != tabAt) tab.anchoredPosition = tabAt;
            if (tab.sizeDelta != tabSize) tab.sizeDelta = tabSize;
        }

        Camera CanvasCamera()
        {
            var canvas = canvasRect != null ? canvasRect.GetComponentInParent<Canvas>() : null;
            return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        }

        void ApplyColours()
        {
            if (coloured) return;
            coloured = true;
            var stroke = Col("shiftClose.evrakTarget.stroke", new Color32(0x2C, 0x4C, 0x8E, 0xFF));
            stroke.a *= Num("shiftClose.evrakTarget.strokeAlpha", 1f);
            if (frame != null && frame.TryGetComponent<Graphic>(out var g)) g.color = stroke;
            if (tab != null && tab.TryGetComponent<Graphic>(out var fill)) fill.color = Col("shiftClose.evrakTarget.tabFill", new Color32(0x2C, 0x4C, 0x8E, 0xFF));
            if (tabText != null)
            {
                tabText.color = Col("shiftClose.evrakTarget.tabText", new Color32(0xF4, 0xEC, 0xD8, 0xFF));
                tabText.fontSize = Num("shiftClose.evrakTarget.tabEm", 14);
            }
        }

        void SetShown(bool on)
        {
            Shown = on;
            if (frame != null && frame.gameObject.activeSelf != on) frame.gameObject.SetActive(on);
            if (tab != null && tab.gameObject.activeSelf != on) tab.gameObject.SetActive(on);
        }
    }
}
