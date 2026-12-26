using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    public enum LineCurve { Polyline, Quadratic, Cubic }

    /// <summary>
    /// Çizgi Graphic'i (PROMPT §4.5): çoklu çizgi, karesel ya da kübik Bézier; kalınlık, kesik deseni (px), yuvarlak uç.
    /// Doku olarak atlas'taki <c>sh_fill_r0</c>'ın merkez UV'si kullanılır; böylece diğer UI ile aynı batch'te kalır.
    /// Noktalar yerel uzaydadır (y yukarı); <see cref="SetPointsTopLeft"/> tasarım (sol-üst, y aşağı) koordinatı alır.
    /// Karesel eğride noktalar p0, c1, p1, c2, p2…; kübikte p0, c1a, c1b, p1, c2a, c2b, p2….
    /// Üretilmiş harita için tek grafikte birden çok yol çizilebilir (<see cref="SetPathsTopLeft"/>: kıyı halkaları, bölge
    /// sınırları, kablolar); bu yollar çalışma anındadır, serileştirilmez.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UILineGraphic : MaskableGraphic
    {
        [SerializeField] Sprite sprite;
        [SerializeField] LineCurve curve;
        [SerializeField] List<Vector2> points = new List<Vector2> { new Vector2(0, 0), new Vector2(100, 0) };
        [SerializeField] float thickness = 1.5f;
        [Tooltip("Açık/kapalı uzunluklar (px); boşsa düz çizgi.")]
        [SerializeField] float[] dash = Array.Empty<float>();
        [SerializeField] float dashPhase;
        [SerializeField] bool roundCap;
        [Tooltip("Eğri bölme hassasiyeti (px): küçüldükçe daha çok parça.")]
        [SerializeField] float tolerance = 0.35f;

        // Paylaşılan tamponlar: her yeniden çizimde bellek ayırma yok
        static readonly List<Vector2> flat = new List<Vector2>(256);
        static readonly List<Vector2> piece = new List<Vector2>(256);
        // Çok yollu kip: her yolun points içindeki başlangıcı (boşsa tek yol); kapalı yollar sonu başa bağlar
        [NonSerialized] readonly List<int> pathStarts = new List<int>();
        [NonSerialized] bool pathsClosed;
        // Göze doğru kalkma (SetLift; çalışma anındadır, serileştirilmez)
        [NonSerialized] bool lift;
        [NonSerialized] Vector3 liftEye;
        [NonSerialized] Vector2 liftRoot, liftTip;
        [NonSerialized] float liftAmount, liftRamp;

        public float Thickness { get => thickness; set { if (thickness != value) { thickness = value; SetVerticesDirty(); } } }
        // Çizginin iki yanında sönen hale (çalışma anındadır, serileştirilmez)
        [NonSerialized] float haloWidth;
        [NonSerialized] Color haloColor;

        /// <summary>Çizginin iki yanında <paramref name="width"/> px içinde sönen hale; 0: yok.</summary>
        public void SetHalo(float width, Color c)
        {
            if (haloWidth == width && haloColor == c) return;
            haloWidth = width; haloColor = c;
            SetVerticesDirty();
        }

        public float HaloWidth => haloWidth;
        public LineCurve Curve { get => curve; set { if (curve != value) { curve = value; SetVerticesDirty(); } } }

        public override Texture mainTexture => sprite != null ? sprite.texture : s_WhiteTexture;

        public void SetDash(float[] pattern, float phase = 0)
        {
            dash = pattern ?? Array.Empty<float>(); dashPhase = phase; SetVerticesDirty();
        }

        public void SetRoundCap(bool on) { roundCap = on; SetVerticesDirty(); }

        /// <summary>Yerel noktalar (tek yolda bütün çizgi; çok yollu kipte yollar art arda).</summary>
        public IReadOnlyList<Vector2> Points => points;
        /// <summary>Çok yollu kipte yol sayısı; tek yolda 1.</summary>
        public int PathCount => pathStarts.Count > 0 ? pathStarts.Count : 1;

        /// <summary>
        /// Birden çok yol (tasarım koordinatı, sol üst orijin): her yol ayrı şerit ve ayrı kesik deseni; <paramref name="closed"/>
        /// ise her yolun sonu başına bağlanır (kıyı ve bölge halkaları). Eğri türü her yola ayrı uygulanır.
        /// </summary>
        public void SetPathsTopLeft(IReadOnlyList<IReadOnlyList<Vector2>> paths, Vector2 rectTopLeftDesign, bool closed = false)
        {
            points.Clear();
            pathStarts.Clear();
            pathsClosed = closed;
            var r = rectTransform.rect;
            if (paths != null)
                foreach (var path in paths)
                {
                    if (path == null || path.Count < 2) continue;
                    pathStarts.Add(points.Count);
                    for (int i = 0; i < path.Count; i++)
                    {
                        var d = path[i] - rectTopLeftDesign;
                        points.Add(new Vector2(r.xMin + d.x, r.yMax - d.y));
                    }
                }
            SetVerticesDirty();
        }

        /// <summary>Yerel noktalar (y yukarı).</summary>
        public void SetPoints(IList<Vector2> pts)
        {
            points.Clear();
            pathStarts.Clear();
            for (int i = 0; i < pts.Count; i++) points.Add(pts[i]);
            SetVerticesDirty();
        }

        /// <summary>Tasarım koordinatları (ekran pikseli, sol-üst orijin, y aşağı) → bu dikdörtgenin sol-üstüne göre yerel nokta.</summary>
        public void SetPointsTopLeft(IList<Vector2> designPts, Vector2 rectTopLeftDesign)
        {
            points.Clear();
            pathStarts.Clear();
            var r = rectTransform.rect;
            for (int i = 0; i < designPts.Count; i++)
            {
                var d = designPts[i] - rectTopLeftDesign;
                points.Add(new Vector2(r.xMin + d.x, r.yMax - d.y));
            }
            SetVerticesDirty();
        }

        /// <summary>
        /// Çizgiyi bir ucundan göze doğru kaldırır: her köşe kendi bakış ışını (göz → köşe) üzerinde göze <paramref name="amount"/>
        /// oranında yaklaşır. Perspektif kamerada çizginin ekrandaki yeri ve kalınlığı aynen kalır, yalnız derinliği değişir; kalkan
        /// kısım aradaki gövdelerin önünden geçer. Kalkma kökte (<paramref name="rootTopLeft"/>) 0'dır, uca doğru kirişin ilk
        /// <paramref name="rampPx"/> pikselinde tama çıkar. Uçlar <see cref="SetPointsTopLeft"/> gibi tasarım koordinatındadır.
        /// </summary>
        public void SetLift(Vector3 eyeWorld, Vector2 rootTopLeft, Vector2 tipTopLeft, Vector2 rectTopLeftDesign, float amount, float rampPx)
        {
            var r = rectTransform.rect;
            Vector2 root = rootTopLeft - rectTopLeftDesign, tip = tipTopLeft - rectTopLeftDesign;
            liftRoot = new Vector2(r.xMin + root.x, r.yMax - root.y);
            liftTip = new Vector2(r.xMin + tip.x, r.yMax - tip.y);
            liftEye = eyeWorld;
            liftAmount = amount;
            liftRamp = rampPx;
            lift = amount > 0;
            SetVerticesDirty();
        }

        /// <summary>Kalkmayı kaldırır: çizgi yine kendi düzleminde yatar.</summary>
        public void ClearLift()
        {
            if (!lift) return;
            lift = false;
            SetVerticesDirty();
        }

        Vector2 UV()
        {
            if (sprite == null) return new Vector2(0.5f, 0.5f);
            var o = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            return new Vector2((o.x + o.z) * 0.5f, (o.y + o.w) * 0.5f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points.Count < 2 || thickness <= 0) return;
            var uv = UV();
            if (haloWidth > 0 && haloColor.a > 0) { inHalo = true; Paths(vh, uv); inHalo = false; }
            Paths(vh, uv);
            if (lift) Lift(vh);
        }

        bool inHalo;

        void Paths(VertexHelper vh, Vector2 uv)
        {
            if (pathStarts.Count == 0) Path(vh, 0, points.Count, false, uv);
            else
                for (int p = 0; p < pathStarts.Count; p++)
                    Path(vh, pathStarts[p], p + 1 < pathStarts.Count ? pathStarts[p + 1] : points.Count, pathsClosed, uv);
        }

        // Yerel uzay dünyaya afin bağlı: yerelde göze doğru lerp, dünyada da aynı bakış ışınında kalır
        void Lift(VertexHelper vh)
        {
            var axis = liftTip - liftRoot;
            float len = axis.magnitude;
            if (len < 1e-3f) return;
            axis /= len;
            float ramp = Mathf.Clamp(liftRamp, 1e-3f, len);
            Vector3 eye = rectTransform.InverseTransformPoint(liftEye);
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = liftAmount * Mathf.Clamp01(Vector2.Dot((Vector2)v.position - liftRoot, axis) / ramp);
                v.position = Vector3.Lerp(v.position, eye, t);
                vh.SetUIVertex(v, i);
            }
        }

        void Path(VertexHelper vh, int from, int to, bool closed, Vector2 uv)
        {
            if (to - from < 2) return;
            Flatten(from, to);
            if (flat.Count < 2) return;
            bool dashed = dash != null && dash.Length >= 2;
            // Kapalı kesik yol: kapanış parçası düz bir parça gibi desene girer
            if (closed && dashed) flat.Add(flat[0]);
            if (!dashed) Strip(vh, flat, uv, closed && flat.Count >= 3);
            else Dashed(vh, uv);
        }

        // ------------------------------------------------------------------ eğri → çoklu çizgi
        void Flatten(int from, int to)
        {
            flat.Clear();
            switch (curve)
            {
                case LineCurve.Quadratic:
                    flat.Add(points[from]);
                    for (int i = from; i + 2 < to; i += 2) Quad(points[i], points[i + 1], points[i + 2]);
                    break;
                case LineCurve.Cubic:
                    flat.Add(points[from]);
                    for (int i = from; i + 3 < to; i += 3) Cubic(points[i], points[i + 1], points[i + 2], points[i + 3]);
                    break;
                default:
                    for (int i = from; i < to; i++) flat.Add(points[i]);
                    break;
            }
        }

        int Segments(float approxLen) => Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(approxLen / Mathf.Max(0.05f, tolerance))), 2, 96);

        void Quad(Vector2 a, Vector2 c, Vector2 b)
        {
            int n = Segments(Vector2.Distance(a, c) + Vector2.Distance(c, b));
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                flat.Add(u * u * a + 2 * u * t * c + t * t * b);
            }
        }

        void Cubic(Vector2 a, Vector2 c1, Vector2 c2, Vector2 b)
        {
            int n = Segments(Vector2.Distance(a, c1) + Vector2.Distance(c1, c2) + Vector2.Distance(c2, b));
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                flat.Add(u * u * u * a + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * b);
            }
        }

        // ------------------------------------------------------------------ kesik desen
        void Dashed(VertexHelper vh, Vector2 uv)
        {
            float total = 0;
            for (int i = 0; i < dash.Length; i++) total += Mathf.Max(0.01f, dash[i]);
            int di = 0;
            float left = 0, phase = dashPhase % total;
            if (phase < 0) phase += total;
            // Faz kadar desende ilerle
            while (true)
            {
                float d = Mathf.Max(0.01f, dash[di]);
                if (phase < d) { left = d - phase; break; }
                phase -= d; di = (di + 1) % dash.Length;
            }
            bool on = di % 2 == 0;
            piece.Clear();
            if (on) piece.Add(flat[0]);
            for (int i = 0; i + 1 < flat.Count; i++)
            {
                Vector2 a = flat[i], b = flat[i + 1];
                float seg = Vector2.Distance(a, b), pos = 0;
                while (seg - pos > left)
                {
                    pos += left;
                    var p = Vector2.Lerp(a, b, pos / seg);
                    if (on) { piece.Add(p); Strip(vh, piece, uv, false); piece.Clear(); }
                    else { piece.Clear(); piece.Add(p); }
                    on = !on;
                    di = (di + 1) % dash.Length;
                    left = Mathf.Max(0.01f, dash[di]);
                }
                left -= seg - pos;
                if (on) piece.Add(b);
            }
            if (on && piece.Count >= 2) Strip(vh, piece, uv, false);
        }

        // ------------------------------------------------------------------ şerit + uçlar
        void Strip(VertexHelper vh, List<Vector2> pts, Vector2 uv, bool closed)
        {
            int n = pts.Count;
            if (n < 2) return;
            float hw = thickness * 0.5f;
            var col = (Color32)color;
            if (inHalo) { Halo(vh, pts, uv, closed); return; }
            int start = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                // Kapalı yolda uçlar komşusunu karşı uçtan alır (birleşim de gönyelenir)
                Vector2 dirPrev = i > 0 ? (pts[i] - pts[i - 1]).normalized : closed ? (pts[0] - pts[n - 1]).normalized : (pts[1] - pts[0]).normalized;
                Vector2 dirNext = i < n - 1 ? (pts[i + 1] - pts[i]).normalized : closed ? (pts[0] - pts[n - 1]).normalized : dirPrev;
                Vector2 tangent = (dirPrev + dirNext);
                tangent = tangent.sqrMagnitude < 1e-6f ? dirNext : tangent.normalized;
                var normal = new Vector2(-tangent.y, tangent.x);
                var segNormal = new Vector2(-dirNext.y, dirNext.x);
                float miter = Mathf.Clamp(1f / Mathf.Max(0.25f, Vector2.Dot(normal, segNormal)), 1f, 2.5f);
                vh.AddVert(pts[i] + normal * hw * miter, col, uv);
                vh.AddVert(pts[i] - normal * hw * miter, col, uv);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = start + i * 2;
                vh.AddTriangle(a, a + 1, a + 3);
                vh.AddTriangle(a, a + 3, a + 2);
            }
            if (closed)
            {
                int a = start + (n - 1) * 2;
                vh.AddTriangle(a, a + 1, start + 1);
                vh.AddTriangle(a, start + 1, start);
                return;
            }
            if (!roundCap) return;
            Cap(vh, pts[0], (pts[0] - pts[1]).normalized, hw, col, uv);
            Cap(vh, pts[n - 1], (pts[n - 1] - pts[n - 2]).normalized, hw, col, uv);
        }

        /// <summary>Yol boyunca üç sıra köşe: dışta 0, ortada tam, içte 0.</summary>
        void Halo(VertexHelper vh, List<Vector2> pts, Vector2 uv, bool closed)
        {
            int n = pts.Count, start = vh.currentVertCount;
            float hw = thickness * 0.5f + haloWidth;
            var none = haloColor; none.a = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 before = i > 0 ? pts[i] - pts[i - 1] : closed ? pts[0] - pts[n - 1] : pts[1] - pts[0];
                Vector2 after = i < n - 1 ? pts[i + 1] - pts[i] : closed ? pts[0] - pts[n - 1] : before;
                var tangent = before.normalized + after.normalized;
                tangent = tangent.sqrMagnitude < 1e-6f ? after.normalized : tangent.normalized;
                var normal = new Vector2(-tangent.y, tangent.x) * hw;
                vh.AddVert(pts[i] + normal, none, uv);
                vh.AddVert(pts[i], haloColor, uv);
                vh.AddVert(pts[i] - normal, none, uv);
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int a = start + i * 3, b = start + (i + 1) % n * 3;
                for (int k = 0; k < 2; k++) { vh.AddTriangle(a + k, a + k + 1, b + k + 1); vh.AddTriangle(a + k, b + k + 1, b + k); }
            }
        }

        static void Cap(VertexHelper vh, Vector2 c, Vector2 outward, float r, Color32 col, Vector2 uv)
        {
            const int steps = 6;
            int center = vh.currentVertCount;
            vh.AddVert(c, col, uv);
            float baseAng = Mathf.Atan2(outward.y, outward.x);
            for (int i = 0; i <= steps; i++)
            {
                float a = baseAng - Mathf.PI / 2 + Mathf.PI * i / steps;
                vh.AddVert(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, col, uv);
                if (i > 0) vh.AddTriangle(center, center + i, center + i + 1);
            }
        }
    }
}
