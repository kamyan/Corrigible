using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bina planının üç paftası (tesis aşama 5; Docs/TESIS-BASKINLARI-TASARIMI.md §7.1): üçü yan yana (soldan sağa giriş, ara oda,
    /// hedef oda; fiş sağdayken de bu sıra). Rev6 3.11 (K23): fişin karşı tarafında alt köşede (fiş solda ise sağ altta), 2/3 biraz
    /// aşağıda, hafif dönük; dar oranda yelpaze gibi biner, kadro raporu açıkken raporun yanından başlar, hiç sığmazsa o sürece gizli
    /// (<see cref="FacilityPlanBandLayout"/>; punto küçülmez). Fişin görünürlüğüyle belirir, açılışta 12 px yukarıdan oturur, fiş
    /// gizlenince gizlenir. İçerik <see cref="FacilityPlanData"/> olarak gelir (kurucu Bridge'de; plan yokken bağlayıcı hiç göstermez).
    /// Kararı bağlayıcı verir.
    /// </summary>
    public sealed class FacilityPlanSheets : MonoBehaviour
    {
        [Tooltip("Üç paftanın ortak kökü (Rev6 3.11: fişin karşı tarafında alt köşede; yerini FacilityPlanBandLayout çözer, her karede yazılır).")]
        [SerializeField] RectTransform band;
        [SerializeField] CanvasGroup group;
        [Tooltip("Yanına oturduğu görev fişi.")]
        [SerializeField] OperationSlip slip;
        [SerializeField] FacilityPlanSheet[] sheets = Array.Empty<FacilityPlanSheet>();
        [Tooltip("Fişle arası (1080p referans px): fişle (ya da açık kadro raporuyla) yatay boşluk (y kullanılmaz).")]
        [SerializeField] Vector2 gap = new Vector2(14, 0);
        [Tooltip("Rev6 3.11: kadro raporu açıkken paftalar raporun yanından başlar (yelpaze ya da gizli).")]
        [SerializeField] SquadReportSlip report;

        float openAt = -1, closeAt = -1;
        readonly Vector2[] shown = new Vector2[3];
        bool snapped;
        int topSheet = -1;

        /// <summary>Rev6 3.11: paftalar kadraja sığıyor (sığmazsa o sürece görünmez).</summary>
        public bool Fits { get; private set; } = true;
        /// <summary>Rev6 3.11: düz diziliş için yer yok, paftalar yelpaze gibi biniyor.</summary>
        public bool Fanned { get; private set; }

        /// <summary>Paftalar açık (kapanırken değil).</summary>
        public bool IsOpen => gameObject.activeSelf && closeAt < 0;
        public string RegionId => Data?.RegionId;
        /// <summary>Son gösterilen veri (kapalıyken null).</summary>
        public FacilityPlanData Data { get; private set; }
        public FacilityPlanSheet Sheet(int i) => i >= 0 && i < sheets.Length ? sheets[i] : null;
        /// <summary>Üç paftanın kökü (yerleşim testleri okur).</summary>
        public RectTransform Band => band;

        // Paftanın ilk açılışında çizim soldan sağa belirir (SonSalter_IlkSaatler PROMPT §6); saat fiş görünür olunca başlar
        string revealing;
        float revealT;

        /// <summary>Çizilen plan (yoksa null) ve saniyesi.</summary>
        public string Revealing => revealing;
        public float RevealTime => revealing != null ? revealT : -1;
        /// <summary>Çizilmeye başlayan odanın kimliği: bir daha oynamaz.</summary>
        public event Action<string> Revealed;

        static float OpenSeconds => Mathf.Max(0.01f, SiginakTheme.Active.NumberOf("motion.slipSlideS", 0.22f));
        static float CloseSeconds => SiginakTheme.Active.NumberOf("motion.slipCloseS", 0.09f);

        /// <summary>İçeriği yazar; kapalıysa açılır. Veri yoksa gizler.</summary>
        /// <param name="reveal">İlk bakış: çizim soldan sağa belirir (süren çizimi yeniden başlatmaz).</param>
        public void Show(FacilityPlanData d, bool reveal = false)
        {
            if (d == null) { Hide(); return; }
            bool opening = !IsOpen;
            Data = d;
            gameObject.SetActive(true);
            for (int i = 0; i < sheets.Length; i++)
            {
                var s = i < d.Sheets.Count ? d.Sheets[i] : null;
                sheets[i].gameObject.SetActive(s != null);
                if (s != null) sheets[i].Render(s);
            }
            string room = d.Sheets.Count > 0 ? d.Sheets[0].RoomId : null;
            if (revealing != null && revealing != room) EndReveal();
            if (reveal && revealing == null) { revealing = room; revealT = -1; }
            if (opening)
            {
                openAt = Time.unscaledTime;
                closeAt = -1;
                snapped = false;
            }
            LateUpdate();
        }

        /// <summary>Fiş kapanırken: <paramref name="delay"/> sonra solar.</summary>
        public void Close(float delay = 0)
        {
            if (!IsOpen) return;
            closeAt = Time.unscaledTime + delay;
        }

        /// <summary>Hemen gizler (yeni oyun, başka fiş, bayrak kapalı).</summary>
        public void Hide()
        {
            Data = null;
            EndReveal();
            openAt = closeAt = -1;
            gameObject.SetActive(false);
        }

        // Fiş kendi Update'inde yerini aldıktan sonra (kayarken de) yanına oturur
        void LateUpdate()
        {
            if (slip == null || !slip.gameObject.activeSelf) { Hide(); return; }
            float now = Time.unscaledTime;
            float rise = 0, alpha = 1;
            if (openAt >= 0)
            {
                float p = Mathf.Clamp01((now - openAt) / OpenSeconds);
                float e = 1 - (1 - p) * (1 - p);
                rise = 12 * (1 - e);
                alpha = e;
                if (p >= 1) openAt = -1;
            }
            if (closeAt >= 0 && now >= closeAt)
            {
                float p = Mathf.Clamp01((now - closeAt) / CloseSeconds);
                alpha = 1 - p;
                if (p >= 1) { Hide(); return; }
            }
            Place(rise);
            group.alpha = alpha * slip.Alpha * (Fits ? 1 : 0);
            group.blocksRaycasts = group.alpha > 0.5f;
            AdvanceReveal(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        void OnDisable() => EndReveal();

        /// <summary>Çizimi ilerletir (<c>LateUpdate</c> gerçek zamanla; testler doğrudan). Fiş görünmeden saat işlemez, çizim boş bekler.</summary>
        internal void AdvanceReveal(float dt)
        {
            if (revealing == null || sheets.Length == 0) return;
            if (group.alpha > 0)
            {
                if (revealT < 0) { revealT = 0; Revealed?.Invoke(revealing); }
                else revealT += dt;
            }
            if (revealT >= FacilityPlanSheet.RevealSeconds) EndReveal();
            else sheets[0].SetReveal(Mathf.Max(0, revealT));
        }

        void EndReveal()
        {
            if (revealing == null) return;
            revealing = null;
            if (sheets.Length > 0) sheets[0].SetReveal(-1);
        }

        /// <summary>
        /// Rev6 3.11: <see cref="FacilityPlanBandLayout"/> paftaların yerini fişin (ve açık kadro raporunun) HUD'daki kutusundan çözer.
        /// Paftalar yeni yerlerine yumuşakça kayar (rapor açılıp kapanınca); açılışta doğrudan oturur. Yelpazede giriş paftası üstte.
        /// </summary>
        void Place(float rise)
        {
            if (slip.Paper == null || sheets.Length < 3) return;
            var hud = (RectTransform)band.parent; // "Facility plan" HUD'u doldurur
            var t = SiginakTheme.Active;
            var spec = new FacilityPlanBandLayout.Spec
            {
                Sheet = sheets[0].Rect.rect.size,
                Gap = t.NumberOf("space.planBand.gap", 20),
                Stagger = t.NumberOf("space.planBand.stagger", 30),
                Edge = t.NumberOf("space.planBand.at[0]", 35),
                Bottom = t.NumberOf("space.planBand.at[1]", 145),
                SlipGap = gap.x,
                Tilt = new[] { t.NumberOf("space.planBand.tilt[0]", -0.6f), t.NumberOf("space.planBand.tilt[1]", 0.8f), t.NumberOf("space.planBand.tilt[2]", -0.5f) },
            };
            Rect? rep = report != null && report.IsOpen && report.Paper != null ? HudRect(hud, report.Paper) : (Rect?)null;
            var r = FacilityPlanBandLayout.Solve(hud.rect.size, HudRect(hud, slip.Paper), slip.OnRight, rep, spec);
            Fits = r.Fits;
            Fanned = r.Fanned;
            if (!r.Fits) return;
            band.anchorMin = band.anchorMax = band.pivot = Vector2.zero;
            band.anchoredPosition = r.Band.position + new Vector2(0, rise);
            band.sizeDelta = r.Band.size;
            float tau = Mathf.Max(0.01f, t.NumberOf("motion.slipSlideS", 0.22f) / 3);
            float k = snapped ? 1 - Mathf.Exp(-Time.unscaledDeltaTime / tau) : 1;
            for (int i = 0; i < 3; i++)
            {
                var rt = sheets[i].Rect;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                shown[i] = Vector2.Lerp(shown[i], r.Centers[i] - r.Band.position, k);
                rt.anchoredPosition = shown[i];
                rt.localRotation = Quaternion.Euler(0, 0, r.Tilt[i]);
            }
            snapped = true;
            // Yelpazede giriş paftası üstte (ekip oradan girer); düz dizilişte doğal sıra
            int top = r.Fanned ? 0 : 2;
            if (top != topSheet)
            {
                topSheet = top;
                if (r.Fanned) for (int i = 2; i >= 0; i--) sheets[i].transform.SetAsLastSibling();
                else for (int i = 0; i < 3; i++) sheets[i].transform.SetAsLastSibling();
            }
        }

        /// <summary>RectTransform'un HUD'daki sınır kutusu (sol alt orijin, referans px; dönük kâğıtta eksenli kutu).</summary>
        static Rect HudRect(RectTransform hud, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            foreach (var w in c)
            {
                var p = (Vector2)hud.InverseTransformPoint(w) - hud.rect.min;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
