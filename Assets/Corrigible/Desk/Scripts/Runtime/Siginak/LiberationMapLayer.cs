using System;
using System.Collections.Generic;
using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kurtuluş haritasının çizim katmanı (K2/K3; Revizyon 2 · S2): bölge işaretleri, S-07 fişi, işaretler kutusu (sağ altta,
    /// başlıkta TEHDİT n/4), kırmızı ip ve masa lambası dairesi. Sade haritanın dünya canvas'ı içinde, tasarım dikdörtgeninde (1920 × 1080, sol üst) durur; tıklama ve
    /// üzerine gelme Sade bölge dolgularından gelir. Harita ↔ dünya dönüşümü ve bölge isabeti (figür bırakma) buradadır.
    /// Yalnız yeni görünümde etkindir.
    /// Üretilmiş harita (anahtar 1, <see cref="SetMap"/>): geometri ve kâğıt <see cref="GeneratedMapRenderer"/>'dan; ekip noktaları
    /// ve S-07 haritadan hesaplanır (<c>team_anchors.json</c> ve <see cref="shelterPoint"/> yalnız dünya haritasında). Harita
    /// pikseli iki düzende de aynı uzaydır (Core'un 1920 × 1080 koordinatı = tasarım dikdörtgeni); dönüşüm değişmez.
    /// </summary>
    public sealed class LiberationMapLayer : MonoBehaviour
    {
        [Serializable] public struct Anchor { public string id; public Vector2 point; }

        [Tooltip("Tasarım dikdörtgeni (1920 × 1080, pivot sol üst); harita pikseli bunun yerel uzayıdır.")]
        [SerializeField] RectTransform frame;
        [SerializeField] LiberationRegionMarks[] regions = Array.Empty<LiberationRegionMarks>();
        [Tooltip("Ekip noktası (bölge başına; yoksa etiket + 110 px). Kaynağı Data/Siginak/team_anchors.json.")]
        [SerializeField] Anchor[] teamAnchors = Array.Empty<Anchor>();
        [Tooltip("Sığınak (S-07) fişinin yeri.")]
        [SerializeField] Vector2 shelterPoint;
        [SerializeField] UILineGraphic stringLine, stringShadow;
        [Tooltip("Basılı lejant (fiş yerleşimi onu da örtmemeye çalışır).")]
        [SerializeField] RectTransform legend;
        [Tooltip("İşaretler kutusunun sağ üstündeki “TEHDİT n/m”.")]
        [SerializeField] TMP_Text legendTier;
        [Tooltip("Üretilmiş haritanın çizimi (anahtar 1).")]
        [SerializeField] GeneratedMapRenderer generated;
        [Tooltip("S-07 fişi: üretilmiş haritada yerleşimin karargâhta seçtiği yere (GeneratedMapLayout.ShelterPoint) taşınır.")]
        [SerializeField] RectTransform shelterSlip;

        WorldMap map;
        Vector2? sceneShelterSlip, sceneLegend;
        Vector2 sceneLegendPivot;

        readonly List<Vector2> curve = new List<Vector2>(3);
        string hovered;
        LiberationMapState state;

        public event Action<string> RegionClicked;
        public LiberationMapState State => state;
        public IReadOnlyList<LiberationRegionMarks> Regions => regions;
        /// <summary>Çizilen üretilmiş harita; dünya haritasında null.</summary>
        public WorldMap Map => map;
        /// <summary>Üretilmiş haritanın çizim geometrisi; dünya haritasında null.</summary>
        public GeneratedMapGeometry Geometry => map != null && generated != null ? generated.Geometry : null;
        /// <summary>Üretilmiş haritanın yerleşimi (etiket, damga, cephe bloğu, ekip); dünya haritasında null.</summary>
        public GeneratedMapLayout Layout => map != null && generated != null ? generated.Layout : null;
        /// <summary>Sığınağın (S-07) harita noktası.</summary>
        public Vector2 ShelterPoint => Layout != null ? Layout.ShelterPoint : Geometry != null ? Geometry.ShelterPoint : shelterPoint;

        /// <summary>
        /// Harekâtın haritası (<c>Simulation.Map</c>): üretilmiş haritayı bir kez kurar (aynı harita için bir şey yapmaz), null
        /// ise sahnedeki dünya haritasına döner. Bağlayıcı her yenilemede çağırır.
        /// </summary>
        public void SetMap(WorldMap value)
        {
            if (value == map) return;
            map = value;
            if (generated == null) return;
            ApplySmallTextScale();
            // Lejant önce sahnedeki yerine: yerleşim sahnedeki yeri tercih eder, köşeyi o seçer
            if (legend != null && sceneLegend != null) { legend.pivot = sceneLegendPivot; legend.anchoredPosition = sceneLegend.Value; }
            generated.Apply(value, regions, LegendRectBothLanguages, PixelsPerMeter, ShelterSize, LegendWordEm(), PawnEye());
            if (value != null && state != null) generated.SetFrontier(state);
            legendChecked = value == null;
            LayoutVersion++;
            PlaceLegendAndShelter(value);
        }

        /// <summary>Yerleşim her yeniden hesaplandığında artar (figürü yerleştiren bağlayıcı izler).</summary>
        public int LayoutVersion { get; private set; }
        bool legendChecked = true;

        /// <summary>
        /// Sahne yüklenirken harita uygulanırsa lejantın yazıları henüz kurulmamış olabilir (kutu küçük ölçülür, yerleşim lejantın
        /// altına işaret koyar). Lejant görünür olduğu ilk karede iki dilde yeniden ölçülür; yerleşimin kutusundan büyükse yerleşim
        /// yeniden hesaplanır (geometri ve çizgiler aynı kalır).
        /// Ek 4 · E4 1d: lejant köşesinin ölçeğiyle (<see cref="GeneratedMapLayout.LegendScale"/>) durur; iki boy da taban ölçeğe
        /// indirilip karşılaştırılır (yoksa büyük köşedeki lejant her denetimde "büyük" ölçülür, ölçek döngüye girer). Yeniden
        /// yerleşimden önce lejant taban ölçeğine ve sahnedeki yerine döner.
        /// </summary>
        void LateUpdate()
        {
            if (legendChecked || map == null || generated == null || generated.Layout == null) return;
            if (legend == null) { legendChecked = true; return; }
            if (!legend.gameObject.activeInHierarchy) return;
            legendChecked = true;
            float baseScale = LegendBaseScale, now = Mathf.Abs(legend.localScale.x), placed = generated.Layout.LegendScale;
            var measured = LegendRectBothLanguages().size * (baseScale / Mathf.Max(1e-6f, now));
            var used = generated.Layout.Legend.size * (baseScale / Mathf.Max(1e-6f, placed));
            if (measured.x <= used.x + 1 && measured.y <= used.y + 1) return;
            SetUniformScale(legend, baseScale);
            if (sceneLegend != null) { legend.pivot = sceneLegendPivot; legend.anchoredPosition = sceneLegend.Value; }
            generated.Relayout(regions, LegendRectBothLanguages, PixelsPerMeter, ShelterSize, LegendWordEm(), PawnEye());
            LayoutVersion++;
            PlaceLegendAndShelter(map);
        }

        /// <summary>Lejantın taban ölçeği (<c>map.smallText.legendScale</c>); köşe ölçeği bunun üstüne gelir.</summary>
        float LegendBaseScale
        {
            get
            {
                var t = SiginakTheme.Active;
                float s = t != null ? t.NumberOf("map.smallText.legendScale", 1) : 1;
                return s > 0 ? s : 1;
            }
        }

        /// <summary>
        /// Ek 4 · E4 1d: lejantın en küçük sözcüğünün taban ölçekteki em'i (harita pikseli): yazıların puntosu × dünya ölçeği × m başına
        /// harita pikseli, lejantın şimdiki ölçeğinden taban ölçeğe indirilmiş (punto taramasının ve testlerin ölçüsü). Lejant yoksa 0
        /// (köşe ölçeği yok).
        /// </summary>
        public float LegendWordEm()
        {
            if (legend == null || frame == null) return 0;
            float min = float.MaxValue;
            foreach (var x in legend.GetComponentsInChildren<TMP_Text>(true))
                min = Mathf.Min(min, x.fontSize * Mathf.Abs(x.transform.lossyScale.y));
            if (min == float.MaxValue) return 0;
            return min * PixelsPerMeter / Mathf.Max(1e-6f, Mathf.Abs(legend.localScale.y)) * LegendBaseScale;
        }

        /// <summary>S-07 fişinin harita pikseli boyu (ölçeğiyle; yerleşim bu kutuyu ayırır).</summary>
        Vector2 ShelterSize => shelterSlip != null ? Vector2.Scale(shelterSlip.rect.size, (Vector2)shelterSlip.localScale) : default;

        /// <summary>
        /// Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 1; cevap 17): K1 kamerasının (<c>cameras.K1.pos</c>, dünya m) haritadaki dik
        /// izdüşümü (x, y; harita pikseli) ve haritadan yüksekliği (z; harita pikseli). Yerleşim S-07'yi figürün piyonlarının bu gözden
        /// örttüğü yere koymaz (<see cref="GeneratedMapLayout.PawnShadow"/>). Kamera haritanın altındaysa ya da token yoksa sıfır (kural kapalı).
        /// </summary>
        Vector3 PawnEye()
        {
            var t = SiginakTheme.Active;
            if (t == null || frame == null) return default;
            var eye = new Vector3(t.NumberOf("cameras.K1.pos[0]"), t.NumberOf("cameras.K1.pos[1]"), t.NumberOf("cameras.K1.pos[2]"));
            float height = MapPlane.GetDistanceToPoint(eye) * PixelsPerMeter;
            if (height <= 0) return default;
            var p = WorldToMap(eye);
            return new Vector3(p.x, p.y, height);
        }

        void Awake() => ApplySmallTextScale();

        /// <summary>
        /// Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 3: haritanın küçük yazıları harita pozunda ≥ 14 px): lejant bütün olarak
        /// ölçeklenir (yazı, kutu, simgeler, paylar; <c>map.smallText.legendScale</c>); S-07 fişinin yazısı büyür, kutusu aynı kalır
        /// (<c>map.smallText.shelterTextPx</c>; kutu büyüyünce karargâhın yerleşimi bozuluyordu, adim_4s.md). Sahne aynı değerleri
        /// taşır (punto taraması kaydedilmiş sahneyi okur); aynı değer yeniden yazılmaz (Edit modda sahne kirlenmez).
        /// </summary>
        void ApplySmallTextScale()
        {
            var t = SiginakTheme.Active;
            if (t == null) return;
            SetUniformScale(legend, t.NumberOf("map.smallText.legendScale", 1));
            if (shelterSlip != null)
            {
                float px = t.NumberOf("map.smallText.shelterTextPx", 27);
                foreach (var text in shelterSlip.GetComponentsInChildren<TMP_Text>(true))
                    if (!Mathf.Approximately(text.fontSize, px)) text.fontSize = px;
            }
        }

        static void SetUniformScale(Transform tr, float s)
        {
            if (tr == null || s <= 0) return;
            var v = new Vector3(s, s, 1);
            if ((tr.localScale - v).sqrMagnitude > 1e-12f) tr.localScale = v;
        }

        void PlaceLegendAndShelter(WorldMap value)
        {
            // Lejant: üretilmiş haritada yerleşimin seçtiği köşe (altında en az kara); sağ köşede sağ kenarından tutulur ki
            // İngilizcede genişleyen kutu kâğıttan taşmasın. Dönüşte sahnedeki yer ve pivot.
            // Ek 4 · E4 1d: köşenin ölçeği (arka köşede büyük; SetMap ve LateUpdate lejantı önce taban ölçeğe döndürür)
            if (legend != null)
            {
                var place = generated.Layout != null ? generated.Layout.Legend : default;
                if (value != null && place.width > 0)
                {
                    if (sceneLegend == null) { sceneLegend = legend.anchoredPosition; sceneLegendPivot = legend.pivot; }
                    SetUniformScale(legend, generated.Layout.LegendScale);
                    var now = LegendRect;
                    // Sağ yarıdaki köşe sağ kenarından tutulur
                    bool right = place.center.x > MapProjection.DesignWidth * 0.5f;
                    var target = new Vector2(right ? place.xMax - now.width : place.xMin, place.yMin);
                    legend.anchoredPosition += new Vector2(target.x - now.xMin, -(target.y - now.yMin));
                    if (right)
                    {
                        // Pivot sağ üst: yer değişmeden pivotu kaydır (genişlik dile göre değişince sağ kenar sabit kalır).
                        // Ek 4 · E3 4s / E4 1d: lejant ölçekli (taban × köşe); pivotun kayması ebeveyn biriminde × ölçek
                        var size = legend.rect.size;
                        var pivot = new Vector2(1, legend.pivot.y);
                        legend.anchoredPosition += new Vector2((pivot.x - legend.pivot.x) * size.x * legend.localScale.x, 0);
                        legend.pivot = pivot;
                    }
                }
                else if (sceneLegend != null) sceneLegend = null;
            }
            if (shelterSlip == null) return;
            if (value != null)
            {
                if (sceneShelterSlip == null) sceneShelterSlip = shelterSlip.anchoredPosition;
                var p = ShelterPoint;
                shelterSlip.anchoredPosition = new Vector2(p.x, -p.y);
            }
            else if (sceneShelterSlip != null)
            {
                shelterSlip.anchoredPosition = sceneShelterSlip.Value;
                sceneShelterSlip = null;
            }
        }
        public void Configure(RectTransform designFrame, LiberationRegionMarks[] marks, Anchor[] anchors, Vector2 shelter,
            UILineGraphic redString, UILineGraphic redStringShadow, RectTransform legendBox)
        {
            frame = designFrame; regions = marks; teamAnchors = anchors; shelterPoint = shelter;
            stringLine = redString; stringShadow = redStringShadow; legend = legendBox;
        }

        /// <summary>
        /// Lejantın iki dildeki en geniş hâli (harita pikseli, şimdiki yerinde): sabit yazılar (<see cref="DeskLocText"/>) geçici
        /// olarak her dile çevrilip kutu yeniden ölçülür, sonra yazılar geri konur. Dil ayarına dokunmaz.
        /// </summary>
        public Rect LegendRectBothLanguages()
        {
            if (legend == null) return default;
            var texts = legend.GetComponentsInChildren<DeskLocText>(true);
            var tmps = new TMP_Text[texts.Length];
            var saved = new string[texts.Length];
            for (int i = 0; i < texts.Length; i++) { tmps[i] = texts[i].GetComponent<TMP_Text>(); saved[i] = tmps[i].text; }
            Rect best = LegendRect;
            foreach (var lang in Corrigible.Core.Loc.Languages)
            {
                for (int i = 0; i < texts.Length; i++)
                {
                    string source = string.IsNullOrEmpty(texts[i].Source) ? saved[i] : texts[i].Source;
                    tmps[i].text = DeskLoc.Instance.In(source, lang);
                }
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(legend);
                var r = LegendRect;
                best = Rect.MinMaxRect(best.xMin, best.yMin, Mathf.Max(best.xMax, r.xMax), Mathf.Max(best.yMax, r.yMax));
            }
            for (int i = 0; i < texts.Length; i++) tmps[i].text = saved[i];
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(legend);
            return best;
        }

        /// <summary>Lejantın harita dikdörtgeni (sol üst orijin).</summary>
        public Rect LegendRect
        {
            get
            {
                if (legend == null) return default;
                var corners = new Vector3[4];
                legend.GetWorldCorners(corners);
                Vector2 a = WorldToMap(corners[0]), b = WorldToMap(corners[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
        }

        void OnEnable()
        {
            foreach (var r in regions)
            {
                if (r == null || r.Hit == null) continue;
                r.Hit.Clicked += Clicked;
                r.Hit.Hovered += Hovered;
            }
        }

        void OnDisable()
        {
            foreach (var r in regions)
            {
                if (r == null || r.Hit == null) continue;
                r.Hit.Clicked -= Clicked;
                r.Hit.Hovered -= Hovered;
            }
            SetHovered(null);
        }

        /// <summary>Girdi kilidi (modal, baskın); bağlayıcı kurar.</summary>
        public Func<bool> Blocked;

        void Clicked(string id)
        {
            if (Blocked != null && Blocked()) return;
            RegionClicked?.Invoke(id);
        }

        void Hovered(string id, bool on)
        {
            if (on && Blocked != null && Blocked()) return;
            SetHovered(on ? id : hovered == id ? null : hovered);
        }

        public void SetHovered(string id)
        {
            if (hovered == id) return;
            hovered = id;
            foreach (var r in regions) if (r != null) r.SetHovered(r.RegionId == id);
        }

        public void Bind(LiberationMapState s)
        {
            state = s;
            foreach (var r in regions) if (r != null) r.Bind(s?.Find(r.RegionId));
            if (map != null && generated != null) generated.SetFrontier(s);
            if (legendTier != null && s != null) legendTier.text = Corrigible.Core.Loc.F("TEHDİT {0}/{1}", s.Tier, s.MaxTier);
        }

        public LiberationRegionMarks Marks(string id)
        {
            foreach (var r in regions) if (r != null && r.RegionId == id) return r;
            return null;
        }

        // ---------- Harita ↔ dünya ----------

        public Vector3 MapToWorld(Vector2 p)
        {
            var r = frame.rect;
            return frame.TransformPoint(new Vector3(r.xMin + p.x, r.yMax - p.y, 0));
        }

        public Vector2 WorldToMap(Vector3 world)
        {
            var r = frame.rect;
            var local = frame.InverseTransformPoint(world);
            return new Vector2(local.x - r.xMin, r.yMax - local.y);
        }

        /// <summary>Haritanın dünyadaki dönüşü (fişler aynı düzlemde yatar).</summary>
        public Quaternion MapRotation => frame.rotation;

        /// <summary>Haritanın düzlemi (normal yukarı, kâğıdın görünen yüzü).</summary>
        public Plane MapPlane => new Plane(-frame.forward, frame.position);

        /// <summary>Haritadaki bir metre kaç harita pikseli (masada 1600 px/m).</summary>
        public float PixelsPerMeter => 1f / Mathf.Max(1e-6f, frame.lossyScale.x);

        /// <summary>Dünya noktasının altındaki bölge (deniz ve delikler hariç); yoksa null.</summary>
        public string RegionAt(Vector3 world)
        {
            var p = WorldToMap(world);
            foreach (var r in regions)
                if (r != null && r.Hit != null && r.gameObject.activeInHierarchy && r.Hit.ContainsMapPoint(p)) return r.RegionId;
            return null;
        }

        /// <summary>
        /// Ekip noktası: üretilmiş haritada yerleşimin hesapladığı nokta (<see cref="GeneratedMapLayout"/>); dünya haritasında bölge
        /// verisi <c>teamAnchor</c>, yoksa etiket + (0, 110).
        /// </summary>
        public Vector2 TeamAnchor(string id)
        {
            var g = Geometry;
            if (g != null)
            {
                var place = generated.Layout?.Of(id);
                if (place != null) return place.Team;
                return id != null && g.TeamAnchors.TryGetValue(id, out var a) ? a : ShelterPoint;
            }
            foreach (var a in teamAnchors) if (a.id == id) return a.point;
            var m = Marks(id);
            return m != null ? m.LabelPoint + SiginakTheme.Active.Vector2Of("space.teamFigure.anchorOffsetMapPx") : shelterPoint;
        }

        /// <summary>
        /// Ek 4 · E3 4s düzeltmesi (doğrulayıcı bulgusu 4): yaralı etiketinin yatay kayması (harita pikseli). Etiket yerleşime girmez
        /// (figür S-07'deyken açılır); figürün altında ortada durur, ama orada bir bölgenin adını, başka bir bölgenin yüzdesini, ADAY'ını,
        /// ÖZGÜR damgasını, ✓✓✓'sini, S-07'yi ya da lejantı örtüyorsa çeyrek etiket boyu adımlarla sağa ya da sola kayar (0, ±¼ … ±1): en
        /// az örtülen yer (adlar üç kat ağır), eşitlikte ortaya yakın olan. Kâğıttan taşan yer denenmez. Yerleşim yoksa (sahnedeki dünya
        /// haritası) 0.
        /// <paramref name="own"/>: figürün bölgesi (karargâh; yüzdesi ve ADAY'ı hiç görünmez). <paramref name="tag"/>: kaymasız etiket.
        /// </summary>
        public float InjuredTagShift(string own, Rect tag)
        {
            var layout = Layout;
            if (layout == null || tag.width <= 0) return 0;
            float step = tag.width * 0.25f, best = 0, bestCost = float.MaxValue;
            foreach (float k in new[] { 0f, 1f, -1f, 2f, -2f, 3f, -3f, 4f, -4f })
            {
                var r = new Rect(tag.x + k * step, tag.y, tag.width, tag.height);
                if (r.xMin < 0 || r.xMax > MapProjection.DesignWidth) continue;
                float cost = InjuredTagCover(layout, own, r);
                if (cost < bestCost - 0.5f) { bestCost = cost; best = k * step; }
            }
            return best;
        }

        /// <summary>
        /// Etiket dikdörtgeninin örttüğü işaret alanı (harita px²; adlar × 3; <see cref="InjuredTagShift"/>'in ölçüsü, testler de
        /// kullanır). Karargâhın (figürün bölgesi) yüzdesi, ADAY'ı, damgası ve ✓✓✓'si sayılmaz: figür orada beklerken görünmezler ya da
        /// figürün kendi bölgesinin işaretleridir; adı sayılır.
        /// </summary>
        public static float InjuredTagCover(GeneratedMapLayout layout, string own, Rect r)
        {
            float cost = 0;
            foreach (var b in layout.Boxes)
            {
                float weight = b.Kind switch
                {
                    GeneratedMapLayout.Kind.Label => 3,
                    GeneratedMapLayout.Kind.Shelter or GeneratedMapLayout.Kind.Legend => 1,
                    GeneratedMapLayout.Kind.Percent or GeneratedMapLayout.Kind.Candidate or GeneratedMapLayout.Kind.Stamp
                        or GeneratedMapLayout.Kind.Ticks => b.Region != own ? 1 : 0,
                    _ => 0,
                };
                if (weight <= 0) continue;
                float w = Mathf.Min(r.xMax, b.Rect.xMax) - Mathf.Max(r.xMin, b.Rect.xMin), h = Mathf.Min(r.yMax, b.Rect.yMax) - Mathf.Max(r.yMin, b.Rect.yMin);
                if (w > 0 && h > 0) cost += weight * w * h;
            }
            return cost;
        }

        /// <summary>
        /// Figürün durduğu nokta: bölgesinin ekip noktası. Yaralı ekibin bölgesi sığınak bölgesidir (Batı Avrupa, S-07);
        /// figür orada karada durur, ilk cephede cepheyle aynı yer.
        /// </summary>
        public Vector2 TeamPoint(TeamFigureState team) => TeamAnchor(team.Region);

        // ---------- Kırmızı ip (S2: fişin iğnesinden bölgenin iğnesine yay, 3 noktalı eğri) ----------

        /// <summary>İpin hangi ucu ekran katmanındaki bir kâğıdın iğnesinde (görev fişi, operasyon raporu).</summary>
        public enum StringScreenEnd { None, From, To }

        /// <summary>
        /// Ekran katmanına bağlı ucun göze doğru kalkması (bakış ışınının harita düzleminden göze kesri). Harekâtın kamerasında
        /// iğne harita kâğıdının üst kenarının ötesinde, sayaç rayının hizasındadır; 0,25 ipi orada düzlemin ≈ 0,4 m üstüne
        /// kaldırır (ray düzlemin ≈ 0,2 m üstünde biter). Ekrandaki çizgi değişmez.
        /// </summary>
        const float StringLift = 0.25f;
        /// <summary>Kalkma bölge ucundan bu kadar harita pikselinde tama çıkar: iğnenin ve ekip figürünün yanında ip düzlemde kalır.</summary>
        const float StringLiftRampPx = 60;

        /// <summary>
        /// İpi çizer. <paramref name="drawn"/> &lt; 1 ise yalnız bölge ucundan o kadarı (iplik bölgeden çekilir / sarılır).
        /// <paramref name="screenEnd"/> ekran katmanındaki uçtur: o uç <paramref name="eye"/>'a doğru kalkar
        /// (<see cref="UILineGraphic.SetLift"/>), ip sayaç rayının ve masadaki gövdelerin önünden iğneye ulaşır. Harita tuvalinin
        /// maskesi ipi kesmez (sahnede maskelenmez), ip kâğıdın kenarından çıkabilir.
        /// </summary>
        public void SetString(bool on, Vector2 from = default, Vector2 to = default, float drawn = 1,
            StringScreenEnd screenEnd = StringScreenEnd.None, Camera eye = null)
        {
            on &= drawn > 0;
            stringLine.gameObject.SetActive(on);
            stringShadow.gameObject.SetActive(on);
            if (!on) return;
            var mid = (from + to) * 0.5f;
            // İp adların ve damgaların altından sarkar: kontrol noktası kiriş ortasının 30–40 px altında (haritada y artar)
            float sag = Mathf.Clamp(Vector2.Distance(from, to) * 0.05f, 30, 40);
            Vector2 p0 = to, p1 = mid + new Vector2(0, sag), p2 = from;
            if (drawn < 1)
            {
                // de Casteljau: bölge ucundan başlayan alt eğri
                var q1 = Vector2.Lerp(p0, p1, drawn);
                var q2 = Vector2.Lerp(q1, Vector2.Lerp(p1, p2, drawn), drawn);
                p1 = q1; p2 = q2;
            }
            curve.Clear();
            curve.Add(p2); curve.Add(p1); curve.Add(p0);
            stringLine.Curve = LineCurve.Quadratic;
            stringLine.SetPointsTopLeft(curve, Vector2.zero);
            var offset = SiginakTheme.Active.Vector2Of("space.stringShadowPx");
            if (offset == Vector2.zero) offset = new Vector2(2, 3);
            for (int i = 0; i < curve.Count; i++) curve[i] += offset;
            stringShadow.Curve = LineCurve.Quadratic;
            stringShadow.SetPointsTopLeft(curve, Vector2.zero);
            // Kalkma bütün kirişe göre (yarım çizilen ip de son yerinde görünür); ortografik kamerada ışın tek yönlü, kalkmaz
            if (screenEnd != StringScreenEnd.None && eye != null && !eye.orthographic)
            {
                Vector2 tip = screenEnd == StringScreenEnd.From ? from : to, root = screenEnd == StringScreenEnd.From ? to : from;
                var eyeWorld = eye.transform.position;
                stringLine.SetLift(eyeWorld, root, tip, Vector2.zero, StringLift, StringLiftRampPx);
                stringShadow.SetLift(eyeWorld, root + offset, tip + offset, Vector2.zero, StringLift, StringLiftRampPx);
            }
            else
            {
                stringLine.ClearLift();
                stringShadow.ClearLift();
            }
        }

        // ---------- K3 dizisi ----------

        /// <summary>Özgürleşen bölge: damga ve silinme.</summary>
        public void PlayFreed(string id, float delay) => Marks(id)?.AnimateFreed(delay);

        /// <summary>Adaylar 0,12 s arayla ADAY damgasıyla işaretlenir (0,3 s).</summary>
        public float PlayCandidates(IList<string> ids, float delay)
        {
            var t = SiginakTheme.Active;
            float step = t.NumberOf("motion.candidateStepS", 0.12f), draw = t.NumberOf("motion.candidateDrawS", 0.3f);
            for (int i = 0; i < ids.Count; i++) Marks(ids[i])?.AnimateArrival(delay + i * step, draw);
            return delay + Mathf.Max(0, ids.Count - 1) * step + draw;
        }

        /// <summary>Yeni cephe ya da açılan fiş: bölgeye iğne düşer (motion.pinDropS, 0,12 s).</summary>
        /// <summary>Karşı saldırı: bölgenin yeniden işgal edilen sektörüne ✕ çizilir, YENİDEN İŞGAL damgası iner.</summary>
        public void PlayCounterattack(string id, float delay) => Marks(id)?.AnimateCounterattack(delay);

        /// <summary>Operasyon raporu (S7): geri alınan sektörün işareti maviye döner.</summary>
        public void PlayRetaken(string id, int sector, float delay) => Marks(id)?.AnimateRetaken(sector, delay);

        /// <summary>Raporun karşı saldırı kutusu: ✕ iki kez yanıp söner.</summary>
        public void BlinkCounterattack(string id) => Marks(id)?.BlinkReoccupied();

        public void PlayPinDrop(string id, float delay = 0) => Marks(id)?.AnimateArrival(delay, SiginakTheme.Active.NumberOf("motion.pinDropS", 0.12f));
    }
}
