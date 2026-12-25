using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Duvar hasarı (SonSalter_DuvarHasari, 23 Aralık 2026): on iki bölge kitinin 24 duvarının üç hâli (sağlam, hasarlı, yıkık) kitte; hâl
    /// Core'un darbesinden (0 sağlam, 1 hasarlı, yıkılınca moloz izi → yıkık); hasarlı duvar köprü ve çift almaz; TESSEL ve EDDY'nin kare başına
    /// renkleri üç hâlde aynı; yıkık model dönmez; pus düzeltmesi hasarlı ve yıkık modellerde de. Tahtada model her yayımda Core'la aynı
    /// (vuruş, Geri al, yükleme). Ağlar tek seferlik betikle pişti (kopyası paketin raporunda).
    /// </summary>
    public class RaidWallDamageTests
    {
        const string MeshDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Meshes/";
        const string VarDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/";
        const string Copies = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/";
        const string Package = DocsPaths.Root + "/UI_Rev6/SonSalter_DuvarHasari/";

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);
        static RaidRoomKit Kit(string id) => Lib.kits.Single(k => k != null && k.id == id);

        /// <summary>Kit, tesis, düz duvarın ve ayrık bloğun paket adı (ayrık bloğu olmayan HEADWATER'da null).</summary>
        static readonly (string id, string fac, string wall, string iso)[] Walls =
        {
            ("weu", "VERITY", "veri_blogu", "ayrik_blok"), ("na", "WAYPOINT", "duvar", "duvar2"), ("oc", "HALCYON", "duvar", "duvar2"),
            ("cn", "PARAGON", "duvar", "duvar2"), ("jk", "TESSEL", "duvar", "duvar2"), ("sea", "EDDY", "duvar", "duvar2"),
            ("sa", "HEADWATER", "duvar", null), ("af", "CAIRN", "duvar", "duvar2"), ("me", "EMBER", "duvar", "duvar2"),
            ("in", "SOLACE", "duvar", "duvar2"), ("eeu", "QUORUM", "duvar", "duvar2"), ("ru", "BOREALIS", "duvar", "duvar2"),
        };

        /// <summary>Pişen bütün hasarlı ve yıkık modeller (paket adı ve kitteki modeli), EDDY'nin bavul kafesinin üçü dahil.</summary>
        static IEnumerable<(string key, RaidModelMesh model)> Baked()
        {
            foreach (var (id, fac, wall, iso) in Walls)
            {
                var kit = Kit(id);
                yield return (fac + "/" + wall + "_hasarli", kit.wallDamaged);
                yield return (fac + "/" + wall + "_yikik", kit.wallBroken);
                if (iso == null) continue;
                yield return (fac + "/" + iso + "_hasarli", kit.isolatedDamaged);
                yield return (fac + "/" + iso + "_yikik", kit.isolatedBroken);
            }
            var sea = Kit("sea");
            yield return ("EDDY/duvar3", sea.wall3Model);
            yield return ("EDDY/duvar3_hasarli", sea.wall3Damaged);
            yield return ("EDDY/duvar3_yikik", sea.wall3Broken);
        }

        static void CheckModel(RaidModelMesh model, string key, string at)
        {
            Assert.IsNotNull(model?.mesh, at + ": " + key);
            Assert.AreEqual(MeshDir + "e5b_" + key.Replace('/', '_') + ".asset", AssetDatabase.GetAssetPath(model.mesh), at);
            Assert.AreEqual(model.mesh.subMeshCount, model.materials.Length, at + ": alt ağ başına malzeme");
            CollectionAssert.AllItemsAreNotNull(model.materials, at);
            foreach (var m in model.materials.Distinct())
            {
                Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name, at + " " + m.name);
                Assert.IsFalse(m.IsKeywordEnabled("_EMISSION") && m.GetColor("_EmissionColor").maxColorComponent > 1e-3f, at + " " + m.name + ": ışımaz");
            }
        }

        /// <summary>
        /// On iki kitin 24 duvarının üç hâli dolu (PROMPT §6): her kitte düz duvar, on bir kitte ayrık blok, EDDY'de bavul kafesi (oyun çizmez;
        /// kart ve kit sayfaları için). Ağlar paketin modelinin kendisi: kutusu modeller.json'unki (kitin r180'iyle x, y, −z), alt ağ sayısı aynı.
        /// <see cref="RaidRoomKit.WallModel"/> hâle göre seçer; ayrık bloğu olmayan HEADWATER düz duvarın hâllerini kullanır. Yıkık model
        /// dönmez (<see cref="RaidPieceLibrary.BreachRubbleYaw"/> 0). Varsayılan kitin hasarlısı ve yıkığı yok: hasarlıda sağlam blok (çatlak
        /// çizgileriyle), yıkıkta bugünkü kırık dolap enkazı.
        /// </summary>
        [Test]
        public void EveryRegionKit_HasAllThreeStates_OfEveryWall()
        {
            var json = JArray.Parse(File.ReadAllText(Package + "modeller.json"));
            var boxes = json.ToDictionary(e => ((string)e["dosya"]).Substring(4).Replace(".glb", ""), e => e);
            Assert.AreEqual(48, boxes.Count, "paketin 48 modeli");
            int walls = 0;
            foreach (var (id, fac, wall, iso) in Walls)
            {
                var kit = Kit(id);
                Assert.IsNotNull(kit.wallModel?.mesh, id);
                CheckModel(kit.wallDamaged, fac + "/" + wall + "_hasarli", id + " düz duvar hasarlı");
                CheckModel(kit.wallBroken, fac + "/" + wall + "_yikik", id + " düz duvar yıkık");
                walls++;
                if (iso != null)
                {
                    Assert.IsNotNull(kit.isolatedModel?.mesh, id);
                    Assert.AreNotSame(kit.wallModel.mesh, kit.isolatedModel.mesh, id + ": ayrık blok kendi modeli");
                    CheckModel(kit.isolatedDamaged, fac + "/" + iso + "_hasarli", id + " ayrık hasarlı");
                    CheckModel(kit.isolatedBroken, fac + "/" + iso + "_yikik", id + " ayrık yıkık");
                    walls++;
                }
                else
                {
                    Assert.AreSame(kit.wallDamaged.mesh, kit.isolatedDamaged.mesh, id + ": ayrık blok düz duvarın hasarlısı");
                    Assert.AreSame(kit.wallBroken.mesh, kit.isolatedBroken.mesh, id + ": ayrık blok düz duvarın yıkığı");
                }
                foreach (bool isolated in new[] { false, true })
                {
                    bool own = isolated && kit.isolatedModel?.mesh != null;
                    Assert.AreSame(own ? kit.isolatedModel : kit.wallModel, kit.WallModel(isolated, RaidRoomKit.Intact), id + " sağlam");
                    Assert.AreSame(own ? kit.isolatedDamaged : kit.wallDamaged, kit.WallModel(isolated, RaidRoomKit.Damaged), id + " hasarlı");
                    Assert.AreSame(own ? kit.isolatedBroken : kit.wallBroken, kit.WallModel(isolated, RaidRoomKit.Broken), id + " yıkık");
                    Assert.IsTrue(kit.HasDamaged(isolated), id);
                }
                foreach (int tile in Enumerable.Range(0, 64)) Assert.AreEqual(0f, Lib.BreachRubbleYaw(kit, tile), id + ": yıkık model dönmez");
                bool eddy = id == "sea";
                Assert.AreEqual(eddy, kit.wall3Model?.mesh != null, id + ": bavul kafesi yalnız EDDY'de");
                if (eddy)
                {
                    CheckModel(kit.wall3Model, "EDDY/duvar3", "sea bavul kafesi");
                    CheckModel(kit.wall3Damaged, "EDDY/duvar3_hasarli", "sea bavul kafesi hasarlı");
                    CheckModel(kit.wall3Broken, "EDDY/duvar3_yikik", "sea bavul kafesi yıkık");
                    walls++;
                }
            }
            Assert.AreEqual(24, walls, "12 kitin 24 duvarı");
            foreach (var (key, model) in Baked().Where(b => boxes.ContainsKey(b.key)))
            {
                var e = boxes[key];
                var b = model.mesh.bounds;
                var min = new Vector3((float)e["min"][0], (float)e["min"][1], -(float)e["max"][2]);
                var max = new Vector3((float)e["max"][0], (float)e["max"][1], -(float)e["min"][2]);
                Assert.Less(Vector3.Distance(min, b.min) + Vector3.Distance(max, b.max), 0.003f, key + ": kutu " + b.min + "–" + b.max + " ↔ " + min + "–" + max);
                Assert.AreEqual((int)e["altAg"], model.mesh.subMeshCount, key + ": alt ağ");
            }
            var def = Lib.defaultKit;
            Assert.AreSame(def.wallModel, def.WallModel(false, RaidRoomKit.Damaged), "varsayılan kit: hasarlıda sağlam blok");
            Assert.IsNull(def.WallModel(false, RaidRoomKit.Broken), "varsayılan kit: yıkık modeli yok (kırık dolap enkazı)");
            Assert.IsFalse(def.HasDamaged(false));
            Assert.IsNull(def.SpawnBroken(false, 0, 0, null, Vector3.zero));
        }

        /// <summary>
        /// Darbe → model (PROMPT §2): 0 sağlam, 1 hasarlı (köprüsüz; komşusu ona köprü kurmaz, kendi modeli değişmez), yıkık model kendi
        /// türünden, dönmeden. Her kitte düz duvar ve ayrık blok karoda (Wall.prefab'ın RaidTileSkin'i) ve yıkık kitin SpawnBroken'ıyla.
        /// </summary>
        [Test]
        public void HitCount_PicksTheModel_AndTheBridgeGoes()
        {
            var go = Object.Instantiate(Lib.wall);
            var parent = new GameObject("Test parent").transform;
            try
            {
                var skin = go.GetComponent<RaidTileSkin>();
                Assert.IsNotNull(skin);
                foreach (var (id, _, _, _) in Walls)
                {
                    var kit = Kit(id);
                    foreach (bool isolated in new[] { false, true })
                    {
                        foreach (int state in new[] { RaidRoomKit.Intact, RaidRoomKit.Damaged })
                        {
                            skin.Apply(new RaidTileMask.Dress(0, isolated, RaidTileMask.AxisNone, RaidTileMask.PairNone, state), kit, (3, 4));
                            var want = kit.WallModel(isolated, state);
                            Assert.AreSame(want, skin.AppliedModel, id + " ayrık " + isolated + " hâl " + state);
                            Assert.AreSame(want.mesh, skin.Body.GetComponent<MeshFilter>().sharedMesh, id);
                            Assert.AreEqual(state, skin.AppliedState, id);
                            CollectionAssert.AreEqual(kit.DressedMaterials(want, 3, 4), skin.Body.GetComponent<MeshRenderer>().sharedMaterials, id + ": karenin çizilen renkleri");
                        }
                        var broken = kit.SpawnBroken(isolated, 3, 4, parent, new Vector3(1, 0, 2), skin.Body);
                        Assert.IsNotNull(broken, id);
                        Assert.AreSame(kit.WallModel(isolated, RaidRoomKit.Broken).mesh, broken.GetComponent<MeshFilter>().sharedMesh, id + ": kendi türünün yıkığı");
                        CollectionAssert.AreEqual(kit.DressedMaterials(kit.WallModel(isolated, RaidRoomKit.Broken), 3, 4), broken.GetComponent<MeshRenderer>().sharedMaterials,
                            id + ": yıkığın çizilen renkleri");
                        Assert.AreEqual(Quaternion.identity, broken.transform.rotation, id + ": dönmez");
                        Assert.AreEqual(new Vector3(1, 0, 2), broken.transform.position, id + ": karenin merkezinde, y = 0");
                        Assert.AreEqual(skin.Body.gameObject.layer, broken.layer, id);
                        CollectionAssert.IsEmpty(broken.GetComponentsInChildren<Collider>(), id + ": çarpıştırıcı yok");
                        Object.DestroyImmediate(broken);
                    }
                }

                // Köprü: üç duvarlık sıra (2..4, 3); ortadaki vurulunca köprüler kalkar, komşuların modeli değişmez
                var weu = Kit("weu");
                Assert.IsTrue(weu.bridges, "VERITY köprülü");
                var walls = new HashSet<(int, int)> { (2, 3), (3, 3), (4, 3) };
                var hits = new Dictionary<(int, int), int>();
                string Kind(int x, int y) => walls.Contains((x, y)) ? "wall" : "floor";
                int Hits(int x, int y) => hits.TryGetValue((x, y), out var h) ? h : 0;
                RaidTileMask.Dress At(int x, int y) => RaidTileMask.For(Kind, null, x, y, RaidTileMask.AxisNS, Hits);
                Assert.AreEqual(RaidTileMask.E | RaidTileMask.W, At(3, 3).Mask);
                skin.Apply(At(2, 3), weu, (2, 3));
                Assert.IsTrue(skin.Bridge(RaidTileMask.E).gameObject.activeSelf, "sağlam iki duvar arasında köprü");
                var westModel = skin.AppliedModel;
                hits[(3, 3)] = 1;
                var mid = At(3, 3);
                Assert.AreEqual(RaidRoomKit.Damaged, mid.State);
                Assert.AreEqual(0, mid.Mask, "hasarlı duvar köprü almaz");
                Assert.AreEqual(0, At(2, 3).Mask & RaidTileMask.E, "komşusu hasarlıya köprü kurmaz");
                Assert.AreEqual(0, At(4, 3).Mask & RaidTileMask.W);
                skin.Apply(At(2, 3), weu, (2, 3));
                Assert.IsFalse(skin.Bridge(RaidTileMask.E).gameObject.activeSelf, "köprü kalktı");
                Assert.AreSame(westModel, skin.AppliedModel, "komşunun modeli değişmez");
                Assert.AreEqual(RaidRoomKit.Intact, skin.AppliedState);
                skin.Apply(mid, weu, (3, 3));
                Assert.AreSame(weu.wallDamaged, skin.AppliedModel);
                Assert.IsFalse(skin.Bridge(RaidTileMask.E).gameObject.activeSelf || skin.Bridge(RaidTileMask.N).gameObject.activeSelf, "hasarlıda köprü yok");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        /// <summary>
        /// Tür kurulumda donar (PROMPT §2): komşusu yıkılıp tek kalan blok ayrık bloğa dönmez (Core'un moloz izi duvar sayılır); HEADWATER'ın iki
        /// karelik istifinde vurulan kare hasarlı düz duvar, öteki sağlam düz duvar olur (çift kalkar, başka çifte dönmez).
        /// </summary>
        [Test]
        public void SetupType_Freezes_AndThePairSplits()
        {
            var walls = new HashSet<(int, int)> { (2, 3), (3, 3) };
            var rubble = new HashSet<(int, int)>();
            string Kind(int x, int y) => walls.Contains((x, y)) ? "wall" : "floor";
            Assert.IsFalse(RaidTileMask.SetupType(Kind, null, null, 3, 3).Isolated);
            walls.Remove((2, 3)); rubble.Add((2, 3));
            Assert.IsTrue(RaidTileMask.SetupType(Kind, null, null, 3, 3).Isolated, "molozsuz bakışta tek kalır");
            Assert.IsFalse(RaidTileMask.SetupType(Kind, null, (x, y) => rubble.Contains((x, y)), 3, 3).Isolated, "moloz duvar sayılır: ayrık bloğa dönmez");
            Assert.IsFalse(RaidTileMask.For(Kind, null, 3, 3, RaidTileMask.AxisNS, null, (x, y) => rubble.Contains((x, y))).Isolated);
            Assert.IsFalse(RaidTileMask.For(Kind, null, 3, 3, RaidTileMask.AxisNS, null, null, (x, y) => (false, RaidTileMask.PairNone)).Isolated, "saklanan tür önce gelir");

            // HEADWATER istif_2kare
            walls.Add((2, 3)); rubble.Clear();
            var sa = Kit("sa");
            Assert.IsNotNull(sa.pairModel?.mesh, "HEADWATER'ın iki karelik istifi");
            var hits = new Dictionary<(int, int), int>();
            int Hits(int x, int y) => hits.TryGetValue((x, y), out var h) ? h : 0;
            RaidTileMask.Dress At(int x, int y) => RaidTileMask.For(Kind, null, x, y, RaidTileMask.AxisNS, Hits);
            Assert.AreEqual(RaidTileMask.PairWest, At(2, 3).Pair);
            Assert.AreEqual(RaidTileMask.PairEast, At(3, 3).Pair);
            // İki karo: sağlam çiftte doğu karenin gövdesi gizli; bir kare vurulunca iki gövde de görünür
            var goW = Object.Instantiate(Lib.wall);
            var goE = Object.Instantiate(Lib.wall);
            try
            {
                var west = goW.GetComponent<RaidTileSkin>();
                var east = goE.GetComponent<RaidTileSkin>();
                foreach (var hit in new[] { (2, 3), (3, 3) })
                {
                    hits.Clear();
                    west.Apply(At(2, 3), sa, (2, 3));
                    east.Apply(At(3, 3), sa, (3, 3));
                    Assert.AreSame(sa.pairModel, west.AppliedModel, "sağlam çift: istif");
                    Assert.IsFalse(east.Body.gameObject.activeSelf, "sağlam çiftin doğu karesi gövdesiz");
                    hits[hit] = 1;
                    Assert.AreEqual(RaidTileMask.PairNone, At(2, 3).Pair, hit + ": çift kalkar");
                    Assert.AreEqual(RaidTileMask.PairNone, At(3, 3).Pair, hit + ": çift kalkar");
                    west.Apply(At(2, 3), sa, (2, 3));
                    east.Apply(At(3, 3), sa, (3, 3));
                    var (struck, other) = hit == (2, 3) ? (west, east) : (east, west);
                    Assert.AreSame(sa.wallDamaged, struck.AppliedModel, hit + ": vurulan kare duvar_hasarli");
                    Assert.AreSame(sa.wallModel, other.AppliedModel, hit + ": öteki kare duvar");
                    Assert.IsTrue(west.Body.gameObject.activeSelf && east.Body.gameObject.activeSelf, hit + ": iki karenin gövdesi de görünür");
                }
            }
            finally { Object.DestroyImmediate(goW); Object.DestroyImmediate(goE); }
        }

        /// <summary>
        /// TESSEL ve EDDY'nin renkleri vurulunca değişmez (PROMPT §2): yeni modellerin <c>kN_uc/_yan/_cati</c> ve <c>bavulN</c> malzemeleri renk
        /// yuvası (kN × 4 + parça), her karede sağlam duvarın o karedeki malzemesini alır; öteki alt ağlar modelin kendi malzemesi. Yuva adları
        /// hattın tablosundan (baskin_glb_malzeme.json subMeshNames).
        /// </summary>
        [Test]
        public void TesselAndEddy_ColoursHoldInAllThreeStates()
        {
            var table = JObject.Parse(File.ReadAllText("Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/baskin_glb_malzeme.json"))["glbs"];
            int Slot(string name)
            {
                var m = System.Text.RegularExpressions.Regex.Match(name ?? "", @"^k([0-5])_(uc|cati|yan)$");
                if (m.Success) return int.Parse(m.Groups[1].Value) * 4 + Array.IndexOf(new[] { "uc", "cati", "yan" }, m.Groups[2].Value);
                m = System.Text.RegularExpressions.Regex.Match(name ?? "", @"^bavul([0-5])$");
                return m.Success ? int.Parse(m.Groups[1].Value) * 4 : -1;
            }
            foreach (var (id, fac) in new[] { ("jk", "TESSEL"), ("sea", "EDDY") })
            {
                var kit = Kit(id);
                var palette = kit.tilePalette;
                Assert.IsFalse(palette.Empty, id);
                foreach (var (suffix, model) in new[] { ("_hasarli", kit.wallDamaged), ("_yikik", kit.wallBroken) })
                {
                    string at = fac + "/duvar" + suffix;
                    var names = table[fac + "/duvar" + suffix]["subMeshNames"].Select(n => (string)n).ToArray();
                    CollectionAssert.AreEqual(names.Select(Slot).ToArray(), model.paletteSlots, at + ": yuvalar tablonun adlarından");
                    Assert.Greater(model.paletteSlots.Count(s => s >= 0), 0, at);
                    int changed = 0;
                    for (int y = 0; y < Baskin.N; y++)
                        for (int x = 0; x < Baskin.N; x++)
                        {
                            var intact = kit.DressedMaterials(kit.wallModel, x, y);
                            var dressed = kit.DressedMaterials(model, x, y);
                            for (int s = 0; s < model.paletteSlots.Length; s++)
                            {
                                int slot = model.paletteSlots[s];
                                if (slot < 0) { Assert.AreSame(model.materials[s], dressed[s], at + " alt ağ " + s); continue; }
                                var want = intact[palette.items[slot / 4].subMeshes[slot % 4]];
                                Assert.AreSame(want, dressed[s], $"{at} ({x},{y}) alt ağ {s} ({names[s]})");
                                if (want != kit.wallModel.materials[palette.items[slot / 4].subMeshes[slot % 4]]) changed++;
                            }
                        }
                    Assert.Greater(changed, 0, at + ": kare başına renk gerçekten değişir");
                }
                CollectionAssert.IsEmpty(kit.isolatedDamaged.paletteSlots, id + ": ayrık blok kitin tek renginde");
            }
            foreach (var (id, _, _, _) in Walls.Where(w => w.id != "jk" && w.id != "sea"))
                CollectionAssert.IsEmpty(Kit(id).wallDamaged.paletteSlots.Concat(Kit(id).wallBroken.paletteSlots), id + ": renk yuvası yok");
        }

        /// <summary>
        /// Pus düzeltmesi (Ek5-C7 Düzeltmeler 1; RaidKitDoorChannelTests.Haze_WirePlanes_TwoFaced_SingleSided): hasarlı ve yıkık modelde iki
        /// yandan çizilen saydam düzlemin alt ağı ters normalli ikinci yüzle iki kat, malzemesi tek yüzlü <c>e5_*_tek_yuz</c> kopyası (rengi,
        /// dokusu ve envK'si kaynağınki).
        /// </summary>
        [Test]
        public void Haze_DamagedModels_TwoFaced_SingleSided()
        {
            int planes = 0;
            foreach (var (key, model) in Baked())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VarDir + key + ".prefab");
                Assert.IsNotNull(prefab, key);
                var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.enabled && r.gameObject.activeSelf && r.GetComponent<MeshFilter>()?.sharedMesh != null).ToList();
                int s = 0;
                foreach (var r in renderers)
                {
                    var src = r.GetComponent<MeshFilter>().sharedMesh;
                    for (int i = 0; i < src.subMeshCount; i++, s++)
                    {
                        var mat = r.sharedMaterials[Mathf.Min(i, r.sharedMaterials.Length - 1)];
                        bool haze = mat.GetFloat("_Surface") == 1f && mat.GetFloat("_Cull") == (float)UnityEngine.Rendering.CullMode.Off;
                        uint count = model.mesh.GetIndexCount(s);
                        if (!haze)
                        {
                            Assert.AreSame(mat, model.materials[s], key + " alt ağ " + s);
                            Assert.AreEqual(src.GetIndexCount(i), count, key + " alt ağ " + s);
                            continue;
                        }
                        planes++;
                        var copy = model.materials[s];
                        Assert.AreEqual(Copies + "e5_" + mat.name.Substring(4) + "_tek_yuz.mat", AssetDatabase.GetAssetPath(copy), key + ": tek yüzlü kopya");
                        Assert.AreEqual((float)UnityEngine.Rendering.CullMode.Back, copy.GetFloat("_Cull"), key);
                        Assert.AreEqual(mat.GetColor("_BaseColor"), copy.GetColor("_BaseColor"), key);
                        Assert.AreEqual(mat.GetTexture("_BaseMap"), copy.GetTexture("_BaseMap"), key);
                        Assert.AreEqual(Rev6EnvK.Read(mat), Rev6EnvK.Read(copy), 1e-5f, key + ": envK");
                        Assert.AreEqual(2 * src.GetIndexCount(i), count, key + ": üçgenler iki kat");
                        var tris = model.mesh.GetTriangles(s); var n = model.mesh.normals;
                        int half = tris.Length / 2;
                        for (int t = 0; t < half; t += 3)
                            Assert.AreEqual(-n[tris[t]], n[tris[half + t]], key + ": ikinci yüzün normali ters");
                    }
                }
                Assert.AreEqual(model.mesh.subMeshCount, s, key + ": alt ağ sırası varyantınki");
            }
            Assert.GreaterOrEqual(planes, 10, "pus düzeltilen düzlemler (WAYPOINT, PARAGON, EDDY kafesi)");
        }

        /// <summary>
        /// Tahta (PROMPT §2, §6): duvarın modeli her yayımda Core'un darbesiyle aynı. Vuruş hasarlıyı koyar, komşu duvarın modeli değişmez ve
        /// aradaki köprü kalkar; yıkılan duvarın yerinde kendi türünün yıkığı (dönmeden); Geri al önceki hâli, yükleme (yeniden kurulum)
        /// kaydın hâlini canlandırmasız kurar.
        /// </summary>
        [Test]
        public void Board_WallModelFollowsCore_AcrossUndoAndLoad()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                // Yan yana üç duvarı olan ilk oda (tohum 79'dan başlayarak; odanın planı üretici sürümüyle değişir)
                for (uint seed = 79; seed < 119; seed++)
                {
                    var sim = FacilityDeskKit.New(seed);
                    FacilityDeskKit.StartFirst(sim);
                    live.OpenFacilityForValidation(sim);
                    if (Enumerable.Range(0, 64).Any(k => k % 8 is > 0 and < 7 && new[] { k - 1, k, k + 1 }.All(n => Baskin.CellAt(live.State, n % 8, n / 8) is { T: "wall", Shelf: false }))) break;
                }
                FacilityMovesTestKit.Republish(live);
                var B = live.State;
                var kit = board.Kit;
                Assert.IsTrue(kit.HasDamaged(false), "bölge kiti (" + kit.id + ") hasarlı modelli");
                bool Wall(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(B, x, y).T == "wall" && !Baskin.CellAt(B, x, y).Shelf;
                // Batı komşusu da duvar olan sabit duvar (köprü batı karenin doğu köprüsü)
                var spot = Enumerable.Range(0, 64).Select(k => (x: k % Baskin.N, y: k / Baskin.N)).FirstOrDefault(p => Wall(p.x, p.y) && Wall(p.x - 1, p.y) && Wall(p.x + 1, p.y));
                Assert.IsTrue(Wall(spot.x, spot.y), "üç duvarlık sıra");
                var (x0, y0) = spot;
                bool Iso(int x, int y) => board.TileSkin(x, y).AppliedIsolated;
                Assert.AreEqual(0, board.WallStateAt(x0, y0));
                Assert.AreSame(kit.WallModel(Iso(x0, y0), RaidRoomKit.Intact), board.WallModelAt(x0, y0));
                var westModel = board.WallModelAt(x0 - 1, y0);
                bool BridgeWest() => board.TileSkin(x0 - 1, y0).Bridge(RaidTileMask.E).gameObject.activeSelf;
                if (kit.bridges) Assert.IsTrue(BridgeWest(), "sağlam iki duvar arasında köprü");
                var before = B.Clone();

                // 1. vuruş
                Baskin.CellAt(B, x0, y0).WallHits = 1;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(1, board.WallStateAt(x0, y0), "hasarlı");
                Assert.AreSame(kit.WallModel(Iso(x0, y0), RaidRoomKit.Damaged), board.WallModelAt(x0, y0));
                Assert.IsFalse(board.CrackAt(x0, y0), "modeli olan kitte çatlak çizgisi yok");
                Assert.AreSame(westModel, board.WallModelAt(x0 - 1, y0), "komşunun modeli değişmez");
                Assert.AreEqual(0, board.WallStateAt(x0 - 1, y0));
                Assert.IsFalse(BridgeWest(), "köprü kalktı");

                // 2. vuruş: Core'un yıkımı (zemin, moloz izi)
                bool iso = Iso(x0, y0);
                var cell = Baskin.CellAt(B, x0, y0);
                cell.T = "floor"; cell.WallHits = 0;
                B.Rubble.Add(new Baskin.Pt { X = x0, Y = y0 });
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(2, board.WallStateAt(x0, y0), "yıkık");
                var breach = board.BreachAt(x0, y0);
                Assert.IsNotNull(breach, "yıkık model");
                Assert.AreSame(kit.WallModel(iso, RaidRoomKit.Broken).mesh, breach.GetComponent<MeshFilter>().sharedMesh, "kendi türünün yıkığı");
                Assert.AreEqual(Quaternion.identity, breach.transform.rotation, "dönmez");
                Assert.AreEqual(0f, breach.transform.position.y, 1e-4f, "zeminde");
                Assert.AreSame(westModel, board.WallModelAt(x0 - 1, y0), "komşunun modeli yine aynı");

                // Geri al
                B.Cells = before.Clone().Cells;
                B.Rubble = new List<Baskin.Pt>(before.Rubble);
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(0, board.WallStateAt(x0, y0), "Geri al: sağlam");
                Assert.IsNull(board.BreachAt(x0, y0));
                Assert.AreSame(kit.WallModel(Iso(x0, y0), RaidRoomKit.Intact), board.WallModelAt(x0, y0));
                if (kit.bridges) Assert.IsTrue(BridgeWest(), "Geri al: köprü geri geldi");

                // Yükleme: kayıttaki hâl kurulumda, canlandırmasız
                Baskin.CellAt(B, x0, y0).WallHits = 1;
                var c2 = Baskin.CellAt(B, x0 + 1, y0);
                c2.T = "floor"; c2.WallHits = 0;
                B.Rubble.Add(new Baskin.Pt { X = x0 + 1, Y = y0 });
                board.Build(B);
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(1, board.WallStateAt(x0, y0), "yükleme: hasarlı");
                Assert.AreSame(kit.WallModel(Iso(x0, y0), RaidRoomKit.Damaged), board.WallModelAt(x0, y0));
                Assert.AreEqual(2, board.WallStateAt(x0 + 1, y0), "yükleme: yıkık");
                Assert.IsNotNull(board.BreachAt(x0 + 1, y0));
                Assert.IsFalse(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.name.StartsWith("Wall dust")),
                    "yüklemede toz yok");

                // Raf karesi rayından tanınır: Core yıkılan rafın bayrağını düşürür, ray kalır (yıkılan raf kitin molozunu alır)
                var probe = B.Clone();
                probe.Ev = new Baskin.EvState { Id = "raf" };
                probe.Ev.Area.Add(new Baskin.Pt { X = x0, Y = y0 });
                Baskin.CellAt(probe, x0, y0).Shelf = false;
                Assert.IsTrue(RaidTileMask.ShelfCell(probe, x0, y0), "rayın karesi raf");
                Assert.IsFalse(RaidTileMask.ShelfCell(probe, x0 - 1, y0), "rayın dışı raf değil");

                // Hasarlı modeli olmayan varsayılan kit: ilk darbe modelin üstüne çatlak çizgisi çizer (geliştiricinin kararı)
                board.SetDress("", 0);
                board.Build(B);
                FacilityMovesTestKit.Republish(live);
                Assert.IsFalse(board.Kit.HasDamaged(false), "varsayılan kitin hasarlı modeli yok");
                Assert.AreEqual(1, board.WallStateAt(x0, y0), "varsayılan kit: hasarlı");
                Assert.IsTrue(board.CrackAt(x0, y0), "varsayılan kitte çatlak çizgisi");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
