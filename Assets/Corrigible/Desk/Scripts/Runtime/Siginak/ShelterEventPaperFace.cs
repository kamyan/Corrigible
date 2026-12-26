using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Olay tutanağının yüzü (KOS aşama 4, tasarım §7; Rev6 3.18 üç sütun; Ek 4 · E3 9b/9d tasarım K8R): yatay 240 × 145,2 mm
    /// (<c>shelterEvent.paper.heightMm</c>), 1 birim = 1 mm, sol üst orijin (aday kartı ailesi, <see cref="AdmissionPaperFace"/>).
    /// Yukarıdan aşağı: üstte ortada metal kıskaç (kâğıdın üst kenarını tutar, altında yumuşak gölge); künye "KYGA · OLAY TUTANAĞI"
    /// (sabit, <c>DeskLocText</c>) ve sağda vardiya ile belge çekmecesi; künyenin altında ortak çift çizgi (<c>report.head.rule</c>);
    /// başlık ve aynı satırın sağında kişi (sağ etiket yuvası; sığmazsa başlığın altına iner); gövde (sarar; en az iki satırlık yer);
    /// tablo başlığı "SEÇENEK" | "BEDEL" | "RİSK" (sabit; sunucu ödülünde ikinci "ETKİ", üçüncü başlıksız) ve altında düz çizgi; en çok üç
    /// seçenek satırı (satır adımı en az <c>layout.row.minMm</c>, her satırın altında düz çizgi): SEÇENEK sütununda işaret kutusu
    /// (seçiliyse içinde "×") + "1 · ad" + GÜVENLİ/EŞİK, BEDEL sütununda bedel (kapalı satırda yerine gri ya da YZ nedenliyse kırmızı,
    /// kesik kenarlı, dönük "KAPALI" izi), RİSK sütununda risk (amber; YZ'ye dokunuyorsa kırmızı) ve kit kilidi alt alta, kapalı
    /// satırda yalnız gerekçe. Seçili satırın arkasında opak sarı bant (içeriğin dışına taşar). Altta solda not satırı (alta yaslı, gri),
    /// sağda KARAR kutusu: "KARAR", seçili satırın adı (seçim yoksa ipucu) ve satır seçiliyken ayrı siyah düğme "KARARI DAMGALA"
    /// (sabit, <c>DeskLocText</c>); en üstte karar izi ("KARARA BAĞLANDI" + seçenek, çift kenar, 4°).
    /// <para>Puntolar K8D'deki piksel hedeflerinden türer (<see cref="PxPerMm"/>: el kesri <c>shelterEvent.hand.k8d.heightFraction</c>,
    /// 0,5602 → 4,1667 px/mm); ölçüler ve aralıklar <c>shelterEvent.layout.*</c> tokenlarından (yoksa 9. adımdan önceki kod değeri).</para>
    /// <para>Elde (<see cref="SetPostWorld"/>; görünüm yazar) kâğıt son işlem sonrası katmanda çizilir: tuvalin ilk çocuğu ışıksız düz
    /// kâğıt (<c>shelterEvent.paper.postWorld</c>), son çocuğu oda ışığıyla koyulaşan siyah örtü (<see cref="MapPaperShade"/>); kenar
    /// çizgisi gizlenir. Tepside ve çekmecede kâğıt ışıklı Quad'dır.</para>
    /// <para>Satırlar sarar, punto küçülmez; sığmazsa <see cref="AdmissionPaperFace.Overflowing"/> (içerik KARAR kutusunun ya da not
    /// satırının üstüne taşar). Tık eşlemesi görünümdedir: <see cref="RowAt"/>, <see cref="ConfirmContains"/> (KARAR kutusunun tamamı).
    /// Yüz <c>Loc</c> çağırmaz: dinamik metin <see cref="ShelterEventPaperData"/> ile çevrilmiş gelir.</para>
    /// </summary>
    public sealed class ShelterEventPaperFace : AdmissionPaperFace
    {
        const float Px = 0.25f;
        /// <summary>Rev6 3.18: üç sütun için 210 → 240 mm (<c>shelterEvent.paper.widthMm</c>; prefab Quad, tuval ve çarpıştırıcı Rev6A3K8OkumaOnce ile eşit).</summary>
        public const float WidthMm = 240f;
        /// <summary>Ek 4 · E3 9b (K34, cevap Q8): kâğıdın boyu tokendan (<c>shelterEvent.paper.heightMm</c> 145,2; yedek 148). Prefab Quad,
        /// tuval ve çarpıştırıcı aynı ölçüde (tek seferlik betik).</summary>
        public static float HeightMm => ThemeNum("shelterEvent.paper.heightMm", 148f);
        public const int MaxRows = ShelterEventPaperData.MaxRows;

        // Değişmeyen piksel hedefleri (K8D, 1080p; mm puntoya Em ile çevrilir)
        const float HeaderPx = 14f, BodyPx = 20f, ColPx = 14f, NamePx = 22f, SafePx = 14f;
        const float ConfirmWordPx = 14f, ConfirmButtonPx = 18f, StampPx1 = 30f, StampPx2 = 20f;
        const float Border = 1 * Px, ColumnGap = 4f, NameStep = 1.3f, ValueStep = 1.3f;
        const float SafeSpacing = 0.08f, ClosedTiltDeg = 3f, ClosedDashThickness = 0.4f, ClosedStep = 3.2f / 2.8f;
        static readonly float[] ClosedDash = { 1.6f, 1.0f };
        const float StampStep1 = 6.8f / 6f, StampStep2 = 5.4f / 4.5f, StampSpacing = 0.1f;
        const float StampOuter = 0.9f, StampInnerGap = 1.2f, StampInnerBorder = 0.35f, StampPadX = 4f, StampPadY = 2.2f;
        /// <summary>Satırın son taban çizgisinin altındaki iniş payı (em; satır yüksekliği hesabı).</summary>
        const float DescentEm = 0.25f;
        /// <summary>Karar izinin dönüşü (derece).</summary>
        public const float StampTiltDeg = 4f;

        [Header("Kâğıt kenarı")]
        [SerializeField] AdmissionFrame edge = new AdmissionFrame();

        [Header("Ek 4 · E3 9c: elde son işlem sonrası kâğıt")]
        [Tooltip("Tuvalin (içerik kökünün) ilk çocuğu: ışıksız düz kâğıt (shelterEvent.paper.postWorld); yalnız elde açık.")]
        [SerializeField] Image postWorldPaper;
        [Tooltip("İçerik kökünün son çocuğu: oda ışığıyla koyulaşan siyah örtü (MapPaperShade sürer); yalnız elde açık.")]
        [SerializeField] Image postWorldShade;
        [Tooltip("Kâğıdın hemen üstünde: çekmecenin ışığının kâğıttaki izi (belge_cekmecesi_isigi.png); yalnız ele alışın geçişinde açık.")]
        [SerializeField] Image drawerLight;

        [Header("Ek 4 · E3 9d: metal kıskaç")]
        [SerializeField] Image clipShadow;
        [SerializeField] Image clipBody;
        [SerializeField] UIVerticalGradient clipGradient;

        [Header("Ek 4 · E3 9d: BEDEL değerinin fontları")]
        [Tooltip("Tasarımın BEDEL fontu (CP 700 20).")]
        [SerializeField] TMP_FontAsset valueFont;
        [Tooltip("Sıkı yerleşimde birden çok satıra sarılan BEDEL değerinin fontu (gövdenin LF 400 20'si).")]
        [SerializeField] TMP_FontAsset proseFont;

        [Header("Künye ve başlık")]
        [Tooltip("Sabit künye (DeskLocText: \"KYGA · OLAY TUTANAĞI\").")]
        [SerializeField] TMP_Text header;
        [SerializeField] TMP_Text shift;
        [Tooltip("Ek 4 · E3 9d: künyenin altındaki çift çizgi (report.head.rule): kalın ve ince.")]
        [SerializeField] Image headRuleThick;
        [SerializeField] Image headRuleThin;
        [SerializeField] TMP_Text title;
        [Tooltip("Sağ etiket yuvası (başlık satırının sağında): kişi ya da bina.")]
        [SerializeField] TMP_Text person;
        [SerializeField] TMP_Text body;

        [Header("Tablo")]
        [Tooltip("Sabit sütun başlıkları (DeskLocText: \"SEÇENEK\", \"BEDEL\", \"RİSK\"; sunucu ödülünde ikincisi \"ETKİ\").")]
        [SerializeField] TMP_Text colDecision;
        [SerializeField] TMP_Text colCost;
        [SerializeField] TMP_Text colRisk;
        [Tooltip("Sunucu ödülünde false: üçüncü sütun girdi satırıdır, başlık yazılmaz.")]
        [SerializeField] bool showRiskHeader = true;
        [SerializeField] Image tableRule;

        [Header("Satırlar (en çok üç)")]
        [SerializeField] TMP_Text[] rowName = new TMP_Text[MaxRows];
        [SerializeField] TMP_Text[] rowSafe = new TMP_Text[MaxRows];
        [SerializeField] TMP_Text[] rowCost = new TMP_Text[MaxRows];
        [SerializeField] TMP_Text[] rowRisk = new TMP_Text[MaxRows];
        [SerializeField] TMP_Text[] rowKit = new TMP_Text[MaxRows];
        [SerializeField] TMP_Text[] rowClosed = new TMP_Text[MaxRows];
        [SerializeField] AdmissionFrame[] rowMark = { new AdmissionFrame(), new AdmissionFrame(), new AdmissionFrame() };
        [Tooltip("Ek 4 · E3 9d: seçili satırın işaret kutusundaki \"×\".")]
        [SerializeField] TMP_Text[] rowCross = new TMP_Text[MaxRows];
        [Tooltip("Kapalı satırın küçük KAPALI izi (BEDEL sütununda; dönük kök, kesik çerçeve, yazı).")]
        [SerializeField] RectTransform[] rowStamp = new RectTransform[MaxRows];
        [Tooltip("Rev6 S30: KAPALI izinin kesik çerçevesi (izin ilk çocuğu).")]
        [SerializeField] UILineGraphic[] rowStampDashed = new UILineGraphic[MaxRows];
        [SerializeField] TMP_Text[] rowStampText = new TMP_Text[MaxRows];
        [Tooltip("Seçili satırın opak sarı bandı (metinlerin arkasında).")]
        [SerializeField] Image[] rowBand = new Image[MaxRows];
        [Tooltip("Ek 4 · E3 9d: her satırın altındaki düz çizgi (sonuncusu tablonun sonu).")]
        [SerializeField] Image[] rowRules = new Image[MaxRows];

        [Header("Alt bant")]
        [SerializeField] TMP_Text note;
        [SerializeField] AdmissionFrame confirmFrame = new AdmissionFrame();
        [Tooltip("Sabit KARAR sözcüğü (DeskLocText).")]
        [SerializeField] TMP_Text confirmLine1;
        [Tooltip("Seçili satırın adı; seçim yoksa ipucu.")]
        [SerializeField] TMP_Text confirmLine2;
        [Tooltip("KARAR düğmesinin siyah dolgusu (satır seçiliyken).")]
        [SerializeField] Image confirmFill;
        [Tooltip("Ek 4 · E3 9d: düğmenin altındaki koyu dudak (dolgunun arkasında, aşağı kaydırılmış).")]
        [SerializeField] Image confirmLip;
        [Tooltip("Ek 4 · E3 9d: düğmenin sabit yazısı (DeskLocText: \"KARARI DAMGALA\").")]
        [SerializeField] TMP_Text confirmButton;

        [Header("Karar izi (dönük kök)")]
        [SerializeField] RectTransform stamp;
        [Tooltip("İşaretin çerçevesi (satırlar ya da KARAR kutusu); dinlenirken alfası 0.")]
        [SerializeField] CueGlow cue;
        [SerializeField] CanvasGroup stampGroup;
        [SerializeField] AdmissionFrame stampOuter = new AdmissionFrame();
        [SerializeField] AdmissionFrame stampInner = new AdmissionFrame();
        [SerializeField] TMP_Text stampLine1;
        [SerializeField] TMP_Text stampLine2;

        readonly Rect[] rowRects = new Rect[MaxRows];
        Rect confirmRect, buttonRect;
        int rowCount;
        bool stampOn, postWorld;
        float stampT = 1f, rowsBottom;
        /// <summary>Ek 4 · E4 7b: son işlem sonrası kâğıdın örtücülüğü (görünüm yazar; 1 = tam).</summary>
        float postWorldCover = 1f;
        float drawerLightAlpha;

        public ShelterEventPaperData Data { get; private set; }
        public override Vector2 SizeMm => new Vector2(WidthMm, HeightMm);
        protected override bool HasData => Data != null;
        bool HasStamp => Data != null && Data.StampLines != null && Data.StampLines.Length > 0 && !string.IsNullOrEmpty(Data.StampLines[0]);

        /// <summary>Karar izi görünür (veri izi taşıyorsa).</summary>
        public bool StampVisible => stampOn && HasStamp;
        /// <summary>Yazılan satır sayısı (son yerleşim).</summary>
        public int RowCount { get { EnsureLaidOut(); return rowCount; } }
        /// <summary>KARAR kutusu (mm; sol üst köken, y aşağı).</summary>
        public Rect ConfirmRect { get { EnsureLaidOut(); return confirmRect; } }
        /// <summary>KARAR düğmesi (mm; görünür değilse sıfır).</summary>
        public Rect ButtonRect { get { EnsureLaidOut(); return buttonRect; } }
        /// <summary>Elde: son işlem sonrası kâğıt (ışıksız) ve örtü açık, kenar çizgisi kapalı.</summary>
        public bool PostWorld => postWorld;
        /// <summary>Yüzün son işlem sonrası kâğıdı var (görünüm Quad'ı ancak o zaman kapatır).</summary>
        public bool HasPostWorldPaper => postWorldPaper != null;
        /// <summary>Ek 4 · E4 7b: son işlem sonrası kâğıdın örtücülüğü (0…1; <see cref="SetPostWorldCover"/>).</summary>
        public float PostWorldCover => postWorldCover;

        public TMP_Text Header => header;
        public TMP_Text Shift => shift;
        public TMP_Text Title => title;
        public TMP_Text Person => person;
        public TMP_Text Body => body;
        public TMP_Text Note => note;
        public TMP_Text ConfirmText => confirmLine2;
        public TMP_Text ConfirmWord => confirmLine1;
        public TMP_Text ConfirmButton => confirmButton;
        public RectTransform Stamp => stamp;
        public TMP_Text StampLine1 => stampLine1;
        public TMP_Text StampLine2 => stampLine2;
        public TMP_Text RowName(int i) => At(rowName, i);
        public TMP_Text RowSafe(int i) => At(rowSafe, i);
        public TMP_Text RowCost(int i) => At(rowCost, i);
        public TMP_Text RowRisk(int i) => At(rowRisk, i);
        public TMP_Text RowKit(int i) => At(rowKit, i);
        public TMP_Text RowClosed(int i) => At(rowClosed, i);
        public TMP_Text RowStampText(int i) => At(rowStampText, i);
        /// <summary>Seçili satırın işaret kutusundaki "×".</summary>
        public TMP_Text RowCross(int i) => At(rowCross, i);
        /// <summary>Satırın altındaki çizgi.</summary>
        public Image RowRule(int i) => At(rowRules, i);
        /// <summary>Kapalı satırın KAPALI izinin kökü (BEDEL sütununda).</summary>
        public RectTransform RowStamp(int i) => At(rowStamp, i);
        public UILineGraphic RowStampDashed(int i) => At(rowStampDashed, i);
        public Image RowBand(int i) => At(rowBand, i);
        public AdmissionFrame RowMark(int i) => rowMark != null && i >= 0 && i < rowMark.Length ? rowMark[i] : null;
        public Image ConfirmFill => confirmFill;
        public Image ConfirmLip => confirmLip;
        public Image HeadRuleThick => headRuleThick;
        public Image HeadRuleThin => headRuleThin;
        public Image TableRule => tableRule;
        public Image PostWorldPaper => postWorldPaper;
        /// <summary>Çekmecenin ışığının kâğıttaki izi (ele alışın geçişi).</summary>
        public Image DrawerLight => drawerLight;
        public Image PostWorldShade => postWorldShade;
        public Image ClipBody => clipBody;
        public Image ClipShadow => clipShadow;
        public TMP_Text ColDecision => colDecision;
        public TMP_Text ColCost => colCost;
        public TMP_Text ColRisk => colRisk;
        public bool ShowRiskHeader => showRiskHeader;
        /// <summary>BEDEL ve RİSK sütunlarının sol kenarı (mm).</summary>
        public static float CostColumnX => PadMm + DecisionColMm + ColumnGap;
        public static float RiskColumnX => CostColumnX + CostColMm + ColumnGap;

        static T At<T>(T[] list, int i) where T : class => list != null && i >= 0 && i < list.Length ? list[i] : null;

        /// <summary>Bütün yazılar (testler: dil, taşma ve punto denetimi).</summary>
        public System.Collections.Generic.IEnumerable<TMP_Text> Texts
        {
            get
            {
                foreach (var t in new[] { header, shift, title, person, body, colDecision, colCost, colRisk, note, confirmLine1, confirmLine2, confirmButton, stampLine1, stampLine2 })
                    if (t != null) yield return t;
                foreach (var list in new[] { rowName, rowSafe, rowCost, rowRisk, rowKit, rowClosed, rowStampText, rowCross })
                    if (list != null) foreach (var t in list) if (t != null) yield return t;
            }
        }

        // ------------------------------------------------------------------ tema

        static Color ThemeCol(string key, Color32 fallback) => BoardViewUtil.Col(key, fallback);
        static float ThemeNum(string key, float fallback) => BoardViewUtil.Num(key, fallback);
        /// <summary><c>shelterEvent.layout.*</c> sayısı (yedek: 9. adımdan önceki kod değeri ya da tasarımın değeri).</summary>
        static float L(string key, float fallback) => ThemeNum("shelterEvent.layout." + key, fallback);

        public static Color SafeInk => ThemeCol("shelterEvent.ink.safe", new Color32(0x24, 0x59, 0x2E, 0xFF));
        /// <summary>KOS aşama 6: eşiğe vardıran "güvenli" seçeneğin EŞİK etiketi; kırmızı kalır (Rev6: ayrı anahtar, ink.closed griye döndü).</summary>
        public static Color SafeWarnInk => ThemeCol("shelterEvent.ink.safeWarn", new Color32(0x9A, 0x1E, 0x14, 0xFF));
        /// <summary>Rev6 S30: kapalı satırın gerekçesi gri; nedeni YZ ise <see cref="ClosedAiInk"/>.</summary>
        public static Color ClosedInk => ThemeCol("shelterEvent.ink.closed", new Color32(0x67, 0x5F, 0x50, 0xFF));
        public static Color ClosedAiInk => ThemeCol("shelterEvent.ink.closedAi", new Color32(0x9A, 0x1E, 0x14, 0xFF));
        public static Color KitLockInk => ThemeCol("shelterEvent.ink.kitLock", new Color32(0x8A, 0x4A, 0x12, 0xFF));
        /// <summary>Ek 4 · E3 9d: işaret kutusundaki "×" (#372D0E).</summary>
        public static Color MarkInk => ThemeCol("shelterEvent.ink.mark", new Color32(0x37, 0x2D, 0x0E, 0xFF));
        public static Color DecisionStamp => ThemeCol("shelterEvent.stamp.decision.color", new Color32(0x1A, 0x47, 0x89, 0xFF));
        /// <summary>Rev6 S30: olağan KAPALI izi gri kesik; nedeni YZ ise <see cref="ClosedAiStampInk"/>.</summary>
        public static Color ClosedStampInk => ThemeCol("shelterEvent.stamp.closed.color", new Color32(0x67, 0x5F, 0x50, 0xFF));
        public static Color ClosedAiStampInk => ThemeCol("shelterEvent.stamp.closedAi.color", new Color32(0x9A, 0x1E, 0x14, 0xFF));
        /// <summary>Rev6 S30: RİSK sütunu amber; YZ'ye dokunuyorsa kırmızı.</summary>
        public static Color RiskWarnInk => ThemeCol("shelterEvent.ink.riskWarn", new Color32(0x8A, 0x4A, 0x12, 0xFF));
        public static Color RiskAiInk => ThemeCol("shelterEvent.ink.riskAi", new Color32(0x9A, 0x1E, 0x14, 0xFF));
        /// <summary>Not satırı (genel kilit, son ret). Ek 4 · E3 9d: gri (#7A7260; 1.4'te amber).</summary>
        public static Color NoteInk => ThemeCol("shelterEvent.ink.note", new Color32(0x8A, 0x4A, 0x12, 0xFF));
        /// <summary>Seçili satırın bandı (Ek 4 · E3 9d: opak #F0E3AC).</summary>
        public static Color SelectedBand => ThemeCol("shelterEvent.row.selectedBand", new Color(0.949f, 0.871f, 0.541f, 0.55f));
        public static Color ConfirmFillInk => ThemeCol("shelterEvent.confirm.fill", new Color32(0x2B, 0x27, 0x22, 0xFF));
        public static Color ConfirmTextInk => ThemeCol("shelterEvent.confirm.ink", new Color32(0xEE, 0xE6, 0xD0, 0xFF));
        /// <summary>Ek 4 · E3 9d: düğmenin altındaki dudak (#454036; tasarımda 5 px).</summary>
        public static Color ConfirmLipInk => ThemeCol("shelterEvent.confirm.lip", new Color32(0x45, 0x40, 0x36, 0xFF));
        /// <summary>Ek 4 · E3 9c: elde son işlem sonrası kâğıdın rengi (#F0E7D4).</summary>
        public static Color PostWorldPaperColour => ThemeCol("shelterEvent.paper.postWorld", new Color32(0xF0, 0xE7, 0xD4, 0xFF));
        public static float ClosedAlpha => ThemeNum("shelterEvent.row.closedAlpha", 0.45f);
        static float DecisionColMm => L("decisionColMm", 88f);
        static float CostColMm => L("costColMm", 64f);
        static float PadMm => L("padMm", 7f);

        /// <summary>RİSK satırının mürekkebi (tonuna göre; Neutral = <paramref name="neutral"/>).</summary>
        public static Color RiskInk(ShelterEventRowData r, Color neutral) =>
            r == null ? neutral : r.RiskTone == ShelterRiskTone.Ai ? RiskAiInk : r.RiskTone == ShelterRiskTone.Warn ? RiskWarnInk : neutral;

        /// <summary>K8D'de mm başına piksel (1080p): 1080 × <c>shelterEvent.hand.k8d.heightFraction</c> / <see cref="HeightMm"/> (0,5602 → 4,1667).</summary>
        public static float PxPerMm => 1080f * ThemeNum("shelterEvent.hand.k8d.heightFraction", 0.62f) / HeightMm;
        /// <summary>BEDEL değerinin (ve sunucu ödülünde ETKİ'nin) K8D puntosu (px).</summary>
        public static float ValuePx => ThemeNum("shelterEvent.layout.valuePx", 20f);
        /// <summary>RİSK değerinin K8D puntosu (Ek 4 · E3 9d: LF 600 18 px; yedek eski ValuePx).</summary>
        public static float RiskPx => L("row.riskPx", 20f);
        static float Em(float px) => px / Mathf.Max(0.01f, PxPerMm);
        /// <summary>K8D pikselinin mm karşılığı (çizgi kalınlıkları, yumuşak sprite payı).</summary>
        static float PxMm(float px) => px / Mathf.Max(0.01f, PxPerMm);
        /// <summary>Ek 4 · E4 7a (S65): yumuşak sprite'ta çizgi kutusunun mürekkebe oranı (<c>papers.op.rule.boxPerInk</c>, 4/3).</summary>
        static float RuleBoxPerInk => ThemeNum("papers.op.rule.boxPerInk", 4f / 3f);
        /// <summary>Ek 4 · E4 7a (S65): çift çizginin incesinde aynı oran (<c>report.head.rule.boxPerInkThin</c>, 1,8).</summary>
        static float RuleThinBoxPerInk => ThemeNum("report.head.rule.boxPerInkThin", 1.8f);

        // ------------------------------------------------------------------ bağlama

        /// <summary>Tutanağı yüze yazar; null boş yüz bırakır.</summary>
        public void Bind(ShelterEventPaperData d)
        {
            Data = d;
            Request();
        }

        /// <summary>
        /// Ek 4 · E3 9c: elde kâğıt son işlem sonrası katmanda (görünüm katmanı değiştirir ve Quad'ı kapatır): ışıksız kâğıt ve oda ışığı
        /// örtüsü açılır, kenar çizgisi kapanır. Tepside ve çekmecede kapalı.
        /// </summary>
        public void SetPostWorld(bool on)
        {
            postWorld = on;
            Show(postWorldPaper, on);
            Show(postWorldShade, on);
            ApplyDrawerLight();
            edge.SetActive(!on);
        }

        /// <summary>
        /// Ek 4 · E4 7b (K8R uç karesi): son işlem sonrası kâğıdın örtücülüğü; kâğıdın rengi <c>shelterEvent.paper.postWorld</c>, alfası
        /// × <paramref name="cover"/>. Görünüm tepsiye/tablaya oturduktan sonraki <c>shelterEvent.motion.crossfadeS</c> saniyede yazar
        /// (altındaki ışıklı Quad'la çapraz geçiş); örtünün alfasını <see cref="MapPaperShade.SetOpacity"/> aynı değerle çarpar.
        /// </summary>
        public void SetPostWorldCover(float cover)
        {
            cover = Mathf.Clamp01(cover);
            if (Mathf.Approximately(cover, postWorldCover)) return;
            postWorldCover = cover;
            if (postWorldPaper != null) postWorldPaper.color = PostWorldPaperTint;
        }

        /// <summary>
        /// Çekmecenin ışığının kâğıttaki izinin alfası (0 = kapalı). Görünüm (<see cref="ShelterEventPaperView"/>) çekmeceden alınan kâğıtta
        /// kare kare söndürür; mürekkebin altındadır.
        /// </summary>
        public void SetDrawerLight(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (alpha == drawerLightAlpha) return;
            drawerLightAlpha = alpha;
            ApplyDrawerLight();
        }

        void ApplyDrawerLight()
        {
            if (drawerLight == null) return;
            drawerLight.color = new Color(1, 1, 1, drawerLightAlpha);
            Show(drawerLight, postWorld && drawerLightAlpha > 0f);
        }

        /// <summary>Son işlem sonrası kâğıdın o anki rengi (<see cref="PostWorldPaperColour"/>, alfa × örtücülük).</summary>
        Color PostWorldPaperTint
        {
            get { var c = PostWorldPaperColour; c.a *= postWorldCover; return c; }
        }

        /// <summary>Karar izini gösterir/gizler: <paramref name="animate"/> basış (<c>admission.motion.stampPressS</c>), yoksa hemen.</summary>
        public void ShowStamp(bool on, bool animate)
        {
            stampOn = on;
            stampT = on && animate ? 0f : 1f;
            EnsureLaidOut();
            ApplyStampAlpha();
        }

        public override void Advance(float dt)
        {
            if (stampT >= 1f) return;
            float s = BoardViewUtil.Num("admission.motion.stampPressS", 0.12f);
            stampT = s > 0 ? Mathf.Min(1f, stampT + Mathf.Max(0f, dt) / s) : 1f;
            ApplyStampAlpha();
        }

        void ApplyStampAlpha()
        {
            bool show = StampVisible;
            Show(stamp, show);
            if (stampGroup == null) return;
            float a = show ? stampT : 0f;
            if (stampGroup.alpha != a) stampGroup.alpha = a;
        }

        protected override void OnCleared()
        {
            Show(stamp, false);
            rowCount = 0;
        }

        // ------------------------------------------------------------------ tık eşlemesi

        /// <summary>Noktanın (kâğıdın sol üstünden mm, y aşağı) düştüğü satır; satır dışındaysa −1.</summary>
        public int RowAt(Vector2 mm)
        {
            EnsureLaidOut();
            for (int i = 0; i < rowCount; i++)
            {
                var r = rowRects[i];
                if (mm.x >= r.xMin && mm.x <= r.xMax && mm.y >= r.yMin && mm.y <= r.yMax) return i;
            }
            return -1;
        }

        /// <summary>
        /// İşaret (ilk saatler planı, aşama 4): <paramref name="level"/> kadar yanan çerçeve, seçim yapılmamışken satırların çevresinde, yapılınca KARAR
        /// kutusunda. 0: görünmez (kâğıt tasarımdaki gibi).
        /// </summary>
        public void ShowCue(float level, bool confirm)
        {
            if (cue == null) return;
            if (level > 0 && Data != null)
            {
                EnsureLaidOut();
                var r = confirm || rowCount == 0 ? confirmRect : rowRects[0];
                if (!confirm) for (int i = 1; i < rowCount; i++) r = Rect.MinMaxRect(Mathf.Min(r.xMin, rowRects[i].xMin), r.yMin, Mathf.Max(r.xMax, rowRects[i].xMax), rowRects[i].yMax);
                var rt = (RectTransform)cue.transform;
                rt.anchoredPosition = new Vector2(r.center.x, -r.center.y);
                rt.sizeDelta = r.size;
            }
            cue.SetLevel(level);
        }

        public CueGlow Cue => cue;

        /// <summary>Satır kutusu (mm; sol üst köken, y aşağı).</summary>
        public Rect RowRect(int i)
        {
            EnsureLaidOut();
            return i >= 0 && i < rowCount ? rowRects[i] : Rect.zero;
        }

        /// <summary>Nokta KARAR kutusunda mı (kutunun tamamı; düğme gizliyken de).</summary>
        public bool ConfirmContains(Vector2 mm)
        {
            EnsureLaidOut();
            return Data != null && confirmRect.Contains(mm);
        }

        // ------------------------------------------------------------------ yerleşim

        /// <summary>Yazıyı ilk satırının taban çizgisine yerleştirir (<see cref="AdmissionPaperFace.Put"/>); kapladığı yükseklik.</summary>
        static float PutAt(TMP_Text t, string text, float x, float baseline, float width, float em, float line, float spacingEm, Color colour,
            bool wrap, TextAlignmentOptions align = TextAlignmentOptions.BaselineLeft) =>
            t == null ? 0f : Put(t, text, x, baseline - HandoverSlipText.Baseline(t, em, line), width, em, line, spacingEm, colour, wrap, align);

        /// <summary>
        /// Mürekkep çizgisi (üst kenarı <paramref name="inkTop"/>, kalınlığı <paramref name="ink"/>): yumuşak kenarlı sprite'ta (<c>_aa</c>,
        /// 1 px saydam pay) kutu × <paramref name="boxPerInk"/> (devir fişinin <c>InkLine</c>'ı, OP'nin yöntemi). Ek 4 · E4 7a: çarpan
        /// çağırandan (<see cref="RuleBoxPerInk"/> 4/3, çift çizginin incesi <see cref="RuleThinBoxPerInk"/>); K8R'nin çizgileri
        /// sprite'sız, çarpan etkisiz.
        /// </summary>
        static void InkLine(Image g, float x, float inkTop, float width, float ink, Color colour, float boxPerInk)
        {
            if (g == null) return;
            bool soft = Soft(g);
            float box = soft ? ink * boxPerInk : ink;
            Box(g, x, inkTop + ink / 2 - box / 2, width, box, colour);
        }

        /// <summary>
        /// Yumuşak kenarlı sprite (<c>_aa</c>) mı; öyleyse sprite pikseli K8D'de bir ekran pikseli olsun diye
        /// <c>pixelsPerUnitMultiplier</c> = <see cref="PxPerMm"/> (devir fişinin 4,8'i gibi).
        /// </summary>
        static bool Soft(Image g)
        {
            if (g == null || g.sprite == null) return false;
            if (!g.sprite.name.EndsWith("_aa", System.StringComparison.Ordinal) && !g.sprite.name.StartsWith("ui_soft", System.StringComparison.Ordinal)) return false;
            float ppu = PxPerMm;
            if (!Mathf.Approximately(g.pixelsPerUnitMultiplier, ppu)) g.pixelsPerUnitMultiplier = ppu;
            return g.sprite.name.EndsWith("_aa", System.StringComparison.Ordinal);
        }

        /// <summary>Dolgu kutusu: yumuşak kenarlı sprite'ta görünen kenar kutunun 1 px içinde, kutu her yandan 1 px büyütülür.</summary>
        static void SoftBox(Image g, float x, float top, float width, float height, Color colour)
        {
            if (g == null) return;
            float p = Soft(g) ? PxMm(1f) : 0f;
            Box(g, x - p, top - p, width + 2 * p, height + 2 * p, colour);
        }

        /// <summary>
        /// Tasarımın yerleşimi (K8R); içerik KARAR kutusuna ya da nota taşarsa sıkı yerleşim (<see cref="Compact"/>): gövde için ayrılan en az
        /// satır kalkar, tablo başlığı gövdeye yaklaşır (<c>layout.table.compactColGapMm</c>), birden çok satıra sarılan BEDEL değeri gövde
        /// fontuyla (LF 400 20; tek satırlık değerler tasarımın CP 700 20'si)
        /// ve RİSK sütunu boş satırda BEDEL ile RİSK sütunlarını birlikte kullanır. Punto küçülmez; yine sığmazsa <see cref="AdmissionPaperFace.Overflowing"/>.
        /// </summary>
        protected override void Layout()
        {
            LayoutPass(false);
            if (Overflowing) LayoutPass(true);
        }

        /// <summary>Son yerleşim sıkı mı (tasarımın aralıklarıyla sığmadı).</summary>
        public bool Compact { get; private set; }

        void LayoutPass(bool compact)
        {
            Compact = compact;
            var d = Data;
            Color ink = AdmissionPaperStyle.Ink, label = AdmissionPaperStyle.Label, secondary = AdmissionPaperStyle.Secondary;
            float overflow = 0f;
            float paperH = HeightMm, pad = PadMm;
            float x0 = pad, w = WidthMm - 2 * pad, right = x0 + w;

            // Puntolar (mm) K8D piksel hedeflerinden
            float headerEm = Em(L("head.px", HeaderPx)), shiftEm = Em(L("head.shiftPx", HeaderPx));
            float titleEm = Em(L("title.px", 34f)), personEm = Em(L("person.px", 15f));
            float bodyEm = Em(BodyPx), bodyLine = bodyEm * L("body.lineStep", 1.3f);
            float colEm = Em(ColPx), colLine = colEm * 1.3f;
            float nameEm = Em(NamePx), nameLine = nameEm * NameStep;
            float safeEm = Em(SafePx), safeLine = safeEm * 1.3f;
            float costEm = Em(ValuePx), costLine = costEm * ValueStep;
            float riskEm = Em(RiskPx), riskLine = riskEm * ValueStep;
            float reasonEm = Em(L("row.closedReasonPx", 20f)), reasonLine = reasonEm * ValueStep;
            float kitEm = Em(L("row.kitPx", 20f)), kitLine = kitEm * ValueStep;
            float noteEm = Em(L("note.px", 18f)), noteLine = noteEm * L("note.lineStep", 1.3f);

            // ---- kâğıt: kenar (tepside ve çekmecede), son işlem sonrası kâğıt ve örtü (elde)
            edge.Place(0, 0, WidthMm, paperH, Border, AdmissionPaperStyle.SlipEdge);
            edge.SetActive(!postWorld);
            if (postWorldPaper != null)
            {
                SoftBox(postWorldPaper, 0, 0, WidthMm, paperH, PostWorldPaperTint);
                Show(postWorldPaper, postWorld);
                if (postWorldPaper.transform.GetSiblingIndex() != 0) postWorldPaper.transform.SetAsFirstSibling();
            }
            if (drawerLight != null)
            {
                HandoverSlipText.Place(drawerLight.rectTransform, 0, 0, WidthMm, paperH, new Vector2(0, 1));
                if (drawerLight.transform.GetSiblingIndex() != 1) drawerLight.transform.SetSiblingIndex(1);
                ApplyDrawerLight();
            }
            if (postWorldShade != null)
            {
                // Rengi (alfası) MapPaperShade yazar; burada yalnız yer
                HandoverSlipText.Place(postWorldShade.rectTransform, 0, 0, WidthMm, paperH, new Vector2(0, 1));
                Show(postWorldShade, postWorld);
                if (postWorldShade.raycastTarget) postWorldShade.raycastTarget = false;
            }

            // ---- metal kıskaç: üst kenarın ortasında, altında yumuşak gölge
            LayoutClip();

            // ---- künye: sol sabit, sağ vardiya · belge çekmecesi (aynı taban)
            float headBase = L("head.baselineMm", 10.03f);
            string head = header != null ? header.text : null;
            float headSpacing = L("head.spacingEm", 0.1f), shiftSpacing = L("head.shiftSpacingEm", 0.04f);
            PutAt(header, head, x0, headBase, w, headerEm, headerEm * 1.3f, headSpacing, label, false);
            PutAt(shift, d.Shift, right, headBase, 0, shiftEm, shiftEm * 1.3f, shiftSpacing, label, false, TextAlignmentOptions.BaselineRight);
            overflow = Mathf.Max(overflow, WidthOf(header, head, headerEm, headSpacing) + 4f + WidthOf(shift, d.Shift, shiftEm, shiftSpacing) - w);

            // ---- künyenin altında çift çizgi (report.head.rule, px: kalın, boşluk, ince; mürekkep)
            float thick = PxMm(ThemeNum("report.head.rule.thick", 3f)), ruleGap = PxMm(ThemeNum("report.head.rule.gap", 3f));
            float thin = PxMm(ThemeNum("report.head.rule.thin", 1f)), ruleTop = L("head.ruleTopMm", 13.2f);
            Color ruleInk = ThemeCol("report.head.rule.ink", new Color32(0x1E, 0x1B, 0x16, 0xFF));
            InkLine(headRuleThick, x0, ruleTop, w, thick, ruleInk, RuleBoxPerInk);
            InkLine(headRuleThin, x0, ruleTop + thick + ruleGap, w, thin, ruleInk, RuleThinBoxPerInk);

            // ---- başlık ve sağında kişi (sağ etiket yuvası); sığmazsa kişi başlığın altına iner
            float titleBase = L("title.baselineMm", 24.84f), titleSpacing = L("title.spacingEm", 0.04f);
            PutAt(title, d.Title, x0, titleBase, w, titleEm, titleEm * 1.15f, titleSpacing, ink, false);
            float titleW = WidthOf(title, d.Title, titleEm, titleSpacing);
            overflow = Mathf.Max(overflow, titleW - w);
            float personSpacing = L("person.spacingEm", 0.04f), personW = WidthOf(person, d.Person, personEm, personSpacing);
            float bodyShift = 0f;
            if (string.IsNullOrEmpty(d.Person)) PutAt(person, null, 0, 0, 0, personEm, personEm, 0f, label, false);
            else if (titleW + L("person.gapMm", 4f) + personW <= w)
                PutAt(person, d.Person, right, L("person.baselineMm", 27.31f), 0, personEm, personEm * 1.3f, personSpacing, label, false,
                    TextAlignmentOptions.BaselineRight);
            else
            {
                // Başlığın altında solda; gövde bir satır aşağı
                bodyShift = personEm * 1.6f;
                PutAt(person, d.Person, x0, titleBase + bodyShift, w, personEm, personEm * 1.3f, personSpacing, label, false);
                overflow = Mathf.Max(overflow, personW - w);
            }

            // ---- gövde (sarar; en az layout.body.minLines satırlık yer)
            float bodyFirst = L("body.firstBaselineMm", 35.4f) + bodyShift;
            float bh = PutAt(body, d.Body, x0, bodyFirst, w, bodyEm, bodyLine, 0f, ink, true);
            int bodyLines = Mathf.Max(compact ? 1 : Mathf.RoundToInt(L("body.minLines", 1f)), Mathf.RoundToInt(bh / Mathf.Max(0.01f, bodyLine)));
            float bodyLast = bodyFirst + (Mathf.Max(1, bodyLines) - 1) * bodyLine;

            // ---- tablo başlığı: SEÇENEK | BEDEL | RİSK ve altında düz çizgi
            float leftW = DecisionColMm;
            float costX = x0 + leftW + ColumnGap, costW = CostColMm;
            float riskX = costX + costW + ColumnGap, riskW = WidthMm - pad - riskX;
            float colBase = bodyLast + (compact ? L("table.compactColGapMm", 6.6f) : L("table.colGapMm", 9.12f)), colSpacing = L("table.colSpacingEm", 0.1f);
            string cd = colDecision != null ? colDecision.text : null, cc = colCost != null ? colCost.text : null, cr = colRisk != null ? colRisk.text : null;
            PutAt(colDecision, cd, x0, colBase, leftW, colEm, colLine, colSpacing, label, false);
            PutAt(colCost, cc, costX, colBase, costW, colEm, colLine, colSpacing, label, false);
            PutAt(colRisk, showRiskHeader ? cr : null, riskX, colBase, riskW, colEm, colLine, colSpacing, label, false);
            overflow = Mathf.Max(overflow, WidthOf(colDecision, cd, colEm, colSpacing) - leftW);
            overflow = Mathf.Max(overflow, WidthOf(colCost, cc, colEm, colSpacing) - costW);
            if (showRiskHeader) overflow = Mathf.Max(overflow, WidthOf(colRisk, cr, colEm, colSpacing) - riskW);
            float ruleMm = L("table.ruleMm", 0.24f);
            float line = colBase + L("table.ruleBelowMm", 0.96f);
            InkLine(tableRule, x0, line - ruleMm / 2, w, ruleMm, ink, RuleBoxPerInk);

            // ---- satırlar: her satır üst çizgisinden (line) ölçülür, altında düz çizgi
            int total = d.Rows.Count;
            rowCount = Mathf.Min(total, MaxRows);
            if (total > MaxRows) overflow = Mathf.Max(overflow, 1f);
            float closedAlpha = ClosedAlpha;
            float markMm = L("row.markMm", 4.4f), markGap = L("row.markGapMm", 2f), markBorder = L("row.markBorderMm", 0.35f);
            float nameX = x0 + markMm + markGap, nameW = leftW - markMm - markGap;
            float rowMin = L("row.minMm", 14.16f), rowPad = L("row.bottomPadMm", 0.48f);
            float crossEm = Em(L("row.crossPx", 17f)), crossLift = L("row.crossLiftEm", 0.3f);
            float band = L("row.bandOverhangMm", 1.5f), bandTop = L("row.bandTopMm", 0.36f), bandBottom = L("row.bandBottomMm", 0.24f);
            for (int i = 0; i < MaxRows; i++)
            {
                if (i >= rowCount) { HideRow(i); continue; }
                var r = d.Rows[i];
                float alpha = r.Enabled ? 1f : closedAlpha;
                Color nameInk = Fade(ink, alpha);
                bool closedRow = !string.IsNullOrEmpty(r.Closed);

                // SEÇENEK: işaret kutusu (seçiliyse "×"), "1 · ad", GÜVENLİ/EŞİK
                float markY = line + L("row.markTopMm", 3.72f);
                var mark = rowMark != null && i < rowMark.Length ? rowMark[i] : null;
                mark?.Place(x0, markY, markMm, markMm, markBorder, Fade(ink, alpha));
                var cross = At(rowCross, i);
                if (r.Selected)
                    PutAt(cross, "×", x0 + markMm / 2f, markY + markMm / 2f + crossLift * crossEm, 0, crossEm, crossEm * 1.2f, 0f, MarkInk, false,
                        TextAlignmentOptions.Baseline);
                else PutAt(cross, null, 0, 0, 0, crossEm, crossEm, 0f, ink, false);
                float nameBase = line + L("row.nameBaselineMm", 9.12f);
                float nh = PutAt(At(rowName, i), r.Name, nameX, nameBase, nameW, nameEm, nameLine, 0f, nameInk, true);
                float lastName = nameBase + (Lines(nh, nameLine) - 1) * nameLine;
                float bottom = lastName + nameEm * DescentEm;
                if (!string.IsNullOrEmpty(r.SafeTag))
                {
                    float sb = lastName + L("row.safeBelowMm", 3.48f);
                    PutAt(At(rowSafe, i), r.SafeTag, nameX, sb, nameW, safeEm, safeLine, SafeSpacing, Fade(r.SafeWarn ? SafeWarnInk : SafeInk, alpha), false);
                    overflow = Mathf.Max(overflow, WidthOf(At(rowSafe, i), r.SafeTag, safeEm, SafeSpacing) - nameW);
                    bottom = Mathf.Max(bottom, sb + safeEm * DescentEm);
                }
                else PutAt(At(rowSafe, i), null, 0, 0, 0, safeEm, safeLine, 0f, ink, false);

                // BEDEL: bedel; kapalı satırda yerine KAPALI izi (bedel yazılmaz)
                float valueBase = line + L("row.costBaselineMm", 8.16f);
                bool showCost = r.Enabled || string.IsNullOrEmpty(r.ClosedStamp);
                if (showCost)
                {
                    Show(At(rowStamp, i), false);
                    // Sıkı yerleşimde: RİSK boşsa BEDEL iki sütunu kullanır; sarılan değer gövde fontuyla
                    var costText = At(rowCost, i);
                    bool span = compact && string.IsNullOrEmpty(r.Risk) && string.IsNullOrEmpty(r.KitLock) && !closedRow;
                    float cw2 = span ? riskX + riskW - costX : costW;
                    SetFont(costText, valueFont);
                    if (compact && WidthOf(costText, r.Cost, costEm, 0f) > cw2 + Eps) SetFont(costText, proseFont);
                    float ch = PutAt(costText, r.Cost, costX, valueBase, cw2, costEm, costLine, 0f, Fade(ink, alpha), true);
                    if (ch > 0f) bottom = Mathf.Max(bottom, valueBase + (Lines(ch, costLine) - 1) * costLine + costEm * DescentEm);
                }
                else
                {
                    PutAt(At(rowCost, i), null, 0, 0, 0, costEm, costLine, 0f, ink, true);
                    float top = line + L("row.closedStamp.topMm", 0.8f);
                    bottom = Mathf.Max(bottom, top + LayoutRowStamp(i, r, costX, top));
                }

                // RİSK: risk (tonuna göre) ve kit kilidi; kapalı satırda yalnız gerekçe
                if (closedRow)
                {
                    PutAt(At(rowRisk, i), null, 0, 0, 0, riskEm, riskLine, 0f, ink, true);
                    PutAt(At(rowKit, i), null, 0, 0, 0, kitEm, kitLine, 0f, ink, true);
                    float rh = PutAt(At(rowClosed, i), r.Closed, riskX, valueBase, riskW, reasonEm, reasonLine, 0f, r.ClosedAi ? ClosedAiInk : ClosedInk, true);
                    bottom = Mathf.Max(bottom, valueBase + (Lines(rh, reasonLine) - 1) * reasonLine + reasonEm * DescentEm);
                }
                else
                {
                    float riskBase = line + L("row.riskBaselineMm", 8.64f), next = riskBase;
                    float rh = PutAt(At(rowRisk, i), r.Risk, riskX, riskBase, riskW, riskEm, riskLine, 0f, Fade(RiskInk(r, secondary), alpha), true);
                    if (rh > 0f) { next = riskBase + Lines(rh, riskLine) * riskLine; bottom = Mathf.Max(bottom, next - riskLine + riskEm * DescentEm); }
                    float kh = PutAt(At(rowKit, i), r.KitLock, riskX, rh > 0f ? next : riskBase, riskW, kitEm, kitLine, 0f, Fade(KitLockInk, alpha), true);
                    if (kh > 0f) bottom = Mathf.Max(bottom, (rh > 0f ? next : riskBase) + (Lines(kh, kitLine) - 1) * kitLine + kitEm * DescentEm);
                    PutAt(At(rowClosed, i), null, 0, 0, 0, reasonEm, reasonLine, 0f, ink, true);
                }

                float nextLine = Mathf.Max(line + rowMin, bottom + rowPad);
                rowRects[i] = new Rect(x0, line, w, nextLine - line);
                // Seçili satırın bandı (çizgilerin arasında, içeriğin dışına taşar; çizim sırası prefab'dan, bant metinlerin arkasında)
                var bandImg = At(rowBand, i);
                if (r.Selected) Box(bandImg, x0 - band, line + bandTop, w + 2 * band, nextLine - line - bandTop - bandBottom, SelectedBand);
                else Show(bandImg, false);
                InkLine(At(rowRules, i), x0, nextLine - ruleMm / 2, w, ruleMm, ink, RuleBoxPerInk);
                line = nextLine;
            }
            rowsBottom = line;

            // ---- alt bant: KARAR kutusu (sağ alt) ve not satırı (sol, alta yaslı)
            float cw = L("confirm.wMm", 92f), chBox = L("confirm.hMm", 33.36f), border = L("confirm.borderMm", 0.5f);
            float textX = L("confirm.textXMm", 4.4f);
            float wordEm = Em(ConfirmWordPx), wordLine = wordEm * 1.3f, wordSpacing = L("confirm.wordSpacingEm", 0.1f);
            bool ready = d.ConfirmReady && d.Selected != null;
            string selection = ready ? d.Selected.Name : d.Confirm;
            float selEm = Em(ready ? L("confirm.selectionPx", 20f) : L("confirm.hintPx", 18f)), selLine = selEm * 1.3f;
            float inside = cw - 2 * textX;
            // Önce ölç: seçim satırı sığmazsa kutu yukarı uzar (alt kenar ve düğme yerinde)
            float sh = Put(confirmLine2, selection, 0, 0, inside, selEm, selLine, 0f, ready ? ink : label, true);
            float extra = Mathf.Max(0, Lines(sh, selLine) - 1) * selLine;
            float boxH = chBox + extra;
            float cx = right - cw, cy = paperH - L("confirm.bottomMm", 7.56f) - boxH;
            confirmRect = new Rect(cx, cy, cw, boxH);
            confirmFrame.Place(cx, cy, cw, boxH, border, ink);
            string word = confirmLine1 != null ? confirmLine1.text : null;
            PutAt(confirmLine1, word, cx + textX, cy + L("confirm.wordBaselineMm", 6.48f), inside, wordEm, wordLine, wordSpacing, ink, false);
            overflow = Mathf.Max(overflow, WidthOf(confirmLine1, word, wordEm, wordSpacing) - inside);
            PutAt(confirmLine2, selection, cx + textX, cy + L("confirm.selectionBaselineMm", 13.68f), inside, selEm, selLine, 0f, ready ? ink : label, true);
            float bx = cx + L("confirm.buttonXMm", 4.56f), by = cy + extra + L("confirm.buttonTopMm", 18.12f);
            float bw = L("confirm.buttonWMm", 81.84f), bhh = L("confirm.buttonHMm", 11.52f);
            if (ready)
            {
                buttonRect = new Rect(bx, by, bw, bhh);
                SoftBox(confirmFill, bx, by, bw, bhh, ConfirmFillInk);
                SoftBox(confirmLip, bx, by + PxMm(L("confirm.buttonLipPx", 5f)), bw, bhh, ConfirmLipInk);
                float buttonEm = Em(L("confirm.buttonPx", ConfirmButtonPx)), buttonSpacing = L("confirm.buttonSpacingEm", 0f);
                string label2 = confirmButton != null ? confirmButton.text : null;
                PutAt(confirmButton, label2, bx + bw / 2f, by + L("confirm.buttonBaselineMm", 7.08f), 0, buttonEm, buttonEm * 1.2f, buttonSpacing,
                    ConfirmTextInk, false, TextAlignmentOptions.Baseline);
                overflow = Mathf.Max(overflow, WidthOf(confirmButton, label2, buttonEm, buttonSpacing) - (bw - 2f));
            }
            else
            {
                buttonRect = Rect.zero;
                Show(confirmFill, false);
                Show(confirmLip, false);
                Show(confirmButton, false);
            }

            float noteW = cx - L("note.gapMm", 4f) - x0, noteTop = paperH - pad;
            if (note != null && !string.IsNullOrEmpty(d.Note))
            {
                float h = Put(note, d.Note, x0, 0, noteW, noteEm, noteLine, 0f, NoteInk, true);
                float last = paperH - L("note.bottomMm", 8.76f);
                float first = last - (Lines(h, noteLine) - 1) * noteLine;
                PutAt(note, d.Note, x0, first, noteW, noteEm, noteLine, 0f, NoteInk, true);
                noteTop = first - HandoverSlipText.Ascent(note, noteEm);
            }
            else Put(note, null, 0, 0, 0, noteEm, noteLine, 0f, ink, true);

            LayoutStamp(d, x0, noteTop);

            ContentBottomMm = rowsBottom;
            bool rowsOver = rowsBottom > Mathf.Min(cy, noteTop) - 1f + Eps;
            Overflowing = overflow > Eps || rowsOver;
        }

        static int Lines(float height, float line) => Mathf.Max(1, Mathf.RoundToInt(height / Mathf.Max(0.0001f, line)));

        /// <summary>Yazının font varlığını (ve malzemesini) değiştirir; boş varlıkta dokunmaz.</summary>
        static void SetFont(TMP_Text t, TMP_FontAsset f)
        {
            if (t == null || f == null || t.font == f) return;
            t.font = f;
            t.fontSharedMaterial = f.material;
        }

        /// <summary>Metal kıskaç (kâğıdın üst kenarının ortasında, üstüne taşar) ve altındaki yumuşak gölge (<c>layout.clip.*</c>).</summary>
        void LayoutClip()
        {
            if (clipBody == null) return;
            float cw = L("clip.wMm", 17.76f), ch = L("clip.hMm", 5.28f), top = L("clip.topMm", -2.28f);
            float x = WidthMm / 2f - cw / 2f;
            if (clipShadow != null)
            {
                // Yumuşak sprite (ui_soft_r4) şeklin padPx dışına taşar; doğrusal karışıma uyarlanan alfa (sayaç plakasının gölgesi)
                float sp = PxMm(L("clip.shadow.padPx", 7f)), dx = L("clip.shadow.dxMm", 0.36f), dy = L("clip.shadow.dyMm", 0.6f);
                float a = L("clip.shadow.alpha", 0.42f), k = L("clip.shadow.linearK", 2.2f);
                Soft(clipShadow);
                Box(clipShadow, x + dx - sp, top + dy - sp, cw + 2 * sp, ch + 2 * sp, new Color(0, 0, 0, 1 - Mathf.Pow(1 - a, k)));
                if (clipShadow.raycastTarget) clipShadow.raycastTarget = false;
            }
            SoftBox(clipBody, x, top, cw, ch, Color.white);
            if (clipBody.raycastTarget) clipBody.raycastTarget = false;
            if (clipGradient != null)
                clipGradient.SetColors(ThemeCol("shelterEvent.layout.clip.top", new Color32(0x8A, 0x8A, 0x82, 0xFF)),
                    ThemeCol("shelterEvent.layout.clip.bottom", new Color32(0x50, 0x52, 0x4A, 0xFF)));
        }

        void HideRow(int i)
        {
            Put(At(rowName, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowSafe, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowCost, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowRisk, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowKit, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowClosed, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            Put(At(rowCross, i), null, 0, 0, 0, 1f, 1f, 0f, Color.clear, false);
            if (rowMark != null && i < rowMark.Length) rowMark[i]?.SetActive(false);
            Show(At(rowStamp, i), false);
            Show(At(rowBand, i), false);
            Show(At(rowRules, i), false);
            rowRects[i] = Rect.zero;
        }

        /// <summary>
        /// Kapalı satırın küçük "KAPALI" izi: BEDEL sütununda, satırın başında, −3° dönük, kesik kenarlı; olağan kapalılıkta gri, nedeni
        /// YZ ise kırmızı (Rev6 S30). Ölçüsü <c>layout.row.closedStamp.*</c> (Ek 4 · E3 9d: ≈ 96 × 34 px, CP 700 15). Kapladığı yükseklik.
        /// </summary>
        float LayoutRowStamp(int i, ShelterEventRowData r, float x, float top)
        {
            var root = At(rowStamp, i);
            var text = At(rowStampText, i);
            if (root == null || string.IsNullOrEmpty(r.ClosedStamp)) { Show(root, false); return 0f; }
            Show(root, true);
            var colour = Fade(r.ClosedAi ? ClosedAiStampInk : ClosedStampInk, AdmissionPaperStyle.StampOpacity);
            float em = Em(L("row.closedStamp.px", 14f)), line = em * ClosedStep, border = ClosedDashThickness;
            float spacing = L("row.closedStamp.spacingEm", StampSpacing);
            float padX = L("row.closedStamp.padXMm", 1.2f), padY = L("row.closedStamp.padYMm", 0.4f);
            float tw = WidthOf(text, r.ClosedStamp, em, spacing);
            float sw = tw + 2 * (border + padX), sh = line + 2 * (border + padY);
            PlaceRotated(root, new Vector2(x + sw / 2f, top + sh / 2f), new Vector2(sw, sh), ClosedTiltDeg);
            var dashed = At(rowStampDashed, i);
            if (dashed != null)
            {
                Show(dashed, true);
                HandoverSlipText.Place(dashed.rectTransform, 0, 0, sw, sh, new Vector2(0, 1));
                float h = border / 2f;
                var path = new[] { new Vector2(h, h), new Vector2(sw - h, h), new Vector2(sw - h, sh - h), new Vector2(h, sh - h) };
                dashed.SetPathsTopLeft(new System.Collections.Generic.IReadOnlyList<Vector2>[] { path }, Vector2.zero, closed: true);
                dashed.Thickness = border;
                dashed.SetDash(ClosedDash);
                if (dashed.color != colour) dashed.color = colour;
                if (dashed.raycastTarget) dashed.raycastTarget = false;
            }
            Put(text, r.ClosedStamp, border + padX, border + padY, tw, em, line, spacing, colour, false);
            return sh;
        }

        /// <summary>
        /// Karar izi (KARARA BAĞLANDI · seçenek): yazıyı örtmesin. Dönük izin kapladığı kutu (<see cref="StampTiltDeg"/>) önce satırların
        /// altına, KARAR kutusunun üstündeki tam genişlikli boşluğa sığdırılır; sığmazsa (Ek 4 · E3 9 düzeltmesi: 145,2 mm'lik kâğıtta
        /// 139 px'lik KARAR kutusu satırlara yaklaştı) kutunun soluna, satırların altı ile notun üstü arasına (ortalanır; yine sığmazsa notun
        /// üstüne yaslanır ve son satırın boş alt payına taşar). Pay <c>layout.stamp.clearMm</c>.
        /// </summary>
        void LayoutStamp(ShelterEventPaperData d, float left, float noteTop)
        {
            if (!HasStamp || stamp == null) { ApplyStampAlpha(); return; }
            var colour = Fade(DecisionStamp, AdmissionPaperStyle.StampOpacity);
            float em1 = Em(StampPx1), line1 = em1 * StampStep1, em2 = Em(StampPx2), line2 = em2 * StampStep2;
            string l1 = d.StampLines[0], l2 = d.StampLines.Length > 1 ? d.StampLines[1] : null;
            float w1 = WidthOf(stampLine1, l1, em1, StampSpacing), w2 = WidthOf(stampLine2, l2, em2, StampSpacing);
            float tw = Mathf.Max(w1, w2);
            float frame = StampOuter + StampInnerGap + StampInnerBorder;
            float sw = tw + 2 * (frame + StampPadX);
            float sh = line1 + (string.IsNullOrEmpty(l2) ? 0f : line2) + 2 * (frame + StampPadY);
            float rad = Mathf.Abs(StampTiltDeg) * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            float bw = sw * cos + sh * sin, bh = sw * sin + sh * cos;
            float clear = L("stamp.clearMm", 3f);
            float free = confirmRect.yMin - rowsBottom;
            Vector2 centre;
            if (rowCount == 0) centre = new Vector2(WidthMm / 2f - 10f, HeightMm / 2f);
            else if (free >= bh + 2 * clear) centre = new Vector2(WidthMm / 2f - 10f, rowsBottom + free / 2f);
            else
            {
                float right = confirmRect.xMin - clear, top = rowsBottom + clear, bottom = noteTop - clear;
                float cx = Mathf.Max(left + bw / 2f, (left + right) / 2f);
                float cy = bottom - top >= bh ? (top + bottom) / 2f : bottom - bh / 2f;
                centre = new Vector2(cx, cy);
            }
            PlaceRotated(stamp, centre, new Vector2(sw, sh), StampTiltDeg);
            stampOuter.Place(0, 0, sw, sh, StampOuter, colour);
            stampInner.Place(StampOuter + StampInnerGap, StampOuter + StampInnerGap, sw - 2 * (StampOuter + StampInnerGap),
                sh - 2 * (StampOuter + StampInnerGap), StampInnerBorder, colour);
            float ty = frame + StampPadY;
            Put(stampLine1, l1, sw / 2f, ty, 0, em1, line1, StampSpacing, colour, false, TextAlignmentOptions.Baseline);
            Put(stampLine2, l2, sw / 2f, ty + line1, 0, em2, line2, StampSpacing, colour, false, TextAlignmentOptions.Baseline);
            ApplyStampAlpha();
        }

        /// <summary>Dönük kökü (merkez pivotlu) sol üst köşeli yerelde <paramref name="centre"/>'e koyar.</summary>
        static void PlaceRotated(RectTransform t, Vector2 centre, Vector2 size, float tiltDeg)
        {
            var corner = new Vector2(0, 1);
            if (t.anchorMin != corner) t.anchorMin = corner;
            if (t.anchorMax != corner) t.anchorMax = corner;
            var pivot = new Vector2(0.5f, 0.5f);
            if (t.pivot != pivot) t.pivot = pivot;
            if (t.sizeDelta != size) t.sizeDelta = size;
            var pos = new Vector3(centre.x, -centre.y, 0f);
            if (t.anchoredPosition3D != pos) t.anchoredPosition3D = pos;
            var rot = Quaternion.Euler(0, 0, tiltDeg);
            if (t.localRotation != rot) t.localRotation = rot;
            if (t.localScale != Vector3.one) t.localScale = Vector3.one;
        }
    }
}
