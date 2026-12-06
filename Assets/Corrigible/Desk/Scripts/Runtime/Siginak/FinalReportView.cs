using System;
using System.Collections.Generic;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Harekât sonu raporu (Ek 4 · E3 adım 6, tasarım FIN; PROMPT §5.11, kls.js finMars; cevap Q9). Overlay; kâğıt 1242 × 784, sol üst
    /// (340,4; 43,3), −0,20° (saat yönünde), karartılmış harita pozunun üstünde. Üst bölüm: künye ("KYGA · SON RAPOR" · "SIĞINAK 07 · V.051")
    /// ve ortak çift çizgi, sonuç damgası (KAZANILDI <c>report.stampInk</c> soluk lacivert çift çerçeve; KAYBEDİLDİ kırmızı) ve yalnız
    /// kayıpta neden damgası, manşet (CP 700 33), parola (CP 700 19) ve ton satırı (LF 500 17; gölgeli ton koyu kırmızı italik). Ana sayfa:
    /// on iki bölge × vardiya işgal ızgarası (<see cref="OccupationGrid"/>), sağ sütunda lejant, olay notları, FİNAL · MARS kutusu ve KIRILMA
    /// ANLARI (altıya dek, Mars olsa da; numarasız, kodsuz; Q9), altta HAREKÂT ve SİCİL sütunları. SİCİL sayfası (gizli bilgi yalnız orada:
    /// sızmacılar, ifşa adımları) Tab ya da sekmeyle açılan ikinci sayfa, aynı gövde alanında (Q9). Göstergeler, işgal oranı çizgisi ve
    /// ton ölçütleri kutusu görünümden kalktı (bağları duruyor, veri kuruluyor).
    /// <para>Sağ sütunun düzeni (Q9): an sayısı ≤ 2 iken tasarımın yerleri; sığmazsa altı seviyede sırayla sıkışır (lejant tek satır, olay
    /// notları tek satır, an adımı 19, an adımı 18; sığmayan uzun anlarda an yazısı 14 px ve adımı 17, sonra bloklar arası sıkı aralıklar
    /// <c>papers.fin.right.tight</c>); son taban SİCİL başlık çizgisinin en az 12 px üstünde. Ölçüler <c>papers.fin.*</c> tokenlarında.</para>
    /// <para>Açılış: harita 0,6 s'den sonra 0,5 s'de kararır, kâğıt aşağıdan 0,4 s'de gelir, damga 0,15 s (neden damgası 0,3 s sonra), ızgara
    /// 1,2 s'de sütun sütun açılır, anlar 0,08 s arayla. <see cref="Settled"/> açılış bitince true. Kamerayı ve sesi bağlayıcı yürütür.</para>
    /// </summary>
    public sealed class FinalReportView : MonoBehaviour
    {
        [Serializable]
        public sealed class IndicatorSlot
        {
            public CanvasGroup group;
            public TMP_Text label, value, sub;
        }

        [Serializable]
        public sealed class MarkerSlot
        {
            public RectTransform root;
            public Image ring, fill;
            public TMP_Text number;
            public UiHoverTarget hover;
        }

        [Serializable]
        public sealed class RowSlot
        {
            public CanvasGroup group;
            public Image highlight, ring, fill;
            public TMP_Text number, code, text;
            public UiHoverTarget hover;
        }

        /// <summary>Ölçüt kutusunun satırı (KOS aşama 6): etiket, değer · sınır, hüküm.</summary>
        [Serializable]
        public sealed class CriteriaSlot
        {
            public GameObject root;
            public TMP_Text label, value, verdict;
        }

        /// <summary>SİCİL sütunu (KOS aşama 6): başlık ve gövde.</summary>
        [Serializable]
        public sealed class RecordSlot
        {
            public TMP_Text title, body;
        }

        /// <summary>Izgaranın olay notu: bölge adı ve aralık (sıkışınca ikisi tek satırda, bölge yuvasında).</summary>
        [Serializable]
        public sealed class EventSlot
        {
            public TMP_Text region, span;
        }

        /// <summary>HAREKÂT / SİCİL sütunu: başlık, satırlar (etiket, sağa dayalı değer) ve satır çizgileri.</summary>
        [Serializable]
        public sealed class StatColumn
        {
            public TMP_Text title;
            public TMP_Text[] labels = Array.Empty<TMP_Text>();
            public TMP_Text[] values = Array.Empty<TMP_Text>();
            public Image[] rules = Array.Empty<Image>();
        }

        [SerializeField] GameObject root;
        [SerializeField] Image dim;
        [Tooltip("Aşağıdan gelen kâğıt.")]
        [SerializeField] RectTransform sheet;
        [SerializeField] CanvasGroup sheetGroup;
        [SerializeField] TMP_Text head, number;
        [Header("Damgalar")]
        [SerializeField] RectTransform stamp;
        [SerializeField] TMP_Text stampText;
        [SerializeField] Image stampOuter, stampInner;
        [SerializeField] RectTransform reason;
        [SerializeField] TMP_Text reasonText;
        [SerializeField] Image reasonFrame;
#pragma warning disable 0414
        [Tooltip("Ek 4 · E3 adım 6'dan beri kullanılmıyor: neden damgasının yeri papers.fin.reason tokenından (sonuç damgasının sağ ucunun altı).")]
        [SerializeField] Vector2 reasonOffset = new Vector2(65, -113);
#pragma warning restore 0414
        [SerializeField] TMP_Text headline, sub;
        [Tooltip("KOS aşama 6: başlığın altında ton satırı (boşsa gizli).")]
        [SerializeField] TMP_Text toneLine;
        // Ek 4 · E3 adım 6: görünümden kalkan öğelerin alanları (ölçüt kutusu, göstergeler, çizgi ve işaretleri, süreleri) bağlarıyla
        // durur; kod yalnız kapatır (E4/E6 temizliği). Okunmayan alanların uyarısı bu yüzden kapalı.
#pragma warning disable 0414
        [Header("Ölçüt kutusu (KOS aşama 6; Ek 4 · E3 adım 6'dan beri görünümde yok)")]
        [SerializeField] GameObject criteriaRoot;
        [SerializeField] TMP_Text criteriaTitle, criteriaRule;
        [SerializeField] CriteriaSlot[] criteria = Array.Empty<CriteriaSlot>();
        [Header("Sekmeler ve SİCİL (KOS aşama 6; Q9: SİCİL ikinci sayfa)")]
        [SerializeField] Button mainTab, recordTab;
        [SerializeField] TMP_Text mainTabLabel, recordTabLabel;
        [SerializeField] Image mainTabLine, recordTabLine;
        [SerializeField] CanvasGroup mainPage, recordPage;
        [SerializeField] RecordSlot[] record = Array.Empty<RecordSlot>();
        [Header("Göstergeler (Ek 4 · E3 adım 6'dan beri görünümde yok)")]
        [SerializeField] IndicatorSlot[] indicators = Array.Empty<IndicatorSlot>();
        [Header("İşgal oranı çizgisi (Ek 4 · E3 adım 6'dan beri görünümde yok; yerine ızgara)")]
        [SerializeField] TMP_Text chartTitle;
        [SerializeField] TMP_Text chartRange, occupiedLabel, retakenLabel;
        [SerializeField] OccupationChart chart;
        [SerializeField] TMP_Text[] xLabels = Array.Empty<TMP_Text>();
        [SerializeField] TMP_Text[] yLabels = Array.Empty<TMP_Text>();
        [SerializeField] MarkerSlot[] markers = Array.Empty<MarkerSlot>();
#pragma warning restore 0414
        [Header("Kırılma anları (sağ sütun)")]
        [SerializeField] TMP_Text momentsTitle;
        [SerializeField] RowSlot[] rows = Array.Empty<RowSlot>();
        [Header("İşgal ızgarası (Ek 4 · E3 adım 6)")]
        [SerializeField] TMP_Text gridTitle;
        [SerializeField] OccupationGrid grid;
        [Tooltip("Bölge adları (satır başına, sağa dayalı).")]
        [SerializeField] TMP_Text[] gridRowLabels = Array.Empty<TMP_Text>();
        [Tooltip("Eksen: 5'in katları (sütun ortasında); dar adımda 10'un katları.")]
        [SerializeField] TMP_Text[] gridAxisLabels = Array.Empty<TMP_Text>();
        [SerializeField] TMP_Text legendOccupied, legendFree;
        [SerializeField] EventSlot[] events = Array.Empty<EventSlot>();
        [SerializeField] TMP_Text marsTitle;
        [SerializeField] TMP_Text[] wingLabels = Array.Empty<TMP_Text>();
        [Header("HAREKÂT ve SİCİL sütunları")]
        [SerializeField] StatColumn campaignColumn = new StatColumn();
        [SerializeField] StatColumn recordColumn = new StatColumn();
        [Header("Düğme")]
        [Tooltip("S34: MENÜYE DÖN (açık zemin), YENİDEN BAŞLA'nın solunda.")]
        [SerializeField] Button menuAction;
        [SerializeField] UiHoverTarget menuHover;
        [SerializeField] RectTransform menuFace;
        [SerializeField] Image menuShadow;
        [SerializeField] TMP_Text menuLabel;
        [SerializeField] Button action;
        [SerializeField] UiHoverTarget actionHover;
        [SerializeField] RectTransform actionFace;
        [SerializeField] Image actionShadow;
        [SerializeField] TMP_Text actionLabel;
        [Header("Ölçüt kutusu satır düzeni (Rev6 okunurluk: gövde 18 px)")]
        [Tooltip("Ölçüt satırının en kısa yüksekliği ve ilk satırın kutudaki üstü (px); iki satıra kırılan etiket satırı uzatır.")]
#pragma warning disable 0414
        [SerializeField] float criteriaRowMin = 26, criteriaTop = 26;
        [Header("Süreler (S8 › hareket)")]
        [SerializeField, Min(0)] float dimDelay = 0.6f;
        [SerializeField, Min(0.01f)] float dimSeconds = 0.5f, paperSeconds = 0.4f, stampSeconds = 0.15f;
        [SerializeField, Min(0)] float reasonDelay = 0.3f, indicatorStagger = 0.12f, chartDelay = 0.4f;
        [SerializeField, Min(0.01f)] float chartSeconds = 1.2f, markerSeconds = 0.1f;
        [SerializeField, Min(0)] float rowStagger = 0.08f, typeCharSeconds = 0.04f;
#pragma warning restore 0414

        FinalReportData data;
        int page;
        float openedAt;
        bool stamped;
        Vector2 sheetRest;
        bool rested;
        int shownMoments;

        static SiginakTheme T => SiginakTheme.Active;
        static float N(string key, float fallback) => T != null ? T.NumberOf(key, fallback) : fallback;
        public static FinalReportView Instance { get; private set; }
        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>Rapor açıldı (bağlayıcı kamerayı harita pozuna alır) ya da kapandı.</summary>
        public event Action Opened, Closed;
        /// <summary>Sonuç damgası basıldı (sonuç: kazanıldı, kaybedildi, çekildi): bağlayıcı sesi çalar.</summary>
        public event Action<FinalOutcome> Stamped;
        /// <summary>Gövdenin açık sayfası: 0 ana sayfa (ızgara, sağ sütun, HAREKÂT / SİCİL sütunları), 1 SİCİL sayfası.</summary>
        public int Page => page;
        /// <summary>SİCİL sayfası var (son raporu verisi varken).</summary>
        public bool HasRecord => data != null && data.Record != null && data.Record.Count > 0;
        public event Action RestartClicked;
        /// <summary>MENÜYE DÖN (S34): bağlayıcı dolabın menüye dönüş yolunu kullanır.</summary>
        public event Action MenuClicked;

        float StampAt => dimDelay + dimSeconds + paperSeconds;
        float ChartAt => StampAt + chartDelay;
        float SettledAt => Mathf.Max(ChartAt + chartSeconds, ChartAt + rowStagger * (shownMoments + 1), StampAt + reasonDelay + stampSeconds);

        /// <summary>Açılış dizisi bitti (ızgara tam açık, anlar görünür; editörde açıldığı an). Kare çekici bunu bekler.</summary>
        public bool Settled => IsOpen && data != null && (!Application.isPlaying || Time.unscaledTime - openedAt >= SettledAt);

        void Awake()
        {
            Instance = this;
            Rest();
            action.onClick.AddListener(PressRestart);
            if (menuAction != null) menuAction.onClick.AddListener(PressMenu);
            if (mainTab != null) mainTab.onClick.AddListener(() => ShowPage(0));
            if (recordTab != null) recordTab.onClick.AddListener(() => ShowPage(1));
            root.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Rest()
        {
            if (rested) return;
            rested = true;
            sheetRest = sheet.anchoredPosition;
        }

        bool leavingMenu;

        /// <summary>MENÜYE DÖN'e basıldı: karartma sürerken rapor açık kalır ama başka seçim kabul edilmez (Enter ya da YENİDEN BAŞLA
        /// menüye dönüşün karartmasını yarıda kesip odayı kilitliyordu).</summary>
        public bool LeavingMenu => leavingMenu;

        /// <summary>YENİDEN BAŞLA (Enter ya da düğme).</summary>
        public void PressRestart() { if (IsOpen && !leavingMenu) RestartClicked?.Invoke(); }

        /// <summary>MENÜYE DÖN (düğme); bir kez.</summary>
        public void PressMenu()
        {
            if (!IsOpen || leavingMenu) return;
            leavingMenu = true;
            if (action != null) action.interactable = false;
            if (menuAction != null) menuAction.interactable = false;
            MenuClicked?.Invoke();
        }

        void ResetLeaving()
        {
            leavingMenu = false;
            if (action != null) action.interactable = true;
            if (menuAction != null) menuAction.interactable = true;
        }

        /// <summary>Raporu açar (null kapatır); açıkken yeniden bağlamak (dil) diziyi baştan oynatmaz.</summary>
        public void Bind(FinalReportData d)
        {
            Rest();
            data = d;
            if (d == null)
            {
                if (!IsOpen) return;
                ResetLeaving();
                root.SetActive(false);
                Closed?.Invoke();
                return;
            }
            bool fresh = !IsOpen;
            if (fresh) ResetLeaving();
            root.SetActive(true);
            Write(d);
            if (!fresh) { ShowPage(page); return; }
            openedAt = Application.isPlaying ? Time.unscaledTime : float.NegativeInfinity;
            stamped = false;
            ShowPage(0);
            Opened?.Invoke();
            Animate();
        }

        void Write(FinalReportData d)
        {
            head.text = d.Head;
            number.text = d.Number;
            var stampInk = T.ColorOf(StampInk(d.Outcome));
            stampText.text = d.Stamp;
            stampText.color = stampOuter.color = stampInner.color = stampInk;
            // Neden damgası yalnız kayıpta (Q9'un varsayılanı; tasarımda zaferin tonu ton satırında)
            reason.gameObject.SetActive(d.Outcome != FinalOutcome.Won && !string.IsNullOrEmpty(d.Reason));
            reasonText.text = d.Reason ?? "";
            reasonText.color = reasonFrame.color = stampInk;
            LayoutRebuilder.ForceRebuildLayoutImmediate(stamp);
            if (reason.gameObject.activeSelf) PlaceReason();
            Lead(d);
            Retire();
            WriteRecord(d);
            WriteGrid(d);
            WriteColumns(d);
            RightColumn(d);
            actionLabel.text = d.Action;
            if (menuAction != null)
            {
                menuAction.gameObject.SetActive(!string.IsNullOrEmpty(d.MenuAction));
                if (menuLabel != null) menuLabel.text = d.MenuAction ?? "";
            }
        }

        /// <summary>Damga mürekkebi: kazanınca raporun soluk laciverti (<c>report.stampInk</c>; Ek 4 · E3 OP-S4), kayıpta kırmızı çift (<c>stamp.lost</c>).</summary>
        public static string StampInk(FinalOutcome outcome) => outcome switch
        {
            FinalOutcome.Won => "report.stampInk",
            _ => "stamp.lost",
        };

        /// <summary>Kâğıt-yerel tabana (y aşağı) yazının ilk satırını oturtur: yazı Baseline hizalı, kutunun dikey ortası taban.</summary>
        static void PlaceText(TMP_Text t, float x, float baseline)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(Mathf.Approximately(rt.pivot.x, 1) ? 1 : 0, 0.5f);
            rt.anchoredPosition = new Vector2(x, -baseline);
        }

        /// <summary>Yazının satırları (kurulmuş ağdan; boşsa 0) ve satırlar arası taban adımı.</summary>
        static int Lines(TMP_Text t, out float step)
        {
            step = 0;
            if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) return 0;
            t.ForceMeshUpdate(true, true);
            int n = Mathf.Max(1, t.textInfo.lineCount);
            if (n > 1) step = t.textInfo.lineInfo[0].baseline - t.textInfo.lineInfo[1].baseline;
            return n;
        }

        /// <summary>
        /// Manşet, parola ve ton satırı sabit tabanlarda (tasarım: 107,3 / 138,6 / 167; x 403, sarma 797). Uzun kayıp manşeti sarar; parola ve ton
        /// satırı önceki yazının son tabanından en az tasarımın aralığı kadar aşağıda akar. Damga dile göre genişleyince (KAYBEDİLDİ) yazılar
        /// damganın sağına kayar. Akış ızgaranın üstündeki sınırı (<c>papers.fin.lead.bottom</c>) aşarsa manşet 1 px adımlarla küçülür (en az
        /// <c>papers.fin.lead.headlineMinPx</c>).
        /// </summary>
        void Lead(FinalReportData d)
        {
            headline.text = d.Headline;
            sub.text = d.Sub;
            T.ApplyType(sub, d.SubIsMotto ? "finMotto" : "finSub");
            sub.color = T.ColorOf(d.SubIsMotto ? "report.fin.motto" : "report.fin.sub");
            bool tone = !string.IsNullOrEmpty(d.ToneLine);
            if (toneLine != null)
            {
                toneLine.gameObject.SetActive(tone);
                toneLine.text = d.ToneLine ?? "";
                T.ApplyType(toneLine, "finTone");
                bool shadow = d.ToneKey == "golgeli";
                toneLine.color = T.ColorOf(shadow ? "report.fin.toneShadow" : "report.fin.tone");
                toneLine.fontStyle = shadow ? FontStyles.Italic : FontStyles.Normal;
            }
            float x = Mathf.Max(N("papers.fin.lead.x", 403), StampRight() + N("papers.fin.lead.stampGap", 14));
            if (reason.gameObject.activeSelf) x = Mathf.Max(x, Right(reason) + N("papers.fin.lead.stampGap", 14));
            float right = N("papers.fin.lead.right", 1200);
            float limit = N("papers.fin.lead.bottom", 205), minPx = N("papers.fin.lead.headlineMinPx", 24);
            T.ApplyType(headline, "finHeadline");
            headline.color = T.ColorOf("report.fin.headline");
            foreach (var t in new[] { headline, sub, toneLine })
            {
                if (t == null) continue;
                t.textWrappingMode = TextWrappingModes.Normal;
                t.alignment = TextAlignmentOptions.BaselineLeft;
                t.rectTransform.sizeDelta = new Vector2(right - x, t.rectTransform.sizeDelta.y);
            }
            // Sığmazsa sırayla: manşet 1 px adımlarla küçülür (en az headlineMinPx); sonra aralıklar sıkışır (subGapTight, toneGapTight) ve
            // yeniden manşet; sonra (parola değilse) ikinci satır 1 px adımlarla küçülür (en az subMinPx). Hep aynı sırayla: belirlenimci.
            float headPx = headline.fontSize, subPx = sub.fontSize;
            float subMin = d.SubIsMotto ? subPx : Mathf.Min(subPx, N("papers.fin.lead.subMinPx", 17));
            var levels = new List<(bool tight, float sub)> { (false, subPx), (true, subPx) };
            for (float sp = subPx - 1; sp >= subMin - 0.01f; sp -= 1) levels.Add((true, sp));
            bool fits = false;
            foreach (var (tight, sp) in levels)
            {
                for (float hp = headPx; hp >= minPx - 0.01f; hp -= 1)
                {
                    headline.fontSize = hp; sub.fontSize = sp;
                    float hb = N("papers.fin.lead.headline", 107.3f);
                    int hl = Lines(headline, out float hs);
                    float subGap = tight ? N("papers.fin.lead.subGapTight", 26) : N("papers.fin.lead.subGap", 31.3f);
                    float toneGap = tight ? N("papers.fin.lead.toneGapTight", 23) : N("papers.fin.lead.toneGap", 28.4f);
                    float sb = Mathf.Max(N("papers.fin.lead.sub", 138.6f), hb + Mathf.Max(0, hl - 1) * hs + subGap);
                    int sl = Lines(sub, out float ss);
                    float tb = Mathf.Max(N("papers.fin.lead.tone", 167), sb + Mathf.Max(0, sl - 1) * ss + toneGap);
                    float ts = 0;
                    int tl = tone ? Lines(toneLine, out ts) : 0;
                    float bottom = tone ? tb + Mathf.Max(0, tl - 1) * ts : sb + Mathf.Max(0, sl - 1) * ss;
                    PlaceText(headline, x, hb); PlaceText(sub, x, sb); PlaceText(toneLine, x, tb);
                    if (bottom <= limit) { fits = true; break; }
                }
                if (fits) break;
            }
        }

        /// <summary>Sonuç damgasının sağ ucu (kâğıt-yerel x; dönük kutunun köşelerinden, ölçek yok sayılır).</summary>
        float StampRight() => Right(stamp);

        static float Right(RectTransform r)
        {
            float right = float.NegativeInfinity;
            var corners = new Vector3[4];
            r.GetLocalCorners(corners);
            foreach (var c in corners) right = Mathf.Max(right, ((Vector2)(r.localRotation * c) + r.anchoredPosition).x);
            return right;
        }

        /// <summary>
        /// Kayıpta neden damgası (DAĞILMA, SIĞINAK DÜŞTÜ…; Q9 varsayılanı): sonuç damgasına paralel. Yanına sığarsa (kısa sonuç damgası, ör.
        /// EN "LOST") sağına; sığmazsa (TR "KAYBEDİLDİ") sağ ucunun altına, sonuç yazısının altına bindirilir: yazıya, manşete ve ızgara
        /// başlığına binmez (<c>papers.fin.reason</c>). Küçük kâğıtta eski "sağ alt" yerine (dönük damga + ofset) yer yok.
        /// </summary>
        void PlaceReason()
        {
            T.ApplyType(reasonText, "finReason");
            LayoutRebuilder.ForceRebuildLayoutImmediate(reason);
            float rw = reason.rect.width, w = stamp.rect.width, phi = stamp.localEulerAngles.z;
            var rot = Quaternion.Euler(0, 0, phi);
            Vector2 At(float x, float y) => stamp.anchoredPosition + (Vector2)(rot * new Vector3(x, y));
            reason.anchorMin = reason.anchorMax = new Vector2(0, 1);
            reason.localEulerAngles = new Vector3(0, 0, phi);
            float gap = N("papers.fin.reason.sideGap", 8);
            if (StampRight() + gap + rw + N("papers.fin.lead.stampGap", 14) <= N("papers.fin.lead.x", 403) + N("papers.fin.reason.sideSlack", 40))
            {
                reason.pivot = new Vector2(0, 0.5f);
                reason.anchoredPosition = At(w + gap, 0);
                return;
            }
            // Sonuç yazısının alt kenarı (damganın yerel uzayında; pivot sol orta)
            stampText.ForceMeshUpdate(true, true);
            var b = stampText.textBounds;
            float bottom = Mathf.Min(stamp.InverseTransformPoint(stampText.transform.TransformPoint(new Vector3(b.min.x, b.min.y))).y,
                stamp.InverseTransformPoint(stampText.transform.TransformPoint(new Vector3(b.max.x, b.min.y))).y);
            reason.pivot = new Vector2(1, 1);
            reason.anchoredPosition = At(Mathf.Max(w - N("papers.fin.reason.inset", 4), rw), bottom - N("papers.fin.reason.belowText", 3));
        }

        /// <summary>Görünümden kalkan öğeler (FIN-S7, Q9): göstergeler, işgal oranı çizgisi ve işaretleri, ölçüt kutusu. Bağlar durur.</summary>
        void Retire()
        {
            foreach (var i in indicators) if (i?.group != null) i.group.gameObject.SetActive(false);
            if (chart != null) chart.gameObject.SetActive(false);
            if (chartTitle != null) chartTitle.gameObject.SetActive(false);
            if (chartRange != null) chartRange.gameObject.SetActive(false);
            foreach (var y in yLabels) if (y != null) y.gameObject.SetActive(false);
            if (criteriaRoot != null) criteriaRoot.SetActive(false);
        }

        void WriteRecord(FinalReportData d)
        {
            bool has = d.Record != null && d.Record.Count > 0;
            if (mainTab != null) mainTab.gameObject.SetActive(has);
            if (recordTab != null) recordTab.gameObject.SetActive(has);
            if (mainTabLabel != null) mainTabLabel.text = d.MainTab ?? "";
            if (recordTabLabel != null) recordTabLabel.text = d.RecordTab ?? "";
            for (int i = 0; i < record.Length; i++)
            {
                bool on = has && i < d.Record.Count;
                record[i].title.gameObject.SetActive(on);
                record[i].body.gameObject.SetActive(on);
                if (!on) continue;
                record[i].title.text = d.Record[i].Title;
                record[i].title.color = T.ColorOf(d.Record[i].Alert ? "report.criteria.missInk" : "ink");
                record[i].body.text = d.Record[i].Body;
            }
            if (!has) page = 0;
        }

        /// <summary>
        /// Izgara: n ≤ <c>maxWidth / colStep</c> (46) iken adım 15, hücre <c>papers.fin.grid.cellW</c>, sola dayalı; fazlasında genişlik 690,
        /// adım 690/n, hücre = adım − <c>papers.fin.grid.cellGap</c> (S6, K60; hücre hedefin görünen hücresine uyduruldu, adim_6.md sapma 4).
        /// Yazılar küçülmez. Bölge adları satır ortasında sağa dayalı; eksen 5'in katları, sütunlar dar kalırsa 10'un ya da 20'nin katları.
        /// </summary>
        void WriteGrid(FinalReportData d)
        {
            if (grid == null) return;
            if (gridTitle != null) gridTitle.text = d.GridTitle ?? "";
            int n = Mathf.Max(1, d.GridShifts);
            float step = N("papers.fin.grid.colStep", 15), cell = N("papers.fin.grid.cellW", 12), maxW = N("papers.fin.grid.maxWidth", 690);
            if (n * step > maxW) { step = maxW / n; cell = step - N("papers.fin.grid.cellGap", 3); }
            float x0 = N("papers.fin.grid.x0", 161), y0 = N("papers.fin.grid.y0", 217), rowStep = N("papers.fin.grid.rowStep", 20), cellH = N("papers.fin.grid.cellH", 14);
            grid.SetLayout(x0, y0, step, cell, rowStep, cellH, N("papers.fin.grid.swatchFrame", 1.5f));
            grid.SetHatch(N("papers.fin.grid.hatchWidth", 1.5f), N("papers.fin.grid.hatchPitch", 7));
            grid.SetColors(T.ColorOf("report.fin.free"), T.ColorOf("report.fin.occupied"), T.ColorOf("report.fin.hatch"), T.ColorOf("report.fin.legendFree"),
                T.ColorOf("report.fin.wing"), T.ColorOf("report.neutral"));
            var cells = new List<bool[]>();
            foreach (var r in d.Grid) cells.Add(r.Free);
            grid.SetCells(cells, n);
            float labelRight = N("papers.fin.grid.labelRight", 150), labelDrop = N("papers.fin.grid.labelBaseline", 11.5f);
            for (int i = 0; i < gridRowLabels.Length; i++)
            {
                var t = gridRowLabels[i];
                bool on = i < d.Grid.Count;
                t.gameObject.SetActive(on);
                if (!on) continue;
                t.text = d.Grid[i].Name;
                t.rectTransform.pivot = new Vector2(1, 0.5f);
                PlaceText(t, labelRight, y0 + i * rowStep + labelDrop);
            }
            // Eksen: etiketler arası en az papers.fin.grid.axisMinGap px
            int every = 5;
            while (every * step < N("papers.fin.grid.axisMinGap", 32) && every < 1000) every *= 2;
            float axis = N("papers.fin.grid.axisBaseline", 468.8f);
            int a = 0;
            for (int k = every; k <= n && a < gridAxisLabels.Length; k += every)
            {
                var t = gridAxisLabels[a++];
                t.gameObject.SetActive(true);
                t.text = k.ToString();
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.anchoredPosition = new Vector2(grid.ColumnCenter(k), -axis);
            }
            for (; a < gridAxisLabels.Length; a++) gridAxisLabels[a].gameObject.SetActive(false);
        }

        void WriteColumns(FinalReportData d)
        {
            void Fill(StatColumn col, string title, List<FinalStat> stats)
            {
                if (col == null) return;
                bool on = stats != null && stats.Count > 0;
                if (col.title != null) { col.title.gameObject.SetActive(on); col.title.text = title ?? ""; }
                for (int i = 0; i < col.labels.Length; i++)
                {
                    bool row = on && i < stats.Count;
                    col.labels[i].gameObject.SetActive(row);
                    col.values[i].gameObject.SetActive(row);
                    if (!row) continue;
                    col.labels[i].text = stats[i].Label;
                    col.values[i].text = stats[i].Value;
                }
                for (int i = 0; i < col.rules.Length; i++) col.rules[i].gameObject.SetActive(on && i < stats.Count);
            }
            Fill(campaignColumn, d.CampaignTitle, d.Campaign);
            Fill(recordColumn, d.Record2Title, d.Record2);
        }

        /// <summary>
        /// Sağ sütun (lejant, olay notları, FİNAL · MARS, KIRILMA ANLARI): tasarımın aralıklarıyla yukarıdan akar; son taban sınırı
        /// (<c>papers.fin.right.limit</c>: SİCİL başlık çizgisinin 12 px üstü) aşılırsa altı seviyede sırayla sıkışır (<see cref="PlaceRight"/>):
        /// lejant tek satır, olay notları tek satır, an adımı 19, an adımı 18, an yazısı 14 px ve adımı 17, bloklar arası sıkı aralıklar (Q9;
        /// an sayısı ≤ 2 iken tasarımın yerleri). Sütuna (328 px) sığmayan an iki satıra sarar.
        /// </summary>
        void RightColumn(FinalReportData d)
        {
            shownMoments = 0;
            if (momentsTitle != null) momentsTitle.text = d.MomentsTitle ?? "";
            var ink = T.ColorOf("ink");
            for (int i = 0; i < rows.Length; i++)
            {
                bool on = i < d.Moments.Count;
                rows[i].group.gameObject.SetActive(on);
                if (!on) continue;
                shownMoments++;
                var m = d.Moments[i];
                // Numarasız, kodsuz (tasarımın satırı); en yeni an LF 600, öbürleri LF 500
                if (rows[i].ring != null) rows[i].ring.transform.parent.gameObject.SetActive(false);
                if (rows[i].code != null) rows[i].code.gameObject.SetActive(false);
                if (rows[i].number != null) rows[i].number.text = m.Number.ToString();
                if (rows[i].code != null) rows[i].code.text = m.Code;
                rows[i].text.text = m.Text;
                T.ApplyType(rows[i].text, i == d.Moments.Count - 1 ? "finMomentLast" : "finMoment");
                rows[i].text.color = m.Alert ? T.ColorOf("report.counterAttackLine") : ink;
                rows[i].text.textWrappingMode = TextWrappingModes.Normal;
                var row = (RectTransform)rows[i].group.transform;
                row.sizeDelta = new Vector2(N("papers.fin.right.width", 328), row.sizeDelta.y);
            }
            for (int i = 0; i < events.Length; i++)
            {
                bool on = i < d.Events.Count;
                events[i].region.gameObject.SetActive(on);
                events[i].span.gameObject.SetActive(on);
            }
            if (marsTitle != null) { marsTitle.gameObject.SetActive(!string.IsNullOrEmpty(d.MarsTitle)); marsTitle.text = d.MarsTitle ?? ""; }
            for (int i = 0; i < wingLabels.Length; i++)
            {
                bool on = !string.IsNullOrEmpty(d.MarsTitle) && i < d.Wings.Count;
                wingLabels[i].gameObject.SetActive(on);
                if (!on) continue;
                wingLabels[i].text = d.Wings[i].Text;
                wingLabels[i].color = d.Wings[i].Done ? T.ColorOf("report.fin.motto") : T.ColorOf("report.neutral");
            }
            if (legendOccupied != null) legendOccupied.text = d.OccupiedLegend ?? "";
            if (legendFree != null) legendFree.text = d.FreeLegend ?? "";

            float limit = N("papers.fin.right.limit", 498.5f);
            int level = 0;
            if (d.Moments.Count > 2)
                for (; level < 6; level++)
                    if (PlaceRight(d, level, false) <= limit) break;
            PlaceRight(d, level, true);
        }

        /// <summary>Sağ sütunun son tabanı (kâğıt-yerel); <paramref name="apply"/> iken yazıları ve kareleri yerleştirir. Sıkışma: 1 lejant,
        /// 2 olaylar tek satır, 3 an adımı 19, 4 an adımı 18 (planın üç adımı); sığmayan uzun anlar için (TR'de üç karşı saldırı satırı ikişer
        /// satıra sarar) 5 an yazısı 14 px ve adımı 17, 6 bloklar arası sıkı aralıklar (<c>papers.fin.right.tight</c>).</summary>
        float PlaceRight(FinalReportData d, int level, bool apply)
        {
            float G(string key, float fallback) => level >= 6 && T.TryNumber("papers.fin.right.tight." + key, out float v) ? v : N("papers.fin.right." + key, fallback);
            float x = N("papers.fin.right.x", 873), textX = N("papers.fin.right.legendTextX", 891);
            float sw = N("papers.fin.right.legendSwatch", 13), swRaise = N("papers.fin.right.legendSwatchRaise", 12);
            float y = N("papers.fin.right.legendFirst", 226.5f);
            var swatches = new List<OccupationGrid.Swatch>();
            // Lejant
            if (apply) { PlaceText(legendOccupied, textX, y); swatches.Add(new OccupationGrid.Swatch(new Rect(x, y - swRaise, sw, sw), OccupationGrid.SwatchKind.Occupied)); }
            if (level >= 1)
            {
                float fx = textX + Width(legendOccupied) + N("papers.fin.right.legendGap", 14);
                if (apply) { PlaceText(legendFree, fx + (textX - x), y); swatches.Add(new OccupationGrid.Swatch(new Rect(fx, y - swRaise, sw, sw), OccupationGrid.SwatchKind.Free)); }
            }
            else
            {
                y += N("papers.fin.right.legendStep", 23);
                if (apply) { PlaceText(legendFree, textX, y); swatches.Add(new OccupationGrid.Swatch(new Rect(x, y - swRaise, sw, sw), OccupationGrid.SwatchKind.Free)); }
            }
            // Olay notları
            bool oneLine = level >= 2;
            for (int i = 0; i < events.Length && i < d.Events.Count; i++)
            {
                var e = d.Events[i];
                y += i == 0 || !oneLine ? G("groupGap", 28.3f) : N("papers.fin.right.eventStep1", 20);
                if (oneLine)
                {
                    if (apply) { events[i].region.text = Loc.F("{0} · {1}", e.Region, e.Span); events[i].span.gameObject.SetActive(false); PlaceText(events[i].region, x, y); }
                }
                else
                {
                    if (apply) { events[i].region.text = e.Region; events[i].span.text = e.Span; events[i].span.gameObject.SetActive(true); PlaceText(events[i].region, x, y); }
                    y += N("papers.fin.right.eventStep", 22.7f);
                    if (apply) PlaceText(events[i].span, x, y);
                }
            }
            // FİNAL · MARS
            if (!string.IsNullOrEmpty(d.MarsTitle))
            {
                y += G("marsGap", 31);
                if (apply) PlaceText(marsTitle, x, y);
                float wsw = N("papers.fin.right.wingSwatch", 15), wRaise = N("papers.fin.right.wingSwatchRaise", 13), wx = N("papers.fin.right.wingTextX", 897);
                for (int i = 0; i < wingLabels.Length && i < d.Wings.Count; i++)
                {
                    y += i == 0 ? G("wingFirst", 24.7f) : G("wingStep", 22);
                    if (!apply) continue;
                    PlaceText(wingLabels[i], wx, y);
                    swatches.Add(new OccupationGrid.Swatch(new Rect(x, y - wRaise, wsw, wsw), d.Wings[i].Done ? OccupationGrid.SwatchKind.Wing : OccupationGrid.SwatchKind.WingOpen));
                }
            }
            // KIRILMA ANLARI
            if (d.Moments.Count > 0)
            {
                y += G("momentsGap", 31.3f);
                if (apply) PlaceText(momentsTitle, x, y);
                float stepK = level >= 5 ? N("papers.fin.right.momentStep[3]", 17) : level >= 4 ? N("papers.fin.right.momentStep[2]", 18)
                    : level >= 3 ? N("papers.fin.right.momentStep[1]", 19) : N("papers.fin.right.momentStep[0]", 20.4f);
                float width = N("papers.fin.right.width", 328);
                for (int i = 0; i < rows.Length && i < d.Moments.Count; i++)
                {
                    y += i == 0 ? G("momentFirst", 20.3f) : stepK;
                    var t = rows[i].text;
                    T.ApplyType(t, i == d.Moments.Count - 1 ? "finMomentLast" : "finMoment");
                    if (level >= 5) t.fontSize = N("papers.fin.right.momentMinPx", 14);
                    var row = (RectTransform)rows[i].group.transform;
                    if (apply)
                    {
                        row.anchorMin = row.anchorMax = new Vector2(0, 1);
                        row.pivot = new Vector2(0, 0.5f);
                        row.anchoredPosition = new Vector2(x, -y);
                        row.sizeDelta = new Vector2(width, row.sizeDelta.y);
                    }
                    int lines = Lines(t, out float ls);
                    if (lines > 1) y += (lines - 1) * ls;
                }
            }
            if (apply && grid != null) grid.SetSwatches(swatches);
            return y;
        }

        static float Width(TMP_Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return 0;
            t.ForceMeshUpdate(true, true);
            return t.textBounds.size.x;
        }

        /// <summary>Gövdenin sayfası: 0 ana sayfa, 1 SİCİL (SİCİL yoksa 0). Tab ya da ←/→ ile bağlayıcı çağırır; sekmelere tıklanır.</summary>
        public void ShowPage(int index)
        {
            page = index == 1 && HasRecord ? 1 : 0;
            if (mainPage != null) { mainPage.alpha = page == 0 ? 1 : 0; mainPage.blocksRaycasts = page == 0; mainPage.interactable = page == 0; }
            if (recordPage != null) { recordPage.alpha = page == 1 ? 1 : 0; recordPage.blocksRaycasts = page == 1; recordPage.interactable = page == 1; }
            if (T == null) return;
            var tab = T.ColorOf("report.page.tabInk");
            var active = T.ColorOf("report.page.tabActiveInk");
            if (mainTabLabel != null) mainTabLabel.color = page == 0 ? active : tab;
            if (recordTabLabel != null) recordTabLabel.color = page == 1 ? active : tab;
            // Etkin sekmenin alt çizgisi etiketinin mürekkebiyle (krem kâğıtta görünür; yalnız etkin olanı açık)
            if (mainTabLine != null) { mainTabLine.color = active; mainTabLine.enabled = page == 0; }
            if (recordTabLine != null) { recordTabLine.color = active; recordTabLine.enabled = page == 1; }
        }

        /// <summary>Öteki sayfaya geçer (Tab, ←/→).</summary>
        public void TogglePage() => ShowPage(page == 0 ? 1 : 0);

        void Update()
        {
            if (!IsOpen) return;
            Animate();
            Lift(actionHover, actionFace, actionShadow);
            if (menuHover != null) Lift(menuHover, menuFace, menuShadow);
        }

        /// <summary>Açılış dizisi; editörde ya da açıldıktan çok sonra son hâl.</summary>
        void Animate()
        {
            if (data == null) return;
            float t = Application.isPlaying ? Time.unscaledTime - openedAt : float.PositiveInfinity;
            var dc = T.ColorOf("report.dim");
            float dimA = Mathf.Clamp01((t - dimDelay) / dimSeconds);
            dim.color = new Color(dc.r, dc.g, dc.b, dc.a * dimA);

            float p = Mathf.Clamp01((t - dimDelay - dimSeconds) / paperSeconds), e = 1 - (1 - p) * (1 - p);
            sheet.anchoredPosition = sheetRest + new Vector2(0, -1100) * (1 - e);
            sheetGroup.alpha = p > 0 ? 1 : 0;

            float s = Mathf.Clamp01((t - StampAt) / stampSeconds);
            stamp.localScale = Vector3.one * (s <= 0 ? 0 : Mathf.Lerp(1.6f, 1, s));
            if (s > 0 && !stamped && Application.isPlaying) { stamped = true; Stamped?.Invoke(data.Outcome); }
            float r = Mathf.Clamp01((t - StampAt - reasonDelay) / stampSeconds);
            reason.localScale = Vector3.one * (r <= 0 ? 0 : Mathf.Lerp(1.6f, 1, r));

            if (grid != null) grid.Drawn = Mathf.Clamp01((t - ChartAt) / chartSeconds);
            int hovered = Hovered();
            var highlight = T.ColorOf("slip.rowSelected");
            for (int i = 0; i < rows.Length && i < data.Moments.Count; i++)
            {
                rows[i].group.alpha = Mathf.Clamp01((t - ChartAt - i * rowStagger) / rowStagger);
                if (rows[i].highlight != null) rows[i].highlight.color = hovered == i ? highlight : Color.clear;
            }
        }

        /// <summary>Üzerine gelinen kırılma anı satırı; yoksa −1.</summary>
        int Hovered()
        {
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].hover != null && rows[i].hover.Over) return i;
            return -1;
        }

        /// <summary>Düğme (YENİDEN BAŞLA, MENÜYE DÖN): üzerinde 2 px kalkar, basılı 2 px iner; gölge payı tokendan (<c>space.inkButtonDrop</c>:
        /// duruşta 5, üzerinde 7, basılı 1; Ek 4 · E3 adım 6, operasyon raporunun düğmesiyle aynı; eski kod sabiti 3/5/1).</summary>
        static void Lift(UiHoverTarget hover, RectTransform face, Image shadow)
        {
            if (hover == null || face == null || shadow == null) return;
            bool pressed = hover.Pressed, over = hover.Over && !pressed;
            float lift = pressed ? -2 : over ? 2 : 0;
            float drop = pressed ? N("space.inkButtonDrop[2]", 1) : over ? N("space.inkButtonDrop[1]", 7) : N("space.inkButtonDrop[0]", 5);
            face.anchoredPosition = new Vector2(0, lift);
            shadow.rectTransform.anchoredPosition = new Vector2(0, lift - drop);
        }
    }
}
