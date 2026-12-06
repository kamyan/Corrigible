using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Devir fişi yüzünün GÖREVLER satırı (Rev6 · S35; Ek 4 · E3 7d): solda etiket sütunu (SAHA, ÜRETİM, MUTFAK, GÖZETİM, BOŞTA;
    /// LF-Medium, koyu, aralıklı), sağında adlar (CP-Bold, sarar) ve altında ayrıntı (LF-Regular, ikincil renk, sarar: eşyalar, üretim,
    /// dinleme, durum ekleri); son satır dışında altta noktalı ayraç. Etiket ile adların ilk satırı ortak taban çizgisinde. Yüz (<see cref="HandoverSlipFace"/>)
    /// havuzdan çoğaltır, dikey yerini ve kıvrım ofsetini verir; satır kendi içini yerleştirir (mm, sol üst orijin, y aşağı).
    /// Punto küçülmez, satır uzar.
    /// </summary>
    public sealed class HandoverSlipRow : MonoBehaviour
    {
        [Tooltip("Görev etiketi (SAHA…; LF-SemiBold).")]
        [SerializeField] TMP_Text labelText;
        [Tooltip("Adlar (CP-Bold; sarar).")]
        [SerializeField] TMP_Text nameText;
        [Tooltip("Ayrıntı (LF-Regular; sarar; boşsa kapalı).")]
        [SerializeField] TMP_Text detailText;
        [Tooltip("Satır altı ince çizgi (son satırda kapalı).")]
        [SerializeField] Image rule;

        float height, lastBaseline;

        public RectTransform Rect => (RectTransform)transform;
        public TMP_Text LabelText => labelText;
        public TMP_Text NameText => nameText;
        public TMP_Text DetailText => detailText;
        public Image Rule => rule;
        /// <summary>Son yerleşimdeki yükseklik (mm; noktalı ayracın ortası satırın altında).</summary>
        public float HeightMm => height;
        /// <summary>Son yerleşimde satırın son yazı tabanı (satırın üstünden mm; ayrıntı varsa ayrıntının son satırı).</summary>
        public float LastBaselineMm => lastBaseline;

        /// <summary>Kurucunun (tek seferlik editör script'i) bağlaması.</summary>
        public void Configure(TMP_Text label, TMP_Text names, TMP_Text detail, Image line)
        {
            labelText = label; nameText = names; detailText = detail; rule = line;
        }

        /// <summary>
        /// Satırı yazar ve içini <paramref name="width"/> mm genişliğe yerleştirir; yüksekliği (mm) döner. Satırın kendi konumuna
        /// dokunmaz (yüz verir). Ek 4 · E3 7d (tasarım K6): etiket (LF 500, koyu) ve adın ilk satırı satırın üstünden
        /// <c>dutyNext</c>'te ortak tabanda; ayrıntı adın son tabanından <c>dutyDetailGap</c> aşağıda; satırın altı (noktalı ayracın ortası)
        /// son tabandan <c>dutyRuleGap</c> aşağıda. Sonraki satırın tabanı ayraçtan <c>dutyNext</c> aşağıda: tek satırlık ad ve ayrıntıda
        /// adım detailGap + ruleGap + next (57,5 px). <paramref name="drawRule"/>: ayraç.
        /// </summary>
        public float Apply(HandoverSlipLines.Duty d, HandoverSlipMetrics m, HandoverSlipPalette p, float width, bool drawRule)
        {
            d ??= new HandoverSlipLines.Duty();
            float col = m.dutyLabelColumnMm, nw = Mathf.Max(1f, width - col), line = m.nameLineMm;
            HandoverSlipText.Style(labelText, m.dutyLabelEmMm, m.dutyLabelSpacingEm * 100f, p.dutyLabel, false);
            HandoverSlipText.Style(nameText, m.nameEmMm, 0, p.ink, true, line);

            float b = m.dutyNextMm;
            HandoverSlipText.Set(labelText, d.Label);
            HandoverSlipText.PlaceLine(labelText, 0, b, col, line, TextAlignmentOptions.BaselineLeft);
            HandoverSlipText.Set(nameText, d.Names);
            HandoverSlipText.PlaceLine(nameText, col, b, nw, line, TextAlignmentOptions.BaselineLeft);
            float last = b + (Mathf.Max(1, HandoverSlipText.Lines(nameText)) - 1) * line;

            bool detail = !string.IsNullOrEmpty(d.Detail);
            SetActive(detailText, detail);
            if (detail)
            {
                HandoverSlipText.Style(detailText, m.detailEmMm, 0, p.secondary, true, m.detailLineMm);
                HandoverSlipText.Set(detailText, d.Detail);
                float db = last + m.dutyDetailGapMm;
                HandoverSlipText.PlaceLine(detailText, col, db, nw, m.detailLineMm, TextAlignmentOptions.BaselineLeft);
                last = db + (Mathf.Max(1, HandoverSlipText.Lines(detailText)) - 1) * m.detailLineMm;
            }
            else HandoverSlipText.Set(detailText, string.Empty);
            lastBaseline = last;
            float y = last + m.dutyRuleGapMm;

            SetActive(rule, drawRule);
            if (drawRule)
                PlaceBox(rule, 0, y - m.patternMm / 2, width, m.patternMm, new Color(p.ink.r, p.ink.g, p.ink.b, p.ink.a * p.dutyRuleAlpha));

            height = y;
            var rt = Rect;
            var size = new Vector2(width, height);
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            return height;
        }

        // ---------------------------------------------------------------- yardımcılar

        static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        static void PlaceBox(Graphic g, float x, float y, float w, float h, Color colour)
        {
            if (g == null) return;
            HandoverSlipText.Place(g.rectTransform, x, y, w, h, new Vector2(0, 1));
            if (g.color != colour) g.color = colour;
        }
    }
}
