using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rehberin işaretçisi (geliştirici, 2026-11-24: "adım adım göstererek, şuraya bas şuraya bas"): hedefin ekran dikdörtgenine
    /// oturan dört sarı köşe parantezi (Rev6 Aşama 3 · K1-rehber: <c>guide.marker</c> #F5D646, 6 px, nabız 1 Hz, opaklık 70 → 100 %),
    /// aralarında ince soluk çerçeve ve üstünde (yer yoksa altında) iğneli kâğıt sekme ("BAK", "BURAYA BAS", "MUTFAK"…). Rehber
    /// notunun tuvalinde (ekran üstü), tıklamayı yutmaz. Yalnız gösterir; hedefi <c>SiginakTutorial</c> çözer.
    /// <para>
    /// Masada (Ek 4 · E2 adım 6c, K42; K1-rehber karesi): ince çerçeve 2 px, α <c>guide.frame.alpha</c> 0,21 (arayüz doğrusal karıştığı
    /// için karede tasarımın çizgi rengini veren değer; tasarımın sRGB karışımındaki 0,35'i değil), rengi <c>guide.frame.color</c> (Ek 4 · E2
    /// 7. adım düzeltmesi, adim_6 D5: tasarımın çizgisi marker sarısı değil, daha nötr; yoksa marker rengi); köşe kolları çerçeveden 2 px aralı,
    /// kolun toplam boyu 25 px (<c>guide.marker.armPx</c>); sekme yazıya göre geniş (yazı + 2 × <c>guide.tab.padX</c>), kol tepesinin
    /// <c>guide.tab.gapPx</c> üstünde, <c>guide.tab.rotDeg</c> eğik, altında iğne ve hafif gölge.
    /// </para>
    /// <para>
    /// Baskında (<see cref="SetRaid"/>; Ek5-E8a, Ek5-S112 (a)) HUD'daki hedefi gösterir ve tahtanın rehber sekmesinin ailesindendir (R01,
    /// <c>labels.ek5.guide</c>): sarı düz çerçeve, sağ üst köşesinde aynı boyda, renkte ve yazıda gölgeli sekme. Kol, iğne, eğiklik ve nabız yok
    /// (tahtanınkinde de yok). Çerçeve ve yer değerleri raid_tokens <c>hud.ek5.guide.pointer</c>.
    /// </para>
    /// </summary>
    public sealed class TutorialPointerView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [Tooltip("İnce soluk çerçevenin dört kenarı: üst, alt, sol, sağ.")]
        [SerializeField] Image top, bottom, left, right;
        [Tooltip("Köşe parantezleri: sol üst (yatay, dikey), sağ üst, sol alt, sağ alt — sekiz kol.")]
        [SerializeField] Image[] corners = new Image[8];
        [SerializeField] RectTransform tag;
        [SerializeField] Image tagPaper;
        [SerializeField] TMP_Text tagText;
        [Tooltip("Masa sekmesinin iğnesi ve gölgesi (Ek 4 · E2 6c); baskında kapalı.")]
        [SerializeField] Graphic tagPin;
        [SerializeField] Shadow tagShadow;
        [Tooltip("Masa kipi: çerçevenin hedefin dışındaki boşluğu (px).")]
        [SerializeField, Min(0)] float padding = 8;

        const string RaidTab = "labels.ek5.guide.", RaidFrame = "hud.ek5.guide.pointer.";

        RectTransform area;
        Rect target;
        bool visible, raidSide;
        string shownLabel;
        // Baskın sekmesinin zemini ve gölgesi: ilk baskın kipinde kurulur, sahneye yazılmaz (DeskGame masanın işaretçisini taşır)
        SteelPartGraphic raidPaper;
        TutorialNoteView.TextLook deskText;

        /// <summary>Gösteriliyor mu ve hedefin ekran dikdörtgeni (testler).</summary>
        public bool Visible => visible;
        public Rect Target => target;
        public string Label => shownLabel;
        public bool RaidLayout => raidSide;

        float markerPx = 6, pulseHz = 1;
        // Masa kipi (tokenlardan; temada yoksa Ek 4 · E2 6c'nin ölçtüğü değerler, tokenlarla aynı: guide.frame.alpha 0,21, guide.tab.padX 11)
        float deskArm = 25, deskThickness = 2, deskAlpha = 0.21f, deskGap = 2, tabPadX = 11, tabH = 30, tabRot = 2.1f, tabGap = 8, tabTextPx = 17;
        Color marker = new Color32(0xF5, 0xD6, 0x46, 0xFF);
        // Masa kipinde ince çerçevenin rengi (guide.frame.color; temada yoksa marker rengi)
        Color deskLine = new Color32(0xF5, 0xD6, 0x46, 0xFF);

        void Awake()
        {
            area = (RectTransform)transform;
            var theme = SiginakTheme.Active;
            if (theme != null)
            {
                if (theme.TryGet("guide.marker.color", out var c)) marker = c;
                deskLine = theme.TryGet("guide.frame.color", out var fc) ? fc : marker;
                markerPx = theme.NumberOf("guide.marker.px", 6);
                pulseHz = theme.NumberOf("guide.marker.pulseHz", 1);
                deskArm = theme.NumberOf("guide.marker.armPx", deskArm);
                deskThickness = theme.NumberOf("guide.frame.w", deskThickness);
                deskAlpha = theme.NumberOf("guide.frame.alpha", deskAlpha);
                deskGap = theme.NumberOf("guide.frame.gap", deskGap);
                tabPadX = theme.NumberOf("guide.tab.padX", tabPadX);
                tabH = theme.NumberOf("guide.tab.h", tabH);
                tabRot = theme.NumberOf("guide.tab.rotDeg", tabRot);
                tabGap = theme.NumberOf("guide.tab.gapPx", tabGap);
                tabTextPx = theme.NumberOf("guide.tab.textPx", tabTextPx);
                if (tagText != null) tagText.color = theme.ColorOf("ink");
                if (tagText != null) theme.ApplyType(tagText, "guideTab");
            }
            if (tagText != null) { tagText.fontSize = tabTextPx; deskText = TutorialNoteView.TextLook.Of(tagText); }
            if (corners != null) foreach (var i in corners) if (i != null) i.color = marker;
            if (tagPaper != null) tagPaper.color = marker;
            foreach (var g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            if (group != null) { group.alpha = 0; group.blocksRaycasts = false; group.interactable = false; }
            ApplyMode();
        }

        /// <summary>Baskın kipi (Ek 5) ya da masa kipi (Ek 4).</summary>
        public void SetRaid(bool raid)
        {
            if (raid == raidSide) return;
            raidSide = raid;
            ApplyMode();
        }

        void ApplyMode()
        {
            var raid = RaidTheme.Active;
            var line = deskLine; line.a = deskAlpha;
            if (raidSide) line = raid.Get(RaidTab + "fill");
            foreach (var i in new[] { top, bottom, left, right }) if (i != null) i.color = line;
            if (corners != null) foreach (var i in corners) if (i != null) i.enabled = !raidSide;
            if (tagPaper != null) tagPaper.enabled = !raidSide;
            if (tagPin != null) tagPin.gameObject.SetActive(!raidSide);
            if (tagShadow != null) tagShadow.enabled = !raidSide;
            if (tag != null) { tag.localEulerAngles = new Vector3(0, 0, raidSide ? 0 : tabRot); tag.localScale = Vector3.one; }
            if (raidSide) DressRaidTab(raid);
            else if (tagText != null) deskText.To(tagText);
            if (raidPaper != null) raidPaper.gameObject.SetActive(raidSide);
            FitTag();
        }

        /// <summary>Sekme baskının çeliğinde: zemini ve gölgesi <see cref="SteelPartGraphic"/>, yazısı tahtanın sekmesindeki gibi (soldan, kendi tabanında).</summary>
        void DressRaidTab(RaidTheme t)
        {
            if (tag == null || tagText == null) return;
            if (raidPaper == null)
            {
                var go = new GameObject("Baskın sekmesi", typeof(RectTransform)) { layer = gameObject.layer, hideFlags = HideFlags.DontSave };
                var r = (RectTransform)go.transform; r.SetParent(tag, false); r.SetAsFirstSibling();
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                raidPaper = go.AddComponent<SteelPartGraphic>(); raidPaper.Kind = SteelPartGraphic.PartKind.GuideTab; raidPaper.raycastTarget = false;
            }
            float px = t.Number(RaidTab + "fontPx");
            tagText.font = DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold); tagText.fontSize = px; tagText.fontStyle = FontStyles.Normal;
            tagText.characterSpacing = t.Number(RaidTab + "letterSpacingPx") / px * 100; tagText.alignment = TextAlignmentOptions.BaselineLeft;
            t.steelText.Paint(tagText, t.Get(RaidTab + "ink"));
            var text = tagText.rectTransform;
            text.anchorMin = text.anchorMax = text.pivot = new Vector2(0, 0.5f); text.sizeDelta = new Vector2(0, 2 * px);
            text.anchoredPosition = new Vector2(t.Number(RaidTab + "padPx"), -t.Number(RaidTab + "baselinePx"));
        }

        /// <summary>Sekmenin boyu yazısından: masada (yazı + 2 × padX) × h; baskında tahtanın sekmesinin kuralı (son harfin aralığı da sayılır).</summary>
        void FitTag()
        {
            if (tag == null || tagText == null) return;
            float w = tagText.GetPreferredValues(tagText.text).x;
            var t = RaidTheme.Active;
            tag.sizeDelta = raidSide ? new Vector2(w + t.Number(RaidTab + "letterSpacingPx") + 2 * t.Number(RaidTab + "padPx"), t.Number(RaidTab + "heightPx"))
                : new Vector2(Mathf.Ceil(w + 2 * tabPadX), tabH);
        }

        /// <summary>Hedefin çevresini işaretler (<paramref name="screen"/>: piksel, sol alt başlangıç); <paramref name="label"/> etiket metni.</summary>
        public void Point(Rect screen, string label)
        {
            target = screen; visible = true;
            if (label != shownLabel) { shownLabel = label; if (tagText != null) tagText.text = label ?? ""; FitTag(); }
            if (tag != null) tag.gameObject.SetActive(!string.IsNullOrEmpty(label));
        }

        public void Hide() => visible = false;

        /// <summary>Sekmenin boyu (öğretici baskında reddedilen girdide bir kez büyüyüp küçülür; Ö-K2). 1 olağan boy.</summary>
        public void Pulse(float scale) { if (tag != null) tag.localScale = new Vector3(scale, scale, 1); }

        /// <summary>Köşe kolları (testler ve kurulum).</summary>
        public Image[] Corners => corners;

        public void ConfigureCorners(Image[] arms) => corners = arms;

        void LateUpdate()
        {
            // Nabız (masada): opaklık 70 → 100 % (1 Hz); görünmezken söner
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2 * Mathf.Max(0.01f, pulseHz));
            if (group != null)
            {
                float goal = !visible ? 0 : raidSide ? 1 : Mathf.Lerp(0.7f, 1f, s);
                group.alpha = visible && group.alpha >= 0.69f ? goal : Mathf.MoveTowards(group.alpha, goal, Time.unscaledDeltaTime / 0.15f);
            }
            if (!visible || area == null) return;
            float k = raidSide ? HudScale : 1, pad = raidSide ? 0 : padding;
            var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, new Vector2(target.xMin - pad, target.yMin - pad), cam, out var lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, new Vector2(target.xMax + pad, target.yMax + pad), cam, out var hi);
            float w = hi.x - lo.x, h = hi.y - lo.y;
            if (raidSide) LayoutRaid(lo, hi, k);
            else LayoutDesk(lo, hi, w, h);
        }

        /// <summary>Bu tuvalin biriminde baskın HUD'unun bir px'i: HUD 1920 × 1080'i ekrana sığdırır, bu tuval yalnız ene bakar (16:9'da 1).</summary>
        float HudScale => Mathf.Min(area.rect.width / 1920, area.rect.height / 1080);

        /// <summary>
        /// Baskın kipi: çerçeve hedefin <c>padPx</c> dışında; sekme, tahtanınkinin karenin köşesine göre durduğu gibi, çerçevenin sağ üst köşesinden
        /// <c>offsetPx</c>. Ekranın sağına sığmıyorsa (EMRİ İLET) çerçevenin soluna dayanır ve hedefin üst kenarını <c>risePx</c> aşar.
        /// </summary>
        void LayoutRaid(Vector2 lo, Vector2 hi, float k)
        {
            var t = RaidTheme.Active;
            Vector2 pad = k * t.Number(RaidFrame + "padPx") * Vector2.one, size = hi - lo + 2 * pad;
            float targetTop = hi.y, th = k * t.Number(RaidFrame + "widthPx");
            lo -= pad; hi += pad;
            Place(top, new Vector2(lo.x, hi.y - th), new Vector2(size.x, th));
            Place(bottom, lo, new Vector2(size.x, th));
            Place(left, new Vector2(lo.x, lo.y + th), new Vector2(th, size.y - 2 * th));
            Place(right, new Vector2(hi.x - th, lo.y + th), new Vector2(th, size.y - 2 * th));
            if (tag == null || !tag.gameObject.activeSelf) return;
            tag.localScale = new Vector3(k, k, 1);
            Vector2 box = k * tag.sizeDelta, at = hi + k * new Vector2(t.Number(RaidTab + "offsetPx[0]"), t.Number(RaidTab + "offsetPx[1]"));
            if (at.x + box.x > area.rect.xMax) at = new Vector2(lo.x, targetTop + k * t.Number(RaidFrame + "risePx") - box.y / 2);
            tag.anchoredPosition = new Vector2(at.x + box.x / 2, Mathf.Min(at.y, area.rect.yMax - box.y / 2)) - AreaOffset(tag);
        }

        /// <summary>
        /// Masa kipi (Ek 4 · E2 6c): ince çerçeve dolgulu dikdörtgenin içinde (kalınlık <c>guide.frame.w</c>); kollar onun dışında,
        /// <c>guide.frame.gap</c> aralı, köşe karesi dahil toplam boy <c>guide.marker.armPx</c>; sekme kol tepesinin <c>guide.tab.gapPx</c> üstünde.
        /// </summary>
        void LayoutDesk(Vector2 lo, Vector2 hi, float w, float h)
        {
            float th = deskThickness, gap = deskGap, t = markerPx, o = gap + t;
            Place(top, new Vector2(lo.x, hi.y - th), new Vector2(w, th));
            Place(bottom, new Vector2(lo.x, lo.y), new Vector2(w, th));
            Place(left, new Vector2(lo.x, lo.y + th), new Vector2(th, h - 2 * th));
            Place(right, new Vector2(hi.x - th, lo.y + th), new Vector2(th, h - 2 * th));
            if (corners != null && corners.Length >= 8)
            {
                float L = Mathf.Min(deskArm, w / 2 + o, h / 2 + o);
                // sol üst: yatay kol köşe karesini taşır, dikey kol onun altından
                Place(corners[0], new Vector2(lo.x - o, hi.y + gap), new Vector2(L, t));
                Place(corners[1], new Vector2(lo.x - o, hi.y + o - L), new Vector2(t, L - t));
                // sağ üst
                Place(corners[2], new Vector2(hi.x + o - L, hi.y + gap), new Vector2(L, t));
                Place(corners[3], new Vector2(hi.x + gap, hi.y + o - L), new Vector2(t, L - t));
                // sol alt
                Place(corners[4], new Vector2(lo.x - o, lo.y - o), new Vector2(L, t));
                Place(corners[5], new Vector2(lo.x - o, lo.y - gap), new Vector2(t, L - t));
                // sağ alt
                Place(corners[6], new Vector2(hi.x + o - L, lo.y - o), new Vector2(L, t));
                Place(corners[7], new Vector2(hi.x + gap, lo.y - gap), new Vector2(t, L - t));
            }
            if (tag != null && tag.gameObject.activeSelf)
            {
                // Sekme çerçevenin ortasında, kol tepesinin gapPx üstünde (alt kenarı); tuvalin üst kenarına sığmazsa altında
                var size = tag.rect.size;
                bool below = hi.y + o + tabGap + size.y + 4 > area.rect.yMax;
                float x = Mathf.Clamp((lo.x + hi.x) / 2, area.rect.xMin + size.x / 2, area.rect.xMax - size.x / 2);
                float y = below ? lo.y - o - tabGap - size.y / 2 : hi.y + o + tabGap + size.y / 2;
                tag.anchoredPosition = new Vector2(x, y) - AreaOffset(tag);
            }
        }

        /// <summary>Alanın merkezine göre yerel noktadan çocuğun anchoredPosition'ına (çocuk merkez çapalı, pivot ortada).</summary>
        Vector2 AreaOffset(RectTransform child) => Vector2.Scale(area.rect.size, child.anchorMin - new Vector2(0.5f, 0.5f)) + area.rect.center;

        void Place(Image bar, Vector2 min, Vector2 size)
        {
            if (bar == null) return;
            var rt = bar.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = Vector2.zero;
            rt.sizeDelta = size;
            rt.anchoredPosition = min - area.rect.center;
        }
    }
}
