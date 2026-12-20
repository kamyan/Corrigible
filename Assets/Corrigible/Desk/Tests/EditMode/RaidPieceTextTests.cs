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
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-C5 · baskın parçalarının çevrilen TMP 3B yazıları (PROMPT_rev6_ek5.md §5.2; Ek5-S17, Ek5-S97 b): kepenk tabelası GİRİŞ / ÇIKIŞ,
    /// kasanın İKMAL yazıları ve soğutma ünitesinin SOĞUTMA etiketi. Yazı parça prefabının içinde <see cref="DeskLocText"/> ile; yer, ölçü ve
    /// renk <c>pieceText</c> tokenlarından, ışıma ve envK malzemeden. Mürekkep kutusu tasarımın dokusundaki yazınınkiyle karşılaştırılır
    /// (kaynak GLB'nin taban dokusundan ölçüldü; panel merkezine göre, dünya birimi).
    /// </summary>
    public sealed class RaidPieceTextTests
    {
        const string P = "Assets/Corrigible/Desk/Prefabs/";
        const string EntryDoor = P + "Rev3Raid/EntryDoor_weu.prefab", ExitDoor = P + "Rev6Ek4/Baskin/Parca/ExitDoor_weu.prefab";
        const string Crate = P + "Rev3Raid/LootCrate.prefab", CrateOpen = P + "Rev3Raid/LootCrateOpen.prefab", CrateEmpty = P + "Rev6Ek4/Baskin/Parca/LootCrateEmpty.prefab";
        const string Cooling = P + "Rev3Raid/CoolingUnit.prefab";
        const string GateDoor = P + "Rev6Ek4/Baskin/Parca/GateDoor_weu.prefab";

        DeskLang lang;
        [SetUp] public void Remember() => lang = DeskLoc.Instance.Lang;
        [TearDown] public void Restore() => DeskLoc.Instance.SetLanguage(lang);

        static float N(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryNumber("pieceText." + key, out float v), "pieceText." + key);
            return v;
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static TextMeshPro Text(GameObject root, string name) =>
            root.GetComponentsInChildren<TextMeshPro>(true).Single(t => t.name == name);

        /// <summary>Yazının mürekkep kutusu (SDF payı olmadan), panelin merkezine göre; yazının kendi düzleminde, gerilme dahil.</summary>
        static Rect Ink(TextMeshPro t, string key, string text)
        {
            string was = t.text;
            t.text = text;
            t.ForceMeshUpdate(true, true);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < t.textInfo.characterCount; i++)
            {
                var c = t.textInfo.characterInfo[i];
                Assert.AreSame(t.font, c.fontAsset, text + "[" + i + "] fontta var");
                var m = c.textElement.glyph.metrics;
                x0 = Mathf.Min(x0, c.origin + m.horizontalBearingX * c.scale);
                x1 = Mathf.Max(x1, c.origin + (m.horizontalBearingX + m.width) * c.scale);
                y0 = Mathf.Min(y0, c.baseLine + (m.horizontalBearingY - m.height) * c.scale);
                y1 = Mathf.Max(y1, c.baseLine + m.horizontalBearingY * c.scale);
            }
            t.text = was;
            float sx = t.transform.localScale.x, dy = N(key + ".baselineU");
            return Rect.MinMaxRect(x0 * sx, y0 + dy, x1 * sx, y1 + dy);
        }

        static void AssertInk(TextMeshPro t, string key, string text, float x0, float x1, float y0, float y1)
        {
            var ink = Ink(t, key, text);
            TestContext.WriteLine($"{key} {text}: x {ink.xMin:F4}…{ink.xMax:F4} (tasarım {x0:F4}…{x1:F4}) y {ink.yMin:F4}…{ink.yMax:F4} (tasarım {y0:F4}…{y1:F4})");
            foreach (var (what, want, got) in new[] { ("sol", x0, ink.xMin), ("sağ", x1, ink.xMax), ("alt", y0, ink.yMin), ("üst", y1, ink.yMax) })
                Assert.AreEqual(want, got, 0.0045f, text + " " + what + " (yarım pikselden az)");
        }

        /// <summary>Yazının ortak sözleşmesi: kaynak metin, token, yer, malzeme, gölge.</summary>
        static void Check(GameObject root, string name, string source, string key, string color, float emission, bool up)
        {
            string part = key.Split('.')[0];
            var t = Text(root, name);
            Assert.AreEqual(source, t.GetComponent<DeskLocText>().Source, name);
            Assert.AreEqual(source, t.text, name + ": prefabda kaynak metin");
            Assert.AreEqual(Hex(RaidTheme.Active.Get("pieceText." + color)), Hex(t.color), name + " rengi");
            Assert.AreEqual(RaidTheme.Active.Text("pieceText." + part + ".font"), t.font.name, name);
            Assert.AreEqual(N(key + ".emU") * 10f, t.fontSize, 1e-4f, name + " puntosu");
            float stretch = RaidTheme.Active.Number("pieceText." + key + ".stretchX", 1f), lift = N("liftU");
            Assert.AreEqual(stretch, t.transform.localScale.x, 1e-4f, name + " gerilmesi");
            Assert.AreEqual(N(key + ".sizeU[0]"), t.rectTransform.rect.width * stretch, 1e-4f, name + " eni");
            var at = new Vector3(N(key + ".at[0]"), N(key + ".at[1]"), N(key + ".at[2]"));
            var want = up ? new Vector3(at.x, at.y + lift, -at.z + N(key + ".baselineU")) : new Vector3(at.x, at.y + N(key + ".baselineU"), -(at.z + lift));
            Assert.Less(Vector3.Distance(want, t.transform.localPosition), 1e-4f, name + " yeri");
            Assert.Less(Vector3.Angle(up ? Vector3.down : Vector3.forward, t.transform.localRotation * Vector3.forward), 0.01f, name + " yönü");

            var r = t.GetComponent<MeshRenderer>();
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, name + " gölge atmaz");
            var m = t.fontSharedMaterial;
            StringAssert.StartsWith("Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_yazi_", AssetDatabase.GetAssetPath(m), "baskının kendi malzemesi");
            Assert.AreEqual("TextMeshPro/SRP/TMP_SDF-URP Lit EnvK Emission", m.shader.name, "ışık alan yazı");
            Assert.AreSame(t.font.atlasTexture, m.GetTexture("_MainTex"), name + " atlası");
            // Ek5-C7: yalnız tabelanın yazısı kendi envK'sıyla (doorSign.envK, hedef karedeki parlaklığından); ötekiler baskının kuralında
            float envK = RaidTheme.Active.Number("pieceText." + part + ".envK", N("envK"));
            Assert.AreEqual(envK, m.GetFloat("_EnvK"), 1e-5f, name + " envK");
            Assert.AreEqual(part == "doorSign", envK != N("envK"), name + ": kendi envK'sı yalnız tabelada");
            Assert.AreEqual(RaidTheme.Active.Number("light.ambient.gradientEnvK"), N("envK"), 1e-5f, "baskının envK kuralı (Ek5-V105)");
            Assert.AreEqual(N(part + ".smoothness"), m.GetFloat("_Smoothness"), 1e-5f, name);
            foreach (var o in new[] { "_OutlineColor1", "_OutlineColor2", "_OutlineColor3", "_UnderlayColor" })
                Assert.AreEqual(Color.clear, m.GetColor(o), name + o + ": grafiğin varsayılan camgöbeği dış çizgisi yok");
            Assert.AreEqual(emission, m.GetFloat("_Emission"), 1e-5f, name + " ışıması");
            Assert.AreEqual(N(part + ".dilate"), m.GetVector("_IsoPerimeter").x, 1e-5f, name + " kalınlığı (Ek5-V120)");

            // İki dilde de panelin içinde
            foreach (var language in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(language);
                var ink = Ink(t, key, t.GetComponent<DeskLocText>().Translated);
                Assert.LessOrEqual(Mathf.Max(-ink.xMin, ink.xMax), N(key + ".sizeU[0]") / 2f, name + " panele sığıyor (" + language + ")");
            }
        }

        static void With(string path, System.Action<GameObject> body)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try { body(go); }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Tabela: GİRİŞ / ÇIKIŞ var olan anahtarlardan (EN ENTRY / EXIT), kaçış başlayınca aynı tahtada ÇIKIŞ'a, kalkarsa GİRİŞ'e döner;
        /// yazının yeri ve boyu tasarımın dokusuyla aynı.
        /// </summary>
        [Test]
        public void DoorSign_UsesLocAndSwapsOnEscape()
        {
            With(EntryDoor, go =>
            {
                Check(go, "Tabela yazısı", "GİRİŞ", "doorSign", "doorSign.entry", N("doorSign.emission"), false);
                AssertInk(Text(go, "Tabela yazısı"), "doorSign", "GİRİŞ", -0.1209f, 0.1226f, -0.0840f, 0.0739f);
                AssertInk(Text(go, "Tabela yazısı"), "doorSign", "ENTRY", -0.1445f, 0.1495f, -0.0571f, 0.0554f);
            });
            With(ExitDoor, go =>
            {
                Check(go, "Tabela yazısı", "ÇIKIŞ", "doorSign", "doorSign.exit", N("doorSign.emission"), false);
                AssertInk(Text(go, "Tabela yazısı"), "doorSign", "ÇIKIŞ", -0.1209f, 0.1226f, -0.0840f, 0.0571f);
                AssertInk(Text(go, "Tabela yazısı"), "doorSign", "EXIT", -0.0941f, 0.1008f, -0.0571f, 0.0554f);
            });
            Assert.IsEmpty(AssetDatabase.LoadAssetAtPath<GameObject>(GateDoor).GetComponentsInChildren<TMP_Text>(true), "geçit kapısı yazısız");

            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                Rev6Ek4RaidScenes.Apply(live, "R02");
                var B = live.State;
                string Sign(DeskLang l) { DeskLoc.Instance.SetLanguage(l); return live.Board.EntryDoor.GetComponentInChildren<DeskLocText>().Translated; }
                Assert.IsFalse(B.Escape);
                Assert.AreEqual("GİRİŞ", Sign(DeskLang.Tr)); Assert.AreEqual("ENTRY", Sign(DeskLang.En));
                B.Escape = true;
                live.Board.Sync(B, new RaidBoard3D.Marks());
                Assert.AreEqual("ÇIKIŞ", Sign(DeskLang.Tr), "kaçışta"); Assert.AreEqual("EXIT", Sign(DeskLang.En));
                B.Escape = false;
                live.Board.Sync(B, new RaidBoard3D.Marks());
                Assert.AreEqual("GİRİŞ", Sign(DeskLang.Tr), "kaçış kalkınca");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Kasa (Ek5-S97 b): üç hâlin ön yazısı, kapalı kasanın kapağı; 07-K'nın yeri boş. İKMAL → SUPPLY.</summary>
        [Test]
        public void CrateStencil_UsesLocAndMatchesTheDesign()
        {
            foreach (var path in new[] { Crate, CrateOpen, CrateEmpty })
                With(path, go =>
                {
                    Check(go, "Ön yazısı", "İKMAL", "crate.front", "crate.color", 0f, false);
                    AssertInk(Text(go, "Ön yazısı"), "crate.front", "İKMAL", -0.1025f, 0.1045f, -0.0337f, 0.0525f);
                    var names = go.GetComponentsInChildren<DeskLocText>(true).Select(x => x.name).OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                    CollectionAssert.AreEqual(path == Crate ? new[] { "Kapak yazısı", "Ön yazısı" } : new[] { "Ön yazısı" }, names, "07-K yazılmaz, kapak yazısı yalnız kapalı kasada");
                });
            With(Crate, go =>
            {
                Check(go, "Kapak yazısı", "İKMAL", "crate.lid", "crate.color", 0f, true);
                AssertInk(Text(go, "Kapak yazısı"), "crate.lid", "İKMAL", -0.0902f, 0.0920f, -0.0292f, 0.0455f);
            });
            AssertEnglish("İKMAL", "SUPPLY");
        }

        /// <summary>Soğutma ünitesinin mavi şeridi (Ek5-S97 b). SOĞUTMA → COOLING; tasarımın dokusundaki Libre Franklin yazısının yeri.</summary>
        [Test]
        public void CoolingLabel_UsesLocAndMatchesTheDesign()
        {
            With(Cooling, go =>
            {
                Check(go, "Etiket yazısı", "SOĞUTMA", "cooling", "cooling.color", 0f, false);
                AssertInk(Text(go, "Etiket yazısı"), "cooling", "SOĞUTMA", -0.1413f, 0.0550f, 0.0596f, 0.0962f);
            });
            AssertEnglish("SOĞUTMA", "COOLING");
        }

        // ---------------------------------------------------------------- Ek5-I7a (Ek5-S104 b): kalınlık ekranın ölçeğiyle azalır

        static readonly int ThinId = Shader.PropertyToID("_PieceTextThin");

        /// <summary>Kalınlığın çarpanı (1 − <see cref="RaidPieceTextWeight.Thin"/>): 1080p'de ve altında tam, 1440p'de üçte bir (Ek5-V422), 1,5 ve üstünde 0.</summary>
        [Test]
        public void Dilate_ShrinksWithTheScreenScale()
        {
            Assert.AreEqual(1f, N("thin.fromScale")); Assert.AreEqual(1.5f, N("thin.toScale"));
            foreach (var (scale, factor) in new[] { (2f / 3f, 1f), (1f, 1f), (1.25f, 0.5f), (4f / 3f, 1f / 3f), (1.5f, 0f), (2f, 0f) })
                Assert.AreEqual(factor, 1f - RaidPieceTextWeight.Thin(RaidTheme.Active, scale), 1e-4f, "ölçek " + scale);
            Assert.AreEqual(0f, RaidPieceTextWeight.Thin(null, 2f), "tema yoksa kalınlık tam");
        }

        /// <summary>Baskin'de tek bileşen, kadrajın kamerasında. Genel değeri yalnız o kamera için, çizdiği karenin boyundan yazar (ölçek kadrajın kuralı: 21:9'da boy, 16:10'da
        /// en sınırlar); öbür kamera ve kapalı bileşen 0 görür.</summary>
        [Test]
        public void RaidCamera_WritesTheThinning_OtherCamerasSeeZero()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            var made = new System.Collections.Generic.List<Object>();
            Camera cam = null;
            try
            {
                var weight = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidPieceTextWeight>(true)).Single();
                Assert.IsTrue(weight.isActiveAndEnabled);
                Assert.AreSame(weight.GetComponent<SadeRaidCameraFraming>(), weight.Framing, "kadraj aynı nesnede");
                cam = weight.Framing.Camera;
                Assert.AreSame(weight.gameObject, cam.gameObject, "baskın kamerasında");
                var other = new GameObject("Öbür kamera").AddComponent<Camera>(); made.Add(other.gameObject);
                other.cullingMask = 0;
                void Draw(Camera c, int w, int h, float scale, float thin, string what)
                {
                    var rt = new RenderTexture(w, h, 24); made.Add(rt);
                    c.targetTexture = rt;
                    Assert.AreEqual(scale, SadeRaidCameraFraming.ScreenScale(c), 1e-4f, what + " ölçek");
                    c.Render();
                    c.targetTexture = null;
                    Assert.AreEqual(thin, Shader.GetGlobalFloat(ThinId), 1e-4f, what);
                }
                Draw(cam, 3840, 2160, 2f, 1f, "4K");
                Draw(other, 3840, 2160, 2f, 0f, "öbür kamera, 4K");
                Draw(cam, 1920, 1080, 1f, 0f, "1080p");
                Draw(cam, 2560, 1440, 4f / 3f, 2f / 3f, "1440p");
                Draw(cam, 3440, 1440, 4f / 3f, 2f / 3f, "21:9");
                Draw(cam, 1920, 1200, 1f, 0f, "16:10");
                Draw(cam, 3840, 2160, 2f, 1f, "yine 4K");
                weight.enabled = false;
                Assert.AreEqual(0f, Shader.GetGlobalFloat(ThinId), "kapanınca");
                Draw(cam, 3840, 2160, 2f, 0f, "kapalıyken 4K");
            }
            finally
            {
                if (cam != null) cam.targetTexture = null;
                foreach (var o in made) Object.DestroyImmediate(o);
                EditorSceneManager.CloseScene(scene, true);
                Shader.SetGlobalFloat(ThinId, 0f);
            }
        }

        /// <summary>Yazı grafiği: genel değer 1 iken kasanın kapağı, malzemenin kalınlığı 0 olan hâliyle piksel piksel aynı çizilir; 0 iken kalın. Değer malzemede yoktur.</summary>
        [Test]
        public void TextGraph_ThinOne_EqualsDilateZero()
        {
            var made = new System.Collections.Generic.List<Object>();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Crate)); made.Add(go);
                var text = Text(go, "Kapak yazısı");
                Assert.AreEqual(-1, text.fontSharedMaterial.shader.FindPropertyIndex("_PieceTextThin"), "genel değer, malzemenin değil");
                text.ForceMeshUpdate(true, true);
                var light = new GameObject("Işık").AddComponent<Light>(); made.Add(light.gameObject);
                light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(60, 30, 0);
                var cam = new GameObject("Kamera").AddComponent<Camera>(); made.Add(cam.gameObject);
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                cam.orthographic = true; cam.orthographicSize = 0.12f; cam.clearFlags = CameraClearFlags.SolidColor;
                cam.transform.position = text.transform.TransformPoint(text.textBounds.center) + Vector3.up * 2; cam.transform.rotation = Quaternion.LookRotation(Vector3.down, text.transform.up);
                const int S = 256;
                var rt = new RenderTexture(S, S, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); made.Add(rt);
                Color32[] Shot(float thin, MaterialPropertyBlock block)
                {
                    text.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                    Shader.SetGlobalFloat(ThinId, thin);
                    cam.targetTexture = rt; cam.Render();
                    var old = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(S, S, TextureFormat.RGB24, false); made.Add(tex); tex.ReadPixels(new Rect(0, 0, S, S), 0, 0);
                    RenderTexture.active = old; cam.targetTexture = null;
                    return tex.GetPixels32();
                }
                var none = new MaterialPropertyBlock(); none.SetVector("_IsoPerimeter", Vector4.zero);
                Shot(0f, null); // gölgelendirici ilk kullanımda derlenir, ilk kare sayılmaz
                var full = Shot(0f, null); var thinned = Shot(1f, null); var zero = Shot(0f, none);
                CollectionAssert.AreEqual(zero, thinned, "ince = kalınlaştırmasız");
                long Light(Color32[] px) => px.Sum(c => (long)c.r + c.g + c.b);
                int wider = Enumerable.Range(0, full.Length).Count(i => full[i].g > thinned[i].g + 30);
                TestContext.WriteLine($"kalın {Light(full)} · ince {Light(thinned)} · kalınken açılan piksel {wider}");
                Assert.Greater(wider, 300, "0 iken yazı kalın");
            }
            finally
            {
                Shader.SetGlobalFloat(ThinId, 0f);
                foreach (var o in made) Object.DestroyImmediate(o);
            }
        }

        static void AssertEnglish(string source, string english) => Assert.AreEqual(english, DeskLoc.Instance.In(source, Loc.English), source);
    }
}
