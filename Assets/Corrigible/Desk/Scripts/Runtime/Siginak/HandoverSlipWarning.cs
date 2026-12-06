using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Devir fişi yüzünün UYARILAR satırı (Rev6 · S35; Ek 4 · E3 7d): çerçevesiz; solda renkli önek (“KAPI ·”, “İFŞA ·”; CP-Bold; tehdit
    /// kırmızı, öteki amber) ve satır içinde önekten sonra başlayan, asılı girintiyle saran metin (LF-Regular; tasarımda ortak sütun yok). Yüz (<see cref="HandoverSlipFace"/>) havuzdan çoğaltır, dikey yerini ve
    /// kıvrım ofsetini verir; satır kendi içini yerleştirir.
    /// </summary>
    public sealed class HandoverSlipWarning : MonoBehaviour
    {
        [Tooltip("Önek (CP-Bold; rengi türden).")]
        [SerializeField] TMP_Text prefixText;
        [Tooltip("Metin (LF-Regular; önek sütunundan başlar, sarar).")]
        [SerializeField] TMP_Text text;

        float height, firstBaseline, textX;
        int lines;

        public RectTransform Rect => (RectTransform)transform;
        public TMP_Text PrefixText => prefixText;
        public TMP_Text Text => text;
        /// <summary>Son yerleşimdeki yükseklik (mm) ve metnin satır sayısı.</summary>
        public float HeightMm => height;
        public int LineCount => lines;
        /// <summary>İlk satırın tabanı (satırın üstünden mm) ve metnin başladığı x (önekin genişliği + boşluk).</summary>
        public float FirstBaselineMm => firstBaseline;
        public float TextXMm => textX;

        /// <summary>Kurucunun (tek seferlik editör script'i) bağlaması.</summary>
        public void Configure(TMP_Text prefix, TMP_Text body)
        {
            prefixText = prefix; text = body;
        }

        /// <summary>Önekin tek satırdaki genişliği (mm).</summary>
        public float PrefixWidth(string prefix, HandoverSlipMetrics m)
        {
            if (prefixText == null || string.IsNullOrEmpty(prefix)) return 0f;
            HandoverSlipText.Style(prefixText, m.warnPrefixEmMm, m.warnPrefixSpacingEm * 100f, prefixText.color, false);
            return HandoverSlipText.Width(prefixText, prefix);
        }

        /// <summary>
        /// Satırı yazar (Ek 4 · E3 7d, tasarım K6): önek x 0'da, metin satır içinde önekin ölçülen genişliği + <c>warnPrefixGap</c>'te
        /// başlar (ortak sütun yok; ortak taban çizgisi) ve <paramref name="width"/> − başlangıç genişlikte asılı girintiyle sarar;
        /// yüksekliği (mm) döner.
        /// </summary>
        public float Apply(string prefix, string body, Color prefixInk, HandoverSlipMetrics m, HandoverSlipPalette p, float width)
        {
            float line = m.warnLineMm;
            HandoverSlipText.Style(prefixText, m.warnPrefixEmMm, m.warnPrefixSpacingEm * 100f, prefixInk, false);
            HandoverSlipText.Style(text, m.warnTextEmMm, 0, p.ink, true, line);
            float b = Mathf.Max(HandoverSlipText.Baseline(prefixText, m.warnPrefixEmMm, line), HandoverSlipText.Baseline(text, m.warnTextEmMm, line));

            HandoverSlipText.Set(prefixText, prefix);
            float pw = prefixText != null ? HandoverSlipText.Width(prefixText, prefix) : 0f;
            if (prefixText != null)
                HandoverSlipText.PlaceLine(prefixText, 0, b, Mathf.Max(0.01f, pw), line, TextAlignmentOptions.BaselineLeft);
            textX = Mathf.Min(pw > 0 ? pw + m.warnPrefixGapMm : 0f, 0.45f * width);
            HandoverSlipText.Set(text, body);
            HandoverSlipText.PlaceLine(text, textX, b, Mathf.Max(1f, width - textX), line, TextAlignmentOptions.BaselineLeft);
            lines = Mathf.Max(1, HandoverSlipText.Lines(text));
            height = lines * line;
            firstBaseline = b;

            var rt = Rect;
            var size = new Vector2(width, height);
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            return height;
        }
    }
}
