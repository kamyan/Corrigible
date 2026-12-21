using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rehberin sığınak turu (Docs/OGRETICI-TASARIMI.md Ö-K8, 21 Aralık 2026): kamera yerinde durur, ekran kararır, yalnız anlatılan
    /// bölüm aydınlık kalır. Dört karartma paneli deliğin çevresini örter; tam ekran görünmez engel tıklamayı ve üzerine gelmeyi yutar
    /// (rehberin notu ve işaretçisi bu nesneden sonra çizilir, ANLADIM üstte kalır). Yalnız sunum: oyunun durumunu okumaz, değiştirmez.
    /// </summary>
    public sealed class TutorialSpotlightView : MonoBehaviour
    {
        [Tooltip("Tam ekran kök (gerilmiş RectTransform); delik bu dikdörtgenin yerelinde kurulur.")]
        [SerializeField] RectTransform frame;
        [SerializeField] CanvasGroup group;
        [Tooltip("Deliğin üstü, altı, solu ve sağı (karartma rengi; tıklamayı almazlar).")]
        [SerializeField] Image top, bottom, left, right;
        [Tooltip("Tam ekran, saydam: tur sürerken masanın tıklamalarını ve üzerine gelmesini yutar.")]
        [SerializeField] Image blocker;
        [Tooltip("Deliğin hedefin ekran dikdörtgeninden taşması (tuval pikseli).")]
        [SerializeField, Min(0)] float padding = 16;
        [Tooltip("Kararma ve açılma süresi (s).")]
        [SerializeField, Min(0.01f)] float fadeSeconds = 0.25f;

        bool visible, placed;
        Rect hole;
        float alpha;

        /// <summary>Tur açık mı (kararma hedefi; solma sürerken de true).</summary>
        public bool Visible => visible;
        /// <summary>Aydınlık kalan dikdörtgen (ekran pikseli, sol alt başlangıç; dolgu hariç).</summary>
        public Rect Hole => hole;
        /// <summary>Kararmanın şu anki görünürlüğü (0 kapalı, 1 tam).</summary>
        public float Alpha => alpha;

        void Awake()
        {
            alpha = 0;
            Apply();
        }

        /// <summary>Ekranı karartır; <paramref name="screenRect"/> (ekran pikseli) aydınlık kalır.</summary>
        public void Show(Rect screenRect)
        {
            hole = screenRect;
            visible = true;
            Layout();
        }

        /// <summary>Kararma kalkar (solarak); engel hemen kalkar.</summary>
        public void Hide()
        {
            visible = false;
            if (group != null) group.blocksRaycasts = false;
        }

        void Update()
        {
            float goal = visible ? 1 : 0;
            if (!Mathf.Approximately(alpha, goal)) alpha = Mathf.MoveTowards(alpha, goal, Time.unscaledDeltaTime / fadeSeconds);
            Apply();
            if (visible) Layout();
        }

        void Apply()
        {
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = visible;
            group.interactable = false;
        }

        /// <summary>Deliği ekran dikdörtgeninden tuvalin yereline çevirip dört paneli çevresine dizer.</summary>
        void Layout()
        {
            if (frame == null) return;
            var canvas = frame.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, hole.min, cam, out var a) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, hole.max, cam, out var b)) return;
            var r = frame.rect;
            float x0 = Mathf.Clamp(Mathf.Min(a.x, b.x) - padding, r.xMin, r.xMax), x1 = Mathf.Clamp(Mathf.Max(a.x, b.x) + padding, r.xMin, r.xMax);
            float y0 = Mathf.Clamp(Mathf.Min(a.y, b.y) - padding, r.yMin, r.yMax), y1 = Mathf.Clamp(Mathf.Max(a.y, b.y) + padding, r.yMin, r.yMax);
            Place(top, r.xMin, y1, r.xMax, r.yMax);
            Place(bottom, r.xMin, r.yMin, r.xMax, y0);
            Place(left, r.xMin, y0, x0, y1);
            Place(right, x1, y0, r.xMax, y1);
            placed = true;
        }

        void Place(Image panel, float x0, float y0, float x1, float y1)
        {
            if (panel == null) return;
            var t = panel.rectTransform;
            var r = frame.rect;
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0, 0);
            t.anchoredPosition = new Vector2(x0 - r.center.x, y0 - r.center.y);
            t.sizeDelta = new Vector2(Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
        }

        /// <summary>Testler: panellerin en az bir kez yerleşip yerleşmediği.</summary>
        public bool Placed => placed;
    }
}
