using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G2b (PROMPT_rev6_ek5 §6.1 V1, §7.0): on bir kit kapısı tasarımın ölçüsünde (w 1,62 · h 1,3) ve kaçışta ÇIKIŞ (lamba, levha, yazı;
    /// <see cref="RaidDoorState"/>), her tesisin kendi kanalı dizinin boyunca tek parça (<see cref="RaidChannelMesh"/>), tel örgü düzlemleri
    /// iki yüzlü tek yandan çizili, sivil sunucunun çatısı gövdenin 1 mm üstünde. Beklenen renkler raid_tokens › pieceState.door ve
    /// pieceText.doorPlate'ten.
    /// </summary>
    public sealed class RaidKitDoorChannelTests
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor"), BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly string[] DoorKits = { "jk", "sa", "af", "me", "in", "sea", "eeu", "ru", "na", "oc", "cn" };
        const string Json = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/baskin_glb_malzeme.json";

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
        static RaidRoomKit Kit(string id) => AssetDatabase.LoadAssetAtPath<RaidRoomKit>("Assets/Corrigible/Settings/Kits/Kit_" + id + ".asset");
        static Color Tok(string key) { Assert.IsTrue(RaidTheme.Active.TryGet(key, out var c), key); return c; }
        static float Num(string key) { Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), key); return v; }

        static void Near(Color want, Color got, string what)
        {
            for (int i = 0; i < 3; i++) Assert.AreEqual(want[i], got[i], 0.5f / 255, what + " " + "RGB"[i]);
        }

        static void WithDoor(string id, Action<GameObject, RaidDoorState> body)
        {
            var go = Object.Instantiate(Kit(id).entryDoor);
            try { body(go, go.GetComponent<RaidDoorState>()); }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ kapı

        /// <summary>Kaçışta lamba #46FF8C (ışıma doğrusal × 2,6), levha ÇIKIŞ'ın yeşil zemini, yazı ÇIKIŞ; girişte bloklar boş, yazı GİRİŞ.
        /// Lamba ve levha malzemeleri (bütün kit kapılarında ortak) değişmez.</summary>
        [Test]
        public void ExitDoor_LampAndPlate_EveryKit()
        {
            var style = Lib.pieceState;
            Near(Tok("pieceState.door.exitLamp"), style.doorExitLamp, "kütüphanenin lambası");
            Assert.AreEqual(Num("pieceState.door.lampGlow"), style.doorLampGlow, 1e-5f);
            var lampMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/e5b_VERITY_kapi_giris_m5.mat");
            var lampBefore = lampMat.GetColor(BaseColor);
            foreach (var id in DoorKits)
                WithDoor(id, (go, door) =>
                {
                    Assert.IsNotNull(door, id + ": RaidDoorState");
                    Assert.AreEqual(2, door.Lamps.Length, id);
                    Assert.IsTrue(door.Lamps.All(l => l.sharedMaterial.name == "e5b_VERITY_kapi_giris_m5"), id + ": lambalar amber");
                    Assert.AreEqual("e5b_VERITY_kapi_giris_m7", door.Plate.sharedMaterial.name, id + ": levha");
                    Assert.AreEqual("e5b_kapi_cikis_tabela_yazisiz_taban", door.ExitPlate.name, id + ": ÇIKIŞ levhasının dokusu");
                    var png = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                    png.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(door.ExitPlate)));
                    var px = png.GetPixel(png.width / 2, 20);
                    Object.DestroyImmediate(png);
                    Near(Tok("pieceState.door.exitPlate"), px, id + ": levhanın zemini");
                    Assert.IsTrue(door.EntrySign.activeSelf && !door.ExitSign.activeSelf, id + ": girişte GİRİŞ");
                    Assert.AreEqual("GİRİŞ", door.EntrySign.GetComponent<DeskLocText>().Source, id);
                    Assert.AreEqual("ÇIKIŞ", door.ExitSign.GetComponent<DeskLocText>().Source, id);

                    door.Show(true, style);
                    var b = new MaterialPropertyBlock();
                    foreach (var lamp in door.Lamps)
                    {
                        lamp.GetPropertyBlock(b);
                        Near(Tok("pieceState.door.exitLamp"), b.GetColor(BaseColor), id + ": lamba");
                        var want = Tok("pieceState.door.exitLamp").linear * Num("pieceState.door.lampGlow");
                        var got = b.GetVector(Emission);
                        for (int i = 0; i < 3; i++) Assert.AreEqual(want[i], got[i], 1e-4f, id + ": ışıma");
                    }
                    door.Plate.GetPropertyBlock(b);
                    Assert.AreSame(door.ExitPlate, b.GetTexture(BaseMap), id + ": levha ÇIKIŞ");
                    Assert.IsTrue(!door.EntrySign.activeSelf && door.ExitSign.activeSelf && door.Exit, id + ": kaçışta ÇIKIŞ");

                    door.Show(false, style);
                    Assert.IsFalse(door.Lamps.Any(l => l.HasPropertyBlock()) || door.Plate.HasPropertyBlock(), id + ": girişte blok yok");
                    Assert.IsTrue(door.EntrySign.activeSelf && !door.ExitSign.activeSelf && !door.Exit, id + ": geri GİRİŞ");
                });
            Assert.AreEqual(lampBefore, lampMat.GetColor(BaseColor), "ortak lamba malzemesi değişmedi");
        }

        /// <summary>Yazı levhanın önünde, doorPlate'in yazı tipi, boyu, rengi ve malzemesiyle (C5'in yolu; ışımasız levha yazısı e5_yazi_levha).</summary>
        [Test]
        public void ExitDoor_SignText_FromTokens()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_yazi_levha.mat");
            Assert.IsNotNull(mat);
            Assert.AreEqual(Num("pieceText.doorPlate.emission"), mat.GetFloat("_Emission"), 1e-5f);
            Assert.AreEqual(Num("pieceText.doorPlate.envK"), mat.GetFloat("_EnvK"), 1e-5f);
            Assert.AreEqual(Num("pieceText.doorPlate.smoothness"), mat.GetFloat("_Smoothness"), 1e-5f);
            foreach (var id in DoorKits)
                WithDoor(id, (go, door) =>
                {
                    foreach (var (sign, key) in new[] { (door.EntrySign, "entry"), (door.ExitSign, "exit") })
                    {
                        var t = sign.GetComponent<TMP_Text>();
                        Assert.AreSame(mat, t.fontSharedMaterial, id);
                        Assert.AreEqual(RaidTheme.Active.Text("pieceText.doorPlate.font"), t.font.name, id);
                        Assert.AreEqual(Num("pieceText.doorPlate.emU") * 10, t.fontSize, 1e-4f, id);
                        Near(Tok("pieceText.doorPlate." + key), t.color, id + " " + key);
                        var plate = door.Plate.bounds;
                        var at = sign.transform.position;
                        Assert.AreEqual(plate.center.x, at.x, 1e-3f, id + ": ortada");
                        Assert.AreEqual(plate.center.y + Num("pieceText.doorPlate.baselineU"), at.y, 1e-3f, id + ": yazı çizgisi");
                        Assert.That(plate.min.z - at.z, Is.InRange(0.001f, 0.003f), id + ": levhanın önünde");
                    }
                });
        }

        /// <summary>Kapı tasarımın tahtadaki ölçüsünde (b8/astates8.js DOOR w 1,62 · h 1,3; kapıların kurucuları Tools/ek4/kapi_boy.py): lambalar
        /// kasanın iki yanında ±(W/2 + 0,055), W = w (SOLACE'ın döner kapısında 2 · min(0,6; w/2)); tepede h + dy + 0,015 (dy kapının
        /// kurucusundan 0,24 / 0,26 / 0,3) ve yarım kürenin sınır kutusu merkezi (+0,021).</summary>
        [Test]
        public void KitDoors_DesignSize()
        {
            const float w = 1.62f, h = 1.3f;
            var dy = new Dictionary<string, float> { ["jk"] = .3f, ["sa"] = .26f, ["af"] = .26f, ["me"] = .26f, ["in"] = .24f, ["sea"] = .3f, ["eeu"] = .3f, ["ru"] = .3f, ["na"] = .26f, ["oc"] = .26f, ["cn"] = .3f };
            foreach (var id in DoorKits)
                WithDoor(id, (go, door) =>
                {
                    float W = id == "in" ? 2 * Mathf.Min(0.6f, w / 2) : w;
                    foreach (var lamp in door.Lamps)
                    {
                        var c = lamp.bounds.center;
                        Assert.AreEqual(W / 2 + 0.055f, Mathf.Abs(c.x), 0.002f, id + ": lamba kasanın yanında");
                        Assert.AreEqual(h + dy[id] + 0.015f + 0.021f, c.y, 0.002f, id + ": lamba tepede");
                    }
                });
        }

        /// <summary>Tahtada: kaçış başlayınca ÇIKIŞ, geri alınınca GİRİŞ, kayıttan (kaçıştaki durumdan) kurulunca ÇIKIŞ; kapı yeniden kurulmaz.
        /// WAYPOINT'in kapısı doğu kenarında (H5/H4), <see cref="RaidBoard3D.DoorPose"/>'un yerinde (kaymaz).</summary>
        [Test]
        public void Board_ExitDoor_FollowsEscapeUndoAndResume()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.Reach(79, "na");
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                Assert.IsTrue(B.Exits.All(p => p.X == Baskin.N - 1), "WAYPOINT'in kapısı doğuda");
                var door = board.EntryDoor.GetComponent<RaidDoorState>();
                Assert.IsNotNull(door);
                var pose = RaidBoard3D.DoorPose(B.Exits, board.Kit).Value;
                Assert.Less(Vector3.Distance(pose.at, board.EntryDoor.transform.position), 1e-4f, "kapı tasarımın yerinde (kenardan 0,42; kaymaz)");
                Assert.AreEqual(RaidBoard3D.W(Baskin.N - 1, 0).x + 0.5f + 0.42f, board.EntryDoor.transform.position.x, 1e-4f, "doğu kenarının dışında");
                Assert.IsFalse(door.Exit);
                var built = board.EntryDoor;
                B.Escape = true;
                board.Sync(B, new RaidBoard3D.Marks());
                Assert.AreSame(built, board.EntryDoor, "kapı yeniden kurulmadı");
                Assert.IsTrue(door.Exit && door.ExitSign.activeSelf, "kaçışta ÇIKIŞ");
                B.Escape = false;
                board.Sync(B, new RaidBoard3D.Marks());
                Assert.IsFalse(door.Exit || door.ExitSign.activeSelf, "geri alınınca GİRİŞ");
                B.Escape = true;
                board.Build(B);
                board.Sync(B, new RaidBoard3D.Marks());
                Assert.IsTrue(board.EntryDoor.GetComponent<RaidDoorState>().Exit, "kaçıştaki durumdan kurulunca ÇIKIŞ");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ------------------------------------------------------------------ kanal

        /// <summary>Her tesisin kanalı §7.0'ın 'kanal' sütunundan; kanalı olmayanlarda (CAIRN, SOLACE, QUORUM) ve VERITY'de kablo kanalı.
        /// Malzemeler tesisin kanal_3kare GLB'sindeki sırayla.</summary>
        [Test]
        public void Channel_EveryFacilityHasItsOwn()
        {
            var want = new Dictionary<string, (RaidChannelStyle style, string glb)>
            {
                ["weu"] = (RaidChannelStyle.Trench, "ortak"), ["af"] = (RaidChannelStyle.Trench, "ortak"), ["in"] = (RaidChannelStyle.Trench, "ortak"),
                ["eeu"] = (RaidChannelStyle.Trench, "ortak"), ["jk"] = (RaidChannelStyle.CraneRail, "TESSEL"), ["sa"] = (RaidChannelStyle.Sawdust, "HEADWATER"),
                ["me"] = (RaidChannelStyle.Pipes, "EMBER"), ["ru"] = (RaidChannelStyle.HeatedPipe, "BOREALIS"), ["sea"] = (RaidChannelStyle.Hoses, "EDDY"),
                ["na"] = (RaidChannelStyle.GuideRail, "WAYPOINT"), ["oc"] = (RaidChannelStyle.Grate, "HALCYON"), ["cn"] = (RaidChannelStyle.CableChain, "PARAGON"),
            };
            var doc = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Json));
            foreach (var (id, (style, glb)) in want.Select(p => (p.Key, p.Value)))
            {
                var kit = Kit(id);
                Assert.AreEqual(style, kit.channelStyle, id);
                var names = doc["glbs"][glb + "/kanal_3kare"]["materials"].OrderBy(e => (int)e["materialIndex"]).Select(e => (string)e["unity"]).ToArray();
                CollectionAssert.AreEqual(names, kit.channelMaterials.Select(m => m.name).ToArray(), id);
                Assert.AreEqual(RaidChannelMesh.SlotCount(style), names.Length, id);
            }
            Assert.IsEmpty(Kit("default").channelMaterials, "varsayılan kit (eğitim, örnek baskın, Mars) karo karo eski kanal");
        }

        /// <summary>Kâhin: 3 karelik kurulan kanal tesisin kanal_3kare varyantıyla (GLB_kok gibi yaw 180) malzeme başına aynı köşe sayısı ve
        /// ≤ 1 mm aynı sınır kutusu. PARAGON'un yuvarlak halkaları GLB'de dizinsiz (RoundedBoxGeometry), burada dizinli: köşe sayısı 900 / 216.</summary>
        [Test]
        public void Channel_ThreeTiles_MatchTheGlb()
        {
            foreach (var (id, glb) in new[] { ("weu", "ortak"), ("jk", "TESSEL"), ("sa", "HEADWATER"), ("me", "EMBER"), ("ru", "BOREALIS"), ("sea", "EDDY"), ("na", "WAYPOINT"), ("oc", "HALCYON"), ("cn", "PARAGON") })
            {
                var kit = Kit(id);
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/" + glb + "/kanal_3kare.prefab"));
                var want = new Dictionary<string, (int v, Bounds b)>();
                try
                {
                    var r180 = Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0));
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    {
                        var M = r180 * go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                            Add(want, mf.GetComponent<MeshRenderer>().sharedMaterials[s].name, mf.sharedMesh, s, M);
                    }
                }
                finally { Object.DestroyImmediate(go); }
                var have = new Dictionary<string, (int v, Bounds b)>();
                foreach (var part in RaidChannelMesh.Build(kit.channelStyle, 3))
                    for (int s = 0; s < part.Mesh.subMeshCount; s++) Add(have, kit.channelMaterials[part.Slots[s]].name, part.Mesh, s, Matrix4x4.identity);
                CollectionAssert.AreEquivalent(want.Keys, have.Keys, id);
                foreach (var k in want.Keys)
                {
                    int expect = k == "e5b_PARAGON_kanal_3kare_m2" ? want[k].v / 900 * 216 : want[k].v;
                    Assert.AreEqual(expect, have[k].v, id + " " + k + ": köşe");
                    Assert.Less((want[k].b.min - have[k].b.min).magnitude, 0.001f, id + " " + k + ": alt köşe");
                    Assert.Less((want[k].b.max - have[k].b.max).magnitude, 0.001f, id + " " + k + ": üst köşe");
                }
            }
        }

        static void Add(Dictionary<string, (int v, Bounds b)> into, string name, Mesh mesh, int sub, Matrix4x4 m)
        {
            var idx = mesh.GetIndices(sub).Distinct().ToArray();
            var vs = mesh.vertices;
            var b = new Bounds(m.MultiplyPoint3x4(vs[idx[0]]), Vector3.zero);
            foreach (var i in idx) b.Encapsulate(m.MultiplyPoint3x4(vs[i]));
            if (into.TryGetValue(name, out var w)) { w.b.Encapsulate(b); into[name] = (w.v + idx.Length, w.b); }
            else into[name] = (idx.Length, b);
        }

        /// <summary>Kanalın biçimleri: Core'un ürettiği düz (1–6 kare), uç, köşe, T kavşak ve 2 × 2 blok düz dizilere bölünür; her kare bir kez,
        /// köşe ve kavşakta uzun dizi köşeyi alır (Ek5-S141'in varsayılanı). Dört kollu kavşak Core'da yok, yine de bölünür.</summary>
        [Test]
        public void Channel_Runs_StraightEndCornerJunction()
        {
            var shapes = new Dictionary<string, (int x, int y)[]>
            {
                ["tek"] = new[] { (3, 3) },
                ["düz 6"] = Enumerable.Range(1, 6).Select(i => (i, 2)).ToArray(),
                ["dikey 3"] = new[] { (0, 4), (0, 5), (0, 6) },
                ["köşe"] = new[] { (1, 1), (2, 1), (3, 1), (3, 2), (3, 3), (3, 4) },
                ["T"] = new[] { (1, 5), (2, 5), (3, 5), (2, 6), (2, 7) },
                ["artı"] = new[] { (4, 4), (3, 4), (5, 4), (4, 3), (4, 5) },
                ["blok"] = new[] { (6, 6), (7, 6), (6, 7), (7, 7) },
            };
            foreach (var (name, cells) in shapes.Select(p => (p.Key, p.Value)))
            {
                var runs = RaidChannelMesh.Runs(cells);
                var covered = runs.SelectMany(r => Enumerable.Range(0, r.len).Select(i => r.south ? (r.x, r.y + i) : (r.x + i, r.y))).ToList();
                CollectionAssert.AreEquivalent(cells, covered, name + ": her kare bir kez");
                Assert.AreEqual(runs.Max(r => r.len), runs[0].len, name + ": uzun dizi önce");
            }
            Assert.AreEqual(1, RaidChannelMesh.Runs(shapes["köşe"]).Count(r => r.len == 4), "köşede uzun kol (4) köşe karesini alır");
        }

        /// <summary>R01: VERITY'nin kanalı (E3–F3) tek parça (iki karo değil); kanal karolarının kendi görüntüsü kapalı, karo yerinde.</summary>
        [Test]
        public void Board_ChannelIsOnePiecePerRun()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                Rev6Ek4RaidScenes.Apply(live, "R01");
                var board = live.Board;
                var B = live.State;
                var cells = new List<(int x, int y)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).T == "cable") cells.Add((x, y));
                CollectionAssert.AreEquivalent(new[] { (4, 5), (5, 5) }, cells, "R01'in kanalı E3–F3");
                Assert.AreEqual(1, board.ChannelRuns.Count, "tek parça");
                var run = board.ChannelRuns[0];
                Assert.AreEqual(RaidBoard3D.W(4.5f, 5).x, run.transform.position.x, 1e-4f);
                Assert.IsTrue(run.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterials.Any(m => m.name == "e5b_ortak_kanal_3kare_m8")), "sarı-siyah şerit");
                foreach (var (x, y) in cells)
                {
                    var tile = board.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Tile " + x + "," + y);
                    Assert.IsFalse(tile.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled), "karo görüntüsü kapalı " + x + "," + y);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ------------------------------------------------------------------ tel örgü ve çatı

        /// <summary>
        /// Tel örgü (Ek5-C7 Düzeltmeler 1): kitin pişmiş ağında düzlemin normali ters ikinci yüzü var, malzeme tek yandan çizilir. Kit ağları
        /// (<c>Art/Rev6/Ek4/Baskin/Meshes/e5b_*</c>) kalıcı bir araçla değil, tek seferlik betiklerle pişirildi (Ek 4 E5 B4 <c>E5_B4.cs</c>,
        /// Ek5-C2 <c>Ek5_C2.cs</c>; kopyaları raporlarda). Üç kitin (na, cn, af) pus düzeltmesini yalnız <c>E5_B4.cs</c>'in yeniden koşması siler:
        /// ters yüzler ve kitlerdeki <c>e5_*_tek_yuz</c> bağları kaybolur, bu test kırılır. <c>Ek5_C2.cs</c> yalnız <c>Kit_weu</c>'yu (VERITY bloğu ve
        /// köprüsü) pişirir, bu üç kite dokunmaz (Ek5-G2b Düzeltmeler 5). EDDY <c>duvar3</c>'ün kafesi kitte değil, oyunun prefabı <c>Rev3Raid/Wall3_sea</c>'da (G2b Düzeltmeler 1):
        /// StartBaskin ana prefabı ve <c>e5b_</c> malzemelerini yeniden yazar, geçersiz kılmaları yazmaz.
        /// </summary>
        [Test]
        public void Haze_WirePlanes_TwoFaced_SingleSided()
        {
            const string Copies = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/";
            var basePf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/EDDY/duvar3.prefab");
            var wall3 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Raid/Wall3_sea.prefab");
            Assert.IsNotNull(wall3, "Rev3Raid/Wall3_sea");
            var kok = wall3.transform.Find("GLB_kok");
            Assert.IsNotNull(kok, "GLB_kok");
            Assert.AreEqual(180f, kok.localEulerAngles.y, 1e-3f, "GLB_kok yaw 180 (kit modelleri gibi)");
            var inst = kok.Find("duvar3");
            Assert.AreEqual(basePf, PrefabUtility.GetCorrespondingObjectFromSource(inst.gameObject), "EDDY/duvar3 örneği");
            int planes = 0;
            foreach (var src in basePf.GetComponentsInChildren<MeshRenderer>(true))
            {
                var srcMats = src.sharedMaterials;
                // Ana prefab içe aktarıcının tablosunda kalır: iki yandan çizilen saydam düzlem
                if (!srcMats.All(m => m != null && m.GetFloat("_Surface") == 1f && m.GetFloat("_Cull") == (float)UnityEngine.Rendering.CullMode.Off)) continue;
                planes++;
                string rel = AnimationUtility.CalculateTransformPath(src.transform, basePf.transform);
                var dst = inst.Find(rel).GetComponent<MeshRenderer>();
                Assert.AreEqual(srcMats.Length, dst.sharedMaterials.Length, rel);
                for (int i = 0; i < srcMats.Length; i++)
                {
                    var m = dst.sharedMaterials[i];
                    Assert.AreEqual(Copies + "e5_" + srcMats[i].name.Substring(4) + "_tek_yuz.mat", AssetDatabase.GetAssetPath(m), rel + ": baskın kopyası");
                    Assert.AreEqual((float)UnityEngine.Rendering.CullMode.Back, m.GetFloat("_Cull"), rel + ": tek yandan");
                    Assert.AreEqual(Rev6EnvK.Read(srcMats[i]), Rev6EnvK.Read(m), 1e-5f, rel + ": envK kaynağınki");
                    Assert.AreEqual(srcMats[i].GetColor("_BaseColor"), m.GetColor("_BaseColor"), rel + ": rengi kaynağınki");
                    Assert.AreEqual(srcMats[i].GetTexture("_BaseMap"), m.GetTexture("_BaseMap"), rel + ": dokusu kaynağınki");
                }
                var a = src.GetComponent<MeshFilter>().sharedMesh;
                var b = dst.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreNotEqual(a, b, rel + ": ağ geçersiz kılındı");
                var at = a.triangles; var bt = b.triangles; var av = a.vertices; var an = a.normals; var bv = b.vertices; var bn = b.normals;
                Assert.AreEqual(2 * at.Length, bt.Length, rel + ": üçgenler iki kat");
                for (int t = 0; t < at.Length; t++)
                {
                    Assert.AreEqual(av[at[t]], bv[bt[t]], rel + ": ilk yarı kaynağın yüzü");
                    Assert.AreEqual(an[at[t]], bn[bt[t]], rel + ": ilk yarının normali kaynağınki");
                }
                for (int t = 0; t < at.Length; t += 3)
                {
                    Assert.AreEqual(bv[bt[t]], bv[bt[at.Length + t]], rel + ": ikinci yüz aynı yerde");
                    Assert.AreEqual(-bn[bt[t]], bn[bt[at.Length + t]], rel + ": normali ters");
                }
            }
            Assert.AreEqual(5, planes, "duvar3: kafesin dört yanı ve üst ağı");

            foreach (var (id, model, name) in new[] { ("na", Kit("na").isolatedModel, "e5_WAYPOINT_duvar2_m1_tek_yuz"), ("cn", Kit("cn").wallModel, "e5_PARAGON_duvar_m1_tek_yuz"), ("af", Kit("af").isolatedModel, "e5_CAIRN_duvar2_m0_tek_yuz") })
            {
                int slot = Array.FindIndex(model.materials, m => m.name == name);
                Assert.GreaterOrEqual(slot, 0, id + ": " + name);
                Assert.AreEqual((float)UnityEngine.Rendering.CullMode.Back, model.materials[slot].GetFloat("_Cull"), id + ": tek yandan");
                var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/" + name.Replace("e5_", "e5b_").Replace("_tek_yuz", "") + ".mat");
                Assert.AreEqual(Rev6EnvK.Read(src), Rev6EnvK.Read(model.materials[slot]), 1e-5f, id + ": envK kaynağınki");
                Assert.AreEqual(src.GetColor("_BaseColor"), model.materials[slot].GetColor("_BaseColor"), id + ": rengi kaynağınki");
                Assert.IsFalse(model.materials.Contains(src), id + ": eski malzeme kalmadı");
                var tris = model.mesh.GetTriangles(slot);
                var n = model.mesh.normals; var v = model.mesh.vertices;
                int half = tris.Length / 2;
                for (int t = 0; t < half; t += 3)
                {
                    Assert.AreEqual(v[tris[t]], v[tris[half + t]], id + ": ikinci yüz aynı yerde");
                    Assert.AreEqual(-n[tris[t]], n[tris[half + t]], id + ": normali ters");
                }
            }
        }

        /// <summary>Sivil sunucunun çatısı (Ek5-S107 (b)): gövdenin üstünden 1 mm yukarıda (≤ 2 mm), simgenin (0,962) altında; EDDY'nin kioskunda
        /// çatı zaten gövdeden yukarıda, dokunulmadı.</summary>
        [Test]
        public void CivilRoof_AboveTheBody()
        {
            foreach (var id in new[] { "default", "jk", "sa", "af", "me", "in", "eeu", "ru", "weu", "na", "oc", "cn", "sea" })
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev3Raid/Civil_" + id + ".prefab"));
                try
                {
                    var rs = go.GetComponentsInChildren<MeshRenderer>(true);
                    float body = rs.Single(r => r.name == "Node-1").bounds.max.y, roof = rs.Single(r => r.name == "Node-2").bounds.max.y;
                    float symbol = rs.Where(r => r.name == "Node-5" || r.name == "Node-7").Max(r => r.bounds.max.y);
                    if (id == "sea") { Assert.AreEqual(0.94f, roof, 1e-4f, id); continue; }
                    Assert.That(roof - body, Is.InRange(0.0005f, 0.002f), id + ": çatı gövdenin üstünde");
                    Assert.Greater(symbol - roof, 0.0005f, id + ": simge çatının üstünde");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
