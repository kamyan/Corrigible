using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Corrigible.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = Corrigible.Desk.GeneratedMapLayout.Kind;
using Box = Corrigible.Desk.GeneratedMapLayout.Box;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Üretilmiş haritanın otomatik yerleşimi (C4; tasarım §6, §11): 200 tohumda (Ek 4 · E4 1: iki yarı), iki dilde ayrı ayrı ölçülen adlarla hiçbir
    /// kutu aynı anda görünebileceği bir kutuyla çakışmaz, her ekip noktası kendi bölgesinin içindedir, bütün kutular harita
    /// alanındadır ve punto alt sınırın altına inmez (Rev6 A3 · S33: 42; K1'de haritanın uzak kenarında adın yatay em'i ≥ 14 px,
    /// sahnedeki ölçümü <c>Rev6MapLabelK1Tests</c>). Karargâh (oyuncunun ilk ekranı): S-07 karargâhın karasında; cephe bloğu
    /// başka bölgenin karasında, şerit kendi konturunun üstünde ve ad (iki dilde) karadan taşan karargâh oranı sınırlı. Ölçüm
    /// sahnedeki etiketin TMP'siyle yapılır (sahne eklemeli açılır, kaydedilmeden kapanır). Görünürlük kuralı burada yerleşimden
    /// bağımsız, durumlar üzerinden yeniden kurulur.
    /// </summary>
    public sealed class GeneratedMapLayoutTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";

        Scene scene;
        LiberationMapLayer layer;
        GeneratedMapLayout.Metrics metrics;
        GeneratedMapLayout.Measure measure;

        [OneTimeSetUp]
        public void OpenScene()
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            layer = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LiberationMapLayer>(true)).Single();
            // Oyundaki ölçüler: harita uygulanınca lejantın kablo satırı açılır, ölçüler ve lejant kutusu yerleşime girer
            layer.SetMap(WorldMap.Generate(79));
            metrics = layer.Layout.Sizes;
            measure = GeneratedMapRenderer.MeasureWith(layer.Regions);
        }

        [OneTimeTearDown]
        public void CloseScene()
        {
            if (layer != null) layer.SetMap(null);
            if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        enum St { Occupied, Candidate, Free, Front }

        /// <summary>Durumda kutu görünür mü (LiberationRegionMarks.Bind ve LiberationMapBuilder.Team'e göre).</summary>
        static bool Visible(Kind k, string region, St st, string team)
        {
            switch (k)
            {
                case Kind.Label: return true;
                case Kind.Percent: return st == St.Occupied || st == St.Candidate;
                case Kind.Candidate: return st == St.Candidate;
                case Kind.Ticks: case Kind.Stamp: return st == St.Free;
                case Kind.FrontStrip: case Kind.FrontFields: case Kind.FrontReoccupied: case Kind.FrontPin: return st == St.Front;
                case Kind.Team: return team == region;
                default: return true;
            }
        }

        /// <summary>Bölgenin olası durumları: cephe açık ya da özgürleşmiş; karargâh ilk cepheden sonra hep özgür.</summary>
        static IEnumerable<St> States(string region, string front, string hq)
        {
            if (region == front) { yield return St.Front; yield return St.Free; yield break; }
            if (region == hq) { yield return St.Free; yield break; }
            yield return St.Occupied; yield return St.Candidate; yield return St.Free;
        }

        /// <summary>
        /// İki kutu bir oyun anında birlikte görünebilir mi? Cephe her bölge olabilir; figür cephede ya da karargâhta durur.
        /// Tasarım gereği yan yana duranlar (ad ile altı, ad ile cephe raptiyesi, yüzde ile ADAY) ve figürün kablo raptiyesinin
        /// üstünde durması sayılmaz.
        /// </summary>
        static bool CanCoexist(in Box a, in Box b, string hq, IEnumerable<string> ids)
        {
            // Karargâh hiç işgal/aday olmaz: yüzdesi ve ADAY'ı hiç görünmez
            if (a.Region == hq && (a.Kind == Kind.Percent || a.Kind == Kind.Candidate) || b.Region == hq && (b.Kind == Kind.Percent || b.Kind == Kind.Candidate)) return false;
            if (a.Region == null || b.Region == null)
            {
                if (a.Region == null && b.Region == null) return false;
                var f = a.Region == null ? a : b;
                var o = a.Region == null ? b : a;
                return !(f.Kind == Kind.CablePin && o.Kind == Kind.Team);
            }
            if (a.Region == b.Region && Stacked(a.Kind, b.Kind)) return false;
            foreach (var front in ids)
                foreach (var team in new[] { front, hq }.Distinct())
                    foreach (var sa in States(a.Region, front, hq))
                        foreach (var sb in a.Region == b.Region ? new[] { sa } : States(b.Region, front, hq))
                            if (Visible(a.Kind, a.Region, sa, team) && Visible(b.Kind, b.Region, sb, team)) return true;
            return false;
        }

        static bool Stacked(Kind x, Kind y)
        {
            bool Under(Kind k) => k == Kind.Percent || k == Kind.Candidate || k == Kind.Ticks;
            return x == Kind.Label && (Under(y) || y == Kind.FrontPin) || y == Kind.Label && (Under(x) || x == Kind.FrontPin)
                || x == Kind.Percent && y == Kind.Candidate || x == Kind.Candidate && y == Kind.Percent;
        }

        /// <summary>Kutunun kendi bölgesinde ve başka bölgenin karasında kalan payı (6 px ızgara, 4 px içe; kesin halkalarla).</summary>
        static (float own, float foreign) Own(GeneratedMapGeometry g, Rect r, string id)
        {
            int own = 0, foreign = 0, n = 0;
            for (float y = r.yMin + 4; y <= r.yMax - 4; y += 6)
                for (float x = r.xMin + 4; x <= r.xMax - 4; x += 6)
                {
                    n++;
                    var q = g.RegionAt(new Vector2(x, y));
                    if (q == id) own++;
                    else if (q != null) foreign++;
                }
            return n == 0 ? (1f, 0f) : (own / (float)n, foreign / (float)n);
        }

        static float EllipseOwn(GeneratedMapGeometry g, Vector2 c, Vector2 radii, string id)
        {
            int own = 0, n = 0;
            for (int iy = -2; iy <= 2; iy++)
                for (int ix = -3; ix <= 3; ix++)
                {
                    float u = ix / 3f, v = iy / 2f;
                    if (u * u + v * v > 1.0001f) continue;
                    n++;
                    if (g.RegionAt(c + new Vector2(u * radii.x, v * radii.y)) == id) own++;
                }
            return own / (float)n;
        }

        /// <summary>Kutu <paramref name="pad"/> kadar büyütülünce dört köşesi ve dört kenar ortası bölgede mi (kesin halkalarla)?</summary>
        static bool PaddedInside(GeneratedMapGeometry g, Rect r, float pad, string id)
        {
            float x0 = r.xMin - pad, x1 = r.xMax + pad, y0 = r.yMin - pad, y1 = r.yMax + pad, xm = (x0 + x1) * 0.5f, ym = (y0 + y1) * 0.5f;
            return new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(xm, y0), new Vector2(xm, y1), new Vector2(x0, ym), new Vector2(x1, ym) }
                .All(q => g.RegionAt(q) == id);
        }

        /// <summary>Bölgeden kara komşularına giden aday oklarının çizgileri (gövde ve başın iki kanadı; SetFrontier ile aynı).</summary>
        static IEnumerable<(Vector2 from, Vector2 to)> ArrowsOf(GeneratedMapGeometry g, WorldMap map, string id, GeneratedMapLayout.Metrics m)
        {
            foreach (var l in map.Links)
            {
                if (l.Cable) continue;
                string other = l.A == id ? l.B : l.B == id ? l.A : null;
                if (other == null) continue;
                var edge = g.MiddleEdge(id, other, out int fromCell, out int toCell);
                if (edge == null) continue;
                var mid = g.EdgeMiddle(edge.V1, edge.V2);
                var d = (GeneratedMapGeometry.Center(map.Cells[toCell]) - GeneratedMapGeometry.Center(map.Cells[fromCell])).normalized;
                var normal = new Vector2(-d.y, d.x);
                var tip = mid + d * (m.FrontierLength * 0.5f);
                yield return (mid - d * (m.FrontierLength * 0.5f), tip);
                yield return (tip - d * m.FrontierHead + normal * m.FrontierHead * 0.7f, tip);
                yield return (tip - d * m.FrontierHead - normal * m.FrontierHead * 0.7f, tip);
            }
        }

        /// <summary>Doğru parçası dikdörtgene değiyor mu (örnekleme, 2 px)?</summary>
        static bool SegmentHits(Vector2 a, Vector2 b, Rect r)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, b) / 2));
            for (int i = 0; i <= n; i++) if (r.Contains(Vector2.Lerp(a, b, i / (float)n))) return true;
            return false;
        }

        static bool Overlap(Rect a, Rect b) => a.xMin < b.xMax - 0.5f && b.xMin < a.xMax - 0.5f && a.yMin < b.yMax - 0.5f && b.yMin < a.yMax - 0.5f;

        /// <summary>
        /// Ek 4 · E4 1 (T1; S62, S63): eski <c>HundredSeeds_…</c> 200 tohuma çıktı (CLI zaman aşımına düşmesin diye iki yarı). Her tohumda
        /// yerleşim temiz, kurala göre çakışma yok, zorla konan bölge yok (<see cref="GeneratedMapLayout.Dropped"/>), 12 yerleşim, punto ≥ 42.
        /// Okunurluk sayaçlarının sınırları yeni yerleşimle (seyreltme, 3 sütunlu ve köşeye göre ölçeklenen lejant, ADAY 30, YENİDEN İŞGAL
        /// 31,5) yeniden tabanlandı: iki yarının büyük ölçümü × 1,25 yukarı yuvarlanır ve planın tavanını (cephe %18, figür %8) aşmaz.
        /// Ek 4 · E4 1H (geliştiricinin cevabı 15: SORU-H1 (b) + kural 16): ADAY ve YENİDEN İŞGAL y'ye bağlı puntoda, karargâhın
        /// komşusu karargâhtan önce gevşer; planın tavanları serttir (ad karadan taşan %11, baştan yerleştirme yarıda ≤ 4100, karargâhın
        /// cephesi &lt; %5, şeridi &lt; %8, figürü &lt; %12; SORU-H1'in geçici sınırları ve bayrağı kalktı). Damga puntolarının aralığı ve süre
        /// günlüğe (assert değil). Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 1): S-07 K1'in haritasında (tohum 79) hiç, öbür tohumlarda
        /// en çok %5 (1H düzeltmeleri 2: piyon kuralı karargâhın adını oynatmaz; önce %1) karargâh figürünün K1'deki piyon gölgesinde
        /// (<see cref="GeneratedMapLayout.BehindPawns"/>); figürün yanında kıyıda
        /// duran S-07 (<see cref="GeneratedMapLayout.ShelterCoastOwn"/>) en çok %3 (1H düzeltmeleri 2; önce %2); doğrulayıcının ölçütü (S-07 figür kutusunun ≤ 60 px
        /// gerisinde, x'te örtüşen) ve S-07'si figürün yanında olan harita sayısı günlüğe.
        /// </summary>
        [Category("Uzun")]
        [TestCase(1u, 100u)]
        [TestCase(101u, 200u)]
        public void TwoHundredSeeds_BothLanguages_NoOverlap_TeamsInTheirRegion_EverythingOnTheMap(uint from, uint to) => SeedRange(from, to, true);

        /// <summary>
        /// Ek 4 · E4 1 düzeltmesi (doğrulayıcı bulgusu 4): ayarda kullanılmayan tohumlar (201–300; seyreltme kotası ve cephe düzenleri
        /// 1–200'le seçildi). Bilgi ve gevşek sınır: zorla konan bölge yok, 12 yerleşim, punto ≥ 42; temiz olmayan tohum en çok 2/100
        /// (5 Aralık: 1, tohum 297: tek kullanılabilir lejant köşesi arka köşede × 1,39, in'in figürüne değiyor; Ek 4 · E4 1H, (b) + kural 16:
        /// 2, ek olarak tohum 293: na'nın ADAY'ı ray bandına değiyor; cevap 18 (iii): böyle kalır). Okunurluk sayaçları yalnız günlüğe
        /// (tavanlar 1–200'e göre).
        /// </summary>
        [Test]
        [Category("Uzun")]
        public void UntunedSeeds_201_300_Info() => SeedRange(201, 300, false);

        void SeedRange(uint from, uint to, bool tuned)
        {
            int Seeds = (int)(to - from + 1);
            var unclean = new List<string>();
            var failures = new List<string>();
            var stats = new StringBuilder();
            int restarts = 0, twoLines = 0, stampSmall = 0, regions = 0, labelOut = 0, frontForeign = 0, teamOut = 0;
            int hqFrontForeign = 0, hqStraddle = 0, hqLabelOut = 0, shelterMoved = 0;
            int hqLabelContour = 0, hqTeamOut = 0, hqPinOut = 0, hqStrict = 0, shelterContour = 0, shelterArrow = 0;
            // Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 1): S-07 karargâh figürünün piyon gölgesinde (K1'de örtülür; tohum 79'da hata, öbürleri
            // tavanla), doğrulayıcının ölçütüyle figür kutusunun ≤ 60 px gerisinde, x'te örtüşen (bilgi), figürün yanında (bilgi), kıyıda (tavanla)
            int shelterBehind = 0, shelterBehind60 = 0, shelterBeside = 0, shelterCoastCount = 0;
            var shelterBehindSeeds = new List<uint>();
            var shelterCoastSeeds = new List<uint>();
            Assert.Greater(metrics.PawnEye.z, metrics.PawnTop, "K1'in gözü piyon tepesinin üstünde (piyon gölgesi kuralı açık)");
            var tiers = new Dictionary<float, int>();
            var sides = new Dictionary<LiberationRegionMarks.StripSide, int>();
            double total = 0, worst = 0;
            float minFont = metrics.MinFont;
            Assert.GreaterOrEqual(minFont, 42, "punto alt sınırı (S33: K1'de haritanın uzak kenarında yatay em ≥ 14 px; K2'de ≈ 26 px)");
            var area = new Rect(0, 0, (float)WorldMap.Width, (float)WorldMap.Height);
            // Ek 4 · E3 duzen2 düzeltmesi (doğrulayıcı bulgusu 1): anahtar rayının harita pozunda örttüğü ön bant (space.mapGen.occluderRail)
            // yerleşimin örtücülerinde; lejant hiçbir tohumda bu bandın altında değil (sahnedeki sağ alt köşe bandın üstüne kayar), işaretler
            // de değil (aşağıdaki örtücü savı)
            var theme = SiginakTheme.Active;
            var railBand = new Rect(theme.NumberOf("space.mapGen.occluderRail[0]"), theme.NumberOf("space.mapGen.occluderRail[1]"),
                theme.NumberOf("space.mapGen.occluderRail[2]"), theme.NumberOf("space.mapGen.occluderRail[3]"));
            Assert.Greater(railBand.width * railBand.height, 0, "space.mapGen.occluderRail");
            Assert.IsTrue(metrics.Occluders.Contains(railBand), "ray bandı yerleşimin örtücülerinde");
            int legendHome = 0, legendBack = 0, repairs = 0;
            float legendScaleMin = float.MaxValue, legendScaleMax = 0;
            // Ek 4 · E4 1H: ADAY ve YENİDEN İŞGAL'in satır puntosu (Placement.CandidatePx / ReoccupiedPx): aralık, tabanda ve tavanda olanlar
            float candMin = float.MaxValue, candMax = 0, reoccMin = float.MaxValue, reoccMax = 0;
            int candFloor = 0, candTop = 0, reoccFloor = 0, reoccTop = 0;
            for (uint seed = from; seed <= to; seed++)
            {
                int failuresAtSeed = failures.Count;
                var map = WorldMap.Generate(seed);
                var geometry = GeneratedMapRenderer.BuildGeometry(map);
                var names = GeneratedMapRenderer.Names(map);
                var sw = Stopwatch.StartNew();
                var layout = GeneratedMapLayout.Compute(map, geometry, names, measure, metrics);
                double ms = sw.Elapsed.TotalMilliseconds;
                total += ms; worst = System.Math.Max(worst, ms);
                restarts += layout.Restarts;
                repairs += layout.Repairs;
                if (!layout.Clean) failures.Add($"tohum {seed}: yerleşim temiz değil");
                if (layout.Overlaps().Count > 0) failures.Add($"tohum {seed}: {layout.Overlaps().Count} çakışma");
                if (layout.Dropped.Count > 0) failures.Add($"tohum {seed}: zorla konan {string.Join(", ", layout.Dropped)}");
                legendScaleMin = Mathf.Min(legendScaleMin, layout.LegendScale);
                legendScaleMax = Mathf.Max(legendScaleMax, layout.LegendScale);
                if (layout.Legend.yMin < WorldMap.Height * 0.5f) legendBack++;
                if (Overlap(layout.Legend, railBand)) failures.Add($"tohum {seed}: lejant {layout.Legend} ray bandının {railBand} altında");
                // Sahnedeki yer sol üst köşesinde büyür (E4 1d): x'i sahnedekiyle aynı
                if (Mathf.Abs(layout.Legend.xMin - metrics.Legend.xMin) < 0.5f && layout.Legend.yMax <= railBand.yMin) legendHome++;
                var ids = map.Regions.Select(r => r.Id).ToList();
                Assert.AreEqual(12, layout.Placements.Count, "tohum " + seed);
                var fixedBoxes = layout.Boxes.Where(b => b.Region == null).ToList();
                Assert.IsTrue(fixedBoxes.Any(b => b.Kind == Kind.Shelter), "S-07 listede");
                // S-07 HqCell'e kilitli değil: karargâhın karasında, kutusu sabit listede
                var shelterBox = fixedBoxes.Single(b => b.Kind == Kind.Shelter).Rect;
                Assert.Less(Vector2.Distance(layout.ShelterPoint, shelterBox.center), 0.01f, "tohum " + seed + ": S-07 kutusu yerleşimin noktasında");
                Assert.AreEqual(map.Hq, geometry.RegionAt(layout.ShelterPoint), "tohum " + seed + ": S-07 karargâhta");
                // Ek 4 · E4 1H düzeltmesi: piyon gölgesinden kaçan S-07 son çare figürün yanında kıyıda durabilir (ShelterCoastOwn; başka karaya
                // değmez); öyleyse ayrı sayılır
                var shelterOwn = Own(geometry, shelterBox, map.Hq);
                bool shelterCoast = shelterOwn.own < 0.9f && shelterOwn.foreign == 0 && shelterOwn.own >= GeneratedMapLayout.ShelterCoastOwn - 0.1f
                    && GeneratedMapLayout.Beside(GeneratedMapLayout.TeamRect(layout.Of(map.Hq).Team, metrics), shelterBox, metrics);
                if (shelterCoast) { shelterCoastCount++; shelterCoastSeeds.Add(seed); }
                else Assert.GreaterOrEqual(shelterOwn.own, 0.9f, "tohum " + seed + ": S-07 kutusu karargâhın karasında");
                if (geometry.CellAt(layout.ShelterPoint) != map.HqCell) shelterMoved++;
                // S-07 konturdan payla içeride: kutu 6 px büyütülünce köşeleri ve kenar ortaları da karargâhta
                if (!PaddedInside(geometry, shelterBox, 6, map.Hq)) shelterContour++;
                // S-07 karargâhın komşularına giden aday oklarına değmiyor (karargâh özgür, komşu aday)
                if (ArrowsOf(geometry, map, map.Hq, metrics).Any(a => SegmentHits(a.from, a.to, shelterBox))) shelterArrow++;
                {
                    // Karargâh: cephe bloğu başka bölgenin karasında değil, şerit kendi konturunu kesmiyor; figür tabanı ve raptiye
                    // kendi karasında
                    var hp = layout.Of(map.Hq);
                    GeneratedMapLayout.FrontRects(hp.Label, hp.LabelBox, hp.StripSide, hp.StripOffset, hp.ReoccupiedOffset, hp.PinRight, metrics, out var hs, out var hf, out _, out var hpin);
                    var cs = Own(geometry, hs, map.Hq);
                    if (cs.foreign > 0.2f || Own(geometry, hf, map.Hq).foreign > 0.2f) hqFrontForeign++;
                    if (cs.own > 0.06f && cs.own < 0.94f) hqStraddle++;
                    // Figür tabanı koyu konturun içinde: 6 px büyütülmüş elipsin %90'ı karargâhta (kontur sınırın 5 px içinde)
                    if (EllipseOwn(geometry, hp.Team, metrics.FigureBase * 0.5f + Vector2.one * 6, map.Hq) < 0.9f) hqTeamOut++;
                    // Raptiye başı koyu konturun içinde, arada boşlukla: merkezden 18 px'lik çemberin 16 noktası karargâhta (kontur sınırın 5 px içinde)
                    if (!Enumerable.Range(0, 16).All(k => geometry.RegionAt(hpin.center + new Vector2(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8)) * 18) == map.Hq)) hqPinOut++;
                    if (hp.HqStrict) hqStrict++;
                    var teamBox = GeneratedMapLayout.TeamRect(hp.Team, metrics);
                    if (GeneratedMapLayout.BehindPawns(teamBox, shelterBox, metrics))
                    {
                        shelterBehind++;
                        shelterBehindSeeds.Add(seed);
                        // K1'in haritası (tohum 79) hiç gölgede kalmaz; öbür tohumlar planın tavanıyla (aşağıda)
                        if (seed == 79) failures.Add($"tohum {seed} (K1): S-07 {shelterBox} karargâh figürünün piyon gölgesinde ({GeneratedMapLayout.PawnShadow(hp.Team, metrics)})");
                    }
                    if (GeneratedMapLayout.Beside(teamBox, shelterBox, metrics)) shelterBeside++;
                    if (shelterBox.yMax <= teamBox.yMin && teamBox.yMin - shelterBox.yMax <= 60 && shelterBox.xMin < teamBox.xMax && teamBox.xMin < shelterBox.xMax) shelterBehind60++;
                    // Ad (iki dilin büyüğü, çip dahil) koyu konturdan uzak: kutu 3 px büyütülünce köşeleri ve kenar ortaları karargâhta
                    if (!PaddedInside(geometry, GeneratedMapLayout.LabelRect(hp.Label, hp.LabelBox, metrics), 3, map.Hq)) hqLabelContour++;
                }
                Assert.AreEqual(map.Links.Count(l => l.Cable) * 2, fixedBoxes.Count(b => b.Kind == Kind.CablePin), "kablo raptiyeleri listede");

                foreach (var p in layout.Placements.Values)
                {
                    candMin = Mathf.Min(candMin, p.CandidatePx); candMax = Mathf.Max(candMax, p.CandidatePx);
                    reoccMin = Mathf.Min(reoccMin, p.ReoccupiedPx); reoccMax = Mathf.Max(reoccMax, p.ReoccupiedPx);
                    if (p.CandidatePx <= metrics.CandidateFloorPx + 1e-3f) candFloor++;
                    if (p.CandidatePx >= metrics.CandidatePx - 1e-3f) candTop++;
                    if (p.ReoccupiedPx <= metrics.ReoccupiedFloorPx + 1e-3f) reoccFloor++;
                    if (p.ReoccupiedPx >= metrics.ReoccupiedPx - 1e-3f) reoccTop++;
                    if (p.CandidatePx < metrics.CandidateFloorPx - 1e-3f || p.CandidatePx > metrics.CandidatePx + 1e-3f)
                        failures.Add($"tohum {seed} {p.Id}: ADAY puntosu {p.CandidatePx} [{metrics.CandidateFloorPx}, {metrics.CandidatePx}] dışında");
                    if (p.ReoccupiedPx < metrics.ReoccupiedFloorPx - 1e-3f || p.ReoccupiedPx > metrics.ReoccupiedPx + 1e-3f)
                        failures.Add($"tohum {seed} {p.Id}: YENİDEN İŞGAL puntosu {p.ReoccupiedPx} [{metrics.ReoccupiedFloorPx}, {metrics.ReoccupiedPx}] dışında");
                    tiers[p.FontSize] = tiers.TryGetValue(p.FontSize, out var n) ? n + 1 : 1;
                    sides[p.StripSide] = sides.TryGetValue(p.StripSide, out var s) ? s + 1 : 1;
                    if (p.StampScale < 1) stampSmall++;
                    if (p.FontSize < minFont) failures.Add($"tohum {seed} {p.Id}: punto {p.FontSize} < {minFont}");
                    if (geometry.RegionAt(p.Team) != p.Id) failures.Add($"tohum {seed} {p.Id}: ekip noktası {p.Team} bölgenin dışında ({geometry.RegionAt(p.Team) ?? "deniz"})");
                    if (map.Cells[p.LabelCell].Region != p.Id) failures.Add($"tohum {seed} {p.Id}: etiket hücresi başka bölgenin");
                    // Okunurluk (kesin halkalarla, 6 px ızgara, 4 px içe): ad kendi karasında, cephe bloğu başka bölgenin karasında
                    // değil, figür tabanı kendi karasında
                    regions++;
                    if (Own(geometry, GeneratedMapLayout.LabelRect(p.Label, p.LabelBox, metrics), p.Id).own < 0.9f) labelOut++;
                    GeneratedMapLayout.FrontRects(p.Label, p.LabelBox, p.StripSide, p.StripOffset, p.ReoccupiedOffset, p.PinRight, metrics, out var strip, out var fields, out _, out _);
                    if (Own(geometry, strip, p.Id).foreign > 0.2f || Own(geometry, fields, p.Id).foreign > 0.2f) frontForeign++;
                    if (EllipseOwn(geometry, p.Team, metrics.FigureBase * 0.5f, p.Id) < 0.7f) teamOut++;
                    foreach (var o in metrics.Occluders)
                        foreach (var b in GeneratedMapLayout.BoxesOf(p, metrics))
                            if (b.Kind != Kind.Team && !(p.Id == map.Hq && (b.Kind == Kind.Percent || b.Kind == Kind.Candidate)) && Overlap(b.Rect, o)) failures.Add($"tohum {seed}: {b} örtücünün ({o}) altında");
                }

                for (int lang = 0; lang < 2; lang++)
                {
                    // Bu dilin ad kutuları ayrı ölçülür; öteki kutular dilden bağımsız (yerleşim iki dilin büyüğüyle yapıldı)
                    var list = new List<Box>(fixedBoxes);
                    foreach (var p in layout.Placements.Values)
                    {
                        var size = GeneratedMapLayout.LabelSize(names[p.Id][lang], p.FontSize, p.MaxLineWidth, measure);
                        if (lang == 0 && size.y > p.FontSize * 1.8f) twoLines++;
                        if (p.Id == map.Hq && Own(geometry, GeneratedMapLayout.LabelRect(p.Label, size, metrics), p.Id).own < 0.9f) hqLabelOut++;
                        if (size.x > p.LabelBox.x + 0.01f || size.y > p.LabelBox.y + 0.01f)
                            failures.Add($"tohum {seed} {p.Id} dil {lang}: ad kutusu {size} yerleşimin kutusunu ({p.LabelBox}) aşıyor");
                        foreach (var b in GeneratedMapLayout.BoxesOf(p, metrics))
                            list.Add(b.Kind == Kind.Label ? new Box(p.Id, Kind.Label, GeneratedMapLayout.LabelRect(p.Label, size, metrics)) : b);
                    }
                    foreach (var b in list)
                        if (b.Kind != Kind.Legend && b.Kind != Kind.Occluder && !(b.Region == map.Hq && (b.Kind == Kind.Percent || b.Kind == Kind.Candidate))
                            && !(area.Contains(b.Rect.min) && area.Contains(b.Rect.max)))
                            failures.Add($"tohum {seed} dil {lang}: {b} harita alanının dışında");
                    for (int i = 0; i < list.Count; i++)
                        for (int j = i + 1; j < list.Count; j++)
                            if (Overlap(list[i].Rect, list[j].Rect) && CanCoexist(list[i], list[j], map.Hq, ids))
                                failures.Add($"tohum {seed} dil {lang}: {list[i]} × {list[j]}");
                }
                // Ayarda kullanılmayan tohumlarda (bilgi) bu tohumun okunurluk/çakışma hataları sayılır, test hatası olmaz; zorla konan
                // bölge yine hatadır
                if (!tuned && failures.Count > failuresAtSeed)
                {
                    unclean.Add($"{seed} ({string.Join(" | ", failures.Skip(failuresAtSeed).Take(3))})");
                    failures.RemoveRange(failuresAtSeed, failures.Count - failuresAtSeed);
                    if (layout.Dropped.Count > 0) failures.Add($"tohum {seed}: zorla konan {string.Join(", ", layout.Dropped)}");
                }
            }
            stats.Append($"tohum {from}–{to} · yerleşim: ort {total / Seeds:0.0} ms, en kötü {worst:0.0} ms, yeniden başlama {restarts}, onarım {repairs}; punto ");
            foreach (var kv in tiers.OrderByDescending(k => k.Key)) stats.Append($"{kv.Key}:{kv.Value} ");
            stats.Append($"· iki satır (TR) {twoLines} · şerit ");
            foreach (var kv in sides) stats.Append($"{kv.Key}:{kv.Value} ");
            stats.Append($"· küçük damga {stampSmall} · ad karadan taşan {labelOut}/{regions} · başka karada cephe {frontForeign} · taban dışarıda {teamOut}");
            stats.Append($" · lejant sağ altta, ray bandının üstünde {legendHome}/{Seeds}, arka köşede {legendBack}, ölçek {legendScaleMin:0.000}–{legendScaleMax:0.000}");
            stats.Append($" · karargâh: başka karada cephe {hqFrontForeign}/{Seeds}, konturu kesen şerit {hqStraddle}, taşan ad {hqLabelOut}/{2 * Seeds} (iki dil), S-07 HqCell dışında {shelterMoved}");
            stats.Append($", ad kontura yakın {hqLabelContour}, figür tabanı konturda {hqTeamOut}, raptiye konturda {hqPinOut}, en sıkı kademe {hqStrict}, S-07 kontura yakın {shelterContour}, S-07 oka değen {shelterArrow}");
            stats.Append($", S-07 piyon gölgesinde {shelterBehind} [{string.Join(",", shelterBehindSeeds)}], S-07 figürün ≤ 60 px gerisinde (x örtüşen) {shelterBehind60}");
            stats.Append($", S-07 figürün yanında {shelterBeside}, S-07 kıyıda {shelterCoastCount} [{string.Join(",", shelterCoastSeeds)}]");
            stats.Append($" · ADAY punto {candMin:0.00}–{candMax:0.00} (tabanda {candFloor}, tavanda {candTop}/{regions}) · YENİDEN İŞGAL punto {reoccMin:0.00}–{reoccMax:0.00} (tabanda {reoccFloor}, tavanda {reoccTop}/{regions})");
            UnityEngine.Debug.Log("[GeneratedMapLayoutTests] " + stats);
            if (!tuned)
            {
                // Bilgi: ayarda kullanılmayan tohumlar; yalnız gevşek sınır
                UnityEngine.Debug.Log($"[GeneratedMapLayoutTests] ayarsız tohumlar {from}–{to}: temiz olmayan {unclean.Count} · " + string.Join(" ; ", unclean));
                if (unclean.Count > 2) failures.Add($"ayarsız tohumlarda temiz olmayan {unclean.Count} > 2: " + string.Join(" ; ", unclean.Take(5)));
                Assert.IsEmpty(failures, string.Join("\n", failures.Take(40)));
                return;
            }
            // Ek 4 · E4 1H: planın tavanları (SORU-H1'in geçici sınırları cevap 15 ile kalktı)
            void Cap(string what, int value, int plan)
            {
                if (value > plan) failures.Add($"{what} {value} > {plan} (plan tavanı)");
            }
            // Unity'de 100 tohum %2,9 / %8,9 / %4,2; Mono aynasında 300 tohum %3,3 / %9,5 / %3,9 (eski yerleşim %11 / %31 / %6).
            // (Rev6 A3 · S33: 48/45/42 ile yeniden ölçülecek; yüzdeler 34/31/28 kademesinin. Unity 34/31/28, 29 Kasım: %0,5 / %4,2 / %2,5.
            // Mono aynası, ad 0,72 em/harf, tohum 1–100: 34/31/28 %0,4 / %2,3 / %3,6 → 48/45/42 %8,2 / %7,5 / %4,6, yerleşim hep temiz.)
            // Sınırlar gerilemeyi yakalar. Ek 4 · E4 1 (5 Aralık 2026, tohum 1–100 / 101–200): ad 151 / 135, cephe 118 / 112, figür 55 / 59
            // (/1200), baştan 4206 / 4312. Cephe ve figür ölçüm × 1,25 (148, 74; tavanların altında); ad ve baştan yerleştirme planın
            // tavanını (%11, 4100) aşıyordu (SORU-H1, adim_1.md). Ek 4 · E4 1H ((b) + kural 16; adim_1H.md): planın tavanları. Ölçüm 1–100 /
            // 101–200: ad 118 / 109, cephe 93 / 98, figür 58 / 50 (/1200), baştan 2479 / 2332; karargâh cephe 1 / 4, şerit 7 / 5, figür 10 / 10,
            // ad 0 / 2 (/200), ad konturda 1 / 1, en sıkı kademe 79 / 75 (kural 16 olmadan 12 / 11).
            // Ad karadan taşan: plan tavanı %11 (132/1200)
            Cap("ad karadan taşan", labelOut, 132 * regions / 1200);
            if (frontForeign > 148 * regions / 1200) failures.Add($"cephe bloğu çok sık başka bölgenin karasında ({frontForeign}/{regions}; sınır 148/1200)");
            if (teamOut > 74 * regions / 1200) failures.Add($"figür tabanı çok sık kendi karasının dışında ({teamOut}/{regions}; sınır 74/1200)");
            // Baştan yerleştirme: plan tavanı 200 tohumda 8200 (yarıda 4100); (a) ölçümü 4206 / 4312 idi
            Cap("baştan yerleştirme", restarts, 4100 * Seeds / 100);
            // Karargâh (üretici 4 alan şartı + S-07 serbest; Mono aynası 600 tohum: %0,3 / %5,0 / %0; eski %27 / %23 / %13;
            // Rev6 A3 · S33: 48/45/42 ile yeniden ölçülecek; Mono aynası tohum 1–100, 48/45/42: %1 / %9 / %1, figür konturda %7; Unity 34/31/28:
            // şerit 6, figür 2; şerit sınırı kırılabilir, plan_k1-harita-ifsa §3.3 a)
            // Ek 4 · E4 1: harita.md §1.5'in sınırları (cephe < %5, şerit < %8) planın tavanı; (a) ölçümü 3 / 7 cephe, 17 / 17 şerit (/100) idi
            Cap("karargâhın cephe bloğu başka bölgenin karasında", hqFrontForeign, 5 * Seeds / 100 - 1);
            Cap("karargâhın şeridi kendi konturunu kesiyor", hqStraddle, 8 * Seeds / 100 - 1);
            if (hqLabelOut >= 2 * Seeds * 0.05f) failures.Add($"karargâhın adı %5'ten sık karadan taşıyor ({hqLabelOut}/{2 * Seeds})");
            // Karargâhın figürü, raptiyesi ve S-07'si konturdan payla (sıkı kademeler, S-07 kuralları; Mono aynası 600 tohum: figür
            // %1,8, raptiye %3,2, S-07 %2,8, okta %0,7, ad %0,3; önce %50 / %55 / %44 / %12 / %57)
            if (hqLabelContour >= Seeds * 0.05f) failures.Add($"karargâhın adı %5'ten sık konturun üstünde ({hqLabelContour}/{Seeds})");
            // Rev6 A3 · S33 (48/45/42), Unity 29 Kasım 2026, 100 tohum: figür tabanı konturda 8, S-07 kontura yakın 5, raptiye 7, şerit 3,
            // çakışma yok. Sınırlar ölçüm + ~%30 (plan_k1-harita-ifsa §3.3 a; ikisi de eski sınırın 1,5 katının altında): figür %8 → %11, S-07 %5 → %7.
            // Ek 4 · E3 4s düzeltmesi (geliştiricinin 17:25 cevabı 3: bölge yüzdeleri harita pozunda gerçek yerlerinde ≥ 14 px →
            // map.smallText.percentPx 28 → 30): figür 10 → 11/100 (tohum 27 ve 61 girer, 35 çıkar; 29,8–30,5 arası hep 11). Sınır %11 → %12
            // (adim_4s.md Düzeltmeler, SORU; yüzde 28'e dönülürse %11'e geri alınır).
            // Ek 4 · E4 1: < %12 planın tavanı; (a) ölçümü 17 / 20 (/100) idi
            Cap("karargâhın figür tabanı konturun üstünde", hqTeamOut, 12 * Seeds / 100 - 1);
            if (hqPinOut >= Seeds * 0.15f) failures.Add($"karargâhın raptiyesi %15'ten sık konturun üstünde ({hqPinOut}/{Seeds})");
            if (shelterContour >= Seeds * 0.07f) failures.Add($"S-07 %7'den sık karargâh konturuna yakın ({shelterContour}/{Seeds})");
            if (shelterArrow >= Seeds * 0.05f) failures.Add($"S-07 %5'ten sık aday okuna değiyor ({shelterArrow}/{Seeds})");
            // Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 1): S-07 karargâh figürünün K1'deki piyon gölgesinde en çok 1/100. Ölçüm 1–100 / 101–200:
            // 1 / 1 (tohum 19: figürün sağında karargâhın kendi damgası, solunda deniz ve başka kara; tohum 172: karargâh haritanın sol kenarında,
            // figürün sağında damga, solunda örtücü, tek başına bile hiçbir kademede gölgesiz yerleşimi yok); 1H teslimi 11 / 7 (doğrulayıcının
            // ölçütüyle 17 / 200, şimdi 2 / 2). Kıyıdaki S-07 (son çare) en çok 2/100; ölçüm 2 / 0 (tohum 58 ve 79, K1'in haritası).
            // Ek 4 · E4 1H düzeltmeleri 2 (doğrulayıcı bulgusu: K23'te VERITY'nin adı PAFTA 2/3'ün altına iniyordu): piyon kuralının ikinci
            // koşusu karargâhın adını oynatırsa kalmaz (PawnRule_KeepsTheHqName). Gölgede kalan 1 / 1 → 5 / 3 (tohum 19, 20, 30, 48, 86 /
            // 145, 157, 172); tavan 5/100. K1'in tohumu 79 sert kalır. Kıyıdaki S-07 2 / 0 → 3 / 1 (tohum 58, 74, 79 / 107: yalnız S-07
            // taşınınca kıyıya çıkar, karargâh baştan yerleşmez); tavan 3/100.
            Cap("S-07 karargâh figürünün piyon gölgesinde", shelterBehind, 5 * Seeds / 100);
            Cap("S-07 figürün yanında kıyıda", shelterCoastCount, 3 * Seeds / 100);
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(40)) + (failures.Count > 40 ? $"\n… {failures.Count} hata" : ""));
        }

        /// <summary>
        /// Ek 4 · E3 4s düzeltmesi (doğrulayıcı bulgusu 4): yaralı etiketi (ALFA · YARALI · 0 GÜN; TR ve EN, 17 pt) karargâhtaki figürün
        /// altında, adları örtmeyen yanı seçer (<see cref="LiberationMapLayer.InjuredTagShift"/>). K1'in haritasında (tohum 79) hiçbir bölgenin
        /// adını örtmez (önce HEADWATER'ınkini örtüyordu); tohum 1–30'da bir adı örttüğü harita sayısı kaymasız hâlinden fazla değildir.
        /// </summary>
        [Test]
        public void InjuredTag_PicksTheSideThatLeavesNamesOpen()
        {
            var fig = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<TeamFigure>(true)).Single();
            var tag = (GameObject)new SerializedObject(fig).FindProperty("injuredTag").objectReferenceValue;
            var stamp = tag.GetComponentsInChildren<DeskLocText>(true).Single().GetComponent<TMPro.TMP_Text>();
            bool wasActive = fig.gameObject.activeSelf;
            var savedPos = fig.transform.position;
            string savedStamp = stamp.text;
            var corners = new Vector3[4];
            var log = new StringBuilder("[GeneratedMapLayoutTests] yaralı etiketi:");
            try
            {
                fig.gameObject.SetActive(true);
                foreach (var lang in Loc.Languages)
                {
                    int before = 0, after = 0, moved = 0;
                    foreach (uint seed in Enumerable.Range(1, 30).Select(i => (uint)i).Append(79u))
                    {
                        var map = WorldMap.Generate(seed);
                        layer.SetMap(map);
                        var at = layer.MapToWorld(layer.TeamAnchor(map.Hq));
                        fig.transform.position = at;
                        fig.SetInjuredShift(Vector3.zero);
                        fig.SetInjured(DeskLoc.Instance.In("Alfa", lang).ToUpperInvariant(), string.Format(DeskLoc.Instance.In("{0} GÜN", lang), 0));
                        stamp.text = DeskLoc.Instance.In("YARALI", lang);
                        Assert.IsTrue(fig.InjuredTagCorners(corners), "etiketin köşeleri");
                        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                        foreach (var c in corners) { var p = layer.WorldToMap(at + c); min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                        var rest = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                        float dx = layer.InjuredTagShift(map.Hq, rest);
                        var chosen = new Rect(rest.x + dx, rest.y, rest.width, rest.height);
                        Assert.IsTrue(chosen.xMin >= 0 && chosen.xMax <= MapProjection.DesignWidth, $"tohum {seed}: etiket kâğıtta");
                        var names0 = layer.Layout.Boxes.Where(b => b.Kind == Kind.Label && Overlap(b.Rect, rest)).Select(b => b.Region).ToList();
                        var names1 = layer.Layout.Boxes.Where(b => b.Kind == Kind.Label && Overlap(b.Rect, chosen)).Select(b => b.Region).ToList();
                        if (seed == 79)
                        {
                            CollectionAssert.IsEmpty(names1, $"{lang} K1 (tohum 79): yaralı etiketi bir adı örtmez (kaymasız örttükleri: {string.Join(",", names0)})");
                            log.Append($" {lang} K1 kayma {dx:0} px (kaymasız örttüğü ad: {string.Join(",", names0)});");
                            continue;
                        }
                        if (names0.Count > 0) before++;
                        if (names1.Count > 0) after++;
                        if (dx != 0) moved++;
                    }
                    Assert.LessOrEqual(after, before, lang + ": kayma ad örtüsünü artırmaz");
                    log.Append($" {lang} tohum 1–30: kayan {moved}, bir adı örten {before} → {after};");
                }
            }
            finally
            {
                fig.SetInjured("", null);
                fig.SetInjuredShift(Vector3.zero);
                stamp.text = savedStamp;
                fig.transform.position = savedPos;
                fig.gameObject.SetActive(wasActive);
                layer.SetMap(WorldMap.Generate(79));
            }
            UnityEngine.Debug.Log(log.ToString());
        }

        /// <summary>
        /// Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 1): <see cref="GeneratedMapLayout.PawnShadow"/> figür modelinin piyonlarının K1'deki
        /// gölgesini kapsar ve uzak kenarı sıkıdır. Yerleşimin gözü (<see cref="GeneratedMapLayout.Metrics.PawnEye"/>, <c>cameras.K1.pos</c>'tan)
        /// rig'in K1 yuvasıyla 1 px içinde aynı (kamera taşınırsa token eskir). Haritanın dört köşesi ve ortasındaki figür noktalarında
        /// modelin taban pahının (baseMm[2] + 2 mm) üstündeki her köşesi K1 gözünden haritaya izdüşürülür: hepsi gölgenin ya da figür
        /// kutusunun içinde (0,5 px pay), en uzak izdüşüm gölgenin uzak kenarına 8 px'ten yakın (piyon başı kubbe: kutu tepede en çok ≈ 5 px geniş).
        /// </summary>
        [Test]
        public void PawnShadow_CoversTheFigureFromK1()
        {
            var rig = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<SiginakCameraRig>(true)).Single();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Desk, out var slot) && slot.anchor != null, "K1 yuvası");
            var eye = slot.anchor.position;
            var plane = layer.MapPlane;
            var eyeMap = layer.WorldToMap(eye);
            Assert.AreEqual(eyeMap.x, metrics.PawnEye.x, 1f, "gözün x'i (cameras.K1.pos ↔ rig'in K1 yuvası)");
            Assert.AreEqual(eyeMap.y, metrics.PawnEye.y, 1f, "gözün y'si");
            Assert.AreEqual(plane.GetDistanceToPoint(eye) * layer.PixelsPerMeter, metrics.PawnEye.z, 1f, "gözün yüksekliği");
            var fig = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<TeamFigure>(true)).Single();
            var body = (Transform)new SerializedObject(fig).FindProperty("body").objectReferenceValue;
            var vertices = body.GetComponent<MeshFilter>().sharedMesh.vertices;
            float above = (SiginakTheme.Active.NumberOf("space.teamFigure.baseMm[2]") + 2) / 1000f;
            var log = new StringBuilder("[GeneratedMapLayoutTests] piyon gölgesi (K1):");
            foreach (var anchor in new[] { new Vector2(200, 60), new Vector2(1720, 60), new Vector2(960, 540), new Vector2(200, 1000), new Vector2(1720, 1000) })
            {
                var at = layer.MapToWorld(anchor);
                var shadow = GeneratedMapLayout.PawnShadow(anchor, metrics);
                var team = GeneratedMapLayout.TeamRect(anchor, metrics);
                Assert.Greater(shadow.width, 0, "gölge");
                float far = float.MaxValue;
                int n = 0;
                foreach (var v in vertices)
                {
                    // Figür bu noktada (sahnedeki dönüşüyle); taban pahı figür kutusunun payında
                    var w = body.TransformPoint(v) - fig.transform.position + at;
                    if (plane.GetDistanceToPoint(w) <= above) continue;
                    var ray = new Ray(eye, w - eye);
                    Assert.IsTrue(plane.Raycast(ray, out float d), "ışın haritaya değer");
                    var hit = layer.WorldToMap(ray.GetPoint(d));
                    n++;
                    far = Mathf.Min(far, hit.y);
                    bool inShadow = hit.x >= shadow.xMin - 0.5f && hit.x <= shadow.xMax + 0.5f && hit.y >= shadow.yMin - 0.5f && hit.y <= shadow.yMax + 0.5f;
                    Assert.IsTrue(inShadow || team.Contains(hit), $"figür {anchor}: köşenin K1 izdüşümü {hit} gölgenin {shadow} ve figür kutusunun {team} dışında");
                }
                Assert.Greater(n, 0, "piyon köşeleri");
                Assert.Less(far - shadow.yMin, 8f, $"figür {anchor}: gölgenin uzak kenarı {shadow.yMin:0.0}, en uzak izdüşüm {far:0.0}");
                log.Append($" {anchor}: gölge y {shadow.yMin:0.0}–{shadow.yMax:0.0} (figür kutusunun {team.yMin - shadow.yMin:0.0} px gerisine), x {shadow.xMin:0.0}–{shadow.xMax:0.0}, en uzak izdüşüm {far:0.0};");
            }
            UnityEngine.Debug.Log(log.ToString());
        }

        /// <summary>
        /// Ek 4 · E4 1H düzeltmeleri 2 (doğrulayıcı bulgusu: K23'te VERITY'nin adı PAFTA 2/3'ün altına iniyordu): piyon gölgesi kuralı
        /// karargâhın adını (yer ve punto) yerinden oynatmaz; adı kuralsız yerleşimdekiyle (<see cref="GeneratedMapLayout.Metrics.PawnTop"/> 0)
        /// aynıdır. Tohum 79 (K1): yalnız S-07 taşınır, figürün yanında ve gölgesiz. Tohum 86 (K23): kuralın her yerleşimi adı oynatıyor;
        /// kuralsız yerleşim olduğu gibi kalır (bütün adlar aynı, S-07 gölgede; 1H teslimindeki yerleşim). Tohum 22: ikinci koşu adı yerinde
        /// bırakıp S-07'yi gölgeden çıkarıyor, o kalır.
        /// </summary>
        [Test]
        public void PawnRule_KeepsTheHqName()
        {
            var free = metrics.Clone();
            free.PawnTop = 0;
            var log = new StringBuilder("[GeneratedMapLayoutTests] piyon kuralı ve karargâhın adı:");
            foreach (uint seed in new uint[] { 79, 86, 22 })
            {
                var map = WorldMap.Generate(seed);
                var geometry = GeneratedMapRenderer.BuildGeometry(map);
                var names = GeneratedMapRenderer.Names(map);
                var layout = GeneratedMapLayout.Compute(map, geometry, names, measure, metrics);
                var plain = GeneratedMapLayout.Compute(map, geometry, names, measure, free);
                Assert.IsTrue(layout.Clean && plain.Clean, "tohum " + seed + ": temiz");
                var hp = layout.Of(map.Hq);
                var hq0 = plain.Of(map.Hq);
                Assert.Less(Vector2.Distance(hp.Label, hq0.Label), 0.01f, $"tohum {seed}: karargâhın adı {hp.Label} kuralsız yerleşimdeki {hq0.Label} yerinde");
                Assert.AreEqual(hq0.FontSize, hp.FontSize, $"tohum {seed}: karargâhın adının puntosu");
                var shelter = layout.Boxes.Single(b => b.Kind == Kind.Shelter).Rect;
                var team = GeneratedMapLayout.TeamRect(hp.Team, metrics);
                bool behind = GeneratedMapLayout.BehindPawns(team, shelter, metrics);
                if (seed == 86)
                    foreach (var p in plain.Placements.Values)
                        Assert.Less(Vector2.Distance(layout.Of(p.Id).Label, p.Label), 0.01f, $"tohum 86 {p.Id}: ad kuralsız yerleşimdeki yerinde");
                else Assert.IsFalse(behind, $"tohum {seed}: S-07 {shelter} piyon gölgesinin dışında");
                if (seed == 79) Assert.IsTrue(GeneratedMapLayout.Beside(team, shelter, metrics), $"tohum 79 (K1): S-07 {shelter} figürün {team} yanında");
                log.Append($" tohum {seed}: ad {hp.Label}, S-07 {layout.ShelterPoint} (kuralsız {plain.ShelterPoint}), figür {hp.Team}, gölgede {behind};");
            }
            UnityEngine.Debug.Log(log.ToString());
        }

        [Test]
        public void SameMap_SameLayout()
        {
            var map = WorldMap.Generate(13);
            var a = GeneratedMapLayout.Compute(map, GeneratedMapRenderer.BuildGeometry(map), GeneratedMapRenderer.Names(map), measure, metrics);
            var b = GeneratedMapLayout.Compute(map, GeneratedMapRenderer.BuildGeometry(map), GeneratedMapRenderer.Names(map), measure, metrics);
            foreach (var p in a.Placements.Values)
            {
                var q = b.Of(p.Id);
                Assert.AreEqual((p.Label, p.FontSize, p.StripSide, p.StripOffset, p.Stamp, p.StampScale, p.Team), (q.Label, q.FontSize, q.StripSide, q.StripOffset, q.Stamp, q.StampScale, q.Team), p.Id);
            }
        }

        [Test]
        public void ExclusiveRule_MatchesTheVisibilityOfGameStates()
        {
            // Yerleşimin kuralı test kuralından gevşek olmamalı: test kuralının birlikte gösterdiği her çift yerleşimde de dışlanır
            var map = WorldMap.Generate(79);
            var ids = map.Regions.Select(r => r.Id).ToList();
            var kinds = new[] { Kind.Label, Kind.Percent, Kind.Candidate, Kind.Ticks, Kind.Stamp, Kind.FrontStrip, Kind.FrontFields, Kind.FrontReoccupied, Kind.FrontPin, Kind.Team };
            var regions = new[] { map.Hq, ids.First(i => i != map.Hq), ids.Last(i => i != map.Hq) };
            var r = new Rect(0, 0, 10, 10);
            foreach (var ra in regions)
                foreach (var rb in regions)
                    foreach (var ka in kinds)
                        foreach (var kb in kinds)
                        {
                            if (ra == rb && ka == kb) continue;
                            // Cephe bloğunun kendi parçaları kurala girmez: yerleşim onları ayrıca ayrık kurar (100 tohum testi ölçer)
                            if (ra == rb && GeneratedMapLayout.IsFront(ka) && GeneratedMapLayout.IsFront(kb)) continue;
                            var a = new Box(ra, ka, r);
                            var b = new Box(rb, kb, r);
                            if (CanCoexist(a, b, map.Hq, ids))
                                Assert.IsTrue(GeneratedMapLayout.Exclusive(a, b, map.Hq), $"{a} × {b}");
                        }
            Assert.IsFalse(GeneratedMapLayout.Exclusive(new Box("na", Kind.FrontStrip, r), new Box("sa", Kind.FrontStrip, r), "weu"), "tek cephe");
            Assert.IsFalse(GeneratedMapLayout.Exclusive(new Box("na", Kind.Team, r), new Box("sa", Kind.Team, r), "weu"), "tek figür");
            Assert.IsTrue(GeneratedMapLayout.Exclusive(new Box("weu", Kind.Team, r), new Box("sa", Kind.FrontStrip, r), "weu"), "karargâhta bekleyen figür");
        }

        [Test]
        /// <summary>
        /// Yerleşim modelinin kutuları sahnede gerçekten çizilenleri kapsar (İnceleme S1 · O3): her bölge her durumda (işgal, aday,
        /// özgür, cephe + YENİDEN İŞGAL) bağlanır, kökün altındaki her açık yazı ve işaretin harita dikdörtgeni o bölgenin
        /// <see cref="GeneratedMapLayout.BoxesOf"/> kutularından birinin içinde kalır (±3 px). Biri <c>LiberationRegionMarks.Below</c>'da
        /// bir ofseti değiştirip modeli unutursa burada kırılır.
        /// </summary>
        [TestCase(2u)]
        [TestCase(13u)]
        public void DrawnMarks_StayInsideTheirLayoutBoxes(uint seed)
        {
            var sim = Simulation.NewGame(seed, new Balance { shelterEventsEnabled = false, liberationMapGen = 1 });
            layer.SetMap(sim.Map);
            var front = Corrigible.Desk.Bridge.LiberationMapBuilder.Build(sim).Regions.First(r => r.Kind == MapRegionKind.Front);
            var failures = new List<string>();
            // Bağlama kökleri açıp kapatır; öteki testler kökün açıklığına bakar (isabet): sonra geri konur
            var active = layer.Regions.ToDictionary(m => m, m => m.gameObject.activeSelf);
            try
            {
                foreach (var m in layer.Regions)
                {
                    var p = layer.Layout.Of(m.RegionId);
                    var boxes = GeneratedMapLayout.BoxesOf(p, layer.Layout.Sizes).ToList();
                    foreach (var kind in new[] { MapRegionKind.Occupied, MapRegionKind.Candidate, MapRegionKind.Free, MapRegionKind.Front })
                    {
                        var st = new MapRegionState
                        {
                            Id = m.RegionId, Name = sim.RegionName(m.RegionId), Kind = kind, Captured = kind == MapRegionKind.Front ? 1 : kind == MapRegionKind.Free ? 3 : 0,
                            Occupation = kind == MapRegionKind.Front ? 66.7 : kind == MapRegionKind.Free ? 0 : 100, FreeShift = kind == MapRegionKind.Free ? 11 : -1,
                            Trait = front.Trait, Signature = front.Signature, Reoccupied = kind == MapRegionKind.Front ? 0 : -1,
                        };
                        m.Bind(st);
                        foreach (RectTransform child in m.transform)
                        {
                            if (!child.gameObject.activeInHierarchy) continue;
                            var corners = new Vector3[4];
                            child.GetWorldCorners(corners);
                            var pts = corners.Select(c => layer.WorldToMap(c)).ToList();
                            var r = Rect.MinMaxRect(pts.Min(q => q.x), pts.Min(q => q.y), pts.Max(q => q.x), pts.Max(q => q.y));
                            if (r.width < 1 || r.height < 1) continue;
                            bool inside = boxes.Any(b => r.xMin >= b.Rect.xMin - 3 && r.yMin >= b.Rect.yMin - 3 && r.xMax <= b.Rect.xMax + 3 && r.yMax <= b.Rect.yMax + 3);
                            if (!inside) failures.Add($"tohum {seed} {m.RegionId} {kind}: {child.name} {r} hiçbir kutunun içinde değil");
                        }
                    }
                }
            }
            finally
            {
                foreach (var kv in active) kv.Key.gameObject.SetActive(kv.Value);
                layer.SetMap(WorldMap.Generate(79));
            }
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(30)));
        }

        /// <summary>
        /// Ek 4 · E4 1H (geliştiricinin cevabı 15, SORU-H1 (b)): üretilmiş haritada ADAY ve YENİDEN İŞGAL damgaları yazının gerçek satırındaki
        /// puntoyla çizilir: çizilen damganın merkezinde (harita pikseli) punto = clamp(hedef / R(y), taban, tavan) (tokenlar
        /// <c>map.smallText.candidateMinPx</c> / <c>candidateFloorPx</c> / <c>candidatePx</c> ve <c>reoccupiedMinPx</c> / <c>reoccupiedFloorPx</c> /
        /// <c>reoccupiedPx</c>; R <c>space.mapGen.mapPoseRatio</c>) ve yerleşimin puntosuyla aynı (<see cref="GeneratedMapLayout.Placement.CandidatePx"/>).
        /// Tohum 2, 13 ve 79 (K1). Dünya haritasına dönünce token puntosu (sahne).
        /// </summary>
        [Test]
        public void GeneratedMarks_StampsUseTheRowSize_AndTheWorldMapUsesTokens()
        {
            var t = SiginakTheme.Active;
            float cMax = t.NumberOf("map.smallText.candidatePx", -1), cFloor = t.NumberOf("map.smallText.candidateFloorPx", -1), cMin = t.NumberOf("map.smallText.candidateMinPx", -1);
            float rMax = t.NumberOf("map.smallText.reoccupiedPx", -1), rFloor = t.NumberOf("map.smallText.reoccupiedFloorPx", -1), rMin = t.NumberOf("map.smallText.reoccupiedMinPx", -1);
            Assert.AreEqual((30f, 27f, 14.3f), (cMax, cFloor, cMin), "ADAY tokenları (cevap 15)");
            Assert.AreEqual((31.5f, 26.5f, 14.3f), (rMax, rFloor, rMin), "YENİDEN İŞGAL tokenları (cevap 15)");
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false, liberationMapGen = 1 });
            var front = Corrigible.Desk.Bridge.LiberationMapBuilder.Build(sim).Regions.First(r => r.Kind == MapRegionKind.Front);
            var active = layer.Regions.ToDictionary(m => m, m => m.gameObject.activeSelf);
            var log = new StringBuilder("[GeneratedMapLayoutTests] satır puntosu:");
            try
            {
                foreach (uint seed in new[] { 2u, 13u, 79u })
                {
                    layer.SetMap(WorldMap.Generate(seed));
                    var sizes = layer.Layout.Sizes;
                    float lo = float.MaxValue, hi = 0, rlo = float.MaxValue, rhi = 0;
                    foreach (var m in layer.Regions)
                    {
                        var p = layer.Layout.Of(m.RegionId);
                        var so = new SerializedObject(m);
                        var cWord = (TMPro.TMP_Text)so.FindProperty("candidateWord").objectReferenceValue;
                        var cStamp = (RectTransform)so.FindProperty("candidateStamp").objectReferenceValue;
                        var rWord = (TMPro.TMP_Text)so.FindProperty("reoccWord").objectReferenceValue;
                        var rStamp = (RectTransform)so.FindProperty("reoccStamp").objectReferenceValue;
                        float CenterY(RectTransform rt) => layer.WorldToMap(rt.TransformPoint(rt.rect.center)).y;
                        m.Bind(new MapRegionState { Id = m.RegionId, Name = sim.RegionName(m.RegionId), Kind = MapRegionKind.Candidate, Occupation = 100, FreeShift = -1, Reoccupied = -1 });
                        float cy = CenterY(cStamp), cExpected = Mathf.Clamp(cMin / sizes.PoseRatioAt(cy), cFloor, cMax);
                        Assert.AreEqual(cExpected, cWord.fontSize, 0.05f, $"tohum {seed} {m.RegionId}: ADAY y {cy:0.0}");
                        Assert.AreEqual(p.CandidatePx, cWord.fontSize, 1e-3f, $"tohum {seed} {m.RegionId}: ADAY yerleşimin puntosunda");
                        m.Bind(new MapRegionState
                        {
                            Id = m.RegionId, Name = sim.RegionName(m.RegionId), Kind = MapRegionKind.Front, Captured = 1, Occupation = 66.7, FreeShift = -1,
                            Trait = front.Trait, Signature = front.Signature, Reoccupied = 0,
                        });
                        float ry = CenterY(rStamp), rExpected = Mathf.Clamp(rMin / sizes.PoseRatioAt(ry), rFloor, rMax);
                        Assert.AreEqual(rExpected, rWord.fontSize, 0.05f, $"tohum {seed} {m.RegionId}: YENİDEN İŞGAL y {ry:0.0}");
                        Assert.AreEqual(p.ReoccupiedPx, rWord.fontSize, 1e-3f, $"tohum {seed} {m.RegionId}: YENİDEN İŞGAL yerleşimin puntosunda");
                        lo = Mathf.Min(lo, cWord.fontSize); hi = Mathf.Max(hi, cWord.fontSize);
                        rlo = Mathf.Min(rlo, rWord.fontSize); rhi = Mathf.Max(rhi, rWord.fontSize);
                    }
                    log.Append($" tohum {seed}: ADAY {lo:0.00}–{hi:0.00}, YENİDEN İŞGAL {rlo:0.00}–{rhi:0.00};");
                }
                // Dünya haritası: token puntosu (sahnedeki değer)
                layer.SetMap(null);
                foreach (var m in layer.Regions)
                {
                    m.Bind(new MapRegionState { Id = m.RegionId, Name = m.RegionId, Kind = MapRegionKind.Candidate, Occupation = 100, FreeShift = -1, Reoccupied = -1 });
                    var so = new SerializedObject(m);
                    Assert.AreEqual(cMax, ((TMPro.TMP_Text)so.FindProperty("candidateWord").objectReferenceValue).fontSize, 1e-4f, m.RegionId + ": dünya haritasında ADAY");
                    Assert.AreEqual(rMax, ((TMPro.TMP_Text)so.FindProperty("reoccWord").objectReferenceValue).fontSize, 1e-4f, m.RegionId + ": dünya haritasında YENİDEN İŞGAL");
                }
            }
            finally
            {
                foreach (var kv in active) kv.Key.gameObject.SetActive(kv.Value);
                layer.SetMap(WorldMap.Generate(79));
            }
            UnityEngine.Debug.Log(log.ToString());
        }

        [Test]
        public void SetMap_FeedsThePlacements_ToTheMarks_AndTheWorldMapComesBack()
        {
            var map = WorldMap.Generate(2);
            var sceneValues = new Dictionary<string, (Vector2, float, float, LiberationRegionMarks.StripSide)>();
            layer.SetMap(null);
            foreach (var m in layer.Regions) sceneValues[m.RegionId] = (m.LabelPoint, m.LabelSize, m.MaxLineWidth, m.Strip);
            var sceneLegend = layer.LegendRect;
            layer.SetMap(map);
            var layout = layer.Layout;
            Assert.IsNotNull(layout);
            Assert.IsTrue(layout.Clean);
            // Lejant yerleşimin seçtiği köşede (kablo satırı açık, kutu uzadı); yerleşimin kutusu iki dilin genişidir, sağ
            // köşede lejant sağ kenarından tutulur
            var legendNow = layer.LegendRect;
            Assert.AreEqual(layout.Legend.yMin, legendNow.yMin, 0.5f, "lejant köşesi");
            Assert.IsTrue(Mathf.Abs(layout.Legend.xMin - legendNow.xMin) < 0.5f || Mathf.Abs(layout.Legend.xMax - legendNow.xMax) < 0.5f, $"lejant köşesi {legendNow} / {layout.Legend}");
            Assert.GreaterOrEqual(layout.Legend.width + 0.5f, legendNow.width, "yerleşimin lejant kutusu iki dilin genişi");
            foreach (var m in layer.Regions)
            {
                var p = layout.Of(m.RegionId);
                Assert.AreEqual(p.Label, m.LabelPoint, m.RegionId);
                Assert.AreEqual(p.Stamp, m.StampPoint, m.RegionId);
                Assert.AreEqual(p.FontSize, m.LabelSize, m.RegionId);
                Assert.AreEqual(p.StripSide, m.Strip, m.RegionId);
                Assert.AreEqual(p.Team, layer.TeamAnchor(m.RegionId), m.RegionId);
                Assert.AreEqual(m.RegionId, layer.RegionAt(layer.MapToWorld(layer.TeamAnchor(m.RegionId))), m.RegionId + " ekip noktası (isabet çokgeni)");
            }
            // Lejantta kablo hattı yalnız üretilmiş haritada. Ek 4 · E4 1c: lejant 3 sütun (3+3+2); üçüncü satır (kilitli, kablo hattı)
            // hep açık, üretilmiş haritanın açıp kapadığı kablo hattı öğesi
            var lso = new SerializedObject(layer);
            var gen = (GeneratedMapRenderer)lso.FindProperty("generated").objectReferenceValue;
            var legend = (RectTransform)lso.FindProperty("legend").objectReferenceValue;
            var item = ((UILineGraphic)new SerializedObject(gen).FindProperty("legendCable").objectReferenceValue).transform.parent;
            var row = item.parent;
            Assert.IsTrue(item.gameObject.activeSelf, "kablo hattı açık");
            Assert.AreEqual("kablo hattı", item.GetComponentInChildren<DeskLocText>(true).Source);
            Assert.IsTrue(row.gameObject.activeSelf, "üçüncü satır açık");
            Assert.AreEqual(new[] { "Item kilitli", "Item kablo hattı" }, Enumerable.Range(0, row.childCount).Select(i => row.GetChild(i).name).ToArray(), "üçüncü satır");
            var rows = Enumerable.Range(0, legend.childCount).Select(i => legend.GetChild(i)).Where(c => c.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>() != null).ToList();
            CollectionAssert.AreEqual(new[] { 3, 3, 2 }, rows.Select(r => r.childCount).ToArray(), "lejant 3+3+2");
            // Ek 4 · E4 1d: lejant köşenin ölçeğinde
            Assert.AreEqual(layout.LegendScale, legend.localScale.x, 1e-4f, "lejant köşenin ölçeğinde");

            layer.SetMap(null);
            Assert.IsFalse(item.gameObject.activeSelf, "dünya haritasında kablo hattı kapalı");
            Assert.IsTrue(row.gameObject.activeSelf, "dünya haritasında üçüncü satır (kilitli) açık");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("map.smallText.legendScale", 1), legend.localScale.x, 1e-4f, "dünya haritasında taban ölçek");
            Assert.AreEqual(sceneLegend.position, layer.LegendRect.position, "lejant sahnedeki yerinde");
            Assert.AreEqual(sceneLegend.height, layer.LegendRect.height, 0.5f, "lejant sahnedeki boyunda");
            foreach (var m in layer.Regions)
                Assert.AreEqual(sceneValues[m.RegionId], (m.LabelPoint, m.LabelSize, m.MaxLineWidth, m.Strip), m.RegionId);
            layer.SetMap(WorldMap.Generate(79));
        }

        [Test]
        public void Frontier_DrawsAnArrowPerFreeToCandidateLink()
        {
            var map = WorldMap.Generate(13);
            layer.SetMap(map);
            var gen = (GeneratedMapRenderer)new SerializedObject(layer).FindProperty("generated").objectReferenceValue;
            var frontier = (UILineGraphic)new SerializedObject(gen).FindProperty("frontier").objectReferenceValue;
            var active = layer.Regions.ToDictionary(m => m, m => m.gameObject.activeSelf);
            // Karargâh özgür, komşuları aday
            var state = new LiberationMapState();
            foreach (var r in map.Regions)
                state.Regions.Add(new MapRegionState
                {
                    Id = r.Id, Name = r.SourceName,
                    Kind = r.Id == map.Hq ? MapRegionKind.Free : map.Adjacent(map.Hq, r.Id) ? MapRegionKind.Candidate : MapRegionKind.Occupied,
                });
            layer.Bind(state);
            int expected = map.Links.Where(l => l.A == map.Hq || l.B == map.Hq).Sum(l => l.Cable ? 1 : 2);
            Assert.AreEqual(expected, frontier.PathCount, "kara bağlantısında gövde + baş, kabloda yalnız baş");
            // Aday yoksa ok yok
            foreach (var r in state.Regions) r.Kind = MapRegionKind.Occupied;
            layer.Bind(state);
            Assert.AreEqual(0, frontier.Points.Count);
            // Bağlama işaretleri gizler/açar: sahnedeki hâle dön (öteki testler RegionAt ile açık işaret bekler)
            layer.Bind(null);
            foreach (var kv in active) kv.Key.gameObject.SetActive(kv.Value);
            layer.SetMap(WorldMap.Generate(79));
        }

        /// <summary>
        /// Ek 4 · E4 1a (T5, S63): son çare hiçbir zaman null yerleştirmez. (1) E3 4s'in NRE veren ölçüleri (yüzde 32, cephe yüzdesi 36,
        /// ADAY 32, YENİDEN İŞGAL 32, S-07 ve lejant × 1,39; köşe ölçeği kapalı, lejant sahnedeki yerin ölçeğinde), tohum 79: Compute
        /// atmaz, 12 yerleşim; temizse düşen yok, düşen her bölge zorla konmuş. (2) Hiçbir adın sığmadığı ölçüm (her yazı 5000 px):
        /// seçenek listeleri boş, bütün bölgeler zorla konur (ilk iç hücre, harita payına kıstırılmış), her biri <see cref="GeneratedMapLayout.Dropped"/>'ta.
        /// </summary>
        [Test]
        public void LastResort_NeverCommitsNull()
        {
            var map = WorldMap.Generate(79);
            var geometry = GeneratedMapRenderer.BuildGeometry(map);
            var names = GeneratedMapRenderer.Names(map);
            var m = metrics.Clone();
            float percentPx = SiginakTheme.Active.NumberOf("map.smallText.percentPx", 30), frontPx = SiginakTheme.Active.NumberOf("map.smallText.frontPercentPx", 32);
            float candidatePx = SiginakTheme.Active.NumberOf("map.smallText.candidatePx", 30), reoccPx = SiginakTheme.Active.NumberOf("map.smallText.reoccupiedPx", 31.5f);
            // Yazı kutusu puntoyla doğrusal (paylar MeasureMetrics'teki gibi sabit)
            Vector2 Scaled(Vector2 box, Vector2 pad, float k) => (box - pad) * k + pad;
            m.Percent = Scaled(m.Percent, new Vector2(6, 2), 32 / percentPx);
            m.FrontPercent = Scaled(m.FrontPercent, new Vector2(6, 2), 36 / frontPx);
            m.Candidate = Scaled(m.Candidate, new Vector2(22, 12), 32 / candidatePx);
            m.Reoccupied = m.Reoccupied * (32 / reoccPx);
            // Ek 4 · E4 1H: tek tip punto (satır puntosu kapalı: taban 0), kutular yukarıdaki gibi 32'nin
            m.CandidateFloorPx = m.ReoccupiedFloorPx = 0;
            m.Shelter *= 1.39f;
            float k = 1.39f / m.LegendBaseScale;
            m.Legend = new Rect(m.Legend.x, m.Legend.y, m.Legend.width * k, m.Legend.height * k);
            m.LegendWordEm = 0;
            GeneratedMapLayout layout = null;
            Assert.DoesNotThrow(() => layout = GeneratedMapLayout.Compute(map, geometry, names, measure, m), "E3 4s ölçüleri, tohum 79");
            Assert.AreEqual(12, layout.Placements.Count, "12 yerleşim");
            Assert.IsTrue(layout.Placements.Values.All(p => p != null), "null yerleşim yok");
            if (layout.Clean) Assert.IsEmpty(layout.Dropped, "temiz yerleşimde düşen yok");
            foreach (var d in layout.Dropped) Assert.IsTrue(layout.Of(d.Region).Forced, d + ": zorla konmuş");
            Assert.AreEqual(layout.Placements.Values.Count(p => p.Forced), layout.Dropped.Select(d => d.Region).Distinct().Count(), "zorla konan her bölge Dropped'ta");
            UnityEngine.Debug.Log($"[GeneratedMapLayoutTests] T5 E3 4s ölçüleri, tohum 79: temiz {layout.Clean}, çakışma {layout.Overlaps().Count}, düşen [{string.Join(", ", layout.Dropped)}], baştan yerleştirme {layout.Restarts}");

            // Hiçbir ad sığmaz: bütün bölgeler zorla
            GeneratedMapLayout.Measure huge = (text, size) => new Vector2(5000, 5000);
            GeneratedMapLayout forced = null;
            Assert.DoesNotThrow(() => forced = GeneratedMapLayout.Compute(map, geometry, names, huge, metrics), "sığmayan ölçüm");
            Assert.AreEqual(12, forced.Placements.Count);
            Assert.IsFalse(forced.Clean);
            foreach (var r in map.Regions)
            {
                var p = forced.Of(r.Id);
                Assert.IsNotNull(p, r.Id);
                Assert.IsTrue(p.Forced, r.Id + ": zorla");
                Assert.IsTrue(forced.Dropped.Any(d => d.Region == r.Id && d.Reason == "zorunlu: yer yok"), r.Id + ": Dropped'ta");
                Assert.AreEqual(r.Inner[0], p.LabelCell, r.Id + ": seçenek yokken ilk iç hücre");
                Assert.AreEqual(metrics.MinFont, p.FontSize, r.Id + ": en küçük punto");
                Assert.AreEqual(geometry.TeamAnchors[r.Id], p.Team, r.Id + ": figür bölgenin ekip çapasında");
            }
        }

        /// <summary>
        /// Ek 4 · E4 1b (T6, S62): seyreltilmiş etiket seçenekleri (tohum 79, her bölge; dar ve geniş seçenekler) aynı kova, punto kademesi ve
        /// satır düzeninde ∞-uzaklıkta en az (ThinDx, ThinDy) aralıklı; hücre başına en çok ThinPerCell; seyreltmesiz listenin sırasını
        /// korur ve ilk seçeneği onunkiyle aynı (kolay yerleşen haritalar değişmez). Seyreltme gerçekten seçenek atar.
        /// </summary>
        [Test]
        public void Thinning_KeepsOptionsApart_AndBestFirst()
        {
            var map = WorldMap.Generate(79);
            var layout = GeneratedMapLayout.Compute(map, GeneratedMapRenderer.BuildGeometry(map), GeneratedMapRenderer.Names(map), measure, metrics);
            var m = layout.Sizes;
            Assert.AreEqual(SiginakTheme.Active.NumberOf("space.mapGen.thin[0]"), m.ThinDx, "space.mapGen.thin[0]");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("space.mapGen.thin[1]"), m.ThinDy, "space.mapGen.thin[1]");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("space.mapGen.thin[2]"), m.ThinPerCell, "space.mapGen.thin[2]");
            Assert.Greater(m.ThinPerCell, 0, "seyreltme açık");
            int thinTotal = 0, rawTotal = 0;
            foreach (var r in map.Regions)
                foreach (bool wide in new[] { false, true })
                {
                    var thin = layout.LabelOptionsOf(r.Id, wide);
                    var raw = layout.LabelOptionsOf(r.Id, wide, thin: false);
                    string at = r.Id + (wide ? " geniş" : "");
                    Assert.IsNotEmpty(raw, at);
                    Assert.IsNotEmpty(thin, at);
                    thinTotal += thin.Count; rawTotal += raw.Count;
                    Assert.AreEqual((raw[0].Point, raw[0].Tier, raw[0].SingleLine, raw[0].Score), (thin[0].Point, thin[0].Tier, thin[0].SingleLine, thin[0].Score), at + ": ilk seçenek aynı");
                    // Sıra korunur: seyreltilmiş liste seyreltmesizin alt dizisi
                    int j = 0;
                    foreach (var o in raw)
                        if (j < thin.Count && o.Point == thin[j].Point && o.Tier == thin[j].Tier && o.SingleLine == thin[j].SingleLine && o.Cell == thin[j].Cell && o.Score == thin[j].Score) j++;
                    Assert.AreEqual(thin.Count, j, at + ": sıra korunur");
                    for (int a = 0; a < thin.Count; a++)
                        for (int b = a + 1; b < thin.Count; b++)
                        {
                            var x = thin[a]; var y = thin[b];
                            if (x.Bucket != y.Bucket || x.Tier != y.Tier || x.SingleLine != y.SingleLine) continue;
                            Assert.IsTrue(Mathf.Abs(x.Point.x - y.Point.x) >= m.ThinDx || Mathf.Abs(x.Point.y - y.Point.y) >= m.ThinDy,
                                $"{at}: {x.Point} ve {y.Point} (kova {x.Bucket}, kademe {x.Tier}) çok yakın");
                        }
                    foreach (var g in thin.GroupBy(o => (o.Bucket, o.Cell, o.Tier, o.SingleLine)))
                        Assert.LessOrEqual(g.Count(), m.ThinPerCell, at + ": hücre kotası " + g.Key);
                }
            Assert.Less(thinTotal, rawTotal, "seyreltme seçenek atar");
            UnityEngine.Debug.Log($"[GeneratedMapLayoutTests] T6 tohum 79: seçenek {rawTotal} → {thinTotal} (%{100f * thinTotal / rawTotal:0})");
        }
    }
}
