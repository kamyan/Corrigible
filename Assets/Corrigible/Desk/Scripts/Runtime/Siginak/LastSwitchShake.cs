using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E4 5d (kls.js <c>shake(770, 1140, 600)</c>; salter_kls.md §2.6): mühürlü son şalterin tıkında (<see cref="ShiftSwitch.Denied"/>)
    /// kutunun iki yanında üçer kısa yay (r 16/27/38 px, ± 0,5 rad, 3 px, yuvarlak uç, rgba(236,230,214,0,85)), <c>lastSwitch.shake.s</c>
    /// (0,6 s) boyunca. Yayların merkezleri dünya noktalarıdır (kök + <c>lastSwitch.shake.leftLocal</c> / <c>rightLocal</c>, dünya ekseninde):
    /// her kare oda kamerasından izdüşürülür (kamera geçişinde de noktada kalır). Yarıçaplar KLS pikselidir; öbür pozlarda iki noktanın
    /// izdüşüm aralığı / <c>lastSwitch.shake.spanPxKLS</c> oranıyla küçülür, çizgi kalınlığı sabit. Yalnız sunum: şalterin olayını dinler,
    /// durum yazmaz, tık almaz (<c>raycastTarget</c> kapalı). Yer: <c>SiginakHud/Last switch shake</c> (etiketin altında).
    /// </summary>
    public sealed class LastSwitchShake : MonoBehaviour
    {
        [Tooltip("Son şalterin kökü (Shell/Last switch); yay merkezleri bu noktanın dünya ofsetleri.")]
        [SerializeField] Transform anchor;
        [Tooltip("Mühürlü tıkı veren şalter (Denied).")]
        [SerializeField] ShiftSwitch source;
        [Tooltip("İzdüşüm kamerası (oda kamerası).")]
        [SerializeField] Camera view;
        [Tooltip("Altı yay (çok yollu çizgi; bu objenin tam ekran dikdörtgeninde).")]
        [SerializeField] UILineGraphic arcs;

        const int Segments = 12;
        static readonly Vector3 LeftFallback = new Vector3(-0.202f, 0.06f, -0.09f);
        static readonly Vector3 RightFallback = new Vector3(0.234f, 0.098f, -0.09f);

        readonly List<IReadOnlyList<Vector2>> paths = new List<IReadOnlyList<Vector2>>(6);
        readonly List<Vector2[]> buffers = new List<Vector2[]>(6);
        float until = -1f;
        bool styled;

        /// <summary>Kare kompozisyonu için (KLS kartı): tık olmasa da yayları çizer. Yalnız sunum.</summary>
        public bool Preview { get; set; }
        /// <summary>Yaylar o an çiziliyor.</summary>
        public bool Visible => arcs != null && arcs.enabled;
        /// <summary>Son çizimde sol ve sağ merkezin ekran pikseli (sol üst orijin, 1080 satıra göre değil: ekranın kendi pikseli).</summary>
        public Vector2 LeftPx { get; private set; }
        public Vector2 RightPx { get; private set; }
        /// <summary>Son çizimin yarıçap ölçeği (KLS'de ≈ 1).</summary>
        public float Scale { get; private set; }
        public UILineGraphic Arcs => arcs;
        public ShiftSwitch Source => source;
        public Transform Anchor => anchor;
        public Camera View => view;

        static SiginakTheme Theme => SiginakTheme.Active;
        static float Num(string key, float fallback) => Theme != null ? Theme.NumberOf(key, fallback) : fallback;

        static Vector3 Vec(string key, Vector3 fallback) =>
            Theme != null && Theme.TryNumber(key + "[0]", out _) ? Theme.Vector(key) : fallback;

        /// <summary>Süre (s).</summary>
        public static float Duration => Num("lastSwitch.shake.s", 0.6f);

        /// <summary>Tek seferlik sahne script'i ve testler bağlar.</summary>
        public void Configure(Transform switchRoot, ShiftSwitch denied, Camera camera, UILineGraphic line)
        {
            bool live = Application.isPlaying && isActiveAndEnabled;
            if (live && source != null) source.Denied -= Play;
            anchor = switchRoot; source = denied; view = camera; arcs = line;
            styled = false;
            if (live && source != null) source.Denied += Play;
        }

        void OnEnable()
        {
            if (source != null) source.Denied += Play;
            Refresh();
        }

        void OnDisable()
        {
            if (source != null) source.Denied -= Play;
            until = -1f;
            if (arcs != null) arcs.enabled = false;
        }

        void LateUpdate() => Refresh();

        /// <summary>Yayları <see cref="Duration"/> boyunca gösterir (mühürlü tık).</summary>
        public void Play()
        {
            until = Time.unscaledTime + Duration;
            Refresh();
        }

        /// <summary>Yayları hemen kaldırır (önizleme dışında).</summary>
        public void Stop()
        {
            until = -1f;
            Refresh();
        }

        /// <summary>Yayları o anki duruma göre çizer ya da gizler (oyunda her kare; testler doğrudan çağırır).</summary>
        public void Refresh()
        {
            bool on = (Preview || Time.unscaledTime < until) && Draw();
            if (arcs != null && arcs.enabled != on) arcs.enabled = on;
        }

        bool Draw()
        {
            if (anchor == null || view == null || arcs == null) return false;
            Style();
            var a = view.WorldToScreenPoint(anchor.position + Vec("lastSwitch.shake.leftLocal", LeftFallback));
            var b = view.WorldToScreenPoint(anchor.position + Vec("lastSwitch.shake.rightLocal", RightFallback));
            if (a.z <= 0 || b.z <= 0) return false;
            var rt = arcs.rectTransform;
            var canvas = arcs.canvas;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, a, cam, out var la)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, b, cam, out var lb)) return false;
            LeftPx = new Vector2(a.x, view.pixelHeight - a.y);
            RightPx = new Vector2(b.x, view.pixelHeight - b.y);
            float spanKls = Num("lastSwitch.shake.spanPxKLS", 370f);
            Scale = spanKls > 0 ? Vector2.Distance(la, lb) / spanKls : 1f;
            float half = Num("lastSwitch.shake.halfAngleRad", 0.5f);
            var r = rt.rect;
            paths.Clear();
            int k = 0;
            for (int side = 0; side < 2; side++)
            {
                var c = side == 0 ? la : lb;
                float mid = side == 0 ? Mathf.PI : 0f;
                for (int i = 0; i < 3; i++, k++)
                {
                    float radius = Num("lastSwitch.shake.radiiPx[" + i + "]", 16f + 11f * i) * Scale;
                    if (buffers.Count <= k) buffers.Add(new Vector2[Segments + 1]);
                    var pts = buffers[k];
                    for (int s = 0; s <= Segments; s++)
                    {
                        float t = mid - half + 2f * half * s / Segments;
                        var p = c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
                        // UILineGraphic'in sol üst orijinli yolu (rectTopLeftDesign = 0): d = (x − xMin, yMax − y)
                        pts[s] = new Vector2(p.x - r.xMin, r.yMax - p.y);
                    }
                    paths.Add(pts);
                }
            }
            arcs.SetPathsTopLeft(paths, Vector2.zero);
            return true;
        }

        void Style()
        {
            if (styled) return;
            styled = true;
            arcs.raycastTarget = false;
            arcs.Curve = LineCurve.Polyline;
            arcs.Thickness = Num("lastSwitch.shake.strokePx", 3f);
            arcs.SetRoundCap(true);
            arcs.color = Theme != null && Theme.TryGet("lastSwitch.shake.color", out var c) ? c : new Color(236f / 255f, 230f / 255f, 214f / 255f, 0.85f);
        }
    }
}
