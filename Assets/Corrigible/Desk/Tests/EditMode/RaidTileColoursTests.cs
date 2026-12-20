using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-I3 (Ek5-S175 (b)): TESSEL istifinin konteynerleri ve EDDY arabasının bavulları rengini kareden alır. Altın tablo tasarımın
    /// üretecinden (<c>kaynak/three/rtex.js</c> <c>rng</c>, <c>sk.js</c> <c>tWall</c> ve <c>aWall</c>; plan Ek5-I3): alt kat · üst kat.
    /// Seçim yalnız karedendir: aynı baskın iki kez kurulunca, kayıttan devamda ve yıkılıp yeniden giydirilen duvarda renk aynı.
    /// </summary>
    public class RaidTileColoursTests
    {
        static readonly (string sq, int[] colours)[] Tessel =
        {
            ("A8", new[] { 4, 0, 4, 4, 2, 2 }), ("H8", new[] { 0, 4, 0, 3, 0, 0 }), ("A6", new[] { 1, 0, 1, 1, 4, 2 }), ("G6", new[] { 2, 4, 1, 1, 3, 2 }),
            ("H4", new[] { 0, 0, 1, 2, 0, 2 }), ("B6", new[] { 0, 4, 2, 1, 4, 3 }), ("A2", new[] { 1, 2, 1, 4, 3, 0 }), ("B2", new[] { 2, 4, 3, 1, 1, 0 }),
            ("G1", new[] { 0, 0, 4, 2, 1, 3 }), ("H1", new[] { 0, 2, 1, 4, 2, 2 }), ("B7", new[] { 0, 4, 0, 1, 2, 1 }), ("C7", new[] { 4, 2, 4, 0, 1, 1 }),
        };
        static readonly (string sq, int[] colours)[] Eddy =
        {
            ("B7", new[] { 2, 0, 5, 1, 1, 2 }), ("C7", new[] { 9, 4, 3, 0, 5, 1 }), ("H7", new[] { 0, 8, 3, 0, 4, 5 }), ("H6", new[] { 0, 7, 0, 1, 4, 5 }),
            ("A8", new[] { 6, 5, 2, 3, 4, 3 }), ("A7", new[] { 6, 5, 3, 3, 2, 2 }), ("A1", new[] { 10, 8, 9, 2, 1, 0 }), ("B6", new[] { 4, 6, 3, 2, 2, 0 }),
        };

        /// <summary>Kare adı → Core'un (x, y)'si: sütun A 0, satır 8 numaralı 0.</summary>
        static (int x, int y) At(string sq) => (sq[0] - 'A', 8 - (sq[1] - '0'));
        static int[] PickTessel(int x, int y) => RaidTileColours.Pick(RaidTileColours.Form.Containers, 7, 13, 3, 5, 5, x, y);
        static int[] PickEddy(int x, int y) => RaidTileColours.Pick(RaidTileColours.Form.Bags, 11, 7, 5, 11, 6, x, y);

        [Test]
        public void Generator_MatchesTheDesignsGoldenTable()
        {
            foreach (var (sq, colours) in Tessel) { var (x, y) = At(sq); CollectionAssert.AreEqual(colours, PickTessel(x, y), "TESSEL " + sq); }
            foreach (var (sq, colours) in Eddy) { var (x, y) = At(sq); CollectionAssert.AreEqual(colours, PickEddy(x, y), "EDDY " + sq); }
        }

        /// <summary>Üreteç yalnız (x, y)'ye bağlı: çağrı sırası ve tekrar sonucu değiştirmez; dizinler listenin içinde.</summary>
        [Test]
        public void Generator_DependsOnlyOnTheTile()
        {
            var first = new Dictionary<(int, int), (int[] t, int[] e)>();
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) first[(x, y)] = (PickTessel(x, y), PickEddy(x, y));
            for (int y = 7; y >= 0; y--)
                for (int x = 7; x >= 0; x--)
                {
                    var (t, e) = first[(x, y)];
                    CollectionAssert.AreEqual(t, PickTessel(x, y));
                    CollectionAssert.AreEqual(e, PickEddy(x, y));
                    Assert.AreEqual(RaidTileColours.Items, t.Length);
                    Assert.IsTrue(t.All(c => c >= 0 && c < 5), $"TESSEL {x},{y}");
                    Assert.IsTrue(e.Take(3).All(c => c >= 0 && c < 11) && e.Skip(3).All(c => c >= 0 && c < 6), $"EDDY {x},{y}: üst kat ilk altı renkten");
                }
            Assert.AreEqual(5, first.Values.SelectMany(v => v.t).Distinct().Count(), "64 karede beş konteyner rengi de çıkar");
            Assert.AreEqual(11, first.Values.SelectMany(v => v.e).Distinct().Count(), "64 karede on bir bavul rengi de çıkar");
            Assert.IsNull(RaidTileColours.Pick(RaidTileColours.Form.None, 7, 13, 3, 5, 5, 0, 0), "biçimsiz blok renk seçmez");
        }

        // ------------------------------------------------------------------ kitin bloğu

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
        static RaidRoomKit Kit(string id) => Lib.kits.Single(k => k != null && k.id == id);
        static string[] Names(IEnumerable<Material> materials) => materials.Select(m => m.name).ToArray();

        /// <summary>Blok yalnız TESSEL'de ve EDDY'de; katsayıları altın tabloyu verir, her renginin malzemesi var.</summary>
        [Test]
        public void Palette_OnlyTesselAndEddy_GivesTheGoldenTable()
        {
            CollectionAssert.AreEquivalent(new[] { "jk", "sea" }, Lib.kits.Append(Lib.defaultKit).Where(k => k.tilePalette != null && !k.tilePalette.Empty).Select(k => k.id));
            foreach (var (id, table, colours, parts) in new[] { ("jk", Tessel, 5, 3), ("sea", Eddy, 11, 1) })
            {
                var palette = Kit(id).tilePalette;
                foreach (var (sq, golden) in table) { var (x, y) = At(sq); CollectionAssert.AreEqual(golden, palette.Pick(x, y), id + " " + sq); }
                Assert.AreEqual(colours, palette.colours.Length, id);
                Assert.IsTrue(palette.colours.All(c => c.materials.Length == parts && c.materials.All(m => m != null)), id + ": her rengin her parçasında malzeme");
                Assert.AreEqual(colours, palette.colours.Select(c => c.materials[0]).Distinct().Count(), id + ": renkler ayrı malzeme");
                Assert.IsTrue(palette.items.All(i => i.subMeshes.Length == parts), id);
            }
        }

        /// <summary>Ağ bölündü (TESSEL 17 → 19, EDDY 11 → 12): alt ağ başına bir malzeme, hiçbir alt ağ iki parçada değil, her parça kendi katında
        /// ve sırasında (kuzeyden güneye), dizin aralıkları örtüşmeden bütün ağı kaplar.</summary>
        [Test]
        public void Mesh_EachItemOwnsItsSubMeshes()
        {
            foreach (var (id, subs) in new[] { ("jk", 19), ("sea", 12) })
            {
                var kit = Kit(id); var mesh = kit.wallModel.mesh; var palette = kit.tilePalette;
                Assert.AreEqual(subs, mesh.subMeshCount, id);
                Assert.AreEqual(subs, kit.wallModel.materials.Length, id + ": alt ağ başına malzeme");
                var owned = palette.items.SelectMany(i => i.subMeshes).ToArray();
                Assert.AreEqual(owned.Length, owned.Distinct().Count(), id + ": alt ağ tek parçanın");

                int at = 0;
                foreach (var d in Enumerable.Range(0, subs).Select(i => mesh.GetSubMesh(i)).OrderBy(d => d.indexStart)) { Assert.AreEqual(at, d.indexStart, id); at += d.indexCount; }
                Assert.AreEqual(mesh.triangles.Length, at, id + ": bütün dizinler bir kez");

                Bounds Box(RaidTilePalette.Item item)
                {
                    var b = mesh.GetSubMesh(item.subMeshes[0]).bounds;
                    foreach (int s in item.subMeshes) b.Encapsulate(mesh.GetSubMesh(s).bounds);
                    return b;
                }
                var boxes = palette.items.Select(Box).ToArray();
                for (int i = 0; i < 6; i++)
                {
                    if (i % 3 > 0) Assert.Less(boxes[i].center.z, boxes[i - 1].center.z - 0.2f, $"{id} parça {i}: sıra kuzeyden güneye");
                    if (i >= 3) Assert.Greater(boxes[i].min.y, boxes[i - 3].max.y, $"{id} parça {i}: üst kat");
                    Assert.Less(boxes[i].size.z, 0.35f, $"{id} parça {i}: tek kutu");
                }
                // B6 paketin karesi: modelin kendi malzemeleri
                var (x, y) = At("B6");
                CollectionAssert.AreEqual(kit.wallModel.materials, palette.Dress(kit.wallModel.materials, x, y), id + ": B6 modelin kendisi");
            }
        }

        // ------------------------------------------------------------------ giydirme

        /// <summary>Kare verilmezse (Baskin-ortamlari; Ek5-V409) modelin malzemeleri; verilirse yalnız düz duvar karenin renklerinde: ayrık blok ve raf
        /// kendi modelinde, bloğu olmayan kitte fark yok. Kitin listesi değişmez.</summary>
        [Test]
        public void Skin_ColoursOnlyThePlainWallOfAKnownTile()
        {
            var go = Object.Instantiate(Lib.wall.gameObject);
            try
            {
                var skin = go.GetComponent<RaidTileSkin>();
                var (x, y) = At("C7");
                foreach (var id in new[] { "jk", "sea" })
                {
                    var kit = Kit(id);
                    var model = kit.wallModel.materials.ToArray();
                    skin.Apply(0, false, RaidTileMask.AxisNone, kit);
                    Assert.IsNull(skin.AppliedTile);
                    CollectionAssert.AreEqual(model, skin.Body.sharedMaterials, id + ": karesiz giydirme modelin kendisi");

                    skin.Apply(0, false, RaidTileMask.AxisNone, kit, tile: (x, y));
                    Assert.AreEqual((x, y), skin.AppliedTile);
                    var worn = skin.Body.sharedMaterials;
                    var picked = kit.tilePalette.Pick(x, y);
                    var touched = new HashSet<int>();
                    for (int i = 0; i < 6; i++)
                    {
                        var item = kit.tilePalette.items[i];
                        for (int p = 0; p < item.subMeshes.Length; p++)
                        {
                            touched.Add(item.subMeshes[p]);
                            var want = picked[i] == item.modelColour ? model[item.subMeshes[p]] : kit.tilePalette.colours[picked[i]].materials[p];
                            Assert.AreSame(want, worn[item.subMeshes[p]], $"{id} C7 parça {i} yuva {p}");
                        }
                    }
                    for (int s = 0; s < model.Length; s++) if (!touched.Contains(s)) Assert.AreSame(model[s], worn[s], $"{id} alt ağ {s}: renk taşımayan yuva aynı");
                    CollectionAssert.AreNotEqual(model, worn, id + ": C7 B6'nın renginde değil");
                    CollectionAssert.AreEqual(model, kit.wallModel.materials, id + ": kitin listesi değişmez");

                    skin.Apply(0, true, RaidTileMask.AxisNone, kit, tile: (x, y));
                    CollectionAssert.AreEqual(kit.isolatedModel.materials, skin.Body.sharedMaterials, id + ": ayrık blok (duvar2) kendi renginde");
                    skin.Apply(0, false, RaidTileMask.AxisNS, kit);
                    var shelf = skin.Body.sharedMaterials;
                    skin.Apply(0, false, RaidTileMask.AxisNS, kit, tile: (x, y));
                    CollectionAssert.AreEqual(shelf, skin.Body.sharedMaterials, id + ": kayar raf kendi renginde");
                }
                var plain = Kit("cn");
                skin.Apply(0, false, RaidTileMask.AxisNone, plain, tile: (x, y));
                CollectionAssert.AreEqual(plain.wallModel.materials, skin.Body.sharedMaterials, "bloğu olmayan kitte kare rengi yok");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Baskin.unity'nin tahtası, harekâtın gerçek odasıyla: aynı baskın iki kez kurulunca ve kayıttan (<see cref="Replay.Restore(GameRecord)"/>)
        /// devamda duvarların renkleri aynı; yıkılan duvar yeniden kurulunca (geri al) rengini korur ve komşularınınki değişmez.</summary>
        [TestCase("jk")]
        [TestCase("sea")]
        public void Board_RebuiltRestoredAndBrokenWalls_KeepTheirColours(string region)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var kit = Kit(region);
                Dictionary<(int x, int y), string[]> Open(Simulation sim) { live.OpenFacilityForValidation(sim); return Walls(); }
                Dictionary<(int x, int y), string[]> Walls()
                {
                    var worn = new Dictionary<(int, int), string[]>();
                    for (int y = 0; y < Baskin.N; y++)
                        for (int x = 0; x < Baskin.N; x++)
                        {
                            var skin = board.TileSkin(x, y);
                            if (skin == null || skin.Shape != RaidTileSkin.TileShape.Wall) continue;
                            Assert.AreEqual((x, y), skin.AppliedTile, $"tahta kareyi verir {x},{y}");
                            if (skin.Body.GetComponent<MeshFilter>().sharedMesh != kit.wallModel.mesh) continue;
                            CollectionAssert.AreEqual(Names(kit.tilePalette.Dress(kit.wallModel.materials, x, y)), Names(skin.Body.sharedMaterials), $"{region} {x},{y}");
                            worn[(x, y)] = Names(skin.Body.sharedMaterials);
                        }
                    return worn;
                }
                void Same(Dictionary<(int x, int y), string[]> want, Dictionary<(int x, int y), string[]> got, string when)
                {
                    CollectionAssert.AreEquivalent(want.Keys, got.Keys, when);
                    foreach (var kv in want) CollectionAssert.AreEqual(kv.Value, got[kv.Key], $"{when}: {region} {kv.Key}");
                }
                Simulation Raid() { var sim = FacilityDeskKit.Reach(79, region); FacilityDeskKit.StartFirst(sim); return sim; }

                var played = Raid();
                var first = Open(played);
                Assert.IsNotEmpty(first, region + ": odada düz duvar var");
                Same(first, Open(Raid()), "aynı baskın ikinci kez");
                Same(first, Open(Replay.Restore(played.Record)), "kayıttan devam");

                var B = live.State;
                var (bx, by) = first.Keys.OrderBy(k => k.y).ThenBy(k => k.x).First();
                Baskin.CellAt(B, bx, by).T = "floor";
                board.Sync(B, new RaidBoard3D.Marks());
                Assert.IsFalse(board.TileSkin(bx, by) != null && board.TileSkin(bx, by).Shape == RaidTileSkin.TileShape.Wall, "duvar yıkıldı");
                foreach (var kv in Walls()) if (first.TryGetValue(kv.Key, out var before)) CollectionAssert.AreEqual(before, kv.Value, $"yıkımdan sonra komşu {kv.Key}");
                Baskin.CellAt(B, bx, by).T = "wall";
                board.Sync(B, new RaidBoard3D.Marks());
                Same(first, Walls(), "yıkılıp yeniden giydirilen duvar");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ------------------------------------------------------------------ kapı

        /// <summary>Rev9 kapısı bloğun bütün malzemelerini düz duvarın yüzeyi olarak ölçer (model yalnız B6'nın renklerini taşır). Kapıyı her renkte
        /// ana dolgu bağlar (Ek5-S37 (a)): konteynerin çatısı, bavulun gövdesi; hepsi geçer. Konteynerin ucu ve yanı ölçülür, eşik dışında kalan
        /// üç rengin altı malzemesi (tasarımın ham rengi; bugün de her istifte çizilir) Ek5-S181.</summary>
        [Test]
        public void Gate_MeasuresEveryPaletteMaterial()
        {
            foreach (var id in new[] { "jk", "sea" })
            {
                var kit = Kit(id);
                var surfaces = RaidKitGate.Rev9Surfaces(kit, Lib);
                foreach (var m in kit.tilePalette.colours.SelectMany(c => c.materials).Distinct())
                {
                    var s = surfaces.Single(q => q.Material == m);
                    Assert.IsTrue(s.Palette && s.Parts.Contains("wall") && s.Role == RaidKitGate.Rev9Role.Wall, id + " " + m.name);
                    Assert.IsNotNull(s.Mean, id + " " + m.name + " ölçüldü");
                    CollectionAssert.IsEmpty(s.Failures, id + " " + m.name);
                }
                int main = id == "jk" ? 1 : 0;
                foreach (var c in kit.tilePalette.colours)
                    Assert.IsTrue(surfaces.Single(q => q.Material == c.materials[main]).Gated, id + " " + c.materials[main].name + ": ana dolgu kapıda");
                CollectionAssert.AreEquivalent(id == "jk" ? new[] { "m0", "m3", "m4", "m7", "m20", "m23" }.Select(n => "e5b_TESSEL_duvar_" + n) : new string[0],
                    surfaces.Where(q => q.Excluded != null && q.Excluded.Contains("Ek5-S181")).Select(q => q.Material.name), id + ": eşik dışında ölçülen uç ve yanlar");
            }
        }
    }
}
