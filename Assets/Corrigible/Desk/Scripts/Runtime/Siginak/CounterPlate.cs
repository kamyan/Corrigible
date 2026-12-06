using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sayaç plakası (Rev6 Aşama 3 · K1; Ek 4 · E2 adım 4): sayaç rafının üst kenarında krem emaye plaka. Kök dünya
    /// uzayı tuvali; ölçüler tuval birimi (aşağıdaki "px"ler de). E2'de bir birim = K1'de bir piksel; Ek 4 · E3 1d'den beri raf 24,4 cm
    /// geride (Q2), bir birim K1'de ≈ 0,87 px (oran: kökün dünya ölçeği × f / derinlik; ölçeği sahne kurulumu verir; K1 yerleri
    /// <c>space.counterPlate.k1</c>'de). Ek 4 · E3 düzen (geliştiricinin 3 Aralık 11:00 talimatı "isim plakaları rafa yapışık olsun"):
    /// kök K1 kamerasına dik değil, rafın 45° eğik ön yüzüne yaslı (<c>space.counterPlate.k1.rackMount</c>; sahne kurulumu); düzende TR
    /// plakası ad şeridinin vidalarının 1 mm önündeydi. EN kutusu aşağı uzayınca sayaç pencerelerinin pirinç çerçevelerine biner: EN'de
    /// görünen parçalar plaka düzleminin normali boyunca <c>rackMount.enLiftM</c> öne alınır (çerçevelerin <c>gapM</c> önüne yaslanır,
    /// PostWorld derinlik testinde kesilmez); TR'de 0. Ek 4 · E3 plaka (geliştiricinin 3 Aralık 13:56 talimatı "sarı eski isim
    /// etiketlerini sil, bu yenileri simetrik ve aynı boyda etiketler olarak rafa tam yapıştır"): rafın eski pirinç ad şeritleri ve vidaları
    /// silindi (gövde <c>e3_sayac_rafi_govde</c>), plaka rafın eğik yüzüne pay 0 ile (derinlik testi için <c>rackMount.gapM</c>) oturur,
    /// her biri kendi sayaç modülünün ekseninde, rafın orta çizgisine göre ayna simetrik. Genişlik sabit ve altısında aynı
    /// (<see cref="columnPx"/> = <c>space.counterPlate.k1.wPx</c>, en uzun yazıya göre; iki dilde aynı). TR: yükseklik
    /// <c>space.counterPlate.hPx</c> 26, tek satır; plaka GENİŞLEMEZ (E3 plakadan önce yazı sığmazsa genişliyordu): altısının ortak harf
    /// aralığı (<c>type.counterPlateLabel</c>) en uzun yazı sığacak biçimde seçilir; beklenmeyen bir yazı yine sığmazsa yalnız onun harf
    /// aralığı sığana dek daralır, punto küçülmez. EN (S4, K18): altı plaka <c>hEnPx</c> 40 px, genişlik aynı, iç pay
    /// <c>padXEnPx</c> 13, yazı sarar (satır adımı <c>lineStepEnPx</c> 14 px). Kökün pivotu üstte (0,5; 1): EN'de kutu aşağı uzar, üst kenar
    /// yerinde kalır (K1'de E2'de 530, PROMPT §2.8; E3 1d'den beri ≈ 486). İçe 2,5 px çerçeve (1,4 px), iki uçta vida, yazı
    /// <c>type.counterPlateLabel</c> (CP 700 16,75: E3 düzen ek talimat 2, 17'de ÖZGÜR BÖLGE sığmıyor; E2'de 16, E3 1d'de 16,5; harf aralığı
    /// E3 plakadan beri 0,3 birim, önce 0,5: ortak 140 birimlik genişliğe ÖZGÜR BÖLGE sığsın diye), Middle hizada <c>labelYPx</c> kadar aşağıda
    /// (K1'de taban E2'de 548,76, E3 düzenden beri ≈ 514). Plaka ışıksızdır ve son işlemden sonra çizilir
    /// (PostWorld katmanı, oda renderer'ı <c>PC_Renderer_Oda</c>): dolgu, çerçeve, vida ve mürekkep yerindeki ışıkla
    /// (<see cref="lightFactor"/>, 0–1,2) ve oda ışığıyla (<see cref="TelexStrip.RoomLight"/>) çarpılır; gölge (kfix: rgba(0,0,0,0,45), blur 4,
    /// y +2) sabittir, yalnız oda ışığıyla söner; yumuşak 9 dilim sprite'la (<c>ui_soft_r4</c>) çizilir ve doğrusal karışıma uyarlanır
    /// (<c>space.counterPlate.shadow</c>). Yazının kaynağı aynı nesnedeki <c>DeskLocText</c>; yalnız gösterir.
    /// </summary>
    [ExecuteAlways]
    public sealed class CounterPlate : MonoBehaviour
    {
        [SerializeField] RectTransform plate;
        [SerializeField] Image shadow, fill, frameTop, frameBottom, frameLeft, frameRight, screwLeft, screwRight;
        [SerializeField] TMP_Text label;
        [Tooltip("Plakanın genişliği (tuval birimi; altı plakada aynı, space.counterPlate.k1.wPx). Plaka genişlemez: TR'de sığmayan yazının harf aralığı daralır; EN'de yazı sarar.")]
        [SerializeField, Min(10)] float columnPx = 140;
        [Tooltip("Plakanın yerindeki ışık 0–1,2 (kfix: tasarım karesinin o noktadaki parlaklığı); dolgu, çerçeve, vida ve mürekkep bununla çarpılır, gölge çarpılmaz.")]
        [SerializeField, Range(0, 1.2f)] float lightFactor = 1;

        string laidText, laidLang;
        float laidLight = -1, laidRoom = -1;

        public TMP_Text Label => label;
        public RectTransform Plate => plate;
        public float ColumnPx => columnPx;
        public float LightFactor => lightFactor;
        public Image Shadow => shadow;
        /// <summary>Plakanın genişliği (px, K1).</summary>
        public float WidthPx => plate != null ? plate.sizeDelta.x : 0;
        /// <summary>Plakanın yüksekliği (px, K1; TR 26, EN 40).</summary>
        public float HeightPx => plate != null ? plate.sizeDelta.y : 0;

        void OnEnable() => laidText = null;

        void LateUpdate()
        {
            if (plate == null || label == null) return;
            float room = Mathf.Clamp01(TelexStrip.RoomLight);
            if (label.text != laidText || Loc.Lang != laidLang) Layout();
            if (!Mathf.Approximately(lightFactor * room, laidLight) || !Mathf.Approximately(room, laidRoom)) Paint(room);
        }

        static float Num(string key, float fallback) => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf(key, fallback) : fallback;

        static Color Col(string key, Color fallback)
        {
            var t = SiginakTheme.Active;
            return t != null && t.TryGet(key, out var c) ? c : fallback;
        }

        /// <summary>Ölçüleri yazıya ve dile göre kurar (dil değişince ve yazı değişince kendiliğinden).</summary>
        public void Layout()
        {
            if (plate == null || label == null) return;
            laidText = label.text; laidLang = Loc.Lang;
            bool en = !Loc.IsSource;
            var theme = SiginakTheme.Active;
            if (theme != null) theme.ApplyType(label, "counterPlateLabel");
            else label.fontSize = 16;
            label.enableAutoSizing = false;
            label.textWrappingMode = en ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.Center;

            float pad = en ? Num("space.counterPlate.padXEnPx", 13) : Num("space.counterPlate.padXTrPx", 13);
            float h, w;
            if (en)
            {
                // S4 (K18): genişlik TR'ninki, yazı sarar; satır adımı tokendan (CP-Bold'un satır yüksekliği 1,123 em: 16 px'te −24,8)
                h = Num("space.counterPlate.hEnPx", 40);
                w = Mathf.Ceil(columnPx);
                var face = label.font != null ? label.font.faceInfo : default;
                float lineH = face.pointSize > 0 ? face.lineHeight / face.pointSize * label.fontSize : label.fontSize * 1.123f;
                label.lineSpacing = (Num("space.counterPlate.lineStepEnPx", 14) - lineH) / Mathf.Max(1, label.fontSize) * 100f;
            }
            else
            {
                // Ek 4 · E3 plaka: plaka genişlemez (altısı aynı boyda). Ortak harf aralığı (tema) en uzun yazıyı sığdırır; sığmayan beklenmeyen
                // yazıda yalnız harf aralığı daralır (karakterler arası boşluk sayısına bölünerek), punto küçülmez.
                h = Num("space.counterPlate.hPx", 26);
                label.lineSpacing = 0;
                w = Mathf.Ceil(columnPx);
                string text = label.text ?? string.Empty;
                float room = w - 2 * pad, textW = label.GetPreferredValues(text, 4000, h).x;
                int gaps = Mathf.Max(1, text.Length - 1);
                for (int k = 0; k < 3 && textW > room + 0.01f && label.fontSize > 0; k++)
                {
                    label.characterSpacing -= (textW - room) / gaps / label.fontSize * 100f;
                    textW = label.GetPreferredValues(text, 4000, h).x;
                }
            }
            plate.sizeDelta = new Vector2(w, h);

            float inset = Num("space.counterPlate.frameInsetPx", 2.5f), fw = Num("space.counterPlate.frameW", 1.4f);
            float screwIn = Num("space.counterPlate.screwInsetPx", 8), screwR = Num("space.counterPlate.screwR", 2.2f);
            // Vida yazıya değmesin: payın en az 4 px içinde
            screwIn = Mathf.Min(screwIn, Mathf.Max(screwR + 1, pad - 4));
            Stretch(fill, 0, 0, 0, 0);
            if (shadow != null)
            {
                // Yumuşak sprite plakadan pad px taşar (kenar profili dokuda), dy px aşağıda
                float sp = Num("space.counterPlate.shadow.pad", 7), dy = Num("space.counterPlate.shadow.dy", 2);
                Stretch(shadow, -sp, -sp - dy, -sp, -sp + dy);
            }
            // Tuvalin strokeRect'i çizgiyi yolun iki yanına yayar (kfix: 2,5 px içeride 1,4 px → kenardan 1,8–3,2 px; Ek 4 · E2 4b)
            Edge(frameTop, new Vector2(0, h / 2 - inset), new Vector2(w - 2 * inset + fw, fw));
            Edge(frameBottom, new Vector2(0, -h / 2 + inset), new Vector2(w - 2 * inset + fw, fw));
            Edge(frameLeft, new Vector2(-w / 2 + inset, 0), new Vector2(fw, h - 2 * inset + fw));
            Edge(frameRight, new Vector2(w / 2 - inset, 0), new Vector2(fw, h - 2 * inset + fw));
            Edge(screwLeft, new Vector2(-w / 2 + screwIn, 0), new Vector2(2 * screwR, 2 * screwR));
            Edge(screwRight, new Vector2(w / 2 - screwIn, 0), new Vector2(2 * screwR, 2 * screwR));
            var lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(w - 2 * pad, h);
            lrt.anchoredPosition = new Vector2(0, Num("space.counterPlate.labelYPx", -2.25f));
            // Ek 4 · E3 düzen (ek talimat 2): plaka rafın eğik yüzüne yaslı; EN kutusu pencerelerin pirinç çerçevelerine uzandığından EN'de
            // görünen parçalar normal boyunca öne (tuvalin −z'si) alınır, çerçevelere yaslanır. Değer dünya metresi, tuval birimine çevrilir.
            float lift = en ? Num("space.counterPlate.k1.rackMount.enLiftM", 0) : 0;
            float sz = Mathf.Abs(plate.lossyScale.z);
            Lift(lift > 0 && sz > 1e-7f ? -lift / sz : 0, shadow, fill, frameTop, frameBottom, frameLeft, frameRight, screwLeft, screwRight, label);
            laidLight = -1;
        }

        static void Lift(float z, params Graphic[] parts)
        {
            foreach (var g in parts)
            {
                if (g == null) continue;
                var t = g.rectTransform;
                var p = t.localPosition;
                // Aynı değeri yeniden yazma (Edit modda sahneyi kirletmesin)
                if (Mathf.Abs(p.z - z) > 1e-4f) t.localPosition = new Vector3(p.x, p.y, z);
            }
        }

        void Paint(float room)
        {
            float light = lightFactor * room;
            laidLight = light; laidRoom = room;
            Color Lit(Color c) => new Color(c.r * light, c.g * light, c.b * light, c.a);
            if (fill != null) fill.color = Lit(Col("counterPlate.fill", new Color32(0xE7, 0xDE, 0xC4, 0xFF)));
            var frame = Lit(Col("counterPlate.frame", new Color32(0x4A, 0x44, 0x36, 0xFF)));
            foreach (var e in new[] { frameTop, frameBottom, frameLeft, frameRight }) if (e != null) e.color = frame;
            var screw = Lit(Col("counterPlate.screw", new Color32(0x7A, 0x71, 0x5F, 0xFF)));
            if (screwLeft != null) screwLeft.color = screw;
            if (screwRight != null) screwRight.color = screw;
            if (shadow != null)
            {
                // Tuval gölgeyi gama uzayında karıştırır, plaka son işlemden sonra doğrusal tampona: a' = 1 − (1 − α)^k (doku aynı formülle)
                float a = Num("space.counterPlate.shadow.alpha", 0.45f), k = Num("space.counterPlate.shadow.linearK", 2.2f);
                shadow.color = new Color(0, 0, 0, (1 - Mathf.Pow(1 - a, k)) * room);
            }
            if (label != null) label.color = Lit(Col("counterPlate.ink", new Color32(0x26, 0x22, 0x1C, 0xFF)));
        }

        static void Stretch(Image i, float l, float b, float r, float t)
        {
            if (i == null) return;
            var rt = (RectTransform)i.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            i.raycastTarget = false;
        }

        static void Edge(Image i, Vector2 pos, Vector2 size)
        {
            if (i == null) return;
            var rt = (RectTransform)i.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            i.raycastTarget = false;
        }

        /// <summary>Kurulum (tek seferlik editör script'i): parçaları bağlar.</summary>
        public void Configure(RectTransform root, Image shadowImg, Image fillImg, Image[] frame, Image left, Image right, TMP_Text text, float column, float light)
        {
            plate = root; shadow = shadowImg; fill = fillImg;
            frameTop = frame[0]; frameBottom = frame[1]; frameLeft = frame[2]; frameRight = frame[3];
            screwLeft = left; screwRight = right; label = text; columnPx = column; lightFactor = light;
            laidText = null;
        }
    }
}
