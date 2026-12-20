using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G4b · şart işaretlerinin düzlem dökümü (<see cref="RaidRuleMarkLayout"/>): aynı türün komşu kareleri tek dikdörtgende birleşir
    /// (tasarımın tek düzlemle çizdiği nesnelerde: oluk, havuz, soğuk koridor, yürüyen yol), farklı türler hiç birleşmez; her işaretli kare
    /// tam bir düzlemde; dokunun tarifi (hâl, desen, simge, yön) tasarımın kartlarındaki gibi (<c>astates8.js</c> A1, A3, A5, A7, A9, A11, E1).
    /// Core'un odaları (bütün olaylar, birkaç tohum ve tur) aynı kurala uyar.
    /// </summary>
    public sealed class RaidRuleMarkLayoutTests
    {
        static readonly Baskin.HazardLine[] NoLines = new Baskin.HazardLine[0];

        static List<RaidRuleMarkLayout.Plane> Planes(RaidRuleMarkLayout.Context ctx, params (string kind, int x, int y)[] marks) =>
            RaidRuleMarkLayout.Planes(marks, NoLines, ctx);

        static (string kind, int x, int y)[] Of(string kind, params (int x, int y)[] cells) => cells.Select(c => (kind, c.x, c.y)).ToArray();

        static (int x, int y)[] Block(int x, int y, int w, int d) =>
            Enumerable.Range(0, d).SelectMany(j => Enumerable.Range(0, w).Select(i => (x + i, y + j))).ToArray();

        /// <summary>Dikdörtgenler girdiyi tam örter: her kare tek dikdörtgende, dikdörtgenin her karesi girdide.</summary>
        static void AssertTiles(IEnumerable<(int x, int y)> cells, List<(int x, int y, int w, int d)> rects, string what)
        {
            var want = new HashSet<(int, int)>(cells);
            var seen = new HashSet<(int, int)>();
            foreach (var r in rects)
            {
                Assert.That(r.w, Is.GreaterThan(0), what);
                Assert.That(r.d, Is.GreaterThan(0), what);
                for (int j = 0; j < r.d; j++)
                    for (int i = 0; i < r.w; i++)
                    {
                        var c = (r.x + i, r.y + j);
                        Assert.IsTrue(want.Contains(c), what + ": " + c + " girdide yok");
                        Assert.IsTrue(seen.Add(c), what + ": " + c + " iki dikdörtgende");
                    }
            }
            Assert.AreEqual(want.Count, seen.Count, what + ": örtülmeyen kare");
        }

        [Test]
        public void Rects_SameKindNeighbours_FormOneRectangle()
        {
            // Havuz (A7): 2 × 2 ve 2 × 3 iki ayrı dikdörtgen
            var pools = Block(2, 3, 2, 2).Concat(Block(5, 2, 2, 3)).ToArray();
            var r = RaidRuleMarkLayout.Rects(pools, RaidRuleMarkLayout.Merge.Rect);
            CollectionAssert.AreEquivalent(new[] { (2, 3, 2, 2), (5, 2, 2, 3) }, r);
            // Oluk (A3): L biçimi, en uzun dizi önce: 6 × 1 ve 1 × 3
            var trough = Block(1, 3, 6, 1).Concat(Block(6, 5, 1, 3)).ToArray();
            r = RaidRuleMarkLayout.Rects(trough, RaidRuleMarkLayout.Merge.Run);
            CollectionAssert.AreEquivalent(new[] { (1, 3, 6, 1), (6, 5, 1, 3) }, r);
            // Oluğun köşesi iki diziye düşer, kare bir kez (yinelenen kare de bir kez)
            var corner = Block(1, 1, 4, 1).Concat(Block(4, 1, 1, 3)).Concat(new[] { (2, 1) }).ToArray();
            r = RaidRuleMarkLayout.Rects(corner, RaidRuleMarkLayout.Merge.Run);
            AssertTiles(corner, r, "oluk köşesi");
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual(4, r.Max(t => t.w * t.d));
            // Yürüyen yol (E1): akış boyunca dizi; yan yana iki şerit birleşmez
            var belts = Block(3, 2, 2, 4);
            r = RaidRuleMarkLayout.Rects(belts, RaidRuleMarkLayout.Merge.RunY);
            CollectionAssert.AreEquivalent(new[] { (3, 2, 1, 4), (4, 2, 1, 4) }, r);
            r = RaidRuleMarkLayout.Rects(belts, RaidRuleMarkLayout.Merge.RunX);
            CollectionAssert.AreEquivalent(Enumerable.Range(2, 4).Select(y => (3, y, 2, 1)), r);
            // Soğuk koridor (A8): 6 × 1
            r = RaidRuleMarkLayout.Rects(Block(1, 4, 6, 1), RaidRuleMarkLayout.Merge.Rect);
            CollectionAssert.AreEqual(new[] { (1, 4, 6, 1) }, r);
            // Kare başına (bulut, A9): komşu da olsa ayrı
            r = RaidRuleMarkLayout.Rects(Block(2, 2, 2, 2), RaidRuleMarkLayout.Merge.Cell);
            Assert.AreEqual(4, r.Count);
            Assert.IsTrue(r.All(t => t.w == 1 && t.d == 1));
        }

        [Test]
        public void Rects_AnyCellSet_TiledExactlyOnce_AndDeterministic()
        {
            var rng = new System.Random(7);
            foreach (RaidRuleMarkLayout.Merge merge in System.Enum.GetValues(typeof(RaidRuleMarkLayout.Merge)))
                for (int n = 0; n < 200; n++)
                {
                    var cells = Enumerable.Range(0, rng.Next(1, 30)).Select(_ => (rng.Next(0, 8), rng.Next(0, 8))).ToArray();
                    var a = RaidRuleMarkLayout.Rects(cells, merge);
                    AssertTiles(cells, a, merge + " #" + n);
                    if (merge == RaidRuleMarkLayout.Merge.RunX) Assert.IsTrue(a.All(t => t.d == 1), "RunX tek satır");
                    if (merge == RaidRuleMarkLayout.Merge.RunY) Assert.IsTrue(a.All(t => t.w == 1), "RunY tek sütun");
                    if (merge == RaidRuleMarkLayout.Merge.Run) Assert.IsTrue(a.All(t => t.w == 1 || t.d == 1), "Run düz dizi");
                    // Belirlenimci ve girdinin sırasından bağımsız
                    CollectionAssert.AreEqual(a, RaidRuleMarkLayout.Rects(cells.Reverse(), merge), merge + " sıra");
                }
        }

        [Test]
        public void Planes_DifferentKinds_StaySeparate()
        {
            // Oluk ve havuz yan yana; bulut ve gelecek bulut iç içe: tür sınırı aşılmaz
            var marks = Of("melt", Block(0, 0, 3, 1)).Concat(Of("flood", Block(0, 1, 3, 2))).Concat(Of("cold", Block(3, 0, 1, 3)))
                .Concat(Of("cloud", (5, 5), (6, 5))).Concat(Of("cloud_next", (5, 6), (6, 6))).ToArray();
            var planes = Planes(default, marks);
            foreach (var kind in marks.Select(m => m.kind).Distinct())
            {
                var mine = marks.Where(m => m.kind == kind).Select(m => (m.x, m.y));
                var covered = planes.Where(p => p.Kind == kind).SelectMany(p => p.Cells()).ToList();
                CollectionAssert.AreEquivalent(mine, covered, kind);
            }
            Assert.AreEqual(1, planes.Count(p => p.Kind == "melt"));
            Assert.AreEqual(1, planes.Count(p => p.Kind == "flood"));
            Assert.AreEqual(1, planes.Count(p => p.Kind == "cold"));
            Assert.AreEqual(4, planes.Count(p => p.Kind == "cloud" || p.Kind == "cloud_next"));
            // Sıra: türün ilk işareti
            CollectionAssert.AreEqual(new[] { "melt", "flood", "cold", "cloud", "cloud", "cloud_next", "cloud_next" }, planes.Select(p => p.Kind));
        }

        [Test]
        public void Planes_SpecsFollowDesignCards()
        {
            // A3 oluğu: solid, düz dizi; boyutlar dokunun tarifinde
            var p = Planes(default, Of("melt", Block(1, 3, 6, 1))).Single();
            Assert.AreEqual(("solid", 6, 1, 6, 1), (p.Spec.State, p.Spec.W, p.Spec.D, p.W, p.D));
            Assert.AreEqual(RaidRuleMarkLayout.Height.Default, p.Height);
            Assert.IsFalse(p.Pulse);
            // A7 havuzu: flat wave2, havuzun yüksekliği
            p = Planes(default, Of("flood", Block(5, 2, 2, 3))).Single();
            Assert.AreEqual(("flat", "wave2", 2, 3), (p.Spec.State, p.Spec.Pattern, p.Spec.W, p.Spec.D));
            Assert.AreEqual(RaidRuleMarkLayout.Height.Flood, p.Height);
            // A8 soğuk koridor: flat lines3
            p = Planes(default, Of("cold", Block(1, 4, 6, 1))).Single();
            Assert.AreEqual(("flat", "lines3", 6, 1), (p.Spec.State, p.Spec.Pattern, p.Spec.W, p.Spec.D));
            // A5 kabin: durak P'de event + A, Q'da preview + B; yolcu (ghost) düzlemsiz; durak yüksekliği
            var ctx = new RaidRuleMarkLayout.Context { P = (1, 0), Q = (7, 5) };
            var stops = Planes(ctx, ("stop_cab", 1, 0), ("stop", 7, 5), ("ghost", 7, 5));
            Assert.AreEqual(2, stops.Count);
            Assert.AreEqual(("event", "A", true), (stops[0].Spec.State, stops[0].Spec.Icon, stops[0].Pulse));
            Assert.AreEqual(("preview", "B", false), (stops[1].Spec.State, stops[1].Spec.Icon, stops[1].Pulse));
            Assert.IsTrue(stops.All(s => s.Height == RaidRuleMarkLayout.Height.Stop));
            // A9 bulut: kare başına flat dots, memenin karesinde bulut simgesi; gelecek bulut next dots, dolacak memenin harfi
            ctx = new RaidRuleMarkLayout.Context { P = (3, 3), Q = (5, 6) };
            var cloud = Planes(ctx, Of("cloud", (3, 3), (4, 3), (3, 4)).Concat(Of("cloud_next", (5, 6), (4, 6))).Concat(Of("nozzle", (3, 3), (5, 6))).ToArray());
            Assert.AreEqual(5, cloud.Count, "meme düzlemsiz");
            Assert.IsTrue(cloud.All(c => c.W == 1 && c.D == 1 && c.Spec.Pattern == "dots"));
            Assert.AreEqual("cloud", cloud.Single(c => c.Kind == "cloud" && c.X == 3 && c.Y == 3).Spec.Icon);
            Assert.IsTrue(cloud.Where(c => c.Kind == "cloud" && (c.X, c.Y) != (3, 3)).All(c => c.Spec.Icon == null && c.Spec.State == "flat"));
            Assert.AreEqual("B", cloud.Single(c => c.Kind == "cloud_next" && c.X == 5).Spec.Icon);
            Assert.IsNull(cloud.Single(c => c.Kind == "cloud_next" && c.X == 4).Spec.Icon);
            Assert.IsTrue(cloud.Where(c => c.Kind == "cloud_next").All(c => c.Spec.State == "next"));
            // E1 yürüyen yol: kuzey–güney şeridi z yönünde (düzlem 90° döner), tuval akış boyunca; yön akışın
            var belts = Planes(default, Of("belt_s", Block(4, 2, 1, 4)).Concat(Of("belt_n", Block(3, 2, 1, 4))).Concat(Of("belt_e", Block(0, 7, 3, 1))).Concat(Of("belt_w", Block(5, 0, 2, 1))).ToArray());
            var s = belts.Single(b => b.Kind == "belt_s");
            Assert.AreEqual((true, 4, 1, 1, 4, 1), (s.AlongY, s.Spec.W, s.Spec.D, s.W, s.D, s.Spec.Dir));
            Assert.AreEqual((true, -1), (belts.Single(b => b.Kind == "belt_n").AlongY, belts.Single(b => b.Kind == "belt_n").Spec.Dir));
            var e = belts.Single(b => b.Kind == "belt_e");
            Assert.AreEqual((false, 3, 1, 1), (e.AlongY, e.Spec.W, e.Spec.D, e.Spec.Dir));
            Assert.AreEqual(-1, belts.Single(b => b.Kind == "belt_w").Spec.Dir);
            Assert.IsTrue(belts.All(b => b.Spec.State == "belt" && b.Height == RaidRuleMarkLayout.Height.Belt));
            // A2 yığınlar, A4 varil, A12 robot kol: simgeler
            var icons = Planes(default, ("lumber_lit", 4, 3), ("lumber", 2, 5), ("barrel_hot", 6, 4), ("barrel_blast", 5, 4), ("weld", 4, 3), ("weld_next", 3, 4), ("crane_spot", 1, 1), ("crane_wait", 2, 1), ("shelter", 0, 0));
            string Icon(string kind) => icons.Single(i => i.Kind == kind).Spec.Icon;
            string State(string kind) => icons.Single(i => i.Kind == kind).Spec.State;
            Assert.AreEqual(("event", "flame"), (State("lumber_lit"), Icon("lumber_lit")));
            Assert.AreEqual(("thin", (string)null), (State("lumber"), Icon("lumber")));
            Assert.AreEqual(("event", "barrel"), (State("barrel_hot"), Icon("barrel_hot")));
            Assert.AreEqual(("event", (string)null), (State("barrel_blast"), Icon("barrel_blast")));
            Assert.AreEqual(("event", "strike"), (State("weld"), Icon("weld")));
            Assert.AreEqual(("next", (string)null), (State("weld_next"), Icon("weld_next")));
            Assert.AreEqual(("land", "hook"), (State("crane_spot"), Icon("crane_spot")));
            // VİNÇ BEKLER (crane_wait): tasarımın TK sayfası G3'te land + kanca çiziyor (astates8.js :240–242; Ek5-V335, V330'un yerine);
            // dokusu iniş yerininkiyle aynı tarif
            Assert.AreEqual(("land", "hook"), (State("crane_wait"), Icon("crane_wait")));
            Assert.AreEqual(icons.Single(i => i.Kind == "crane_spot").Spec, icons.Single(i => i.Kind == "crane_wait").Spec, "VİNÇ BEKLER = iniş yerinin dokusu (TK G3 / G5)");
            Assert.AreEqual(("land", (string)null), (State("shelter"), Icon("shelter")));
            Assert.IsTrue(icons.All(i => i.Pulse == (i.Spec.State == "event")), "olay hâli titrer");
            // Düzlemsiz türler ve tahta dışı
            Assert.IsEmpty(Planes(default, ("nozzle", 1, 1), ("ghost", 2, 2), ("tilt", 3, 3), ("tilt_next", 4, 4), ("container", 5, 5), ("melt", -1, 2), ("flood", 8, 0), ("frost", 1, 1)));
            foreach (var k in new[] { "nozzle", "ghost", "tilt", "tilt_next", "container" }) { Assert.IsTrue(RaidRuleMarkLayout.Handles(k), k); Assert.IsFalse(RaidRuleMarkLayout.HasPlane(k), k); }
            Assert.IsFalse(RaidRuleMarkLayout.Handles("frost"));
        }

        [Test]
        public void Planes_DerivedMarks_CraneTurn_ShoveEnd_Anchors()
        {
            // A1: konteyner F3'ün (iniş) üstünde asılı, C3'ten kalktı: C3 land + kanca; F3 event + kanca; itme oku G3'te biter: preview
            var ctx = new RaidRuleMarkLayout.Context { HangingFrom = (2, 5) };
            var lines = new[] { new Baskin.HazardLine { Kind = "shove", X = 5, Y = 5, X2 = 6, Y2 = 5, Hit = false }, new Baskin.HazardLine { Kind = "slide", X = 1, Y = 1, X2 = 2, Y2 = 1 } };
            var a1 = RaidRuleMarkLayout.Planes(new[] { ("container", 2, 5), ("container", 0, 0), ("crane_land", 5, 5) }, lines, ctx);
            Assert.AreEqual(3, a1.Count, string.Join(" | ", a1));
            var c = a1.Single(p => p.Kind == "container");
            Assert.AreEqual((2, 5, "land", "hook"), (c.X, c.Y, c.Spec.State, c.Spec.Icon));
            var land = a1.Single(p => p.Kind == "crane_land");
            Assert.AreEqual(("event", "hook", true), (land.Spec.State, land.Spec.Icon, land.Pulse));
            var shove = a1.Single(p => p.Kind == "shove");
            Assert.AreEqual((6, 5, "preview", (string)null), (shove.X, shove.Y, shove.Spec.State, shove.Spec.Icon));
            // İtilmeyecekse (Hit) ya da ok yerinde kalıyorsa varış yok
            lines[0].Hit = true;
            Assert.IsFalse(RaidRuleMarkLayout.Planes(new (string, int, int)[0], lines, default).Any());
            lines[0].Hit = false; lines[0].X2 = 5;
            Assert.IsFalse(RaidRuleMarkLayout.Planes(new (string, int, int)[0], lines, default).Any());
            // Asılı değilse (vinç turu değil) yerdeki konteyner düzlemsiz
            Assert.IsEmpty(Planes(default, ("container", 2, 5)));
            // A11: yalpa odasında her çapa robotunun karesi perm + durmaz, beyaz yuvarlaksız; stil yalpanın
            ctx = new RaidRuleMarkLayout.Context { Anchors = new List<(int, int)> { (5, 2), (5, 2), (1, 6), (9, 9) } };
            var anchors = RaidRuleMarkLayout.Planes(new (string, int, int)[0], null, ctx);
            Assert.AreEqual(2, anchors.Count, "yinelenen ve tahta dışı çapa bir kez / hiç");
            Assert.IsTrue(anchors.All(p => p.Kind == "anchor" && p.StyleKind == "tilt" && p.Spec.State == "perm" && p.Spec.Icon == "nostop" && !p.Spec.IconDisc && !p.Pulse
                                           && p.W == 1 && p.D == 1 && p.Height == RaidRuleMarkLayout.Height.Default));
        }

        // ------------------------------------------------------------------ Core'un odaları
        static IEnumerable<Baskin.BState> Rooms(uint seed, string region)
        {
            var plan = FacilityMaps.For(seed);
            foreach (var room in plan.Region(region).Where(r => r.Index == FacilityMaps.AttackIndex))
            {
                var def = GameData.Region(region);
                var p = new RaidParams
                {
                    Seed = 1000 + room.Wing, Region = region, RegionName = region, SectorId = room.SectorId, Compute = 4, RaidNumber = room.Wing, Tier = 2,
                    MissionKind = room.Mission, Traits = new List<string> { def.Trait }, Signature = def.Enemy, MapSeed = seed,
                    Rooms = plan.Wing(room.SectorId).Select(r => r.Id).ToList(),
                    Event = FacilityMaps.EventFor(def, FacilityRules.All),
                };
                yield return RaidChain.Open(new Balance(), plan, p, new List<RoomReport>());
            }
        }

        [Test]
        public void CoreRooms_EveryMarkedCellInExactlyOnePlane_SameKindOnly()
        {
            var merged = new SortedDictionary<string, int>();
            var kinds = new SortedSet<string>();
            int rooms = 0, planes = 0, cells = 0;
            foreach (var def in GameData.Regions.Where(r => FacilityMaps.EventFor(r, FacilityRules.All) != null))
                for (uint seed = 1; seed <= 8; seed++)
                    foreach (var B in Rooms(seed, def.Id))
                    {
                        rooms++;
                        for (int t = 1; t <= 4; t++)
                        {
                            B.Turn = t;
                            var hv = Baskin.Hazards(B);
                            var ev = B.Ev;
                            var ctx = new RaidRuleMarkLayout.Context
                            {
                                P = ev != null ? ((int, int)?)(ev.P.X, ev.P.Y) : null,
                                Q = ev != null ? ((int, int)?)(ev.Q.X, ev.Q.Y) : null,
                            };
                            var marks = hv.Marks.Select(m => (m.Kind, m.X, m.Y)).ToList();
                            var list = RaidRuleMarkLayout.Planes(marks, hv.Lines, ctx);
                            string what = def.Id + " tohum " + seed + " tur " + t;
                            foreach (var kind in marks.Select(m => m.Kind).Distinct().Where(k => RaidRuleMarkLayout.Handles(k) && RaidRuleMarkLayout.HasPlane(k)))
                            {
                                kinds.Add(kind);
                                var want = marks.Where(m => m.Kind == kind && m.X >= 0 && m.Y >= 0 && m.X < Baskin.N && m.Y < Baskin.N).Select(m => (m.X, m.Y)).Distinct().ToList();
                                var mine = list.Where(p => p.Kind == kind).ToList();
                                var covered = mine.SelectMany(p => p.Cells()).ToList();
                                CollectionAssert.AreEquivalent(want, covered, what + " · " + kind);
                                foreach (var p in mine.Where(p => p.W * p.D > 1)) merged[kind] = merged.TryGetValue(kind, out int n) ? n + 1 : 1;
                                planes += mine.Count; cells += covered.Count;
                            }
                            // Türetilen itme varışı yalnız itilecek okun ucunda
                            Assert.AreEqual(hv.Lines.Count(l => l.Kind == "shove" && !l.Hit && (l.X2 != l.X || l.Y2 != l.Y) && l.X2 >= 0 && l.Y2 >= 0 && l.X2 < Baskin.N && l.Y2 < Baskin.N),
                                list.Count(p => p.Kind == "shove"), what + " · shove");
                        }
                    }
            TestContext.WriteLine("oda " + rooms + " · düzlem " + planes + " · kare " + cells + " · türler " + string.Join(", ", kinds) + " · birleşen " + string.Join(", ", merged.Select(p => p.Key + " " + p.Value)));
            Assert.That(rooms, Is.GreaterThan(20));
            foreach (var k in new[] { "melt", "flood", "cold" }) Assert.IsTrue(merged.ContainsKey(k), k + " birleşmeli");
            Assert.IsTrue(merged.Keys.Any(k => k.StartsWith("belt_")), "bant birleşmeli");
            Assert.IsTrue(kinds.Contains("cloud") || kinds.Contains("cloud_next"), "bulut");
            foreach (var k in new[] { "cloud", "cloud_next", "stop", "stop_cab", "lumber", "lumber_lit", "barrel_hot", "barrel_blast", "weld", "weld_next", "crane_land" })
                Assert.IsFalse(merged.ContainsKey(k), k + " kare başına");
        }

        // ------------------------------------------------------------------ Baskin.unity'de tahta
        /// <summary>
        /// Döküm oluğu odası (tohum 79, oyundaki gibi açılır): oluğun her düz dizisi tek dokulu düzlem ("Rule mark", e5_sart_isaret ve
        /// işaretin dokusu MaterialPropertyBlock'ta), her kare olay katmanında bir kez, eski vektör dolgusu yok. Malzeme boşsa tahta vektör
        /// çizime düşer (yedek yol): düzlem yok, kare başına dolgu ve kenar.
        /// </summary>
        [Test]
        public void Scene_TroughRoom_PlanesOnBoard_VectorFallbackWithoutMaterial()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                string region = GameData.Regions.First(r => FacilityMaps.EventFor(r, FacilityRules.All) == "oluk").Id;
                var sim = FacilityDeskKit.Reach(79, region);
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                Assert.AreEqual("oluk", B.Ev?.Id);
                FacilityDeskKit.Calm(B);
                FacilityMovesTestKit.Republish(live);
                var melt = new List<(int x, int y)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).Melt) melt.Add((x, y));
                Assert.GreaterOrEqual(melt.Count, 3, "oluk");
                int Active(string name) => board.GetComponentsInChildren<Transform>(false).Count(t => t.name == name);

                Assert.IsNotNull(board.RuleMarkLayer, "düzlem katmanı");
                int runs = RaidRuleMarkLayout.Rects(melt, RaidRuleMarkLayout.Merge.Run).Count;
                Assert.AreEqual(runs, Active("Rule mark"), "oluğun her düz dizisi tek düzlem");
                Assert.AreEqual(melt.Count, board.HazardShownCount("melt"), "her kare bir kez");
                Assert.AreEqual(0, Active("Hazard fill"), "vektör dolgu yok");
                var block = new MaterialPropertyBlock();
                foreach (var r in board.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name == "Rule mark quad"))
                {
                    Assert.AreSame(board.RuleMarks.material, r.sharedMaterial);
                    r.GetPropertyBlock(block);
                    var tex = block.GetTexture("_BaseMap");
                    Assert.IsNotNull(tex, "işaretin dokusu");
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode);
                }

                // Yedek: malzeme yok → vektör (sahne kaydedilmeden kapanır)
                board.RuleMarks.material = null;
                board.Build(B);
                FacilityMovesTestKit.Republish(live);
                Assert.IsNull(board.RuleMarkLayer, "malzemesiz katman yok");
                Assert.AreEqual(0, Active("Rule mark"), "düzlem yok");
                Assert.AreEqual(2 * melt.Count, board.HazardShownCount("melt"), "vektör: kare başına dolgu ve kenar");
                Assert.Greater(Active("Hazard fill"), 0, "vektör dolgu");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
