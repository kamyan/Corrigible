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
    /// plakası ad şeridinin vidalarının 1 mm önündeydi. Ek 4 · E3 plaka (geliştiricinin 3 Aralık 13:56 talimatı "sarı eski isim
    /// etiketlerini sil, bu yenileri simetrik ve aynı boyda etiketler olarak rafa tam yapıştır"): rafın eski pirinç ad şeritleri ve vidaları
    /// silindi (gövde <c>e3_sayac_rafi_govde</c>), plaka rafın eğik yüzüne pay 0 ile (derinlik testi için <c>rackMount.gapM</c>) oturur,
    /// her biri kendi sayaç modülünün ekseninde, rafın orta çizgisine göre ayna simetrik. Genişlik sabit ve beşinde aynı
    /// (<see cref="columnPx"/> = <c>space.counterPlate.k1.wPx</c>, en uzun yazıya göre; iki dilde aynı). Yükseklik iki dilde 26
    /// (<c>space.counterPlate.hPx</c>, EN <c>hEnPx</c>), tek satır; plaka GENİŞLEMEZ (E3 plakadan önce yazı sığmazsa genişliyordu): ortak
    /// harf aralığı (<c>type.counterPlateLabel</c>, EN <c>type.counterPlateLabelEn</c>) en uzun yazı sığacak biçimde seçilir; beklenmeyen bir
    /// yazı yine sığmazsa yalnız onun harf aralığı sığana dek daralır, punto küçülmez. Kökün pivotu üstte (0,5; 1). İçe 2,5 px çerçeve
    /// (1,4 px), iki uçta vida, yazı TR CP 700 18,75, EN 17,25 (harf aralığı E3 plakadan beri 0,3 birim, önce 0,5), Middle hizada
    /// <c>labelYPx</c> kadar aşağıda. Sayaç rayı (22 Aralık 2026): FON kalktı, beş plaka 169 birim (önce altı plaka 140 birim, TR 16,75;
    /// EN 40 birim yüksekliğinde iki satırdı ve pencerelerin çerçevelerine bindiği için <c>rackMount.enLiftM</c> öne alınıyordu; EN artık
    /// tek satır, plaka pencereyi örtmez, kaldırma yok). Plaka ışıksızdır ve son işlemden sonra çizilir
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
        [Tooltip("Plakanın genişliği (tuval birimi; beş plakada aynı, space.counterPlate.k1.wPx). Plaka genişlemez: sığmayan yazının harf aralığı daralır (iki dilde tek satır).")]
        [SerializeField, Min(10)] float columnPx = 169;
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
        /// <summary>Plakanın yüksekliği (px, K1; iki dilde 26).</summary>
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
            // Sayaç rayı: EN'in kendi rolü (17,25; RAW MATERIALS tek satıra sığsın); yoksa TR rolü
            if (theme != null) { if (!en || !theme.ApplyType(label, "counterPlateLabelEn")) theme.ApplyType(label, "counterPlateLabel"); }
            else label.fontSize = 16;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.Center;

            float pad = en ? Num("space.counterPlate.padXEnPx", 13) : Num("space.counterPlate.padXTrPx", 13);
            // Ek 4 · E3 plaka: plaka genişlemez (hepsi aynı boyda). Ortak harf aralığı (tema) en uzun yazıyı sığdırır; sığmayan beklenmeyen
            // yazıda yalnız harf aralığı daralır (karakterler arası boşluk sayısına bölünerek), punto küçülmez. Sayaç rayından beri EN de
            // tek satır, aynı yükseklikte (hEnPx 26; önce 40 ve sarardı).
            float h = en ? Num("space.counterPlate.hEnPx", 26) : Num("space.counterPlate.hPx", 26), w = Mathf.Ceil(columnPx);
            label.lineSpacing = 0;
            string text = label.text ?? string.Empty;
            float room = w - 2 * pad, textW = label.GetPreferredValues(text, 4000, h).x;
            int gaps = Mathf.Max(1, text.Length - 1);
            for (int k = 0; k < 3 && textW > room + 0.01f && label.fontSize > 0; k++)
            {
                label.characterSpacing -= (textW - room) / gaps / label.fontSize * 100f;
                textW = label.GetPreferredValues(text, 4000, h).x;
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
            // Sayaç rayı: EN kaldırması (rackMount.enLiftM) kalktı; parçalar plaka düzleminde (eski kayıtlarda kalan z sıfırlanır)
            Lift(0, shadow, fill, frameTop, frameBottom, frameLeft, frameRight, screwLeft, screwRight, label);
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
