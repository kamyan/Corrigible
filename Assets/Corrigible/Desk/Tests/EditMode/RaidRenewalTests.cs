using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskının yenilenen görünüşü (SonSalter_BaskinYenileme, 26 Aralık 2026): koyu zemin, duvar çarpanı, zemin halesi, yeni makineler, efekt
    /// varlıkları, zemin işaretleri ve ekran simgeleri. Yalnız görünüş: Core'un kuralı burada sınanmaz.
    /// </summary>
    public class RaidRenewalTests
    {
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";
        const string PaftaDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/";
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);
        static JObject Tokens => JObject.Parse(File.ReadAllText("Assets/Corrigible/Desk/Data/Sade/raid_tokens.json"));

        static float Tok(string key) { Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), "raid tokenı yok: " + key); return v; }
        static string Hex(string key) { Assert.IsTrue(RaidTheme.Active.TryGet(key, out var c), "raid rengi yok: " + key); return ColorUtility.ToHtmlStringRGB(c); }

        static void WithLive(string card, Action<LiveRaidDataSource> body)
        {
            var scene = EditorSceneManager.OpenScene(RaidScene, OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                Rev6Ek4RaidScenes.Apply(live, card);
                body(live);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ---------------------------------------------------------------- 1 · zemin ve ışık

        static readonly (string kit, string region)[] Kits =
        {
            ("weu", "VERITY"), ("na", "WAYPOINT"), ("oc", "HALCYON"), ("cn", "PARAGON"), ("sa", "HEADWATER"), ("ru", "BOREALIS"),
            ("af", "CAIRN"), ("in", "SOLACE"), ("jk", "TESSEL"), ("sea", "EDDY"), ("eeu", "QUORUM"), ("me", "EMBER"),
        };

        [Test]
        public void KitTint_FollowsTheToken_VeritysBlackBlockIsUntouched()
        {
            foreach (var (id, region) in Kits)
            {
                var kit = Lib.kits.Single(k => k != null && k.id == id);
                float want = RaidTheme.Active.TryNumber("board.kitTint.regions." + region, out var own) ? own : Tok("board.kitTint.default");
                Assert.AreEqual(want, kit.isolatedTint, 1e-5f, id + " ayrık blok");
                Assert.AreEqual(id == "weu" ? 1 : want, kit.wallTint, 1e-5f, id + " duvar");
                Assert.AreEqual(id == "weu" ? 1 : want, kit.bridgeTint, 1e-5f, id + " köprü");
                Assert.AreEqual(kit.isolatedTint, kit.TintOf(kit.isolatedModel), id); Assert.AreEqual(kit.wallTint, kit.TintOf(kit.wallModel), id);
                if (kit.wallDamaged != null) Assert.AreEqual(kit.wallTint, kit.TintOf(kit.wallDamaged), id + " hasarlı");
                if (kit.wallBroken != null) Assert.AreEqual(kit.wallTint, kit.TintOf(kit.wallBroken), id + " yıkık");
            }
            Assert.AreEqual(1, Lib.defaultKit.wallTint, "varsayılan kit bölge değildir");
        }

        [Test]
        public void WallTint_MultipliesInLinear_AndClears()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var r = go.GetComponent<MeshRenderer>(); var block = new MaterialPropertyBlock();
                var source = r.sharedMaterial.GetColor(BaseColor);
                RaidWallTint.Apply(r, 0.5f);
                r.GetPropertyBlock(block, 0);
                Assert.AreEqual(source.linear.r * 0.5f, block.GetColor(BaseColor).linear.r, 1e-3f); Assert.AreEqual(source.a, block.GetColor(BaseColor).a, 1e-4f);
                RaidWallTint.Apply(r, 1);
                r.GetPropertyBlock(block, 0);
                Assert.IsTrue(block.isEmpty, "çarpansız karoda blok kalmaz");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void Floor_IsDark_AndTheLedgerSaysSo()
        {
            var root = Tokens;
            Assert.AreEqual(Hex("board.lightBand"), ColorUtility.ToHtmlStringRGB(AssetDatabase.LoadAssetAtPath<Material>(PaftaDir + "e5b_pafta_pafta_bos_m14.mat").GetColor(BaseColor)));
            Assert.AreEqual(Hex("board.cornerCap"), ColorUtility.ToHtmlStringRGB(AssetDatabase.LoadAssetAtPath<Material>(PaftaDir + "e5b_pafta_pafta_bos_m12.mat").GetColor(BaseColor)));
            CollectionAssert.AreEquivalent(((JObject)root["_was_1_7"]).Properties().Select(p => p.Name), root["_changed_1_7"].Select(v => (string)v), "her değişen tokenın eskisi yazılı");
            foreach (var key in root["_changed_1_7"].Concat(root["_new_1_7"]).Select(v => (string)v)) Assert.IsNotNull(root.SelectToken(key), key);
            foreach (var p in ((JObject)root["_was_1_7"]).Properties()) Assert.IsFalse(JToken.DeepEquals(p.Value, root.SelectToken(p.Name)), p.Name + " değişmemiş");
        }

        [Test]
        public void HaloStyle_FollowsTheTokens()
        {
            var style = Lib.halo;
            Assert.IsNotNull(style.material); Assert.AreEqual("hale", style.material.GetTexture("_BaseMap").name);
            Assert.AreEqual(Tok("zeminHalesi.y"), style.y, 1e-6f);
            foreach (var (key, e) in new[] { ("ekip", style.team), ("makine", style.machine), ("makineSirada", style.machineActive), ("kopyaDolabi", style.spawner), ("istasyon", style.station) })
            {
                Assert.AreEqual(Hex("zeminHalesi." + key + ".renk"), ColorUtility.ToHtmlStringRGB(e.color), key);
                Assert.AreEqual(Tok("zeminHalesi." + key + ".boy"), e.size, 1e-5f, key); Assert.AreEqual(Tok("zeminHalesi." + key + ".guc"), e.power, 1e-5f, key);
            }
        }

        /// <summary>Hale: ayakta ve oynamamış ekip, her makine, kopya dolabı ve istasyon; oynayan ve düşen kişide yok.</summary>
        [Test]
        public void Halo_LiesUnderWhoeverStillCounts() => WithLive("R01", live =>
        {
            var B = live.State; var board = live.Board;
            int Objects(string kind) { int n = 0; foreach (var c in B.Cells) if (c.O != null && c.O.K == kind) n++; return n; }
            int fixedOnes = Objects("spawner") + Objects(Baskin.StationKind) + B.Units.Count(u => u.Side == 'e' && Baskin.OnBoard(u));
            var team = B.Units.Where(Baskin.IsSpecialist).ToList();
            board.Sync(B, live.MarksFor(live.Current));
            Assert.AreEqual(fixedOnes + team.Count, board.HaloCount);
            team[0].Moved = team[0].Acted = true;
            board.Sync(B, live.MarksFor(live.Current));
            Assert.AreEqual(fixedOnes + team.Count - 1, board.HaloCount, "oynayan kişide hale yok");
        });

        // ---------------------------------------------------------------- 2 · makineler

        static readonly string[] Machines = { "bakim", "dron", "zdron", "kalkan", "itki", "kirag", "havan", "alev", "kilit", "bomba", "cogalt", "montaj", "muhur", "tampon", "capa" };

        /// <summary>Her makinenin kendi parçası ve resmi var; uçanların süzülmesi ve pervaneleri tokenlardan, vuranların namlu ucu modelden.</summary>
        [Test]
        public void Machines_HaveTheirOwnPieceAndPicture_FlyersFollowTheTokens()
        {
            CollectionAssert.AreEquivalent(Machines, Machines.Where(Lib.HasOwnPiece));
            CollectionAssert.AllItemsAreUnique(Machines.Select(Lib.Unit));
            var thumbs = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>("Assets/Corrigible/Settings/RaidThumbLibrary.asset");
            foreach (var kind in Machines)
            {
                Assert.IsNotNull(thumbs.Find("thumb_" + kind), kind + " resmi");
                var piece = Lib.Unit(kind);
                Assert.AreNotSame(piece.Body, piece.Torso, kind + " gövdesi tabandan ayrı");
                var so = new SerializedObject(piece); bool flies = so.FindProperty("rotors").arraySize > 0;
                Assert.AreEqual(kind is "dron" or "zdron" or "kalkan" or "itki" or "kirag", flies, kind + " pervaneleri");
                if (!flies) continue;
                Assert.AreEqual(Tok("pieceState.machine.hoverSpeed"), so.FindProperty("hoverSpeed").floatValue, 1e-5f, kind);
                Assert.AreEqual(Tok("pieceState.machine.rotorRadPerSec"), so.FindProperty("rotorSpeed").floatValue, 1e-5f, kind);
            }
            foreach (var kind in new[] { "dron", "zdron", "kalkan", "itki", "kirag", "havan", "alev", "kilit", "capa" }) Assert.IsNotNull(Lib.Unit(kind).Muzzle, kind + " namlu ucu");
            Assert.IsNotNull(Lib.Unit("havan").Barrel); Assert.IsNotNull(Lib.Unit("kilit").Jaw); Assert.IsNotNull(Lib.Unit("capa").Anchor);
        }

        // ---------------------------------------------------------------- 3 · efektler

        /// <summary>Kodun adıyla istediği her yaprak ve doku vardır; doku yoksa efekt sessizce boş çizilirdi.</summary>
        [Test]
        public void Effects_EveryNamedSheetAndTextureExists()
        {
            var fx = Lib.fx;
            Assert.IsNotNull(fx, "kütüphane efekt varlıklarını taşır: RaidAssetPreload ile önceden yüklenir");
            Assert.IsNotNull(fx.shader); Assert.IsTrue(fx.solid.enableInstancing, "katı parçalar örneklenerek çizilir");
            var code = string.Concat(Directory.GetFiles("Assets/Corrigible/Game/Raid", "RaidFxKit*.cs").Select(File.ReadAllText));
            var sheets = System.Text.RegularExpressions.Regex.Matches(code, "Sheet\\(\"(\\w+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
            var textures = System.Text.RegularExpressions.Regex.Matches(code, "(?:Texture|Scorch)\\(\"(\\w+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.GreaterOrEqual(sheets.Count, 7); Assert.GreaterOrEqual(textures.Count, 6);
            foreach (var name in sheets) { var s = fx.Find(name); Assert.IsNotNull(s, name + " yaprak tablosunda"); Assert.IsNotNull(fx.Texture(name), name + " dokusu"); Assert.LessOrEqual(s.frames, s.columns * s.rows, name); }
            foreach (var name in textures) Assert.IsNotNull(fx.Texture(name), name + " dokusu");
            foreach (var t in fx.textures) Assert.IsNotNull(t.texture, t.name);
        }

        [Test]
        public void Effects_TimingFollowsTheTokens()
        {
            var s = Lib.shots;
            foreach (var (key, value) in new[] { ("aimSeconds", s.aimTime), ("laserSeconds", s.laserTime), ("crouchSeconds", s.crouchTime), ("warnSeconds", s.warnTime), ("mortarSeconds", s.mortarTime), ("tossSeconds", s.tossBase), ("tossPerTile", s.tossPerTile), ("tossHeight", s.tossHeight), ("shakeScale", s.shakeScale) })
                Assert.AreEqual(Tok("fx." + key), value, 1e-5f, key);
        }

        /// <summary>Tahtanın efekt takımı sahnede bağlıdır ve düzenleme kipinde hiçbir şey çizmez.</summary>
        [Test]
        public void Effects_KitIsWiredInTheScene() => WithLive("R01", live =>
        {
            var kit = live.Board.FxKit;
            Assert.IsNotNull(kit); Assert.AreSame(Lib.fx, kit.Assets); Assert.IsNotNull(kit.View); Assert.AreEqual(0, kit.Live);
        });
    }
}
