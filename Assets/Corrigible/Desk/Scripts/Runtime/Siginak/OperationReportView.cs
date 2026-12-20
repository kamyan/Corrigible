using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Operasyon raporunun görünümü (Rev6 Aşama 3 · OP, KARTLAR OP; Ek 4 · E3 adım 5): harita pozunda yatay kâğıt 1062 × 598, +0,30°
    /// dönük (<c>space.opReport</c>; dönüş sahneden okunur), harita siyahla kararır (<c>report.opDim</c>, doğrusal α; teleks şeridi
    /// karartmanın üstünde kalır). KYGA · OPERASYON RAPORU ve vardiya (V.014), ortak çift başlık çizgisi (<c>report.head.rule</c>),
    /// bölge · kanat başlığı ve bina · tur alt satırı, tek damga (SEKTÖR GERİ ALINDI soluk lacivert çift <c>report.stampInk</c>, İŞGAL
    /// ALTINDA / KANAT DÜŞTÜ kırmızı çift <c>stamp.lost</c>), KAZANÇ / BÖLGE / YZ blokları, KİŞİLER (rol yuvarlağı, ad, sonuç, amber yara
    /// satırı S16, deneyim, yeni unvan ve KAYBEDİLDİ damgaları), not ve dipnot (S17, <c>report.footnote</c>), MASAYA DÖN. Yukarıdan iner
    /// (0,4 s), bloklar sırayla belirir (0,12 s); dosyalanınca EVRAK tepsisine kayar (0,25 s). Satırlar sahnede hazır yuvalara yazılır;
    /// KİŞİLER satırları yaralıda uzar; blok gövdesi üç satıra uzarsa KİŞİLER ve satırlar aşağı akar (OP-V1). Yerleşim değerleri
    /// <c>papers.op</c> tokenından sahneye yazılır (Ek 4 · E3 adım 5'in tek seferlik betiği).
    /// </summary>
    public sealed class OperationReportView : MonoBehaviour
    {
        /// <summary>KAZANÇ, BÖLGE ya da YZ bloğu: başlık ve çok satırlı gövde.</summary>
        [Serializable]
        public sealed class BlockSlot
        {
            public CanvasGroup group;
            public TMP_Text title, body;
        }

        /// <summary>KİŞİLER satırı.</summary>
        [Serializable]
        public sealed class PersonSlot
        {
            public RectTransform root;
            public Image ring;
            public TMP_Text letter, name, outcome, injury, xp;
            public RectTransform titleStamp;
            public Image titleFrame;
            public TMP_Text titleText;
            public RectTransform lostStamp;
            public Image lostFrame;
            public TMP_Text lostText;
            public Image divider;
        }

        [Tooltip("Kayan kâğıt (gölge + kâğıt); pivot üst orta.")]
        [SerializeField] RectTransform sheet;
        [SerializeField] RectTransform paper, shadow;
        [SerializeField] CanvasGroup group;
        [Tooltip("Harita karartması (report.opDim: siyah, doğrusal α); kâğıtla birlikte belirir ve söner.")]
        [SerializeField] Image dim;
        [SerializeField] TMP_Text head, number;
        [Header("Başlık ve tek damga")]
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text subtitle;
        [SerializeField] RectTransform stamp;
        [SerializeField] TMP_Text stampText;
        [SerializeField] Image stampFrame;
        [Tooltip("Damganın en geniş hâli ve kâğıdın sağ kenarına uzaklığı (px).")]
        [SerializeField] float stampMaxWidth = 420, stampRightMargin = 50;
        [Header("KAZANÇ · BÖLGE · YZ")]
        [SerializeField] BlockSlot[] blocks = Array.Empty<BlockSlot>();
        [Header("KİŞİLER")]
        [SerializeField] TMP_Text peopleTitle;
        [SerializeField] PersonSlot[] people = Array.Empty<PersonSlot>();
        [Tooltip("Satır yüksekliği (px): yarasız / yaralı (amber alt satır).")]
        [SerializeField] float rowHeight = 40, injuredRowHeight = 58;
        [Tooltip("Yaralı satırın en kısa hâli (px): satırlar düğmenin üstüne taşacaksa yaralı satırlar buna dek kısalır.")]
        [SerializeField] float injuredRowMin = 52;
        [Tooltip("KİŞİLER satırlarının kâğıttaki üstü ve sağ yarının (deneyim, unvan) düğmeye çarpmadan bitmesi gereken alt sınır (px, kâğıt yerelinde aşağı pozitif).")]
        [SerializeField] float rowsTop = 313, rowsBottom = 506;
        [Tooltip("KİŞİLER başlığının tabanı en uzun blok gövdesinin son tabanından en az bu kadar aşağıda (px; OP-V1, papers.op.people.gapBelowBlocks). Gövdeler kısa kaldıkça başlık ve satırlar sahnedeki yerinde.")]
        [SerializeField] float peopleGap = 22;
        [Tooltip("Not ve dipnotun inebileceği en alt çizgi (px; kâğıt 598, alt pay 10).")]
        [SerializeField] float contentBottom = 588;
        [SerializeField] TMP_Text note, footnote;
        [Header("Düğme")]
        [SerializeField] Button action;
        [SerializeField] UiHoverTarget actionHover;
        [SerializeField] RectTransform actionFace;
        [SerializeField] Image actionShadow;
        [SerializeField] TMP_Text actionLabel;
        [Header("Süreler (S7 › hareket)")]
        [SerializeField, Min(0.01f)] float dropSeconds = 0.4f;
        [SerializeField, Min(0.01f)] float fileSeconds = 0.25f;
        [FormerlySerializedAs("gainStagger")]
        [SerializeField, Min(0.01f)] float blockStagger = 0.12f;

        enum Phase { Idle, Drop, File }
        Phase phase;
        float phaseAt, blocksAt = -1;
        Vector2 restPosition, peopleTitleRest;
        float restRotation;
        Vector3 fileFrom, fileTo;
        bool rested;
        Action filed;

        static SiginakTheme T => SiginakTheme.Active;
        // Ek 4 · E4 9c (S64): tokenla aynı (report.opDim α 0,81)
        static readonly Color OpDimFallback = new Color(0, 0, 0, 0.81f);
        static Color DimColor => T != null && T.TryGet("report.opDim", out var c) ? c : OpDimFallback;

        /// <summary>Raporun mavi damga mürekkebi: haritanın <c>stamp.sectorRetaken</c>'i yerine soluk lacivert <c>report.stampInk</c> (OP-S4); öbürleri aynı.</summary>
        public static string InkKey(string key) => key == "stamp.sectorRetaken" ? "report.stampInk" : key;

        public bool IsOpen => gameObject.activeSelf && phase != Phase.File;
        public bool Animating => phase != Phase.Idle;
        /// <summary>Rapor oturdu: iniş bitti ve blokların sırayla belirmesi tamamlandı (salt okunur; Ek 4 · E3 adım 0a, kare zincirinin beklemesi).</summary>
        public bool Settled => phase == Phase.Idle && blocksAt < 0;
        public float DropSeconds => dropSeconds;
        public event Action ActionClicked;
        /// <summary>Kâğıt ve karartma (testler).</summary>
        public RectTransform Sheet => sheet;
        public Image Dim => dim;
        /// <summary>KİŞİLER yuvası (testler).</summary>
        public int PeopleSlots => people.Length;

        void Awake()
        {
            Rest();
            action.onClick.AddListener(() => { if (phase == Phase.Idle) ActionClicked?.Invoke(); });
        }

        void Rest()
        {
            if (rested) return;
            rested = true;
            restPosition = sheet.anchoredPosition;
            restRotation = sheet.localEulerAngles.z > 180 ? sheet.localEulerAngles.z - 360 : sheet.localEulerAngles.z;
            peopleTitleRest = peopleTitle.rectTransform.anchoredPosition;
        }

        /// <summary>Raporu açar; <paramref name="drop"/> yukarıdan iner, bloklar sırayla belirir.</summary>
        public void Show(OperationReportData data, bool drop)
        {
            Rest();
            gameObject.SetActive(true);
            filed = null;
            Bind(data);
            if (drop && Application.isPlaying)
            {
                phase = Phase.Drop;
                phaseAt = Time.unscaledTime;
                blocksAt = phaseAt + dropSeconds;
                foreach (var b in blocks) if (b.group != null) b.group.alpha = 0;
                Pose(0);
            }
            else
            {
                phase = Phase.Idle;
                blocksAt = -1;
                foreach (var b in blocks) if (b.group != null) b.group.alpha = 1;
                Pose(1);
            }
        }

        /// <summary>Açıkken dil değişti: yerinde yeniden yazar.</summary>
        public void Bind(OperationReportData d)
        {
            Rest();
            head.text = d.Head;
            number.text = d.Number;
            title.text = d.Region ?? d.Target;
            subtitle.text = d.Subtitle ?? d.Duration;
            Stamp(d);

            for (int i = 0; i < blocks.Length; i++)
            {
                bool on = i < d.Blocks.Count;
                blocks[i].group.gameObject.SetActive(on);
                if (!on) continue;
                blocks[i].title.text = d.Blocks[i].Title;
                blocks[i].body.text = string.Join("\n", d.Blocks[i].Lines.Select(Line));
            }

            peopleTitle.gameObject.SetActive(d.People.Count > 0);
            peopleTitle.text = d.PeopleTitle ?? "";
            // OP-V1: üç satırlı blok gövdesi KİŞİLER'e çarpmasın; başlık ve satırlar birlikte aşağı akar (yalnız yerleşim)
            float flow = PeopleFlow();
            peopleTitle.rectTransform.anchoredPosition = peopleTitleRest - new Vector2(0, flow);
            float y = People(d, rowsTop + flow);
            y += 8;
            Place(note, d.Note, T.ColorOf(ToneColor(d.NoteTone)), ref y, contentBottom);
            Place(footnote, d.Footnote, T.ColorOf("report.footnote"), ref y, contentBottom);
            actionLabel.text = d.Action;
        }

        /// <summary>
        /// KİŞİLER'in aşağı akışı (px): en uzun blok gövdesinin son tabanı + <see cref="peopleGap"/> başlığın sahnedeki tabanını aşarsa farkı.
        /// Gövdenin son tabanı TMP'nin kurduğu satırlardan (son satırın tabanı; gövde açıkken). Kurulamazsa (kapalı hiyerarşi) tercih edilen
        /// yükseklikten (üst + yükseklik − fontun inişi). Kâğıt-yerel, aşağı pozitif; bloklar ve gövdeler sol üst çapalı.
        /// </summary>
        float PeopleFlow()
        {
            float deepest = float.MinValue;
            foreach (var b in blocks)
            {
                if (b.group == null || !b.group.gameObject.activeSelf || string.IsNullOrEmpty(b.body.text)) continue;
                var box = (RectTransform)b.group.transform;
                var body = b.body.rectTransform;
                float top = -(box.anchoredPosition.y + body.anchoredPosition.y);
                float last;
                if (b.body.gameObject.activeInHierarchy)
                {
                    b.body.ForceMeshUpdate(true, true);
                    var info = b.body.textInfo;
                    last = info.lineCount > 0 ? -info.lineInfo[info.lineCount - 1].baseline : Ascent(b.body);
                }
                else last = b.body.GetPreferredValues(b.body.text, body.rect.width, 0).y - Descent(b.body);
                deepest = Mathf.Max(deepest, top + last);
            }
            if (deepest == float.MinValue) return 0;
            float titleBaseline = -peopleTitleRest.y + Ascent(peopleTitle);
            return Mathf.Max(0, deepest + peopleGap - titleBaseline);
        }

        /// <summary>Fontun çıkışı ve inişi (px, pozitif): sol üst hizalı TMP'de ilk taban kutunun üstünden çıkış kadar aşağıda.</summary>
        static float Ascent(TMP_Text t) => t.font.faceInfo.ascentLine / t.font.faceInfo.pointSize * t.fontSize;
        static float Descent(TMP_Text t) => -t.font.faceInfo.descentLine / t.font.faceInfo.pointSize * t.fontSize;

        /// <summary>Tek damga: metne göre genişler (en çok <see cref="stampMaxWidth"/>), sağ kenardan <see cref="stampRightMargin"/>.</summary>
        void Stamp(OperationReportData d)
        {
            var ink = T.ColorOf(InkKey(string.IsNullOrEmpty(d.StampKey) ? (d.Success ? "stamp.sectorRetaken" : "stamp.lost") : d.StampKey));
            stampText.text = d.Stamp ?? d.Title;
            stampText.color = stampFrame.color = ink;
            var inset = stampText.rectTransform.offsetMin.x - stampText.rectTransform.offsetMax.x;
            float w = Mathf.Min(stampMaxWidth, Mathf.Ceil(stampText.GetPreferredValues(stampText.text).x) + inset + 12);
            stamp.sizeDelta = new Vector2(w, stamp.sizeDelta.y);
            stamp.anchoredPosition = new Vector2(-stampRightMargin - w / 2, stamp.anchoredPosition.y);
        }

        /// <summary>
        /// KİŞİLER satırları (<paramref name="top"/>: ilk satırın üstü, akışla); satırların altını döndürür. Satırların sağ yarısı
        /// (deneyim, unvan) düğmeye çarpacaksa yaralı satırlar <see cref="injuredRowMin"/>'e dek kısalır.
        /// </summary>
        float People(OperationReportData d, float top)
        {
            int count = Mathf.Min(d.People.Count, people.Length), hurtCount = 0;
            for (int i = 0; i < count; i++) if (!string.IsNullOrEmpty(d.People[i].Injury)) hurtCount++;
            float hurtH = injuredRowHeight;
            if (hurtCount > 0)
            {
                float room = rowsBottom - top - (count - hurtCount) * rowHeight;
                hurtH = Mathf.Clamp(room / hurtCount, injuredRowMin, injuredRowHeight);
            }
            float y = top;
            for (int i = 0; i < people.Length; i++)
            {
                var s = people[i];
                bool on = i < d.People.Count;
                s.root.gameObject.SetActive(on);
                if (!on) continue;
                var p = d.People[i];
                s.ring.color = T.ColorOf(p.RoleColorKey);
                s.letter.text = p.Role;
                s.letter.color = T.ColorOf("ui.inkButtonText");
                s.name.text = p.Name;
                s.outcome.text = p.Outcome ?? "";
                s.outcome.color = T.ColorOf(ToneColor(p.OutcomeTone));
                bool hurt = !string.IsNullOrEmpty(p.Injury);
                s.injury.gameObject.SetActive(hurt);
                s.injury.text = p.Injury ?? "";
                s.injury.color = T.ColorOf("stamp.injured");
                s.xp.text = p.Xp ?? "";
                s.titleStamp.gameObject.SetActive(!string.IsNullOrEmpty(p.Title) && !p.Lost);
                s.titleText.text = p.Title ?? "";
                s.titleText.color = s.titleFrame.color = T.ColorOf(InkKey("stamp.sectorRetaken"));
                s.lostStamp.gameObject.SetActive(p.Lost);
                s.lostText.text = d.LostLabel ?? "";
                s.lostText.color = s.lostFrame.color = T.ColorOf("stamp.lost");
                float h = hurt ? hurtH : rowHeight;
                s.root.anchoredPosition = new Vector2(s.root.anchoredPosition.x, -y);
                s.root.sizeDelta = new Vector2(s.root.sizeDelta.x, h);
                if (s.divider != null) s.divider.gameObject.SetActive(i < d.People.Count - 1);
                y += h;
            }
            return y;
        }

        /// <summary>Blok satırı: düz mürekkep olduğu gibi, öbür tonlar renk imiyle (biçim imi; çeviri metni değil).</summary>
        static string Line(OperationLine l) => l.Tone == OperationTone.Plain ? l.Text
            : "<color=#" + ColorUtility.ToHtmlStringRGB(T.ColorOf(ToneColor(l.Tone))) + ">" + l.Text + "</color>";

        /// <summary>Not ve dipnot alt alta (boşsa gizli); <paramref name="limit"/>'i aşacaksa yükseklik kısalır (üç nokta).</summary>
        static void Place(TMP_Text t, string text, Color ink, ref float y, float limit)
        {
            bool on = !string.IsNullOrEmpty(text);
            t.gameObject.SetActive(on);
            if (!on) return;
            t.text = text;
            t.color = ink;
            var r = t.rectTransform;
            // En az bir satır: fontun gerçek satır boyu (1,3 em tahmini LF 18'de 24 px verip alt çizgiyi 2 px aşıyordu)
            float line = Mathf.Ceil(t.GetPreferredValues("Ag", 10000f, 0).y);
            float h = Mathf.Ceil(t.GetPreferredValues(text, r.sizeDelta.x, 0).y);
            h = Mathf.Min(h, Mathf.Max(line, limit - y));
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y);
            r.sizeDelta = new Vector2(r.sizeDelta.x, h);
            y += h + 2;
        }

        /// <summary>Renk kuralı: düz mürekkep, artı yeşil, değişmedi gri, geri alındı mavi, işgal/eşik/düşen kırmızı.</summary>
        public static string ToneColor(OperationTone tone) => tone switch
        {
            OperationTone.Good => "report.positive",
            OperationTone.Neutral => "report.neutral",
            OperationTone.Retaken => "status.info",
            OperationTone.Alert => "report.counterAttackLine",
            _ => "ink",
        };

        /// <summary>EVRAK tepsisine kayar (dünya noktası ekrana izdüşer), sonra kapanır.</summary>
        public void File(Vector3 world, Camera view, Action done = null)
        {
            if (!gameObject.activeSelf) { done?.Invoke(); return; }
            filed = done;
            if (!Application.isPlaying || view == null) { Close(); return; }
            Pose(1);
            fileFrom = sheet.position;
            var screen = view.WorldToScreenPoint(world);
            fileTo = screen.z > 0 ? new Vector3(screen.x, screen.y, 0) : fileFrom + Vector3.right * 1200;
            phase = Phase.File;
            phaseAt = Time.unscaledTime;
        }

        /// <summary>Animasyonsuz kapanır (yeni oyun, kayıttan devam).</summary>
        public void Hide()
        {
            filed = null;
            phase = Phase.Idle;
            gameObject.SetActive(false);
        }

        void Close()
        {
            phase = Phase.Idle;
            Pose(1);
            gameObject.SetActive(false);
            var done = filed;
            filed = null;
            done?.Invoke();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (phase == Phase.Drop)
            {
                float p = (now - phaseAt) / dropSeconds;
                Pose(Mathf.Clamp01(p));
                if (p >= 1) phase = Phase.Idle;
            }
            else if (phase == Phase.File)
            {
                float p = Mathf.Clamp01((now - phaseAt) / fileSeconds), e = p * p;
                sheet.position = Vector3.Lerp(fileFrom, fileTo, e);
                sheet.localScale = Vector3.one * Mathf.Lerp(1, 0.18f, e);
                sheet.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(restRotation, restRotation + 8, e));
                group.alpha = 1 - Mathf.Clamp01((p - 0.6f) / 0.4f);
                SetDim(group.alpha);
                if (p >= 1) Close();
                return;
            }
            if (blocksAt >= 0)
            {
                for (int i = 0; i < blocks.Length; i++)
                    if (blocks[i].group != null) blocks[i].group.alpha = Mathf.Clamp01((now - blocksAt - i * blockStagger) / blockStagger);
                if (now - blocksAt >= blocks.Length * blockStagger) blocksAt = -1;
            }
            ActionButton();
        }

        /// <summary>
        /// MASAYA DÖN: üzerinde 2 px kalkar, basılı 2 px iner; gölge payı tokendan (<c>space.inkButtonDrop</c>: duruşta 5, üzerinde 7,
        /// basılı 1; Ek 4 · E3 adım 5, görev fişinin düğmesiyle aynı; eski kod sabiti 3/5/1).
        /// </summary>
        void ActionButton()
        {
            bool pressed = actionHover.Pressed, over = actionHover.Over && !pressed;
            float lift = pressed ? -2 : over ? 2 : 0;
            float drop = pressed ? T.NumberOf("space.inkButtonDrop[2]", 1) : over ? T.NumberOf("space.inkButtonDrop[1]", 7) : T.NumberOf("space.inkButtonDrop[0]", 5);
            actionFace.anchoredPosition = new Vector2(0, lift);
            actionShadow.rectTransform.anchoredPosition = new Vector2(0, lift - drop);
        }

        /// <summary>İniş: yukarıdan 60 px, hafif dönük ve büyük gelir, yerine oturur; 0 → 1. Karartma kâğıtla birlikte belirir.</summary>
        void Pose(float p)
        {
            float e = 1 - (1 - p) * (1 - p);
            sheet.anchoredPosition = restPosition + new Vector2(0, 60) * (1 - e);
            sheet.localRotation = Quaternion.Euler(0, 0, restRotation + 1.5f * (1 - e));
            sheet.localScale = Vector3.one * Mathf.Lerp(1.02f, 1, e);
            group.alpha = Mathf.Clamp01(p * 3);
            SetDim(group.alpha);
        }

        /// <summary>Karartmanın saydamlığı: <c>report.opDim</c> × <paramref name="k"/>.</summary>
        void SetDim(float k)
        {
            if (dim == null) return;
            var c = DimColor;
            c.a *= k;
            dim.color = c;
        }
    }
}
