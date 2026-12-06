using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// KARAKTER GELİŞTİRME yuvası (Rev6 S25, K4): kâğıt panel, başlık, değer önce → sonra, 3 kutulu VARDİYA sayacı, kalan kapanış ve
    /// el notu; boşken kesik kart yeri ve "kişi sürükle". Kişi kartını <see cref="BoardView3D"/> cebe (<see cref="BoardLayout.CardCentre"/>)
    /// koyar; bu görünüm yalnız yazar. Saf sunum: simülasyonu okumaz, yalnız <see cref="DevelopmentData"/>'yı çizer. Yerleşim sahnededir
    /// (dünya tuvali, birim mm); renkler temadan (<c>board.colors.develop.*</c>).
    /// </summary>
    public sealed class DevelopmentSlotView : MonoBehaviour
    {
        [Tooltip("Core görevi: gelisim_har ya da gelisim_can (sahnede).")]
        [SerializeField] string job;
        [Tooltip("Panelin yazıları (hepsi dinamik; sabit metin yok).")]
        [SerializeField] TMP_Text title, sub, who, valueFrom, valueTo, shiftWord, remain, note, emptyHint;
        [Tooltip("Boş yuvada kartın yeri (kesik çerçeve).")]
        [SerializeField] UILineGraphic emptyFrame;
        [Tooltip("VARDİYA sayacının üç kutusu: çerçeve, dolgu ve tik.")]
        [SerializeField] UILineGraphic[] boxes = new UILineGraphic[3];
        [SerializeField] Image[] fills = new Image[3];
        [SerializeField] UILineGraphic[] ticks = new UILineGraphic[3];
        [Tooltip("Değer ile sonraki değer arasındaki boşluk (mm, tuval birimi).")]
        [SerializeField] float valueGapMm = 6f;
        [Tooltip("Ek 4 · E3 11.10 (k4b.js §3): dolu yuvadaki kartın üst ortasındaki koyu raptiye (sahnede Gelişim/Kart raptiyesi · …; " +
                 "token board.k4.develop.cardPin). Yuva boşken gizli.")]
        [SerializeField] GameObject cardPin;

        public string Job => job;
        public GameObject CardPin => cardPin;
        public TMP_Text Title => title;
        public TMP_Text Who => who;
        public TMP_Text ValueFrom => valueFrom;
        public TMP_Text ValueTo => valueTo;
        public TMP_Text Remain => remain;
        public TMP_Text Note => note;
        public TMP_Text EmptyHint => emptyHint;
        public UILineGraphic EmptyFrame => emptyFrame;
        /// <summary>Dolu sayaç kutusu sayısı (testler okur): dolgusu açık kutular.</summary>
        public int FilledBoxes
        {
            get
            {
                int n = 0;
                if (fills != null) foreach (var f in fills) if (f != null && f.gameObject.activeSelf && f.enabled) n++;
                return n;
            }
        }

        /// <summary>Yuvanın yazılarını ve sayacını çizer; <paramref name="d"/> null ise yazılar boşalır, sayaç kapanır.</summary>
        public void Bind(DevelopmentData d)
        {
            BoardViewUtil.SetText(title, d?.Title);
            BoardViewUtil.SetText(sub, d?.Sub);
            BoardViewUtil.SetText(who, d?.Who);
            BoardViewUtil.SetText(valueFrom, d?.ValueFrom);
            BoardViewUtil.SetText(valueTo, d?.ValueTo);
            BoardViewUtil.SetText(shiftWord, d?.ShiftWord);
            BoardViewUtil.SetText(remain, d?.Remain);
            BoardViewUtil.SetText(note, d?.Note);
            bool empty = d == null || string.IsNullOrEmpty(d.PersonId);
            BoardViewUtil.SetText(emptyHint, empty && d != null ? d.EmptyHint : "");
            if (emptyFrame != null && emptyFrame.gameObject.activeSelf != empty) emptyFrame.gameObject.SetActive(empty);
            if (cardPin != null && cardPin.activeSelf == empty) cardPin.SetActive(!empty);

            var ink = BoardViewUtil.Col("board.colors.develop.ink", new Color32(0x2B, 0x27, 0x22, 0xFF));
            var mute = BoardViewUtil.Col("board.colors.develop.mute", new Color32(0x6E, 0x65, 0x5A, 0xFF));
            var hand = BoardViewUtil.Col("board.colors.develop.note", new Color32(0x8A, 0x5E, 0x2E, 0xFF));
            var gain = BoardViewUtil.Col("board.colors.develop.gain", new Color32(0x3F, 0x8A, 0x4E, 0xFF));
            var boxInk = BoardViewUtil.Col("board.colors.develop.box", new Color32(0x3B, 0x36, 0x30, 0xFF));
            var tickInk = BoardViewUtil.Col("board.colors.develop.tick", new Color32(0xF3, 0xED, 0xDC, 0xFF));
            SetColor(title, ink);
            SetColor(who, ink);
            // Ek 4 · E3 11.10 (k4b): boş yuvada "CAN tavanı" soluk (#8D8478), "+1" açık yeşil (#8FB596)
            bool vacant = d == null || string.IsNullOrEmpty(d.PersonId);
            SetColor(valueFrom, vacant ? BoardViewUtil.Col("board.k4.develop.panel.value.emptyInk", new Color32(0x8D, 0x84, 0x78, 0xFF)) : ink);
            SetColor(valueTo, vacant ? BoardViewUtil.Col("board.k4.develop.panel.value.emptyGainInk", new Color32(0x8F, 0xB5, 0x96, 0xFF)) : gain);
            SetColor(sub, mute);
            SetColor(shiftWord, mute);
            SetColor(remain, mute);
            SetColor(note, hand);
            SetColor(emptyHint, hand);
            PlaceValueTo(d?.ValueFrom);

            // Sayaç: Balance 3 kutu; Need < 3 ise fazlası kapanır, > 3 ise ilk üçü çizilir
            int shown = d == null ? 0 : Mathf.Clamp(d.Need, 0, 3);
            int done = d == null ? 0 : Mathf.Clamp(d.Done, 0, shown);
            for (int i = 0; i < 3; i++)
            {
                bool on = i < shown, full = i < done;
                var box = At(boxes, i);
                if (box != null)
                {
                    if (box.gameObject.activeSelf != on) box.gameObject.SetActive(on);
                    SetColor(box, boxInk);
                }
                var fill = At(fills, i);
                if (fill != null)
                {
                    if (fill.gameObject.activeSelf != (on && full)) fill.gameObject.SetActive(on && full);
                    SetColor(fill, boxInk);
                }
                var tick = At(ticks, i);
                if (tick != null)
                {
                    if (tick.gameObject.activeSelf != (on && full)) tick.gameObject.SetActive(on && full);
                    SetColor(tick, tickInk);
                }
            }
        }

        /// <summary>"→ n" değeri önceki değerin hemen sağına (önceki yazının genişliği + <see cref="valueGapMm"/>); ikisi aynı çapalı.</summary>
        void PlaceValueTo(string fromText)
        {
            if (valueFrom == null || valueTo == null) return;
            var rf = valueFrom.rectTransform;
            var rt = valueTo.rectTransform;
            float w = string.IsNullOrEmpty(fromText) ? 0f : valueFrom.GetPreferredValues(fromText).x;
            float left = rf.anchoredPosition.x - rf.pivot.x * rf.rect.width;
            float x = left + w + valueGapMm + rt.pivot.x * rt.rect.width;
            if (!Mathf.Approximately(rt.anchoredPosition.x, x)) rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        static T At<T>(T[] list, int i) where T : class => list != null && i < list.Length ? list[i] : null;

        static void SetColor(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }
    }
}
