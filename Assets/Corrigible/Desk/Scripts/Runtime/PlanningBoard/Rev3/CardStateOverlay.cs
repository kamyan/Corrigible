using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>Kişi kartının durumları (R16 · <c>c_states</c>; Rev6 3.23); birkaçı aynı anda olabilir.</summary>
    [Flags]
    public enum PersonStates
    {
        None = 0,
        /// <summary>Yaralı: Rev6 3.23'te kartta katmanı yok (amber şerit ve amber CAN değeri taşır); bayrak veri için kalır.</summary>
        Injured = 1,
        Bedridden = 2,
        Restricted = 4,
        /// <summary>Eski dosya incelemesinin İNCELE bayrağı (aşama 7'de söküldü): çizilmez; sayı yer paylaşımı için korunur.</summary>
        Review = 8,
        Lost = 16,
        Selected = 32,
        /// <summary>Tecritte (KOS aşama 4): KISITLI damgası yerine çift çizgili TECRİT damgası (bayrak her zaman <see cref="Restricted"/> ile birlikte).</summary>
        Isolated = 64,
        /// <summary>YENİ: kabul edildiği vardiya (Rev6 3.23); kayıp kartta çizilmez.</summary>
        New = 128,
    }

    /// <summary>
    /// Kişi kartının durum katmanları (Rev6 3.23, <c>kareler/bilesen/C-kisi.png</c>; ölçü ve renkler <see cref="PersonCardLayout"/>'ta). Hiçbiri
    /// durumu yalnız renkle taşımaz; her birinin şekli ve sözcüğü vardır, şerit de yazar. Kırmızı yok (S22: kırmızı yalnız YZ; KAYIP siyah):
    /// <list type="bullet">
    /// <item>YATIŞ: portrenin sol altından sağ üstüne çapraz krem bant ((28,5; 58,5) merkezli 62 × 13, +26°), amber çift çerçeve ve
    /// amber YATIYOR sözcüğü; bant kart kenarını aşmaz.</item>
    /// <item>KISITLI: portre ile ustalık sütununun üstünde ((41,6; 61) merkezli 60 × 15, +6°) gri kesik çerçeveli damga; TECRİT: aynı yerde
    /// çift çizgili mürekkep damga.</item>
    /// <item>YENİ: portrenin alt kenarında mavi etiket ((3,4; 70,4) 34,6 × 11,2), krem sözcük; kayıp kartta yok.</item>
    /// <item>KAYIP: siyah yas köşesi (sağ üst, 28,4 mm), köşegen sözcük ve portre kararır (<c>_BaseColor</c> 0,601 / 0,588 / 0,566,
    /// MaterialPropertyBlock).</item>
    /// <item>Seçili: 1,2 mm sarı çerçeve, 0,6 mm içeride.</item>
    /// </list>
    /// Yaralının katmanı yok: amber şerit "kapanışta +n can" ve amber CAN değeri taşır (eski YARALI bandı kalktı; modelin 3B <c>Tape</c>
    /// parçası hep gizli). Eski İNCELE bayrağı (modelin 3B <c>Flag</c> parçası) aşama 7'de söküldü; parçayı <see cref="BoardCardView"/> gizler.
    /// </summary>
    public sealed class CardStateOverlay : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        [Header("YATIŞ çapraz bandı (Rev6 3.23 · C-kisi)")]
        [Tooltip("Dönen kök (+26°, 62 × 13 mm).")]
        [SerializeField] RectTransform stamp;
        [SerializeField] Image stampFill;
        [Tooltip("Çift çizgili çerçeve (stamp_frame, 9 dilim).")]
        [SerializeField] Image stampFrame;
        [SerializeField] TMP_Text stampWord;
        [SerializeField] float stampWordEmMm = 10f, stampWordMaxMm = 58f;
        [Header("KISITLI (gri kesik) / TECRİT (çift çizgi) damgası")]
        [SerializeField] RectTransform restrictStamp;
        [Tooltip("stamp_frame_dashed, döşemeli.")]
        [SerializeField] Image restrictDashed;
        [Tooltip("stamp_frame, 9 dilim.")]
        [SerializeField] Image restrictDouble;
        [SerializeField] TMP_Text restrictWord;
        [SerializeField] float restrictWordEmMm = 10f, restrictWordMaxMm = 52f;
        [Header("YENİ etiketi")]
        [SerializeField] Image newTag;
        [SerializeField] TMP_Text newWord;
        [SerializeField] float newWordEmMm = 8.6f, newWordMaxMm = 32.6f;
        [Header("KAYIP köşesi")]
        [SerializeField] Image lostCorner;
        [SerializeField] TMP_Text lostWord;
        [SerializeField] float cornerWordEmMm = 4.6f, lostWordMaxMm = 22f;
        [Header("KAYIP portresi ve seçim")]
        [SerializeField] Renderer portrait;
        [SerializeField] Color lostPortraitTint = new Color(0.601f, 0.588f, 0.566f, 1f);
        [SerializeField] Image selectedFrame;

        PersonStates applied = (PersonStates)(-1);
        string bed, restricted, isolated, lost, fresh;

        public PersonStates Applied => applied;
        /// <summary>YATIŞ bandının sözcüğü.</summary>
        public TMP_Text StampWord => stampWord;
        /// <summary>KISITLI / TECRİT damgasının sözcüğü.</summary>
        public TMP_Text RestrictedWord => restrictWord;
        public TMP_Text LostWord => lostWord;
        public TMP_Text NewWord => newWord;
        public Image NewTag => newTag;
        public RectTransform Stamp => stamp;
        public Image StampFill => stampFill;
        public Image StampFrame => stampFrame;
        public RectTransform RestrictStamp => restrictStamp;
        public Image RestrictDashed => restrictDashed;
        public Image RestrictDouble => restrictDouble;
        public Image LostCorner => lostCorner;
        public Image SelectedFrame => selectedFrame;
        public Renderer Portrait => portrait;

        /// <summary>Kişi kartının verisinden durum bayrakları (veri zaten canlılığa göre süzülmüştür).</summary>
        public static PersonStates StatesOf(PersonCardData d)
        {
            if (d == null) return PersonStates.None;
            var s = PersonStates.None;
            if (d.Injured) s |= PersonStates.Injured;
            if (d.Bedridden) s |= PersonStates.Bedridden;
            if (d.Restricted) s |= PersonStates.Restricted;
            if (d.Isolated) s |= PersonStates.Restricted | PersonStates.Isolated;
            if (d.Lost) s |= PersonStates.Lost;
            if (d.Selected) s |= PersonStates.Selected;
            if (d.IsNew && !d.Lost) s |= PersonStates.New;
            return s;
        }

        /// <summary>Durumları uygular; durumlar ve sözcükler aynıysa hiçbir şey yazmaz. Renkler her uygulamada temadan okunur.</summary>
        public void Apply(PersonStates s, BoardWords w)
        {
            w ??= BoardCardView.DefaultWords;
            if (s == applied && bed == w.Bedridden && restricted == w.Restricted && isolated == w.Isolated && lost == w.Lost && fresh == w.New) return;
            applied = s;
            bed = w.Bedridden; restricted = w.Restricted; isolated = w.Isolated; lost = w.Lost; fresh = w.New;

            bool isLost = (s & PersonStates.Lost) != 0;

            // YATIŞ çapraz bandı: krem zemin, amber çift çerçeve ve sözcük (sabit boy; sözcük alanına sığar)
            bool bedridden = (s & PersonStates.Bedridden) != 0;
            Show(stamp, bedridden);
            if (bedridden)
            {
                Tint(stampFill, PersonCardLayout.BedFill);
                Tint(stampFrame, PersonCardLayout.BedInk);
                Fit(stampWord, bed, stampWordEmMm, stampWordMaxMm);
                Tint(stampWord, PersonCardLayout.BedInk);
            }

            // KISITLI: gri kesik çerçeve; TECRİT: çift çizgili mürekkep (bayrak Isolated her zaman Restricted ile gelir)
            bool isRestricted = (s & PersonStates.Restricted) != 0, isIsolated = (s & PersonStates.Isolated) != 0;
            Show(restrictStamp, isRestricted);
            if (isRestricted)
            {
                var ink = isIsolated ? PersonCardLayout.IsolatedInk : PersonCardLayout.RestrictedInk;
                Show(restrictDashed, !isIsolated);
                Show(restrictDouble, isIsolated);
                Tint(restrictDashed, PersonCardLayout.RestrictedInk);
                Tint(restrictDouble, PersonCardLayout.IsolatedInk);
                Fit(restrictWord, isIsolated ? isolated : restricted, restrictWordEmMm, restrictWordMaxMm);
                Tint(restrictWord, ink);
            }

            // YENİ (kayıp kartta yok)
            bool isNew = (s & PersonStates.New) != 0 && !isLost;
            Show(newTag, isNew);
            if (isNew)
            {
                Tint(newTag, PersonCardLayout.NewFill);
                Fit(newWord, fresh, newWordEmMm, newWordMaxMm);
                Tint(newWord, PersonCardLayout.NewInk);
            }

            Show(lostCorner, isLost);
            Show(lostWord, isLost);
            if (isLost) Fit(lostWord, lost, cornerWordEmMm, lostWordMaxMm);
            TintPortrait(isLost);

            Show(selectedFrame, (s & PersonStates.Selected) != 0);
        }

        /// <summary>Önbelleği boşaltır (sonraki <see cref="Apply"/> her şeyi yeniden yazar).</summary>
        public void Invalidate() => applied = (PersonStates)(-1);

        void TintPortrait(bool on)
        {
            if (portrait == null) return;
            if (!on) { portrait.SetPropertyBlock(null); return; }
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(BaseColorId, lostPortraitTint);
            portrait.SetPropertyBlock(block);
        }

        static void Show(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        static void Tint(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }

        /// <summary>Süs sözcüğünü alanına sığdırır (tasarımın <c>fit</c>'i, en çok %70'e kadar).</summary>
        static void Fit(TMP_Text t, string value, float designSize, float maxWidth)
        {
            if (t == null) return;
            value ??= "";
            if (!Mathf.Approximately(t.fontSize, designSize)) t.fontSize = designSize;
            t.text = value;
            if (value.Length == 0) return;
            // GetPreferredValues genişliği 0,01 birime yukarı yuvarlar; ölçü bu yüzden çizilen yazının sınırından.
            t.ForceMeshUpdate(true, true);
            float width = t.textBounds.size.x;
            if (width > maxWidth && width > 0) t.fontSize = Mathf.Max(designSize * 0.7f, designSize * maxWidth / width);
        }
    }
}
