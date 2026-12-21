using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>Eğitim notunun gösterime hazır hâli: başlık, adım sayacı, metin; bilgi adımında “Boşluk sonraki”.</summary>
    public sealed class TutorialNoteData
    {
        public string Head, Step, Title, Body, Ok, Skip;
        /// <summary>“Boşluk sonraki” (bilgi adımı); yoksa adım oyuncunun eylemini bekler.</summary>
        public bool ShowOk;
    }

    /// <summary>
    /// Rehber notu. Masada (Ek 4 · E2 adım 6c, K42; K1-rehber karesi) sağ üst köşede düz krem kâğıt (#F6EFDC, 1 px kenar, tahıl ve
    /// gölge yok, hafif saat yönü eğik), üst kenarında sarı bant; başlıkta “REHBER” ve “ADIM n/N” (CP 700 15), adım başlığı CP 700 20,
    /// metin Kalam 400 19 koyu mürekkep; altta SONRAKİ → (solda) ve EĞİTİMİ BİTİR (sağa dayalı), 1 px alt çizgili. Bu görünüş sahnededir
    /// (E2_6 betiği tokenlardan kurdu: <c>guide.note</c>, <c>type.trainingNote</c>, <c>space.trainingNoteW</c>).
    /// Baskının notu ayrıdır (<see cref="RaidGuideNoteView"/>, Ek5-E8b). Buradaki baskın kipi (<see cref="SetRaid"/>, <see cref="raidLook"/>:
    /// Revizyon 2'nin kâğıdı) artık kullanılmaz; sahnedeki değerleri kalır (Ek4-S149 b).
    /// Kâğıdın boyu metne göre uzar. Kâğıt tıklamayı yutmaz, yalnız düğmeler tıklanır. Yalnız gösterir, adımı <c>SiginakTutorial</c>
    /// yürütür. Yeni adımda kısa bir kayma.
    /// </summary>
    public sealed class TutorialNoteView : MonoBehaviour
    {
        /// <summary>Bir dikdörtgenin çapası, pivotu, yeri ve boyu.</summary>
        [Serializable]
        public struct RectLook
        {
            public Vector2 anchorMin, anchorMax, pivot, position, size;

            public static RectLook Of(RectTransform r) => new RectLook
            {
                anchorMin = r.anchorMin, anchorMax = r.anchorMax, pivot = r.pivot, position = r.anchoredPosition, size = r.sizeDelta,
            };

            public void To(RectTransform r)
            {
                if (r == null) return;
                r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = pivot;
                r.sizeDelta = size; r.anchoredPosition = position;
            }
        }

        /// <summary>Bir yazının fontu, punto, harf ve satır aralığı, rengi, stili, hizası ve dikdörtgeni.</summary>
        [Serializable]
        public struct TextLook
        {
            public TMP_FontAsset font;
            public float size, spacing, lineSpacing;
            public Color color;
            public FontStyles style;
            public TextAlignmentOptions align;
            public RectLook rect;

            public static TextLook Of(TMP_Text t) => new TextLook
            {
                font = t.font, size = t.fontSize, spacing = t.characterSpacing, lineSpacing = t.lineSpacing, color = t.color,
                style = t.fontStyle, align = t.alignment, rect = RectLook.Of(t.rectTransform),
            };

            public void To(TMP_Text t)
            {
                if (t == null) return;
                if (font != null && t.font != font) t.font = font;
                t.fontSize = size; t.characterSpacing = spacing; t.lineSpacing = lineSpacing; t.color = color;
                t.fontStyle = style; t.alignment = align;
                rect.To(t.rectTransform);
            }
        }

        /// <summary>
        /// Notun bir kipteki bütün görünüşü: sağ üst köşeden yeri (sola kaçışta x aynalanır), genişlik, metnin dışında kalan boy,
        /// kâğıdın dönüşü, kâğıt katmanları, süsler (bant, ok, alt çizgiler) ve yazılarla düğmeler.
        /// </summary>
        [Serializable]
        public sealed class Look
        {
            public Vector2 offset;
            public float width, chromeHeight, rotation;
            public Color fill = Color.white, edge = Color.white;
            public bool shadow, grain, ornaments;
            public TextLook head, step, title, body, ok, skip;
            public RectLook okButton, skipButton;
        }

        [SerializeField] RectTransform card;
        [Tooltip("Kartın köşe yeri (sağ üst; sola kaçışta sol üst) bu nesneyle taşınır.")]
        [SerializeField] RectTransform anchor;
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text head, step, title, body, okLabel, skipLabel;
        [SerializeField] Button ok, skip;
        [Tooltip("Masada metnin üstünde ve altında kalan boy (başlık, alt satır, kenar boşlukları); kâğıdın boyu metinle uzar (guide.note.heightPx'ten).")]
        [SerializeField, Min(0)] float chromeHeight = 118;
        [Header("Kâğıt katmanları")]
        [SerializeField] Image fill;
        [SerializeField] Image edge, grain, paperShadow;
        [Header("Masa süsleri (Ek 4 · E2 6c)")]
        [Tooltip("Kâğıdın üst kenarındaki sarı bant.")]
        [SerializeField] Graphic tape;
        [Tooltip("SONRAKİ'nin yanındaki ok (sembol; çevrilmez).")]
        [SerializeField] TMP_Text okArrow;
        [Tooltip("SONRAKİ ve EĞİTİMİ BİTİR'in alt çizgileri.")]
        [SerializeField] Graphic okLine, skipLine;
        [Tooltip("Ok ile SONRAKİ arasındaki boşluk ve alt çizginin yazının (okun) solundan ve sağından taşan payı (px).")]
        [SerializeField] float arrowGap = 8, lineLeftPad = 1, lineRightPad = 3;
        [Tooltip("Kullanılmıyor (Ek5-E8b): baskının notu RaidGuideNoteView. E2_6 betiği Ek 4 öncesi sahneden kopyaladı.")]
        [SerializeField] Look raidLook = new Look();

        public event Action OkClicked, SkipClicked;

        string shownTitle,shownBody,shownHead,shownStep,shownOk,shownSkip;
        bool shownInfo;
        float shownAt = -1;
        Vector2 rest;
        bool visible;
        Look deskLook;
        float titleY, bodyY;

        void Awake()
        {
            rest = card.anchoredPosition;
            deskLook = Capture();
            titleY = title != null ? title.rectTransform.anchoredPosition.y : 0;
            bodyY = body.rectTransform.anchoredPosition.y;
            ok.onClick.AddListener(() => OkClicked?.Invoke());
            skip.onClick.AddListener(() => SkipClicked?.Invoke());
            group.alpha = 0;
            group.blocksRaycasts = false;
        }

        /// <summary>Sahnedeki (masa) görünüş.</summary>
        Look Capture()
        {
            var l = new Look
            {
                offset = anchor != null ? anchor.anchoredPosition : Vector2.zero,
                width = ((RectTransform)transform).sizeDelta.x,
                chromeHeight = chromeHeight,
                rotation = Signed(card.localEulerAngles.z),
                fill = fill != null ? fill.color : Color.white,
                edge = edge != null ? edge.color : Color.white,
                shadow = paperShadow != null && paperShadow.gameObject.activeSelf,
                grain = grain != null && grain.gameObject.activeSelf,
                ornaments = tape != null && tape.gameObject.activeSelf,
                head = TextLook.Of(head), step = step != null ? TextLook.Of(step) : default, title = title != null ? TextLook.Of(title) : default,
                body = TextLook.Of(body), ok = TextLook.Of(okLabel), skip = TextLook.Of(skipLabel),
                okButton = RectLook.Of((RectTransform)ok.transform), skipButton = RectLook.Of((RectTransform)skip.transform),
            };
            return l;
        }

        static float Signed(float deg) => deg > 180 ? deg - 360 : deg;

        /// <summary>Şu anki kip (testler): baskın mı, notun kullandığı görünüş.</summary>
        public bool RaidLayout => raidSide;
        public Look Current => raidSide ? raidLook : deskLook ?? Capture();
        public Look RaidLook => raidLook;

        public void Show(TutorialNoteData d)
        {
            if(d.Title==shownTitle&&d.Body==shownBody&&d.Head==shownHead&&d.Step==shownStep&&d.Ok==shownOk&&d.Skip==shownSkip&&d.ShowOk==shownInfo){visible=true;return;}
            shownBody=d.Body;shownHead=d.Head;shownStep=d.Step;shownOk=d.Ok;shownSkip=d.Skip;shownInfo=d.ShowOk;
            if (d.Title != shownTitle) { shownTitle = d.Title; shownAt = Time.unscaledTime; }
            head.text = d.Head;
            if (step != null) step.text = d.Step ?? "";
            if (title != null) title.text = d.Title ?? "";
            body.text = d.Body;
            okLabel.text = d.Ok;
            skipLabel.text = d.Skip;
            ok.gameObject.SetActive(d.ShowOk);
            // İLK KEZ notunda (Ö7) EĞİTİMİ BİTİR yok: yazısız düğme tıklanmasın
            skip.gameObject.SetActive(!string.IsNullOrEmpty(d.Skip));
            Layout();
            visible = true;
        }

        /// <summary>
        /// Kâğıdın boyu metne göre uzar. Masada uzun adım başlığı (EN) ikinci satıra kırılırsa metin ve kâğıt bir satır aşağı iner;
        /// SONRAKİ'nin oku ve iki alt çizgi yazının genişliğine göre yerleşir (dil değişince de).
        /// </summary>
        void Layout()
        {
            var look = Current;
            float extra = 0;
            if (!raidSide && title != null)
            {
                // Başlık tek satırlık yuvada; kırılırsa ikinci satır kadar her şey aşağı
                float one = title.GetPreferredValues("Ag", 10000, 0).y;
                float h = title.GetPreferredValues(title.text, title.rectTransform.rect.width, 0).y;
                extra = Mathf.Max(0, h - one);
                var tr = title.rectTransform;
                tr.sizeDelta = new Vector2(tr.sizeDelta.x, Mathf.Max(look.title.rect.size.y, look.title.rect.size.y + extra));
                var br = body.rectTransform;
                br.anchoredPosition = new Vector2(br.anchoredPosition.x, bodyY - extra);
            }
            float bh = body.GetPreferredValues(body.text, body.rectTransform.rect.width, 0).y;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Ceil(bh + look.chromeHeight + extra));
            if (!raidSide) PlaceButtons();
        }

        /// <summary>
        /// Masa kipinde SONRAKİ'nin oku, düğmelerin genişliği (tıklama alanı) ve alt çizgiler, yazıların mürekkep kenarından: ok SONRAKİ'nin
        /// mürekkebinden <see cref="arrowGap"/> sonra; SONRAKİ'nin çizgisi mürekkebin <see cref="lineLeftPad"/> solundan okun
        /// <see cref="lineRightPad"/> sağına, EĞİTİMİ BİTİR'inki (sağa dayalı, düğmenin sağ kenarı sabit) mürekkebin iki yanından
        /// <see cref="lineLeftPad"/> taşar. Dil değişince Show yeniden çağırır.
        /// </summary>
        void PlaceButtons()
        {
            // SONRAKİ: etiket düğmenin sol kenarına çapalı (pivot x 0); mürekkep x'leri düğmenin solundan
            var okRt = (RectTransform)ok.transform;
            float labX = okLabel.rectTransform.anchoredPosition.x;
            if (!Ink(okLabel, out float o0, out float o1)) { o0 = 0; o1 = okLabel.GetPreferredValues(okLabel.text).x; }
            float inkL = labX + o0, inkR = labX + o1;
            if (okArrow != null && okArrow.gameObject.activeSelf && Ink(okArrow, out float a0, out float a1))
            {
                var ar = okArrow.rectTransform;
                ar.anchoredPosition = new Vector2(inkR + arrowGap - a0, ar.anchoredPosition.y);
                inkR += arrowGap + (a1 - a0);
            }
            okRt.sizeDelta = new Vector2(Mathf.Ceil(inkR + lineRightPad), okRt.sizeDelta.y);
            if (okLine != null)
            {
                var lr = okLine.rectTransform;
                float x0 = inkL - lineLeftPad;
                lr.anchoredPosition = new Vector2(x0, lr.anchoredPosition.y);
                lr.sizeDelta = new Vector2(inkR + lineRightPad - x0, lr.sizeDelta.y);
            }
            // EĞİTİMİ BİTİR: etiket düğmenin sağ kenarına çapalı (pivot x 1); mürekkep x'leri sağ kenara göre (eksi)
            var skRt = (RectTransform)skip.transform;
            float sx = skipLabel.rectTransform.anchoredPosition.x;
            if (!Ink(skipLabel, out float s0, out float s1)) { s1 = 0; s0 = -skipLabel.GetPreferredValues(skipLabel.text).x; }
            skRt.sizeDelta = new Vector2(Mathf.Ceil(-(sx + s0) + lineLeftPad), skRt.sizeDelta.y);
            if (skipLine != null)
            {
                var lr = skipLine.rectTransform;
                lr.anchoredPosition = new Vector2(sx + s1 + lineLeftPad, lr.anchoredPosition.y);
                lr.sizeDelta = new Vector2(s1 - s0 + 2 * lineLeftPad, lr.sizeDelta.y);
            }
        }

        /// <summary>Yazının görünür harflerinin mürekkep kenarları (yazının yereli, pivottan).</summary>
        static bool Ink(TMP_Text t, out float x0, out float x1)
        {
            t.ForceMeshUpdate();
            var ti = t.textInfo;
            x0 = float.MaxValue; x1 = float.MinValue;
            for (int i = 0; i < ti.characterCount; i++)
            {
                var c = ti.characterInfo[i];
                if (!c.isVisible) continue;
                x0 = Mathf.Min(x0, c.bottomLeft.x); x1 = Mathf.Max(x1, c.topRight.x);
            }
            return x0 < x1;
        }

        public void Hide() => visible = false;

        bool raidSide, leftSide;

        /// <summary>
        /// Eski baskın kipi (<see cref="raidLook"/>) ile masadaki not arasında geçiş. Rehber çağırmaz (Ek5-E8b). İkisi de sağ üst köşeden yerleşir.
        /// </summary>
        public void SetRaid(bool raid)
        {
            if (raid != raidSide)
            {
                raidSide = raid;
                Apply(Current);
                if (shownBody != null) Layout();
            }
            Place();
        }

        /// <summary>Kipin görünüşünü yazılara, kâğıda ve süslere uygular.</summary>
        void Apply(Look l)
        {
            if (l == null) return;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(l.width, rt.sizeDelta.y);
            card.localEulerAngles = new Vector3(0, 0, l.rotation);
            if (fill != null) fill.color = l.fill;
            if (edge != null) edge.color = l.edge;
            if (paperShadow != null) paperShadow.gameObject.SetActive(l.shadow);
            if (grain != null) grain.gameObject.SetActive(l.grain);
            if (tape != null) tape.gameObject.SetActive(l.ornaments);
            if (okArrow != null) okArrow.gameObject.SetActive(l.ornaments);
            if (okLine != null) okLine.gameObject.SetActive(l.ornaments);
            if (skipLine != null) skipLine.gameObject.SetActive(l.ornaments);
            l.head.To(head);
            if (step != null) l.step.To(step);
            if (title != null) l.title.To(title);
            l.body.To(body);
            l.ok.To(okLabel);
            l.skip.To(skipLabel);
            l.okButton.To((RectTransform)ok.transform);
            l.skipButton.To((RectTransform)skip.transform);
        }

        /// <summary>Rehberin işaretlediği hedef notun altında kalıyorsa not sol köşeye kaçar (2026-11-24); false sağa döner.</summary>
        public void SetLeft(bool left) { leftSide = left; Place(); }

        /// <summary>Kâğıdın ekran dikdörtgeni (piksel; işaretçiyle çakışma denetimi). Ekran üstü tuvalde.</summary>
        public Rect ScreenRect
        {
            get
            {
                var c = new Vector3[4]; card.GetWorldCorners(c);
                float x0 = Mathf.Min(c[0].x, c[1].x, c[2].x, c[3].x), x1 = Mathf.Max(c[0].x, c[1].x, c[2].x, c[3].x);
                float y0 = Mathf.Min(c[0].y, c[1].y, c[2].y, c[3].y), y1 = Mathf.Max(c[0].y, c[1].y, c[2].y, c[3].y);
                return Rect.MinMaxRect(x0, y0, x1, y1);
            }
        }

        void Place()
        {
            if (anchor == null) return;
            var a = new Vector2(leftSide ? 0 : 1, 1);
            var off = Current.offset;
            if (leftSide) off.x = -off.x;
            if (anchor.anchorMin == a && anchor.anchorMax == a && anchor.pivot == a && anchor.anchoredPosition == off) return;
            anchor.anchorMin = anchor.anchorMax = anchor.pivot = a;
            anchor.anchoredPosition = off;
            shownAt = Time.unscaledTime;
        }

        void Update()
        {
            float target = visible ? 1 : 0;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / 0.18f);
            group.blocksRaycasts = group.interactable = visible;
            // Yeni adım: kart 24 px sağdan kayarak gelir (0,22 s)
            float t = shownAt < 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.22f);
            card.anchoredPosition = rest + new Vector2(24 * (1 - Mathf.SmoothStep(0, 1, t)), 0);
        }
    }
}
