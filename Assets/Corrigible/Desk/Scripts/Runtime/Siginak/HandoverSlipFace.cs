using System;
using System.Collections.Generic;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Devir fişinin yüzü (Revizyon 3 · R19c, PLAN W3, Karar D4-A; Rev6 · S35 dört bölüm). İki kullanımı var:
    /// <list type="bullet">
    /// <item>Dünya yüzü (<c>HandoverSlipView</c>): World Space tuval, 1 birim = 1 tasarım mm'si, sol üst orijin, y aşağı; tasarım 173,33 ×
    /// 150 mm (832 × 720 px @4,8), tuval dünyada ×1,5 (<see cref="HandoverSlipMetrics.worldScale"/>, <see cref="CanvasScale"/>) = teleks
    /// kâğıdının 260 × 225 mm'si. Işın almaz. Kıvrım (D §0.5): her öğe kendi üst kenarındaki kâğıdın 0,4 mm önünde (<see cref="CurlZ"/>).
    /// Alt bloğu aşan satırlar gizlenir (<see cref="HandoverSlipMetrics.clipOverflow"/>; yakından ekran kâğıdı okunur).</item>
    /// <item>Ekran yüzü (<c>HeldSlipFace</c>, Rev6 K6): elde gösterilen ekran kâğıdının (<see cref="HeldSlipOverlay"/>) yüzü; tuvalsiz,
    /// ölçek 4,8 (1 mm = 4,8 px @1080p), kıvrım yok; içerik sığmazsa kâğıt aşağı uzar (<see cref="HandoverSlipMetrics.maxHeightMm"/>,
    /// <see cref="HeightMm"/>).</item>
    /// </list>
    /// <see cref="Bind"/> veriyi <see cref="HandoverSlipFormat.Format"/> ile o anki dilde satırlara çevirir ve yukarıdan aşağı dizer
    /// (Ek 4 · E3 7d, tasarım K6): künye, altında çift çizgi, iki alanlı başlık ("V.014" büyük, " → V.015" küçük; alt başlık yok),
    /// GÖREVLER (<see cref="HandoverSlipRow"/>; noktalı ayraç), 2 px koyu çizginin altında ERZAK | İYİLEŞME iki sütunu, UYARILAR
    /// (<see cref="HandoverSlipWarning"/>; önek satır içinde), alta yaslı kesik çizgi ve ortalı tek alt satır (eylem satırı yok). Satır
    /// sarar, punto küçülmez, otomatik punto yok. Dil değişince
    /// (<c>DeskLoc.Changed</c>) aynı veriyi yeniden yazar. Nesne kapalıyken gelen bağlama açıldıktan sonraki ilk karede (ya da
    /// <see cref="EnsureLaidOut"/> ile) uygulanır. Yüz <c>Loc</c> çağırmaz; sözcükler biçimleyiciden gelir. Renkler ve ölçüler
    /// prefab'da serileştirilir (kurucu token'dan yazar).
    /// </summary>
    public sealed class HandoverSlipFace : MonoBehaviour
    {
        const float Eps = 0.01f;

        [Tooltip("Yüz kökü (dünyada World Space tuval 173,33 × 150 birim, ölçek 0,0015; ekranda ölçek 4,8). Sol üst pivot.")]
        [SerializeField] RectTransform face;
        [Tooltip("Yazıların kökü (yüzün çocuğu, yüzü kaplar); boş yüzde kapalı.")]
        [SerializeField] RectTransform content;

        [Header("Başlık")]
        [SerializeField] TMP_Text headerLeft;
        [SerializeField] TMP_Text headerRight;
        [SerializeField] TMP_Text title;
        [Tooltip("Ek 4 · E3 7d: başlığın yanındaki küçük alan (“ → V.015”); büyük alanın ölçülen genişliğinden sonra başlar.")]
        [SerializeField] TMP_Text titleNext;
        [Tooltip("Ek 4 · E3 7d (cevap Q8: tasarım): alt başlık gösterilmez; alan kapalı kalır.")]
        [SerializeField] TMP_Text subtitle;
        [Tooltip("Künyenin altındaki çift çizginin kalın çizgisi (report.head.rule; Rev6: mürekkep; kırmızı yalnız tehdit).")]
        [SerializeField] Image redRule;
        [Tooltip("Ek 4 · E3 7d: künyenin altındaki çift çizginin ince çizgisi (report.head.rule.thin).")]
        [SerializeField] Image headRuleThin;

        [Header("Bölümler (S35)")]
        [SerializeField] TMP_Text dutiesLabel;
        [SerializeField] Image dutiesRule;
        [SerializeField] Image columnsRule;
        [SerializeField] TMP_Text rationsLabel;
        [SerializeField] TMP_Text rationsValue;
        [SerializeField] TMP_Text rationsDetail;
        [SerializeField] TMP_Text healingLabel;
        [SerializeField] TMP_Text healingText;
        [SerializeField] TMP_Text warningsLabel;
        [SerializeField] Image warningsRule;

        [Header("Şablonlar (pasif kökün altında)")]
        [SerializeField] HandoverSlipRow dutyTemplate;
        [SerializeField] HandoverSlipWarning warningTemplate;

        [Header("Alt")]
        [SerializeField] Image footerRule;
        [SerializeField] TMP_Text footer;
        [Tooltip("Eylem satırının çift çizgisi: üst ve alt 1 px'lik çizgi.")]
        [SerializeField] Image actionRuleTop;
        [SerializeField] Image actionRuleBottom;
        [SerializeField] Image actionIcon;
        [SerializeField] TMP_Text action;

        [Header("Ölçüler ve renkler (kurucu prefab'a yazar)")]
        [SerializeField] HandoverSlipMetrics layout = new HandoverSlipMetrics();
        [SerializeField] HandoverSlipPalette palette = new HandoverSlipPalette();

        /// <summary>Bütün fiş yüzlerinde gerçekleşen yerleşim sayısı (önbellekten dönmeyen bağlamalar; test ve başarım).</summary>
        public static int LayoutCount;

        readonly List<HandoverSlipRow> dutyRows = new List<HandoverSlipRow>();
        readonly List<HandoverSlipWarning> boxes = new List<HandoverSlipWarning>();
        int usedDuties, usedBoxes;
        string cachedKey, cachedLang;
        bool laidOut, pending, subscribed;

        /// <summary>Yüzde yazan veri (null: boş yüz).</summary>
        public HandoverSlipFacts Facts { get; private set; }
        /// <summary>Son yerleşimin satırları (dil o anki dil).</summary>
        public HandoverSlipLines Lines { get; private set; }
        /// <summary>İçerik alt bloğu aştı (en son kutu “… +n” ile kesildikten sonra ve kâğıt uzadıktan sonra bile).</summary>
        public bool Overflowing { get; private set; }
        /// <summary>İçeriğin (son satırın) alt kenarı (fişin üstünden mm).</summary>
        public float ContentBottomMm { get; private set; }
        /// <summary>Alta yaslı alt bloğun üstü (alt çizginin üstündeki boşluk dahil; içerik bunu aşmamalı).</summary>
        public float FooterTopMm { get; private set; }
        /// <summary>Son ad taşıyan kutu kesildiyse kutuda kalan ad sayısı; kesilmediyse −1.</summary>
        public int CutNames { get; private set; } = -1;
        /// <summary>Son yerleşimin kâğıt boyu (tasarım mm; ekran yüzünde içerik sığmazsa <see cref="HandoverSlipMetrics.maxHeightMm"/>'ye dek uzar).</summary>
        public float HeightMm { get; private set; }
        /// <summary>Dünya yüzünde alt bloğu aştığı için gizlenen öğe sayısı (<see cref="HandoverSlipMetrics.clipOverflow"/>).</summary>
        public int ClippedCount { get; private set; }
        /// <summary>UYARILAR metinlerinin başladığı x (satır yereli, mm): en geniş önek + boşluk.</summary>
        public float WarningPrefixColumnMm { get; private set; }

        public HandoverSlipMetrics Layout => layout;
        public HandoverSlipPalette Palette => palette;
        public RectTransform FaceRect => face;
        public RectTransform Content => content;
        public TMP_Text HeaderLeft => headerLeft;
        public TMP_Text HeaderRight => headerRight;
        public TMP_Text Title => title;
        public TMP_Text TitleNext => titleNext;
        public TMP_Text Subtitle => subtitle;
        public Image RedRule => redRule;
        public Image HeadRuleThin => headRuleThin;
        public TMP_Text DutiesLabel => dutiesLabel;
        public Image DutiesRule => dutiesRule;
        public Image ColumnsRule => columnsRule;
        public TMP_Text RationsLabel => rationsLabel;
        public TMP_Text RationsValue => rationsValue;
        public TMP_Text RationsDetail => rationsDetail;
        public TMP_Text HealingLabel => healingLabel;
        public TMP_Text HealingText => healingText;
        public TMP_Text WarningsLabel => warningsLabel;
        public Image WarningsRule => warningsRule;
        public Image FooterRule => footerRule;
        public TMP_Text Footer => footer;
        public Image ActionRuleTop => actionRuleTop;
        public Image ActionRuleBottom => actionRuleBottom;
        public Image ActionIcon => actionIcon;
        public TMP_Text Action => action;
        public HandoverSlipRow DutyTemplate => dutyTemplate;
        public HandoverSlipWarning WarningTemplate => warningTemplate;

        /// <summary>Kullanılan GÖREVLER satırları (yukarıdan aşağı).</summary>
        public IReadOnlyList<HandoverSlipRow> DutyRows => dutyRows.GetRange(0, usedDuties);
        /// <summary>Kullanılan UYARILAR satırları.</summary>
        public IReadOnlyList<HandoverSlipWarning> Warnings => boxes.GetRange(0, usedBoxes);

        /// <summary>18 px sınıfındaki adlar: kullanılan GÖREVLER satırlarının adları (punto taraması, D9: gövde ≥ 18).</summary>
        public IEnumerable<TMP_Text> NameTexts
        {
            get
            {
                for (int i = 0; i < usedDuties; i++) if (dutyRows[i] != null && dutyRows[i].NameText != null) yield return dutyRows[i].NameText;
            }
        }

        /// <summary>Öteki görünür yazılar (D9: ikincil ≥ 14; ekran yüzünde gövde 18 px tasarımdır).</summary>
        public IEnumerable<TMP_Text> ValueTexts
        {
            get
            {
                var names = new HashSet<TMP_Text>(NameTexts);
                if (content == null) yield break;
                foreach (var t in content.GetComponentsInChildren<TMP_Text>(false))
                    if (!names.Contains(t) && !string.IsNullOrEmpty(t.text)) yield return t;
            }
        }

        /// <summary>Kurucunun (tek seferlik editör script'i) ölçü ve renk yazımı.</summary>
        public void Configure(HandoverSlipMetrics metrics, HandoverSlipPalette colours)
        {
            if (metrics != null) layout = metrics;
            if (colours != null) palette = colours;
            cachedKey = null;
        }

        // ================================================================== bağlama

        /// <summary>Veriyi yüze yazar; null boş yüz bırakır. Veri ve dil önceki bağlamayla aynıysa hiçbir şey yapmaz.</summary>
        public void Bind(HandoverSlipFacts facts)
        {
            Facts = facts;
            string key = facts != null ? JsonUtility.ToJson(facts) : null;
            if (laidOut && !pending && key == cachedKey && cachedLang == Loc.Lang) return;
            cachedKey = key;
            cachedLang = Loc.Lang;
            Apply();
        }

        /// <summary>Aynı veriyi o anki dilde yeniden yazar (dil değişimi; önbelleği atlar).</summary>
        public void Refresh()
        {
            cachedLang = Loc.Lang;
            Apply();
        }

        /// <summary>Bekleyen (kapalıyken gelmiş) bağlamayı şimdi uygular; nesne kapalıysa bir şey yapmaz. Katman yüksekliği okumadan önce çağırır.</summary>
        public void EnsureLaidOut()
        {
            if (pending && gameObject.activeInHierarchy) Relayout();
        }

        void Apply()
        {
            if (!gameObject.activeInHierarchy) { pending = true; return; }
            Relayout();
        }

        void OnEnable()
        {
            // Kapalıyken dil değiştiyse (abonelik kapalıydı) açıldıktan sonraki ilk karede o anki dilde yeniden yazılır
            if (laidOut && cachedLang != Loc.Lang) { cachedLang = Loc.Lang; pending = true; }
            if (subscribed) return;
            DeskLoc.Instance.Changed += OnLanguageChanged;
            subscribed = true;
        }

        // Kapalıyken gelen bağlama: açıldıktan sonraki ilk karede (çocuk yazılar o zaman uyanmış olur; OnEnable'da değil)
        void LateUpdate()
        {
            if (pending && gameObject.activeInHierarchy) Relayout();
        }

        void OnDisable()
        {
            if (!subscribed) return;
            DeskLoc.Instance.Changed -= OnLanguageChanged;
            subscribed = false;
        }

        void OnLanguageChanged()
        {
            if (this == null) { DeskLoc.Instance.Changed -= OnLanguageChanged; return; }
            if (!laidOut && !pending) return;
            Refresh();
        }

        // ================================================================== yerleşim

        /// <summary>Yüz tuvalinin yerel ölçeği: 1 tasarım mm'si = 0,001 · <see cref="HandoverSlipMetrics.worldScale"/> m.</summary>
        public static float CanvasScale(HandoverSlipMetrics m) => 0.001f * (m != null && m.worldScale > 0 ? m.worldScale : 1f);

        /// <summary>Yüz tuvalinin sol üst köşesi (modelin yereli, m): dünya ölçüsünün yarısı sola ve yukarı, modelin düz düzleminde.</summary>
        public static Vector3 CanvasCorner(HandoverSlipMetrics m)
        {
            var size = m != null ? m.WorldSizeMm : new Vector2(260, 225);
            return new Vector3(-size.x * 0.0005f, size.y * 0.0005f, 0f);
        }

        /// <summary>Kıvrım ofseti: üst kenarı fişin üstünden <paramref name="yTopMm"/> mm'de olan öğenin tuval yereli z'si (mm; ekran yüzünde 0).</summary>
        public static float CurlZ(float yTopMm, HandoverSlipMetrics m)
        {
            float h = m != null && m.sizeMm.y > 0 ? m.sizeMm.y : 150f;
            float t = Mathf.Clamp01((h - yTopMm) / h);
            return -((m != null ? m.curlMm : 4f) * t * t + (m != null ? m.liftMm : 0.4f));
        }

        void Relayout()
        {
            pending = false;
            laidOut = true;
            LayoutCount++;
            CutNames = -1;
            ClippedCount = 0;
            var m = layout ?? (layout = new HandoverSlipMetrics());
            var p = palette ?? (palette = new HandoverSlipPalette());
            var l = HandoverSlipFormat.Format(Facts);
            Lines = l;
            bool show = Facts != null;
            if (content != null && content.gameObject.activeSelf != show) content.gameObject.SetActive(show);
            if (!show)
            {
                Overflowing = false;
                ContentBottomMm = 0;
                HeightMm = m.sizeMm.y;
                SetFaceHeight(m, HeightMm);
                FooterTopMm = m.ContentBottomMm;
                usedDuties = usedBoxes = 0;
                WarningPrefixColumnMm = 0;
                Tight = false;
                return;
            }

            // Ek 4 · E3 7d: tasarımın aralıklarıyla sığmazsa (ekranda en çok boyda bile, dünyada sabit boyda) bir kez sıkı aralıklarla
            // (screenMetrics.tight: görev ayracı, sonraki satır, uyarı aralığı) yeniden dizilir; punto küçülmez.
            Tight = false;
            LayoutBody(l, m, p);
            if (Overflowing && m.HasTight)
            {
                Tight = true;
                CutNames = -1;
                l = HandoverSlipFormat.Format(Facts);   // ilk geçişin "… +n" kesimi geri alınır
                Lines = l;
                LayoutBody(l, m.Tightened(), p);
            }
            if (m.clipOverflow && Overflowing) Clip(FooterTopMm);
        }

        /// <summary>Son yerleşim sıkı aralıklarla mı yapıldı (tasarımın aralıklarıyla sığmadı).</summary>
        public bool Tight { get; private set; }

        void LayoutBody(HandoverSlipLines l, HandoverSlipMetrics m, HandoverSlipPalette p)
        {
            float x0 = m.ContentLeftMm, w = m.ContentWidthMm;

            // ---- künye (Ek 4 · E3 7d: tasarımın tabanında; sol ve sağ tek satır)
            SingleAt(headerLeft, l.HeaderLeft, m.headerEmMm, m.headerSpacingEm, p.label, x0, m.headerBaselineMm, TextAlignmentOptions.BaselineLeft);
            SingleAt(headerRight, l.HeaderRight, m.headerEmMm, m.headerRightSpacingEm, p.label, x0 + w, m.headerBaselineMm, TextAlignmentOptions.BaselineRight);

            // ---- künyenin altında çift çizgi (report.head.rule: kalın, boşluk, ince; mürekkep)
            InkLine(redRule, x0, m.ruleTopMm, w, m.ruleThickMm, p.red, RuleBoxPerInk);
            InkLine(headRuleThin, x0, m.ruleTopMm + m.ruleThickMm + m.ruleGapMm, w, m.ruleThinMm, p.red, RuleThinBoxPerInk);

            // ---- başlık: büyük alan ("V.014") ve yanında küçük alan (" → V.015"; büyük alanın ölçülen genişliğinden sonra başlar)
            float titleWidth = SingleAt(title, l.Title, m.titleEmMm, m.titleSpacingEm, p.ink, x0, m.titleBaselineMm, TextAlignmentOptions.BaselineLeft);
            SingleAt(titleNext, l.TitleNext, m.titleNextEmMm, m.titleNextSpacingEm, p.ink, x0 + titleWidth, m.titleBaselineMm, TextAlignmentOptions.BaselineLeft);
            HandoverSlipText.Set(subtitle, string.Empty);
            SetActive(subtitle, false);

            // ---- GÖREVLER (etiket çizgisiz; satırlar tasarımın adımıyla, aralarında noktalı ayraç)
            float sectionBaseline = m.titleBaselineMm + m.sectionFirstMm;
            SectionAt(dutiesLabel, l.DutiesLabel, x0, sectionBaseline, m, p);
            SetActive(dutiesRule, false);
            float y = sectionBaseline + m.sectionToRowMm - m.dutyNextMm;
            float lastBaseline = sectionBaseline;
            usedDuties = 0;
            for (int i = 0; i < l.Duties.Count; i++)
            {
                var row = Pooled(dutyRows, dutyTemplate, i, "Görev");
                if (row == null) break;
                float h = row.Apply(l.Duties[i], m, p, w, i < l.Duties.Count - 1);
                HandoverSlipText.Place(row.Rect, x0, y, w, h, new Vector2(0, 1), CurlZ(y, m));
                lastBaseline = y + row.LastBaselineMm;
                y += h;
                usedDuties = i + 1;
            }
            Hide(dutyRows, usedDuties);

            // ---- ERZAK | İYİLEŞME (üstünde 2 px koyu çizgi)
            float columnsRuleTop = lastBaseline + m.columnsRuleGapMm;
            InkLine(columnsRule, x0, columnsRuleTop, w, m.columnsRuleMm, Fade(p.ink, p.columnsRuleAlpha), RuleBoxPerInk);
            float colW = Mathf.Max(1f, (w - m.columnsGutterMm) / 2), xR = x0 + colW + m.columnsGutterMm;
            float labelBaseline = columnsRuleTop + m.columnsLabelGapMm;
            ColumnLabelAt(rationsLabel, l.RationsLabel, x0, labelBaseline, colW, m, p);
            ColumnLabelAt(healingLabel, l.HealingLabel, xR, labelBaseline, colW, m, p);
            float yl = WrappedAt(rationsValue, l.RationsValue, m.columnsValueEmMm, 0, p.ink, x0, labelBaseline + m.columnsValueGapMm, colW, m.columnsValueLineMm);
            yl = WrappedAt(rationsDetail, l.RationsDetail, m.detailEmMm, 0, p.soft, x0, yl + m.columnsDetailGapMm, colW, m.detailLineMm);
            float yr = WrappedAt(healingText, HealingMarkup(l.Healing, m, p), m.healEmMm, 0, p.ink, xR, labelBaseline + m.healGapMm, colW, m.healLineMm);
            float columnsBaseline = Mathf.Max(yl, yr);
            y = columnsBaseline + m.detailLineMm * DescentShare;

            // ---- UYARILAR (etiket çizgisiz; önek satır içinde, metin önekten sonra başlar: ortak sütun yok)
            float lastTop = y, textCol = 0;
            usedBoxes = 0;
            if (l.Warnings.Count > 0)
            {
                float warnLabel = columnsBaseline + m.warnSectionGapMm;
                SectionAt(warningsLabel, l.WarningsLabel, x0, warnLabel, m, p);
                SetActive(warningsRule, false);
                float baseline = warnLabel + m.warnFirstMm;
                for (int i = 0; i < l.Warnings.Count; i++)
                {
                    var box = Pooled(boxes, warningTemplate, i, "Uyarı");
                    if (box == null) break;
                    var data = l.Warnings[i];
                    float h = box.Apply(data.Prefix, data.Text, Ink(data.Kind, p), m, p, w);
                    float top = baseline - box.FirstBaselineMm;
                    lastTop = top;
                    HandoverSlipText.Place(box.Rect, x0, top, w, h, new Vector2(0, 1), CurlZ(top, m));
                    textCol = Mathf.Max(textCol, box.TextXMm);
                    y = top + h;
                    baseline = y + m.warnGapMm + box.FirstBaselineMm;
                    usedBoxes = i + 1;
                }
            }
            else
            {
                SetActive(warningsLabel, false);
                SetActive(warningsRule, false);
            }
            Hide(boxes, usedBoxes);
            WarningPrefixColumnMm = textCol;

            // ---- alt blok (alta yaslı); ekran yüzünde içerik sığmazsa kâğıt aşağı uzar
            float height = m.sizeMm.y;
            FooterTopMm = LayoutFooter(l, m, p, height);
            if (y > FooterTopMm + Eps && m.maxHeightMm > height)
            {
                height = Mathf.Min(m.maxHeightMm, height + (y - FooterTopMm));
                FooterTopMm = LayoutFooter(l, m, p, height);
            }
            HeightMm = height;
            SetFaceHeight(m, height);

            // ---- taşma (D9-A): son ad taşıyan kutunun adları "… +n"
            if (y > FooterTopMm + Eps && usedBoxes > 0)
            {
                var data = l.Warnings[usedBoxes - 1];
                var box = boxes[usedBoxes - 1];
                if (data.Kind != SlipWarningKind.DoorLastShift && data.Kind != SlipWarningKind.Door && data.Kind != SlipWarningKind.Rations && data.Names.Count > 1)
                    for (int shown = data.Names.Count - 1; shown >= 1; shown--)
                    {
                        data.Text = HandoverSlipFormat.WarningText(data.Kind, data.Names, shown);
                        float h = box.Apply(data.Prefix, data.Text, Ink(data.Kind, p), m, p, w);
                        HandoverSlipText.Place(box.Rect, x0, lastTop, w, h, new Vector2(0, 1), CurlZ(lastTop, m));
                        y = lastTop + h;
                        CutNames = shown;
                        if (y <= FooterTopMm + Eps) break;
                    }
            }

            ContentBottomMm = y;
            Overflowing = y > FooterTopMm + Eps;
        }

        /// <summary>İçeriğin alt kenarı için son tabanın altına eklenen pay (satır yüksekliğinin kesri; inen harfler).</summary>
        const float DescentShare = 0.3f;

        /// <summary>Dünya yüzü: alt kenarı alt bloğun üstünü aşan görev satırı, sütun yazısı ve uyarı satırı gizlenir.</summary>
        void Clip(float limit)
        {
            for (int i = 0; i < usedDuties; i++) ClipOne(dutyRows[i].Rect, limit);
            for (int i = 0; i < usedBoxes; i++) ClipOne(boxes[i].Rect, limit);
            foreach (var t in new[] { rationsLabel, rationsValue, rationsDetail, healingLabel, healingText, warningsLabel })
                if (t != null && t.gameObject.activeSelf) ClipOne(t.rectTransform, limit);
            if (warningsRule != null && warningsRule.gameObject.activeSelf) ClipOne(warningsRule.rectTransform, limit);
            if (columnsRule != null && columnsRule.gameObject.activeSelf) ClipOne(columnsRule.rectTransform, limit);
        }

        void ClipOne(RectTransform rt, float limit)
        {
            if (rt == null || !rt.gameObject.activeSelf) return;
            if (BottomMm(rt) <= limit + Eps) return;
            rt.gameObject.SetActive(false);
            ClippedCount++;
        }

        /// <summary>Dikdörtgenin alt kenarı (yüzün üstünden mm; sol üst çapa). Yazıda satır sayısı kadar aşağı iner.</summary>
        static float BottomMm(RectTransform rt)
        {
            float top = -rt.anchoredPosition.y - (1 - rt.pivot.y) * rt.sizeDelta.y;
            float h = rt.sizeDelta.y;
            var t = rt.GetComponent<TMP_Text>();
            if (t != null && t.textInfo != null && t.textInfo.lineCount > 1) h *= t.textInfo.lineCount;
            return top + h;
        }

        void SetFaceHeight(HandoverSlipMetrics m, float height)
        {
            if (face == null) return;
            var size = new Vector2(m.sizeMm.x, height);
            if (face.sizeDelta != size) face.sizeDelta = size;
        }

        static Color Ink(SlipWarningKind kind, HandoverSlipPalette p) => HandoverSlipFormat.IsThreat(kind) ? p.threat : p.caution;

        /// <summary>
        /// İYİLEŞME metni (Ek 4 · E3 7d, tasarım): ilk satır gövde (healEm, mürekkep), sonrakiler ikincil (healSoftEm, açık ikincil renk;
        /// zengin metin etiketiyle, sözcük değil).
        /// </summary>
        static string HealingMarkup(List<string> lines, HandoverSlipMetrics m, HandoverSlipPalette p)
        {
            if (lines == null || lines.Count == 0) return string.Empty;
            if (lines.Count == 1) return lines[0];
            var sb = new System.Text.StringBuilder(lines[0]);
            string open = string.Format(System.Globalization.CultureInfo.InvariantCulture, SoftOpen, m.healSoftEmMm, ColorUtility.ToHtmlStringRGB(p.soft));
            for (int i = 1; i < lines.Count; i++) sb.Append('\n').Append(open).Append(lines[i]).Append(SoftClose);
            return sb.ToString();
        }

        const string SoftOpen = "<size={0:0.####}><color=#{1}>", SoftClose = "</color></size>";

        /// <summary>Bölüm etiketi (GÖREVLER, UYARILAR): taban <paramref name="baseline"/>'da, çizgisiz.</summary>
        void SectionAt(TMP_Text label, string text, float x, float baseline, HandoverSlipMetrics m, HandoverSlipPalette p)
        {
            if (label == null) return;
            SetActive(label, true);
            HandoverSlipText.Style(label, m.sectionEmMm, m.sectionSpacingEm * 100f, p.label, false);
            HandoverSlipText.Set(label, text);
            float line = HandoverSlipText.NormalLine(label, m.sectionEmMm);
            HandoverSlipText.PlaceLine(label, x, baseline, HandoverSlipText.Width(label, text), line, TextAlignmentOptions.BaselineLeft, CurlZ(baseline - m.sectionEmMm, m));
        }

        /// <summary>Sütun etiketi (ERZAK, İYİLEŞME): bölüm etiketi biçiminde, çizgisiz, taban <paramref name="baseline"/>'da.</summary>
        void ColumnLabelAt(TMP_Text label, string text, float x, float baseline, float width, HandoverSlipMetrics m, HandoverSlipPalette p)
        {
            SetActive(label, !string.IsNullOrEmpty(text));
            HandoverSlipText.Style(label, m.sectionEmMm, m.sectionSpacingEm * 100f, p.label, false);
            HandoverSlipText.Set(label, text);
            if (label == null) return;
            float line = HandoverSlipText.NormalLine(label, m.sectionEmMm);
            HandoverSlipText.PlaceLine(label, x, baseline, width, line, TextAlignmentOptions.BaselineLeft, CurlZ(baseline - m.sectionEmMm, m));
        }

        /// <summary>
        /// Alt blok alttan yukarı (<paramref name="heightMm"/> kâğıt boyu; Ek 4 · E3 7d, tasarım): ortalı tek alt satır (tabanı içeriğin
        /// alt kenarında; sararsa yukarı büyür) ve üstünde kesik çizgi. Eylem satırı (ok, çift çizgi, "fişi EVRAK'a koy") gösterilmez.
        /// Dönen değer alt bloğun üstü (mm; içerik bunu aşmamalı).
        /// </summary>
        float LayoutFooter(HandoverSlipLines l, HandoverSlipMetrics m, HandoverSlipPalette p, float heightMm)
        {
            float x0 = m.ContentLeftMm, w = m.ContentWidthMm, bottom = m.ContentBottomAt(heightMm);
            HandoverSlipText.Set(action, string.Empty);
            SetActive(action, false);
            SetActive(actionIcon, false);
            SetActive(actionRuleTop, false);
            SetActive(actionRuleBottom, false);

            float firstBaseline = bottom;
            if (footer != null)
            {
                bool on = !string.IsNullOrEmpty(l.Footer);
                SetActive(footer, on);
                HandoverSlipText.Style(footer, m.footerEmMm, 0, p.footer, true, m.footerLineMm);
                HandoverSlipText.Set(footer, l.Footer);
                HandoverSlipText.PlaceLine(footer, x0 + w / 2, bottom, w, m.footerLineMm, TextAlignmentOptions.Baseline);
                int lines = on ? Mathf.Max(1, HandoverSlipText.Lines(footer)) : 1;
                firstBaseline = bottom - (lines - 1) * m.footerLineMm;
                HandoverSlipText.PlaceLine(footer, x0 + w / 2, firstBaseline, w, m.footerLineMm, TextAlignmentOptions.Baseline, CurlZ(firstBaseline - m.footerEmMm, m));
            }
            float ruleCentre = firstBaseline - m.footerRuleUpMm;
            PatternLine(footerRule, x0, ruleCentre, w, m, Fade(p.ink, p.footerRuleAlpha));
            return ruleCentre - m.footerPadMm;
        }

        // ================================================================== yardımcılar

        /// <summary>Tek satırlık yazı, taban <paramref name="baseline"/>'da; boş metinde kapanır. Dönen değer yazının ölçülen genişliği (mm).</summary>
        float SingleAt(TMP_Text t, string text, float em, float spacingEm, Color colour, float x, float baseline, TextAlignmentOptions align)
        {
            if (t == null) return 0f;
            bool on = !string.IsNullOrEmpty(text);
            SetActive(t, on);
            HandoverSlipText.Style(t, em, spacingEm * 100f, colour, false);
            HandoverSlipText.Set(t, text);
            if (!on) return 0f;
            float width = HandoverSlipText.Width(t, text);
            HandoverSlipText.PlaceLine(t, x, baseline, width, HandoverSlipText.NormalLine(t, em), align, CurlZ(baseline - em, layout));
            return width;
        }

        /// <summary>
        /// Sarabilen yazı, ilk satırın tabanı <paramref name="baseline"/>'da; dönen değer son satırın tabanı. Boş metinde nesne kapanır ve
        /// <paramref name="baseline"/> döner.
        /// </summary>
        float WrappedAt(TMP_Text t, string text, float em, float spacingEm, Color colour, float x, float baseline, float width, float line)
        {
            if (t == null) return baseline;
            bool on = !string.IsNullOrEmpty(text);
            SetActive(t, on);
            HandoverSlipText.Set(t, text);
            if (!on) return baseline;
            HandoverSlipText.Style(t, em, spacingEm * 100f, colour, true, line);
            HandoverSlipText.PlaceLine(t, x, baseline, width, line, TextAlignmentOptions.BaselineLeft, CurlZ(baseline - em, layout));
            return baseline + (Mathf.Max(1, HandoverSlipText.Lines(t)) - 1) * line;
        }

        /// <summary>
        /// Ek 4 · E4 7a (S65): yumuşak kenarlı sprite'ta çizgi kutusunun mürekkebe oranı (<c>papers.op.rule.boxPerInk</c>, 4/3). Ölçüler
        /// prefab'da serileşik olduğundan çarpan yerleşimde temadan okunur (prefab'lar değişmez).
        /// </summary>
        static float RuleBoxPerInk => BoardViewUtil.Num("papers.op.rule.boxPerInk", 4f / 3f);
        /// <summary>Ek 4 · E4 7a (S65): çift çizginin incesinde aynı oran (<c>report.head.rule.boxPerInkThin</c>).</summary>
        static float RuleThinBoxPerInk => BoardViewUtil.Num("report.head.rule.boxPerInkThin", 1.8f);

        /// <summary>
        /// Düz mürekkep çizgisi: mürekkebin üstü <paramref name="inkTop"/>, kalınlığı <paramref name="ink"/> (mm). Yumuşak kenarlı sprite'ta
        /// (<c>ui_fill_r0_aa</c>, 1 texel saydam halka) kutu mürekkep × <paramref name="boxPerInk"/> ve ortası mürekkebinkiyle aynı (OP/FIN
        /// yöntemi; dönük kâğıtta basamak yok); sprite'sız görselde kutu = mürekkep. Ek 4 · E4 7a: çarpan çağırandan (kalın ve düz çizgiler
        /// <see cref="RuleBoxPerInk"/> 4/3, çift çizginin incesi <see cref="RuleThinBoxPerInk"/>).
        /// </summary>
        void InkLine(Image g, float x, float inkTop, float width, float ink, Color colour, float boxPerInk)
        {
            if (g == null) return;
            bool soft = g.sprite != null && g.sprite.name.EndsWith("_aa", StringComparison.Ordinal);
            float box = soft ? ink * boxPerInk : ink;
            Box(g, x, inkTop + ink / 2 - box / 2, width, box, colour);
        }

        /// <summary>Desenli çizgi (noktalı ya da kesik; sprite'ı prefab'da, Tiled): ortası <paramref name="centre"/>, kutu deseninin yüksekliği.</summary>
        void PatternLine(Image g, float x, float centre, float width, HandoverSlipMetrics m, Color colour)
        {
            if (g == null) return;
            Box(g, x, centre - m.patternMm / 2, width, m.patternMm, colour);
        }

        /// <summary>Çizgi ya da simge: sol üst köşesi (x, top), kıvrım ofseti kendi üst kenarından.</summary>
        void Box(Graphic g, float x, float top, float width, float height, Color colour)
        {
            if (g == null) return;
            SetActive(g, true);
            HandoverSlipText.Place(g.rectTransform, x, top, width, height, new Vector2(0, 1), CurlZ(top, layout));
            if (g.color != colour) g.color = colour;
        }

        static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, c.a * alpha);

        T Pooled<T>(List<T> pool, T template, int index, string name) where T : Component
        {
            while (pool.Count > index && pool[index] == null) pool.RemoveAt(index);
            if (index < pool.Count)
            {
                var existing = pool[index];
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                return existing;
            }
            if (template == null || content == null) return null;
            var copy = Instantiate(template, content, false);
            copy.name = name + " " + (index + 1);
            if (!copy.gameObject.activeSelf) copy.gameObject.SetActive(true);
            pool.Add(copy);
            return copy;
        }

        static void Hide<T>(List<T> pool, int used) where T : Component
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Fiş yüzünün ölçüleri (tasarım mm'si, fişin sol üstünden, y aşağı; 4,8 px/mm). Rev6 · S35: değerler ekran kâğıdının 1080p
    /// pikselinden (token <c>shiftClose.slip.screenMetrics</c>, px / 4,8); varsayılanlar dünya yüzününkiler (<see cref="World"/>: 832 ×
    /// 720 px, dünyada × 1,5 = 260 × 225 mm, kıvrık, sığmayan gizlenir). Ekran yüzü <see cref="Screen"/> (<c>handPx</c> 560 × 731 px,
    /// uzayabilir 1000 px'e, kıvrımsız). Yazı boyutları em (mm), harf aralıkları em.
    /// <para>Ek 4 · E3 7d (tasarım K6): künye, çift çizgi ve başlık kâğıdın üstünden ölçülen tabanlarda (<c>header.baseline</c>,
    /// <c>rule.top</c>, <c>title.baseline</c>); gövde tabandan tabana aralıklarla akar (bölüm → ilk satır, ad → ayrıntı, ayrıntı → ayraç →
    /// sonraki ad, son taban → ERZAK çizgisi → sütun etiketleri …); alt satırın tabanı içeriğin alt kenarında (<c>pad[2]</c>), kesik çizgi
    /// onun <c>footer.ruleUp</c> üstünde. Dünya yüzünün alt payı ayrı (<c>worldPadBottom</c>; K1'de boş alt bant).</para>
    /// </summary>
    [Serializable]
    public sealed class HandoverSlipMetrics
    {
        public const float PxPerMm = 4.8f;
        const float Px = 1f / PxPerMm;
        /// <summary>Dünya yüzünün tasarım genişliği: teleks kâğıdının 260 mm'si / 1,5 (832 px).</summary>
        public const float DesignWidthMm = 832 * Px;
        const string Token = "shiftClose.slip.screenMetrics.";

        [Header("Kâğıt")]
        [Tooltip("Tasarım ölçüsü (mm): dünyada 832 × 720 px @4,8 (× worldScale = token shiftClose.slip.sizeMm); ekranda handPx / 4,8.")]
        public Vector2 sizeMm = new Vector2(DesignWidthMm, 720 * Px);
        [Tooltip("Tasarım mm'sinden dünyaya (token shiftClose.slip.faceScale 1,5); ekran yüzünde 1.")]
        public float worldScale = 1.5f;
        [Tooltip("Dünya yüzü: alt bloğu aşan satırlar gizlenir (yakından ekran kâğıdı okunur).")]
        public bool clipOverflow = true;
        [Tooltip("Ekran yüzü: içerik sığmazsa kâğıt bu boya dek uzar (mm; 0 = sabit boy).")]
        public float maxHeightMm;
        [Tooltip("Gövdenin üstü (kesik kenar ve delik sırasının altı).")]
        public float bodyTopMm = 24 * Px;
        [Tooltip("Sol, sağ ve alt kenar çizgisi (1 px #C9B98A, dokuda).")]
        public float borderMm = 1 * Px;
        public float padTopMm = 14 * Px, padRightMm = 24 * Px, padBottomMm = 16 * Px, padLeftMm = 26 * Px;

        [Header("Başlık")]
        public float headerEmMm = 14 * Px, headerLineMm = 18 * Px, headerSpacingEm = 0.08f, headerRightSpacingEm = 0.04f;
        [Tooltip("Ek 4 · E3 7d: künyenin tabanı (kâğıdın üstünden).")]
        public float headerBaselineMm = 46 * Px;
        public float titleGapMm = 4 * Px, titleEmMm = 26 * Px, titleLineMm = 30 * Px, titleSpacingEm = 0.03f;
        [Tooltip("Ek 4 · E3 7d: başlığın tabanı (kâğıdın üstünden) ve yanındaki küçük alanın puntosu, harf aralığı.")]
        public float titleBaselineMm = 112 * Px, titleNextEmMm = 24 * Px, titleNextSpacingEm = 0f;
        public float subtitleGapMm = 2 * Px, subtitleEmMm = 16 * Px, subtitleLineMm = 21 * Px;
        public float redRuleGapMm = 8 * Px, redRuleMm = 2 * Px;
        [Tooltip("Ek 4 · E3 7d: künyenin altındaki çift çizgi (report.head.rule): kalın çizginin mürekkep üstü, kalınlık, boşluk, ince.")]
        public float ruleTopMm = 59.5f * Px, ruleThickMm = 3 * Px, ruleGapMm = 3 * Px, ruleThinMm = 1 * Px;

        [Header("Bölüm etiketi (satır yüksekliği yazının 'normal'i)")]
        public float sectionFirstGapMm = 12 * Px, sectionGapMm = 12 * Px, sectionAfterMm = 4 * Px;
        public float sectionEmMm = 14 * Px, sectionSpacingEm = 0.1f, sectionRuleGapMm = 8 * Px, sectionRuleMm = 1 * Px;
        [Tooltip("Ek 4 · E3 7d: başlık tabanı → GÖREVLER tabanı; GÖREVLER tabanı → ilk görev satırının tabanı.")]
        public float sectionFirstMm = 40 * Px, sectionToRowMm = 28.5f * Px;

        [Header("GÖREVLER satırı")]
        public float dutyLabelColumnMm = 104 * Px, dutyLabelEmMm = 15 * Px, dutyLabelSpacingEm = 0.04f;
        public float nameEmMm = 18 * Px, nameLineMm = 22 * Px, detailEmMm = 18 * Px, detailLineMm = 22 * Px, dutyPadMm = 4 * Px, dutyRuleMm = 1 * Px;
        [Tooltip("Ek 4 · E3 7d: adın son tabanı → ayrıntının tabanı; son taban → noktalı ayraç (satırın altı); ayraç → sonraki satırın tabanı.")]
        public float dutyDetailGapMm = 24.3f * Px, dutyRuleGapMm = 12 * Px, dutyNextMm = 21.2f * Px;

        [Header("ERZAK | İYİLEŞME sütunları")]
        public float columnsGapMm = 12 * Px, columnsGutterMm = 20 * Px, columnsValueEmMm = 22 * Px, columnsValueLineMm = 26 * Px;
        [Tooltip("Ek 4 · E3 7d: son görev tabanı → çizginin üstü; çizgi kalınlığı; çizgi → etiket tabanı; etiket → değer; değer → ayrıntı.")]
        public float columnsRuleGapMm = 24.5f * Px, columnsRuleMm = 2 * Px, columnsLabelGapMm = 21.8f * Px, columnsValueGapMm = 25 * Px, columnsDetailGapMm = 24.2f * Px;
        [Tooltip("Ek 4 · E3 7d: İYİLEŞME ilk satırı (punto) ve sonrakiler (ikincil punto); etiket → ilk taban; satır adımı.")]
        public float healEmMm = 18 * Px, healSoftEmMm = 17 * Px, healGapMm = 27.7f * Px, healLineMm = 24.3f * Px;

        [Header("UYARILAR satırı")]
        public float warnGapMm = 4 * Px, warnPrefixEmMm = 15 * Px, warnPrefixSpacingEm = 0.06f, warnPrefixGapMm = 10 * Px, warnTextEmMm = 18 * Px, warnLineMm = 22 * Px;
        [Tooltip("Ek 4 · E3 7d: sütunların son tabanı → UYARILAR tabanı; UYARILAR tabanı → ilk uyarının tabanı.")]
        public float warnSectionGapMm = 30 * Px, warnFirstMm = 33.2f * Px;

        [Header("Alt (alta yaslı)")]
        public float footerPadMm = 8 * Px, footerRuleMm = 1 * Px, footerTextGapMm = 5 * Px, footerEmMm = 18 * Px, footerLineMm = 22 * Px;
        [Tooltip("Ek 4 · E3 7d: alt satırın ilk tabanı → kesik çizginin ortası; desenli çizgilerin (noktalı, kesik) kutu yüksekliği.")]
        public float footerRuleUpMm = 30 * Px, patternMm = 3 * Px;
        [Tooltip("Ek 4 · E3 7d: tasarımın aralıklarıyla sığmayan fişin sıkı aralıkları (görev ayracı, ayraç → sonraki satır, uyarı aralığı; 0 = yok).")]
        public float tightDutyRuleGapMm = 8 * Px, tightDutyNextMm = 17 * Px, tightWarnGapMm = 6 * Px;

        /// <summary>Sıkı aralıklar tanımlı mı.</summary>
        public bool HasTight => tightDutyRuleGapMm > 0 && tightDutyNextMm > 0 && tightWarnGapMm > 0;

        /// <summary>Aynı ölçülerin sıkı aralıklı kopyası (görev ayracı, sonraki satır, uyarı aralığı küçülür; puntolar aynı).</summary>
        public HandoverSlipMetrics Tightened()
        {
            var t = (HandoverSlipMetrics)MemberwiseClone();
            t.dutyRuleGapMm = Mathf.Min(dutyRuleGapMm, tightDutyRuleGapMm);
            t.dutyNextMm = Mathf.Min(dutyNextMm, tightDutyNextMm);
            t.warnGapMm = Mathf.Min(warnGapMm, tightWarnGapMm);
            return t;
        }
        [Tooltip("Alt satır ile çift çizgi arası; çift çizgi toplam 3 px (çizgi, boşluk, çizgi).")]
        public float actionGapMm = 6 * Px, actionRuleMm = 3 * Px, actionPadTopMm = 6 * Px, actionPadBottomMm = 2 * Px;
        public float actionIconMm = 20 * Px, actionIconGapMm = 10 * Px, actionEmMm = 19 * Px, actionSpacingEm = 0.04f;

        [Header("Kıvrım (model: z = −0,006 · ((y + 0,1125) / 0,225)²; tasarım mm'sinde 4; ekran yüzünde 0)")]
        public float curlMm = 4f;
        [Tooltip("Her öğe kâğıdın bu kadar önünde.")]
        public float liftMm = 0.4f;

        /// <summary>İçeriğin sol kenarı (kenar çizgisi + sol boşluk).</summary>
        public float ContentLeftMm => borderMm + padLeftMm;
        /// <summary>İçeriğin üst kenarı (gövdenin üstü + üst boşluk).</summary>
        public float ContentTopMm => bodyTopMm + padTopMm;
        /// <summary>Dünya ölçüsü (mm): tasarım × <see cref="worldScale"/> (260 × 225).</summary>
        public Vector2 WorldSizeMm => sizeMm * (worldScale > 0 ? worldScale : 1f);
        /// <summary>İçerik genişliği.</summary>
        public float ContentWidthMm => sizeMm.x - 2 * borderMm - padLeftMm - padRightMm;
        /// <summary>İçeriğin alt kenarı (sabit boyda).</summary>
        public float ContentBottomMm => ContentBottomAt(sizeMm.y);
        /// <summary><paramref name="heightMm"/> boyundaki kâğıtta içeriğin alt kenarı.</summary>
        public float ContentBottomAt(float heightMm) => heightMm - borderMm - padBottomMm;

        /// <summary>Dünya yüzü (<c>HandoverSlipView</c>): varsayılanlar; 832 × 720 px, × 1,5, kıvrık, sığmayan gizlenir.</summary>
        public static HandoverSlipMetrics World(SiginakTheme theme = null)
        {
            var m = new HandoverSlipMetrics();
            theme ??= SiginakTheme.Active;
            m.ReadTokens(theme);
            // Ek 4 · E3 7d: dünya yüzünün alt payı ayrı (K1'de daktilodaki fişin altında boş bant)
            m.padBottomMm = Num(theme, Token + "worldPadBottom", m.padBottomMm * PxPerMm) * Px;
            m.sizeMm = new Vector2(DesignWidthMm, 720 * Px);
            m.worldScale = 1.5f;
            m.curlMm = 4f;
            m.liftMm = 0.4f;
            m.clipOverflow = true;
            m.maxHeightMm = 0;
            return m;
        }

        /// <summary>
        /// Ekran yüzü (<c>HeldSlipFace</c>, Rev6 K6): token px'ten (<c>shiftClose.slip.screenMetrics.*</c>; yedekler aynı) / 4,8; boy
        /// <c>shiftClose.slip.handPx</c> (580 × 740), en çok <c>handMaxPx</c> (1000); ölçek 1, kıvrımsız, gizleme yok.
        /// </summary>
        public static HandoverSlipMetrics Screen(SiginakTheme theme)
        {
            var m = new HandoverSlipMetrics();
            m.ReadTokens(theme);
            m.sizeMm = new Vector2(Num(theme, "shiftClose.slip.handPx[0]", 560) * Px, Num(theme, "shiftClose.slip.handPx[1]", 731) * Px);
            m.maxHeightMm = Num(theme, "shiftClose.slip.handMaxPx", 1000) * Px;
            m.worldScale = 1f;
            m.curlMm = 0f;
            m.liftMm = 0f;
            m.clipOverflow = false;
            return m;
        }

        static float Num(SiginakTheme t, string key, float fallback) => t != null ? t.NumberOf(key, fallback) : fallback;

        /// <summary>Punto ve boşlukları <c>shiftClose.slip.screenMetrics</c>'ten okur (px; yedek alanın şimdiki değeri).</summary>
        void ReadTokens(SiginakTheme t)
        {
            if (t == null) return;
            float N(string key, float mm) => t.NumberOf(Token + key, mm * PxPerMm) * Px;
            float E(string key, float em) => t.NumberOf(Token + key, em);
            bodyTopMm = N("bodyTop", bodyTopMm); borderMm = N("border", borderMm);
            padTopMm = N("pad[0]", padTopMm); padRightMm = N("pad[1]", padRightMm); padBottomMm = N("pad[2]", padBottomMm); padLeftMm = N("pad[3]", padLeftMm);
            headerEmMm = N("header.em", headerEmMm); headerLineMm = N("header.line", headerLineMm); headerSpacingEm = E("header.spacing", headerSpacingEm);
            headerRightSpacingEm = E("header.rightSpacing", headerRightSpacingEm); headerBaselineMm = N("header.baseline", headerBaselineMm);
            titleGapMm = N("title.gap", titleGapMm); titleEmMm = N("title.em", titleEmMm); titleLineMm = N("title.line", titleLineMm); titleSpacingEm = E("title.spacing", titleSpacingEm);
            titleBaselineMm = N("title.baseline", titleBaselineMm); titleNextEmMm = N("title.nextEm", titleNextEmMm); titleNextSpacingEm = E("title.nextSpacing", titleNextSpacingEm);
            // ortak çift çizgi (report.head.rule, px) ve yeri
            ruleTopMm = N("rule.top", ruleTopMm);
            ruleThickMm = t.NumberOf("report.head.rule.thick", ruleThickMm * PxPerMm) * Px; ruleGapMm = t.NumberOf("report.head.rule.gap", ruleGapMm * PxPerMm) * Px;
            ruleThinMm = t.NumberOf("report.head.rule.thin", ruleThinMm * PxPerMm) * Px;
            subtitleGapMm = N("subtitle.gap", subtitleGapMm); subtitleEmMm = N("subtitle.em", subtitleEmMm); subtitleLineMm = N("subtitle.line", subtitleLineMm);
            redRuleGapMm = N("rule.gap", redRuleGapMm); redRuleMm = N("rule.h", redRuleMm);
            sectionFirstGapMm = N("section.firstGap", sectionFirstGapMm); sectionGapMm = N("section.gap", sectionGapMm); sectionAfterMm = N("section.after", sectionAfterMm);
            sectionEmMm = N("section.em", sectionEmMm); sectionSpacingEm = E("section.spacing", sectionSpacingEm);
            sectionRuleGapMm = N("section.ruleGap", sectionRuleGapMm); sectionRuleMm = N("section.rule", sectionRuleMm);
            sectionFirstMm = N("section.first", sectionFirstMm); sectionToRowMm = N("section.toRow", sectionToRowMm);
            dutyLabelColumnMm = N("duty.labelColumn", dutyLabelColumnMm); dutyLabelEmMm = N("duty.labelEm", dutyLabelEmMm); dutyLabelSpacingEm = E("duty.labelSpacing", dutyLabelSpacingEm);
            nameEmMm = N("duty.nameEm", nameEmMm); nameLineMm = N("duty.nameLine", nameLineMm); detailEmMm = N("duty.detailEm", detailEmMm); detailLineMm = N("duty.detailLine", detailLineMm);
            dutyPadMm = N("duty.pad", dutyPadMm); dutyRuleMm = N("duty.rule", dutyRuleMm);
            dutyDetailGapMm = N("duty.detailGap", dutyDetailGapMm); dutyRuleGapMm = N("duty.ruleGap", dutyRuleGapMm); dutyNextMm = N("duty.next", dutyNextMm);
            columnsGapMm = N("columns.gap", columnsGapMm); columnsGutterMm = N("columns.gutter", columnsGutterMm);
            columnsValueEmMm = N("columns.valueEm", columnsValueEmMm); columnsValueLineMm = N("columns.valueLine", columnsValueLineMm);
            columnsRuleGapMm = N("columns.ruleGap", columnsRuleGapMm); columnsRuleMm = N("columns.rule", columnsRuleMm); columnsLabelGapMm = N("columns.labelGap", columnsLabelGapMm);
            columnsValueGapMm = N("columns.valueGap", columnsValueGapMm); columnsDetailGapMm = N("columns.detailGap", columnsDetailGapMm);
            healEmMm = N("columns.healEm", healEmMm); healSoftEmMm = N("columns.healSoftEm", healSoftEmMm); healGapMm = N("columns.healGap", healGapMm); healLineMm = N("columns.healLine", healLineMm);
            warnGapMm = N("warn.gap", warnGapMm); warnPrefixEmMm = N("warn.prefixEm", warnPrefixEmMm); warnPrefixSpacingEm = E("warn.prefixSpacing", warnPrefixSpacingEm);
            warnPrefixGapMm = N("warn.prefixGap", warnPrefixGapMm); warnTextEmMm = N("warn.textEm", warnTextEmMm); warnLineMm = N("warn.line", warnLineMm);
            warnSectionGapMm = N("warn.sectionGap", warnSectionGapMm); warnFirstMm = N("warn.first", warnFirstMm);
            footerPadMm = N("footer.pad", footerPadMm); footerRuleMm = N("footer.rule", footerRuleMm); footerTextGapMm = N("footer.textGap", footerTextGapMm);
            footerEmMm = N("footer.em", footerEmMm); footerLineMm = N("footer.line", footerLineMm);
            footerRuleUpMm = N("footer.ruleUp", footerRuleUpMm); patternMm = N("pattern", patternMm);
            tightDutyRuleGapMm = N("tight.dutyRuleGap", tightDutyRuleGapMm); tightDutyNextMm = N("tight.dutyNext", tightDutyNextMm); tightWarnGapMm = N("tight.warnGap", tightWarnGapMm);
            actionGapMm = N("action.gap", actionGapMm); actionRuleMm = N("action.rule", actionRuleMm); actionPadTopMm = N("action.padTop", actionPadTopMm);
            actionPadBottomMm = N("action.padBottom", actionPadBottomMm); actionIconMm = N("action.icon", actionIconMm); actionIconGapMm = N("action.iconGap", actionIconGapMm);
            actionEmMm = N("action.em", actionEmMm); actionSpacingEm = E("action.spacing", actionSpacingEm);
        }
    }

    /// <summary>Fiş yüzünün renkleri (C §7.2; Rev6 · S35 uyarı önekleri; kurucu token karşılıklarından yazar, <see cref="FromTheme"/>).</summary>
    [Serializable]
    public sealed class HandoverSlipPalette
    {
        [Tooltip("Mürekkep #1E1B16: başlık, adlar, değerler, çift çizgi, simgeler, uyarı metni.")]
        public Color ink = new Color32(0x1E, 0x1B, 0x16, 0xFF);
        [Tooltip("Etiket #675F50 (colors.doorPaper.head): başlık satırı, bölüm, sütun ve görev etiketleri.")]
        public Color label = new Color32(0x67, 0x5F, 0x50, 0xFF);
        [Tooltip("İkincil #463F34 (colors.report.summaryLine): alt başlık, ayrıntılar, çizgiler, alt satır.")]
        public Color secondary = new Color32(0x46, 0x3F, 0x34, 0xFF);
        [Tooltip("Başlık çizgisi (Rev6: shiftClose.slip.headRule #1E1B16 mürekkep; eski kırmızı #D2483F kapı kâğıdında kalır).")]
        public Color red = new Color32(0x1E, 0x1B, 0x16, 0xFF);
        [Tooltip("Tehdit uyarısının öneki (İFŞA, KARŞI SALDIRI; shiftClose.slip.warnInk.threat #9A1E14).")]
        public Color threat = new Color32(0x9A, 0x1E, 0x14, 0xFF);
        [Tooltip("Öteki uyarıların öneki (KAPI, ERZAK, SIĞINAK EKSİK; shiftClose.slip.warnInk.caution #8A4A12).")]
        public Color caution = new Color32(0x8A, 0x4A, 0x12, 0xFF);
        [Tooltip("Bölüm, satır ve alt çizgilerinin saydamlığı (CSS opacity 0,55).")]
        public float ruleAlpha = 0.55f;
        [Tooltip("Ek 4 · E3 7d: görev etiketi (SAHA, ÜRETİM…; shiftClose.slip.inks.dutyLabel #352C14).")]
        public Color dutyLabel = new Color32(0x35, 0x2C, 0x14, 0xFF);
        [Tooltip("Ek 4 · E3 7d: açık ikincil ('beklenen değişim', İYİLEŞME'nin sonraki satırları; shiftClose.slip.inks.soft #786D4F).")]
        public Color soft = new Color32(0x78, 0x6D, 0x4F, 0xFF);
        [Tooltip("Ek 4 · E3 7d: alt satır (shiftClose.slip.inks.footer #382E18).")]
        public Color footer = new Color32(0x38, 0x2E, 0x18, 0xFF);
        [Tooltip("Ek 4 · E3 7d: noktalı görev ayracı, ERZAK çizgisi ve alttaki kesik çizginin mürekkep saydamlığı (shiftClose.slip.rules.*).")]
        public float dutyRuleAlpha = 0.17f, columnsRuleAlpha = 0.9f, footerRuleAlpha = 0.5f;

        /// <summary>Tokenlardan (yoksa varsayılanlar).</summary>
        public static HandoverSlipPalette FromTheme(SiginakTheme t)
        {
            var p = new HandoverSlipPalette();
            if (t == null) return p;
            p.label = C(t, "colors.doorPaper.head", p.label);
            p.secondary = C(t, "colors.report.summaryLine", p.secondary);
            p.red = C(t, "shiftClose.slip.headRule", p.red);
            p.threat = C(t, "shiftClose.slip.warnInk.threat", p.threat);
            p.caution = C(t, "shiftClose.slip.warnInk.caution", p.caution);
            p.dutyLabel = C(t, "shiftClose.slip.inks.dutyLabel", p.dutyLabel);
            p.soft = C(t, "shiftClose.slip.inks.soft", p.soft);
            p.footer = C(t, "shiftClose.slip.inks.footer", p.footer);
            p.dutyRuleAlpha = t.NumberOf("shiftClose.slip.rules.dutyAlpha", p.dutyRuleAlpha);
            p.columnsRuleAlpha = t.NumberOf("shiftClose.slip.rules.columnsAlpha", p.columnsRuleAlpha);
            p.footerRuleAlpha = t.NumberOf("shiftClose.slip.rules.footerAlpha", p.footerRuleAlpha);
            return p;
        }

        static Color C(SiginakTheme t, string key, Color fallback) => t.TryGet(key, out var c) ? c : fallback;
    }

    /// <summary>
    /// Fiş yüzünün TMP yardımcıları. Tek satırlık yazılar taban çizgisi hizalı (<c>Baseline</c>: dikdörtgenin ortası taban
    /// çizgisi); CSS satır kutusunun taban çizgisi = üst + (satır − (yükselen − inen) · em) / 2 + yükselen · em (font yüz
    /// bilgisinden). Sarılan yazıların satır adımı <c>lineSpacing</c> ile CSS satır yüksekliğine eşitlenir.
    /// </summary>
    internal static class HandoverSlipText
    {
        const float AscentFallback = 0.78125f, ContentFallback = 1.1230469f;

        static float Ratio(TMP_Text t, Func<UnityEngine.TextCore.FaceInfo, float> pick, float fallback)
        {
            var f = t != null ? t.font : null;
            if (f == null || f.faceInfo.pointSize <= 0) return fallback;
            float v = pick(f.faceInfo) / f.faceInfo.pointSize;
            return v > 0 ? v : fallback;
        }

        public static float AscentRatio(TMP_Text t) => Ratio(t, fi => fi.ascentLine, AscentFallback);
        public static float ContentRatio(TMP_Text t) => Ratio(t, fi => fi.ascentLine - fi.descentLine, ContentFallback);
        public static float LineRatio(TMP_Text t) => Ratio(t, fi => fi.lineHeight, ContentFallback);

        public static float Ascent(TMP_Text t, float em) => AscentRatio(t) * em;
        /// <summary>CSS "normal" satır yüksekliği (fontun satır yüksekliği).</summary>
        public static float NormalLine(TMP_Text t, float em) => LineRatio(t) * em;
        /// <summary>Taban çizgisinin satır kutusunun üstünden uzaklığı.</summary>
        public static float Baseline(TMP_Text t, float em, float line) => (line - ContentRatio(t) * em) / 2 + AscentRatio(t) * em;

        public static void Style(TMP_Text t, float em, float spacing, Color colour, bool wrap, float line = 0)
        {
            if (t == null) return;
            if (t.enableAutoSizing) t.enableAutoSizing = false;
            if (!Mathf.Approximately(t.fontSize, em)) t.fontSize = em;
            if (!Mathf.Approximately(t.characterSpacing, spacing)) t.characterSpacing = spacing;
            float lineSpacing = wrap && line > 0 && em > 0 ? (line / em - LineRatio(t)) * 100f : 0f;
            if (!Mathf.Approximately(t.lineSpacing, lineSpacing)) t.lineSpacing = lineSpacing;
            var mode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (t.textWrappingMode != mode) t.textWrappingMode = mode;
            if (t.overflowMode != TextOverflowModes.Overflow) t.overflowMode = TextOverflowModes.Overflow;
            if (t.color != colour) t.color = colour;
            if (t.raycastTarget) t.raycastTarget = false;
            if (!t.richText) t.richText = true;
        }

        public static void Set(TMP_Text t, string v)
        {
            if (t == null) return;
            v ??= string.Empty;
            if (t.text != v) t.text = v;
        }

        /// <summary>Yazının tek satırdaki genişliği (mm; zengin metin etiketleri ölçülmez).</summary>
        public static float Width(TMP_Text t, string v) =>
            t == null || string.IsNullOrEmpty(v) ? 0f : t.GetPreferredValues(v, float.PositiveInfinity, float.PositiveInfinity).x;

        /// <summary>Yazının şu anki genişlikteki satır sayısı (ölçü için ağı yeniler).</summary>
        public static int Lines(TMP_Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return 0;
            t.ForceMeshUpdate(true, true);
            return Mathf.Max(1, t.textInfo.lineCount);
        }

        /// <summary>Dikdörtgeni sol üst çapaya göre yerleştirir: (x, y) kutunun sol üstü (mm), z tuval yereli.</summary>
        public static void Place(RectTransform rt, float x, float y, float width, float height, Vector2 pivot, float z = 0f)
        {
            if (rt == null) return;
            var corner = new Vector2(0, 1);
            if (rt.anchorMin != corner) rt.anchorMin = corner;
            if (rt.anchorMax != corner) rt.anchorMax = corner;
            if (rt.pivot != pivot) rt.pivot = pivot;
            var size = new Vector2(Mathf.Max(0, width), Mathf.Max(0, height));
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            var pos = new Vector3(x + pivot.x * size.x, -(y + (1 - pivot.y) * size.y), z);
            if (rt.anchoredPosition3D != pos) rt.anchoredPosition3D = pos;
            if (rt.localRotation != Quaternion.identity) rt.localRotation = Quaternion.identity;
            if (rt.localScale != Vector3.one) rt.localScale = Vector3.one;
        }

        /// <summary>
        /// Yazıyı taban çizgisine yerleştirir: <paramref name="x"/> hizalamaya göre sol, orta ya da sağ kenar;
        /// <paramref name="baseline"/> ilk satırın taban çizgisi (fişin üstünden mm). Sarılan satırlar aşağı iner.
        /// </summary>
        public static void PlaceLine(TMP_Text t, float x, float baseline, float width, float line, TextAlignmentOptions align, float z = 0f)
        {
            if (t == null) return;
            if (t.alignment != align) t.alignment = align;
            int h = (int)align & 0xFF;
            float px = h == (int)HorizontalAlignmentOptions.Right ? 1f : h == (int)HorizontalAlignmentOptions.Center ? 0.5f : 0f;
            var rt = t.rectTransform;
            var corner = new Vector2(0, 1);
            if (rt.anchorMin != corner) rt.anchorMin = corner;
            if (rt.anchorMax != corner) rt.anchorMax = corner;
            var pivot = new Vector2(px, 0.5f);
            if (rt.pivot != pivot) rt.pivot = pivot;
            var size = new Vector2(Mathf.Max(0.01f, width), Mathf.Max(0.01f, line));
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            var pos = new Vector3(x, -baseline, z);
            if (rt.anchoredPosition3D != pos) rt.anchoredPosition3D = pos;
            if (rt.localRotation != Quaternion.identity) rt.localRotation = Quaternion.identity;
            if (rt.localScale != Vector3.one) rt.localScale = Vector3.one;
            if (t.margin != Vector4.zero) t.margin = Vector4.zero;
        }
    }
}
