using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kişi fişinin yüzü (Ek 5 · Ek5-F3, PROMPT_rev6_ek5.md §2.4): ad, CAN / HAR / GÜÇ etiket ve değerleri, saha ceplerinde rol diski (T / E / A).
    /// Kâğıt, fotoğraf payı ve çizgi dokudadır (<c>Rev6Ek5PersonSlip</c>); yazılar ışıklı 3B TMP, mürekkebi <see cref="BoardInk"/> fişin
    /// panodaki yerine göre hesaplar. Ölçüler ve renkler <see cref="PersonCardLayout"/>'ta. Meslek, ustalık ve görev satırı fişte yoktur,
    /// üstüne gelme satırındadır (<see cref="PersonCardData.HoverLine"/>, <see cref="PersonCardData.HoverSkills"/>; Ek5-S2, S52). Durumlar
    /// <see cref="CardStateOverlay"/>'de.
    /// </summary>
    public sealed class PersonCardFace : CardFace
    {
        public const int Stats = PersonCardLayout.Stats;

        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text[] statLabels = new TMP_Text[Stats], statValues = new TMP_Text[Stats];
        [Tooltip("Rol diski (yalnız hedefte olan ceplerde: TEKNİSYEN, EMP UZMANI, ANALİST) ve harfi.")]
        [SerializeField] GameObject roleDisc;
        [SerializeField] TMP_Text roleLetter;
        [SerializeField] CardStateOverlay overlay;

        // ---- önbellek
        bool bound, cachedEnglish, cellsEnglish, cellsPlaced, cachedHurt;
        string cachedName, cachedRole;
        PersonStates cachedStates;
        string[] cachedLabels, cachedValues;
        string wBed, wRestricted, wIsolated, wLost, wNew;

        public override BoardCardKind Kind => BoardCardKind.Person;
        public override TMP_Text NameText => nameText;
        public CardStateOverlay Overlay => overlay;
        public IReadOnlyList<TMP_Text> StatLabels => statLabels;
        public IReadOnlyList<TMP_Text> StatValues => statValues;
        public GameObject RoleDisc => roleDisc;
        public TMP_Text RoleLetter => roleLetter;

        public override IEnumerable<TMP_Text> ValueTexts
        {
            get
            {
                foreach (var t in statLabels) if (t != null) yield return t;
                foreach (var t in statValues) if (t != null) yield return t;
                if (roleLetter != null) yield return roleLetter;
            }
        }

        public override IEnumerable<(TMP_Text text, string reason)> SmallTexts
        {
            get
            {
                if (overlay == null) yield break;
                if (overlay.StampWord != null) yield return (overlay.StampWord, "YATIYOR damgası: üstüne gelme satırı 'Yatıyor · n v.' taşır");
                if (overlay.RestrictedWord != null) yield return (overlay.RestrictedWord, "KISITLI / TECRİT damgası: üstüne gelme satırı 'Kısıtlı / Tecritte · n v.' taşır");
                if (overlay.LostWord != null) yield return (overlay.LostWord, "KAYIP şeridi: yas köşesi ve üstüne gelme satırı taşır");
                if (overlay.NewWord != null) yield return (overlay.NewWord, "YENİ şeridi: kişi dosyası KABUL V.n taşır");
            }
        }

        public override IEnumerable<(TMP_Text text, float maxWidthMm)> SingleLineFields
        {
            get
            {
                if (nameText != null) yield return (nameText, PersonCardLayout.NameMaxPx(roleDisc != null && roleDisc.activeSelf) / BoardLayout.PxPerMm);
                for (int i = 0; i < Stats; i++)
                {
                    float w = PersonCardLayout.StatWidthPx(i, cellsEnglish) / BoardLayout.PxPerMm;
                    if (statLabels[i] != null) yield return (statLabels[i], w);
                    if (statValues[i] != null) yield return (statValues[i], w);
                }
                if (overlay != null && overlay.NewWord != null && overlay.NewWord.gameObject.activeInHierarchy)
                    yield return (overlay.NewWord, PersonCardLayout.IsNewPx.width / BoardLayout.PxPerMm);
            }
        }

        public override void Invalidate()
        {
            bound = false;
            cellsPlaced = false;
            if (overlay != null) overlay.Invalidate();
        }

        /// <summary>Rol diskinin harfi: saha cebindeki kişinin konusunun harfi (T E A, anlık görüntünün dilinde); başka yerde null.</summary>
        static string RoleOf(PersonCardData d)
        {
            if (!BoardLayout.IsFieldJob(d.JobId) || d.MasteryLetters == null) return null;
            int i = BoardLayout.SlotIndexOfJob(d.JobId);   // saha cepleri ustalık konularıyla aynı sırada
            return i < d.MasteryLetters.Length ? d.MasteryLetters[i] : null;
        }

        /// <summary>Kişinin kartını bağlar; değerler önceki bağlamayla aynıysa hiçbir şey yazmaz. Değiştiyse true.</summary>
        public bool Bind(PersonCardData d, BoardWords words, bool english)
        {
            if (d == null) return false;
            words ??= BoardCardView.DefaultWords;
            var states = CardStateOverlay.StatesOf(d);
            string role = RoleOf(d);
            if (bound && Matches(d, role, words, english, states)) return false;
            Store(d, role, words, english, states);
            CountBind();

            bool disc = !string.IsNullOrEmpty(role);
            if (roleDisc != null && roleDisc.activeSelf != disc) roleDisc.SetActive(disc);
            SetText(roleLetter, role);
            SetColor(roleLetter, PersonCardLayout.RoleInk);
            ApplyName(d.Name, PersonCardLayout.NameMaxPx(disc));
            SetColor(nameText, PersonCardLayout.Ink);

            if (!cellsPlaced || cellsEnglish != english) PlaceCells(english);
            for (int i = 0; i < Stats; i++)
            {
                SetText(statLabels[i], d.StatLabels != null && i < d.StatLabels.Length ? d.StatLabels[i] : "");
                SetColor(statLabels[i], PersonCardLayout.MuteInk);
                SetText(statValues[i], d.StatValues != null && i < d.StatValues.Length ? d.StatValues[i] : "");
                SetColor(statValues[i], i == 0 && d.Hurt ? PersonCardLayout.HurtInk : PersonCardLayout.Ink);
            }

            if (overlay != null) overlay.Apply(states, words);
            bound = true;
            return true;
        }

        bool Matches(PersonCardData d, string role, BoardWords w, bool english, PersonStates states) =>
            cachedEnglish == english && cachedName == d.Name && cachedRole == role && cachedHurt == d.Hurt && cachedStates == states
            && Same(cachedLabels, d.StatLabels) && Same(cachedValues, d.StatValues)
            && wBed == w.Bedridden && wRestricted == w.Restricted && wIsolated == w.Isolated && wLost == w.Lost && wNew == w.New;

        void Store(PersonCardData d, string role, BoardWords w, bool english, PersonStates states)
        {
            cachedEnglish = english; cachedName = d.Name; cachedRole = role; cachedHurt = d.Hurt; cachedStates = states;
            Copy(ref cachedLabels, d.StatLabels); Copy(ref cachedValues, d.StatValues);
            wBed = w.Bedridden; wRestricted = w.Restricted; wIsolated = w.Isolated; wLost = w.Lost; wNew = w.New;
        }

        /// <summary>
        /// Ad: tasarım puntosunda sığarsa olduğu gibi; sığmazsa <see cref="PersonCardLayout.NameMinEmPx"/>'e dek küçülür; yine sığmazsa kısalır ve
        /// "…" alır ("Suna 12" gibi numaralı adın eki kalır). Tam ad üstüne gelme başlığında.
        /// </summary>
        void ApplyName(string name, float maxPx)
        {
            if (nameText == null) return;
            name ??= "";
            float max = maxPx * PersonCardLayout.Metre, full = PersonCardLayout.FontSize(PersonCardLayout.NameEm), min = PersonCardLayout.FontSize(PersonCardLayout.NameMinEmPx);
            SetSize(full);
            float w = WriteAndMeasure(nameText, name);
            if (w <= max) return;
            SetSize(Mathf.Max(min, full * max / w));
            int suffix = SuffixStart(name), keep = suffix > 0 ? suffix : name.Length;
            string tail = suffix > 0 ? name.Substring(suffix) : "";
            for (w *= nameText.fontSize / full; w > max * 1.001f && keep > 1;)
                w = WriteAndMeasure(nameText, string.Concat(name.Substring(0, --keep), "…", tail));
        }

        void SetSize(float size)
        {
            if (!Mathf.Approximately(nameText.fontSize, size)) nameText.fontSize = size;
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
            float em = PersonCardLayout.StatLabelEm, spacing = PersonCardLayout.StatLabelSpacing(english) / em * 100f;
            for (int i = 0; i < Stats; i++)
            {
                PlaceX(statLabels[i], PersonCardLayout.Local(new Vector2(PersonCardLayout.StatX(i, english), 0), 0).x);
                PlaceX(statValues[i], PersonCardLayout.Local(new Vector2(PersonCardLayout.StatValueX(i, english), 0), 0).x);
                if (statLabels[i] != null && !Mathf.Approximately(statLabels[i].characterSpacing, spacing)) statLabels[i].characterSpacing = spacing;
            }
        }

        static void PlaceX(TMP_Text t, float x)
        {
            if (t == null) return;
            var p = t.rectTransform.anchoredPosition3D;
            if (Mathf.Approximately(p.x, x)) return;
            p.x = x;
            t.rectTransform.anchoredPosition3D = p;
        }
    }
}
