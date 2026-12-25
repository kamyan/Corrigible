using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Geçişin sol sütunundaki çizgiler: başlığın altındaki çizgi, alıcı işareti (nokta ve iki yanda yaylar), ses dalgası, yazma imleci,
    /// kesmeden sonra 23 kutu. Yazılar TMP'dir. Yeşil kanala parlaklık yazar; rengi <c>CrtReveal.shader</c> verir. RectTransform 1920 × 1080, pivotu ortada.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CrtRadioPanel : MaskableGraphic
    {
        public const float Left = 115, Right = 653, RuleY = 329, WaveY = 704, WaveWidth = 525, WaveHeight = 61;

        /// <summary>
        /// Satırların büyük harf ortası: ilki 409, 77 px arayla (gecis.json › yazilar.satir). Dörtten çok satırda aralık son satır 640'ı geçmeyecek
        /// kadar daralır (saldırıda en çok üç tür: dört satır).
        /// </summary>
        public const float FirstLineY = 409, LineStep = 77, LastLineMaxY = 640;

        /// <summary>Ses dalgasının son satırdan uzaklığı (tasarımda 563 → 704).</summary>
        public const float WaveGap = 141;

        static readonly Vector2 Receiver = new Vector2(622, 291);

        float time, anim, voice, level, waveY = WaveY;
        Vector2 cursor;
        bool cursorOn;

        public static float LineStepFor(int count) => count <= 1 ? LineStep : Mathf.Min(LineStep, (LastLineMaxY - FirstLineY) / (count - 1));
        public static float LineYOf(int line, int count) => FirstLineY + LineStepFor(count) * line;

        /// <summary>Ses dalgasının yeri: üç satıra dek tasarımdaki 704; daha çok satırda son satırın <see cref="WaveGap"/> altına iner.</summary>
        public static float WaveYFor(int count) => Mathf.Max(WaveY, LineYOf(Mathf.Max(0, count - 1), count) + WaveGap);

        /// <summary>Raporun satır sayısına göre ses dalgasını yerleştirir (geçiş kurulurken bir kez).</summary>
        public void Layout(int lines)
        {
            waveY = WaveYFor(lines);
            SetVerticesDirty();
        }

        /// <summary>Ses dalgasının şu anki yeri (px, y aşağı).</summary>
        public float WaveAt => waveY;

        /// <param name="seconds">Çizelge anı (sütunun saydamlığı, kesme, kutular).</param>
        /// <param name="realSeconds">Gerçek an: alıcı işareti, ses dalgası ve imlecin yanıp sönmesi durmadan oynar.</param>
        /// <param name="voiceLevel">O an konuşan satırın <see cref="CrtRevealSchedule.Voice"/> değeri (satırların en büyüğü).</param>
        /// <param name="cursorAt">Yazma imlecinin sol kenarı ve satırın ortası (px); satır yoksa null.</param>
        public void Show(float seconds, float realSeconds, float voiceLevel, Vector2? cursorAt)
        {
            time = seconds;
            anim = realSeconds;
            voice = voiceLevel;
            level = CrtRevealTimeline.Column(seconds);
            cursor = cursorAt ?? Vector2.zero;
            // Yazarken sürekli yanar, satır aralarında saniyede iki kez söner
            cursorOn = cursorAt != null && (voiceLevel > 0.5f || Mathf.Repeat(realSeconds * 4, 1) < 0.5f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (level <= 0) return;
            CrtBoardDrawing.TextChannel = true;
            CrtBoardDrawing.Line(vh, new Vector2(Left, RuleY), new Vector2(Right, RuleY), 2, 118, level);
            if (time < CrtRevealTimeline.ReportEnd)
            {
                Antenna(vh);
                Wave(vh);
                if (cursorOn) Box(vh, cursor.x, cursor.y - 23, 26, 46, 249, level);
                return;
            }
            int full = CrtRevealTimeline.Boxes(time);
            for (int i = 0; i < 23; i++) Box(vh, Left + 23 * i, 747, 17, 34, i < full ? 228 : 48, level);
        }

        /// <summary>((•)): ses varken nokta parlar, yaylar içten dışa sırayla yanar.</summary>
        void Antenna(VertexHelper vh)
        {
            CrtBoardDrawing.Disc(vh, Receiver, 6, 249, level * Mathf.Lerp(0.35f, 1, voice));
            for (int i = 0; i < 2; i++)
            {
                float beat = 0.5f + 0.5f * Mathf.Cos(2 * Mathf.PI * (anim * 3 - i * 0.33f));
                float a = level * Mathf.Lerp(0.3f, 0.45f + 0.55f * beat, voice);
                float r = 15 + 11 * i;
                CrtBoardDrawing.Arc(vh, Receiver, r, 3, -42, 42, 235, a);
                CrtBoardDrawing.Arc(vh, Receiver, r, 3, 138, 222, 235, a);
            }
        }

        /// <summary>Ses dalgası: konuşurken sık ve düzensiz, arada düz çizgi. Saniyede 30 kez değişir; biçim yalnız zamana bağlı.</summary>
        void Wave(VertexHelper vh)
        {
            CrtBoardDrawing.Line(vh, new Vector2(Left, waveY), new Vector2(Left + WaveWidth, waveY), 1, 85, level);
            const int steps = 175;
            int tick = Mathf.FloorToInt(anim * 30);
            Vector2 last = Vector2.zero;
            for (int i = 0; i <= steps; i++)
            {
                float u = (float)i / steps;
                float syllable = 0.3f + 0.7f * Mathf.Abs(Mathf.Sin(u * 5.1f - anim * 9) * Mathf.Cos(u * 11.7f + anim * 5.3f));
                float window = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.002f, 0.998f)), 0.36f);
                float stroke = (i % 2 == 0 ? 1 : -1) * (0.3f + 0.7f * Random01(i, tick));
                float height = stroke * window * Mathf.Lerp(1.2f, WaveHeight * syllable, voice);
                var p = new Vector2(Left + u * WaveWidth, waveY - height);
                if (i > 0) CrtBoardDrawing.Line(vh, last, p, 2, 197, level);
                last = p;
            }
        }

        static float Random01(int a, int b)
        {
            float s = Mathf.Sin(a * 12.9898f + b % 997 * 78.233f) * 43758.547f;
            return s - Mathf.Floor(s);
        }

        static void Box(VertexHelper vh, float x, float y, float w, float h, float grey, float alpha) =>
            CrtBoardDrawing.Line(vh, new Vector2(x + w * 0.5f, y), new Vector2(x + w * 0.5f, y + h), w, grey, alpha);
    }
}
