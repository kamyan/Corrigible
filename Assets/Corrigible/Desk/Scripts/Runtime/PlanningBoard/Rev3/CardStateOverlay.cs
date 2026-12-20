using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Kişi kartının durumları (R16 · <c>c_states</c>; Rev6 3.23); birkaçı aynı anda olabilir.</summary>
    [Flags]
    public enum PersonStates
    {
        None = 0,
        /// <summary>Yaralı: kartta katmanı yok (turuncu CAN değeri taşır); bayrak veri için kalır.</summary>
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
    /// Kişi fişinin durum katmanları (Ek 5 · Ek5-F3; ölçü ve renkler <see cref="PersonCardLayout"/>'ta, token <c>board.k4v8.slip</c>). Hiçbiri
    /// durumu yalnız renkle taşımaz; her birinin şekli ve sözcüğü vardır. Tasarımda olan ikisi YENİ şeridi ve seçim çerçevesi; ötekiler onun
    /// diliyle, portrenin üstünde (Ek5-S52):
    /// <list type="bullet">
    /// <item>YATIYOR: portrenin üst yarısında krem etiket, amber çift çizgi. KISITLI: alt yarısında gri kesik çizgi; TECRİT: aynı yerde çift
    /// mürekkep çizgi. Yatan ve kısıtlı kişide ikisi birlikte okunur.</item>
    /// <item>YENİ: portrenin altında mavi şerit, beyaz sözcük; kayıp kartta yok.</item>
    /// <item>KAYIP: portre kararır, sağ üst köşesinde siyah yas köşesi, altında siyah şerit ve sözcük.</item>
    /// <item>Seçili: fişin dışında altın çerçeve.</item>
    /// </list>
    /// Yaralının katmanı yok: turuncu CAN değeri taşır.
    /// </summary>
    public sealed class CardStateOverlay : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        [SerializeField] GameObject stamp;
        [SerializeField] TMP_Text stampWord;
        [Tooltip("KISITLI ve TECRİT aynı yerde: kesik ve çift çizgili iki etiket, tek sözcük.")]
        [SerializeField] GameObject restrictStamp;
        [SerializeField] GameObject restrictDashed, restrictDouble;
        [SerializeField] TMP_Text restrictWord;
        [SerializeField] GameObject newTag;
        [SerializeField] TMP_Text newWord;
        [Tooltip("KAYIP: yas köşesi ve şerit tek kökte.")]
        [SerializeField] GameObject lostMark;
        [SerializeField] TMP_Text lostWord;
        [SerializeField] Renderer portrait;
        [SerializeField] GameObject selectedFrame;

        PersonStates applied = (PersonStates)(-1);
        string bed, restricted, isolated, lost, fresh;
        bool darkened;

        public PersonStates Applied => applied;
        public GameObject Stamp => stamp;
        public TMP_Text StampWord => stampWord;
        public GameObject RestrictStamp => restrictStamp;
        public GameObject RestrictDashed => restrictDashed;
        public GameObject RestrictDouble => restrictDouble;
        /// <summary>KISITLI / TECRİT damgasının sözcüğü.</summary>
        public TMP_Text RestrictedWord => restrictWord;
        public GameObject NewTag => newTag;
        public TMP_Text NewWord => newWord;
        public GameObject LostMark => lostMark;
        public TMP_Text LostWord => lostWord;
        public GameObject SelectedFrame => selectedFrame;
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

            bool isLost = (s & PersonStates.Lost) != 0, isIsolated = (s & PersonStates.Isolated) != 0;
            Word(stamp, (s & PersonStates.Bedridden) != 0, stampWord, bed, PersonCardLayout.BedInk);
            Word(restrictStamp, (s & PersonStates.Restricted) != 0, restrictWord, isIsolated ? isolated : restricted,
                isIsolated ? PersonCardLayout.IsolatedInk : PersonCardLayout.RestrictedInk);
            Show(restrictDashed, !isIsolated);
            Show(restrictDouble, isIsolated);
            Word(newTag, (s & PersonStates.New) != 0 && !isLost, newWord, fresh, PersonCardLayout.NewInk);
            Word(lostMark, isLost, lostWord, lost, PersonCardLayout.LostInk);
            Darken(isLost);
            Show(selectedFrame, (s & PersonStates.Selected) != 0);
        }

        /// <summary>Önbelleği boşaltır (sonraki <see cref="Apply"/> her şeyi yeniden yazar).</summary>
        public void Invalidate() => applied = (PersonStates)(-1);

        /// <summary>Portrenin özellik bloğu ortak: ışık yeri <see cref="BoardPaper"/>'ın, baskı <see cref="BoardCardView"/>'ın; yalnız renk yazılır.</summary>
        void Darken(bool on)
        {
            if (portrait == null || darkened == on) return;
            darkened = on;
            var paper = portrait.sharedMaterial.GetColor(BaseColorId);
            block ??= new MaterialPropertyBlock();
            portrait.GetPropertyBlock(block);
            block.SetColor(BaseColorId, on ? paper * PersonCardLayout.LostPortraitTint : paper);
            portrait.SetPropertyBlock(block);
        }

        static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>Katmanı açar ve sözcüğünü yazar; etiketine sığmayan sözcük <see cref="PersonCardLayout.StampMinEm"/>'e dek küçülür.</summary>
        static void Word(GameObject root, bool on, TMP_Text t, string value, Color ink)
        {
            Show(root, on);
            if (!on || t == null) return;
            float size = PersonCardLayout.FontSize(PersonCardLayout.StampEm), max = PersonCardLayout.StampWordMaxPx * PersonCardLayout.Metre;
            if (t.color != ink) t.color = ink;
            if (!Mathf.Approximately(t.fontSize, size)) t.fontSize = size;
            float w = CardFace.WriteAndMeasure(t, value);
            if (w > max) t.fontSize = Mathf.Max(PersonCardLayout.FontSize(PersonCardLayout.StampMinEm), size * max / w);
        }
    }
}
