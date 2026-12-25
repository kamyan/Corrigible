using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Fosfor ekrandaki tahta çizimi: ızgara, yükselen kutular, kapı, ekip, makineler, istasyonlar, görevin hedefi, niyet çizgileri. Satırı
    /// yazılınca beliren (makine, istasyon, hedef) dikkat halkasıyla gelir. Yalnız parlaklık yazar:
    /// tahta kırmızı kanala (tarama onu gerçek tahtayla değiştirir), sol sütun ve künyeler yeşil kanala (tarama dokunmaz). Rengi ve CRT görünüşünü
    /// <c>CrtReveal.shader</c> verir. RectTransform 1920 × 1080, pivotu ortada. Harfler TMP'dir (<see cref="Labels"/>).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CrtBoardDrawing : MaskableGraphic
    {
        public struct Label { public string Text; public Vector2 At; public float Size, Grey, Alpha; }

        const int N = 8;
        const float Half = 0.44f;
        static readonly string[] Columns = { "A", "B", "C", "D", "E", "F", "G", "H" }, Rows = { "8", "7", "6", "5", "4", "3", "2", "1" };
        CrtBoardData data;
        /// <summary>Çizelge anı (ızgara, kutular, kapı, yer) ve gerçek an (belirteçler, niyetler, istasyonlar ve hedef, <see cref="CrtRevealSchedule"/>).</summary>
        float time, real;
        readonly List<Label> labels = new List<Label>();

        /// <summary>Son karenin harfleri: eksenler (20 px) ve baş harfler (28 px), IBM Plex Mono Bold, <c>At</c> harfin ortası; renk (Grey/255, 0, 0).</summary>
        public IReadOnlyList<Label> Labels => labels;

        public void Show(CrtBoardData board, float seconds) => Show(board, seconds, seconds);

        /// <param name="canonical">Çizelge anı (<see cref="CrtRevealSchedule.Canon"/>).</param>
        /// <param name="realSeconds">Geçişin gerçek anı: ekip, makineler, niyetleri, istasyonlar ve hedef satırlarına göre belirir.</param>
        public void Show(CrtBoardData board, float canonical, float realSeconds)
        {
            data = board;
            time = canonical;
            real = realSeconds;
            CollectLabels();
            SetVerticesDirty();
        }

        static float S(float from, float to, float t) => CrtRevealTimeline.Smooth(from, to, t);

        /// <summary>Karenin noktasının ekrandaki yeri. İlk 0,9 sn'de eski ızgaradan canlı kameraya oturur.</summary>
        Vector2 P(float x, float y, float h = 0)
        {
            Vector2 live = data.Project(x, y, h);
            float settle = CrtRevealTimeline.GridSettle(time);
            if (settle < 1)
            {
                var old = data.OldCenter + new Vector2((x + y - (N - 1)) * data.OldHalfTile.x, (y - x) * data.OldHalfTile.y - h * data.OldRise);
                live = old + (live - old) * settle;
            }
            return CrtRevealTimeline.Place(live, time);
        }

        /// <summary>Karenin elması: 0 üst, 1 sağ, 2 alt, 3 sol köşe.</summary>
        void Diamond(Vector2[] o, float x, float y, float h, float half)
        {
            o[0] = P(x + half, y - half, h);
            o[1] = P(x + half, y + half, h);
            o[2] = P(x - half, y + half, h);
            o[3] = P(x - half, y - half, h);
        }

        readonly Vector2[] floor = new Vector2[4], top = new Vector2[4];

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            TextChannel = false;
            if (data == null || data.Project == null) return;
            float t = time, size = CrtRevealTimeline.Scale(t);

            // Izgara
            for (int k = 0; k <= N; k++)
            {
                float v = k - 0.5f;
                bool rim = k == 0 || k == N;
                Line(vh, P(-0.5f, v), P(N - 0.5f, v), rim ? 2 : 1, rim ? 110 : 74);
                Line(vh, P(v, -0.5f), P(v, N - 0.5f), rim ? 2 : 1, rim ? 110 : 74);
            }

            // Duvarlar ve nesneler: yukarıdaki kare önce yükselir, alttaki üstüne çizilir; görevin hedefi satırı yazılınca
            for (int depth = 0; depth <= 2 * (N - 1); depth++)
                foreach (var item in data.Items)
                {
                    if (item.Y + (N - 1) - item.X != depth || item.Shape == CrtBoardData.Shape.Station) continue;
                    float rise = item.At > 0 ? S(item.At, item.At + CrtBoardData.AppearTime, real) : S(0.542f + depth * 0.075f, 1.083f + depth * 0.075f, t);
                    if (rise > 0) Block(vh, item, rise, size);
                }

            // Kapı
            float open = S(0.5f, 0.958f, t);
            if (open > 0 && data.Gate != null)
            {
                var (a, b) = data.Gate.Value;
                Vector2 a1 = P(a.x, a.y, 0.95f * open), b1 = P(b.x, b.y, 0.95f * open);
                Line(vh, P(a.x, a.y), a1, 3, 212, open);
                Line(vh, P(b.x, b.y), b1, 3, 212, open);
                Line(vh, a1, b1, 4, 221, open);
            }

            // Telsiz istasyonları (her biri kendi satırı yazılınca; satırı yoksa fragmandaki anda)
            foreach (var item in data.Items)
            {
                if (item.Shape != CrtBoardData.Shape.Station) continue;
                float at = item.At > 0 ? item.At : CrtBoardData.StationsDefault, air = S(at, at + CrtBoardData.AppearTime, real);
                if (air <= 0) continue;
                Vector2 c = P(item.X, item.Y, 0.12f);
                Arc(vh, c, 13, 2, 212, 328, 212, air);
                Arc(vh, c, 21, 2, 212, 328, 212, air);
                Disc(vh, P(item.X, item.Y, 0.1f), 5, 202, air);
            }

            // Satırı yazılınca belirenin dikkat halkası (makinelerinki gibi): istasyonlar ve görevin hedefi
            foreach (var item in data.Items)
                if (item.At > 0 && real >= item.At) Ping(vh, item.X, item.Y, item.At);

            // Makinelerin niyeti: makine belirdikten sonra makineden hedefine uzar
            foreach (var i in data.Intents)
            {
                float from0 = i.At + CrtRevealTimeline.AimLag, aim = S(from0, from0 + CrtRevealTimeline.AimTime, real);
                if (aim <= 0) continue;
                Vector2 from = P(i.FromX, i.FromY, 0.1f), to = P(i.ToX, i.ToY);
                Line(vh, from, from + (to - from) * aim, 2, 212, aim);
            }

            // Kişiler ve makineler
            foreach (var unit in data.Tokens)
            {
                float on = S(unit.At, unit.At + 0.167f, real);
                if (on <= 0) continue;
                if (unit.Machine)
                {
                    Ping(vh, unit.X, unit.Y, unit.At);
                    Diamond(top, unit.X, unit.Y, 0.1f, 0.42f);
                    Outline(vh, top, 2, 220, on);
                }
                Vector2 c = P(unit.X, unit.Y, 0.24f);
                Disc(vh, c, 23 * on, 10, on);
                Ring(vh, c, 23 * on, 3, 246, on);
            }
        }

        /// <summary>Belirince karenin çevresinde açılıp sönen halka (0,083 sn sonra 0,67 sn'de 29'dan 79 px'e).</summary>
        void Ping(VertexHelper vh, int x, int y, float at)
        {
            float ping = 1 - S(at + 0.083f, at + 0.75f, real);
            Ring(vh, P(x, y), 29 + 50 * (1 - ping), 2, 186, ping);
        }

        void Block(VertexHelper vh, CrtBoardData.Item item, float rise, float size)
        {
            bool crate = item.Shape == CrtBoardData.Shape.Crate;
            // Görevin hedefi (satırı yazılınca belirir) halkası söndükten sonra da seçilsin: üstü ve halkası belirteçler kadar parlak
            bool target = item.At > 0;
            Diamond(floor, item.X, item.Y, 0, Half);
            Diamond(top, item.X, item.Y, rise * (crate ? 0.28f : 0.41f), Half);
            for (int j = 1; j <= 2; j++)
            {
                Quad(vh, floor[j], floor[j + 1], top[j + 1], top[j], 25);
                Line(vh, floor[j], floor[j + 1], 1, 128, rise);
            }
            for (int j = 1; j <= 3; j++) Line(vh, top[j], floor[j], 1, 103, rise);
            Quad(vh, top[0], top[1], top[2], top[3], 44);
            Outline(vh, top, 2, target ? 220 : 162, rise);
            if (item.Shape == CrtBoardData.Shape.Wall) Line(vh, top[0] + (top[1] - top[0]) * 0.25f, top[3] + (top[2] - top[3]) * 0.25f, 1, 100, rise);
            else Ring(vh, P(item.X, item.Y, (crate ? 0.27f : 0.4f) * rise), size * 15, target ? 3 : 2, target ? 246 : 183, rise);
        }

        void CollectLabels()
        {
            labels.Clear();
            if (data == null || data.Project == null) return;
            float axis = S(0.667f, 1.125f, time) * (1 - S(CrtRevealTimeline.GrowStart, 5.2f, time));
            if (axis > 0)
                for (int k = 0; k < N; k++)
                {
                    labels.Add(new Label { Text = Columns[k], At = P(k, N - 0.15f), Size = 20, Grey = 122, Alpha = axis });
                    labels.Add(new Label { Text = Rows[k], At = P(-0.85f, k), Size = 20, Grey = 122, Alpha = axis });
                }
            foreach (var unit in data.Tokens)
            {
                float on = S(unit.At, unit.At + 0.167f, real);
                if (on > 0) labels.Add(new Label { Text = unit.Letter, At = P(unit.X, unit.Y, 0.24f), Size = 28, Grey = 251, Alpha = on });
            }
        }

        // ---------- ağ: kenarları 1 px yumuşak çizgi, halka, dolgu (MSAA istemez) ----------

        /// <summary>Çizilen kanal: tahta kırmızıya, <see cref="CrtRadioPanel"/> yeşile yazar.</summary>
        internal static bool TextChannel;

        /// <summary>
        /// Saydam çizimin rengi (0–255): Linear renk uzayında uGUI doğrusal harmanlar, düşük alfa sRGB dokuda parlak kalır (alfa 0,004 siyah
        /// zeminde 13/255). Hedef kareler harmanlamayı ekran değerinde yaptı; renk, siyah zeminde ekran değeri gri × alfa çıkacak şekilde düzeltilir.
        /// </summary>
        public static float Shade(float grey, float alpha)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || alpha <= 0 || alpha >= 1) return grey;
            float display = Mathf.Clamp01(grey / 255f) * alpha;
            return 255f * Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(display) / alpha);
        }

        static void Vert(VertexHelper vh, Vector2 p, float grey, float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Shade(grey, alpha)), 0, 255), a = (byte)Mathf.RoundToInt(255 * alpha);
            vh.AddVert(new Vector3(p.x - 960, 540 - p.y, 0), TextChannel ? new Color32(0, g, 0, a) : new Color32(g, 0, 0, a), Vector4.zero);
        }

        static void Strip(VertexHelper vh, int from, int steps)
        {
            for (int s = 0; s < steps; s++)
                for (int k = 0; k < 3; k++)
                {
                    int i = from + s * 4 + k;
                    vh.AddTriangle(i, i + 1, i + 5);
                    vh.AddTriangle(i, i + 5, i + 4);
                }
        }

        public static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, float grey, float alpha = 1)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f || alpha <= 0) return;
            var n = new Vector2(-d.y / length, d.x / length);
            float core = Mathf.Max(0, width * 0.5f - 0.5f), edge = width * 0.5f + 0.5f;
            int from = vh.currentVertCount;
            for (int e = 0; e < 2; e++)
            {
                Vector2 p = e == 0 ? a : b;
                Vert(vh, p - n * edge, grey, 0);
                Vert(vh, p - n * core, grey, alpha);
                Vert(vh, p + n * core, grey, alpha);
                Vert(vh, p + n * edge, grey, 0);
            }
            Strip(vh, from, 1);
        }

        /// <summary>Açılar derece; ekranda saat yönünde (270 yukarı).</summary>
        public static void Arc(VertexHelper vh, Vector2 c, float radius, float width, float fromDeg, float toDeg, float grey, float alpha)
        {
            if (radius < 0.5f || alpha <= 0) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(radius * Mathf.Abs(toDeg - fromDeg) * Mathf.Deg2Rad / 5), 6, 72), from = vh.currentVertCount;
            float core = Mathf.Max(0, width * 0.5f - 0.5f), edge = width * 0.5f + 0.5f;
            for (int s = 0; s <= steps; s++)
            {
                float a = (fromDeg + (toDeg - fromDeg) * s / steps) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vert(vh, c + dir * (radius - edge), grey, 0);
                Vert(vh, c + dir * (radius - core), grey, alpha);
                Vert(vh, c + dir * (radius + core), grey, alpha);
                Vert(vh, c + dir * (radius + edge), grey, 0);
            }
            Strip(vh, from, steps);
        }

        public static void Ring(VertexHelper vh, Vector2 c, float radius, float width, float grey, float alpha) => Arc(vh, c, radius, width, 0, 360, grey, alpha);

        public static void Disc(VertexHelper vh, Vector2 c, float radius, float grey, float alpha)
        {
            if (radius < 0.5f || alpha <= 0) return;
            const int steps = 28;
            int from = vh.currentVertCount;
            Vert(vh, c, grey, alpha);
            for (int s = 0; s <= steps; s++)
            {
                float a = 2 * Mathf.PI * s / steps;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vert(vh, c + dir * (radius - 0.5f), grey, alpha);
                Vert(vh, c + dir * (radius + 0.5f), grey, 0);
            }
            for (int s = 0; s < steps; s++)
            {
                int i = from + 1 + s * 2;
                vh.AddTriangle(from, i, i + 2);
                vh.AddTriangle(i, i + 1, i + 3);
                vh.AddTriangle(i, i + 3, i + 2);
            }
        }

        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float grey)
        {
            int from = vh.currentVertCount;
            Vert(vh, a, grey, 1); Vert(vh, b, grey, 1); Vert(vh, c, grey, 1); Vert(vh, d, grey, 1);
            vh.AddTriangle(from, from + 1, from + 2);
            vh.AddTriangle(from, from + 2, from + 3);
        }

        static void Outline(VertexHelper vh, Vector2[] p, float width, float grey, float alpha)
        {
            for (int i = 0; i < p.Length; i++) Line(vh, p[i], p[(i + 1) % p.Length], width, grey, alpha);
        }
    }
}
