using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E5 B4k (Ek4-V158): Baskin-ortamlari'nın tasarım kamerası sayfası (<see cref="Rev6Ek4KitDesignPage"/>) senvros.js'in 3 × 3
    /// düzeninde: kutu dikdörtgenleri, kutu kamerası, ışıklar ve kutuların parçaları (kitin karo yolu, palet ve kapı). Çizim yok (hızlı).
    /// </summary>
    public class Rev6Ek4KitDesignPageTests
    {
        /// <summary>senvros.js'in değerleri; Ek5-H3c'den beri sayfa onları <c>kitPages.ek4Frozen</c>'dan okur (<see cref="Rev6Ek4KitDesignPage.Read"/>).</summary>
        [Test]
        public void Layout_CameraAndLightsFollowSenvros()
        {
            var s = Rev6Ek4KitDesignPage.Read(RaidTheme.Active);
            Assert.AreEqual("Baskin-ortamlari", Rev6Ek4KitDesignPage.Card);
            Assert.AreEqual((1920, 1080, 2, 31), (s.Width, s.Height, s.Supersample, s.Layer));
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    Assert.AreEqual(new RectInt(400 + 500 * c, 150 + 288 * r, 486, 262), s.BoxRect(r, c), $"kutu r{r} c{c} (senvros.js:40)");
            CollectionAssert.AreEqual(new[] { "weu", "sa", "na" }, Rev6Ek4KitDesignPage.Kits, "satırlar VERITY, HEADWATER, WAYPOINT");
            Assert.AreEqual("17191B", ColorUtility.ToHtmlStringRGB(s.Background));
            Assert.AreEqual("1B1E20", ColorUtility.ToHtmlStringRGB(s.BoxBackground));
            Assert.AreEqual(("0F1112", 44, 0.86f, "3D4549", 1.5f), (ColorUtility.ToHtmlStringRGB(s.Shade), s.ShadeHeight, s.ShadeAlpha, ColorUtility.ToHtmlStringRGB(s.Stroke), s.StrokeWidth), "senvros.js:41–43");
            Assert.AreEqual(("6B7378", 40, 5, 4), (ColorUtility.ToHtmlStringRGB(s.RowBar), s.RowBarX, s.RowBarWidth, s.RowBarInset), "senvros.js:47");

            // Kamera: three az 32°, el 35,3°, uzaklık 12 → Unity Euler (35,3; 328; 0); dolgu ışığı kameranın yönünden
            Assert.AreEqual(new Vector3(35.3f, 328f, 0f), s.CameraEuler);
            var forward = Quaternion.Euler(s.CameraEuler) * Vector3.forward;
            var three = s.ThreeDir;
            Assert.Less(Vector3.Distance(-new Vector3(three.x, three.y, -three.z), forward), 1e-3f, "kamera three'nin dir'ine bakar (Unity = (x, y, −z))");
            Assert.Less(Vector3.Distance(s.FillDirection, forward), 1e-3f, "dolgu kameranın yönünden");
            Assert.Less(Vector3.Distance(new Vector3(0.3401f, -0.9276f, -0.1546f), s.KeyDirection), 1e-3f, "anahtar (−2,2; 6; −1) → (0; 0; 0)");
            Assert.AreEqual((12f, 0.1f, 40f), (s.CameraDistance, s.Near, s.Far));
            CollectionAssert.AreEqual(new[] { 0.925f, 0.925f, 1.175f }, Enumerable.Range(0, 3).Select(s.OrthoSize), "yükseklik 1,85, kapı 2,35");
            CollectionAssert.AreEqual(new[] { 0.5f, 0.5f, 0.82f }, Enumerable.Range(0, 3).Select(s.TargetHeight), "hedef y");
            Assert.AreEqual(20.05f, s.GroupYaw, 0.01f, "three m.rotation.y −0,35 → +20,05°");
            Assert.AreEqual(0.1751f, s.HemiIntensity, 1e-4f);
            Assert.AreEqual(0.7639f, s.KeyIntensity, 1e-4f);
            Assert.AreEqual(0.2228f, s.FillIntensity, 1e-4f);
            Assert.AreEqual(("FFF3E2", "DFE7EE", "E8EEF3", "2B2724"), (ColorUtility.ToHtmlStringRGB(s.KeyColor), ColorUtility.ToHtmlStringRGB(s.FillColor),
                ColorUtility.ToHtmlStringRGB(s.HemiSky), ColorUtility.ToHtmlStringRGB(s.HemiGround)), "senvros.js:35–36");
            Assert.AreEqual((0.45f, 0.35f, 0.35f), (s.FloorEnvK, s.ObjectEnvK, s.V4EnvK), "envK: zemin, modeller; V4");
            Assert.AreEqual(0.5f / Mathf.PI, s.V4Hemi, 1e-6f, "V4'ün yarımküresi");
            Assert.AreEqual(("B4B9B6", 8f, 0.3f, 0.56f), (ColorUtility.ToHtmlStringRGB(s.FloorColor), s.FloorSize, s.FloorMetallic, s.FloorSmoothness), "zemin (senvros.js:28)");
            Assert.AreEqual(("5D6468", 2, 5f, 0.012f), (ColorUtility.ToHtmlStringRGB(s.GridColor), s.GridHalfCount, s.GridLength, s.GridWidth), "ızgara (senvros.js:29)");
            Assert.AreEqual((32f, 62f, 1.5f, "E9EDEB"), (s.Title.Size, s.Title.Y, s.Title.Spacing, ColorUtility.ToHtmlStringRGB(s.Title.Ink)), "başlık (senvros.js:44)");
            Assert.AreEqual((15f, 12f, -12f, "D5DBDD"), (s.Caption.Size, s.Caption.X, s.Caption.Y, ColorUtility.ToHtmlStringRGB(s.Caption.Ink)), "kutu yazısı (senvros.js:42)");
            Assert.AreEqual((1000f, "raidKit"), (s.VolumePriority, s.Pose));

            // Ortam: yarımküre 0,1751 + envK × RoomEnvironment (V4'ün raid değerlerinden geri çözülür); yukarı > yan > aşağı, doğrusal
            var a = Rev6Ek4KitDesignPage.AmbientLinear(RaidTheme.Active);
            Assert.AreEqual(0.850f, a.sky.r, 0.01f, "yukarı: 0,1751 × gök + 0,45 × RoomEnvironment");
            Assert.AreEqual(0.337f, a.equator.g, 0.01f, "yan: 0,1751 × (gök + zemin) / 2 + 0,35 × RoomEnvironment");
            Assert.AreEqual(0.250f, a.ground.b, 0.01f, "aşağı");
            Assert.AreEqual(0.45f * 0.55f / 0.35f, Rev6Ek4KitDesignPage.ReflectionIntensity(RaidTheme.Active), 1e-3f, "yansıma: zeminin envK'sı × Ek 4'ün raid ölçeği");
        }

        /// <summary>Ek5-B3 (Ek5-S20): sayfanın yansıma şiddeti <c>kitPages.ek4Frozen</c>'dan; baskının <c>light.ambient.reflectionIntensity</c>'si değişse
        /// de sayfa aynı kalır. Ek5-H3c: ortamın renkleri (<c>light.ambient.sky / equator / ground</c>), yansıma küpü, anahtar ışığın gölge
        /// sapmaları ve son işlemin varlıkları (<c>post.profile / renderer / rendererIndex</c>) da <c>kitPages.ek4Frozen</c>'dan, B4k'nın
        /// değerleriyle (Ek5-A0 tabanının <c>light.*</c> / <c>post.*</c>'ı); baskınınkiler değişse de sayfa aynı kalır.</summary>
        [Test]
        public void KitDesignPage_Ek4Frozen_IgnoresLightTokens()
        {
            var root = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath));
            var frozen = root["kitPages"]["ek4Frozen"];
            // Dondurulan değerler B4k'nınkiler (Ek 4'te sayfanın okuduğu light.* / post.*; baskının bugünkü değerleri de aynı)
            CollectionAssert.AreEqual(new[] { 0.68f, 0.69f, 0.7f }, frozen["light"]["ambient"]["sky"].Select(v => (float)v), "gök");
            CollectionAssert.AreEqual(new[] { 0.33f, 0.33f, 0.33f }, frozen["light"]["ambient"]["equator"].Select(v => (float)v), "ekvator");
            CollectionAssert.AreEqual(new[] { 0.25f, 0.25f, 0.25f }, frozen["light"]["ambient"]["ground"].Select(v => (float)v), "zemin");
            Assert.AreEqual((0.05f, 0.4f), ((float)frozen["light"]["key"]["shadowBias"], (float)frozen["light"]["key"]["shadowNormalBias"]), "gölge sapmaları");
            Assert.AreEqual(4, (int)frozen["post"]["rendererIndex"]);

            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            var changed = ScriptableObject.CreateInstance<RaidTheme>();
            try
            {
                SadeThemeSetup.FillRaid(theme, root.ToString());
                var ambient = Rev6Ek4KitDesignPage.AmbientLinear(theme);
                var bias = Rev6Ek4KitDesignPage.KeyBias(theme);
                string cube = Rev6Ek4KitDesignPage.ReflectionCubePath(theme);
                var post = Rev6Ek4KitDesignPage.PostAssets(theme);
                Assert.AreEqual(0.850f, ambient.sky.r, 0.01f, "yukarı");
                Assert.AreEqual(0.337f, ambient.equator.g, 0.01f, "yan");
                Assert.AreEqual(0.250f, ambient.ground.b, 0.01f, "aşağı");
                Assert.AreEqual((0.05f, 0.4f), bias);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture>(cube), "yansıma küpü: " + cube);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(post.profile), "profil: " + post.profile);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(post.renderer), "renderer: " + post.renderer);
                Assert.AreEqual(4, post.rendererIndex);

                // Baskının ışığı ve son işlem varlıkları değişir: sayfa aynı kalır
                root["light"]["ambient"]["reflectionIntensity"] = 0.123f;
                root["light"]["ambient"]["sky"] = new JArray(0.1f, 0.2f, 0.3f);
                root["light"]["ambient"]["equator"] = new JArray(0.9f, 0.8f, 0.7f);
                root["light"]["ambient"]["ground"] = new JArray(0.5f, 0.5f, 0.5f);
                root["light"]["ambient"]["reflectionCube"] = "Assets/yok.hdr";
                root["light"]["key"]["shadowBias"] = 1.5f;
                root["light"]["key"]["shadowNormalBias"] = 2.5f;
                root["light"]["key"]["color"] = "#102030";
                root["light"]["key"]["intensity"] = 9.5f;
                root["light"]["fill"]["color"] = "#405060";
                root["camera"]["distance"] = 99f;
                root["post"]["profile"] = "Assets/yok.asset";
                root["post"]["renderer"] = "Assets/yok_renderer.asset";
                root["post"]["rendererIndex"] = 1;
                SadeThemeSetup.FillRaid(changed, root.ToString());
                Assert.AreEqual(0.123f, changed.Number("light.ambient.reflectionIntensity"), 1e-6f);
                Assert.AreEqual(0.9f, changed.Number("light.ambient.equator[0]"), 1e-6f, "baskının ekvatoru değişti");
                Assert.AreEqual(1, Mathf.RoundToInt(changed.Number("post.rendererIndex")), "baskının renderer'ı değişti");
                Assert.AreEqual(0.45f * 0.55f / 0.35f, Rev6Ek4KitDesignPage.ReflectionIntensity(changed), 1e-3f);
                var after = Rev6Ek4KitDesignPage.AmbientLinear(changed);
                Assert.AreEqual(ambient.sky, after.sky, "gök");
                Assert.AreEqual(ambient.equator, after.equator, "ekvator");
                Assert.AreEqual(ambient.ground, after.ground, "zemin");
                Assert.AreEqual(bias, Rev6Ek4KitDesignPage.KeyBias(changed), "gölge sapmaları");
                Assert.AreEqual(cube, Rev6Ek4KitDesignPage.ReflectionCubePath(changed), "yansıma küpü");
                Assert.AreEqual(post, Rev6Ek4KitDesignPage.PostAssets(changed), "son işlemin varlıkları");
                // Ek5-H3c düzeltmesi: anahtar ve dolgu ışığı, kamera da sayfanın kendi bloğundan
                var sb = Rev6Ek4KitDesignPage.Read(theme);
                var sa = Rev6Ek4KitDesignPage.Read(changed);
                Assert.AreEqual((sb.KeyColor, sb.KeyIntensity, sb.KeyDirection), (sa.KeyColor, sa.KeyIntensity, sa.KeyDirection), "anahtar ışık");
                Assert.AreEqual((sb.FillColor, sb.FillIntensity, sb.HemiSky, sb.HemiIntensity), (sa.FillColor, sa.FillIntensity, sa.HemiSky, sa.HemiIntensity), "dolgu ve yarımküre");
                Assert.AreEqual((sb.CameraDistance, sb.CameraEuler), (sa.CameraDistance, sa.CameraEuler), "kamera");
            }
            finally { Object.DestroyImmediate(theme); Object.DestroyImmediate(changed); }
        }

        /// <summary>
        /// Ek5-H3c düzeltmesi (plan §0.1 madde 17): sayfanın değerlerinin kodda yedeği yok. <c>kitPages.ek4Frozen</c>'dan bir anahtar silinince
        /// <see cref="Rev6Ek4KitDesignPage.Read"/> (ve onu kullanan ortam, yansıma, son işlem okuyucuları) anahtarın adıyla hata verir; kaynakta
        /// yedek değerli okuyucu (<c>Number(anahtar, yedek)</c>) kalmadı.
        /// </summary>
        [Test]
        public void KitDesignPage_Ek4Frozen_MissingKeyThrows()
        {
            var source = File.ReadAllText("Assets/Corrigible/Desk/Scripts/Editor/Rev6/Rev6Ek4KitDesignPage.cs");
            StringAssert.DoesNotContain(".Number(", source, "yedek değerli okuyucu yok");
            foreach (var (path, key) in new[]
            {
                ("light.hemi.sky", "light.hemi.sky"), ("light.envK.floor", "light.envK.floor"), ("light.v4.envK", "light.v4.envK"),
                ("light.key.intensityThree", "light.key.intensityThree"), ("light.fill.color", "light.fill.color"),
                ("light.ambient.equator", "light.ambient.equator[0]"), ("reflectionIntensity", "reflectionIntensity"),
                ("camera.azElDeg", "camera.azElDeg[0]"), ("page.box.sizePx", "page.box.sizePx[0]"), ("floor.grid.color", "floor.grid.color"),
                ("post.rendererIndex", "post.rendererIndex"), ("post.rev6SonPose", "post.rev6SonPose"), ("text.caption.ink", "text.caption.ink"),
            })
            {
                var root = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath));
                Assert.IsNotNull(root.SelectToken("kitPages.ek4Frozen." + path), path);
                root.SelectToken("kitPages.ek4Frozen." + path).Parent.Remove();
                var theme = ScriptableObject.CreateInstance<RaidTheme>();
                try
                {
                    SadeThemeSetup.FillRaid(theme, root.ToString());
                    var e = Assert.Throws<System.InvalidOperationException>(() => Rev6Ek4KitDesignPage.Read(theme), path);
                    StringAssert.Contains("kitPages.ek4Frozen." + key, e.Message, path);
                }
                finally { Object.DestroyImmediate(theme); }
            }
            Assert.Throws<System.InvalidOperationException>(() => Rev6Ek4KitDesignPage.AmbientLinear(null), "tema yok");
        }

        /// <summary>Ek5-H3c (E1b devri, <c>semibold_bekleyen.txt</c> §2): sayfanın üç Plex başlık yazısı 600 yüzüyle, kalınlık
        /// <c>kitPages.ek4Frozen.text.weightNormal</c> (mürekkep ÷ tasarım 0,98–1,03).</summary>
        [Test]
        public void KitDesignPage_HeadTexts_PlexSemiBold()
        {
            Assert.AreEqual(DeskFont.PlexMonoSemiBold, Rev6Ek4KitDesignPage.HeadFont);
            var weight = RaidTheme.Active.Number("kitPages.ek4Frozen.text.weightNormal", -1);
            Assert.AreEqual(0.1f, weight, 1e-6f, "token");
            Assert.AreEqual(weight, Rev6Ek4KitDesignPage.HeadWeight(RaidTheme.Active), 1e-6f);
            var source = File.ReadAllText("Assets/Corrigible/Desk/Scripts/Editor/Rev6/Rev6Ek4KitDesignPage.cs");
            StringAssert.DoesNotContain("DeskFont.PlexMonoBold", source, "sayfada Plex 700 kalmadı");
            Assert.IsNotNull(DeskTheme.Active != null ? DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold) : null, "Plex 600 fontu");
        }

        /// <summary>Ek5-B4 (Ek5-S20), Ek5-C7: pozlama, bloom şiddeti ve saçılması, SSAO şiddeti sayfada Ek 4 değerinde; baskının <c>post.*</c>'ı değişse de aynı. Kutuların
        /// ikinci profili yalnız bu üç Volume değerini ezer; SSAO şiddeti yalnız çizim süresince, varlık kirlenmeden değişir ve geri döner.</summary>
        [Test]
        public void KitDesignPage_Ek4Frozen_IgnoresPostTokens()
        {
            var root = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath));
            root["post"]["exposureEV"] = 0.1f;
            root["post"]["bloom"]["intensity"] = 0.9f;
            root["post"]["bloom"]["scatter"] = 0.2f;
            root["post"]["ssao"]["intensity"] = 0.3f;
            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            var made = new List<Object>();
            try
            {
                SadeThemeSetup.FillRaid(theme, root.ToString());
                Assert.AreEqual(0.1f, theme.Number("post.exposureEV"), 1e-6f);
                Assert.AreEqual((0.737f, 0.16f, 0.4f, 0.85f), Rev6Ek4KitDesignPage.FrozenPost(theme));

                var profile = Rev6Ek4KitDesignPage.FrozenProfile(theme, made);
                Assert.AreEqual(2, profile.components.Count, "yalnız pozlama ve bloom");
                Assert.IsTrue(profile.TryGet<ColorAdjustments>(out var color) && color.postExposure.overrideState);
                Assert.AreEqual(0.737f, color.postExposure.value, 1e-6f);
                Assert.IsTrue(profile.TryGet<Bloom>(out var bloom) && bloom.scatter.overrideState);
                Assert.AreEqual(0.4f, bloom.scatter.value, 1e-6f);
                Assert.IsTrue(bloom.intensity.overrideState); Assert.AreEqual(0.16f, bloom.intensity.value, 1e-6f);
                Assert.AreEqual(3, profile.components.SelectMany(c => c.parameters).Count(p => p.overrideState), "öteki değerler baskının profilinden");

                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(theme.Text("post.renderer"));
                var ssao = renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Single();
                float Intensity() => new SerializedObject(ssao).FindProperty("m_Settings.Intensity").floatValue;
                float live = Intensity();
                Assert.AreEqual(RaidTheme.Active.Number("post.ssao.intensity"), live, 1e-6f, "baskının şiddeti");
                bool dirty = EditorUtility.IsDirty(ssao);
                using (new Rev6Ek4KitDesignPage.FrozenSsao(theme)) Assert.AreEqual(0.85f, Intensity(), 1e-6f, "sayfa çizilirken");
                Assert.AreEqual(live, Intensity(), 1e-6f, "çizimden sonra");
                Assert.AreEqual(dirty, EditorUtility.IsDirty(ssao), "varlık kirlenmez");
            }
            finally
            {
                foreach (var o in made) Object.DestroyImmediate(o);
                Object.DestroyImmediate(theme);
            }
        }

        [Test]
        public void Boxes_UseTheKitsTilesPalletsAndDoors()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
            Assert.IsNotNull(lib);
            var root = new GameObject("Kit design page test") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                for (int r = 0; r < 3; r++)
                {
                    var kit = lib.KitById(Rev6Ek4KitDesignPage.Kits[r]);
                    for (int c = 0; c < 3; c++)
                    {
                        var g = Rev6Ek4KitDesignPage.BuildBox(lib, r, c, root.transform);
                        Assert.AreEqual(20.05f, g.transform.localEulerAngles.y, 0.01f, $"r{r} c{c}: grubun yaw'ı");
                        var parts = g.transform.Cast<Transform>().ToList();
                        if (c == 0)
                        {
                            // Engel: kitin duvar karosu ve doğu komşusu, tahtanın giydirmesiyle (RaidTileMask + RaidTileSkin)
                            Assert.AreEqual(2, parts.Count, kit.id + ": iki duvar karosu");
                            CollectionAssert.AreEqual(new[] { -0.5f, 0.5f }, parts.Select(p => p.localPosition.x));
                            var west = parts[0].GetComponent<RaidTileSkin>();
                            var bridge = west.Bridge(RaidTileMask.E);
                            bool bridgeOn = bridge != null && bridge.gameObject.activeInHierarchy;
                            Assert.AreEqual(r == 0, bridgeOn, kit.id + ": köprü yalnız VERITY'de (tasarımın WAYPOINT engelinde köprü yok; HEADWATER çift istif)");
                            int meshes = g.GetComponentsInChildren<MeshRenderer>().Count(m => m.enabled && m.GetComponent<MeshFilter>() is MeshFilter f && f.sharedMesh != null);
                            Assert.AreEqual(r == 0 ? 3 : r == 1 ? 1 : 2, meshes, kit.id + ": blok × 2 + köprü / iki karelik istif / duvar × 2");
                        }
                        else if (c == 1)
                        {
                            var (path, xs) = Rev6Ek4KitDesignPage.Pallets[r];
                            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(path), path);
                            Assert.AreEqual(xs.Length, parts.Count, kit.id + ": palet örnekleri");
                            StringAssert.StartsWith(System.IO.Path.GetFileNameWithoutExtension(path), parts[0].name);
                        }
                        else
                        {
                            var door = kit.gateDoor != null ? kit.gateDoor : kit.exitDoor != null ? kit.exitDoor : kit.entryDoor;
                            Assert.AreEqual(1, parts.Count);
                            StringAssert.StartsWith(door.name, parts[0].name, kit.id + ": kepenk kitin GEÇİT kapısı, yoksa ÇIKIŞ, yoksa GİRİŞ");
                            Assert.AreEqual(Vector3.zero, parts[0].localPosition);
                        }
                    }
                }
                StringAssert.StartsWith("GateDoor_weu", root.transform.Cast<Transform>().ElementAt(2).GetChild(0).name, "VERITY'nin kepengi yeşil lambalı GEÇİT");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
