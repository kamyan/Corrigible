using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 2 · aday grubunun tezgâhtaki görünümü (<see cref="CandidateGroupView"/>; tasarım §7): 2 ve 3 kartın ortalanmış, çakışmayan
    /// yerleşimi ve fişin yeri (ölçüler temadan), KABUL damgasının hedefi (bir kart) ve GERİ ÇEVİR'in hedefi (yalnız fiş), basış pozu,
    /// kart / fiş / satır tıkları ve üzerine gelme metinleri, çarpıştırıcıların yalnız etkileşimliyken açık oluşu, karar dizisinde
    /// çekmeceye kaldırma ve gizleme. Sahne açılmaz: tezgâh kanadı ve çekmece boş nesnelerdir, kâğıtlar prefab örnekleri. İstasyonla
    /// bütünleşme (damga yönlendirme, karar dizisi, emekli araçlar) <c>Rev3AdmissionMotionTests</c>'te.
    /// </summary>
    public sealed class Rev3CandidateViewTests
    {
        const float Dt = 1f / 240f;
        readonly List<Object> created = new List<Object>();

        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void Clean()
        {
            DeskTarget.Blocked = null;
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Loc.SetLanguage(Loc.Turkish);
        }

        // ---------------------------------------------------------------- kurulum

        sealed class Rig
        {
            public Transform top, drawer;
            public CandidateGroupView view;
            public Transform[] cards;
            public Transform slip;
            public readonly List<int> cardClicks = new List<int>();
            public readonly List<string> replaces = new List<string>();
            public readonly List<AdmissionSound> sounds = new List<AdmissionSound>();
            public int slipClicks;

            public void Advance(float seconds)
            {
                for (float t = 0; t < seconds - 1e-6f; t += Dt) view.Advance(Dt);
            }

            public Collider CardHit(int i) => cards[i].GetComponentInChildren<Collider>(true);
            public Collider SlipHit => slip.GetComponentInChildren<Collider>(true);

            /// <summary>Kartın yerelindeki mm'nin (sol üst köken, y aşağı) dünya noktası.</summary>
            public Vector3 OnCard(int i, Vector2 mm) => cards[i].TransformPoint(new Vector3((mm.x - 74f) / 1000f, (52.5f - mm.y) / 1000f, 0f));

            public Vector3 OnSlip(Vector2 mm) => slip.TransformPoint(new Vector3((mm.x - 105f) / 1000f, (37f - mm.y) / 1000f, 0f));
        }

        Rig Build()
        {
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AdmissionFixtures.CardPrefab);
            var slipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AdmissionFixtures.GroupSlipPrefab);
            if (cardPrefab == null || slipPrefab == null) Assert.Ignore("Aday kartı / grup fişi prefab'ı yok (KOS aşama 2 kurulumu çalışmamış).");
            var r = new Rig();
            var root = new GameObject("Admission station");
            created.Add(root);
            root.transform.SetPositionAndRotation(new Vector3(2.2f, 0.98f, -0.27f), Quaternion.Euler(0f, 90f, 0f));
            r.top = new GameObject("Top").transform;
            r.top.SetParent(root.transform, false);
            r.drawer = new GameObject("Drawer").transform;
            r.drawer.SetParent(root.transform, false);
            r.drawer.localPosition = new Vector3(0.1f, 0.3f, 0.05f);
            var holder = new GameObject("Aday grubu");
            holder.transform.SetParent(root.transform, false);
            r.cards = new Transform[CandidateGroupView.MaxCards];
            for (int i = 0; i < r.cards.Length; i++)
            {
                var card = Object.Instantiate(cardPrefab, holder.transform);
                card.name = "Aday kartı " + (i + 1);
                card.SetActive(false);
                r.cards[i] = card.transform;
            }
            var slip = Object.Instantiate(slipPrefab, holder.transform);
            slip.name = "Grup fişi";
            slip.SetActive(false);
            r.slip = slip.transform;
            r.view = holder.AddComponent<CandidateGroupView>();
            r.view.Configure(r.top, r.drawer, r.cards, r.slip);
            r.view.CardClicked += r.cardClicks.Add;
            r.view.SlipClicked += () => r.slipClicks++;
            r.view.ReplaceClicked += r.replaces.Add;
            r.view.Sound += r.sounds.Add;
            return r;
        }

        static Simulation Game(uint seed, int capacity = 0)
        {
            var b = new Balance { shelterEventsEnabled = false, planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 1, admissionKnockMax = 1 };
            if (capacity > 0) b.boardResidentCapacity = capacity;
            var sim = Simulation.NewGame(seed, b);
            for (int i = 0; i < 8 && sim.Admission.Group.Count == 0; i++)
            {
                Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
                Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
            }
            Assert.Greater(sim.Admission.Group.Count, 0, "kurulum: kapıda aday grubu");
            return sim;
        }

        static CandidateGroupData Group(Simulation sim, string replaceId = null) => AdmissionSnapshotBuilder.Build(sim,
            new AdmissionUi { ReplaceForGroup = AdmissionSnapshotBuilder.GroupKey(sim), ReplaceId = replaceId }).Group;

        /// <summary>Tohum 79: iki kart; tohum 3: üç kart.</summary>
        static CandidateGroupData Cards(int n)
        {
            var g = Group(Game(n == 2 ? 79u : 3u));
            Assert.AreEqual(n, g.Cards.Count, "kurulum: " + n + " kartlı grup");
            return g;
        }

        Rig Shown(CandidateGroupData g)
        {
            var r = Build();
            r.view.SetShown(true);
            r.view.SetInteractive(true);
            r.view.Bind(g, false);
            Physics.SyncTransforms();
            return r;
        }

        static PointerEventData Pointer(GameObject hit, Vector3 world) => new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerCurrentRaycast = new RaycastResult { gameObject = hit, worldPosition = world },
            pointerPressRaycast = new RaycastResult { gameObject = hit, worldPosition = world },
        };

        static void Near(Vector3 expected, Vector3 actual, float tolerance, string message) =>
            Assert.Less((expected - actual).magnitude, tolerance, message + " (beklenen " + expected.ToString("F4") + ", gelen " + actual.ToString("F4") + ")");

        /// <summary>Kâğıdın köşelerinin tezgâh kanadı yerelindeki XZ kutusu (m).</summary>
        static Rect Footprint(Transform top, Transform paper, Vector2 sizeMm, float scale)
        {
            float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
            foreach (int sx in new[] { -1, 1 })
                foreach (int sy in new[] { -1, 1 })
                {
                    var world = paper.position + paper.rotation * new Vector3(sx * sizeMm.x / 2000f * scale, sy * sizeMm.y / 2000f * scale, 0f);
                    var local = top.InverseTransformPoint(world);
                    xMin = Mathf.Min(xMin, local.x); xMax = Mathf.Max(xMax, local.x);
                    zMin = Mathf.Min(zMin, local.z); zMax = Mathf.Max(zMax, local.z);
                    Assert.AreEqual(CandidateGroupView.SurfaceY, local.y, 2e-4f, paper.name + ": kâğıt tezgâh yüzeyinde yatar");
                }
            return Rect.MinMaxRect(xMin, zMin, xMax, zMax);
        }

        // ---------------------------------------------------------------- yerleşim

        /// <summary>
        /// 2 ve 3 kart (Ek 4 · E3 10c; tasarımın K8A karesi, kapi_kabul §3.3): iki kartta sıra <c>rowCenterX</c>'te ortalı ve grup fişi aynı
        /// sırada kartların sağında (<c>slipX</c>, <c>slipZ</c>); üç kartta sıranın sol kenarı aynı, sıra sağa uzar, fiş öne iner
        /// (<c>candidates.three</c>; SORU K8A-S2). Adım kart eni × ölçek + boşluk, kartların dönüşü <c>cardRot</c>. Kâğıt kutuları birbiriyle,
        /// damga rafının izdüşümüyle (<c>admission.stampRack.localPos</c>, gövde 200 × 75,5 mm), MASA tuşuyla (Top yereli (−0,385; −0,225) ± 30 mm)
        /// ve kalemle (<c>admission.pencil</c>, 156 mm) çakışmaz; tezgâhın kenarlarını (x ±0,41; z −0,295 … 0) geçmez. Fazla kart kapalı. Damganın
        /// kullanılmış pozu (<c>admission.stamp.usedLocal</c>) kâğıtların ve rafın dışında.
        /// </summary>
        [Test]
        public void Layout_TwoAndThreeCards_DesignRow_NoOverlap()
        {
            float scale = CandidateGroupView.CardScale;
            Assert.That(scale, Is.InRange(0.5f, 1f), "admission.candidates.cardScale");
            var cardSize = new Vector2(CandidateCardFace.WidthMm, CandidateCardFace.HeightMm);
            var slipSize = new Vector2(CandidateGroupSlipFace.WidthMm, CandidateGroupSlipFace.HeightMm);
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            var rackAt = theme.Vector("admission.stampRack.localPos");
            var rack = Rect.MinMaxRect(rackAt.x - 0.1f, rackAt.z - 0.0378f, rackAt.x + 0.1f, rackAt.z + 0.0377f);
            var key = Rect.MinMaxRect(-0.385f - 0.03f, -0.225f - 0.03f, -0.385f + 0.03f, -0.225f + 0.03f);
            var eraser = theme.Vector("admission.pencil.eraserLocal");
            float toward = theme.NumberOf("admission.pencil.towardDeg", 21f) * Mathf.Deg2Rad;
            var penA = new Vector2(eraser.x, eraser.z);
            var penB = penA + new Vector2(Mathf.Sin(toward), -Mathf.Cos(toward)) * 0.1565f;
            foreach (int n in new[] { 2, 3 })
            {
                var r = Shown(Cards(n));
                Assert.IsTrue(r.view.Shown);
                Assert.AreEqual(n, r.view.CardCount);
                var boxes = new List<Rect>();
                float sum = 0f;
                for (int i = 0; i < CandidateGroupView.MaxCards; i++)
                {
                    Assert.AreEqual(i < n, r.cards[i].gameObject.activeSelf, n + " kart: kart " + i);
                    if (i >= n) continue;
                    var local = r.top.InverseTransformPoint(r.cards[i].position);
                    Near(CandidateGroupView.CardLocal(i, n), local, 1e-5f, n + " kart: kart " + i + " yeri");
                    Assert.AreEqual(scale, r.cards[i].localScale.x, 1e-6f, "kart ölçeği temadan");
                    Assert.Greater(Vector3.Dot(r.cards[i].rotation * Vector3.back, r.top.up), 0.999f, "kartın yüzü yukarı");
                    var want = r.top.rotation * AdmissionStation.PaperRotation(Vector3.up, Vector3.forward, CandidateGroupView.CardRotDeg(i));
                    Assert.Less(Quaternion.Angle(want, r.cards[i].rotation), 0.01f, n + " kart: kart " + i + " dönüşü cardRot");
                    sum += local.x;
                    boxes.Add(Footprint(r.top, r.cards[i], cardSize, scale));
                    Assert.AreSame(r.cards[i], r.view.PaperOf(AdmissionPaper.Candidate, i));
                    Assert.IsNotNull(r.view.CardFace(i).Data, "kart yüzü bağlandı");
                    Assert.IsFalse(r.view.CardFace(i).Overflowing, "kart " + i + " taşmaz");
                }
                Assert.IsNull(r.view.PaperOf(AdmissionPaper.Candidate, n), "olmayan kart");
                if (n == 2) Assert.AreEqual(CandidateGroupView.RowCenterX, sum / n, 1e-5f, "iki kart: sıra rowCenterX'te ortalı");
                else Assert.AreEqual(CandidateGroupView.CardLocal(0, 2).x, CandidateGroupView.CardLocal(0, 3).x, 1e-6f, "üç kart: sıranın sol kenarı aynı");
                float pitch = (CandidateCardFace.WidthMm * scale + CandidateGroupView.GapMm) / 1000f;
                Assert.AreEqual(pitch, CandidateGroupView.CardLocal(1, n).x - CandidateGroupView.CardLocal(0, n).x, 1e-6f, "adım = kart eni + boşluk");
                for (int i = 0; i < boxes.Count; i++)
                    for (int k = i + 1; k < boxes.Count; k++) Assert.IsFalse(boxes[i].Overlaps(boxes[k]), n + " kart: " + i + " ve " + k + " çakışıyor");

                Assert.IsTrue(r.slip.gameObject.activeSelf, "grup fişi görünür");
                Near(CandidateGroupView.SlipLocalFor(n), r.top.InverseTransformPoint(r.slip.position), 1e-5f, "fişin yeri");
                if (n == 2) Near(CandidateGroupView.SlipLocal, CandidateGroupView.SlipLocalFor(2), 1e-6f, "iki kartta fiş slipX/slipZ'de");
                Assert.AreSame(r.slip, r.view.PaperOf(AdmissionPaper.GroupSlip, 0));
                var slipBox = Footprint(r.top, r.slip, slipSize, 1f);
                foreach (var box in boxes)
                {
                    Assert.IsFalse(box.Overlaps(slipBox), n + " kart: kart fişle çakışıyor");
                    if (n == 2) Assert.Greater(slipBox.xMin, box.xMax, "iki kart: fiş kartların sağında (aynı sırada)");
                    else Assert.Greater(box.yMin, slipBox.yMax, "üç kart: fiş kartların önünde (oyuncuya yakın)");
                }
                foreach (var box in boxes.Concat(new[] { slipBox }))
                {
                    Assert.IsFalse(box.Overlaps(rack), n + " kart: damga rafının üstüne biner (" + box + " ↔ raf " + rack + ")");
                    Assert.IsFalse(box.Overlaps(key), n + " kart: MASA tuşuna girer");
                    for (int sIdx = 0; sIdx <= 20; sIdx++)
                    {
                        var q = Vector2.Lerp(penA, penB, sIdx / 20f);
                        Assert.IsFalse(box.Contains(q), n + " kart: kalemin üstüne biner (" + q.ToString("F3") + ")");
                    }
                    Assert.GreaterOrEqual(box.xMin, -0.41f, n + " kart: tezgâhın sol kenarı");
                    Assert.LessOrEqual(box.xMax, 0.41f, n + " kart: tezgâhın sağ kenarı");
                    Assert.GreaterOrEqual(box.yMin, -0.295f, n + " kart: tezgâhın ön kenarından taşmaz");
                    Assert.LessOrEqual(box.yMax, 0f, n + " kart: tezgâhın menteşe kenarını geçmez");
                }
                // Ek 4 · E3 10 düzeltmesi (doğrulayıcının bulgusu 3): damganın 'kullanılmış' pozu (admission.stamp.usedLocal; damga gövdesi
                // 54 × 32 mm, yaw UsedYaw) kâğıtların ve rafın izdüşümünün dışında, keçenin (x ±0,39; z −0,2675 … −0,0175) üstünde
                var used = StampDecision.UsedLocal;
                float usedYaw = Mathf.Abs(StampDecision.UsedYaw) * Mathf.Deg2Rad;
                float uhx = 0.027f * Mathf.Cos(usedYaw) + 0.016f * Mathf.Sin(usedYaw), uhz = 0.027f * Mathf.Sin(usedYaw) + 0.016f * Mathf.Cos(usedYaw);
                var usedBox = Rect.MinMaxRect(used.x - uhx, used.z - uhz, used.x + uhx, used.z + uhz);
                foreach (var box in boxes.Concat(new[] { slipBox, rack }))
                    Assert.IsFalse(box.Overlaps(usedBox), n + " kart: kullanılmış damga " + usedBox + " ↔ " + box);
                Assert.IsTrue(usedBox.xMin >= -0.39f && usedBox.xMax <= 0.39f && usedBox.yMin >= -0.2675f && usedBox.yMax <= -0.0175f,
                    n + " kart: kullanılmış damga keçenin üstünde " + usedBox);
                Assert.AreEqual(n + " ADAY", r.view.SlipFace.Title.text);
            }
        }

        /// <summary>Kâğıdın köşelerinin tezgâh kanadı yerelindeki XZ noktaları (döndürülmüş dikdörtgen, çevre sırasıyla).</summary>
        static Vector2[] Corners2(Transform top, Transform paper, Vector2 sizeMm, float scale)
        {
            var c = new Vector2[4];
            int k = 0;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var local = top.InverseTransformPoint(paper.position + paper.rotation * new Vector3(sx * sizeMm.x / 2000f * scale, sy * sizeMm.y / 2000f * scale, 0f));
                c[k++] = new Vector2(local.x, local.z);
            }
            return c;
        }

        /// <summary>İki dışbükey dörtgen (XZ) kesişiyor mu (ayırma ekseni).</summary>
        static bool Overlaps(Vector2[] a, Vector2[] b)
        {
            foreach (var poly in new[] { a, b })
                for (int i = 0; i < poly.Length; i++)
                {
                    var e = poly[(i + 1) % poly.Length] - poly[i];
                    var axis = new Vector2(-e.y, e.x);
                    float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
                    foreach (var p in a) { float d = Vector2.Dot(p, axis); aMin = Mathf.Min(aMin, d); aMax = Mathf.Max(aMax, d); }
                    foreach (var p in b) { float d = Vector2.Dot(p, axis); bMin = Mathf.Min(bMin, d); bMax = Mathf.Max(bMax, d); }
                    if (aMax < bMin || bMax < aMin) return false;
                }
            return true;
        }

        /// <summary>
        /// Ek 4 · E3 12ab (adım 10'un devri): kullanılmış damga keçeye oturur (<c>admission.stamp.usedLocal</c> y 0,003: damganın kökü lastik yüzün
        /// ortası, keçe Top yerelinde 0,003) ve basış → kullanılmış poz yolu (<see cref="StampDecision.UsedPathPoint"/>, kavis
        /// <c>admission.stamp.arcMm</c>) iki ve üç kartta, KABUL'de her kartın iz merkezinden, GERİ ÇEVİR'de fişten başlayarak: damganın 54 × 32 mm'lik
        /// tabanı komşu kâğıtların ≥ 0,5 mm üstünden geçer, kendi kâğıdının altına ve keçenin altına inmez, damga rafının izdüşümüne (gövde
        /// 200 × 75,5 mm; içinde öbür damga ayakta) hiç girmez. Yolun sonu kullanılmış poz. Katlanışta damga raf ve araçlarla birlikte anında gizlenip
        /// rafına döner (<c>AdmissionStation.StartFold</c>; hareketli yol yok).
        /// </summary>
        [Test]
        public void UsedStamp_PathClearsPapersAndRack()
        {
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            const float FeltY = 0.003f, PaperClearM = 0.0005f;
            var used = StampDecision.UsedLocal;
            Assert.AreEqual(FeltY, used.y, 1e-5f, "kullanılmış damga keçeye oturur (Top yereli y 0,003)");
            Assert.Greater(StampDecision.UsedArcMm, 0f, "yolun kavisi tokendan (admission.stamp.arcMm)");
            var usedRot = Quaternion.Euler(0f, StampDecision.UsedYaw, 0f);
            var rackAt = theme.Vector("admission.stampRack.localPos");
            var rack = new[] { new Vector2(rackAt.x - 0.1f, rackAt.z - 0.0378f), new Vector2(rackAt.x + 0.1f, rackAt.z - 0.0378f),
                new Vector2(rackAt.x + 0.1f, rackAt.z + 0.0377f), new Vector2(rackAt.x - 0.1f, rackAt.z + 0.0377f) };
            var cardSize = new Vector2(CandidateCardFace.WidthMm, CandidateCardFace.HeightMm);
            var slipSize = new Vector2(CandidateGroupSlipFace.WidthMm, CandidateGroupSlipFace.HeightMm);
            foreach (int n in new[] { 2, 3 })
            {
                var r = Shown(Cards(n));
                var papers = new List<Vector2[]>();
                for (int i = 0; i < n; i++) papers.Add(Corners2(r.top, r.cards[i], cardSize, CandidateGroupView.CardScale));
                papers.Add(Corners2(r.top, r.slip, slipSize, 1f));
                for (int target = 0; target <= n; target++)
                {
                    bool slip = target == n;
                    var choice = slip ? StampChoice.Reject : StampChoice.Admit;
                    var paper = slip ? r.slip : r.cards[target];
                    string tag = n + " kart, " + (slip ? "GERİ ÇEVİR fişte" : "KABUL kart " + target);
                    Assert.IsTrue(r.view.AcceptStamp(choice, paper.position), tag + ": hedef kabul edilir");
                    var press = r.view.StampPose(choice);
                    var from = r.top.InverseTransformPoint(press.position);
                    var fromRot = Quaternion.Inverse(r.top.rotation) * press.rotation;
                    float minPaper = float.MaxValue;
                    for (int s = 0; s <= 200; s++)
                    {
                        float e = s / 200f;
                        var pos = StampDecision.UsedPathPoint(from, used, Vector3.up, e);
                        var rot = Quaternion.SlerpUnclamped(fromRot, usedRot, e);
                        var foot = new Vector2[4];
                        int k = 0;
                        foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        {
                            var q = pos + rot * new Vector3(sx * 0.027f, 0f, sz * 0.016f);
                            foot[k++] = new Vector2(q.x, q.z);
                        }
                        Assert.GreaterOrEqual(pos.y, FeltY - 1e-5f, tag + ": e " + e.ToString("0.000") + " keçenin altına iner");
                        Assert.IsFalse(Overlaps(foot, rack), tag + ": e " + e.ToString("0.000") + " damga rafının izdüşümüne girer (" + pos.ToString("F4") + ")");
                        for (int p = 0; p < papers.Count; p++)
                        {
                            if (!Overlaps(foot, papers[p])) continue;
                            if (p == target) { Assert.GreaterOrEqual(pos.y, CandidateGroupView.SurfaceY - 1e-4f, tag + ": kendi kâğıdının altına iner"); continue; }
                            minPaper = Mathf.Min(minPaper, pos.y - CandidateGroupView.SurfaceY);
                            Assert.GreaterOrEqual(pos.y, CandidateGroupView.SurfaceY + PaperClearM, tag + ": e " + e.ToString("0.000") + " kâğıt " + p + "'nin içinden geçer (" + pos.ToString("F4") + ")");
                        }
                    }
                    Near(used, StampDecision.UsedPathPoint(from, used, Vector3.up, 1f), 1e-6f, tag + ": yolun sonu kullanılmış poz");
                    TestContext.Out.WriteLine(tag + ": komşu kâğıtlardan en az " + (minPaper == float.MaxValue ? "—" : (minPaper * 1000f).ToString("0.0") + " mm") + " yukarıda");
                }
            }
        }

        /// <summary>Görünürlük ve çarpıştırıcılar: kanat inik değilken (SetShown false) ya da veri yokken kâğıt yok; çarpıştırıcılar yalnız etkileşimliyken açık.</summary>
        [Test]
        public void Shown_AndColliders_FollowTheStation()
        {
            var r = Build();
            var g = Cards(3);
            r.view.Bind(g, false);
            Assert.IsFalse(r.view.Shown, "kanat inmeden görünmez");
            Assert.IsTrue(r.cards.All(c => !c.gameObject.activeSelf) && !r.slip.gameObject.activeSelf);
            Assert.IsNull(r.view.PaperOf(AdmissionPaper.Candidate, 0));
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, r.top.TransformPoint(CandidateGroupView.CardLocal(0, 3))), "görünmeyen karta damga bırakılmaz");

            r.view.SetShown(true);
            Assert.IsTrue(r.view.Shown);
            Assert.IsTrue(r.cards.All(c => c.gameObject.activeSelf) && r.slip.gameObject.activeSelf);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => !r.CardHit(i).enabled) && !r.SlipHit.enabled, "etkileşim kapalıyken çarpıştırıcı kapalı");
            r.view.ClickCollider(r.CardHit(0));
            r.view.ClickSlip(-1);
            Assert.IsEmpty(r.cardClicks);
            Assert.AreEqual(0, r.slipClicks, "etkileşim kapalıyken tık yok");

            r.view.SetInteractive(true);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => r.CardHit(i).enabled) && r.SlipHit.enabled);
            r.view.SetShown(false);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => !r.CardHit(i).enabled) && !r.SlipHit.enabled, "kanat katlanınca kapanır");
            Assert.IsTrue(r.cards.All(c => !c.gameObject.activeSelf));

            r.view.SetShown(true);
            r.view.Bind(null, false);
            Assert.IsFalse(r.view.Shown, "veri yok");
            Assert.IsNull(r.view.Data);
            Assert.AreEqual(0, r.view.CardCount);
            Assert.IsTrue(r.cards.All(c => !c.gameObject.activeSelf) && !r.slip.gameObject.activeSelf);

            // İki kartlı grupta üçüncü kartın çarpıştırıcısı kapalı kalır
            r.view.Bind(Cards(2), false);
            Assert.IsTrue(r.CardHit(0).enabled && r.CardHit(1).enabled);
            Assert.IsFalse(r.CardHit(2).enabled);
            Assert.IsFalse(r.cards[2].gameObject.activeSelf);
        }

        // ---------------------------------------------------------------- damga

        /// <summary>
        /// KABUL yalnız bir kartın üstüne bırakılır (hedef kart saklanır: <c>StampCandidateId</c>), GERİ ÇEVİR yalnız fişin üstüne; KISITLI ve
        /// YARDIM hiçbir yere. Kartların arası, tezgâhın boşu ve kâğıdın 30 mm'den yükseği hedef değildir. Basış pozu hedefin iz merkezinde,
        /// yüzeyin 0,2 mm üstünde. Yeni grup hedefi sıfırlar.
        /// </summary>
        [Test]
        public void AcceptStamp_AdmitOnCard_RejectOnSlipOnly()
        {
            var g = Cards(3);
            var r = Shown(g);
            Assert.IsNull(r.view.StampCandidateId, "damga basılmadan hedef yok");
            var slipCentre = r.OnSlip(new Vector2(105, 37));
            for (int i = 0; i < 3; i++)
            {
                var centre = r.cards[i].position;
                Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, centre), "KABUL kart " + i);
                Assert.AreEqual(g.Cards[i].Id, r.view.StampCandidateId, "hedef basılan kart");
                Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, r.OnCard(i, new Vector2(4, 4))), "kartın köşesi de kart");
                Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, centre + r.top.up * 0.025f), "25 mm yukarıdan bırakılabilir");
                Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, centre + r.top.up * 0.04f), "40 mm yukarısı kart değil");
                Assert.IsFalse(r.view.AcceptStamp(StampChoice.Reject, centre), "GERİ ÇEVİR karta basılmaz");
                Assert.IsFalse(r.view.AcceptStamp(StampChoice.Restricted, centre), "KISITLI kullanılmıyor");
                Assert.IsFalse(r.view.AcceptStamp(StampChoice.Aid, centre), "YARDIM kullanılmıyor");
                Assert.AreEqual(g.Cards[i].Id, r.view.StampCandidateId, "reddedilen bırakış hedefi değiştirmez");

                var pose = r.view.StampPose(StampChoice.Admit);
                var face = r.view.CardFace(i);
                Near(r.OnCard(i, face.ImpressionCenterMm) + r.top.up * 0.0002f, pose.position, 1e-4f, "basış pozu kart " + i + " iz merkezinde");
                Assert.Greater(Vector3.Dot(pose.rotation * Vector3.up, r.top.up), 0.999f, "damga dik");
            }
            // Kartların arası ve tezgâhın boşu
            var between = (r.cards[0].position + r.cards[1].position) / 2f;
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, between), "iki kartın arası (8 mm boşluk) kart değil");
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, r.top.TransformPoint(0.3f, CandidateGroupView.SurfaceY, -0.1f)), "tezgâhın boşu");
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, slipCentre), "KABUL fişe basılmaz");

            Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, r.cards[2].position));
            Assert.IsTrue(r.view.AcceptStamp(StampChoice.Reject, slipCentre), "GERİ ÇEVİR fişe");
            Assert.IsNull(r.view.StampCandidateId, "fiş hedefken kart hedefi yok");
            Assert.IsTrue(r.view.AcceptStamp(StampChoice.Reject, r.OnSlip(new Vector2(180, 50))), "fişin sağ bloğu da fiş");
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Reject, r.OnSlip(new Vector2(105, 37)) + r.top.up * 0.04f));
            var pass = r.view.StampPose(StampChoice.Reject);
            Near(r.OnSlip(r.view.SlipFace.StampCenterMm) + r.top.up * 0.0002f, pass.position, 1e-4f, "GERİ ÇEVİR izi sol bloğun ortasında");
            Assert.IsTrue(r.view.SlipFace.InStampArea(r.view.SlipMm(pass.position)), "basış noktası damga alanında");

            // Yeni grup: hedef sıfır; aynı grubun yeniden bağlanması hedefi korur
            Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, r.cards[1].position));
            r.view.Bind(g, false);
            Assert.AreEqual(g.Cards[1].Id, r.view.StampCandidateId, "aynı grup: hedef kalır");
            var other = Cards(2);
            Assert.AreNotEqual(g.Key, other.Key = "group:9:" + other.Cards[0].Id, "kurulum: başka grup (anahtar geliş vardiyası + ilk aday)");
            r.view.Bind(other, false);
            Assert.IsNull(r.view.StampCandidateId, "yeni grup hedefi sıfırlar");
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, r.top.TransformPoint(CandidateGroupView.CardLocal(2, 3))), "iki kartlı grupta üçüncü kartın yeri boş");
        }

        // ---------------------------------------------------------------- tık ve üzerine gelme

        /// <summary>
        /// Karta tık okuma (<c>CardClicked</c>), fişe tık okuma (<c>SlipClicked</c>), dolu sığınakta fişin satırına tık yollanacak kişi
        /// (<c>ReplaceClicked</c>, kişi kimliği). Gerçek işaretçi olayı vuruş noktasını satıra çevirir. Üzerine gelme başlığı ve satırı veriden.
        /// </summary>
        [Test]
        public void Click_Row_RaisesReplace_ClickCard_RaisesPaper()
        {
            var sim = Game(79, capacity: 8);
            var g = Group(sim);
            Assert.IsTrue(g.Full);
            var r = Shown(g);
            Assert.AreEqual(8, r.view.SlipFace.RowCount);

            for (int i = 0; i < g.Cards.Count; i++) r.view.ClickCollider(r.CardHit(i));
            CollectionAssert.AreEqual(Enumerable.Range(0, g.Cards.Count), r.cardClicks, "kart tıkı dizinle");
            r.view.ClickCollider(r.SlipHit);
            Assert.AreEqual(1, r.slipClicks, "fişe (satır dışı) tık okuma");
            Assert.IsEmpty(r.replaces);

            // Satır: işaretçi olayının dünya noktasından
            for (int row = 0; row < 8; row++)
            {
                var world = r.OnSlip(r.view.SlipFace.RowRect(row).center);
                Assert.AreEqual(row, r.view.SlipFace.RowAt(r.view.SlipMm(world)), "dünya noktası → satır " + row);
                var e = Pointer(r.SlipHit.gameObject, world);
                r.view.OnPointerDown(e);
                r.view.OnPointerClick(e);
            }
            CollectionAssert.AreEqual(g.Replace.Select(x => x.Id), r.replaces, "her satır kendi kişisini bildirir");
            Assert.AreEqual(1, r.slipClicks, "satır tıkı okuma saymaz");

            // Sol blok ve yer başlığı: okuma
            var left = Pointer(r.SlipHit.gameObject, r.OnSlip(new Vector2(30, 40)));
            r.view.OnPointerDown(left);
            r.view.OnPointerClick(left);
            Assert.AreEqual(2, r.slipClicks);
            Assert.AreEqual(8, r.replaces.Count);

            // Karta işaretçi tıkı; sağ tuş ve sürükleme tık değildir; basılan ile bırakılan farklıysa tık yok
            var onCard = Pointer(r.CardHit(1).gameObject, r.cards[1].position);
            r.view.OnPointerDown(onCard);
            r.view.OnPointerClick(onCard);
            Assert.AreEqual(1, r.cardClicks.Last());
            int clicks = r.cardClicks.Count;
            var right = Pointer(r.CardHit(0).gameObject, r.cards[0].position);
            right.button = PointerEventData.InputButton.Right;
            r.view.OnPointerDown(right);
            r.view.OnPointerClick(right);
            var drag = Pointer(r.CardHit(0).gameObject, r.cards[0].position);
            drag.dragging = true;
            r.view.OnPointerDown(drag);
            r.view.OnPointerClick(drag);
            r.view.OnPointerDown(Pointer(r.CardHit(0).gameObject, r.cards[0].position));
            r.view.OnPointerClick(Pointer(r.CardHit(1).gameObject, r.cards[1].position));
            Assert.AreEqual(clicks, r.cardClicks.Count, "sağ tuş, sürükleme ve kayan basış tık değil");

            // Oda kilitliyken tık yok
            DeskTarget.Blocked = () => true;
            r.view.OnPointerDown(onCard);
            r.view.OnPointerClick(onCard);
            Assert.AreEqual(clicks, r.cardClicks.Count, "oda kilitliyken tık yok");
            DeskTarget.Blocked = null;

            // Seçilemeyen satır bildirilmez
            g.Replace[2].Enabled = false;
            g.Replace[2].Reason = "Yollanacak canlı bir sakin seç.";
            r.view.ClickSlip(2);
            Assert.AreEqual(8, r.replaces.Count, "kapalı satır tık vermez");

            // Üzerine gelme: kart → ad + KABUL satırı; satır → kişi adı + ipucu (kapalıysa gerekçe); fişin geri kalanı → KAPI FİŞİ
            r.view.OnPointerEnter(Pointer(r.CardHit(0).gameObject, r.cards[0].position));
            Assert.AreEqual(g.Cards[0].Name, r.view.HoverTitle);
            Assert.AreEqual(g.Cards[0].HoverLine, r.view.Line);
            r.view.OnPointerMove(Pointer(r.SlipHit.gameObject, r.OnSlip(r.view.SlipFace.RowRect(5).center)));
            Assert.AreEqual(g.Replace[5].Name, r.view.HoverTitle);
            Assert.AreEqual("Tıkla: yollanacak kişi olarak işaretle.", r.view.Line);
            r.view.OnPointerMove(Pointer(r.SlipHit.gameObject, r.OnSlip(r.view.SlipFace.RowRect(2).center)));
            Assert.AreEqual("Yollanacak canlı bir sakin seç.", r.view.Line, "kapalı satırın gerekçesi");
            r.view.OnPointerMove(Pointer(r.SlipHit.gameObject, r.OnSlip(new Vector2(30, 40))));
            Assert.AreEqual("KAPI FİŞİ", r.view.HoverTitle);
            Assert.AreEqual(g.SlipHoverLine, r.view.Line);
            r.view.OnPointerExit(Pointer(null, Vector3.zero));
            Assert.IsNull(r.view.HoverTitle);
            Assert.IsNull(r.view.Line);
        }

        // ---------------------------------------------------------------- izler ve karar dizisi

        /// <summary>İz verisi yüzlere geçer: KABUL izi yalnız damgalanan kartta, GERİ ÇEVİR izi fişte; animasyonlu bağlamada 0'dan başlar.</summary>
        [Test]
        public void Bind_Impressions_OnTheStampedCardAndSlip()
        {
            var sim = Game(3);
            var g = Group(sim);
            var r = Shown(g);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => !r.view.CardFace(i).ImpressionVisible));
            Assert.IsFalse(r.view.SlipFace.StampVisible);

            var stamped = Group(sim);
            AdmissionSnapshotBuilder.StampCard(stamped, stamped.Cards[1].Id, sim.B);
            r.view.Bind(stamped, true);
            Assert.IsTrue(r.view.CardFace(1).ImpressionVisible);
            Assert.IsFalse(r.view.CardFace(0).ImpressionVisible);
            Assert.IsFalse(r.view.CardFace(2).ImpressionVisible);
            Assert.AreEqual(0f, r.view.CardFace(1).ImpressionGroup.alpha, 1e-6f, "basışın başı");
            r.view.CardFace(1).Advance(1f);
            Assert.AreEqual(1f, r.view.CardFace(1).ImpressionGroup.alpha, 1e-6f);
            r.view.Bind(stamped, true);
            Assert.AreEqual(1f, r.view.CardFace(1).ImpressionGroup.alpha, 1e-6f, "aynı iz yeniden oynamaz");

            var passed = Group(sim);
            AdmissionSnapshotBuilder.StampPass(passed);
            r.view.Bind(passed, false);
            Assert.IsTrue(r.view.SlipFace.StampVisible);
            Assert.AreEqual("GERİ ÇEVRİLDİ", r.view.SlipFace.StampText.text);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => !r.view.CardFace(i).ImpressionVisible), "izsiz veri izi kaldırır");
        }

        /// <summary>
        /// Karar dizisi: <c>Stow</c> görünen bütün kâğıtları o anki pozundan kaldırma çerçevesine (<c>StowLocal</c>; oyunda pirinç ağız, burada sahte çekmece) kaldırır (<c>DocDrop</c> bir kez, çarpıştırıcılar
        /// kapalı, damga ve tık yok), süre sonunda kâğıtlar çekmece pozunda üst üste (Ek 4 · E3 10b düzeltmesinden beri giriş noktası varsa
        /// ağza girince gizli); <c>HideAll</c> gizler ve veriyi, hedefi sıfırlar.
        /// </summary>
        [Test]
        public void Stow_ThenHide()
        {
            var g = Cards(3);
            var r = Shown(g);
            Assert.IsTrue(r.view.AcceptStamp(StampChoice.Admit, r.cards[0].position));
            var start = r.cards[0].position;
            r.view.Stow(0.2f);
            Assert.IsTrue(r.view.Moving);
            CollectionAssert.AreEqual(new[] { AdmissionSound.DocDrop }, r.sounds);
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => !r.CardHit(i).enabled) && !r.SlipHit.enabled, "kalkarken tıklanmaz");
            Assert.IsFalse(r.view.AcceptStamp(StampChoice.Admit, r.cards[0].position), "kalkarken damga bırakılmaz");
            r.view.ClickCollider(r.CardHit(0));
            Assert.IsEmpty(r.cardClicks);
            r.view.Stow(0.2f);
            Assert.AreEqual(1, r.sounds.Count, "ikinci Stow yok sayılır");

            r.Advance(0.1f);
            var mid = r.cards[0].position;
            Assert.Greater((mid - start).magnitude, 0.01f, "yolda");
            r.Advance(0.15f);
            Assert.IsFalse(r.view.Moving);
            // Ek 4 · E3 10b düzeltmesi: giriş noktası varsa (lipAt > 0) kâğıtlar ağza girince gizlenir; yoksa (1.4) çekmece kapanana dek görünür
            bool mouth = CandidateGroupView.LipAt > 0f;
            for (int i = 0; i < 3; i++)
            {
                var expected = r.drawer.TransformPoint(CandidateGroupView.StowLocal + new Vector3(0f, CandidateGroupView.StowStepM * (i + 1), 0f));
                Near(expected, r.cards[i].position, 1e-4f, "kart " + i + " çekmece pozunda");
                Assert.AreEqual(!mouth, r.cards[i].gameObject.activeSelf, mouth ? "ağza giren kart gizli" : "çekmece kapanana dek görünür");
            }
            Near(r.drawer.TransformPoint(CandidateGroupView.StowLocal + new Vector3(0f, CandidateGroupView.StowStepM * (CandidateGroupView.MaxCards + 1), 0f)),
                r.slip.position, 1e-4f, "fiş çekmece pozunda, en üstte");
            Assert.AreEqual(!mouth, r.slip.gameObject.activeSelf, mouth ? "ağza giren fiş gizli" : "çekmece kapanana dek görünür");
            Assert.AreEqual(g.Cards[0].Id, r.view.StampCandidateId, "hedef karar bitene dek durur");

            r.view.HideAll();
            Assert.IsTrue(r.cards.All(c => !c.gameObject.activeSelf) && !r.slip.gameObject.activeSelf);
            Assert.IsNull(r.view.Data);
            Assert.IsNull(r.view.StampCandidateId);
            Assert.IsFalse(r.view.Shown);
            Assert.IsNull(r.view.CardFace(0).Data, "yüzler boşaldı");

            // Sonraki grup tezgâhta, çekmecede değil
            r.view.Bind(Cards(2), false);
            Near(CandidateGroupView.CardLocal(0, 2), r.top.InverseTransformPoint(r.cards[0].position), 1e-5f, "yeni grup tezgâhta");
            Assert.IsTrue(r.CardHit(0).enabled);
            Assert.IsTrue(r.cards[0].gameObject.activeSelf && r.cards[1].gameObject.activeSelf && r.slip.gameObject.activeSelf, "yeni grubun kâğıtları görünür");
        }

        /// <summary>
        /// Ek 4 · E3 10b düzeltmesi (doğrulayıcının bulgusu 1): sahnenin ölçüleriyle (Top istasyonun (0; 0; −0,085)'inde, kaldırma çerçevesi
        /// pirinç ağız çapası <c>admission.mouth.local</c>'da) kâğıtlar ağza giden yolda keçenin altına inmez: görünen her karede kâğıt Top yerelinde
        /// dinlenme yüksekliğinde ya da üstündedir (<see cref="CandidateGroupView.SurfaceY"/>) ve ağza yaklaşır; giriş noktasına (<c>lipLocal</c>,
        /// <c>lipAt</c>) gelince kâğıtların hepsi aynı karede gizlenir (yarım görünen grup yok), dizi sonuna dek gizli kalır ve yol ağzın içinde
        /// (<c>stowLocal</c>) biter. İki ve üç kartlı grup.
        /// </summary>
        [Test]
        public void Stow_StaysOnFeltUntilMouth_ThenHidden()
        {
            Assert.Greater(CandidateGroupView.LipAt, 0f, "admission.mouth.lipAt");
            var mouthLocal = SiginakTheme.Active.Vector("admission.mouth.local");
            foreach (int n in new[] { 2, 3 })
            {
                var r = Shown(Cards(n));
                r.top.localPosition = new Vector3(0f, 0f, -0.085f);
                r.drawer.localPosition = mouthLocal;
                r.drawer.localRotation = Quaternion.identity;
                r.Advance(Dt);
                var papers = r.cards.Take(n).Concat(new[] { r.slip }).ToArray();
                int[] stack = Enumerable.Range(0, n).Concat(new[] { CandidateGroupView.MaxCards }).ToArray();
                var lip = stack.Select(i => r.drawer.TransformPoint(CandidateGroupView.LipLocal + new Vector3(0f, CandidateGroupView.StowStepM * (i + 1), 0f))).ToArray();
                var rest = papers.Select(p => p.position).ToArray();
                var last = (Vector3[])rest.Clone();
                r.view.Stow(0.2f);
                bool hidden = false;
                int visibleFrames = 0;
                for (float t = 0f; t < 0.26f; t += Dt)
                {
                    r.view.Advance(Dt);
                    int active = papers.Count(p => p.gameObject.activeSelf);
                    Assert.IsTrue(active == 0 || active == papers.Length, n + " kart: kâğıtlar ağza birlikte girer (t " + t.ToString("0.000") + ")");
                    if (active == 0) { hidden = true; continue; }
                    Assert.IsFalse(hidden, n + " kart: ağza giren kâğıt yeniden görünmez");
                    visibleFrames++;
                    for (int k = 0; k < papers.Length; k++)
                    {
                        float h = r.top.InverseTransformPoint(papers[k].position).y;
                        Assert.GreaterOrEqual(h, CandidateGroupView.SurfaceY - 1e-5f, n + " kart: kâğıt " + k + " keçenin altına inmez (t " + t.ToString("0.000") + ")");
                        Assert.LessOrEqual(Vector3.Distance(papers[k].position, lip[k]), Vector3.Distance(last[k], lip[k]) + 1e-5f, "kâğıt " + k + " ağza yaklaşır");
                        last[k] = papers[k].position;
                    }
                }
                Assert.IsTrue(hidden, n + " kart: kâğıtlar ağza girdi");
                Assert.Greater(visibleFrames, 10, "kayış görünür");
                Assert.IsFalse(r.view.Moving);
                for (int k = 0; k < papers.Length; k++)
                {
                    Assert.Less(Vector3.Distance(last[k], lip[k]), 0.02f, n + " kart: kâğıt " + k + " son görünen karede giriş noktasının 2 cm içinde");
                    Assert.Greater(Vector3.Distance(rest[k], lip[k]), 0.05f, "kâğıt " + k + " tezgâhın üstünden kayar");
                    Near(r.drawer.TransformPoint(CandidateGroupView.StowLocal + new Vector3(0f, CandidateGroupView.StowStepM * (stack[k] + 1), 0f)), papers[k].position, 1e-4f,
                        n + " kart: kâğıt " + k + " ağzın içinde");
                    Assert.IsFalse(papers[k].gameObject.activeSelf, "dizi sonuna dek gizli");
                }
            }
        }
    }
}
