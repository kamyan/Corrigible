using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Son şalterin gerekçe plakası (KOS aşama 6): pirinç plakanın iki satırı ve üzerine gelme satırı. İlk satır şalterin adı
    /// ("SON ŞALTER" / "LAST SWITCH"; kendi anahtarı "son şalter", DeskLocText değil burada yazılır). Oyunun adı ayrıdır: 23 Aralık 2026'dan beri
    /// iki dilde CORRIGIBLE, eski "SON ŞALTER" başlık anahtarı tablodan kalktı.
    /// İkinci satır açıkken "açık · çek", kapak kalkıkken "BAĞLANTI · kolu indir", kol inikken "BAĞLANTI · damgala", kilitliyken kısa
    /// nedeni ("mühürlü · 7/12 bölge", finalde "kanat 2/3 · İFŞA 4/6") yazar (Mars finali). Açık şalterde mürekkep
    /// kırmızı (<c>lastSwitch.plate.line2InkEvac</c>; geri alınmaz karar), değilse <c>lastSwitch.plate.line2Ink</c>. Kilit ve çeşit metinleri köprüden o anki
    /// dilde gelir (köprü her karede yeniden verir); plakanın kendi kısa metinleri burada çevrilir. Simülasyonu görmez.
    /// Rev6 Aşama 3 (KLS): birinci satır CP 52 px, ikinci satır 366 px genişliğe 40 → 26 px tek satır sığar, 26 px'te de sığmayan
    /// (EN) metin iki satıra kırılır (<c>lastSwitch.plate.*</c>; px'ler KLS pozunda, <see cref="FontPerPx"/> ve <see cref="RectPerPx"/>
    /// tek seferlik sahne script'inin ölçtüğü oranlar).
    /// Ek 4 · E4 4c: satırlar Ek 3 modelinin tabelasında; mürekkep tasarımın #2A2620 / #9A1E14'ü (tokenlar). <see cref="Fit"/> yalnız
    /// yatay hizayı yazar, düşey hiza TMP'nin kendi ayarı (tabelada taban çizgisi: satır boyu değişse de taban yerinde kalır).
    /// </summary>
    public sealed class LastSwitchPlate : MonoBehaviour
    {
        [Tooltip("Birinci satır: şalterin adı (o anki dilde, büyük harf).")]
        [SerializeField] TMP_Text line1;
        [SerializeField] TMP_Text line2;
        [SerializeField] DeskTarget target;
        [Header("Rev6 · KLS plaka tipografisi (lastSwitch.plate)")]
        [Tooltip("TMP yazı boyu / KLS pozunda (rig slotu, 1080 satır) 1 px em. Tek seferlik script ölçer; 0 ise boy yazılmaz.")]
        [SerializeField] float fontPerPx;
        [Tooltip("İkinci satırın yerel genişlik birimi / KLS pozunda 1 px (yatay). Tek seferlik script ölçer.")]
        [SerializeField] float rectPerPx;

        bool fitted;

        /// <summary>Plakada o an yazan metin.</summary>
        public string Text { get; private set; } = string.Empty;
        /// <summary>Üzerine gelme satırı.</summary>
        public string Line { get; private set; } = string.Empty;
        /// <summary>Son gösterilen durum.</summary>
        public ShiftPhase Phase { get; private set; } = ShiftPhase.Ready;
        public TMP_Text Line1 => line1;
        public TMP_Text Line2 => line2;
        public DeskTarget Target => target;
        /// <summary>TMP yazı boyu / KLS pozunda 1 px (testler).</summary>
        public float FontPerPx => fontPerPx;
        /// <summary>İkinci satırın yerel genişliği / KLS pozunda 1 px (testler).</summary>
        public float RectPerPx => rectPerPx;

        /// <summary>Tek seferlik sahne script'i ve testler bağlar.</summary>
        public void Configure(TMP_Text line, DeskTarget clickTarget, TMP_Text name = null)
        {
            line2 = line;
            target = clickTarget;
            if (name != null) line1 = name;
        }

        /// <summary>Şalterin adı, o anki dilde ("SON ŞALTER" / "LAST SWITCH").</summary>
        public static string Name => DeskText.Upper(Loc.T("son şalter"));


        /// <param name="phase">Şalterin durumu.</param>
        /// <param name="lockPlate">Kilitliyken kısa neden; kilit yoksa null.</param>
        /// <param name="lockLine">Kilitliyken uzun neden (üzerine gelme satırı).</param>
        /// <param name="variantPlate">Açık şalterin kısa satırı.</param>
        /// <param name="variantLine">Açık şalterin uzun satırı (üzerine gelme satırı).</param>
        /// <param name="alarm">Mürekkep kırmızı (açık şalter: geri alınmaz karar).</param>
        public void Show(ShiftPhase phase, string lockPlate, string lockLine, string variantPlate, string variantLine, bool alarm)
        {
            Phase = phase;
            string text, line;
            switch (phase)
            {
                case ShiftPhase.Locked:
                    text = lockPlate ?? string.Empty;
                    line = lockLine ?? text;
                    break;
                case ShiftPhase.CoverUp:
                    // Kolu indireceği an da çeşit plakada okunur (teleks ve kenar şeridi KLS'de kadraj dışında)
                    text = Loc.T("BAĞLANTI · kolu indir");
                    line = variantLine;
                    break;
                case ShiftPhase.Waiting:
                    text = Loc.T("BAĞLANTI · damgala");
                    line = variantLine;
                    break;
                case ShiftPhase.Rejecting:
                    text = Loc.T("çekilemedi");
                    line = lockLine ?? variantLine;
                    break;
                default:
                    text = variantPlate ?? string.Empty;
                    line = variantLine;
                    break;
            }
            Text = text;
            Line = line ?? string.Empty;
            bool refit = !fitted;
            if (line1 != null)
            {
                string name = Name;
                if (line1.text != name) { line1.text = name; refit = true; }   // dil değişti
            }
            if (line2 != null)
            {
                if (line2.text != text) { line2.text = text; refit = true; }
                if (refit) { fitted = true; Fit(text); }
                var theme = SiginakTheme.Active;
                if (theme != null)
                    line2.color = theme.ColorOf(alarm && phase != ShiftPhase.Locked ? "lastSwitch.plate.line2InkEvac" : "lastSwitch.plate.line2Ink");
            }
            if (target != null) target.LineOverride = Line;
        }

        static float Num(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        /// <summary>
        /// Rev6 KLS (PROMPT Aşama 3 › KLS): birinci satır CP 52 px; ikinci satır 366 px genişliğe 40 px'ten 26 px'e tek satır sığar,
        /// 26 px'te de sığmazsa (EN) iki satıra kırılır (<c>lastSwitch.plate.enWrapBelowMin</c>). px'ler KLS pozunda
        /// (<see cref="fontPerPx"/>, <see cref="rectPerPx"/>); oranlar ölçülmemişse (0) boylara dokunmaz.
        /// </summary>
        void Fit(string text)
        {
            if (fontPerPx <= 0 || rectPerPx <= 0) return;
            float p1 = Num("lastSwitch.plate.line1Px", 52), pMax = Num("lastSwitch.plate.line2Px[0]", 40),
                  pMin = Num("lastSwitch.plate.line2Px[1]", 26), fit = Num("lastSwitch.plate.line2FitPx", 366);
            var theme = SiginakTheme.Active;
            bool wrap = theme == null || theme.Bool("lastSwitch.plate.enWrapBelowMin", true);
            if (line1 != null) { line1.enableAutoSizing = false; line1.fontSize = p1 * fontPerPx; }
            if (line2 == null) return;
            float max = pMax * fontPerPx, min = pMin * fontPerPx, width = fit * rectPerPx;
            var r = line2.rectTransform;
            // İki satır 26 px sığacak yükseklik (kırılan EN metni)
            r.sizeDelta = new Vector2(width, Mathf.Max(r.sizeDelta.y, 2.5f * pMin * rectPerPx));
            line2.enableAutoSizing = false;
            line2.textWrappingMode = TextWrappingModes.NoWrap;
            line2.horizontalAlignment = HorizontalAlignmentOptions.Center;
            line2.fontSize = max;
            float w = string.IsNullOrEmpty(text) ? 0 : line2.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x;
            // Tercih genişliği boyla doğrusal: sığmayan metin genişliğe oranla küçülür
            float size = w <= width || w <= 0 ? max : max * width / w;
            if (size >= min) { line2.fontSize = size; return; }
            line2.fontSize = min;
            if (wrap) line2.textWrappingMode = TextWrappingModes.Normal;
        }
    }
}
