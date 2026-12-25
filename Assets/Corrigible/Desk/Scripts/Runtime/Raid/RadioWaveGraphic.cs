using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Telsiz kutusunun sağ üstündeki dalga izi (SonSalter_TelsizKonusmalari). İnsan sesi sık ve düzensiz bir çizgi, makine sinyali köşeli
    /// darbeler. Susunca düz çizgiye iner. Çizginin kalınlığı raid_tokens › hud.ek5.radio.wave.linePx.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadioWaveGraphic : MaskableGraphic
    {
        public const int Points = 46, Bits = 22;
        [Tooltip("Çizginin kalınlığı (px) ve iki kenarındaki yumuşak geçiş (px; üst katmanda kenar yumuşatma yok).")]
        [SerializeField] float line = 2, soft = 1;
        bool machine;
        float level, time;
        int seed;

        public float LineWidth { get => line; set { if (line != value) { line = value; SetVerticesDirty(); } } }

        public void Set(Color tint, bool square, float talk, float seconds, int voice)
        {
            color = tint; machine = square; level = talk; time = seconds; seed = voice;
            SetVerticesDirty();
        }

        /// <summary>İnsan sesi: <paramref name="i"/>. noktanın yüksekliği, −1…1. Saniyede 20 kez yenilenir.</summary>
        public static float Voice(int i, float seconds, float talk, int seed)
        {
            int beat = Mathf.FloorToInt(seconds * 20);
            float side = (i & 1) == 0 ? 1 : -1, ends = Mathf.Sin(Mathf.PI * (i + .5f) / Points);
            float word = .3f + .7f * Mathf.Abs(Mathf.Sin(seconds * 8.3f + seed) * Mathf.Sin(seconds * 3.7f + i * .16f + seed * 2.1f));
            return side * (.35f + .65f * Noise(i, beat, seed)) * Mathf.Sqrt(ends) * Mathf.Lerp(.05f, word, talk);
        }

        /// <summary>Makine sinyali: <paramref name="i"/>. darbe açık mı. Konuşurken sola akar, susunca durur.</summary>
        public static bool Pulse(int i, float seconds, float talk, int seed) =>
            Noise(i + Mathf.FloorToInt(Mathf.Min(seconds, .6f) * 40), 7, seed) > .5f;

        static float Noise(int a, int b, int c)
        {
            float v = Mathf.Sin(a * 12.9898f + b * 78.233f + c * 37.719f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float half = r.height * .5f, y = r.center.y;
            if (!machine)
            {
                var from = new Vector2(r.xMin, y + half * Voice(0, time, level, seed));
                for (int i = 1; i < Points; i++)
                {
                    var to = new Vector2(r.xMin + r.width * i / (Points - 1), y + half * Voice(i, time, level, seed));
                    Segment(vh, from, to);
                    from = to;
                }
                return;
            }
            float bit = r.width / Bits, high = half * .5f * Mathf.Lerp(.35f, 1, level);
            bool was = Pulse(0, time, level, seed);
            for (int i = 0; i < Bits; i++)
            {
                bool on = Pulse(i, time, level, seed);
                float x = r.xMin + i * bit, at = y + (on ? high : -high);
                if (i > 0 && on != was) Segment(vh, new Vector2(x, y - high - line * .5f), new Vector2(x, y + high + line * .5f));
                Segment(vh, new Vector2(x, at), new Vector2(x + bit, at));
                was = on;
            }
        }

        /// <summary>Çizgi parçası; iki kenarı <see cref="soft"/> kadar söner (üst katmanda kenar yumuşatma yok, düz dörtgen tırtıklı görünür).</summary>
        void Segment(VertexHelper vh, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float m = Mathf.Max(d.magnitude, .001f);
            var n = new Vector2(-d.y / m, d.x / m);
            float core = Mathf.Max(0, line - soft) * .5f, edge = (line + soft) * .5f;
            Strip(vh, a, b, n * -edge, n * -core, 0, 1);
            Strip(vh, a, b, n * -core, n * core, 1, 1);
            Strip(vh, a, b, n * core, n * edge, 1, 0);
        }

        void Strip(VertexHelper vh, Vector2 a, Vector2 b, Vector2 low, Vector2 high, float from, float to)
        {
            int i = vh.currentVertCount;
            Color c0 = color, c1 = color;
            c0.a *= from; c1.a *= to;
            vh.AddVert(new Vector3(a.x + low.x, a.y + low.y, 0), c0, Vector4.zero);
            vh.AddVert(new Vector3(a.x + high.x, a.y + high.y, 0), c1, Vector4.zero);
            vh.AddVert(new Vector3(b.x + high.x, b.y + high.y, 0), c1, Vector4.zero);
            vh.AddVert(new Vector3(b.x + low.x, b.y + low.y, 0), c0, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
