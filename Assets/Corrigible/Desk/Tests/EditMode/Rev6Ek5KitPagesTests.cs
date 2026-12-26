using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-H3a: Ek 5'in kit sayfaları (<see cref="Rev6Ek5KitPages"/>). Sayfanın ölçüleri (kamera, ışık, son işlem, varlıklar, kutu
    /// dikdörtgenleri) <c>raid_tokens.json › kitPages.ek5</c>'ten; bu blok baskının <c>camera.*</c>, <c>light.*</c>, <c>post.*</c>'unun ve
    /// tasarımın <c>sahne/AK1.json</c>'unun kopyası; kurulan sayfa (çizimsiz) tokenların kamerası ve ışıklarıyla, nesne başına kitle.
    /// Ek5-H3b: AK2 ve TK sayfaları (kutular, şart etiketi, kurulan parçalar: ayrık duvar, nesneler, kasa, konteyner, elektrikli kanal,
    /// kartın zemin örtüsü) ve ortamın üç rengi.
    /// Ek5-H3c: EK sayfası (EDDY terminali: yürüyen yollar ve bant işaretleri, duvar3, sivil sunucu ve kopya kabini, doğum halkası, sivil
    /// etiketi) ve kart eşlemesinin kurucuya yönlendirmesi.
    /// </summary>
    public class Rev6Ek5KitPagesTests
    {
        const string Package = DocsPaths.Root + "/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5/";

        static float F(JToken t) => (float)t;
        static Vector3 V3(JToken t) => new Vector3(F(t[0]), F(t[1]), F(t[2]));
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static void Near(Color expected, Color actual, string what) =>
            Assert.Less(Mathf.Abs(expected.r - actual.r) + Mathf.Abs(expected.g - actual.g) + Mathf.Abs(expected.b - actual.b) + Mathf.Abs(expected.a - actual.a), 2e-3f, what + ": " + expected + " ≠ " + actual);

        [Test]
        public void KitPages_Ek5_FromTokens()
        {
            var root = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath));
            var ek5 = root["kitPages"]["ek5"];
            Assert.IsNotNull(ek5, "kitPages.ek5 yok");
            CollectionAssert.Contains(root["_new_1_6"].Select(t => (string)t).ToList(), "kitPages.ek5", "işaret _new_1_6 (plan §0.4)");
            var theme = RaidTheme.Active;
            var s = Rev6Ek5KitPages.Read(theme);

            // 1 · Tema dosyanın aynısı (RaidTheme yeniden üretildi)
            Assert.AreEqual((F(ek5["canvasPx"][0]), F(ek5["canvasPx"][1]), F(ek5["layer"])), ((float)s.Width, (float)s.Height, (float)s.Layer));
            Assert.AreEqual(V3(ek5["camera"]["eulerDeg"]), s.Euler);
            Assert.AreEqual(F(ek5["camera"]["orthographicSizeAt1080"]), s.OrthoSize, 1e-5f);
            Assert.AreEqual((F(ek5["camera"]["distance"]), F(ek5["camera"]["nearFar"][0]), F(ek5["camera"]["nearFar"][1])), (s.Distance, s.Near, s.Far));
            Assert.AreEqual(new Vector2(F(ek5["camera"]["boardCenterAt1080"][0]), F(ek5["camera"]["boardCenterAt1080"][1])), s.BoardCenterPx);
            Near(Hex((string)ek5["camera"]["background"]), s.Background, "kameranın zemini");
            var key = ek5["light"]["key"]; var top = ek5["light"]["top"]; var amb = ek5["light"]["ambient"];
            Near(Hex((string)key["color"]), s.KeyColor, "anahtar rengi");
            Assert.AreEqual((F(key["intensity"]), F(key["shadowStrength"]), F(key["shadowBias"]), F(key["shadowNormalBias"])), (s.KeyIntensity, s.KeyShadowStrength, s.KeyShadowBias, s.KeyShadowNormalBias));
            Assert.AreEqual(V3(key["dir"]), s.KeyDir);
            Assert.AreEqual(V3(top["posBoard"]), s.TopPosBoard);
            Near(Hex((string)top["color"]), s.TopColor, "spot rengi");
            Assert.AreEqual((F(top["urpI"]), F(top["outerDeg"]), F(top["innerDeg"]), F(top["rangeM"])), (s.TopIntensity, s.TopOuter, s.TopInner, s.TopRange));
            Assert.AreEqual((string)top["cookieUnity"], s.TopCookie);
            Assert.AreEqual((F(amb["gradientEnvK"]), F(amb["intensity"]), F(amb["reflectionIntensity"])), (s.GradientEnvK, s.AmbientIntensity, s.ReflectionIntensity));
            Assert.AreEqual(V3(amb["sky"]), (Vector3)(Vector4)s.AmbientSky);
            // Ek5-H3b (H3a devri): ortamın üç rengi de dosyanın aynısı. Ek5-I1b: kip SH; renkler ışığa girmez, sayfa baskının sondasını kullanır
            Assert.AreEqual(V3(amb["equator"]), (Vector3)(Vector4)s.AmbientEquator, "ortamın ekvator rengi");
            Assert.AreEqual(V3(amb["ground"]), (Vector3)(Vector4)s.AmbientGround, "ortamın zemin rengi");
            Assert.AreEqual((string)amb["reflectionCube"], s.ReflectionCube);
            Assert.AreEqual("SH", (string)amb["mode"], "yönlü ortam (Ek5-V408)");
            var sh = AssetDatabase.LoadAssetAtPath<Rev6AmbientSh>((string)amb["probe"]);
            Assert.IsNotNull(sh, "varlık yok: " + amb["probe"]);
            Assert.IsTrue(s.AmbientProbe.HasValue, "sayfa sondayla aydınlanır");
            Assert.AreEqual(sh.Probe, s.AmbientProbe.Value, "sonda tokenın varlığı");
            var post = ek5["post"];
            Assert.AreEqual(((string)post["profile"], (int)post["rendererIndex"], F(post["volumePriority"]), (string)post["rev6SonPose"]), (s.Profile, s.RendererIndex, s.VolumePriority, s.Pose));
            foreach (var path in new[] { s.TopCookie, s.ReflectionCube, s.Profile, s.TableMaterial, s.BodyMaterial, s.RuleMarkMaterial, s.RuleMarkLetters, s.LiveChannelPrefab, s.RingMaterial })
                Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(path), "varlık yok: " + path);
            Assert.AreEqual(((string)ek5["assets"]["liveChannelPrefab"], (string)ek5["assets"]["floorImages"]), (s.LiveChannelPrefab, s.FloorImages));
            Assert.IsTrue(AssetDatabase.IsValidFolder(s.FloorImages.TrimEnd('/')), "zemin örtülerinin klasörü: " + s.FloorImages);
            // Şart etiketi (sa8.js kind 'rule'): tasarımın sayıları
            var rl = ek5["ruleLabel"];
            Assert.AreEqual((2.2f, 1f, 0.45f, 28f, 22f, 7f), (F(rl["edgePx"]), F(rl["edgePathInsetPx"]), F(rl["shadowAlpha"]), F(rl["iconWidthPx"]), F(rl["iconCenterPx"]), F(rl["iconHalfPx"])), "ruleLabel");
            // Yazı Plex Mono 600: tasarımın sayfası Plex'i 300 / 400 / 600 yükler, "700" yazılar 600 yüzüyle çizilir (Ek5-V19; Ek5-H3a düzeltme)
            Assert.AreEqual(DeskFont.PlexMonoSemiBold, Rev6Ek5KitPages.TextFont, "kit sayfası yazılarının yüzü (Ek5-V19)");
            Assert.AreEqual(0.1f, F(ek5["text"]["weightNormal"]), 1e-6f, "600'ün _WeightNormal'i (mürekkep ÷ tasarım 0,965–1,035; Ek5-H3a düzeltme)");

            // 2 · Blok baskının kendi tokenlarının kopyası (yer kartlarıyla aynı kamera, ışık, son işlem; aboard8.js buildScene): camera, light ve
            // post'un BÜTÜN yaprakları (dizi tek yaprak) kökteki aynı yoldaki değere eşit; iki istisna kendi kaynağına eşit (Ek5-H3a düzeltme).
            // Baskının ışığı SonSalter_BaskinYenileme ile değişti; sayfa kendi tasarımının (sahne/AK1.json, madde 3) ışığında kalır: o yaprakların
            // kaynağı kökün eski değeri (_was_1_7)
            var sources = new Dictionary<string, JToken>
            {
                ["camera.background"] = root["table"]["cameraBg"],
                ["camera.boardCenterAt1080"] = root["camera"]["framing"]["boardCenterAt1080"],
            };
            var kept = ((JObject)root["_was_1_7"]).Properties().Where(p => ek5.SelectToken(p.Name) != null).ToList();
            CollectionAssert.AreEquivalent(new[] { "light.key.color", "light.key.intensity", "light.top.color", "light.top.urpI", "light.top.outerDeg", "light.top.innerDeg" }, kept.Select(p => p.Name),
                "baskında değişip sayfada eski değerinde kalan yapraklar");
            foreach (var p in kept) sources.Add(p.Name, p.Value);
            var compared = new List<string>();
            foreach (var section in new[] { "camera", "light", "post" })
                foreach (var (path, value) in Leaves(ek5[section], section))
                {
                    var source = sources.TryGetValue(path, out var other) ? other : root.SelectToken(path);
                    Assert.IsNotNull(source, "kitPages.ek5." + path + ": kökte karşılığı yok");
                    Assert.IsTrue(JToken.DeepEquals(source, value), $"kitPages.ek5.{path} = {value.ToString(Newtonsoft.Json.Formatting.None)}, kaynağı {source.ToString(Newtonsoft.Json.Formatting.None)}");
                    compared.Add(path);
                }
            CollectionAssert.IsSubsetOf(sources.Keys, compared, "istisnalar yürüyüşte");
            Assert.GreaterOrEqual(compared.Count, 30, "camera, light, post: bütün yapraklar");

            // 3 · Tasarımın sahnesi (sahne/AK1.json): kamera ve ışıklar yer kartlarınınki
            var scene = JObject.Parse(File.ReadAllText(Package + "sahne/AK1.json"));
            var want = scene["kamera"]["olmali"];
            Assert.AreEqual(F(want["orthoSize"]), s.OrthoSize, 1e-5f);
            Assert.AreEqual(V3(want["euler"]), s.Euler);
            Assert.AreEqual((F(want["near"]), F(want["far"])), (s.Near, s.Far));
            var lights = scene["isiklar"].ToList();
            var dir = lights.First(l => (string)l["tur"] == "DirectionalLight");
            Assert.AreEqual(V3(dir["yon"]), s.KeyDir);
            Assert.AreEqual(F(dir["urpI"]), s.KeyIntensity, 1e-4f);
            Near(Hex((string)dir["renk"]), s.KeyColor, "anahtar (sahne)");
            var spot = lights.First(l => (string)l["tur"] == "SpotLight");
            Assert.AreEqual(F(spot["urpI"]), s.TopIntensity, 0.01f);
            Assert.AreEqual(F(spot["spotTam"]), s.TopOuter, 1e-4f);
            Near(Hex((string)spot["renk"]), s.TopColor, "spot (sahne)");

            // 4 · Kutu dikdörtgenleri: başlık şeridi ve etiketler, tasarımın sekiller2B'sinden (etiketin dolgu roundRect'i, 32 px; kind 'rule'
            // etiketinin dolgusu da 32 px, çizgisi 30). Ek5-H3b: AK2 ve TK; sahneleri kamera ve ışıkta AK1'in aynısı
            CollectionAssert.AreEqual(new[] { "AK1", "AK2", "TK", "EK" }, Rev6Ek5KitPages.Cards, "kurucunun kartları (Ek5-H3c: EK)");
            foreach (var (card, count, title, width, ai, rule, civ) in new[]
            {
                ("AK1", 17, "AK1 · KİT · VERITY / WAYPOINT", 415.4f, new[] { 8, 15 }, new int[0], new int[0]),
                ("AK2", 15, "AK2 · KİT · HALCYON / PARAGON", 415.4f, new[] { 5, 13 }, new int[0], new int[0]),
                ("TK", 12, "TK · KİT · TESSEL", 261.8f, new[] { 10 }, new[] { 8, 9 }, new int[0]),
                ("EK", 14, "EK · KİT · EDDY TERMİNALİ", 356.61f, new int[0], new int[0], new[] { 4 }),
            })
            {
                var cardScene = card == "AK1" ? scene : JObject.Parse(File.ReadAllText(Package + "sahne/" + card + ".json"));
                if (card != "AK1")
                    foreach (var section in new[] { "kamera", "isiklar", "ortam", "post" })
                        Assert.IsTrue(JToken.DeepEquals(scene[section], cardScene[section]), card + ": sahnenin " + section + " AK1'inki");
                var cardPage = Rev6Ek5KitPages.PageOf(card);
                var boxes = Rev6Ek5KitPages.ReadBoxes(theme, card);
                var fills = cardScene["sekiller2B"].Where(e => (string)e["op"] == "roundRect").Select(e => e["a"]).ToList();
                var labelRects = fills.Where(a => F(a[3]) == 32).Select(a => new Rect(F(a[0]), F(a[1]), F(a[2]), F(a[3]))).ToList();
                Assert.AreEqual(count, cardPage.Labels.Count, card);
                Assert.AreEqual(cardPage.Labels.Count, boxes.Labels.Count, card + ": etiket sayısı = kutu sayısı");
                Assert.AreEqual(labelRects.Count, boxes.Labels.Count, card);
                for (int i = 0; i < boxes.Labels.Count; i++)
                    Assert.Less(Vector4.Distance(R4(labelRects[i]), R4(boxes.Labels[i])), 0.02f, $"{card} etiket {i} {cardPage.Labels[i].Text}");
                Assert.AreEqual(new Rect(16, 16, width, 50), boxes.Title, card);
                Assert.AreEqual(title, cardPage.Title);
                CollectionAssert.AreEqual(ai, Enumerable.Range(0, cardPage.Labels.Count).Where(i => cardPage.Labels[i].Ai), card + ": makine etiketleri (kind ai)");
                CollectionAssert.AreEqual(rule, Enumerable.Range(0, cardPage.Labels.Count).Where(i => cardPage.Labels[i].Rule), card + ": şart etiketleri (kind rule)");
                CollectionAssert.AreEqual(civ, Enumerable.Range(0, cardPage.Labels.Count).Where(i => cardPage.Labels[i].Civ), card + ": sivil etiketleri (kind civ)");
                // Ek5-H3c: sivil etiketinin çizgisi ve yazısı C.civ (sa8.js :76–79)
                foreach (int i in civ)
                {
                    var b = boxes.Labels[i];
                    var stroke = cardScene["sekiller2B"].First(e => (string)e["op"] == "stroke" && e["yol"] != null && e["yol"][0][0].ToString() == "roundRect"
                        && Mathf.Abs(F(e["yol"][0][1]) - (b.x + 0.75f)) < 0.02f && Mathf.Abs(F(e["yol"][0][2]) - (b.y + 0.75f)) < 0.02f);
                    Assert.IsTrue(theme.TryGet("kitPages.ek5.label.strokeCiv", out Color civStroke), "label.strokeCiv");
                    Assert.IsTrue(theme.TryGet("kitPages.ek5.label.inkCiv", out Color civInk), "label.inkCiv");
                    Near(Hex((string)stroke["cizgi"]), civStroke, card + " sivil etiketinin çizgisi");
                    Near(Hex((string)cardScene["yazilar2B"][i]["renk"]), civInk, card + " sivil etiketinin yazısı");
                }
                // Tasarımın yazıları etiketlerin sırasıyla (sa8.js: başlık en son)
                var texts = cardScene["yazilar2B"].Select(t => (string)t["metin"]).ToList();
                CollectionAssert.AreEqual(cardPage.Labels.Select(l => l.Text).Append(cardPage.Title), texts, card + ": yazılar");
                // Şart etiketinin çizgisi (30 px, 1 px içeride) ve ▲'sı şeridin renkleriyle (sayfanın şartı)
                foreach (int i in rule)
                {
                    var style = Corrigible.Desk.Bridge.RaidRuleStyles.Active.For(cardPage.Rule);
                    var b = boxes.Labels[i];
                    var stroke = cardScene["sekiller2B"].First(e => (string)e["op"] == "stroke" && e["yol"] != null && e["yol"][0][0].ToString() == "roundRect"
                        && Mathf.Abs(F(e["yol"][0][1]) - (b.x + 1)) < 0.02f && Mathf.Abs(F(e["yol"][0][2]) - (b.y + 1)) < 0.02f);
                    Assert.AreEqual((b.width - 2, 30f, 2.2f), (F(stroke["yol"][0][3]), F(stroke["yol"][0][4]), F(stroke["kalinlik"])), card + " şart etiketinin çizgisi " + i);
                    Near(Hex((string)stroke["cizgi"]), style.ChipStroke, "şart etiketinin çizgisi (chipStroke)");
                    var fill = cardScene["sekiller2B"].First(e => (string)e["op"] == "fill" && e["yol"] != null && e["yol"][0][0].ToString() == "roundRect" && Mathf.Abs(F(e["yol"][0][1]) - b.x) < 0.02f);
                    Near(Hex((string)fill["dolgu"]), style.ChipBg, "şart etiketinin dolgusu (chipBg)");
                    var tri = cardScene["sekiller2B"].First(e => (string)e["op"] == "fill" && e["yol"] != null && e["yol"][0][0].ToString() == "moveTo" && Mathf.Abs(F(e["yol"][0][1]) - (b.x + 15)) < 0.02f);
                    Near(Hex((string)tri["dolgu"]), style.Ui, "▲ (ui)");
                    Assert.AreEqual((b.x + 22 - 7, b.center.y + 7), (F(tri["yol"][0][1]), F(tri["yol"][0][2])), "▲'nın sol köşesi");
                }
            }
            var page = Rev6Ek5KitPages.PageOf("AK1");

            // 5 · Kurulan sayfa: kök, kamera, ışıklar, hacim, izdüşüm ve nesne başına kit (çizim yok)
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
            using (var b = Rev6Ek5KitPages.Build(page, theme, lib))
            {
                Assert.AreEqual(HideFlags.HideAndDontSave, b.Root.hideFlags);
                Assert.IsTrue(b.Root.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == s.Layer && t.gameObject.hideFlags == HideFlags.HideAndDontSave), "bütün parçalar 31. katmanda ve kaydedilmez");
                Assert.IsEmpty(b.Root.GetComponentsInChildren<Collider>(true), "sayfa çarpıştırıcı bırakmaz");
                var c = b.Camera;
                Assert.IsTrue(c.orthographic);
                Assert.AreEqual((s.OrthoSize, s.Near, s.Far), (c.orthographicSize, c.nearClipPlane, c.farClipPlane));
                Assert.Less(Quaternion.Angle(Quaternion.Euler(s.Euler), c.transform.rotation), 1e-3f);
                Assert.AreEqual(1 << s.Layer, c.cullingMask);
                Near(s.Background, c.backgroundColor, "kameranın zemini");
                var data = c.GetUniversalAdditionalCameraData();
                Assert.AreEqual(1 << s.Layer, (int)data.volumeLayerMask);
                Assert.AreEqual(s.Profile, AssetDatabase.GetAssetPath(b.Volume.sharedProfile));
                Assert.AreEqual((s.VolumePriority, true, s.Layer), (b.Volume.priority, b.Volume.isGlobal, b.Volume.gameObject.layer));
                // Tasarımın izdüşümü: tahtanın köşeleri ve merkezi (three (X, 0, Z) → Unity kökün yerelinde (X − 4, 0, 4 − Z)), ±0,5 px
                foreach (var p in (JObject)scene["kamera"]["izdusum"])
                {
                    var m = System.Text.RegularExpressions.Regex.Match(p.Key, @"^\((\d+),(\d+),(\d+)\)");
                    if (!m.Success || m.Groups[2].Value != "0") continue;
                    float tx = float.Parse(m.Groups[1].Value), tz = float.Parse(m.Groups[3].Value);
                    var q = c.WorldToViewportPoint(b.Origin + new Vector3(tx - 4, 0, 4 - tz));
                    var px = new Vector2(q.x * s.Width, (1 - q.y) * s.Height);
                    Assert.Less(Vector2.Distance(new Vector2(F(p.Value[0]), F(p.Value[1])), px), 0.5f, "izdüşüm " + p.Key);
                }
                Near(s.KeyColor, b.Key.color, "anahtar");
                Assert.AreEqual((LightType.Directional, s.KeyIntensity, LightShadows.Soft, s.KeyShadowStrength), (b.Key.type, b.Key.intensity, b.Key.shadows, b.Key.shadowStrength));
                Assert.Less(Vector3.Distance(s.KeyDir.normalized, b.Key.transform.forward), 1e-4f, "anahtarın yönü");
                Assert.AreEqual((LightType.Spot, s.TopIntensity, s.TopOuter, s.TopInner, LightShadows.None), (b.Top.type, b.Top.intensity, b.Top.spotAngle, b.Top.innerSpotAngle, b.Top.shadows));
                Assert.AreEqual(b.Origin + s.TopPosBoard, b.Top.transform.position);
                Assert.AreEqual(s.TopCookie, AssetDatabase.GetAssetPath(b.Top.cookie));
                Assert.AreEqual(s.TableMaterial, AssetDatabase.GetAssetPath(b.Table.sharedMaterial));
                Assert.AreEqual(s.BodyMaterial, AssetDatabase.GetAssetPath(b.Steel.Body.GetComponent<MeshRenderer>().sharedMaterial));
                Assert.IsNotNull(b.Steel.Body.sharedMesh, "paftanın gövdesi kuruldu");

                // Nesne başına kit: kuzey yarı VERITY (weu), güney yarı WAYPOINT (na)
                var weu = lib.KitById("weu"); var na = lib.KitById("na");
                Assert.AreEqual(("weu", "na"), (weu.id, na.id));
                bool HasMesh(GameObject go, Mesh mesh) => mesh != null && go.GetComponentsInChildren<MeshFilter>(false).Any(f => f.sharedMesh == mesh);
                foreach (var (sq, kit, isolated) in new[] { ("B7", weu, false), ("C7", weu, false), ("E7", weu, true), ("B3", na, false), ("C3", na, false), ("E3", na, true) })
                {
                    var tile = b.Of(Rev6Ek5KitPages.Part.Wall, sq);
                    Assert.IsNotNull(tile, "duvar " + sq);
                    Assert.IsTrue(HasMesh(tile, isolated ? kit.isolatedModel.mesh : kit.wallModel.mesh), $"{sq}: {kit.id} kitinin {(isolated ? "ayrık" : "duvar")} modeli");
                }
                Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "B7"), weu.bridgeModel.mesh), "B7–C7 köprüsü (weu)");
                Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "B3"), na.bridgeModel.mesh), "B3–C3 köprüsü (na)");
                foreach (var (sq, kit) in new[] { ("D6", weu), ("F2", na) })
                {
                    var rubble = b.Of(Rev6Ek5KitPages.Part.Rubble, sq);
                    var prefab = lib.BreachRubble(kit, out _);
                    CollectionAssert.AreEquivalent(Meshes(prefab), Meshes(rubble), "gedik molozu " + sq + " · " + kit.id);
                    Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek5KitPages.DesignRubbleYaw, rubble.transform.eulerAngles.y), 0.01f, "molozun tasarım yönü");
                }
                foreach (var (sq, kit) in new[] { ("D8", weu), ("H3", na) })
                {
                    var door = b.Of(Rev6Ek5KitPages.Part.Door, sq);
                    CollectionAssert.AreEquivalent(Meshes(kit.entryDoor), Meshes(door), "kapı " + kit.id);
                    var item = page.Items.First(i => i.Kind == Rev6Ek5KitPages.Part.Door && i.Kit == kit.id);
                    var pose = RaidBoard3D.DoorPose(item.Gate.Select(g => new Core.Baskin.Pt(g.x, g.y)).ToList(), kit).Value;
                    Assert.Less(Vector3.Distance(b.Origin + pose.at, door.transform.position), 1e-4f, "kapının yeri " + kit.id);
                    Assert.AreEqual(0, Mathf.DeltaAngle(pose.yaw, door.transform.eulerAngles.y), 0.01f, "kapının yönü " + kit.id);
                }
                foreach (var (sq, kit) in new[] { ("B5", weu), ("B1", na) })
                {
                    var channel = b.Of(Rev6Ek5KitPages.Part.Channel, sq);
                    var used = channel.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToList();
                    Assert.IsTrue(used.All(m => kit.channelMaterials.Contains(m)), "kanal " + sq + " kitin malzemeleriyle (" + kit.id + ")");
                }
                Assert.AreEqual(2, b.MarkPlanes.Count, "G7 ve G6 kalıcı işaretleri");
                Assert.AreEqual(1, b.Overlays.Count, "güney açık kenar şeridi (E1–H1)");
                var drone = b.Of(Rev6Ek5KitPages.Part.Machine, "G8").GetComponent<RaidPiece>();
                var buffer = b.Of(Rev6Ek5KitPages.Part.Machine, "G3").GetComponent<RaidPiece>();
                Assert.AreEqual(("zdron", "tampon"), (drone.Kind, buffer.Kind));
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 0.8f), drone.transform.eulerAngles.y), 0.01f, "dron r 0,8π");
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 0.75f), buffer.transform.eulerAngles.y), 0.01f, "tampon r 0,75π");
            }

            // 6 · Ek5-H3b: AK2 (kuzey HALCYON "oc", güney PARAGON "cn"; şart kaynak) ve TK (TESSEL "jk"; şart vinç). Tasarımın wall2'si
            // kitin ayrık modeli (Dress(0, true)); düz duvar ayrık değil ve wall2'yi komşu saymaz (kartın CardTiles'ı)
            var oc = lib.KitById("oc"); var cn = lib.KitById("cn"); var jk = lib.KitById("jk");
            float GroundYaw(GameObject go) => go.transform.eulerAngles.y;
            using (var b = Rev6Ek5KitPages.Build(Rev6Ek5KitPages.PageOf("AK2"), theme, lib))
            {
                bool HasMesh(GameObject go, Mesh mesh) => mesh != null && go.GetComponentsInChildren<MeshFilter>(false).Any(f => f.sharedMesh == mesh);
                foreach (var (sq, kit, isolated) in new[] { ("B7", oc, false), ("C7", oc, true), ("B3", cn, false), ("C3", cn, true) })
                {
                    var tile = b.Of(Rev6Ek5KitPages.Part.Wall, sq);
                    Assert.IsNotNull(tile, "AK2 duvar " + sq);
                    Assert.IsTrue(HasMesh(tile, isolated ? kit.isolatedModel.mesh : kit.wallModel.mesh), $"AK2 {sq}: {kit.id} kitinin {(isolated ? "ayrık" : "duvar")} modeli");
                    Assert.IsFalse(HasMesh(tile, isolated ? kit.wallModel.mesh : kit.isolatedModel.mesh), $"AK2 {sq}: öbür model yok");
                }
                foreach (var (sq, kit) in new[] { ("E6", oc), ("F1", cn) })
                {
                    CollectionAssert.AreEquivalent(Meshes(lib.BreachRubble(kit, out _)), Meshes(b.Of(Rev6Ek5KitPages.Part.Rubble, sq)), "AK2 gedik molozu " + sq);
                    Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek5KitPages.DesignRubbleYaw, GroundYaw(b.Of(Rev6Ek5KitPages.Part.Rubble, sq))), 0.01f);
                }
                foreach (var (sq, kit) in new[] { ("D8", oc), ("H3", cn) })
                    CollectionAssert.AreEquivalent(Meshes(kit.entryDoor), Meshes(b.Of(Rev6Ek5KitPages.Part.Door, sq)), "AK2 kapı " + kit.id);
                foreach (var (sq, kit) in new[] { ("B5", oc), ("B1", cn) })
                    Assert.IsTrue(b.Of(Rev6Ek5KitPages.Part.Channel, sq).GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).All(m => kit.channelMaterials.Contains(m)), "AK2 kanal " + sq);
                var arm = b.Of(Rev6Ek5KitPages.Part.Object, "E3").GetComponent<RaidPiece>();
                var scrap = b.Of(Rev6Ek5KitPages.Part.Object, "G2").GetComponent<RaidPiece>();
                Assert.AreEqual(("kol", "hurda"), (arm.Kind, scrap.Kind));
                var anchor = b.Of(Rev6Ek5KitPages.Part.Machine, "G7").GetComponent<RaidPiece>();
                var assembler = b.Of(Rev6Ek5KitPages.Part.Machine, "H4").GetComponent<RaidPiece>();
                Assert.AreEqual(("capa", "montaj"), (anchor.Kind, assembler.Kind));
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek4RaidScenes.ThreeYaw(-Mathf.PI / 2 - 0.4f), GroundYaw(anchor.gameObject)), 0.01f, "çapa r −π/2 − 0,4");
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek4RaidScenes.ThreeYaw(Mathf.PI * 1.2f), GroundYaw(assembler.gameObject)), 0.01f, "montajcı r 1,2π");
                Assert.AreEqual(2, b.MarkPlanes.Count, "F3 ve E2 kalıcı işaretleri");
                Assert.AreEqual(1, b.Overlays.Count, "sarı-siyah hat (kartın zemin örtüsü, A4)");
                var floor = Rev6Ek5KitPages.PageOf("AK2").Items.Single(i => i.Kind == Rev6Ek5KitPages.Part.Floor);
                Assert.AreEqual((new Rect(0, 4.45f, 8, 0.1f), 0.9f), (floor.Area, floor.Opacity), "aboard8.js:136 SetCardFloor'un x, z, w, d'si ve opaklığı");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(b.Settings.FloorImages + floor.Image + ".png"), "zemin görseli " + floor.Image);
            }
            using (var b = Rev6Ek5KitPages.Build(Rev6Ek5KitPages.PageOf("TK"), theme, lib))
            {
                bool HasMesh(GameObject go, Mesh mesh) => mesh != null && go.GetComponentsInChildren<MeshFilter>(false).Any(f => f.sharedMesh == mesh);
                foreach (var (sq, isolated) in new[] { ("B7", false), ("C7", false), ("E7", true) })
                    Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, sq), isolated ? jk.isolatedModel.mesh : jk.wallModel.mesh), "TK duvar " + sq);
                Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "B7"), jk.bridgeModel.mesh), "B7–C7 köprüsü (jk)");
                CollectionAssert.AreEquivalent(Meshes(lib.BreachRubble(jk, out _)), Meshes(b.Of(Rev6Ek5KitPages.Part.Rubble, "D6")), "TK gedik molozu");
                CollectionAssert.AreEquivalent(Meshes(jk.entryDoor), Meshes(b.Of(Rev6Ek5KitPages.Part.Door, "D8")), "TK kapı");
                // Elektrikli kanal: tasarımın GLB'si (kanal_elektrikli_3kare), üç karenin ortasında, yönü GlbYaw (bara kuzeyde)
                var live = b.Of(Rev6Ek5KitPages.Part.LiveChannel, "B3");
                var livePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(b.Settings.LiveChannelPrefab);
                CollectionAssert.AreEquivalent(Meshes(livePrefab), Meshes(live), "elektrikli kanalın ağları");
                Assert.Less(Vector3.Distance(b.Origin + new Vector3(2 + 0.5f - 4, 0, 4 - (5 + 0.5f)), live.transform.position), 1e-4f, "elektrikli kanal C3'ün ortasında");
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek5KitPages.GlbYaw, GroundYaw(live)), 0.01f, "elektrikli kanalın yönü");
                Assert.IsNull(b.Of(Rev6Ek5KitPages.Part.Channel, "B3"), "elektrikli kanalın karesi düz kanal değil");
                Assert.IsNotNull(b.Of(Rev6Ek5KitPages.Part.Container, "G7").GetComponent<RaidRuleObject>(), "TESSEL konteyneri (rules.container)");
                CollectionAssert.AreEquivalent(Meshes(lib.lootCrate.gameObject), Meshes(b.Of(Rev6Ek5KitPages.Part.Crate, "G3")), "ikmal kasası");
                Assert.AreEqual("kalas", b.Of(Rev6Ek5KitPages.Part.Object, "C1").GetComponent<RaidPiece>().Kind);
                var sealer = b.Of(Rev6Ek5KitPages.Part.Machine, "D1").GetComponent<RaidPiece>();
                Assert.AreEqual("muhur", sealer.Kind);
                Assert.AreEqual(0, Mathf.DeltaAngle(Rev6Ek4RaidScenes.ThreeYaw(-Mathf.PI / 2 - 0.25f), GroundYaw(sealer.gameObject)), 0.01f, "mühürleyici r −π/2 − 0,25");
                Assert.AreEqual(2, b.MarkPlanes.Count, "G5 ve G3 kalıcı işaretleri (iniş yeri)");
                Assert.IsEmpty(b.Overlays, "TK'nın zemin örtüsü yok");
                Assert.IsEmpty(b.Root.GetComponentsInChildren<Collider>(true), "sayfa çarpıştırıcı bırakmaz");
            }
            // 7 · Ek5-H3c: EK (EDDY "sea"; şart bant). Düz duvar B7–C7 köprülü, D7 ayrık (duvar2), F7 duvar3 (kartın modeli, karonun gövdesi ve
            // köprüleri gizli); telsiz istasyonu (kayıt 27), kopya kabini kitin modeli (Ek5-S162 a); üç bant ve w × 1 bant işaretleri; doğum halkası G4
            var sea = lib.KitById("sea");
            Assert.AreEqual("sea", sea.id);
            var ekPage = Rev6Ek5KitPages.PageOf("EK");
            Assert.AreEqual("bant", ekPage.Rule);
            using (var b = Rev6Ek5KitPages.Build(ekPage, theme, lib))
            {
                bool HasMesh(GameObject go, Mesh mesh) => mesh != null && go.GetComponentsInChildren<MeshFilter>(false).Any(f => f.sharedMesh == mesh);
                foreach (var sq in new[] { "B7", "C7" }) Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, sq), sea.wallModel.mesh), "EK duvar " + sq);
                Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "B7"), sea.bridgeModel.mesh), "B7–C7 köprüsü (sea)");
                Assert.IsTrue(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "D7"), sea.isolatedModel.mesh), "D7 ayrık blok (duvar2)");
                Assert.IsFalse(HasMesh(b.Of(Rev6Ek5KitPages.Part.Wall, "D7"), sea.wallModel.mesh), "D7 düz duvar değil");
                var w3 = b.Of(Rev6Ek5KitPages.Part.Wall, "F7");
                var w3Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Rev6Ek4RaidScenes.Wall3SeaPath);
                CollectionAssert.IsSubsetOf(Meshes(w3Prefab), w3.GetComponentsInChildren<MeshFilter>(false).Select(f => f.sharedMesh).ToList(), "F7 duvar3 modeli");
                var skin = w3.GetComponent<RaidTileSkin>();
                Assert.IsFalse(skin.Body.gameObject.activeSelf, "duvar3'ün karosunun gövdesi gizli");
                Assert.IsFalse(HasMesh(w3, sea.bridgeModel.mesh), "duvar3'te köprü yok");
                var model = w3.transform.Cast<Transform>().First(t => t.name.EndsWith("duvar3"));
                Assert.Less(Vector3.Distance(b.Origin + RaidBoard3D.W(5, 1), model.position), 1e-4f, "duvar3 F7'nin ortasında");
                Assert.AreEqual(0, Mathf.DeltaAngle(0, model.eulerAngles.y), 0.01f, "duvar3 yaw 0");
                var civ = b.Of(Rev6Ek5KitPages.Part.Object, "G7");
                var spawner = b.Of(Rev6Ek5KitPages.Part.Object, "G5");
                CollectionAssert.AreEquivalent(Meshes(lib.Object(Baskin.StationKind).gameObject), Meshes(civ), "telsiz istasyonu (kayıt 27), kitin sivil sunucusu değil");
                CollectionAssert.AreEquivalent(Meshes(sea.spawnerModel.gameObject), Meshes(spawner), "kopya kabini kitin spawnerModel'i (Ek5-S162 a)");
                Assert.AreEqual(("civ", "spawner"), (civ.GetComponent<RaidPiece>().Kind, spawner.GetComponent<RaidPiece>().Kind));
                CollectionAssert.AreEquivalent(Meshes(lib.BreachRubble(sea, out _)), Meshes(b.Of(Rev6Ek5KitPages.Part.Rubble, "F5")), "EK gedik molozu");
                CollectionAssert.AreEquivalent(Meshes(sea.entryDoor), Meshes(b.Of(Rev6Ek5KitPages.Part.Door, "D8")), "EK kapı");
                var channel = b.Of(Rev6Ek5KitPages.Part.Channel, "F2");
                Assert.IsTrue(channel.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).All(m => sea.channelMaterials.Contains(m)), "EK kanal F2 (sea)");
                foreach (var (sq, len, flow) in new[] { ("B4", 4, 1), ("B3", 3, -1), ("B2", 3, 1) })
                {
                    var belt = b.Of(Rev6Ek5KitPages.Part.Belt, sq);
                    Assert.IsNotNull(belt, "bant " + sq);
                    var walkway = RaidRuleMesh.Walkway(len, flow, RaidRuleModels.Tiling(lib.rules.belt)).Select(p => p.Mesh).ToList();
                    CollectionAssert.AreEquivalent(walkway, Meshes(belt), $"bant {sq}: {len} kare, akış {flow}");
                    Assert.IsTrue(belt.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).All(m => lib.rules.belt.Contains(m)), "bandın malzemeleri");
                    var (x, y) = Rev6Ek5KitPages.Square(sq);
                    Assert.Less(Vector3.Distance(b.Origin + RaidBoard3D.W(x, y), belt.transform.position), 1e-4f, "bandın kökü ilk karede");
                }
                Assert.AreEqual(3, b.MarkPlanes.Count, "üç bant işareti");
                float yBelt = theme.Number("rules.marks.heights.belt");
                foreach (var plane in b.MarkPlanes)
                    Assert.AreEqual(yBelt, plane.transform.position.y - b.Origin.y, 1e-4f, "bant işaretinin yüksekliği (rules.marks.heights.belt)");
                var marks = ekPage.Items.Where(i => i.Kind == Rev6Ek5KitPages.Part.Mark).Select(i => (i.Type, i.X, i.Y, i.Len, i.Flow)).ToList();
                CollectionAssert.AreEqual(new[] { ("belt", 1, 4, 4, 1), ("belt", 1, 5, 3, -1), ("beltStop", 1, 6, 3, 1) }, marks, "hl.rule: belt, belt, beltStop");
                Assert.AreEqual(1, b.Rings.Count, "doğum halkası");
                var ring = b.Rings[0];
                Assert.AreEqual(b.Settings.RingMaterial, AssetDatabase.GetAssetPath(ring.GetComponent<MeshRenderer>().sharedMaterial));
                var at = b.Origin + RaidBoard3D.W(6, 4);
                Assert.Less(Vector2.Distance(new Vector2(at.x, at.z), new Vector2(ring.transform.position.x, ring.transform.position.z)), 1e-4f, "halka G4'te");
                Assert.AreEqual(theme.Number("marks.rev6.y.rings"), ring.transform.position.y - b.Origin.y, 1e-4f, "halkanın yüksekliği");
                Assert.AreEqual(theme.Number("marks.rev6.sizes.rings"), ring.transform.localScale.x, 1e-4f, "halkanın boyu");
                Assert.IsEmpty(b.Overlays, "EK'nin zemin örtüsü yok");
                Assert.IsNull(b.Of(Rev6Ek5KitPages.Part.Machine, "G7"), "EK'de makine yok");
                Assert.IsEmpty(b.Root.GetComponentsInChildren<Collider>(true), "sayfa çarpıştırıcı bırakmaz");
            }
            Assert.IsEmpty(Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g != null && g.name.StartsWith("Ek5 kit sayfası")), "Dispose kökü yok eder");
        }

        /// <summary>Ek5-H3c: kart eşlemesi Ek 5'in kit sayfalarını (AK1, AK2, TK, EK) kurucuya yönlendirir; EK dizinde "E-kit".</summary>
        [Test]
        public void CardMap_Ek5KitPages_RouteToBuilder()
        {
            foreach (var card in Rev6Ek5KitPages.Cards)
            {
                var src = Rev6CardMap.For(card);
                Assert.IsNotNull(src, card);
                Assert.AreEqual(Rev6CardMap.Kind.KitPage, src.Kind, card);
                Assert.IsTrue(Rev6Ek5KitPages.Has(src.Card), card + ": kurucuda sayfası var");
                StringAssert.Contains("Rev6Ek5KitPages", src.Note, card);
                Assert.IsTrue(File.Exists(Package + "capalar/" + card + ".json") && File.Exists(Package + "hedef/" + card + ".png"), card + ": paketin çapası ve hedefi");
            }
            Assert.AreSame(Rev6CardMap.For("EK"), Rev6CardMap.For("E-kit"), "dizinin adı da bulunur");
            Assert.AreEqual(("EK", "E-kit"), (Rev6CardMap.For("E-kit").Card, Rev6CardMap.IndexCardOf(Rev6CardMap.For("EK"))));
            CollectionAssert.AreEqual(new[] { "sea" }, Rev6CardMap.For("EK").Kits);
            Assert.IsFalse(Rev6Ek5KitPages.Has("Baskin-ortamlari"), "Baskin-ortamlari Rev6Ek4KitDesignPage'te");
            var listed = Rev6Ek4Capture.Cards(Rev6Paths.Ek5Package);
            foreach (var card in Rev6Ek5KitPages.Cards)
                Assert.IsTrue(listed.Single(c => c.Card == card).Kit, card + ": Ek 5'in çağrı listesinde kit sayfası (eksik değil)");
        }

        static Vector4 R4(Rect r) => new Vector4(r.x, r.y, r.width, r.height);

        /// <summary>Düğümün yaprakları (nesne özyinelenir, dizi ve değer yapraktır; "_" ile başlayan açıklama anahtarları dışarıda), noktalı yoluyla.</summary>
        static IEnumerable<(string path, JToken value)> Leaves(JToken node, string path)
        {
            if (node is JObject o)
            {
                foreach (var p in o.Properties())
                    if (!p.Name.StartsWith("_"))
                        foreach (var leaf in Leaves(p.Value, path + "." + p.Name)) yield return leaf;
            }
            else yield return (path, node);
        }

        /// <summary>Nesnenin ağları (TMP'nin örnek başına kurduğu yazı ağları dışarıda).</summary>
        static List<Mesh> Meshes(GameObject go) =>
            go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.GetComponent<TMPro.TMP_Text>() == null).Select(f => f.sharedMesh).ToList();
    }
}
