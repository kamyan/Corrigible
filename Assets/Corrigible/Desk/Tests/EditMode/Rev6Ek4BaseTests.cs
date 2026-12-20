using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E0 temeli (PROMPT_rev6_ek4 §2.4–§2.6, §3.1): Rev6Son geçişinin poz değerleri, renderer özelliği ve shader'ı; içe aktarılan
    /// çerezler, ortam haritası ve gökyüzü malzemeleri; envK kuralı; ortam sondasının yönleri; "Rev6/Kareleri çek" kart tablosu.
    /// </summary>
    public class Rev6Ek4BaseTests
    {
        static SiginakTheme Theme
        {
            get
            {
                var t = SiginakTheme.Active;
                Assert.IsNotNull(t, "SiginakTheme yok");
                t.Invalidate();
                return t;
            }
        }

        static Rev6Son.Values Pose(string pose)
        {
            Assert.IsTrue(Rev6Son.TryFromTheme(Theme, pose, out var v), "tokenlarda poz yok: " + pose);
            return v;
        }

        [Test]
        public void Rev6Son_PoseValues_MatchPromptTable()
        {
            // §2.6 tablosu: poz → (k, ca, lift, edgeBlur, vig, grain)
            var table = new (string pose, float k, float ca, float lift, float edge, float vig, float grain)[]
            {
                ("M0", 0.018f, 0.0004f, 5, 1, 0.46f, 0.055f),
                ("M1", 0.018f, 0.0004f, 5, 1, 0.56f, 0.055f),
                ("M2", 0.018f, 0.0004f, 5, 1, 0.50f, 0.055f),
                ("MS", 0.018f, 0.0004f, 5, 1, 0.50f, 0.055f),
                ("K9", 0.018f, 0.0004f, 5, 1, 0.56f, 0.055f),
                ("roomOther", 0, 0, 0, 0, 0, 0),
                ("raid", 0, 0, 0, 0, 0.38f, 0.028f), // Ek5-B4 (PROMPT_rev6_ek5.md §3.3); Ek 4'ün 0,42 / 0,03'ü _was_1_6'da
                ("raidKit", 0, 0, 0, 0, 0.25f, 0.02f),
            };
            foreach (var r in table)
            {
                var v = Pose(r.pose);
                Assert.AreEqual(r.k, v.k, 1e-6, r.pose + " k");
                Assert.AreEqual(r.ca, v.ca, 1e-7, r.pose + " ca");
                Assert.AreEqual(r.lift, v.lift, 1e-6, r.pose + " lift");
                Assert.AreEqual(r.edge, v.edgeBlur, 1e-6, r.pose + " edgeBlur");
                Assert.AreEqual(r.vig, v.vig, 1e-6, r.pose + " vig");
                Assert.AreEqual(r.grain, v.grain, 1e-6, r.pose + " grain");
                Assert.AreEqual(4f, v.seed, r.pose + " seed");
            }
            Assert.IsTrue(Pose("roomOther").IsIdentity, "oda pozları geçişi değiştirmez");
            Assert.AreEqual(0.25f, Rev6Son.BlendSeconds(Theme), 1e-6, "poz karışımı 0,25 s");
            Assert.IsFalse(Rev6Son.TryFromTheme(Theme, "yok-boyle-poz", out var none));
            Assert.IsTrue(none.IsIdentity);
        }

        [Test]
        public void Rev6Son_Lerp_EndpointsAndClamp()
        {
            var a = default(Rev6Son.Values);
            var b = Pose("M0");
            Assert.AreEqual(a, Rev6Son.Values.Lerp(a, b, 0));
            Assert.AreEqual(b, Rev6Son.Values.Lerp(a, b, 1));
            Assert.AreEqual(b, Rev6Son.Values.Lerp(a, b, 3), "t 1'de kırpılır");
            var half = Rev6Son.Values.Lerp(a, b, 0.5f);
            Assert.AreEqual(0.23f, half.vig, 1e-6);
            Assert.AreEqual(b.seed, half.seed, "tohum hedefinki");
            Assert.AreEqual(1f, half.edgeBlur, "arada kenar yumuşaması açık kalır");
        }

        [Test]
        public void Rev6Son_ApplyAndReset_WriteGlobals()
        {
            var before = Rev6Son.Current;
            try
            {
                Rev6Son.Apply(Pose("M1"));
                Assert.AreEqual(0.56f, Shader.GetGlobalFloat(Rev6Son.VigId), 1e-6);
                Assert.AreEqual(0.018f, Shader.GetGlobalFloat(Rev6Son.KId), 1e-6);
                Rev6Son.Reset();
                Assert.AreEqual(0f, Shader.GetGlobalFloat(Rev6Son.VigId));
                Assert.AreEqual(0f, Shader.GetGlobalFloat(Rev6Son.GrainId));
                Assert.IsTrue(Rev6Son.Current.IsIdentity);
            }
            finally { Rev6Son.Apply(before); }
        }

        [Test]
        public void Rev6Son_Shader_ReadsGlobalsAndKeepsPackageMath()
        {
            Assert.IsNotNull(Shader.Find("Rev6/Son"), "shader Rev6/Son derlenmiş olmalı");
            string ours = File.ReadAllText(Rev6Ek4Assets.ShaderPath);
            StringAssert.DoesNotContain("Properties", ours, "değerler malzemede saklanmaz (global özellik)");
            foreach (var name in new[] { "_Rev6Son_K", "_Rev6Son_CA", "_Rev6Son_Lift", "_Rev6Son_EdgeBlur", "_Rev6Son_Vig", "_Rev6Son_Grain", "_Rev6Son_Seed" })
                StringAssert.Contains(name, ours);
            string package = Path.Combine(Rev6Paths.Ek4Package, "unity/Rev6Son.shader");
            if (!File.Exists(package)) Assert.Ignore("Ek 4 paketi yok: " + package);
            // Hesap birebir: Frag gövdesi paketteki shader'la aynı; tek bilinçli fark vinyetin canvas y yönü (pc = (x, H − y))
            string Body(string s) => string.Join("\n", s.Substring(s.IndexOf("float3 SrcSRGB")).Split('\n')
                .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//") && !l.StartsWith("float2 pc =")).Select(l => l.Replace("RadialT(pc,", "RadialT(p,")));
            Assert.AreEqual(Body(File.ReadAllText(package)), Body(ours), "shader hesabı paketten ayrılmamalı (vinyetin y yönü dışında)");
            StringAssert.Contains("float2 pc = float2(p.x, res.y - p.y);", ours, "vinyet canvas koordinatında (y aşağı)");
        }

        /// <summary>
        /// PC_RPAsset'in her renderer'ı (E1 5a: menü renderer'ı da; Ek 4 · E2 4a: oda renderer'ı <c>PC_Renderer_Oda</c>, indeks 2) tek bir
        /// Rev6Son geçişi taşır.
        /// </summary>
        [Test]
        public void Renderer_HasRev6SonFeature_AfterPostProcessing()
        {
            var renderers = Rev6Ek4Assets.PipelineRenderers();
            Assert.IsNotEmpty(renderers, Rev6Ek4Assets.PipelineAssetPath + " renderer listesi");
            Assert.AreEqual(Rev6Ek4Assets.RendererPath, AssetDatabase.GetAssetPath(renderers[0]), "varsayılan renderer (indeks 0)");
            Assert.Contains("Assets/Settings/PC_Renderer_Oda.asset", renderers.Select(AssetDatabase.GetAssetPath).ToList(), "oda renderer'ı listede (E2 4a)");
            foreach (var data in renderers)
            {
                string at = AssetDatabase.GetAssetPath(data);
                var features = data.rendererFeatures.Where(f => f != null && f.name == Rev6Ek4Assets.FeatureName).ToList();
                Assert.AreEqual(1, features.Count, at + ": tek Rev6Son geçişi");
                var f = features[0] as Rev6SonFeature;
                Assert.IsNotNull(f, at + ": geçiş Rev6SonFeature türünde (yalnız sürücülü kamerada koşar)");
                Assert.IsTrue(f.isActive, at);
                Assert.AreEqual(FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing, f.injectionPoint, at);
                Assert.AreEqual(ScriptableRenderPassInput.Color, f.requirements, at);
                Assert.IsTrue(f.fetchColorBuffer, at);
                Assert.IsNotNull(f.passMaterial, at);
                Assert.AreEqual("Rev6/Son", f.passMaterial.shader.name, at);
                var so = new SerializedObject(data);
                Assert.AreEqual(so.FindProperty("m_RendererFeatures").arraySize, so.FindProperty("m_RendererFeatureMap").arraySize, at + ": özellik listesi ve kimlik haritası aynı boyda");
            }
            Assert.IsFalse(Rev6SonDriver.Drives(null));
            Assert.IsFalse(Rev6SonDriver.TryGet(null, out _));
        }

        [Test]
        public void Imported_CookiesEnvAndSkyboxes()
        {
            var cookies = Directory.GetFiles(Rev6Ek4Assets.CookieDir, "cerez_*.png");
            Assert.AreEqual(7, cookies.Length, "yedi spot çerezi");
            foreach (var path in cookies)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                Assert.IsFalse(ti.sRGBTexture, path + " doğrusal");
                Assert.IsFalse(ti.mipmapEnabled, path + " mip yok");
                Assert.AreEqual(TextureWrapMode.Clamp, ti.wrapMode, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression, path);
            }
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.EnvHdrPath);
            Assert.IsNotNull(hdr);
            Assert.AreEqual(1024, hdr.width);
            Assert.AreEqual(512, hdr.height);
            Assert.AreEqual(TextureFormat.RGBAHalf, hdr.format, "HDR sıkıştırmasız");
            CollectionAssert.AreEquivalent(new[] { 0f, 90f, 270f }, Rev6Ek4Assets.SkyboxRotations, "dönüşler: DeskGame/Baskin 0, Giris 90 (K21), PROMPT'un 270'i");
            Assert.AreEqual(Rev6Ek4Assets.Skybox90Path, Rev6Ek4Assets.SkyboxPath(90f));
            Assert.AreEqual(Rev6Ek4Assets.Skybox270Path, Rev6Ek4Assets.SkyboxPath(-90f));
            foreach (var rot in Rev6Ek4Assets.SkyboxRotations)
            {
                string path = Rev6Ek4Assets.SkyboxPath(rot);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.AreSame(m, Rev6EnvLighting.SkyboxFor(rot), path);
                Assert.IsNotNull(m, path);
                Assert.AreEqual("Skybox/Panoramic", m.shader.name);
                Assert.AreSame(hdr, m.GetTexture("_MainTex"));
                Assert.AreEqual(rot, m.GetFloat("_Rotation"), 1e-4, path);
                Assert.AreEqual(1f, m.GetFloat("_Mapping"), path + " enlem-boylam");
                Assert.AreEqual(1f, m.GetFloat("_Exposure"), path);
                Assert.AreEqual(128f / 255f, m.GetColor("_Tint").r, 1e-3, path + " #808080");
            }
            var black = AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.BlackOcclusionPath);
            Assert.IsNotNull(black);
            Assert.AreEqual(4, black.width);
        }

        [Test]
        public void EnvK_SetsBlackOcclusion()
        {
            Assert.AreEqual(0.88f, Rev6EnvK.Strength(0.12f), 1e-6, "duvar");
            Assert.AreEqual(0.55f, Rev6EnvK.Strength(0.45f), 1e-6, "galvaniz");
            Assert.AreEqual(0.15f, Rev6EnvK.Strength(0.85f), 1e-6, "krom");
            Assert.AreEqual(0f, Rev6EnvK.Strength(1.6f), "cam: Occlusion yok");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(lit);
            var m = new Material(lit);
            try
            {
                Assert.IsTrue(Rev6EnvK.Apply(m, 0.28f));
                Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.BlackOcclusionPath), m.GetTexture("_OcclusionMap"));
                Assert.AreEqual(0.72f, m.GetFloat("_OcclusionStrength"), 1e-6);
                Assert.IsTrue(m.IsKeywordEnabled("_OCCLUSIONMAP"));
                Assert.AreEqual(0.28f, Rev6EnvK.Read(m), 1e-6);
                Assert.IsFalse(Rev6EnvK.Apply(m, 0.28f), "değişmeyince false");
                Assert.IsTrue(Rev6EnvK.Apply(m, 1.5f));
                Assert.IsNull(m.GetTexture("_OcclusionMap"));
                Assert.IsFalse(m.IsKeywordEnabled("_OCCLUSIONMAP"));
                Assert.AreEqual(1f, Rev6EnvK.Read(m));
            }
            finally { Object.DestroyImmediate(m); }
        }

        /// <summary>
        /// Ortam sondası yönleri doğru (Unity Panoramic eşlemesi, dönüş 0): +y en parlak, −z ikinci; her yön beklenen E/π'nin ±%12'sinde.
        /// ±%7 eşiği üç eksende tutmuyor: Unity'nin ortam sondası L2 SH, bu ortamın parlak lambalarını taşıyamıyor (ACIK_SORULAR Ek4-S15).
        /// </summary>
        [Test]
        public void Ambient_ProbeDirectionsFollowRoomEnvironment()
        {
            // Dönüş eşlemesi (K21): gökyüzü Euler(0, −θ, 0) gibi döner; θ = 90'da menü duvarının normali (Unity +x) HDR'nin −z'sini görür
            Assert.AreEqual("+x", Rev6EnvLighting.SourceKey(Vector3.right, 0));
            Assert.AreEqual("-z", Rev6EnvLighting.SourceKey(Vector3.right, 90));
            Assert.AreEqual("+z", Rev6EnvLighting.SourceKey(Vector3.right, 270));
            Assert.AreEqual("+x", Rev6EnvLighting.SourceKey(Vector3.forward, 90));
            Assert.AreEqual("+y", Rev6EnvLighting.SourceKey(Vector3.up, 90));
            if (!File.Exists(Rev6EnvLighting.IrradiancePath)) Assert.Ignore("Ek 4 paketi yok");
            var rows = Rev6EnvLighting.AmbientCheck();
            Assert.AreEqual(6, rows.Count);
            foreach (var r in rows) Assert.That(r.Ratio, Is.InRange(0.88f, 1.12f), r.Key + " " + r.Measured + " / " + r.Expected);
            var byKey = rows.ToDictionary(r => r.Key);
            Assert.Greater(byKey["+y"].Measured, byKey["-z"].Measured);
            Assert.Greater(byKey["-z"].Measured, byKey["+x"].Measured);
            Assert.Greater(byKey["+x"].Measured, byKey["-x"].Measured);
        }

        /// <summary>
        /// Kare çekicinin ölçüm tabanı (Ek 4 · E1 adım 8; Play'de ScreenCapture ile doğrulandı): arayüz ön çarpımlı ve doğrusal uzayda
        /// birleşir (UI/Default ve TMP SDF: Blend One OneMinusSrcAlpha), eski √a ve gama karışımı değil; sahne ekrandaki ara tamponun
        /// biçiminde (HDR açıkken 8 bit değil) çizilir.
        /// </summary>
        [Test]
        public void Capture_CompositesAndRendersLikeTheScreen()
        {
            Color32 Px(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);
            void Same(Color32 want, Color32 got, string what) =>
                Assert.AreEqual((want.r, want.g, want.b, want.a), (got.r, got.g, got.b, got.a), what);
            // Siyah %50 açık griye: doğrusal 0,5776 × 0,498 → sRGB 146 (eski √a gama: 58)
            Same(Px(146, 146, 146), Corrigible.EditorTools.CorrigibleDebug.Over(Px(0, 0, 0, 128), Px(200, 200, 200)), "siyah %50");
            // Beyaz %50 siyaha: ön çarpımlı renk dokuda zaten 188 (doğrusal 0,502)
            Same(Px(188, 188, 188), Corrigible.EditorTools.CorrigibleDebug.Over(Px(188, 188, 188, 128), Px(0, 0, 0)), "beyaz %50");
            Same(Px(5, 5, 5), Corrigible.EditorTools.CorrigibleDebug.Over(Px(5, 5, 5), Px(90, 90, 90)), "opak");
            Same(Px(9, 9, 9), Corrigible.EditorTools.CorrigibleDebug.Over(Px(0, 0, 0, 0), Px(9, 9, 9)), "boş");

            var cam = new GameObject("E1 8 kamera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            try
            {
                cam.enabled = false;
                cam.allowHDR = false;
                Assert.AreEqual(SystemInfo.GetGraphicsFormat(UnityEngine.Experimental.Rendering.DefaultFormat.LDR),
                    Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam), "HDR kapalı");
                cam.allowHDR = true;
                var asset = UniversalRenderPipeline.asset;
                Assert.IsNotNull(asset, "URP varlığı yok");
                if (asset.supportsHDR)
                    Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsHDRFormat(Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam)) ||
                                  Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam) == UnityEngine.Experimental.Rendering.GraphicsFormat.B10G11R11_UFloatPack32,
                        "HDR açıkken kare dokusu 8 bit kalmamalı: " + Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam));
            }
            finally { Object.DestroyImmediate(cam.gameObject); }
        }

        /// <summary>Kare zinciri Rev3 setini yalıtır: kareler ve dil ölçümleri Temp'e gider, Revizyon 3 kanıtı yazılmaz (inceleme bulgusu, 29 Kasım 2026).</summary>
        [Test]
        public void CaptureChain_IsolatesRev3Evidence()
        {
            Assert.IsFalse(Rev3CaptureSet.Isolated);
            Assert.IsTrue(Rev6Paths.IsProtected(Rev3CaptureSet.OutDir), "yalıtım yokken Rev3 kanıt klasörü");
            try
            {
                Rev3CaptureSet.Isolate(Rev6Ek4Capture.RawDir);
                Assert.AreEqual(Rev6Ek4Capture.RawDir, Rev3CaptureSet.OutDir);
                Assert.AreEqual(Rev6Ek4Capture.RawDir, SiginakTextScan.IsolatedDir);
                Assert.IsFalse(Rev6Paths.IsProtected(Rev3CaptureSet.OutDir));
                StringAssert.StartsWith("Temp/", Rev6Ek4Capture.RawDir);
            }
            finally { Rev3CaptureSet.Isolate(null); }
            Assert.IsNull(SiginakTextScan.IsolatedDir);
            Assert.AreEqual(Rev3CaptureSet.DefaultOutDir, Rev3CaptureSet.OutDir);
        }

        [Test]
        public void CaptureChain_CardTable()
        {
            if (!Directory.Exists(Path.Combine(Rev6Paths.Ek4Package, "hedef"))) Assert.Ignore("Ek 4 paketi yok");
            var cards = Rev6Ek4Capture.Cards().ToDictionary(c => c.Card);
            foreach (var target in Directory.GetFiles(Path.Combine(Rev6Paths.Ek4Package, "hedef"), "*.png").Select(Path.GetFileNameWithoutExtension))
            {
                if (target == "M3") continue;
                Assert.IsTrue(cards.ContainsKey(target), "kartın kaynağı yok: " + target);
            }
            foreach (var seq in new[] { "M3-1", "M3-2", "M3-3", "M3-4" }) Assert.IsTrue(cards.ContainsKey(seq), seq);
            Assert.AreEqual("M3b", cards["M3-2"].Shot);
            Assert.AreEqual("M3", cards["M3-2"].Step, "M3b, M3 adımının karesi");
            // Ek 4 · E2 adım 0b (K5): M3-4 artık K1a'nın kopyası değil, M3 adımının dördüncü karesi (DeskGame'in kısa dönüşü)
            Assert.AreEqual("M3", cards["M3-4"].Step, "M3-4, M3 adımının karesi");
            Assert.AreEqual("M3d", cards["M3-4"].Shot);
            Assert.IsTrue(cards["Baskin-ortamlari"].Kit);
            // Ek 4 · E5 adım B1: baskın kartları R01–R10 senaryo adımlarında (S01–S10, Rev6Ek4RaidScenes); eksik kart kalmadı
            for (int n = 1; n <= 10; n++)
            {
                string card = "R" + n.ToString("00"), step = "S" + n.ToString("00");
                Assert.IsFalse(cards[card].Missing, card);
                Assert.AreEqual(step, cards[card].Step, card);
                Assert.AreEqual(step, cards[card].Shot, card);
                Assert.AreEqual("tr", cards[card].Lang, card);
            }
            Assert.AreEqual("S02", cards["R02-EN"].Step);
            Assert.AreEqual("en", cards["R02-EN"].Lang);
            Assert.AreEqual(0, cards.Values.Count(c => c.Missing), "eksik kart yok: " + string.Join(", ", cards.Values.Where(c => c.Missing).Select(c => c.Card)));
            Assert.AreEqual("en", cards["M0-EN"].Lang);
            // Ek 4 · E2 adım 0b (K2, K4): K1 ve K1-EN tasarımın durumu (K1e), K1-rehber rehberin counters adımı (K1r)
            Assert.AreEqual("K1e", cards["K1"].Step);
            Assert.AreEqual("K1e", cards["K1-EN"].Step);
            Assert.AreEqual("en", cards["K1-EN"].Lang);
            Assert.IsFalse(cards["K1-rehber"].Missing, "K1-rehber çekilebilir");
            Assert.AreEqual("K1r", cards["K1-rehber"].Step);
            // Ek 4 · E3 adım 0b (K59): kâğıt ve istasyon kartları yeni fikstür adımlarına; Rev3 adımları (K3b, K4j, S6, A1, ER1, O1, FR1) yerinde
            var e3 = new Dictionary<string, string>
            {
                ["K23"] = "K3t", ["K23-EN"] = "K3t", ["K4"] = "K4t", ["K6"] = "S6t", ["K8A"] = "A1t", ["K8R"] = "ER2", ["OP"] = "O1t", ["FIN"] = "FR3",
            };
            foreach (var kv in e3) Assert.AreEqual(kv.Value, cards[kv.Key].Step, kv.Key);
            Assert.AreEqual("en", cards["K23-EN"].Lang);
            // Extra: hedefi olmayan ölçüm ve bilgi kareleri; FIN-sicil FR3'ün ikinci karesi (FR3s)
            foreach (var (card, step, shot) in new[] { ("K1i", "K1i", "K1i"), ("ER1k", "ER1k", "ER1k"), ("S6r", "S6r", "S6r"), ("FIN-sicil", "FR3", "FR3s"), ("K1r-EN", "K1r", "K1r"),
                         ("K5a", "C1", "C1"), ("K5a-baskin", "C3", "C3") })
            {
                Assert.IsTrue(cards.ContainsKey(card), card);
                Assert.AreEqual(step, cards[card].Step, card);
                Assert.AreEqual(shot, cards[card].Shot, card);
            }
            // Ek 4 · E3 1d düzeltmesi: K1r-EN, K1-rehber'in EN eşi
            Assert.AreEqual("en", cards["K1r-EN"].Lang);
            // Ek 4 · E4 adım 0b: K9 ve KLS kendi fikstür adımlarında; son şalterin bilgi kareleri ve E4 tabanının bilgi kareleri Extra'da
            Assert.AreEqual("K9t", cards["K9"].Step);
            Assert.AreEqual("KLSt", cards["KLS"].Step);
            foreach (var (card, step, lang) in new[] { ("KLSa", "KLSa", "tr"), ("KLSa-EN", "KLSa", "en"), ("KLSp", "KLSp", "tr"), ("K1a", "K1a", "tr"),
                         ("K3a", "K3a", "tr"), ("K4m", "K4m", "tr"), ("K4n", "K4n", "tr") })
            {
                Assert.IsTrue(cards.ContainsKey(card), card);
                Assert.AreEqual(step, cards[card].Step, card);
                Assert.AreEqual(step, cards[card].Shot, card);
                Assert.AreEqual(lang, cards[card].Lang, card);
            }
            var steps = new HashSet<string>(Rev3CaptureSet.Sessions().Split('\n')
                .SelectMany(line => line.Substring(line.IndexOf(':') + 1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries)));
            foreach (var c in cards.Values.Where(c => c.Step != null)) Assert.IsTrue(steps.Contains(c.Step), c.Card + ": adım " + c.Step);
            foreach (var old in new[] { "K3b", "K4j", "S6", "A1", "ER1", "O1", "O2", "FR1", "D3", "D4", "AR3" }) Assert.IsTrue(steps.Contains(old), "Rev3 adımı yerinde: " + old);
        }

        /// <summary>
        /// Ek5-A8b: Ek 5'in çağrı yolunun kart listesi (<see cref="Rev6Ek4Capture.Cards"/> Ek 5 paketiyle): paketin hedef/ kartlarının her biri
        /// listede; R01–R10 ve R02-EN aynı senaryo adımlarıyla (S01–S10), Ek 4'ün ölçüm kareleri (Extra) yok. Ek 4 listesi değişmez.
        /// </summary>
        [Test]
        public void CaptureChain_Ek5CardList_FromTheEk5Package()
        {
            string hedef = Path.Combine(Rev6Paths.Ek5Package, "hedef");
            if (!Directory.Exists(hedef)) Assert.Ignore("Ek 5 paketi yok");
            var cards = Rev6Ek4Capture.Cards(Rev6Paths.Ek5Package).ToDictionary(c => c.Card);
            var targets = Directory.GetFiles(hedef, "*.png").Select(Path.GetFileNameWithoutExtension).ToList();
            CollectionAssert.AreEquivalent(targets, cards.Keys, "Ek 5 listesi paketin hedef/'i");
            for (int n = 1; n <= 10; n++)
            {
                string card = "R" + n.ToString("00"), step = "S" + n.ToString("00");
                Assert.IsFalse(cards[card].Missing, card);
                Assert.AreEqual(step, cards[card].Step, card);
                Assert.AreEqual(step, cards[card].Shot, card);
                Assert.AreEqual("tr", cards[card].Lang, card);
            }
            Assert.AreEqual("S02", cards["R02-EN"].Step);
            Assert.AreEqual("en", cards["R02-EN"].Lang);
            foreach (var extra in new[] { "M3-1", "K1i", "K5a", "KLSa" }) Assert.IsFalse(cards.ContainsKey(extra), extra);
            Assert.IsTrue(Rev6Ek4Capture.Cards().Any(c => c.Card == "M3-4"), "Ek 4 listesi Extra'yla aynı");
            Assert.AreEqual("_3B", Rev6Ek4Capture.HudOffSuffix, "HUD kapalı kare: kart + _3B (Ek5-B7: R02_3B.png)");
        }

        /// <summary>
        /// Ek5-A8b: zincirin durumu Play'e girerken JsonUtility'den geçer (null dizgi "" döner). Çıkış klasörü verilmeyen Ek 4 çağrısında
        /// kare kartın kendi klasörüne gider (proje köküne değil); Ek 5 çağrısının klasörü ve HUD kapalı kare adı dönüşten sonra da aynı.
        /// Zincirin özel durumu yansımayla kurulur ve test sonunda eski değerine döner (koşu sürüyorsa test atlanır).
        /// </summary>
        [Test]
        public void CaptureChain_FramePath_SurvivesTheStateRoundTrip()
        {
            if (Rev6Ek4Capture.Running) Assert.Ignore("kare zinciri koşuyor");
            const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic;
            var stateType = typeof(Rev6Ek4Capture).GetNestedType("State", BindingFlags.NonPublic);
            var stateField = typeof(Rev6Ek4Capture).GetField("state", Any);
            var framePath = typeof(Rev6Ek4Capture).GetMethod("FramePath", Any);
            Assert.IsNotNull(stateType); Assert.IsNotNull(stateField); Assert.IsNotNull(framePath);
            object previous = stateField.GetValue(null);
            object RoundTrip(string outDir, string package, bool hud)
            {
                var s = System.Activator.CreateInstance(stateType, true);
                stateType.GetField("outDir").SetValue(s, outDir);
                stateType.GetField("package").SetValue(s, package);
                stateType.GetField("hud").SetValue(s, hud);
                return JsonUtility.FromJson(JsonUtility.ToJson(s), stateType);
            }
            string Frame(string card, string ext = ".png") => ((string)framePath.Invoke(null, new object[] { card, ext })).Replace('\\', '/');
            try
            {
                stateField.SetValue(null, RoundTrip(null, null, true));
                Assert.AreEqual(Rev6Paths.Ek5FramesDir + "/R05.png", Frame("R05"), "Ek 4 çağrısı, klasörsüz: R kartı Ek 5'inkine");
                Assert.AreEqual(Rev6Paths.Ek4FramesDir + "/K1.png", Frame("K1"), "Ek 4 çağrısı, klasörsüz: K1 Ek 4'ünkine");
                Assert.AreEqual(Rev6Paths.Ek4FramesDir + "/K11_kagitlar.json", Frame("K11", "_kagitlar.json"));

                stateField.SetValue(null, RoundTrip(Rev6Paths.Ek5FramesDir, Rev6Paths.Ek5Package, false));
                Assert.AreEqual(Rev6Paths.Ek5FramesDir + "/R02_3B.png", Frame("R02"), "Ek 5, HUD kapalı: R02_3B.png (Ek5-B7)");
                Assert.AreEqual(Rev6Paths.Ek5FramesDir + "/K4_3B.png", Frame("K4"));

                stateField.SetValue(null, RoundTrip("Temp/ek5/Ek5-B7/1", Rev6Paths.Ek5Package, true));
                Assert.AreEqual("Temp/ek5/Ek5-B7/1/R02.png", Frame("R02"), "ara tur klasörü");
            }
            finally { stateField.SetValue(null, previous); }
        }

        /// <summary>
        /// Ek5-A8b · "hud: off" (<see cref="Rev6Ek4Capture.WithHud{T}"/>): çekim boyunca açık sahnedeki etkin ekran üstü tuvaller (kök ve iç
        /// içe) kapanır; kapalı olan, kameraya bağlı ve dünya tuvallerine dokunulmaz; çekimden sonra ve çekim atsa da hepsi eski hâline döner. HUD açıkken
        /// hiçbir şey değişmez. Play gerekmez (boş sahnede geçici nesneler).
        /// </summary>
        [Test]
        public void CaptureChain_HudOff_HidesOverlaysDuringTheShot_AndRestoresEvenOnFailure()
        {
            var made = new List<GameObject>();
            Canvas Make(string name, RenderMode mode, bool enabled, Transform parent = null)
            {
                var go = new GameObject("Ek5-A8b " + name);
                made.Add(go);
                if (parent != null) go.transform.SetParent(parent, false);
                var c = go.AddComponent<Canvas>();
                c.renderMode = mode;
                c.enabled = enabled;
                return c;
            }
            try
            {
                var hud = Make("hud", RenderMode.ScreenSpaceOverlay, true);
                var panel = Make("panel", RenderMode.ScreenSpaceOverlay, true);
                var off = Make("off", RenderMode.ScreenSpaceOverlay, false);
                // Kameraya bağlı tuval kamerasız kalırsa Unity onu ekran üstü sayar (renderMode Overlay döner): kamerası verilir
                var camBound = Make("camera", RenderMode.ScreenSpaceCamera, true);
                var boundCam = new GameObject("Ek5-A8b tuval kamerası");
                made.Add(boundCam);
                camBound.worldCamera = boundCam.AddComponent<Camera>();
                Assert.AreEqual(RenderMode.ScreenSpaceCamera, camBound.renderMode);
                var world = Make("world", RenderMode.WorldSpace, true);
                var nested = Make("nested", RenderMode.ScreenSpaceOverlay, true, hud.transform);
                var all = new[] { hud, panel, off, camBound, world, nested };
                bool[] Snapshot() => all.Select(c => c.enabled).ToArray();
                var before = Snapshot();

                bool[] during = null;
                Assert.AreEqual(7, Rev6Ek4Capture.WithHud(false, () => { during = Snapshot(); return 7; }));
                CollectionAssert.AreEqual(new[] { false, false, false, true, true, false }, during, "kapalı: etkin ekran üstü tuvaller (iç içe olan dahil)");
                CollectionAssert.AreEqual(before, Snapshot(), "çekimden sonra geri açıldı");

                Assert.Throws<System.InvalidOperationException>(() => Rev6Ek4Capture.WithHud<int>(false, () => throw new System.InvalidOperationException("çekim düştü")));
                CollectionAssert.AreEqual(before, Snapshot(), "çekim atsa da geri açıldı");

                Rev6Ek4Capture.WithHud(true, () => { during = Snapshot(); return 0; });
                CollectionAssert.AreEqual(before, during, "HUD açık: dokunulmaz");

                var hidden = Rev6Ek4Capture.HideOverlays();
                CollectionAssert.IsSubsetOf(new[] { hud, panel, nested }, hidden);
                CollectionAssert.DoesNotContain(hidden, off);
                CollectionAssert.DoesNotContain(hidden, camBound);
                CollectionAssert.DoesNotContain(hidden, world);
                Object.DestroyImmediate(panel.gameObject);
                Assert.GreaterOrEqual(Rev6Ek4Capture.RestoreOverlays(hidden), 1, "yok edilen tuval atlanır");
                Assert.IsTrue(hud.enabled);
                Assert.AreEqual(0, Rev6Ek4Capture.RestoreOverlays(null));
                Assert.Throws<System.ArgumentNullException>(() => Rev6Ek4Capture.WithHud<int>(false, null));
            }
            finally
            {
                foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Ek5-A8b · "hud: off" karede (Play'siz duman): kare çekici (<see cref="Corrigible.EditorTools.CorrigibleDebug.Capture"/>) ekran üstü
        /// tuvali HUD açıkken karenin üstüne koyar, <see cref="Rev6Ek4Capture.WithHud{T}"/> kapalıyken koymaz; tuval sonra yine etkin. Boş
        /// sahnede geçici kamera ve tam ekran kırmızı görüntü; kareler Temp'in altında tek düzeyli kendi klasörüne, test sonunda klasörle
        /// birlikte silinir (Ek5-A8b düzeltmesi: önceki iç içe yol boş üst klasörler bırakıyordu).
        /// </summary>
        [Test]
        public void CaptureChain_HudOff_FrameHasNoOverlay()
        {
            var made = new List<GameObject>();
            string dir = Path.Combine("Temp", "ek5_test_hud_off");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            // Test sahnesinin kendi ana kamerası (varsa) koşu boyunca kapalı: Camera.main geçici kamera olsun; sonra geri açılır
            var others = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.enabled && c.CompareTag("MainCamera")).ToList();
            try
            {
                foreach (var c in others) c.enabled = false;
                var camGo = new GameObject("Ek5-A8b kamera") { tag = "MainCamera" };
                made.Add(camGo);
                var cam = camGo.AddComponent<Camera>();
                Assert.AreSame(cam, Camera.main, "geçici kamera ana kamera");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 0;
                var canvasGo = new GameObject("Ek5-A8b HUD");
                made.Add(canvasGo);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var img = new GameObject("kırmızı").AddComponent<UnityEngine.UI.Image>();
                img.transform.SetParent(canvasGo.transform, false);
                img.color = Color.red;
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                Directory.CreateDirectory(dir);

                Color32 Center(string path)
                {
                    var tex = new Texture2D(2, 2);
                    try
                    {
                        Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)), path);
                        return tex.GetPixel(tex.width / 2, tex.height / 2);
                    }
                    finally { Object.DestroyImmediate(tex); }
                }
                string on = Rev6Ek4Capture.WithHud(true, () => Corrigible.EditorTools.CorrigibleDebug.Capture(dir + "/hud_acik.png", 64, 36));
                string off = Rev6Ek4Capture.WithHud(false, () => Corrigible.EditorTools.CorrigibleDebug.Capture(dir + "/hud_kapali.png", 64, 36));
                Assert.IsTrue(File.Exists(on), on);
                Assert.IsTrue(File.Exists(off), off);
                var a = Center(on);
                var b = Center(off);
                Assert.IsTrue(a.r > 200 && a.g < 60 && a.b < 60, "HUD açık: kırmızı tuval karede (" + a + ")");
                Assert.IsFalse(b.r > 200 && b.g < 60 && b.b < 60, "HUD kapalı: tuval karede yok (" + b + ")");
                Assert.IsTrue(canvas.enabled, "tuval kareden sonra yine etkin");
            }
            finally
            {
                foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
                foreach (var c in others) if (c != null) c.enabled = true;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// Ek5-A8b düzeltmesi (doğrulayıcının 1. bulgusu): R05'in "Alt basılı" hâli (PROMPT_rev6_ek5 §3.9, states7.js R05 <c>orderBtn: 'held'</c>)
        /// oyunda Ek5-D1a'nın girdisiyle gelir (<c>RaidLabelFocus.ShowAllOrders</c>, <c>RaidHudView.Update</c>'te Alt; eklendi). İkisi de yokken
        /// test geçer; biri varsa kare adımının R05 dalı (<c>Rev3CaptureSet.Scenario</c>, yorumlar sayılmaz) Alt'ı
        /// ya da <c>ShowAllOrders</c>'ı koddan tutmalı ve <c>Rev6CardMap</c>'in R05 notundaki "(bugün yok)" kalkmalı; yoksa test kırılır (devir
        /// yalnız günlükte kalmasın, Ek5-V85).
        /// </summary>
        [Test]
        public void CaptureChain_R05HoldsAlt_OnceEk5D1aAddsTheInput()
        {
            bool focusType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.StartsWith("Corrigible"))
                .SelectMany(a => { try { return a.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); } })
                .Any(t => t.Name == "RaidLabelFocus");
            var altRead = new Regex(@"AltKey\b|\baltKey\b");
            var readers = Directory.GetFiles("Assets/Corrigible", "*.cs", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .Where(p => !p.Contains("/Editor/") && !p.Contains("/Tests/"))
                .Where(p => File.ReadAllLines(p).Any(l => altRead.IsMatch(l.Split(new[] { "//" }, System.StringSplitOptions.None)[0])))
                .ToList();
            if (!focusType && readers.Count == 0)
                Assert.Pass("RaidLabelFocus ve Alt girdisi yok: R05'in Alt'ı Ek5-D1a'nın devri (Ek5-V85)");

            string why = "Ek5-D1a Alt girdisini ekledi (" + (focusType ? "RaidLabelFocus" : string.Join(", ", readers)) + "): ";
            var lines = File.ReadAllLines(CaptureSetSource);
            int start = System.Array.FindIndex(lines, l => l.Trim() == "case \"R05\":");
            Assert.GreaterOrEqual(start, 0, "Scenario'da R05 dalı yok");
            var branch = new List<string>();
            for (int i = start + 1; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("case \"") || t.StartsWith("default:")) break;
                branch.Add(lines[i].Split(new[] { "//" }, System.StringSplitOptions.None)[0]);
            }
            Assert.IsTrue(branch.Any(l => l.Contains("ShowAllOrders") || altRead.IsMatch(l)),
                why + "Rev3CaptureSet.Scenario'nun R05 dalı Alt'ı (ya da ShowAllOrders'ı) kare boyunca tutmalı (PROMPT_rev6_ek5 §3.9, states7.js R05 orderBtn 'held')");
            StringAssert.DoesNotContain("bugün yok", Rev6CardMap.For("R05").Note, why + "Rev6CardMap'in R05 notundaki \"(bugün yok)\" kalkmalı");
        }

        /// <summary>
        /// Ek 4 · E3 adım 0a (K3; E2 §10'un kazası): yalıtımsız <see cref="Rev3CaptureSet.Start"/> açık izin olmadan reddedilir ve denetim
        /// Play denetiminden önce koşar (Edit modda da "Play gerekli" değil, ret); kanıt köküne yalıtılmış çıktı da reddedilir. Kanıt kökleri
        /// Revizyon 3'ünkiler, uygulama_kareleri ve UI_Rev5; Rev6'nın kendi koruması (<see cref="Rev6Paths.Protected"/>) değişmez.
        /// </summary>
        [Test]
        public void CaptureChain_Rev3StartRefusesEvidenceOutput()
        {
            Assert.IsFalse(Rev3CaptureSet.Isolated);
            Assert.IsFalse(EditorApplication.isPlaying);
            StringAssert.StartsWith("reddedildi", Rev3CaptureSet.Start("k1", "tr"), "yalıtımsız: Rev3 kanıtına yazacaktı");
            Assert.AreEqual("Play gerekli", Rev3CaptureSet.Start("k1", "tr", null, allowEvidence: true), "açık izinle koruma geçer, Play denetimi gelir");
            try
            {
                Rev3CaptureSet.Isolate(Rev6Paths.FramesDir);
                StringAssert.StartsWith("reddedildi", Rev3CaptureSet.Start("k1", "tr"), "uygulama_kareleri'ne yalıtım");
                Rev3CaptureSet.Isolate(Rev6Ek4Capture.RawDir);
                Assert.AreEqual("Play gerekli", Rev3CaptureSet.Start("k1", "tr"), "zincirin yalıtım klasörü serbest");
            }
            finally { Rev3CaptureSet.Isolate(null); }
            foreach (var root in new[] { DocsPaths.Root + "/UI_Siginak_Rev3/screens_unity_rev3", DocsPaths.Root + "/UI_Siginak_Rev2/a.png", DocsPaths.Root + "/UI_Siginak/x", Rev6Paths.FramesDir + "/K1.png", DocsPaths.Root + "/UI_Rev5/a.png" })
                Assert.IsTrue(Rev6Paths.IsEvidence(root), root);
            // Ek 4 · E4 adım 0a (test_arac §2.3): Ek 4 paketinin hedef kareleri, çapaları ve sahne notları da kanıt; Ek 4 kareleri ve raporlar değil
            foreach (var root in new[] { Rev6Paths.Ek4Package + "/hedef/K9.png", Rev6Paths.Ek4Package + "/capalar/KLS.json", Rev6Paths.Ek4Package + "/sahne/x.md" })
                Assert.IsTrue(Rev6Paths.IsEvidence(root), root);
            Assert.IsFalse(Rev6Paths.IsEvidence(Rev6Paths.Ek4ReportsDir + "/E4/taban/kareler/K9.png"));
            Assert.IsFalse(Rev6Paths.IsEvidence(Rev6Ek4Capture.RawDir));
            Assert.IsFalse(Rev6Paths.IsEvidence(Rev6Paths.Ek4FramesDir));
            Assert.IsFalse(Rev6Paths.IsEvidence(DocsPaths.Root + "/UI_Rev50/a.png"), "önek benzerliği koruma sayılmaz");
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6Paths.FramesDir), "Rev6Captures'ın kendi çıktısı Guard'dan geçer");
        }

        /// <summary>Ek 4 · E3 adım 0b (§18 C12): Ek 4'ün fikstür adımları rehbersiz (<c>Done</c>) koşar; K1r k1'in sonu, Rev3'ün k1 dışı adımları dokunmaz.</summary>
        [Test]
        public void CaptureChain_Ek4StepsRunWithoutTheTutorial()
        {
            foreach (var id in new[] { "K3t", "K4t", "S6t", "S6r", "ER2", "ER1k", "FR3", "K1i", "A1t", "O1t", "K9t", "KLSt", "KLSa", "KLSp" })
                Assert.AreEqual(Rev3CaptureSet.TutorialPrefsScope.Mode.Done, Rev3CaptureSet.PrefsOf(id), id);
            // Ek 4 · E4 adım 0b: dört adım k6 oturumunda, FR3'ten sonra; ses ve dil tercihlerini yalnız K9t sabitler
            var k6 = Rev3CaptureSet.Sessions().Split('\n').Single(l => l.StartsWith("k6:")).Substring(3).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (var id in new[] { "K9t", "KLSt", "KLSa", "KLSp" }) Assert.Greater(k6.IndexOf(id), k6.IndexOf("FR3"), id);
            Assert.AreEqual(true, Rev3CaptureSet.PinsAudio("K9t"));
            foreach (var id in new[] { "KLSt", "K9a", "K1e" }) Assert.AreEqual(false, Rev3CaptureSet.PinsAudio(id), id);
            Assert.AreEqual(Rev3CaptureSet.TutorialPrefsScope.Mode.Fresh, Rev3CaptureSet.PrefsOf("K1r"));
            Assert.AreEqual(Rev3CaptureSet.TutorialPrefsScope.Mode.Keep, Rev3CaptureSet.PrefsOf("K4j"), "Rev3 adımının anlamı değişmez");
            Assert.AreEqual(Rev3CaptureSet.TutorialPrefsScope.Mode.Keep, Rev3CaptureSet.PrefsOf("ER1"));
            Assert.IsNull(Rev3CaptureSet.PrefsOf("yok"));
            var k1 = Rev3CaptureSet.Sessions().Split('\n').Single(l => l.StartsWith("k1:")).Substring(3).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            Assert.AreEqual("K1r", k1.Last(), "K1r k1 oturumunun en sonunda");
            Assert.Less(k1.IndexOf("K3t"), k1.IndexOf("K1r"));
            Assert.Less(k1.IndexOf("K1i"), k1.IndexOf("K1r"));
            var raid = Rev3CaptureSet.Sessions().Split('\n').Single(l => l.StartsWith("raid:")).Substring(5).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            Assert.AreEqual("Z1r", raid.Last(), "Z1r raid oturumunun en sonunda");
            CollectionAssert.Contains(raid, "O1t");
            // Ek 4 · E5 adım B1: baskın senaryo adımları raid oturumunda, Z1r'den önce; rehber notlu adımlar taze rehberle, öbürleri rehbersiz.
            // Ek5-A8b (kural değişti, Ek 5 states7.js :89–94 R06 rehber notu, :96–100 R07 notsuz): YÜK ilk kez notu R06'da, R07'de rehber yok → rehberli S01 ve S06 (Ek 4'te S07)
            for (int n = 1; n <= 10; n++)
            {
                string id = "S" + n.ToString("00");
                Assert.Less(raid.IndexOf(id), raid.IndexOf("Z1r"), id);
                Assert.GreaterOrEqual(raid.IndexOf(id), 0, id);
                Assert.AreEqual(n == 1 || n == 6 ? Rev3CaptureSet.TutorialPrefsScope.Mode.Fresh : Rev3CaptureSet.TutorialPrefsScope.Mode.Done, Rev3CaptureSet.PrefsOf(id), id);
            }
            Assert.AreEqual(Rev3CaptureSet.TutorialPrefsScope.Mode.Fresh, Rev3CaptureSet.PrefsOf("Z1r"));
        }

        /// <summary>Ek 4 · E3 adım 0 düzeltmesi (plan 0b, S6t'nin denetimi): V014 fikstürünün biçimi tasarımın satır yapısını verir (SAHA,
        /// ÜRETİM, MUTFAK, GÖZETİM, BOŞTA; SAHA ayrıntısı tek satır; İYİLEŞME iki; KAPI, ERZAK, İFŞA). Play'deki adım yüzü de sınar.</summary>
        [Test]
        public void CaptureChain_S6tSlipHasTheDesignRows()
        {
            Assert.IsNull(Rev3CaptureSet.SlipRowsProblem(HandoverSlipFormat.Format(HandoverSlipFixtures.V014())));
            Assert.IsNotNull(Rev3CaptureSet.SlipRowsProblem(HandoverSlipFormat.Format(HandoverSlipFixtures.V001())), "denetim başka yapıyı geçirmez");
            // Ek5-F5 (Ek5-S91 (a)): tek odalı kanadın tek paftası var, satır yine "kapanışta PAFTA … çıkar" biçiminde
            foreach (var f in new[] { HandoverSlipFixtures.V014(), HandoverSlipFixtures.Worst() })
            {
                Assert.AreEqual(1, f.watchSheet, f.receiptId + ": oyunun çizebildiği pafta");
                Assert.AreEqual(Corrigible.Core.Loc.F("kapanışta PAFTA {0} çıkar", 1), HandoverSlipFormat.WatchLine(f), f.receiptId);
            }
        }

        /// <summary>
        /// Ek 4 · E2 adım 0b (K4, K52): kare zincirinin rehber kapsamı altı anahtarı koşu başındaki hâline döndürür (var mı, tür, değer);
        /// k1 oturumu rehbersiz, K1r taze rehberle, öbür oturumlar dokunmaz; K1e ve K1r k1 oturumunda, K1r en sonda.
        /// </summary>
        [Test]
        public void CaptureChain_TutorialPrefsScope_RestoresTheSixKeys()
        {
            CollectionAssert.AreEquivalent(new[]
            {
                SiginakTutorial.DoneKey, SiginakTutorial.PlanningDoneKey, SiginakTutorial.PlanningSeedKey, SiginakTutorial.PlanningStepKey,
                SiginakTutorial.PlanningStepIdKey, SiginakTutorial.FirstNotesKey,
            }, Rev3CaptureSet.TutorialPrefsScope.Keys);
            string before = Rev3CaptureSet.TutorialPrefsScope.Describe();
            var scope = new Rev3CaptureSet.TutorialPrefsScope();
            try
            {
                Assert.AreEqual(before, scope.Before);
                scope.Apply(Rev3CaptureSet.TutorialPrefsScope.Mode.Fresh);
                Assert.AreEqual(0, PlayerPrefs.GetInt(SiginakTutorial.PlanningDoneKey, -1), "taze rehber");
                Assert.IsFalse(PlayerPrefs.HasKey(SiginakTutorial.PlanningStepKey));
                // Rehber ilerlerken yazdıkları (SiginakTutorial.SaveProgress) da geri alınmalı
                PlayerPrefs.SetString(SiginakTutorial.PlanningSeedKey, "79");
                PlayerPrefs.SetInt(SiginakTutorial.PlanningStepKey, 1);
                PlayerPrefs.SetString(SiginakTutorial.PlanningStepIdKey, "counters");
                PlayerPrefs.SetString(SiginakTutorial.FirstNotesKey, "");
                scope.Restore();
                Assert.AreEqual(before, Rev3CaptureSet.TutorialPrefsScope.Describe(), "Fresh sonrası geri yükleme");
                scope.Apply(Rev3CaptureSet.TutorialPrefsScope.Mode.Done);
                Assert.AreEqual(1, PlayerPrefs.GetInt(SiginakTutorial.PlanningDoneKey, -1), "rehbersiz");
                scope.Restore();
                Assert.AreEqual(before, Rev3CaptureSet.TutorialPrefsScope.Describe(), "Done sonrası geri yükleme");
            }
            finally { scope.Restore(); }
            Assert.AreEqual(before, Rev3CaptureSet.TutorialPrefsScope.Describe());
            var k1 = Rev3CaptureSet.Sessions().Split('\n').Single(l => l.StartsWith("k1:")).Substring(3).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            CollectionAssert.Contains(k1, "K1e");
            Assert.AreEqual("K1r", k1.Last(), "K1r k1 oturumunun en sonunda (rehber açık kalır)");
            var menu = Rev3CaptureSet.Sessions().Split('\n').Single(l => l.StartsWith("menu:"));
            StringAssert.DoesNotContain("M3d", menu, "M3d ayrı adım değil, M3 adımının karesi");
        }

        // ---------------------------------------------------------------- Ek 4 · E4 adım 0a–0b

        const string CaptureSetSource = "Assets/Corrigible/Desk/Scripts/Editor/Siginak/Rev3CaptureSet.cs";

        /// <summary>
        /// Ek 4 · E4 adım 0a (test_arac §2.1): <c>Capture</c>'ın imzası <c>keepHover</c> taşır (varsayılan false); <c>ParkMouse</c> Play dışında
        /// hiçbir şey yapmaz; <c>keepHover: true</c> yalnız etiketi bilerek açan adımlarda (kaynak taraması: beyaz liste on bir ad, ForceTag ve
        /// Sweep yalnız tarar) ve hover gösteren dokuz adımın hepsinde; <c>PhysicsOff()</c>'un her çağrısının yanında <c>ParkMouse()</c>.
        /// </summary>
        [Test]
        public void Capture_ParksMouse_UnlessKeepHover()
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var captures = typeof(Rev3CaptureSet).GetMethods(Any).Where(m => m.Name == "Capture").ToList();
            Assert.AreEqual(1, captures.Count, "tek Capture");
            var keep = captures[0].GetParameters().SingleOrDefault(p => p.Name == "keepHover");
            Assert.IsNotNull(keep, "Capture keepHover taşımalı");
            Assert.AreEqual(typeof(bool), keep.ParameterType);
            Assert.IsTrue(keep.HasDefaultValue && Equals(keep.DefaultValue, false), "varsayılan: imleç park, etiketler kapalı");
            Assert.AreEqual(new Vector2(-4000f, -4000f), Rev3CaptureSet.ParkedMouse);

            var park = typeof(Rev3CaptureSet).GetMethod("ParkMouse", Any);
            Assert.IsNotNull(park, "ParkMouse yok");
            Assert.IsFalse(Application.isPlaying);
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var before = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            park.Invoke(null, null);
            if (mouse != null) Assert.AreEqual(before, mouse.position.ReadValue(), "Edit modda fare değişmez");

            var lines = File.ReadAllLines(CaptureSetSource);
            // Ek 4 · E5 adım B1: Scenario (R02, R03 ve R07 üzerine gelme kartını gösterir)
            var whitelist = new HashSet<string> { "ForceTag", "A7", "H1", "Sweep", "Z9", "M2", "Ms", "K3a", "K4m", "K4n", "KLSt", "Scenario" };
            var method = new Regex(@"^\s*(?:public |internal |private )?static \S+ (\w+)\(");
            var withKeep = new HashSet<string>();
            string current = null;
            int physics = 0, parked = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var m = method.Match(lines[i]);
                if (m.Success) current = m.Groups[1].Value;
                if (lines[i].Contains("keepHover: true"))
                {
                    Assert.IsTrue(current != null && whitelist.Contains(current), "keepHover beyaz listede olmayan yerde: " + current + " (satır " + (i + 1) + ")");
                    withKeep.Add(current);
                }
                if (Regex.IsMatch(lines[i], @"^\s*PhysicsOff\(\);"))
                {
                    physics++;
                    if (i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"^\s*ParkMouse\(\);")) parked++;
                    else Assert.Fail("PhysicsOff'un yanında ParkMouse yok (satır " + (i + 1) + ", " + current + ")");
                }
            }
            CollectionAssert.IsSubsetOf(new[] { "M2", "Ms", "K3a", "K4m", "K4n", "A7", "H1", "Z9", "KLSt" }, withKeep, "hover gösteren adımlar etiketi korur");
            Assert.AreEqual(4, physics, "PhysicsOff'un dört çağrısı (Fresh, LoadDesk, ContinueFrom, M3dShot)");
            Assert.AreEqual(physics, parked);
        }

        /// <summary>
        /// Ek 4 · E4 adım 0 düzeltmesi (denetimin bulguları; kaynak taraması): K3a kendi fikstürüyle (<c>Fresh</c>) başlar, sanal girişi
        /// bölgenin abone olunan yüzeyine (<c>LiberationRegionMarks.Hit</c>) gönderir, vurguyu kareden önce sınar ve sırasız
        /// <c>FindObjectsByType&lt;RegionMeshGraphic&gt;</c> kullanmaz (bölgenin dört yüzeyi aynı kimliği taşır, yalnız Hit'e abone olunur);
        /// D3, D4, K4m ve K4n kareden önce oturmuş oda ışığını bekler (ampulün rastgele kırpışması K8-yeşil'i 2 856 px karartıyordu).
        /// </summary>
        [Test]
        public void CaptureChain_K3aHitsTheSubscribedSurface_AndLampCardsWaitForSteadyRoom()
        {
            var lines = File.ReadAllLines(CaptureSetSource);
            var method = new Regex(@"^\s*(?:public |internal |private )?static \S+ (\w+)\(");
            var bodies = new Dictionary<string, List<string>>();
            string current = null;
            foreach (var line in lines)
            {
                var m = method.Match(line);
                if (m.Success) { current = m.Groups[1].Value; bodies[current] = new List<string>(); }
                if (current != null) bodies[current].Add(line);
            }
            string Body(string name)
            {
                Assert.IsTrue(bodies.ContainsKey(name), name + " yok");
                return string.Join("\n", bodies[name]);
            }
            string k3a = Body("K3a");
            StringAssert.Contains("yield return Fresh();", k3a, "K3a kendi fikstürü (taze 1. gün)");
            StringAssert.Contains(".Hit;", k3a, "K3a girişi abone olunan Hit yüzeyine");
            StringAssert.DoesNotContain("FindObjectsByType<RegionMeshGraphic>", k3a, "bölgenin dört yüzeyi aynı kimlikte: sırasız arama yanlış yüzeyi seçer");
            StringAssert.Contains("Lit()", k3a, "K3a vurguyu kareden önce sınar");
            foreach (var step in new[] { "D3", "D4", "K4m", "K4n" })
                StringAssert.Contains("RoomSteady(\"" + step + "\")", Body(step), step + " oturmuş oda ışığını bekler");
            StringAssert.Contains("RoomSteadyNow()", Body("D3"), "D3: lamba evresi ve oda ışığı aynı karede");
            StringAssert.Contains("RoomSteadyNow()", Body("D4"), "D4: lamba evresi ve oda ışığı aynı karede");
        }

        /// <summary>
        /// Ek 4 · E4 adım 0a (plan §0.1, test_arac §2.4): kanıt bekçisinin saf farkı (sıra önemsiz, eksik ve fazla satırlar) ve yol kümesi
        /// (<see cref="Rev6Paths.Evidence"/> + <c>Desk/raw</c> + SIMULASYON belgesi); git varsa durum okunur (izlenmeyen kanıt dosyası boyut ve
        /// zamanla).
        /// </summary>
        [Test]
        public void CaptureChain_EvidenceStatusIsComparedBeforeAndAfter()
        {
            CollectionAssert.IsEmpty(Rev6Ek4Capture.EvidenceDelta(new[] { "?? a", " M b" }, new[] { " M b", "?? a" }), "aynı küme, sıra önemsiz");
            CollectionAssert.AreEqual(new[] { "+ ?? c" }, Rev6Ek4Capture.EvidenceDelta(new[] { "?? a" }, new[] { "?? a", "?? c" }));
            CollectionAssert.AreEqual(new[] { "- ?? a · 10 · 1" }, Rev6Ek4Capture.EvidenceDelta(new[] { "?? a · 10 · 1" }, new string[0]));
            CollectionAssert.AreEqual(new[] { "+ ?? a · 11 · 2", "- ?? a · 10 · 1" },
                Rev6Ek4Capture.EvidenceDelta(new[] { "?? a · 10 · 1" }, new[] { "?? a · 11 · 2" }), "üzerine yazılan izlenmeyen dosya");
            CollectionAssert.IsEmpty(Rev6Ek4Capture.EvidenceDelta(null, null));
            foreach (var root in Rev6Paths.Evidence) CollectionAssert.Contains(Rev6Ek4Capture.EvidencePaths, root);
            CollectionAssert.Contains(Rev6Ek4Capture.EvidencePaths, "Assets/Corrigible/Desk/raw");
            CollectionAssert.Contains(Rev6Ek4Capture.EvidencePaths, DocsPaths.Root + "/SIMULASYON-DONUSUMU-TASARIMI.md");
            var status = Rev6Ek4Capture.EvidenceStatus(out var error);
            if (status == null) Assert.Inconclusive("git okunamadı: " + error);
            CollectionAssert.IsEmpty(Rev6Ek4Capture.EvidenceDelta(status, Rev6Ek4Capture.EvidenceStatus(out _)), "iki okuma arasında kanıt değişmez");
            foreach (var line in status.Where(l => l.StartsWith("?? ") && !l.EndsWith("/")))
                StringAssert.IsMatch(@" · \d+ · \d+$", line, "izlenmeyen dosyada boyut ve zaman");
            // Docs git deposunun dışında (DocsPaths): korunan klasörlerin dosyaları yine tek tek sayılır
            foreach (var root in Rev6Paths.Evidence.Where(Directory.Exists))
                Assert.AreEqual(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Count(f => Path.GetFileName(f) != ".DS_Store"),
                    status.Count(l => l.StartsWith("?? " + root + "/")), root + ": dosya sayısı");
        }

        /// <summary>Ek 4 · E4 adım 0b (plan §0.1): K9t'nin ses ve dil kapsamı altı anahtarı ve <c>AudioPrefs</c>'in önbelleğini koşu başındaki
        /// hâline döndürür; kurulu değerler E1'inkiler (0,8 / 1 / 1 / 1, muted 0); dil anahtarı yazılmaz.</summary>
        [Test]
        public void CaptureChain_AudioPrefsScope_RestoresTheSixKeys()
        {
            CollectionAssert.AreEqual(new[]
            {
                "corrigible.audio.Master", "corrigible.audio.Music", "corrigible.audio.Ambience", "corrigible.audio.Effects", "corrigible.audio.muted",
                "corrigible.language",
            }, Rev3CaptureSet.AudioPrefsScope.Keys);
            CollectionAssert.AreEqual(new[] { 0.8f, 1f, 1f, 1f }, Rev3CaptureSet.AudioPrefsScope.Pinned);
            string before = Rev3CaptureSet.AudioPrefsScope.Describe();
            var levels = new[] { Corrigible.Game.Audio.AudioPrefs.Channel.Master, Corrigible.Game.Audio.AudioPrefs.Channel.Music,
                Corrigible.Game.Audio.AudioPrefs.Channel.Ambience, Corrigible.Game.Audio.AudioPrefs.Channel.Effects }.Select(Corrigible.Game.Audio.AudioPrefs.Get).ToArray();
            bool muted = Corrigible.Game.Audio.AudioPrefs.Muted;
            string language = PlayerPrefs.GetString(Rev3CaptureSet.AudioPrefsScope.LanguageKey, "\u0001yok");
            var scope = new Rev3CaptureSet.AudioPrefsScope();
            try
            {
                Assert.AreEqual(before, scope.Before);
                scope.Apply();
                Assert.IsTrue(scope.Applied);
                Assert.AreEqual(0.8f, Corrigible.Game.Audio.AudioPrefs.Get(Corrigible.Game.Audio.AudioPrefs.Channel.Master), 1e-6f);
                Assert.AreEqual(1f, Corrigible.Game.Audio.AudioPrefs.Get(Corrigible.Game.Audio.AudioPrefs.Channel.Effects), 1e-6f);
                Assert.IsFalse(Corrigible.Game.Audio.AudioPrefs.Muted);
                Assert.AreEqual(language, PlayerPrefs.GetString(Rev3CaptureSet.AudioPrefsScope.LanguageKey, "\u0001yok"), "dil anahtarı yazılmaz");
            }
            finally { scope.Restore(); }
            Assert.AreEqual(before, Rev3CaptureSet.AudioPrefsScope.Describe());
            CollectionAssert.AreEqual(levels, new[] { Corrigible.Game.Audio.AudioPrefs.Channel.Master, Corrigible.Game.Audio.AudioPrefs.Channel.Music,
                Corrigible.Game.Audio.AudioPrefs.Channel.Ambience, Corrigible.Game.Audio.AudioPrefs.Channel.Effects }.Select(Corrigible.Game.Audio.AudioPrefs.Get).ToArray(), "önbellek geri döndü");
            Assert.AreEqual(muted, Corrigible.Game.Audio.AudioPrefs.Muted);
        }

        /// <summary>
        /// Ek 4 · E4 adım 0a (test_arac §2.2): <see cref="Corrigible.EditorTools.CorrigibleDebug.Capture"/> yazım atsa da ana kameranın hedefi ve maskesi, Overlay
        /// tuvalinin kipi ve katmanları geri gelir (yol bir dosyanın altında: klasör açılamaz); geçerli yolda klasörü kendisi açar.
        /// </summary>
        [Test]
        public void CorrigibleDebugCapture_RestoresOnFailure()
        {
            // Test Runner'ın sahnesindeki kamera(lar) koşu süresince kapatılır: Camera.main geçici kamera olsun
            var others = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.enabled).ToList();
            foreach (var c in others) c.enabled = false;
            var camGo = new GameObject("Ek4TestCamera") { tag = "MainCamera" };
            var canvasGo = new GameObject("Ek4TestCanvas");
            var childGo = new GameObject("Ek4TestChild");
            string root = Path.Combine("Temp", "ek4_test_capture");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                childGo.transform.SetParent(canvasGo.transform, false);
                canvasGo.layer = 5; childGo.layer = 5;
                int mask = cam.cullingMask;
                if (Directory.Exists(root)) Directory.Delete(root, true);
                Directory.CreateDirectory(root);
                string blocker = Path.Combine(root, "dosya");
                File.WriteAllText(blocker, "x");
                Assert.AreSame(cam, Camera.main, "geçici kamera Camera.main olmalı (sahnede başka MainCamera var mı?)");
                Assert.Catch(() => Corrigible.EditorTools.CorrigibleDebug.Capture(Path.Combine(blocker, "kare.png"), 64, 36), "dosyanın altına yazılamaz");
                Assert.IsNull(cam.targetTexture, "kameranın hedefi geri geldi");
                Assert.AreEqual(mask, cam.cullingMask, "maske geri geldi");
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode, "tuvalin kipi geri geldi");
                Assert.IsNull(canvas.worldCamera);
                Assert.AreEqual(5, canvasGo.layer);
                Assert.AreEqual(5, childGo.layer);
                Assert.IsFalse(Resources.FindObjectsOfTypeAll<Camera>().Any(c => c != null && c.name == "CaptureUI"), "arayüz kamerası silindi");
                string ok = Path.Combine(root, "yeni", "klasor", "kare.png");
                string written = Corrigible.EditorTools.CorrigibleDebug.Capture(ok, 64, 36);
                Assert.IsTrue(File.Exists(ok), "klasör kendiliğinden açıldı: " + written);
                Assert.IsNull(cam.targetTexture);
            }
            finally
            {
                Object.DestroyImmediate(childGo);
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(camGo);
                foreach (var c in others) if (c != null) c.enabled = true;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>
        /// Ek 4 · E4 adım 0b (plan 0b): FR3'ün tarifi E3 değerleriyle kilitli (not, son "silme", 12/12'nin günü 45, Mars 3/3) ve
        /// <see cref="Ek4Fixtures.FR3Until"/> aynı tohumda aynı yolu izler: KLSt'nin durma koşulunda notları FR3'ünkilerin öneki, ilk yedi
        /// bölge aynı (g22); KLSa ve KLSp 12/12'nin gününde, şalter çekilmeden.
        /// </summary>
        [Test, Category("Uzun")]
        public void FR3_PinnedToE3()
        {
            const string e3 = "g3 cagri→gonderme · g4 ödül weu · g5 konvoy→reddet · g5 cephe sa · g7 ödül sa · g8 cephe af · g10 ödül af · " +
                              "g11 cagri→gonderme · g11 cephe me · g13 konvoy→reddet · g13 ödül me · g14 cephe eeu · g16 ödül eeu · g17 cephe in · " +
                              "g19 ödül in · g20 cephe na · g22 ödül na · g23 cephe cn · g25 ödül cn · g26 cephe ru · g28 ödül ru · g29 cephe jk · " +
                              "g29 geri çekilmeler başlar · g30 kavga→karisma · g34 karartma→devam · g36 kuşatma ru_3 bırakıldı · g38 ödül jk · " +
                              "g39 cephe ru · g40 cephe sea · g42 ödül sea · g43 cephe oc · g45 ödül oc · g45 12/12 · son şalter · g46 mars_1 · " +
                              "g48 mars_2 · g50 mars_3 · geri çekilme 7 · n 46 · yeniden işgal 1 · son gün 50 · ton temiz · ölü 0";
            var fr3 = Ek4Fixtures.FR3();
            Assert.AreEqual(e3, fr3.Note, "FR3'ün notu E3'teki gibi");
            Assert.AreEqual("silme", fr3.Sim.S.Ending);
            Assert.AreEqual(Ek4Fixtures.FinalLastDay, fr3.LastRegionDay);
            Assert.IsTrue(fr3.Sim.MarsOpen && fr3.Sim.S.Liberation.Mars.Sectors.All(x => x.Captured), "Mars 3/3");

            var sealedRun = Ek4Fixtures.FR3Until(Ek4Fixtures.KlsSealedStop);
            CollectionAssert.AreEqual(fr3.Notes.Take(sealedRun.Notes.Count).ToList(), sealedRun.Notes, "FR3Until'ın notları FR3'ünkilerin öneki");
            Assert.AreEqual(Ek4Fixtures.KlsRegions, sealedRun.Sim.S.Liberation.Regions.Count(r => r.Completed));
            Assert.AreEqual(22, sealedRun.Sim.S.Day, "7/12 g22'de (E3 notları: g22 ödül na)");
            Assert.AreEqual("g22 ödül", sealedRun.StoppedAfter);
            Assert.IsNull(sealedRun.Sim.S.Ending);
            var firstSeven = fr3.Notes.Where(n => n.Contains(" cephe ")).Select(n => n.Substring(n.LastIndexOf(' ') + 1)).Take(6).Prepend("weu").ToList();
            CollectionAssert.AreEquivalent(firstSeven, sealedRun.Sim.S.Liberation.Regions.Where(r => r.Completed).Select(r => r.Id).ToList(), "aynı ilk yedi bölge");
            var klst = Ek4Fixtures.KLSt();
            Assert.AreEqual(22, klst.Sim.S.Day);
            Assert.IsNotNull(klst.Sim.LastSwitchCheck(), "7/12'de şalter mühürlü");

            var open = Ek4Fixtures.KLSa();
            Assert.AreEqual(Ek4Fixtures.FinalLastDay, open.Sim.S.Day);
            Assert.IsNull(open.Sim.LastSwitchCheck(), "12/12'de çekilebilir");
            Assert.IsFalse(open.Sim.MarsOpen);
            var pending = Ek4Fixtures.KLSp();
            Assert.AreEqual(Ek4Fixtures.FinalLastDay, pending.Sim.S.Day);
            Assert.IsFalse(string.IsNullOrEmpty(pending.Sim.Facility.PendingReward), "ödül bekliyor");
            Assert.IsNotNull(pending.Sim.LastSwitchCheck());
        }

        /// <summary>
        /// Ek 5 · F0 (Ek5-S86 (a)): K4t'nin tarifi tek odalı Core'da 13. güne varır ve kayıttan aynen oynanır; panonun anlık görüntüsü
        /// tasarımın K4 durumudur (cepler, 3/4 Analist, gelişim 1/3, destede bir kişi, yalnız kumaşı eksik zırh emri, depoda bir kit ve bir
        /// zırh, kayıp yok). Tarif bozulursa K4 karesi sessizce düşmesin.
        /// </summary>
        [Test]
        public void K4t_PlaysToDesignDay_AndReplays()
        {
            var sim = Ek4Fixtures.K4t().Sim;
            Assert.AreEqual(Ek4Fixtures.DesignDay, sim.S.Day);
            var record = JsonUtility.FromJson<Corrigible.Core.GameRecord>(JsonUtility.ToJson(sim.Record));
            record.day = sim.S.Day;
            var back = Corrigible.Core.Replay.Restore(record);
            Assert.AreEqual(0, back.ReplayFailures, "kayıttan devam");

            var s = PlanningBoardSnapshotBuilder.Build(back, new BoardUiState(), false, false, false);
            string Who(string job) => s.PocketOccupant.TryGetValue(job, out var id) ? s.Person(id).Name : null;
            CollectionAssert.AreEqual(new[] { "Agnes", "Walter", "Quinn", "Nell", "Robin", "Victor" },
                new[] { "tek", "emp", "ana", "craft", "cook", BoardLayout.WatchJob }.Select(Who).ToArray(), "cepler");
            Assert.AreEqual("Margot", s.Person(s.Development[0].PersonId)?.Name);
            Assert.AreEqual(1, s.Development[0].Done);
            Assert.IsNull(s.Development[1].PersonId, "CAN +1 boş");
            CollectionAssert.AreEqual(new[] { "Iris" }, s.DeckOrder.Select(id => s.Person(id).Name).ToArray(), "deste");
            Assert.AreEqual(0, s.Lost.Count, "kayıp yok");
            Assert.AreEqual("3/4", s.People.First(p => p.Name == "Quinn").StatValues[0]);
            Assert.IsTrue(s.Editable, "plan açık");
            Assert.AreEqual(OrderState.Missing, s.Order.State);
            CollectionAssert.AreEqual(new[] { OrderSlotState.Filled, OrderSlotState.Filled, OrderSlotState.Missing }, s.Order.Slots.Select(x => x.State).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 4, 0, 4 }, s.Materials.Select(m => m.Free).ToArray(), "serbest hammadde");
            CollectionAssert.AreEqual(new[] { "kit_tek", "armor" }, s.Kits.Where(k => k.Count == 1).Select(k => k.Kind).ToArray(), "depo");
            Assert.AreEqual(2, s.Kits.Sum(k => k.Count));
        }
    }
}
