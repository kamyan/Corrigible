using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kişi kartının yüzü, 84 × 128 mm (Rev6 3.23, <c>kareler/bilesen/C-kisi.png</c>; ölçüler ve renkler <see cref="PersonCardLayout"/>'ta,
    /// prefab'a tek seferlik kurulum yazar). Yüz mm'si sol üstten, y aşağı; yazıların konumu taban çizgisidir:
    /// <list type="bullet">
    /// <item>Ad: Libre Franklin 700, 14 mm, (4,6; 14,6), en çok 61,5 mm (mıknatısın solu). Sığmayan numaralı adın eki 9,4 mm
    /// yazılır; yine sığmazsa kart mıknatısı gizler ve ad 74,8 mm'ye kadar uzar (<see cref="NameUsesMagnetSpace"/>).</item>
    /// <item>Meslek: LF 600, 9,5 mm, (4,8; 26,2), en çok 76 mm. Portre fotoğraf kâğıdı (4; 38) 34 × 44, resim içte 31,2 × 41,2;
    /// ışık alan dörtgen (kartta, tuvalde değil), ağı kütüphane kırpmasının orta dilimini gösterir.</item>
    /// <item>Ustalık: 5 satır (T E A Ü M · EN T E A P K), harf CP 700 9,5 mm x 44, satır merkezleri 43 … 83 (adım 10); kademe kadar dolu
    /// kare pip (6,2 mm; x 58,2 / 66,6 / 75,0), kalanı boş kare. Kademe 0'da harf soluk.</item>
    /// <item>Değerler: etiket taban 97, değer taban 110 (CP 700 9,5 / 11,5 mm); TR hücreler CAN 3–33 · HAR 33–60 · GÜÇ 60–81, EN hücreler
    /// HP 3–24 · MOVE 24–50 · POWER 50–81 (harf aralığı sıkılmaz). Yaralıyken CAN değeri amber.</item>
    /// <item>Şerit: (3; 114) 78 × 11 bant, rengi tonundan (görev koyu, yaralı amber, yatış kahve, gözetim mavi; kırmızı yok, S22); yazı krem
    /// LF 600 9,4 mm, merkez (42; 123), en çok 75 mm; uzun şerit banda sığana kadar küçülür (en az <see cref="stripMinScale"/>).</item>
    /// </list>
    /// Durum katmanları (YATIŞ bandı, KISITLI/TECRİT damgası, YENİ etiketi, KAYIP köşesi, seçim) <see cref="CardStateOverlay"/>'dedir.
    /// </summary>
    public sealed class PersonCardFace : CardFace
    {
        public const int Rows = PersonCardLayout.Rows, PipsPerRow = PersonCardLayout.PipsPerRow, Stats = 3;

        [SerializeField] TMP_Text nameText, jobText, stripText;
        [SerializeField] TMP_Text[] letters = new TMP_Text[Rows];
        [Tooltip("Satır sırasıyla: satır · 3 + j.")]
        [SerializeField] Image[] pips = new Image[Rows * PipsPerRow];
        [SerializeField] TMP_Text[] statLabels = new TMP_Text[Stats], statValues = new TMP_Text[Stats];
        [SerializeField] RectTransform[] dividers = new RectTransform[Stats - 1];
        [SerializeField] CardStateOverlay overlay;

        [Header("Görev şeridi bandı (Rev6 3.23)")]
        [SerializeField] Image stripBand;
        [Tooltip("Şeridin tasarım puntosu (mm) ve banda sığdırmada inilebilecek en küçük oran.")]
        [SerializeField] float stripEmMm = 9.4f, stripMinScale = 0.62f;

        [Header("Pipler (resim beyazsa renk boyar, renkliyse beyaz)")]
        [SerializeField] Sprite pipFill;
        [SerializeField] Sprite pipRing;
        [SerializeField] Color pipFillTint = Color.white, pipRingTint = Color.white;

        [Header("Renkler (kurucu prefab'a yazar)")]
        [SerializeField] Color ink;
        [SerializeField] Color mute, dim;

        [Header("Ad (mm)")]
        [SerializeField] float nameMaxMm = 61.5f;
        [SerializeField] float nameMaxNoMagnetMm = 74.8f, suffixEmMm = 9.4f;

        [Header("Alan genişlikleri ve değer hücreleri (mm)")]
        [SerializeField] float jobMaxMm = 76f;
        [SerializeField] float stripMaxMm = 75f;
        [SerializeField] float[] statCentresTr = { 18f, 46.5f, 70.5f }, statWidthsTr = { 30f, 27f, 21f }, dividersTr = { 33f, 60f };
        [SerializeField] float[] statCentresEn = { 13.5f, 37f, 65.5f }, statWidthsEn = { 21f, 26f, 31f }, dividersEn = { 24f, 50f };
        [Tooltip("EN değer etiketlerinin harf aralığı (TMP birimi, em/100). 84 mm kartta hücreler MOVE (22,8 mm) ve POWER (28,5 mm) için " +
                 "yeterince geniş: sıkılmaz (0).")]
        [SerializeField] float statLabelSpacingEn = 0f;

        // ---- önbellek
        bool bound, cachedEnglish, cellsEnglish, cellsPlaced, cachedHurt;
        string cachedName, cachedJob, cachedStrip;
        StripTone cachedTone;
        PersonStates cachedStates;
        string[] cachedLetters, cachedLabels, cachedValues;
        int[] cachedTiers;
        string wBed, wRestricted, wIsolated, wLost, wNew;
        string suffixOpen;
        bool nameUsesMagnetSpace;

        public override BoardCardKind Kind => BoardCardKind.Person;
        public override TMP_Text NameText => nameText;
        public CardStateOverlay Overlay => overlay;
        public TMP_Text JobText => jobText;
        public TMP_Text StripText => stripText;
        /// <summary>Görev şeridinin renkli bandı (Rev6 3.23).</summary>
        public Image StripBand => stripBand;
        public IReadOnlyList<TMP_Text> Letters => letters;
        public IReadOnlyList<Image> Pips => pips;
        public IReadOnlyList<TMP_Text> StatLabels => statLabels;
        public IReadOnlyList<TMP_Text> StatValues => statValues;
        public IReadOnlyList<RectTransform> Dividers => dividers;
        /// <summary>Şeridin tasarım puntosu ve en küçük oranı (testler ve tarama).</summary>
        public float StripEmMm => stripEmMm;
        public float StripMinScale => stripMinScale;

        /// <summary>Ad 61,5 mm'ye sığmadı: kart mıknatısı gizlenmeli (D2; süs, durum taşımaz).</summary>
        public bool NameUsesMagnetSpace => nameUsesMagnetSpace;

        /// <summary>Şerit banda sığmadığı için tasarım puntosunun altına indi.</summary>
        public bool StripShrunk => stripText != null && stripText.fontSize < stripEmMm - 0.01f;

        public override IEnumerable<TMP_Text> ValueTexts
        {
            get
            {
                if (jobText != null) yield return jobText;
                foreach (var t in letters) if (t != null) yield return t;
                foreach (var t in statLabels) if (t != null) yield return t;
                foreach (var t in statValues) if (t != null) yield return t;
                if (stripText != null && !StripShrunk) yield return stripText;
            }
        }

        public override IEnumerable<(TMP_Text text, string reason)> SmallTexts
        {
            get
            {
                if (stripText != null && StripShrunk)
                    yield return (stripText, "banda sığmayan uzun şerit küçülür (Rev6 3.23; tasarım puntosu 9,4 mm): aynı bilgi kartın üzerine gelme satırında ≥ 14 px");
                if (overlay == null) yield break;
                if (overlay.StampWord != null) yield return (overlay.StampWord, "YATIŞ bandının sözcüğü: şerit 'Yatıyor · n v.' taşır");
                if (overlay.RestrictedWord != null) yield return (overlay.RestrictedWord, "KISITLI / TECRİT damgası: şerit 'Kısıtlı / Tecritte · n v.' taşır");
                if (overlay.LostWord != null) yield return (overlay.LostWord, "KAYIP köşe sözcüğü: yas köşesi ve şerit taşır");
                if (overlay.NewWord != null) yield return (overlay.NewWord, "YENİ etiketi: kişi dosyası KABUL V.n taşır");
            }
        }

        public override IEnumerable<(TMP_Text text, float maxWidthMm)> SingleLineFields
        {
            get
            {
                if (nameText != null) yield return (nameText, nameUsesMagnetSpace ? nameMaxNoMagnetMm : nameMaxMm);
                if (jobText != null) yield return (jobText, jobMaxMm);
                if (stripText != null) yield return (stripText, stripMaxMm);
                var widths = cellsEnglish ? statWidthsEn : statWidthsTr;
                for (int i = 0; i < Stats; i++)
                {
                    if (statLabels[i] != null) yield return (statLabels[i], widths[i]);
                    if (statValues[i] != null) yield return (statValues[i], widths[i]);
                }
                if (overlay != null && overlay.NewWord != null && overlay.NewWord.gameObject.activeInHierarchy)
                    yield return (overlay.NewWord, PersonCardLayout.NewTagSizeMm.x - 2f);
            }
        }

        public override void Invalidate()
        {
            bound = false;
            cellsPlaced = false;
            if (overlay != null) overlay.Invalidate();
        }

        /// <summary>Kişinin kartını bağlar; değerler önceki bağlamayla aynıysa hiçbir şey yazmaz. Değiştiyse true.</summary>
        public bool Bind(PersonCardData d, BoardWords words, bool english)
        {
            if (d == null) return false;
            words ??= BoardCardView.DefaultWords;
            var states = CardStateOverlay.StatesOf(d);
            if (bound && Matches(d, words, english, states)) return false;
            Store(d, words, english, states);
            CountBind();

            ApplyName(d.Name);
            SetText(jobText, d.Job);

            // Ustalık: yüz ilk Rows (5) öğeyi okur; verinin dizisi daha uzun olabilir (Rev3CaptureSet'in kopyası 7)
            for (int i = 0; i < Rows; i++)
            {
                int tier = Mathf.Clamp(d.MasteryTiers != null && i < d.MasteryTiers.Length ? d.MasteryTiers[i] : 0, 0, PipsPerRow);
                var letter = i < letters.Length ? letters[i] : null;
                SetText(letter, d.MasteryLetters != null && i < d.MasteryLetters.Length ? d.MasteryLetters[i] : "");
                SetColor(letter, tier >= 1 ? ink : dim);
                for (int j = 0; j < PipsPerRow; j++)
                {
                    int k = i * PipsPerRow + j;
                    if (k >= pips.Length) break;
                    bool filled = j < tier;
                    SetSprite(pips[k], filled ? pipFill : pipRing, filled ? pipFillTint : pipRingTint);
                }
            }

            if (!cellsPlaced || cellsEnglish != english) PlaceCells(english);
            for (int i = 0; i < Stats; i++)
            {
                if (i < statLabels.Length)
                {
                    SetText(statLabels[i], d.StatLabels != null && i < d.StatLabels.Length ? d.StatLabels[i] : "");
                    SetColor(statLabels[i], mute);
                }
                if (i < statValues.Length)
                {
                    SetText(statValues[i], d.StatValues != null && i < d.StatValues.Length ? d.StatValues[i] : "");
                    SetColor(statValues[i], i == 0 && d.Hurt ? PersonCardLayout.HurtInk : ink);
                }
            }

            FitStrip(d.Strip);
            SetColor(stripText, StripTextColor(d.StripTone));
            SetColor(stripBand, StripBandColor(d.StripTone));
            SetActive(stripBand, !string.IsNullOrEmpty(d.Strip));

            if (overlay != null) overlay.Apply(states, words);
            bound = true;
            return true;
        }

        /// <summary>Şerit bandının rengi (token <c>cards.person.stripColors</c>).</summary>
        public Color StripBandColor(StripTone tone) => PersonCardLayout.Band(tone);

        /// <summary>Şerit yazısının rengi: her tonda krem (C-kisi).</summary>
        public Color StripTextColor(StripTone tone) => PersonCardLayout.StripInk;

        /// <summary>
        /// Şerit tek satırda bandın içine sığar: tasarım puntosunda sığmazsa <see cref="stripMinScale"/>'e kadar küçülür (otomatik punto
        /// değil; bkz. <c>CardStateOverlay.Fit</c>). Bugün sığmayanlar: "Dinleme · PAFTA n" (~87 mm), "Listening · SHEET n" (~92),
        /// "Tecritte · karar bekliyor" (~103), "Sonraki vardiya görev yok" (~114), "Isolated · awaiting decision" (~119).
        /// </summary>
        void FitStrip(string value)
        {
            if (stripText == null) return;
            if (!Mathf.Approximately(stripText.fontSize, stripEmMm)) stripText.fontSize = stripEmMm;
            SetText(stripText, value);
            float w = PreferredWidth(stripText, value);
            // GetPreferredValues 0,01 birime yukarı yuvarlar: hedef 0,02 mm içeride (taşma testi en çok + 0,01 kabul eder)
            if (w > stripMaxMm + 0.01f) stripText.fontSize = Mathf.Max(stripEmMm * stripMinScale, stripEmMm * (stripMaxMm - 0.02f) / w);
        }

        bool Matches(PersonCardData d, BoardWords w, bool english, PersonStates states) =>
            cachedEnglish == english && cachedName == d.Name && cachedJob == d.Job && cachedStrip == d.Strip && cachedTone == d.StripTone
            && cachedHurt == d.Hurt && cachedStates == states
            && Same(cachedLetters, d.MasteryLetters) && Same(cachedTiers, d.MasteryTiers)
            && Same(cachedLabels, d.StatLabels) && Same(cachedValues, d.StatValues)
            && wBed == w.Bedridden && wRestricted == w.Restricted && wIsolated == w.Isolated && wLost == w.Lost && wNew == w.New;

        void Store(PersonCardData d, BoardWords w, bool english, PersonStates states)
        {
            cachedEnglish = english; cachedName = d.Name; cachedJob = d.Job; cachedStrip = d.Strip; cachedTone = d.StripTone;
            cachedHurt = d.Hurt; cachedStates = states;
            Copy(ref cachedLetters, d.MasteryLetters); Copy(ref cachedTiers, d.MasteryTiers);
            Copy(ref cachedLabels, d.StatLabels); Copy(ref cachedValues, d.StatValues);
            wBed = w.Bedridden; wRestricted = w.Restricted; wIsolated = w.Isolated; wLost = w.Lost; wNew = w.New;
        }

        /// <summary>
        /// Ad: sığarsa olduğu gibi; sığmayan numaralı adın eki ("Suna 12" → " 12") 9,4 mm; yine sığmazsa mıknatıs alanı kullanılır.
        /// Ad çevrilmez (kişi adı); ek boyutu zengin metin etiketiyle yazılır.
        /// </summary>
        void ApplyName(string name)
        {
            name ??= "";
            nameUsesMagnetSpace = false;
            string shown = name;
            if (nameText != null && PreferredWidth(nameText, name) > nameMaxMm + 0.01f)
            {
                int cut = SuffixStart(name);
                if (cut > 0)
                {
                    suffixOpen ??= string.Concat("<size=", suffixEmMm.ToString("0.###", CultureInfo.InvariantCulture), ">");
                    shown = string.Concat(name.Substring(0, cut), suffixOpen, name.Substring(cut), "</size>");
                }
                if (PreferredWidth(nameText, shown) > nameMaxMm + 0.01f) nameUsesMagnetSpace = true;
            }
            SetText(nameText, shown);
        }

        /// <summary>Adın sondaki sayı ekinin (boşlukla) başladığı yer: "Suna 12" → 4; eki yoksa −1.</summary>
        public static int SuffixStart(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            int i = name.Length;
            while (i > 0 && char.IsDigit(name[i - 1])) i--;
            if (i == name.Length || i < 2 || name[i - 1] != ' ') return -1;
            return i - 1;
        }

        void PlaceCells(bool english)
        {
            cellsEnglish = english;
            cellsPlaced = true;
            var centres = english ? statCentresEn : statCentresTr;
            var widths = english ? statWidthsEn : statWidthsTr;
            var divs = english ? dividersEn : dividersTr;
            for (int i = 0; i < Stats; i++)
            {
                if (i < statLabels.Length)
                {
                    PlaceCell(statLabels[i], centres[i], widths[i]);
                    float spacing = english ? statLabelSpacingEn : 0f;
                    if (statLabels[i] != null && !Mathf.Approximately(statLabels[i].characterSpacing, spacing)) statLabels[i].characterSpacing = spacing;
                }
                if (i < statValues.Length) PlaceCell(statValues[i], centres[i], widths[i]);
            }
            for (int i = 0; i < dividers.Length && i < divs.Length; i++)
            {
                var rt = dividers[i];
                if (rt == null) continue;
                var p = new Vector2(divs[i], rt.anchoredPosition.y);
                if (rt.anchoredPosition != p) rt.anchoredPosition = p;
            }
        }

        static void PlaceCell(TMP_Text t, float centre, float width)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            var p = new Vector2(centre, rt.anchoredPosition.y);
            if (rt.anchoredPosition != p) rt.anchoredPosition = p;
            var s = new Vector2(width, rt.sizeDelta.y);
            if (rt.sizeDelta != s) rt.sizeDelta = s;
        }
    }
}
