using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G2a · tesis kurallarının nesneleri (<see cref="RaidRuleModels"/>, <see cref="RaidRuleMesh"/>, <see cref="RaidRuleParts"/>): her kural
    /// türünün kendi modeli var; boyu değişen üç nesne (oluk, havuz, bant) Core'un kurduğu bütün boy, biçim ve yönlerde boşluksuz, dokusu
    /// esnemeden ve karo sınırında atlamadan; sabit boylu GLB'ler ağ kurucusunun kâhini; ölçüler raid_tokens <c>ruleObjects</c>'ten.
    /// </summary>
    public sealed class RaidRuleModelTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        const string Variants = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/kural/";
        const string Copies = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/";
        static readonly Vector3 ToCamera = new Vector3(-1, Mathf.Sqrt(2), -1).normalized;

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);

        static float N(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryNumber(key, out float v), key);
            return v;
        }

        // ------------------------------------------------------------------ Core'un odaları
        /// <summary>Tohumun bölgedeki saldırı odalarının tahtaları (üç kanat; tesis planından, oyundaki gibi).</summary>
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

        sealed class Stage : System.IDisposable
        {
            public readonly GameObject Root = new GameObject("Kural nesneleri") { hideFlags = HideFlags.HideAndDontSave };
            public readonly RaidRuleModels Models;
            public Stage() => Models = new RaidRuleModels(Lib.rules, Root.transform, RaidBoard3D.W, ToCamera);
            public int Count(string prefix) => Root.transform.Cast<Transform>().Count(t => t.gameObject.activeSelf && t.name.StartsWith(prefix));
            public void Dispose() => Object.DestroyImmediate(Root);
        }

        static string Source(Component piece) => piece.GetComponentsInChildren<Transform>(true)
            .Select(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)).Where(g => g != null).Select(AssetDatabase.GetAssetPath)
            .FirstOrDefault(p => p.StartsWith(Variants));

        /// <summary>Olay kimliği → o olayın tahtada görülen nesneleri. Nesnesi olmayan şartlar (katar, yalpa, koridor, açıklık) hiçbir şey kurmaz.</summary>
        [Test]
        public void EveryRule_OnCoreRooms_HasItsModel()
        {
            var lib = Lib;
            var seen = new SortedDictionary<string, string>();
            int liftsShut = 0, liftsWaiting = 0;
            foreach (var region in GameData.Regions.Select(r => r.Id))
                foreach (var B in Rooms(79, region))
                    using (var stage = new Stage())
                    {
                        string id = B.Ev?.Id ?? "-";
                        stage.Models.Sync(B, null);
                        var flags = Enumerable.Range(0, 64).Select(k => Baskin.CellAt(B, k % 8, k / 8)).ToList();
                        Assert.AreEqual(RaidRuleModels.Belts(B).Count, stage.Count("Bant "), id);
                        Assert.AreEqual(RaidRuleModels.Troughs(B).Count, stage.Count("Oluk "), id);
                        Assert.AreEqual(RaidRuleModels.Pools(B).Count, stage.Count("Havuz "), id);
                        Assert.AreEqual(id == "yuruyenyol", stage.Count("Bant ") > 0, id);
                        Assert.AreEqual(id == "oluk", stage.Count("Oluk ") > 0, id);
                        Assert.AreEqual(id == "bolme", stage.Count("Havuz ") > 0, id);
                        Assert.AreEqual(0, stage.Count("RaidNozzle"), id + ": tavandaki meme yok (25 Aralık 2026); zemin göstergesi kalır");
                        Assert.AreEqual(id == "kabin" ? 2 : 0, stage.Count("RaidLift"), id);
                        Assert.AreEqual(id == "istif" ? 1 : 0, stage.Count("RaidContainer"), id);
                        Assert.IsNull(stage.Models.Cloud, id + ": ilk turda bulut yok");
                        if (id == "kabin")
                        {
                            CollectionAssert.AreEqual(new[] { true, false }, stage.Models.Lifts.Select(l => l.HasCabin), "kabin A'da başlar");
                            // Kabinsiz durağın kapısı kapalıdır; üstünde birim (ya da ikmal kasası) beklerken açık (RaidRuleObject.SetCabin). Üretici
                            // 17'nin tohum 79 odalarından birinde (in_2.3) bir dron B durağında başlar
                            bool waiting = Baskin.UnitAt(B, B.Ev.Q.X, B.Ev.Q.Y) != null || B.CargoX == B.Ev.Q.X && B.CargoY == B.Ev.Q.Y;
                            CollectionAssert.AreEqual(new[] { false, !waiting }, stage.Models.Lifts.Select(l => l.DoorsShut),
                                "kabinsiz durak kapalı, üstünde bekleyen varsa açık (bekleyen: " + waiting + ")");
                            if (waiting) liftsWaiting++; else liftsShut++;
                        }
                        // Dolu kareli kural nesneleri Core nesnesidir: parçası kendi modeli
                        foreach (var kind in flags.Where(c => c.O != null).Select(c => c.O.K).Distinct().Where(k => k is "varil" or "kereste" or "kol")) seen["nesne " + kind] = region;
                        seen[id] = region;
                    }
            Assert.Greater(liftsShut, 0, "kapısı kapalı kabinsiz durak hiç görülmedi (bekleyenli: " + liftsWaiting + ")");
            TestContext.WriteLine(string.Join(" · ", seen.Select(p => p.Key + " (" + p.Value + ")")));
            foreach (var id in new[] { "bulut", "kabin", "oluk", "bolme", "istif", "yuruyenyol", "robotkol", "nesne varil", "nesne kereste", "nesne kol" }) Assert.IsTrue(seen.ContainsKey(id), id + " odası");

            foreach (var (piece, glb) in new (Component, string)[]
            {
                (lib.Object("varil"), "varil"), (lib.Object("varil", RaidPieceLibrary.Look.Burning), "varil_fitilli"),
                (lib.Object("kereste"), "kereste_yigini"), (lib.Object("kereste", RaidPieceLibrary.Look.Burning), "kereste_yigini_yaniyor"),
                (lib.Object("kol"), "robot_kol"), (lib.Object("kalas"), "kalas"), (lib.Object("hurda"), "hurda"),
                (lib.Object("core"), "cekirdek_2x2"), (lib.Object("core", RaidPieceLibrary.Look.Damaged), "cekirdek_2x2_hasarli"),
                (lib.rules.lift, "asansor_kabini"), (lib.rules.container, "konteyner_inmis"), (lib.rules.containerHanging, "konteyner"),
                (lib.rules.ash.transform, "kul_izi"), (lib.rules.coreFallen.transform, "cekirdek_2x2_dustu"),
            })
                Assert.AreEqual(Variants + glb + ".prefab", Source(piece), glb);
            foreach (var k in new[] { "varil", "kereste", "kol", "kalas", "hurda" }) Assert.IsTrue(lib.HasOwnPiece(k), k);
            foreach (var m in lib.rules.trough.Concat(lib.rules.belt).Concat(lib.rules.pool).Append(lib.rules.cloud).Append(lib.rules.cloudThin)) Assert.IsNotNull(m);
        }

        /// <summary>Nesnenin hâlleri: vinç turunda konteyner iniş yerinin üstünde asılı, kalktığı kare boş; fitili yanan varil ve yığın tutuşmuş
        /// model; bulut dolunca meme karesi ve açık komşuları, dağılınca kalkar; kabin yolda iki durak da boş.</summary>
        [Test]
        public void States_FollowTheBoard()
        {
            var jk = Rooms(79, "jk").First();
            using (var stage = new Stage())
            {
                var m = stage.Models;
                m.Sync(jk, null);
                Assert.IsTrue(Baskin.IsContainer(jk, m.Container.Cell.X, m.Container.Cell.Y)); Assert.IsNull(m.Hanging);
                var land = (jk.Ev.P.X, jk.Ev.P.Y) == (m.Container.Cell.X, m.Container.Cell.Y) ? jk.Ev.Q : jk.Ev.P;
                int from = m.Container.Cell.Y * 8 + m.Container.Cell.X;
                var hz = new Baskin.HazardView();
                hz.Marks.Add(new Baskin.HazardMark { Kind = "crane_land", X = land.X, Y = land.Y });
                m.Sync(jk, hz);
                Assert.IsNull(m.Container); Assert.AreEqual((land.X, land.Y), (m.Hanging.Cell.X, m.Hanging.Cell.Y));
                Assert.AreEqual((land.Y * 8 + land.X, from), (m.HangingOver, m.HangingFrom));
                Assert.AreEqual("wall", Baskin.CellAt(jk, from % 8, from / 8).T, "kural değişmez: kare tur sonuna dek kapalı");
                m.Sync(jk, new Baskin.HazardView());
                Assert.IsNotNull(m.Container); Assert.IsNull(m.Hanging); Assert.AreEqual(-1, m.HangingOver);
            }
            var weu = Rooms(79, "weu").First();
            using (var stage = new Stage())
            {
                var m = stage.Models;
                m.Sync(weu, null);
                foreach (var p in weu.Ev.Area) Baskin.CellAt(weu, p.X, p.Y).Cloud = true;
                m.Sync(weu, null);
                Assert.IsNotNull(m.Cloud); CollectionAssert.AreEquivalent(weu.Ev.Area.Select(p => (p.X, p.Y)), RaidRuleModels.CloudCells(weu));
                Assert.AreEqual((weu.Ev.P.X, weu.Ev.P.Y), RaidRuleModels.CloudCells(weu)[0], "meme karesinden başlar");
                Assert.AreSame(Lib.rules.cloud, m.Cloud.GetComponentInChildren<Renderer>().sharedMaterial);
                m.ThinCloud(); Assert.AreSame(Lib.rules.cloudThin, m.Cloud.GetComponentInChildren<Renderer>().sharedMaterial);
                foreach (var p in weu.Ev.Area) Baskin.CellAt(weu, p.X, p.Y).Cloud = false;
                m.Sync(weu, null);
                Assert.IsTrue(m.Cloud == null);
            }
            var inn = Rooms(79, "in").First();
            using (var stage = new Stage())
            {
                inn.Ev.Mode = 1; stage.Models.Sync(inn, null);
                CollectionAssert.AreEqual(new[] { false, true }, stage.Models.Lifts.Select(l => l.HasCabin), "B'de");
                stage.Models.ShowCabin(null, -1);
                Assert.IsTrue(stage.Models.Lifts.All(l => !l.HasCabin && l.DoorsShut), "yolda iki durak da kapalı");
            }
            var o = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            var me = Rooms(79, "me").First();
            me.Ev.Fuses.Clear();
            Assert.AreEqual(RaidPieceLibrary.Look.Normal, RaidBoard3D.LookOf(me, o, 2, 3));
            me.Ev.Fuses.Add(new Baskin.Fuse { X = 2, Y = 3, Due = 2 });
            Assert.AreEqual(RaidPieceLibrary.Look.Burning, RaidBoard3D.LookOf(me, o, 2, 3)); Assert.AreEqual(RaidPieceLibrary.Look.Normal, RaidBoard3D.LookOf(me, o, 3, 3));
            var core = new Baskin.Obj { K = "core", Hp = 3, Max = 4 };
            Assert.AreEqual(RaidPieceLibrary.Look.Normal, RaidBoard3D.LookOf(me, core, 0, 0)); core.Hp = 2; Assert.AreEqual(RaidPieceLibrary.Look.Damaged, RaidBoard3D.LookOf(me, core, 0, 0));
        }

        /// <summary>Asansörün kapısı baskın boyunca aynı yöne bakar: kapının önündeki nesne kırılsa, duvar yıkılsa ya da oraya kalas konsa da
        /// bina dönmez (Ek5-V305). Core'un odaları: 30 tohum, üç kanat, iki durak.</summary>
        [Test]
        public void Lift_KeepsItsFacing_WhenTheTileInFrontChanges()
        {
            int wouldTurn = 0;
            for (uint seed = 1; seed <= 30; seed++)
                foreach (var B in Rooms(seed, "in"))
                    using (var stage = new Stage())
                    {
                        stage.Models.Sync(B, null);
                        float[] Yaws() => stage.Models.Lifts.Select(l => Mathf.Round(l.transform.eulerAngles.y)).ToArray();
                        var first = Yaws();
                        CollectionAssert.AreEqual(new[] { RaidRuleModels.LiftYaw(B, 0), RaidRuleModels.LiftYaw(B, 1) }, first, "ilk yön açılıştaki tahtadan");
                        foreach (var stop in new[] { B.Ev.P, B.Ev.Q })
                            foreach (var (x, y) in new[] { (stop.X, stop.Y + 1), (stop.X - 1, stop.Y) })
                            {
                                if (x < 0 || y >= Baskin.N) continue;
                                var c = Baskin.CellAt(B, x, y);
                                var (t, o) = (c.T, c.O);
                                if (o != null) c.O = null;
                                else if (t == "wall") c.T = "floor";
                                else c.O = new Baskin.Obj { K = "kalas", Hp = 1, Max = 1 };
                                if (RaidRuleModels.LiftYaw(B, 0) != first[0] || RaidRuleModels.LiftYaw(B, 1) != first[1]) wouldTurn++;
                                stage.Models.Sync(B, null);
                                CollectionAssert.AreEqual(first, Yaws(), $"tohum {seed}: {RaidBoard3D.CellName(x, y)} değişince asansör döndü");
                                (c.T, c.O) = (t, o);
                                stage.Models.Sync(B, null);
                            }
                    }
            TestContext.WriteLine("o anki tahtaya göre yönü değişecek durum: " + wouldTurn);
            Assert.Greater(wouldTurn, 0, "denetim boş: hiçbir değişiklik yönü etkilemiyor");
        }

        // ------------------------------------------------------------------ asansörün saydam hâli (Ek5-I5b)
        /// <summary>Asansör, arkasındaki üç kareden (kuzey, doğu, kuzeydoğu) birinde görülecek bir şey varken saydamlaşır; tahtanın bütün karelerinde,
        /// kenarda da. Öteki komşular, kabindeki birim, duvar, künyesiz nesne, menfez işareti ve kuralın kare işaretleri saydırmaz (Ek5-V416).</summary>
        [Test]
        public void LiftCover_OpensForWhatStandsBehind()
        {
            var B = Rooms(79, "in").First();
            void Clear() { for (int i = 0; i < 64; i++) { var c = Baskin.CellAt(B, i % 8, i / 8); c.T = "floor"; c.O = null; c.Vent = 0; } B.CargoX = B.CargoY = -1; }
            Clear();
            var none = new HashSet<int>();
            var marks = new List<(RaidDesignMarkLayer.Kind kind, int x, int y)>();
            bool Hides(int x, int y, ICollection<int> units = null) => RaidRuleModels.LiftHides(B, x, y, units ?? none, marks);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    string at = RaidBoard3D.CellName(x, y);
                    Assert.IsFalse(Hides(x, y), at + " arkası boş"); Assert.IsFalse(RaidRuleModels.LiftHides(B, x, y, none, null), at + " işaret katmanı yok");
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int bx = x + dx, by = y + dy;
                            bool behind = (dx, dy) is (0, -1) or (1, 0) or (1, -1), board = bx >= 0 && by >= 0 && bx < 8 && by < 8;
                            // Tahta dışındaki kare satır sonundan öbür satırın başına taşmaz
                            Assert.AreEqual(behind && board, Hides(x, y, new HashSet<int> { by * 8 + bx }) && board, $"{at} birim {dx},{dy}");
                            if (!board) { Assert.IsFalse(behind && Hides(x, y, new HashSet<int> { by * 8 + bx }), $"{at} tahta dışı {dx},{dy}"); continue; }
                            var c = Baskin.CellAt(B, bx, by);
                            c.O = new Baskin.Obj { K = "node", Hp = 1, Max = 1 }; Assert.AreEqual(behind, Hides(x, y), $"{at} hedef {dx},{dy}"); c.O = null;
                            (B.CargoX, B.CargoY) = (bx, by); Assert.AreEqual(behind, Hides(x, y), $"{at} yük {dx},{dy}"); B.CargoX = B.CargoY = -1;
                            foreach (RaidDesignMarkLayer.Kind kind in System.Enum.GetValues(typeof(RaidDesignMarkLayer.Kind)))
                            {
                                marks.Add((kind, bx, by)); Assert.AreEqual(behind && kind != RaidDesignMarkLayer.Kind.Vent, Hides(x, y), $"{at} işaret {kind} {dx},{dy}"); marks.Clear();
                            }
                            c.T = "wall"; Assert.IsFalse(Hides(x, y), "duvar"); c.T = "floor";
                            foreach (var k in new[] { "tup", "kol" }) { c.O = new Baskin.Obj { K = k, Hp = 1, Max = 1 }; Assert.IsFalse(Hides(x, y), "künyesiz " + k); c.O = null; }
                            c.Crack = c.Cloud = c.Oil = true; c.Vent = 1; c.Belt = 1; Assert.IsFalse(Hides(x, y), "kuralın kare işareti"); c.Crack = c.Cloud = c.Oil = false; c.Vent = c.Belt = 0;
                        }
                }
        }

        static Renderer[] Drawn(RaidRuleObject o) => o.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly).ToArray<Renderer>();

        /// <summary>Arkası boşken asansör bugünkü: ikinci takım kapalı, asıl ağlar GLB'nin gölge kipleriyle. Doluyken kesimin üstünde opak yalnız gösterge
        /// levhası ve (kesimin hizasındaki) çağrı düğmeleri, kesilen ağlar yalnız gölge (gölge düşürenler aynı), kabin ve kapılar kesilmiş hâlde durağı izler; boşalınca eski hâl.</summary>
        [Test]
        public void LiftCover_IsClosedByDefault_AndRestoresTheElevator()
        {
            float cut = N("ruleObjects.lift.cutU"); int floor = Mathf.Max(3006, Lib.tileMarks.renderQueue);
            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(Variants + "asansor_kabini.prefab").GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name, r => r.shadowCastingMode);
            var B = Rooms(79, "in").First();
            using var stage = new Stage();
            stage.Models.Sync(B, null);
            string[] State(RaidRuleObject l) => l.GetComponentsInChildren<Renderer>(true).Select(r => $"{r.name} {r.enabled} {r.gameObject.activeInHierarchy} {r.shadowCastingMode}").ToArray();
            for (int i = 0; i < 2; i++)
            {
                var lift = stage.Models.Lifts[i];
                var set = lift.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Saydam");
                Renderer Part(string name) => set.Find(name).GetComponent<Renderer>();
                Assert.IsFalse(set.gameObject.activeSelf, "normal hâlde takım kapalı"); Assert.IsFalse(lift.SeeThrough);
                foreach (var r in lift.GetComponentsInChildren<MeshRenderer>(true).Where(r => glb.ContainsKey(r.name) && !r.transform.IsChildOf(set))) Assert.AreEqual(glb[r.name], r.shadowCastingMode, r.name + " gölge kipi");
                var before = State(lift); var casters = lift.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.shadowCastingMode != ShadowCastingMode.Off).ToArray();

                var back = new HashSet<int>(); for (int k = 0; k < 64; k++) back.Add(k);
                stage.Models.SyncLiftCover(B, back, null);
                Assert.IsTrue(lift.SeeThrough); Assert.AreEqual(1, lift.SeeThroughShare, "düzenleme kipinde anında");
                CollectionAssert.AreEquivalent(casters, lift.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.shadowCastingMode != ShadowCastingMode.Off), "gölgeyi aynı ağlar düşürür");
                foreach (var r in Drawn(lift).Where(r => r.sharedMaterial.renderQueue < 3000 && r.GetComponent<TMP_Text>() == null && r.bounds.max.y > cut + 1e-3f)) CollectionAssert.Contains(new[] { "Node-12", "Node-14", "Node-15" }, r.name, "kesimin üstünde opak yalnız gösterge ve çağrı düğmeleri");
                Assert.AreEqual(1, lift.GetComponentsInChildren<TextMeshPro>(false).Length, "durağın harfi duruyor");
                foreach (var m in Part("Kabuk").sharedMaterials) { Assert.AreEqual(1, m.GetFloat("_ZWrite"), m.name + " derinlik yazar"); Assert.Greater(m.renderQueue, floor, m.name + " yer ve kurşunkalem işaretlerinden (onarım, kalkan) sonra"); }

                // Kesilmiş kabin ve kapılar asıllarını izler (yolda iki durak da kapalı)
                Assert.AreEqual(lift.HasCabin, Part("Kabin alt").gameObject.activeSelf); Assert.AreEqual(lift.DoorsShut, Part("Kapı alt").enabled);
                stage.Models.ShowCabin(null, i); Assert.IsTrue(Part("Kabin alt").gameObject.activeSelf); Assert.IsFalse(Part("Kapı alt").enabled);
                stage.Models.ShowCabin(null, -1); Assert.IsFalse(Part("Kabin alt").gameObject.activeSelf); Assert.IsTrue(Part("Kapı alt").enabled);
                stage.Models.Sync(B, null);

                for (int k = 0; k < 64; k++) { var c = Baskin.CellAt(B, k % 8, k / 8); c.O = null; } B.CargoX = B.CargoY = -1;
                stage.Models.SyncLiftCover(B, new HashSet<int>(), null);
                Assert.IsFalse(lift.SeeThrough);
                // Kapalı takımın içindeki kabin ve kapının hâli önemsiz; gerisi birebir
                var inside = set.GetComponentsInChildren<Renderer>(true).Select(r => r.name).ToArray();
                CollectionAssert.AreEqual(before.Where(l => !inside.Any(l.StartsWith)), State(lift).Where(l => !inside.Any(l.StartsWith)), "eski hâl"); Assert.IsFalse(set.gameObject.activeSelf);
            }
        }

        /// <summary>Saydam kabuğun malzemeleri asansörün m0–m3'ünün, kesit yüzü m0'ın kopyası: seti yeniden kurulan malzeme (Tools/ek4/baskin_glb.py)
        /// değişirse burada kırılır. Kesim, saydamlık, süre ve kuyruk raid_tokens <c>ruleObjects.lift</c>'ten.</summary>
        [Test]
        public void LiftCover_MaterialsFollowTheElevator_AndTokensReachThem()
        {
            const string k = "ruleObjects.lift.", source = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/e5b_kural_asansor_kabini_m";
            var glass = new HashSet<string> { "_Surface", "_SrcBlend", "_DstBlend", "_SrcBlendAlpha", "_DstBlendAlpha", "_ZWrite", "_BlendModePreserveSpecular", "_QueueOffset" };
            void Same(Material from, Material copy, ICollection<string> free, params string[] keywords)
            {
                Assert.AreSame(from.shader, copy.shader, copy.name);
                for (int i = 0; i < from.shader.GetPropertyCount(); i++)
                {
                    string p = from.shader.GetPropertyName(i), what = copy.name + " " + p; if (free.Contains(p)) continue;
                    switch (from.shader.GetPropertyType(i))
                    {
                        case ShaderPropertyType.Texture: Assert.AreSame(from.GetTexture(p), copy.GetTexture(p), what); Assert.AreEqual(from.GetTextureScale(p), copy.GetTextureScale(p), what); Assert.AreEqual(from.GetTextureOffset(p), copy.GetTextureOffset(p), what); break;
                        case ShaderPropertyType.Color: case ShaderPropertyType.Vector:
                            var (a, b) = (from.GetVector(p), copy.GetVector(p)); if (glass == free && p is "_BaseColor" or "_Color") b.w = a.w;
                            Assert.Less((a - b).magnitude, 1e-5f, what); break;
                        default: Assert.AreEqual(from.GetFloat(p), copy.GetFloat(p), 1e-6f, what); break;
                    }
                }
                CollectionAssert.AreEquivalent(from.shaderKeywords.Concat(keywords), copy.shaderKeywords, copy.name);
            }
            int at = 0;
            foreach (int i in new[] { 2, 1, 3, 0 })
            {
                var (from, copy) = (AssetDatabase.LoadAssetAtPath<Material>(source + i + ".mat"), AssetDatabase.LoadAssetAtPath<Material>(Copies + "e5_asansor_saydam_m" + i + ".mat"));
                Same(from, copy, glass, "_SURFACE_TYPE_TRANSPARENT");
                Assert.AreEqual(N(k + "shellAlpha"), copy.GetColor("_BaseColor").a, 1e-5f, copy.name); Assert.AreEqual((int)N(k + "renderQueue") + at++, copy.renderQueue, copy.name + ": öndeki önce");
            }
            Same(AssetDatabase.LoadAssetAtPath<Material>(source + "0.mat"), AssetDatabase.LoadAssetAtPath<Material>(Copies + "e5_asansor_kesit_m0.mat"), new[] { "_SpecularHighlights" }, "_SPECULARHIGHLIGHTS_OFF");

            Assert.AreEqual(N(k + "fadeSeconds"), new SerializedObject(Lib.rules.lift).FindProperty("fadeSeconds").floatValue, 1e-5f);
            var set = Lib.rules.lift.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Saydam");
            foreach (var f in set.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.sharedMesh.bounds; bool shell = f.name == "Kabuk";
                Assert.AreEqual(N(k + "cutU"), shell ? b.min.y : b.max.y, 1e-4f, f.name + " kesimde biter"); Assert.AreEqual(shell ? 4 : f.sharedMesh.subMeshCount, f.GetComponent<Renderer>().sharedMaterials.Length, f.name);
                Assert.AreEqual(ShadowCastingMode.Off, f.GetComponent<Renderer>().shadowCastingMode, f.name + " gölgeyi asıl ağlar düşürür");
            }
        }

        // ------------------------------------------------------------------ boyu değişen üç nesne
        /// <summary>Bir malzemenin yukarı bakan yüzeyi: noktadaki üçgenlerin dokudaki yeri (tekrar sayısıyla).</summary>
        sealed class Surface
        {
            readonly List<(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)> tris = new List<(Vector3, Vector3, Vector3, Vector2, Vector2, Vector2)>();
            public Bounds Box;
            public int Count => tris.Count;

            public Surface(RaidRuleMesh.Part[] parts, int slot, Vector2 tiling)
            {
                bool first = true;
                foreach (var p in parts)
                {
                    int sub = System.Array.IndexOf(p.Slots, slot);
                    if (sub < 0) continue;
                    var v = p.Mesh.vertices; var n = p.Mesh.normals; var uv = p.Mesh.uv; var t = p.Mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        for (int k = 0; k < 3; k++) { if (first) { Box = new Bounds(v[t[i]], Vector3.zero); first = false; } Box.Encapsulate(v[t[i + k]]); }
                        if (n[t[i]].y < 0.9f) continue;
                        tris.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]], Vector2.Scale(uv[t[i]], tiling), Vector2.Scale(uv[t[i + 1]], tiling), Vector2.Scale(uv[t[i + 2]], tiling)));
                    }
                }
            }

            public List<Vector2> At(float x, float z)
            {
                var list = new List<Vector2>();
                foreach (var (a, b, c, ua, ub, uc) in tris)
                {
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float s = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, r = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d, q = 1 - s - r;
                    if (s < -1e-4f || r < -1e-4f || q < -1e-4f) continue;
                    list.Add(ua * s + ub * r + uc * q);
                }
                return list;
            }
        }

        static float Gap(float d) { d = Mathf.Abs(d) % 1f; return Mathf.Min(d, 1 - d); }

        /// <summary>Çizgi boyunca yüzey boşluksuz ve dokusu kesintisiz: komşu örnekler arasında doku, yoğunluğu kadar kayar.</summary>
        static void AssertContinuous(Surface s, Vector2 from, Vector2 to, float density, string what)
        {
            int steps = Mathf.CeilToInt((to - from).magnitude / 0.04f);
            Vector2? last = null;
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector2.Lerp(from, to, i / (float)steps);
                var at = s.At(p.x, p.y);
                Assert.IsNotEmpty(at, $"{what}: boşluk ({p.x:F2}, {p.y:F2})");
                if (last is Vector2 was)
                {
                    float moved = at.Min(u => Gap(u.x - was.x) + Gap(u.y - was.y)), want = density * (to - from).magnitude / steps;
                    Assert.LessOrEqual(moved, want * 1.05f + 1e-3f, $"{what}: doku ({p.x:F2}, {p.y:F2})'de atlıyor");
                }
                last = at.OrderBy(u => last is Vector2 w ? Gap(u.x - w.x) + Gap(u.y - w.y) : 0).First();
            }
        }

        static void CheckTrough(int len, string what)
        {
            var mats = Lib.rules.trough; var tiling = RaidRuleModels.Tiling(mats);
            var parts = RaidRuleMesh.Trough(len, tiling);
            var melt = new Surface(parts, 2, tiling[2]); var rim = new Surface(parts, 3, tiling[3]); var wall = new Surface(parts, 0, tiling[0]); var end = new Surface(parts, 1, tiling[1]);
            float half = len / 2f, density = (melt.At(half - 0.06f, 0)[0].x - melt.At(-half + 0.06f, 0)[0].x) / (len - 0.12f);
            Assert.That(density, Is.InRange(0.5f, 0.52f), what + ": eriyik iki karede bir (esnemez)");
            foreach (float z in new[] { -0.4f, 0, 0.4f }) AssertContinuous(melt, new Vector2(-half + 0.051f, z), new Vector2(half - 0.051f, z), density, what + " eriyik");
            foreach (float z in new[] { -0.5f, 0.5f }) AssertContinuous(rim, new Vector2(-half, z), new Vector2(half, z), 99, what + " kenar");
            Assert.AreEqual(len + 0.13f, rim.Box.size.x, 1e-3f, what + ": boy"); Assert.AreEqual(1.08f, rim.Box.size.z, 1e-3f, what + ": en (kenar demirinin cıvataları)");
            Assert.AreEqual(len, wall.Box.size.x, 1e-3f); Assert.AreEqual(len, end.Box.size.x, 1e-3f, what + ": uç duvarlar iki başta"); Assert.AreEqual(2, end.Count / 2, what + ": iki uç");
        }

        static void CheckBelt(int len, int flow, string what)
        {
            var mats = Lib.rules.belt; var tiling = RaidRuleModels.Tiling(mats);
            var parts = RaidRuleMesh.Walkway(len, flow, tiling);
            var belt = new Surface(parts, 0, tiling[0]); var comb = new Surface(parts, 4, tiling[4]); var sill = new Surface(parts, 1, tiling[1]);
            float a = -0.48f, b = len - 0.52f, density = (belt.At(b - 0.01f, 0)[0].x - belt.At(a + 0.01f, 0)[0].x) / (b - a - 0.02f);
            Assert.That(density * flow, Is.InRange(1f, 1.03f), what + ": kayışın oku karo başına bir, akış yönünde");
            foreach (float z in new[] { -0.39f, 0, 0.39f }) AssertContinuous(belt, new Vector2(a + 0.001f, z), new Vector2(b - 0.001f, z), Mathf.Abs(density), what + " kayış");
            foreach (float z in new[] { -0.448f, 0.448f }) AssertContinuous(sill, new Vector2(a + 0.001f, z), new Vector2(b - 0.001f, z), 99, what + " eşik");
            Assert.AreEqual(2, comb.Count / 2, what + ": tarak yalnız iki uçta"); Assert.AreEqual(-0.5f, comb.Box.min.x, 1e-3f); Assert.AreEqual(len - 0.5f, comb.Box.max.x, 1e-3f);
            foreach (var p in parts) { Assert.GreaterOrEqual(p.Mesh.bounds.min.x, -0.501f, what); Assert.LessOrEqual(p.Mesh.bounds.max.x, len - 0.499f, what + ": karelerinden taşmaz"); Assert.LessOrEqual(p.Mesh.bounds.extents.z, 0.5f, what); }
        }

        static void CheckPool(IReadOnlyCollection<(int x, int y)> cells, string what, bool dense)
        {
            var mats = Lib.rules.pool; var tiling = RaidRuleModels.Tiling(mats);
            var parts = RaidRuleMesh.Pool(cells, tiling);
            var water = new Surface(parts, 2, tiling[2]); var floor = new Surface(parts, 1, tiling[1]); var rim = new Surface(parts, 3, tiling[3]);
            int ux = cells.Min(c => c.x), uy = cells.Min(c => c.y);
            var set = new HashSet<(int x, int y)>(cells.Select(c => (c.x - ux, c.y - uy)));
            foreach (var (x, y) in set)
            {
                if (dense)
                {
                    // Karenin ortasından her ıslak komşunun ortasına: su ve taban boşluksuz, dokusu sürer (su 2 × 3 karede bir)
                    foreach (var (dx, dy, d) in new[] { (1, 0, 0.5f), (0, 1, 1 / 3f) })
                        if (set.Contains((x + dx, y + dy)))
                        {
                            AssertContinuous(water, new Vector2(x, -y), new Vector2(x + dx, -y - dy), d, what + " su");
                            AssertContinuous(floor, new Vector2(x, -y), new Vector2(x + dx, -y - dy), 2, what + " taban");
                        }
                }
                else Assert.IsTrue(water.At(x, -y).Count > 0 && (!set.Contains((x + 1, y)) || water.At(x + 0.5f, -y).Count > 0) && (!set.Contains((x, y + 1)) || water.At(x, -y - 0.5f).Count > 0), what + " su");
                // Her kıyıda, köşeleri dâhil, kenar demiri kesintisiz; ıslak iki karenin arasında kenar yok
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    bool shore = !set.Contains((x + dx, y + dy));
                    for (int i = 0; i <= 4; i++)
                    {
                        float t = Mathf.Lerp(-0.5f, 0.5f, i / 4f), px = x + (dx != 0 ? dx * 0.5f : t), py = y + (dy != 0 ? dy * 0.5f : t);
                        if (shore) Assert.IsNotEmpty(rim.At(px, -py), $"{what}: kıyı ({px:F2}, {py:F2}) açık");
                        else if (i == 2) Assert.IsEmpty(rim.At(px, -py), $"{what}: iki ıslak karenin arasında kenar ({px:F2}, {py:F2})");
                    }
                }
            }
            Assert.AreEqual(set.Count * 2, water.Count, what + ": kare başına bir su yüzü");
        }

        /// <summary>Üretilen binlerce biçimin ağlarını bırakır (Ek5-G5: önbellek <see cref="RaidMeshCache"/>'te; boşaltınca ağlar yok edilir).</summary>
        static void Forget() => RaidMeshCache.Clear();

        /// <summary>Core'un sınırları (Baskin.Areas, Baskin.Walkway): oluk 3–6, bant 2–5, havuz 4–8 kare, her biçim. Havuzda 4–8 karelik bütün
        /// bitişik biçimler (dönük ve aynalılar ayrı): 19 + 63 + 216 + 760 + 2725.</summary>
        [Test]
        public void EverySize_IsSeamlessAndUnstretched()
        {
            try
            {
                for (int n = 3; n <= 8; n++) CheckTrough(n, "oluk " + n);
                for (int n = 2; n <= 8; n++) foreach (int flow in new[] { 1, -1 }) CheckBelt(n, flow, "bant " + n + "/" + flow);
                var shapes = new HashSet<string> { "0,0" };
                var expected = new[] { 1, 2, 6, 19, 63, 216, 760, 2725 };
                for (int n = 1; n <= 8; n++)
                {
                    Assert.AreEqual(expected[n - 1], shapes.Count, n + " karelik biçim sayısı");
                    var next = new HashSet<string>();
                    int index = 0;
                    foreach (var s in shapes)
                    {
                        var cells = s.Split(' ').Select(c => c.Split(',')).Select(c => (x: int.Parse(c[0]), y: int.Parse(c[1]))).ToList();
                        if (n >= 4) CheckPool(cells, "havuz " + s, n <= 5 || index++ % 40 == 0);
                        if (n == 8) continue;
                        foreach (var (x, y) in cells)
                            foreach (var d in Baskin.Dirs)
                            {
                                var c = (x: x + d[0], y: y + d[1]);
                                if (cells.Contains(c)) continue;
                                var grown = cells.Append(c).ToList();
                                int ux = grown.Min(g => g.x), uy = grown.Min(g => g.y);
                                next.Add(string.Join(" ", grown.Select(g => (x: g.x - ux, y: g.y - uy)).OrderBy(g => g.y).ThenBy(g => g.x).Select(g => g.x + "," + g.y)));
                            }
                    }
                    Forget();
                    shapes = next;
                }
            }
            finally { Forget(); }
        }

        /// <summary>Core'un gerçekten kurduğu odalar (40 tohum, üç tesis, üç kanat): boylar sınırların içinde, iki yön de çıkıyor, hepsi kırıksız.</summary>
        [Test]
        public void CoreRooms_SizesStayInRange_AndAreSeamless()
        {
            var count = new SortedDictionary<string, int>();
            void Add(string key) => count[key] = count.TryGetValue(key, out int n) ? n + 1 : 1;
            string Of(string ev) => GameData.Regions.First(r => FacilityMaps.EventFor(r, FacilityRules.All) == ev).Id;
            var shapes = new HashSet<string>();
            try
            {
                for (uint seed = 1; seed <= 40; seed++)
                {
                    foreach (var B in Rooms(seed, Of("oluk")))
                    {
                        var troughs = RaidRuleModels.Troughs(B);
                        Assert.AreEqual(Enumerable.Range(0, 64).Count(k => Baskin.CellAt(B, k % 8, k / 8).Melt), troughs.Sum(t => t.len));
                        foreach (var t in troughs) { Assert.That(t.len, Is.InRange(3, 6)); Add("oluk " + t.len + (t.south ? " K-G" : " D-B")); if (shapes.Add("o" + t.len)) CheckTrough(t.len, "tohum " + seed); }
                    }
                    foreach (var B in Rooms(seed, Of("yuruyenyol")))
                        foreach (var b in RaidRuleModels.Belts(B)) { Assert.That(b.len, Is.InRange(2, 5)); Add("bant " + b.len + (b.south ? b.flow > 0 ? " G" : " K" : b.flow > 0 ? " D" : " B")); if (shapes.Add("b" + b.len + b.flow)) CheckBelt(b.len, b.flow, "tohum " + seed); }
                    foreach (var B in Rooms(seed, Of("bolme")))
                        foreach (var p in RaidRuleModels.Pools(B)) { Add("havuz " + p.Count); Assert.That(p.Count, Is.InRange(4, 8)); CheckPool(p, "tohum " + seed, true); }
                }
            }
            finally { Forget(); }
            TestContext.WriteLine(string.Join(" · ", count.Select(p => p.Key + ": " + p.Value)));
            foreach (var key in new[] { "oluk", "bant" }) Assert.IsTrue(count.Keys.Any(k => k.StartsWith(key) && (k.EndsWith("K-G") || k.EndsWith("K") || k.EndsWith("G"))) && count.Keys.Any(k => k.StartsWith(key) && (k.EndsWith("D-B") || k.EndsWith("D") || k.EndsWith("B"))), key + " iki yönde");
        }

        // ------------------------------------------------------------------ GLB kâhini
        static List<(Vector3[] p, string mat)> Triangles(IEnumerable<(Mesh mesh, Matrix4x4 to, string[] mats)> from)
        {
            var list = new List<(Vector3[], string)>();
            foreach (var (mesh, to, mats) in from)
            {
                var v = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3) list.Add((new[] { to.MultiplyPoint3x4(v[t[i]]), to.MultiplyPoint3x4(v[t[i + 1]]), to.MultiplyPoint3x4(v[t[i + 2]]) }, mats[s]));
                }
            }
            return list;
        }

        /// <summary>Kurucunun ağı tasarımın sabit boylu GLB'sinin üçgenleriyle aynı (yer, malzeme, sarım).</summary>
        static void AssertSame(string glb, RaidRuleMesh.Part[] parts, Material[] mats)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Variants + glb + ".prefab");
            var root = Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0)) * prefab.transform.worldToLocalMatrix;
            var want = Triangles(prefab.GetComponentsInChildren<MeshFilter>(true).Select(f => (f.sharedMesh, root * f.transform.localToWorldMatrix, f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name).ToArray())));
            var ours = Triangles(parts.Select(p => (p.Mesh, Matrix4x4.identity, p.Slots.Select(s => mats[s].name).ToArray())));
            Assert.AreEqual(want.Count, ours.Count, glb + " üçgen sayısı");
            string Round(Vector3 c) => Mathf.RoundToInt(c.x * 200) + "," + Mathf.RoundToInt(c.y * 200) + "," + Mathf.RoundToInt(c.z * 200);
            var free = new List<(Vector3[] p, string mat)>(ours);
            foreach (var (p, mat) in want)
            {
                int hit = free.FindIndex(o => o.mat == mat && p.All(a => o.p.Any(b => (a - b).sqrMagnitude < 1e-5f)));
                Assert.GreaterOrEqual(hit, 0, $"{glb}: {mat} üçgeni {Round((p[0] + p[1] + p[2]) / 3)} (×200) bizde yok");
                var q = free[hit].p;
                Vector3 nw = Vector3.Cross(p[1] - p[0], p[2] - p[0]), no = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                if (nw.sqrMagnitude > 1e-12f) Assert.Greater(Vector3.Dot(nw, no), 0, glb + ": sarım");
                free.RemoveAt(hit);
            }
        }

        [Test]
        public void Builder_MatchesTheFixedSizeGlbs()
        {
            var rules = Lib.rules;
            AssertSame("dokum_olugu_4kare", RaidRuleMesh.Trough(4, RaidRuleModels.Tiling(rules.trough)), rules.trough);
            AssertSame("yuruyen_yol_4kare", RaidRuleMesh.Walkway(4, 1, RaidRuleModels.Tiling(rules.belt)), rules.belt);
            // Durmuş bant (EDDY'nin savunması) aynı geometri ve malzeme: ayrı çizim yok
            string Names(string glb) => string.Join(",", AssetDatabase.LoadAssetAtPath<GameObject>(Variants + glb + ".prefab").GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Select(m => m.name).Distinct().OrderBy(n => n));
            Assert.AreEqual(Names("yuruyen_yol_4kare"), Names("yuruyen_yol_4kare_durmus"));
            AssertSame("yuruyen_yol_4kare_durmus", RaidRuleMesh.Walkway(4, 1, RaidRuleModels.Tiling(rules.belt)), rules.belt);
            var cloud = RaidRuleMesh.Cloud(new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) }, 5, ToCamera);
            Assert.AreEqual(12600, cloud.Sum(p => p.Mesh.triangles.Length / 3), "kart: 50 küre, 12 600 üçgen");
        }

        // ------------------------------------------------------------------ ölçüler
        [Test]
        public void Tokens_ReachTheLibraryPrefabsAndMaterials()
        {
            var lib = Lib; var rules = lib.rules;
            const string k = "ruleObjects.";
            Assert.AreEqual((int)N(k + "cloudSeed"), rules.cloudSeed); Assert.AreEqual(N(k + "troughSinkU"), rules.troughSink, 1e-5f); Assert.AreEqual(N(k + "container.hangU"), rules.containerHang, 1e-5f);
            foreach (var (top, key) in new[] { (rules.lift.RuleLabelTop, "lift"), (rules.container.RuleLabelTop, "container"), (rules.containerHanging.RuleLabelTop, "container"),
                (lib.barrelLit.RuleLabelTop, "barrel"), (lib.logsBurning.RuleLabelTop, "logsBurning"), (lib.weldArm.RuleLabelTop, "arm") }) Assert.AreEqual(N(k + "labelTopU." + key), top, 1e-5f, key);
            foreach (var piece in new[] { lib.core, lib.coreDamaged }) Assert.AreEqual(N(k + "coreScale"), piece.GetComponentsInChildren<Transform>(true).Single(t => t.name == "GLB_kok").localScale.x, 1e-5f);

            // Nokta ışıkları: GLB'nin getirdiği tek ışık, şiddeti three'nin değeri ÷ π
            foreach (var (root, key) in new (GameObject, string)[] { (lib.barrelLit.gameObject, "fuse"), (lib.logsBurning.gameObject, "fire"), (rules.lift.gameObject, "cabin") })
            {
                var l = root.GetComponentsInChildren<Light>(true).Single(); string at = k + "light." + key;
                Assert.AreEqual(N(at + ".intensity") / Mathf.PI, l.intensity, 1e-4f, key); Assert.AreEqual(N(at + ".range"), l.range, 1e-4f, key); Assert.AreEqual(LightShadows.None, l.shadows, key);
                Assert.AreEqual(ColorUtility.ToHtmlStringRGB(RaidTheme.Active.Get(at + ".color")), ColorUtility.ToHtmlStringRGB(l.color), key);
                Assert.Less(Vector3.Distance(root.transform.InverseTransformPoint(l.transform.position), new Vector3(N(at + ".at[0]"), N(at + ".at[1]"), -N(at + ".at[2]"))), 1e-3f, key);
            }
            foreach (var piece in new[] { lib.barrel, lib.logs, lib.weldArm, lib.plank, lib.scrap, lib.core, lib.coreDamaged }) Assert.IsEmpty(piece.GetComponentsInChildren<Light>(true), piece.name);

            foreach (var (name, color, smooth) in new[] { ("e5_kabin_zemin", "cabin.floor", "cabin.floorSmoothness"), ("e5_kabin_ayna", "cabin.mirror", "cabin.mirrorSmoothness"), ("e5_kabin_tavan", "cabin.ceiling", "cabin.ceilingSmoothness"),
                ("e5_hurda_govde", "scrap.body", "scrap.smoothness"), ("e5_hurda_yan", "scrap.side", "scrap.smoothness"), ("e5_hurda_golge", "scrap.shadow", "scrap.shadowSmoothness") })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Copies + name + ".mat");
                Assert.AreEqual(ColorUtility.ToHtmlStringRGB(RaidTheme.Active.Get(k + color)), ColorUtility.ToHtmlStringRGB(m.GetColor("_BaseColor")), name); Assert.AreEqual(N(k + smooth), m.GetFloat("_Smoothness"), 1e-5f, name);
            }

            // Asılı konteyner: gövdesi hangU'da, halatları vincin yüksekliğine; yerdeki zeminde. Gölge atmazlar (tasarımın tCargo'su)
            float Low(RaidRuleObject o) => o.GetComponentsInChildren<MeshRenderer>(true).Min(r => r.bounds.min.y);
            float High(RaidRuleObject o) => o.GetComponentsInChildren<MeshRenderer>(true).Max(r => r.bounds.max.y);
            Assert.AreEqual(N(k + "container.hangU"), Low(rules.containerHanging), 0.02f); Assert.AreEqual(N(k + "container.ropeTopU"), High(rules.containerHanging), 0.05f); Assert.AreEqual(0, Low(rules.container), 0.02f);
            foreach (var r in rules.container.GetComponentsInChildren<MeshRenderer>(true).Concat(rules.containerHanging.GetComponentsInChildren<MeshRenderer>(true))) Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, r.name);
        }

        /// <summary>Levhanın ve göstergenin yazısı TMP 3B (Ek5-C5'in kuralı): durağın harfi Loc'suz; açık olan yerininki.</summary>
        [Test]
        public void Signs_FollowTheStop_AndAreTranslated()
        {
            foreach (var (prefab, key, texts, font) in new[] { (Lib.rules.lift, "lift", new[] { "A", "B" }, "e5_yazi_durak") })
            {
                var o = Object.Instantiate(prefab);
                try
                {
                    string t = "pieceText." + key;
                    for (int i = 0; i < 2; i++)
                    {
                        o.Place(3, 4, i);
                        Assert.AreEqual((3, 4), (o.Cell.X, o.Cell.Y));
                        var text = o.GetComponentsInChildren<TextMeshPro>(false).Single();
                        Assert.AreEqual(texts[i], text.text); Assert.AreEqual(N(t + ".emU") * 10, text.fontSize, 1e-4f); Assert.AreEqual(font, text.fontSharedMaterial.name);
                        Assert.AreEqual(RaidTheme.Active.Text(t + ".font"), text.font.name); Assert.AreEqual(N("pieceText.envK"), text.fontSharedMaterial.GetFloat("_EnvK"), 1e-5f);
                        Assert.AreEqual(ColorUtility.ToHtmlStringRGB(RaidTheme.Active.Get(t + ".color")), ColorUtility.ToHtmlStringRGB(text.color)); Assert.AreEqual(ShadowCastingMode.Off, text.GetComponent<MeshRenderer>().shadowCastingMode);
                        text.ForceMeshUpdate(true, true);
                        Assert.LessOrEqual(text.preferredWidth, N(t + ".sizeU[0]"), texts[i] + " panele sığıyor");
                        Assert.IsNull(text.GetComponent<DeskLocText>());
                    }
                }
                finally { Object.DestroyImmediate(o.gameObject); }
            }
        }

        // ------------------------------------------------------------------ oluktaki birim
        /// <summary>Ek5-S199, tasarımın A3'ü (<c>hotRobot</c>): olukta duran bakım robotu kızgın modele geçer, tabanı ve halkası yüzeyde kalır,
        /// yalnız gövdesi troughSinkU kadar iner; uzman yüzeyde durur. Robot oluktan çıkınca olağan modeline döner: yürüyüşünün ilk adımında;
        /// oluğa varınca kızar. Önizlemenin hayaleti gideceği karenin görünüşündedir.</summary>
        [Test]
        public void Trough_MaintenanceRobotGlows_OnlyItsBodySinks()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var sim = FacilityDeskKit.Reach(79, GameData.Regions.First(r => FacilityMaps.EventFor(r, FacilityRules.All) == "oluk").Id);
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var board = live.Board; var B = live.State; var lib = Lib;
                var melt = Enumerable.Range(0, 64).Where(k => Baskin.CellAt(B, k % 8, k / 8).Melt && Baskin.UnitAt(B, k % 8, k / 8) == null).ToList();
                int free = Enumerable.Range(0, 64).First(k => { var c = Baskin.CellAt(B, k % 8, k / 8); return c.T == "floor" && c.O == null && !c.Melt && Baskin.UnitAt(B, k % 8, k / 8) == null; });
                Assert.GreaterOrEqual(melt.Count, 2, "boş oluk karesi");
                var robot = new Baskin.Unit { Id = 900, Type = "bakim", Side = 'e', Hp = 2, Max = 2, X = melt[0] % 8, Y = melt[0] / 8 };
                B.Units.Add(robot);
                var person = B.Units.First(Baskin.IsSpecialist); person.X = melt[1] % 8; person.Y = melt[1] / 8;
                RaidPiece Piece(Baskin.Unit u) { board.Sync(B, live.MarksFor(live.Current)); return board.UnitPiece(u.Id); }
                float RingTop(RaidPiece p) => p.State.Ring.renderer.bounds.max.y;

                var hot = Piece(robot);
                Assert.AreEqual(RaidPieceLibrary.Look.Burning, hot.Look); StringAssert.Contains("kizgin_robot", AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(lib.maintenanceHot.Sinking.gameObject)));
                Assert.AreEqual(RaidBoard3D.W(robot.X, robot.Y), hot.transform.position, "robotun yeri yüzeyde");
                Assert.AreEqual(lib.maintenanceHot.Sinking.localPosition.y - lib.rules.troughSink, hot.Sinking.localPosition.y, 1e-5f, "gövde iner");
                Assert.IsFalse(hot.State.Ring.renderer.transform.IsChildOf(hot.Sinking), "halka inmez");
                Assert.Greater(RingTop(hot), .05f, "halka oluğun ve işaretinin üstünde");
                Assert.AreEqual(RaidBoard3D.W(person.X, person.Y), board.UnitPiece(person.Id).transform.position, "uzman yüzeyde durur");
                Assert.AreSame(hot, Piece(robot), "aynı hâlde parça yeniden kurulmaz");

                RaidPiece GhostAt(int k)
                {
                    board.AddPreviewGhost(robot.Id, k % 8, k / 8);
                    return board.GetComponentsInChildren<RaidPiece>(true).Last(p => p.name == "Move preview ghost");
                }
                RaidPiece PushGhost(int k)
                {
                    board.SetPreview(new List<(float, float, string, Color)>(), new List<(int, int, int, int)> { (robot.X, robot.Y, k % 8, k / 8) });
                    return board.GetComponentsInChildren<RaidPiece>(true).Last(p => p.name == "Preview ghost");
                }
                void IsHot(RaidPiece p, string why)
                {
                    Assert.AreEqual(RaidPieceLibrary.Look.Burning, p.Look, why);
                    Assert.AreEqual(lib.maintenanceHot.Sinking.localPosition.y - lib.rules.troughSink, p.Sinking.localPosition.y, 1e-5f, why + ": gövde bir kez iner");
                }
                void IsCool(RaidPiece p, string why) { Assert.AreEqual(RaidPieceLibrary.Look.Normal, p.Look, why); Assert.IsNull(p.Sinking, why + ": gövde inmez"); }
                int inTrough = melt[0];
                IsHot(GhostAt(inTrough), "oluktaki hayalet"); IsCool(GhostAt(free), "oluktan çıkan hayalet"); IsCool(PushGhost(free), "oluktan itilen hayalet");
                Assert.AreEqual(hot.transform.rotation, GhostAt(free).transform.rotation, "hayaletin yönü kaynağınki");

                // Yürüyüş: Sync beklenmez. Düzenleme kipinde zaman ilerlemez; süresiz adım her kareyi tek karede geçer
                typeof(RaidBoard3D).GetField("machineStepSeconds", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(board, 0f);
                void Walk(int to, System.Action firstStep)
                {
                    robot.X = to % 8; robot.Y = to / 8;
                    var routine = board.AnimateMachineMoves(B);
                    Assert.IsTrue(routine.MoveNext(), "robot yürüyor"); firstStep();
                    for (int guard = 0; routine.MoveNext(); guard++) Assert.Less(guard, 64, "yürüyüş bitmedi");
                }
                hot.SetMachineTurn(RaidPieceState.Turn.Done);
                Walk(free, () =>
                {
                    var walking = board.UnitPiece(robot.Id);
                    IsCool(walking, "oluktan çıkan robot ilk adımda"); Assert.AreEqual(RaidPieceState.Turn.Done, walking.MachineTurn, "halkanın hâli sürer");
                    Assert.AreEqual((inTrough % 8, inTrough / 8), board.PieceTile(robot.Id), "yürüyüş oluktan başlar");
                });
                var cool = board.UnitPiece(robot.Id);
                IsCool(cool, "oluktan çıkan robot"); Assert.AreEqual(RaidBoard3D.W(robot.X, robot.Y), cool.transform.position);
                Assert.AreSame(cool, Piece(robot), "Sync yürüyen parçayı korur");
                IsHot(GhostAt(inTrough), "oluğa giden hayalet"); IsHot(PushGhost(inTrough), "oluğa itilen hayalet"); IsCool(GhostAt(free), "olağan hayalet");
                Walk(inTrough, () => IsCool(board.UnitPiece(robot.Id), "oluğa yürüyen robot"));
                IsHot(board.UnitPiece(robot.Id), "oluğa varan robot");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ------------------------------------------------------------------ fare
        static readonly MethodInfo PickMethod = typeof(RaidBoard3D).GetMethod("Pick", BindingFlags.Instance | BindingFlags.NonPublic);
        static (int x, int y)? Pick(RaidBoard3D board, Ray ray) => ((int x, int y)?)PickMethod.Invoke(board, new object[] { ray });

        /// <summary>Boşaltılmış gerçek tahtada tek nesne: görünen gövdesine giden ışınların en az %75'i karesini seçer (Ek4-V204'ün sınırı); dolu
        /// kareli nesne arkadaki boş kareyi yanda en çok %30, çaprazda %45 örter (Ek4-V198); konteyner, asansör ve meme duvar bloğu gibi arkadaki
        /// seçilebilir kareyi geçirir.</summary>
        [Test]
        public void Objects_AreHoveredOnTheirBody_AndLeaveTheSquareBehind()
        {
            var log = new StringBuilder(); var low = new List<string>();
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                foreach (var (region, what) in new[] { ("me", "varil"), ("me", "varil*"), ("sa", "kereste"), ("sa", "kereste*"), ("cn", "kol"), ("cn", "kalas"), ("cn", "hurda"), ("in", "RaidLift A"), ("jk", "RaidContainer"), ("jk", "RaidContainerHanging") })
                {
                    var sim = FacilityDeskKit.Reach(79, region);
                    FacilityDeskKit.StartFirst(sim);
                    live.OpenFacilityForValidation(sim);
                    var board = live.Board; var B = live.State; var cam = board.Camera;
                    foreach (var c in B.Cells) { c.T = "floor"; c.O = null; c.Shelf = c.Cloud = c.Melt = c.Flood = false; c.Belt = 0; }
                    B.Units.Clear(); B.Ev.Fuses.Clear();
                    const int x = 3, y = 4;
                    bool rule = what.StartsWith("Raid");
                    if (!rule) Baskin.CellAt(B, x, y).O = new Baskin.Obj { K = what.TrimEnd('*'), Hp = 1, Max = 1 };
                    if (what.EndsWith("*")) B.Ev.Fuses.Add(new Baskin.Fuse { X = x, Y = y, Due = 2 });
                    B.Ev.P = new Baskin.Pt(x, y); B.Ev.Q = new Baskin.Pt(7, 0);
                    var hz = new Baskin.HazardView();
                    if (region == "jk")
                    {
                        bool hang = what.EndsWith("Hanging"); var at = hang ? Baskin.CellAt(B, 7, 0) : Baskin.CellAt(B, x, y);
                        at.T = "wall"; at.Shelf = true;
                        if (hang) hz.Marks.Add(new Baskin.HazardMark { Kind = "crane_land", X = x, Y = y });
                    }
                    board.Build(B); board.Sync(B, new RaidBoard3D.Marks()); board.RuleModels.Sync(B, hz);
                    Physics.SyncTransforms();
                    var body = rule ? board.GetComponentsInChildren<RaidRuleObject>().Single(o => o.name == what || o.name == what + "(Clone)").gameObject : board.GetComponentsInChildren<RaidPiece>().Single(p => p.X == x && p.Y == y && p.Kind == what.TrimEnd('*')).gameObject;

                    var meshes = new List<MeshCollider>(); var rays = new List<Ray>();
                    try
                    {
                        foreach (var f in body.GetComponentsInChildren<MeshFilter>())
                            if (f.sharedMesh != null && f.GetComponent<MeshRenderer>() is MeshRenderer r && r.enabled && f.GetComponent<TMP_Text>() == null && r.sharedMaterial.renderQueue < 3000)
                            { var mc = new GameObject("ağ", typeof(MeshCollider)).GetComponent<MeshCollider>(); mc.transform.SetParent(f.transform, false); mc.sharedMesh = f.sharedMesh; meshes.Add(mc); }
                        Physics.SyncTransforms();
                        // Konteynerin halatları ve memenin tavan borusu gövde sayılmaz: karesinin üstündeki 2 birim
                        for (int j = 0; j < 60; j++)
                            for (int i = 0; i < 60; i++)
                            {
                                var ray = cam.ViewportPointToRay(cam.WorldToViewportPoint(RaidBoard3D.W(x, y) + cam.transform.right * ((i + 0.5f) / 30 - 1) * 1.2f + cam.transform.up * ((j + 0.5f) / 60 * 2.6f - 0.6f)));
                                float best = 200; Vector3 hit = default;
                                foreach (var mc in meshes) if (mc.Raycast(ray, out var h, best)) { best = h.distance; hit = h.point; }
                                if (best < 200 && hit.y < 2f && Mathf.Abs(hit.x - RaidBoard3D.W(x, y).x) <= 0.5f && Mathf.Abs(hit.z - RaidBoard3D.W(x, y).z) <= 0.5f) rays.Add(ray);
                            }
                    }
                    finally { foreach (var mc in meshes) Object.DestroyImmediate(mc.gameObject); Physics.SyncTransforms(); }
                    float own = rays.Count(r => Pick(board, r) is (int, int) t && t == (x, y)) / (float)rays.Count;
                    log.Append($"{what}: gövde {own:P0} / {rays.Count}");
                    Assert.Greater(rays.Count, 60, what); if (own < 0.75f) low.Add($"{what} gövde {own:P0}");

                    var pickable = (HashSet<int>)typeof(RaidBoard3D).GetField("pickable", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                    var flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0 || Vector3.Dot(RaidBoard3D.W(x + dx, y + dy) - RaidBoard3D.W(x, y), flat) <= 0.1f) continue;
                            pickable.Clear(); if (rule) pickable.Add((y + dy) * 8 + x + dx);
                            int hits = 0;
                            for (int k = 0; k < 121; k++)
                            {
                                var p = RaidBoard3D.W(x + dx + (k % 11 / 10f - 0.5f) * 0.9f, y + dy + (k / 11 / 10f - 0.5f) * 0.9f);
                                if (Pick(board, new Ray(cam.transform.position, p - cam.transform.position)) is (int, int) t && t == (x, y)) hits++;
                            }
                            float share = hits / 121f; bool diagonal = dx != 0 && dy != 0;
                            log.Append($" · {(diagonal ? "çapraz" : "yan")} {share:P0}");
                            if (share > (diagonal ? 0.45f : 0.30f)) low.Add($"{what} ({dx},{dy}) örtme {share:P0}");
                        }
                    pickable.Clear();
                    log.AppendLine();
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            TestContext.WriteLine(log.ToString());
            Assert.IsEmpty(low, string.Join("; ", low) + "\n" + log);
        }

        /// <summary>
        /// 22 Aralık 2026 (geliştiricinin raporu: önündeki bakım robotu yüzünden H'ye tıklanmıyordu): önde duran makinenin ya da uyanma
        /// hayaletinin seçim kutusu arkasındaki ekip biriminin görünen gövdesini örtmez (<c>RaidBoard3D.SeenUnit</c>). Ekranda birimin hemen önüne
        /// (kameraya en yakın çapraz kare) bakım robotu, dron ya da uyanma hayaleti konur. Birimin görünen modeline giden ışınların en az %95'i
        /// birimin karesini, en çok %1'i öndekininkini seçer (kural öncesi robotta %91'di); kural öncesi öndekini seçen, öndekinin görünen gövdesine giden ışınlar onda kalır
        /// (dronun kutusundan taşan pervanelerinin arkasındaki kare zaten eskiden de seçiliyordu, sayılmaz). Kurulum örtmeyi sınar: birimin
        /// görünen ışınlarının %2'sinden çoğu kural öncesi öndekini seçer (yoksa kural olmadan da tutardı). Tahtada duvar ve nesne yok, oda
        /// olayının nozulları arkadaki köşede: kural öncesi sonuç ilk çarpılan kare ya da parçanın karesidir.
        /// </summary>
        [Test]
        public void Units_AMachineInFront_DoesNotHideTheUnitBehind()
        {
            var log = new StringBuilder(); var low = new List<string>();
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var sim = FacilityDeskKit.Reach(79, "weu");
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var board = live.Board; var B = live.State; var cam = board.Camera;
                foreach (var c in B.Cells) { c.T = "floor"; c.O = null; c.Shelf = c.Cloud = c.Melt = c.Flood = false; c.Belt = 0; }
                // Odanın olayı (bulut) iki nozul kurar: kameradan uzak köşeye
                B.Ev.P = B.Ev.Q = new Baskin.Pt(7, 0);
                var unit = B.Units.First(u => u.Side == 'p' && !u.Dead && !u.Out && !Baskin.IsDog(u));
                B.Units.RemoveAll(u => u != unit);
                unit.X = 3; unit.Y = 3;
                var flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                var front = (from dy in new[] { -1, 0, 1 } from dx in new[] { -1, 0, 1 } where dx != 0 || dy != 0
                             orderby Vector3.Dot(RaidBoard3D.W(3 + dx, 3 + dy) - RaidBoard3D.W(3, 3), flat) select (x: 3 + dx, y: 3 + dy)).First();
                foreach (var type in new[] { "bakim", "dron", "uyanma" })
                {
                    bool wake = type == "uyanma";
                    var t = Baskin.UnitTypes[wake ? "dron" : type];
                    var machine = wake ? null : new Baskin.Unit { Id = B.NextId++, Type = type, Side = 'e', X = front.x, Y = front.y, Hp = t.Hp, Max = t.Hp, Armor = t.Armor };
                    if (machine != null) B.Units.Add(machine);
                    var marks = new RaidBoard3D.Marks();
                    if (wake) marks.Spawns.Add(front.y * Baskin.N + front.x);
                    board.Build(B); board.Sync(B, marks);
                    Physics.SyncTransforms();
                    var mine = board.UnitPiece(unit.Id).gameObject;
                    var theirs = wake ? board.WakeGhosts.Single(g => g.key == front.y * Baskin.N + front.x).model : board.UnitPiece(machine.Id).gameObject;
                    var meshes = new List<(MeshCollider mc, GameObject owner)>(); var rays = new List<(Ray ray, GameObject owner)>();
                    try
                    {
                        foreach (var owner in new[] { mine, theirs })
                            foreach (var f in owner.GetComponentsInChildren<MeshFilter>())
                                if (f.sharedMesh != null && f.GetComponent<MeshRenderer>() is MeshRenderer r && r.enabled && f.GetComponent<TMP_Text>() == null)
                                { var mc = new GameObject("ağ", typeof(MeshCollider)).GetComponent<MeshCollider>(); mc.transform.SetParent(f.transform, false); mc.sharedMesh = f.sharedMesh; meshes.Add((mc, owner)); }
                        Physics.SyncTransforms();
                        var at = (RaidBoard3D.W(3, 3) + RaidBoard3D.W(front.x, front.y)) * 0.5f;
                        for (int j = 0; j < 80; j++)
                            for (int i = 0; i < 60; i++)
                            {
                                var ray = cam.ViewportPointToRay(cam.WorldToViewportPoint(at + cam.transform.right * ((i + 0.5f) / 30 - 1) * 0.9f + cam.transform.up * ((j + 0.5f) / 40 - 1) * 1.4f));
                                float best = 200; GameObject seen = null;
                                foreach (var (mc, owner) in meshes) if (mc.Raycast(ray, out var h, best)) { best = h.distance; seen = owner; }
                                if (seen != null) rays.Add((ray, seen));
                            }
                    }
                    finally { foreach (var (mc, _) in meshes) Object.DestroyImmediate(mc.gameObject); Physics.SyncTransforms(); }
                    var hits = new RaycastHit[16];
                    (int, int)? Before(Ray ray)
                    {
                        int n = Physics.RaycastNonAlloc(ray, hits, 200f);
                        foreach (var h in hits.Take(n).OrderBy(h => h.distance))
                        {
                            if (h.collider.GetComponentInParent<RaidCell>() is RaidCell c) return (c.X, c.Y);
                            if (h.collider.GetComponentInParent<RaidPiece>() is RaidPiece p) return (p.X, p.Y);
                        }
                        return null;
                    }
                    var own = rays.Where(r => r.owner == mine).ToList(); var other = rays.Where(r => r.owner == theirs).ToList();
                    int covered = own.Count(r => Before(r.ray) == front);
                    float share = own.Count(r => Pick(board, r.ray) is (int, int) p && p == (3, 3)) / (float)own.Count;
                    var kept = other.Where(r => Before(r.ray) == front).ToList();
                    int lost = kept.Count(r => Pick(board, r.ray) != front);
                    int behind = other.Count(r => Pick(board, r.ray) is (int, int) p && p == (3, 3));
                    int taken = own.Count(r => Pick(board, r.ray) == front);
                    int stolen = other.Count(r => Pick(board, r.ray) is (int, int) p && p == (3, 3) && Before(r.ray) != (3, 3));
                    log.AppendLine($"{type} önde {front}: birim {share:P1} / {own.Count} (kural öncesi makineyi seçen {covered}); makinenin gövdesi: kural öncesi "
                                   + $"makinede {kept.Count} / {other.Count}, bunlardan kaybedilen {lost}; birimin karesini seçen {behind}, kural öncesi seçmeyen {stolen}");
                    Assert.Greater(own.Count, 100, type); Assert.Greater(other.Count, 100, type);
                    if (covered * 50 <= own.Count) low.Add($"{type}: kurulum örtmeyi sınamıyor ({covered} / {own.Count})");
                    // İnsan figüründe kutunun dışına uzanan kol ve kit arkadaki kareyi seçer (kutu tasarımın: 0,44 × 0,98); öndeki makine almaz
                    if (taken * 100 > own.Count) low.Add($"{type}: birimin görünen gövdesinden makineye giden {taken} / {own.Count}");
                    if (share < 0.95f) low.Add($"{type}: birim {share:P1}");
                    if (lost > kept.Count / 100) low.Add($"{type}: makinenin gövdesinden kaybedilen {lost}");
                    if (stolen > other.Count / 100) low.Add($"{type}: makinenin gövdesinden birime yeni kayan {stolen}");
                    if (machine != null) B.Units.Remove(machine);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            TestContext.WriteLine(log.ToString());
            Assert.IsEmpty(low, string.Join("; ", low) + "\n" + log);
        }

        /// <summary>Nesneler karelerinde: kutuları en çok tasarımın kendi taşması kadar taşar (GLB'lerin ölçüsü), çarpıştırıcıları karesini söyler.</summary>
        [Test]
        public void Objects_StayInTheirSquares()
        {
            Bounds Body(GameObject go) => go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<TMP_Text>() == null).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            foreach (var (go, over) in new[]
            {
                (Lib.barrel.gameObject, 0f), (Lib.plank.gameObject, 0f), (Lib.scrap.gameObject, 0f), (Lib.core.gameObject, 0f), (Lib.rules.container.gameObject, 0f), (Lib.rules.containerHanging.gameObject, 0f), (Lib.rules.ash, 0f),
                // Tasarımın kendisi taşıyor: yanan yığının alevi, asansörün kasası, düşmüş çekirdeğin parçaları (GLB'nin kutusu)
                (Lib.logsBurning.gameObject, 0.03f), (Lib.rules.lift.gameObject, 0.05f), (Lib.coreDamaged.gameObject, 0.03f), (Lib.rules.coreFallen, 0.07f),
            })
            {
                var b = Body(go);
                foreach (float side in new[] { b.max.x, -b.min.x, b.max.z, -b.min.z }) Assert.LessOrEqual(side, 0.5f + Mathf.Max(0.02f, over), go.name);
            }
            foreach (var o in new[] { Lib.rules.lift, Lib.rules.container, Lib.rules.containerHanging })
            {
                Assert.IsTrue(o.Cell.Model, o.name); Assert.AreSame(o.gameObject, o.Cell.gameObject);
                var c = o.GetComponent<BoxCollider>(); Assert.LessOrEqual(Mathf.Max(c.size.x, c.size.z), 0.96f, o.name);
            }
        }
    }
}
