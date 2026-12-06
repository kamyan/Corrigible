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
    /// <c>guide.tab.gapPx</c> üstünde, <c>guide.tab.rotDeg</c> eğik, altında iğne ve hafif gölge. Baskında (<see cref="SetRaid"/>) E5'e dek
    /// bugünkü işaretçi: sahnedeki alanlar (çerçeve 1 px α 0,45, kollar çerçeveye bitişik ve 26 + 6 px, sekme 180 × 34 düz, iğnesiz).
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
        [Tooltip("Baskın kipi (E5'e dek bugünkü): çerçevenin hedefin dışındaki boşluğu (px) ve köşe kolunun boyu (px).")]
        [SerializeField, Min(0)] float padding = 8, arm = 26;
        [Tooltip("Baskın kipi: ince çerçevenin kalınlığı (px) ve opaklığı.")]
        [SerializeField, Min(0)] float thickness = 1;
        [SerializeField, Range(0, 1)] float outlineAlpha = 0.45f;

        RectTransform area;
        Rect target;
        bool visible, raidSide;
        string shownLabel;
        Vector2 raidTagSize;

        /// <summary>Gösteriliyor mu ve hedefin ekran dikdörtgeni (testler).</summary>
        public bool Visible => visible;
        public Rect Target => target;
        public string Label => shownLabel;
        public bool RaidLayout => raidSide;

        float markerPx = 6, pulseHz = 1;
        // Masa kipi (tokenlardan; temada yoksa Ek 4 · E2 6c'nin ölçtüğü değerler, tokenlarla aynı: guide.frame.alpha 0,21, guide.tab.padX 11)
        float deskArm = 25, deskThickness = 2, deskAlpha = 0.21f, deskGap = 2, tabPadX = 11, tabH = 30, tabRot = 2.1f, tabGap = 8, tabTextPx = 17;
        Color marker = new Color32(0xF5, 0xD6, 0x46, 0xFF);
        // Masa kipinde ince çerçevenin rengi (guide.frame.color; temada yoksa marker rengi). Baskında çerçeve marker renginde kalır.
        Color deskLine = new Color32(0xF5, 0xD6, 0x46, 0xFF);
        float raidTabTextPx;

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
            raidTabTextPx = tagText != null ? tagText.fontSize : 16;
            raidTagSize = tag != null ? tag.sizeDelta : new Vector2(180, 34);
            if (corners != null) foreach (var i in corners) if (i != null) i.color = marker;
            if (tagPaper != null) tagPaper.color = marker;
            foreach (var g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            if (group != null) { group.alpha = 0; group.blocksRaycasts = false; group.interactable = false; }
            ApplyMode();
        }

        /// <summary>Baskın kipi (E5'e dek bugünkü işaretçi) ya da masa kipi (Ek 4).</summary>
        public void SetRaid(bool raid)
        {
            if (raid == raidSide) return;
            raidSide = raid;
            ApplyMode();
        }

        /// <summary>Şu anki kipin ölçüleri (testler): çerçeve kalınlığı ve opaklığı, kolların çerçeveden aralığı, kolun toplam boyu.</summary>
        public (float thickness, float alpha, float gap, float armTotal) Geometry =>
            raidSide ? (thickness, outlineAlpha, 0f, arm + markerPx) : (deskThickness, deskAlpha, deskGap, deskArm);

        void ApplyMode()
        {
            var line = raidSide ? marker : deskLine; line.a = raidSide ? outlineAlpha : deskAlpha;
            foreach (var i in new[] { top, bottom, left, right }) if (i != null) i.color = line;
            if (tagPin != null) tagPin.gameObject.SetActive(!raidSide);
            if (tagShadow != null) tagShadow.enabled = !raidSide;
            if (tag != null) tag.localEulerAngles = new Vector3(0, 0, raidSide ? 0 : tabRot);
            if (tagText != null) tagText.fontSize = raidSide ? raidTabTextPx : tabTextPx;
            FitTag();
        }

        /// <summary>Sekmenin boyu: baskında sahnedeki (180 × 34), masada yazıya göre (yazı + 2 × padX) × h.</summary>
        void FitTag()
        {
            if (tag == null) return;
            if (raidSide || tagText == null) { tag.sizeDelta = raidTagSize; return; }
            float w = tagText.GetPreferredValues(tagText.text).x;
            tag.sizeDelta = new Vector2(Mathf.Ceil(w + 2 * tabPadX), tabH);
        }

        /// <summary>Hedefin çevresini işaretler (<paramref name="screen"/>: piksel, sol alt başlangıç); <paramref name="label"/> etiket metni.</summary>
        public void Point(Rect screen, string label)
        {
            target = screen; visible = true;
            if (label != shownLabel) { shownLabel = label; if (tagText != null) tagText.text = label ?? ""; FitTag(); }
            if (tag != null) tag.gameObject.SetActive(!string.IsNullOrEmpty(label));
        }

        public void Hide() => visible = false;

        /// <summary>Köşe kolları (testler ve kurulum).</summary>
        public Image[] Corners => corners;

        public void ConfigureCorners(Image[] arms) => corners = arms;

        void LateUpdate()
        {
            // Nabız: opaklık 70 → 100 % (1 Hz); görünmezken söner
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2 * Mathf.Max(0.01f, pulseHz));
            if (group != null)
            {
                float goal = visible ? Mathf.Lerp(0.7f, 1f, s) : 0;
                group.alpha = visible && group.alpha >= 0.69f ? goal : Mathf.MoveTowards(group.alpha, goal, Time.unscaledDeltaTime / 0.15f);
            }
            if (!visible || area == null) return;
            float pad = padding;
            var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, new Vector2(target.xMin - pad, target.yMin - pad), cam, out var lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, new Vector2(target.xMax + pad, target.yMax + pad), cam, out var hi);
            float w = hi.x - lo.x, h = hi.y - lo.y;
            if (raidSide) LayoutRaid(lo, hi, w, h);
            else LayoutDesk(lo, hi, w, h);
        }

        /// <summary>Baskın kipi: Ek 4 öncesi geometrinin aynısı (E5'e dek; "baskın kipinde not ve işaretçi değişmedi" testi).</summary>
        void LayoutRaid(Vector2 lo, Vector2 hi, float w, float h)
        {
            Place(top, new Vector2(lo.x, hi.y - thickness), new Vector2(w, thickness));
            Place(bottom, new Vector2(lo.x, lo.y), new Vector2(w, thickness));
            Place(left, new Vector2(lo.x, lo.y), new Vector2(thickness, h));
            Place(right, new Vector2(hi.x - thickness, lo.y), new Vector2(thickness, h));
            if (corners != null && corners.Length >= 8)
            {
                float t = markerPx, a = Mathf.Min(arm, w / 2, h / 2);
                // sol üst
                Place(corners[0], new Vector2(lo.x - t, hi.y), new Vector2(a + t, t));
                Place(corners[1], new Vector2(lo.x - t, hi.y - a), new Vector2(t, a));
                // sağ üst
                Place(corners[2], new Vector2(hi.x - a, hi.y), new Vector2(a + t, t));
                Place(corners[3], new Vector2(hi.x, hi.y - a), new Vector2(t, a));
                // sol alt
                Place(corners[4], new Vector2(lo.x - t, lo.y - t), new Vector2(a + t, t));
                Place(corners[5], new Vector2(lo.x - t, lo.y), new Vector2(t, a));
                // sağ alt
                Place(corners[6], new Vector2(hi.x - a, lo.y - t), new Vector2(a + t, t));
                Place(corners[7], new Vector2(hi.x, lo.y), new Vector2(t, a));
            }
            if (tag != null && tag.gameObject.activeSelf)
            {
                // Etiket çerçevenin üstünde ortada; tuvalin üst kenarına sığmazsa altında. Hafif zıplar.
                var size = tag.rect.size;
                float bob = 0;
                bool below = hi.y + size.y + 10 > area.rect.yMax;
                float x = Mathf.Clamp((lo.x + hi.x) / 2, area.rect.xMin + size.x / 2, area.rect.xMax - size.x / 2);
                float y = below ? lo.y - markerPx - 6 - size.y / 2 - bob : hi.y + markerPx + 6 + size.y / 2 + bob;
                tag.anchoredPosition = new Vector2(x, y) - AreaOffset(tag);
            }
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
