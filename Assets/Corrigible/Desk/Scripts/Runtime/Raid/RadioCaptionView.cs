using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ekranın alt ortasındaki telsiz kutusu (SonSalter_TelsizKonusmalari): oyuncunun emri turuncu, sahadaki ekip yeşil, makinenin hareketi
    /// kırmızı. Baskın HUD'unda (RaidHud.prefab) ve komuta odasında (SiginakHud) aynı prefab, RadioCaption.prefab. Oyunu bekletmez, tıklamayı
    /// ve imleci arkasına geçirir (kökün CanvasGroup'u ışın tutmaz, hiçbir çizim ışın hedefi değil). Boşken görünmez.
    /// <para>Değerler <see cref="RaidTheme"/>'den (raid_tokens <c>hud.ek5.radio</c>); zaman <see cref="RadioQueue"/>'da. Ses yok: satır ekrana
    /// yazılınca <see cref="Spoken"/> çalar, dinleyen çalar (Bridge; bu derleme oyunun sesine erişmez).</para>
    /// </summary>
    public sealed class RadioCaptionView : MonoBehaviour
    {
        const string Key = "hud.ek5.radio.";

        [Tooltip("Alt ortaya bağlı kutu: eni yazıya göre, alttan bottomPx; açılırken risePx aşağıdan yerine oturur.")]
        [SerializeField] RectTransform box;
        [Tooltip("Kökün grubu: kutunun görünürlüğü. Etkileşim ve ışın kapalı (altındaki kare tıklanır).")]
        [SerializeField] CanvasGroup group;
        [SerializeField] RadioBoxGraphic ground;
        [SerializeField] RadioWaveGraphic wave;
        [Tooltip("Başlık (konuşan / yön), cümle ve makinenin vuruşu (−2). Taban çizgisine göre, sola yaslı, tek satır.")]
        [SerializeField] TMP_Text head, text, hit;
        [Tooltip("Kutu açıkken sönen öğe (komuta odasında teleks şeridi; geliştirici 24 Aralık 2026). Boşsa yok.")]
        [SerializeField] CanvasGroup covers;

        RadioQueue queue;
        List<RadioLine> lines;
        int next;
        RadioLine written;
        string writtenHit;

        /// <summary>Satır ekrana yazıldı: ses bu anda çalınır (ekibin satırı sırada bekleyebilir).</summary>
        public event System.Action<RadioLine> Spoken;

        /// <summary>Duraklatmada kutu donar.</summary>
        public bool Paused { get; set; }
        /// <summary>Kutunun iki yanında başka panellerin tuttuğu yer (soldan ve sağdan px; 0: sınır yok). Kutu ortadadır, sığmayınca kayar.</summary>
        public Vector2 Room { get; set; }
        public RadioQueue Queue => queue ??= new RadioQueue(Times(RaidTheme.Active));
        public RectTransform Box => box;
        public CanvasGroup Group => group;
        public TMP_Text Head => head;
        public TMP_Text Text => text;
        public TMP_Text Hit => hit;
        public RadioBoxGraphic Ground => ground;
        public RadioWaveGraphic Wave => wave;
        public CanvasGroup Covers => covers;

        /// <summary>Satırlar yayımla gelir: <paramref name="all"/> yalnız sona eklenir, yeni tahtada yeni listedir.</summary>
        public void Render(List<RadioLine> all, bool hold)
        {
            if (!ReferenceEquals(lines, all)) { lines = all; next = 0; Queue.Clear(); }
            Queue.Hold = hold;
            while (lines != null && next < lines.Count) Queue.Say(lines[next++]);
        }

        /// <summary>Komuta odası: tek satır.</summary>
        public void Say(RadioLine line) => Queue.Say(line);

        public void Clear()
        {
            Queue.Clear();
            written = null;
            if (group != null) group.alpha = 0;
            if (covers != null) covers.alpha = 1;
        }

        void Awake()
        {
            if (group != null) group.alpha = 0;
        }

        void Update()
        {
            if (!Paused) Step(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime));
        }

        /// <summary>Kutuyu <paramref name="seconds"/> kadar ilerletir (testler ve kare adımı da bunu çağırır).</summary>
        public void Step(float seconds)
        {
            Queue.Step(seconds);
            var line = queue.Shown;
            var t = RaidTheme.Active;
            if (group != null) group.alpha = queue.Alpha;
            if (covers != null) covers.alpha = 1 - queue.Alpha;
            if (line == null || t == null) { written = null; return; }
            bool fresh = line != written;
            if (fresh || line.Hit != writtenHit) Write(t, line);
            if (fresh) Spoken?.Invoke(line);
            var tint = t.Get(Key + TintKey(line.Voice));
            if (ground != null) ground.Set(tint, queue.Flash);
            if (wave != null) wave.Set(tint, line.Voice == RadioVoice.Machine, queue.Talk, queue.Age, next);
            // Açılırken alttan yerine oturur
            if (box != null) box.anchoredPosition = new Vector2(Aside(), t.Number(Key + "bottomPx", 16) - t.Number(Key + "risePx", 6) * (1 - queue.Alpha));
        }

        /// <summary>Ortadan kayma: kutu iki yandaki panellere binmez.</summary>
        float Aside()
        {
            if (Room == Vector2.zero || !(box.parent is RectTransform parent)) return 0;
            float half = parent.rect.width / 2, wide = box.sizeDelta.x / 2;
            return Mathf.Max(Room.x + wide - half, Mathf.Min(0, half - Room.y - wide));
        }

        /// <summary>Sürelerin tokenları; tema yoksa ya da içe aktarılmadıysa fragmandaki değerler.</summary>
        public static RadioQueue.Times Times(TokenTheme t)
        {
            const string T = Key + "time.";
            var d = RadioQueue.Times.Default;
            if (t == null || !t.TryNumber(T + "fadeInS", out _)) return d;
            return new RadioQueue.Times
            {
                FadeIn = t.Number(T + "fadeInS", d.FadeIn), FadeOut = t.Number(T + "fadeOutS", d.FadeOut), Flash = t.Number(T + "flashS", d.Flash),
                LifeBase = t.Number(T + "lifeBaseS", d.LifeBase), LifePerLetter = t.Number(T + "lifePerLetterS", d.LifePerLetter),
                LifeMin = t.Number(T + "lifeMinS", d.LifeMin), LifeMax = t.Number(T + "lifeMaxS", d.LifeMax),
                OrderLeast = t.Number(T + "orderLeastS", d.OrderLeast), MachineLeast = t.Number(T + "machineLeastS", d.MachineLeast),
                TalkPerLetter = t.Number(T + "talkPerLetterS", d.TalkPerLetter), TalkMin = t.Number(T + "talkMinS", d.TalkMin),
                TalkMax = t.Number(T + "talkMaxS", d.TalkMax), Pulse = t.Number(T + "pulseS", d.Pulse), TalkFade = t.Number(T + "talkFadeS", d.TalkFade),
            };
        }

        public static string TintKey(RadioVoice voice) => voice == RadioVoice.Order ? "order" : voice == RadioVoice.Team ? "team" : "machine";

        void Write(RaidTheme t, RadioLine line)
        {
            written = line;
            writtenHit = line.Hit;
            bool machine = line.Voice == RadioVoice.Machine;
            Color tint = t.Get(Key + TintKey(line.Voice)), ink = t.Get(Key + "ink");
            if (ground != null)
                ground.Configure(t.Get(Key + "ground"), t.Number(Key + "bar.widthPx", 5), t.Number(Key + "bar.flashPx", 5),
                    t.Number(Key + "bar.wash", .12f), t.Number(Key + "bar.washReach", .5f));
            if (wave != null) wave.LineWidth = t.Number(Key + "wave.linePx", 2);

            head.text = line.Head;
            Paint(t, head, tint);
            text.text = line.Text;
            Paint(t, text, ink);
            // Vuruşun yeri baştan ayrılır: “−2” gelince kutu genişlemez
            bool struck = !string.IsNullOrEmpty(line.Hit);
            if (hit.gameObject.activeSelf != struck) hit.gameObject.SetActive(struck);
            hit.text = line.Hit ?? string.Empty;
            hit.fontSize = t.Number(Key + "hitFontPx", 34);
            Paint(t, hit, tint);

            float left = t.Number(Key + "padLeftPx", 40), right = t.Number(Key + "padRightPx", 42), gap = machine ? t.Number(Key + "hitRoomPx", 72) : 0;
            float size = t.Number(Key + "textFontPx", 34), least = t.Number(Key + "minFontPx", 24);
            float widest = t.Number(Key + "maxWidthPx", 1060);
            if (Room != Vector2.zero && box.parent is RectTransform parent) widest = Mathf.Min(widest, parent.rect.width - Room.x - Room.y);
            float most = widest - left - right - gap;
            text.fontSize = size;
            float wide = text.GetPreferredValues(line.Text ?? string.Empty).x;
            if (wide > most)
            {
                text.fontSize = Mathf.Max(least, size * most / wide);
                wide = Mathf.Min(most, text.GetPreferredValues(line.Text).x);
            }
            text.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(wide), text.rectTransform.sizeDelta.y);
            hit.rectTransform.anchoredPosition = new Vector2(left + wide + t.Number(Key + "hitGapPx", 24), hit.rectTransform.anchoredPosition.y);
            // Başlığın sağında dalgaya yer kalır: uzun adda kutu genişler
            float headed = Mathf.Min(widest, Mathf.Ceil(left + head.GetPreferredValues(line.Head ?? string.Empty).x + t.Number(Key + "headRoomPx", 0)));
            box.sizeDelta = new Vector2(Mathf.Max(t.Number(Key + "minWidthPx", 600), headed, Mathf.Ceil(left + wide + gap + right)), t.Number(Key + "heightPx", 104));
        }

        // Çelik HUD'un yazıları gibi: açık mürekkep ince malzemeyle
        static void Paint(RaidTheme t, TMP_Text label, Color ink)
        {
            if (t.steelText != null) t.steelText.Paint(label, ink);
            else label.color = ink;
        }
    }
}
