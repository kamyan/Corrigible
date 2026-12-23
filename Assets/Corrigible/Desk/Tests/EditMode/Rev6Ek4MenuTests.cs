using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E1 · menü (Giris). 1. grup: GLB malzeme ve doku hattı (E1_plan §1d). <c>Tools/ek4/menu_glb.py</c>'nin JSON'u ve dokuları,
    /// <see cref="Rev6Ek4MenuGlb"/>'nin içe aktarma ayarları, malzemeleri ve prefab varyantları; sahne açmaz. 2. grup: yazılar (E1_plan §4):
    /// Giris'i eklemeli açar, kaydetmeden kapatır. 3. grup: ışık, ortam, son işlem ve renderer (E1_plan §5a–5f): ışık tablosu, gölge
    /// bütçesi (K23), Giris'in Lighting ayarları, hacim profili, menü renderer'ı ve MSAA (K25, K26; DeskGame ve Baskin kameraları da),
    /// Rev6SonDriver bağı ve poz adları. 4. grup: üzerine gelme etiketi (E1_plan §6): Giris'in HoverTag'i Rev6Menu, sprite'lar ve tokenlar
    /// (yerleşimin kendisi PlayMode'da, EntrancePlayTests.HoverTag_Rev6Menu_BoxTextsAndPointer). 5. grup: M3 dizisi (E1_plan §7): örtü
    /// #050505, hayalet başlık, ışık grupları (dizinin kendisi PlayMode'da, EntrancePlayTests.*_M3From*). 2b. grup: yerleşim (iki vardiya
    /// kartı ve damga satırları, <c>menu.rev6.card</c>). E1 8a'dan beri ışık, son işlem, SSAO, başlık, levha ve kart değerleri sahne / profil /
    /// varlık = token olarak sınanır (tokenlar: <c>menu.rev6.lights</c>, <c>.post</c>, <c>.title</c>, <c>.subtitle</c>, <c>.plates</c>,
    /// <c>.card</c>, <c>.en</c>, <c>.hoverM2</c>, <c>.textEnvK</c>, <c>.textSmoothness</c>); 8d kalibrasyonu token ile sahneyi birlikte değiştirir.
    /// </summary>
    public class Rev6Ek4MenuTests
    {
        static Rev6Ek4MenuGlb.Data data;
        static Rev6Ek4MenuGlb.Data Data => data ??= Rev6Ek4MenuGlb.Load();

        static Material Mat(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4MenuGlb.MaterialPath(name));
            Assert.IsNotNull(m, "malzeme yok: " + name);
            return m;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 1. grup: GLB malzeme ve doku hattı
        // ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void GlbJson_19Glbs_187Materials_AndTheE1MaterialSet()
        {
            Assert.AreEqual(19, Data.glbs.Count, "19 GLB");
            Assert.AreEqual(187, Data.glbs.Values.Sum(g => g.materials.Count), "187 glTF malzemesi");
            Assert.AreEqual(42, Data.glbs.Values.SelectMany(g => g.materials).Select(e => e.catalogId).Distinct().Count(), "42 katalog kimliğinin hepsi");
            Assert.AreEqual(69, Data.unityMaterials.Count(v => v.kind == "glb"), "GLB malzemesi 72 − DİL döner levhası − iki gizli kart");
            Assert.AreEqual(12, Data.unityMaterials.Count(v => v.kind == "ek"), "ek malzemeler (E1_plan §1c tablosu)");
            Assert.AreEqual(18, Data.usedGlbs.Count, "kullanılan 18 GLB");
            CollectionAssert.DoesNotContain(Data.usedGlbs, "cikis_salteri");
            CollectionAssert.IsSubsetOf(new[] { "cikis_govde", "cikis_kol", "cikis_dil" }, Data.usedGlbs);

            var names = new HashSet<string>(Data.unityMaterials.Select(v => v.name));
            foreach (var kv in Data.glbs)
                foreach (var e in kv.Value.materials)
                    Assert.IsTrue(e.unity == null || names.Contains(e.unity), kv.Key + "#m" + e.materialIndex + ": " + e.unity);
            // Gizli düğümler (kopyalanacak hareketli parçalar ve kart düzlemi)
            CollectionAssert.AreEquivalent(new[] { 7 }, Data.glbs["kart_rafi_V014"].hiddenNodes);
            CollectionAssert.AreEquivalent(new[] { 7 }, Data.glbs["kart_rafi_V001"].hiddenNodes);
            CollectionAssert.AreEquivalent(new[] { 10, 11 }, Data.glbs["puantaj_saati"].hiddenNodes);
            Assert.AreEqual(24, Data.glbs["ayarlar_dolabi_govde"].hiddenNodes.Count, "4 × 5 sürgü başlığı + 4 döner işaretçi");
            // Kararlar: dB yüzleri ibresiz (K11), DİL levhası geniş (K6), tarih yazısız (K9)
            var govde = Rev6Ek4MenuGlb.ByNode(Data.glbs["ayarlar_dolabi_govde"]);
            foreach (var n in new[] { 23, 42, 61, 80 }) Assert.AreEqual("e4m_MAT19_dolap_olcer_dB_ibresiz", govde[n].unity, "dB yüzü Node-" + n);
            Assert.AreEqual("e4m_MAT22_dolap_dil_levhasi_genis", govde[105].unity);
            StringAssert.EndsWith("e4t_puantaj_tarih_yazisiz_taban.png", Data.unityMaterials.First(v => v.name == "e4m_MAT11_puantaj_tarih").textures["taban"]);
        }

        [Test]
        public void Variants_EveryRendererHasItsMaterialShadowAndVisibility_NoGltfShader()
        {
            int renderers = 0, gltf = 0;
            foreach (var glb in Data.usedGlbs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Rev6Ek4MenuGlb.VariantPath(glb));
                Assert.IsNotNull(prefab, "varyant yok: " + glb);
                Assert.IsTrue(PrefabUtility.IsPartOfVariantPrefab(prefab), glb + " prefab varyantı olmalı");
                Assert.AreEqual(Rev6Ek4MenuGlb.ModelPath(glb), AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(prefab)), glb + " tabanı GLB");
                var g = Data.glbs[glb];
                var byNode = Rev6Ek4MenuGlb.ByNode(g);
                var hidden = new HashSet<int>(g.hiddenNodes);
                var seen = new HashSet<int>();
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    string where = glb + "/" + r.name;
                    Assert.IsTrue(Rev6Ek4MenuGlb.TryNodeIndex(r.name, out int i), where);
                    Assert.IsTrue(byNode.TryGetValue(i, out var e), where + " JSON'da yok");
                    seen.Add(i);
                    if (r.sharedMaterials.Any(m => m != null && m.shader.name == Rev6Ek4MenuGlb.GltfShaderName)) gltf++;
                    if (e.unity == null) Assert.AreEqual(0, r.sharedMaterials.Length, where + " gizli kart düzleminde malzeme yok");
                    else
                    {
                        Assert.AreEqual(1, r.sharedMaterials.Length, where);
                        Assert.AreEqual(e.unity, r.sharedMaterials[0] != null ? r.sharedMaterials[0].name : null, where);
                    }
                    Assert.AreEqual(e.unity != null && !hidden.Contains(i), r.enabled, where + " görünürlük");
                    Assert.AreEqual(e.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off, r.shadowCastingMode, where + " gölge");
                    Assert.AreEqual(e.receiveShadows, r.receiveShadows, where + " gölge alma");
                }
                CollectionAssert.AreEquivalent(byNode.Keys, seen, glb + ": her ağlı düğümün renderer'ı");
            }
            Assert.Greater(renderers, 300);
            Assert.AreEqual(0, gltf, "glTF shader'ı (" + Rev6Ek4MenuGlb.GltfShaderName + ") kullanan renderer kalmamalı");
        }

        [Test]
        public void Materials_ConversionSamples()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var v in Data.unityMaterials)
            {
                var m = Mat(v.name);
                Assert.AreEqual(lit, m.shader, v.name);
                Assert.AreEqual(2f, m.GetFloat("_Cull"), v.name + " _Cull Back");
                Assert.AreEqual(Mathf.Min(v.envK, 1f), Rev6EnvK.Read(m), 1e-4, v.name + " envK (≥ 1 ise Occlusion yok, V4)");
            }
            // Krom: m 1 / s 0,8 / Occlusion 0,15
            var chrome = Mat("e4m_MAT06_krom");
            Assert.AreEqual(1f, chrome.GetFloat("_Metallic"), 1e-6);
            Assert.AreEqual(0.8f, chrome.GetFloat("_Smoothness"), 1e-6);
            Assert.AreEqual(0.15f, chrome.GetFloat("_OcclusionStrength"), 1e-5);
            Assert.IsTrue(chrome.IsKeywordEnabled("_OCCLUSIONMAP"));
            Assert.IsNull(chrome.GetTexture("_MetallicGlossMap"));
            // Duvar: taban + MS + normal; MS'te smoothness çarpanı 1
            var wall = Mat("e4m_MAT01_duvar");
            Assert.IsNotNull(wall.GetTexture("_BaseMap"));
            Assert.IsNotNull(wall.GetTexture("_MetallicGlossMap"));
            Assert.IsNotNull(wall.GetTexture("_BumpMap"));
            Assert.AreEqual(1f, wall.GetFloat("_Smoothness"), 1e-6);
            Assert.AreEqual(0f, wall.GetFloat("_SmoothnessTextureChannel"));
            Assert.IsTrue(wall.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && wall.IsKeywordEnabled("_NORMALMAP"));
            Assert.AreEqual(0.88f, wall.GetFloat("_OcclusionStrength"), 1e-5, "envK 0,12");
            // Lamba camı: ışıma (4,4; 4,4; 4,4) doğrusal ve haritası (K28, K29)
            var glass = Mat("e4m_MAT28_lamba_cami");
            var em = glass.GetColor("_EmissionColor").linear;
            Assert.AreEqual(4.4f, em.r, 0.02f); Assert.AreEqual(4.4f, em.g, 0.02f); Assert.AreEqual(4.4f, em.b, 0.02f);
            Assert.IsNotNull(glass.GetTexture("_EmissionMap"));
            Assert.IsTrue(glass.IsKeywordEnabled("_EMISSION"));
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, glass.globalIlluminationFlags);
            // Gösterge lambası ve sönük karşılığı
            var green = Mat("e4m_MAT16_lamba_yesil").GetColor("_EmissionColor").linear;
            Assert.AreEqual(0.0403f, green.r, 0.002f); Assert.AreEqual(1.6f, green.g, 0.005f); Assert.AreEqual(0.1635f, green.b, 0.002f);
            var dark = Mat("e4m_MAT16_lamba_yesil_sonuk");
            Assert.AreEqual(Color.black, dark.GetColor("_EmissionColor"));
            Assert.IsFalse(dark.IsKeywordEnabled("_EMISSION"));
            // Camlar: saydam, yansıma opaklıkla çarpılır, kuyruk 3000; saat kubbesi gölge almaz
            foreach (var name in new[] { "e4m_MAT09_cam_010", "e4m_MAT20_cam_007" })
            {
                var m = Mat(name);
                Assert.AreEqual(1f, m.GetFloat("_Surface"), name);
                Assert.AreEqual(0f, m.GetFloat("_BlendModePreserveSpecular"), name);
                Assert.AreEqual(3000, m.renderQueue, name);
                Assert.AreEqual((float)BlendMode.SrcAlpha, m.GetFloat("_SrcBlend"), name);
                Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, m.GetFloat("_DstBlend"), name);
                Assert.AreEqual(0f, m.GetFloat("_ZWrite"), name);
                Assert.IsTrue(m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), name);
                Assert.IsFalse(m.IsKeywordEnabled("_OCCLUSIONMAP"), name + " envK ≥ 1: Occlusion yok");
            }
            Assert.AreEqual(0.1f, Mat("e4m_MAT09_cam_010").GetColor("_BaseColor").a, 1e-4);
            Assert.AreEqual(0f, Mat("e4m_MAT09_cam_010").GetFloat("_ReceiveShadows"));
            Assert.IsTrue(Mat("e4m_MAT09_cam_010").IsKeywordEnabled("_RECEIVE_SHADOWS_OFF"));
            // Tekrar (KHR_texture_transform)
            Assert.AreEqual(new Vector2(3, 1), Mat("e4m_MAT29_boru").GetTextureScale("_BaseMap"));
            Assert.AreEqual(new Vector2(1.5f, 2), Mat("e4m_MAT32_dolap_montaj_plakasi").GetTextureScale("_BaseMap"));
            Assert.AreEqual(Vector2.zero, Mat("e4m_MAT29_boru").GetTextureOffset("_BaseMap"));
            // Ek malzemeler
            var card = Mat("e4m_MAT14_vardiya_karti");
            Assert.AreEqual(0.15f, card.GetFloat("_Smoothness"), 1e-6);
            Assert.AreEqual(0.72f, card.GetFloat("_OcclusionStrength"), 1e-5);
            var drip = Mat("e4m_baslik_damla_TR");
            Assert.AreEqual(1f, drip.GetFloat("_Surface"));
            Assert.AreEqual(0.2f, drip.GetFloat("_Smoothness"), 1e-6);
            Assert.AreEqual("#211F1C", "#" + ColorUtility.ToHtmlStringRGB(drip.GetColor("_BaseColor")));
        }

        [Test]
        public void Textures_ImportSettingsFollowTheirRole()
        {
            Assert.AreEqual(76, Data.textures.Count, "64 kaynak + 12 türev");
            int normals = 0;
            foreach (var t in Data.textures)
            {
                var ti = AssetImporter.GetAtPath(t.file) as TextureImporter;
                Assert.IsNotNull(ti, "içe aktarılmamış: " + t.file);
                Assert.IsTrue(Rev6Ek4MenuGlb.Matches(ti, t), "içe aktarma ayarı rol kuralına uymuyor: " + t.file);
                Assert.AreEqual(TextureImporterNPOTScale.None, ti.npotScale, t.file);
                Assert.AreEqual(8, ti.anisoLevel, t.file);
                bool mult4 = t.w % 4 == 0 && t.h % 4 == 0;
                Assert.AreEqual(mult4 ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed, ti.textureCompression, t.file);
                if (t.role == "normal")
                {
                    normals++;
                    Assert.AreEqual(TextureImporterType.NormalMap, ti.textureType, t.file);
                    Assert.IsTrue(ti.flipGreenChannel, t.file + ": yeşil kanal ters (K33)");
                }
                if (t.role == "ms")
                {
                    Assert.IsFalse(ti.sRGBTexture, t.file + " doğrusal");
                    Assert.AreEqual(TextureImporterAlphaSource.FromInput, ti.alphaSource, t.file);
                    Assert.IsFalse(ti.alphaIsTransparency, t.file);
                }
                if (t.role == "taban" || t.role == "isima") Assert.IsTrue(ti.sRGBTexture, t.file);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(t.file);
                Assert.AreEqual(t.w, tex.width, t.file + " NPOT büküm yok");
                Assert.AreEqual(t.h, tex.height, t.file);
            }
            Assert.AreEqual(15, normals);
            Assert.AreEqual(TextureWrapMode.Repeat, ((TextureImporter)AssetImporter.GetAtPath(Rev6Ek4MenuGlb.TextureDir + "/e4t_boru_taban.png")).wrapMode);
            Assert.AreEqual(TextureWrapMode.Repeat, ((TextureImporter)AssetImporter.GetAtPath(Rev6Ek4MenuGlb.TextureDir + "/e4t_dolap_montaj_plakasi_taban.png")).wrapMode);
        }

        [Test]
        public void MsTextures_AreBakedFromTheGlbMetallicRoughness()
        {
            // puantaj ön yüzü: metallicFactor 1 → R = B; duvar: metallicFactor 0 → R = 0 (MR'da B = 255 sabit, K34)
            CheckBake("puantaj_saati", 1, "e4t_puantaj_on_ms.png", 1f);
            CheckBake("duvar", 0, "e4t_duvar_ms.png", 0f);
            var wall = LoadPng(Path.Combine(Rev6Ek4MenuGlb.TextureDir, "e4t_duvar_ms.png"));
            try { Assert.IsTrue(wall.GetPixels32().All(p => p.r == 0), "duvarda MS R = 0"); }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void SceneRefs_ListsOutsideRefsInto_AndPlaceLikeMatchesWorldPose()
        {
            // Önizleme sahnesi: açık sahne kirlenmez
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject Make(string name, Transform parent)
                {
                    var go = new GameObject(name);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                    if (parent != null) go.transform.SetParent(parent, false);
                    return go;
                }
                var root = Make("kök", null);
                var inner = Make("iç", root.transform);
                var body = inner.AddComponent<Rigidbody>();
                var outside = Make("dış", null);
                outside.AddComponent<FixedJoint>().connectedBody = body;
                var refs = Rev6SceneRefs.RefsInto(root);
                Assert.AreEqual(1, refs.Count, string.Join("\n", refs));
                StringAssert.Contains("dış · FixedJoint", refs[0]);
                StringAssert.Contains("kök/iç", refs[0]);
                Assert.AreEqual(0, Rev6SceneRefs.RefsInto(outside).Count, "dışarıdan köke bağ yok (ebeveyn/çocuk bağı sayılmaz)");
                inner.AddComponent<FixedJoint>().connectedBody = outside.GetComponent<Rigidbody>();   // eklemin istediği gövde
                Assert.AreEqual(1, Rev6SceneRefs.RefsInto(root).Count, "kökün kendi içinden dışarı giden bağ sayılmaz");

                // Kopya yöntemi: düğüm eğik ve ölçekli bir ebeveynde, kopya birim olmayan başka bir tutucuda
                var glbRoot = Make("GLB_kok", null).transform;
                glbRoot.SetPositionAndRotation(new Vector3(2.2f, 0, 0.25f), Quaternion.Euler(0, 270, 0) * Quaternion.Euler(0, 180, 0));
                var node = Make("Node-10", glbRoot).transform;
                node.localPosition = new Vector3(0.59f, 1.55f, 0.22f);
                node.localRotation = Quaternion.Euler(0, 0, -250);
                node.localScale = new Vector3(1, 1.2f, 1);
                var pivot = Make("Pivot", null).transform;
                pivot.position = new Vector3(2.42f, 1.55f, -0.35f);
                pivot.localScale = new Vector3(2, 2, 2);
                var copy = Make("Akrep", pivot).transform;
                Rev6SceneRefs.PlaceLike(copy, node);
                Assert.Less(Vector3.Distance(node.position, copy.position), 1e-5f);
                Assert.Less(Quaternion.Angle(node.rotation, copy.rotation), 1e-3f);
                Assert.Less(Vector3.Distance(node.lossyScale, copy.lossyScale), 1e-5f);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 2. grup: yazılar (E1_plan §4)
        // ---------------------------------------------------------------------------------------------------------------------

        const string GirisScene = "Assets/Corrigible/Desk/Scenes/Giris.unity";
        const string LitTextShader = "TextMeshPro/SRP/TMP_SDF-URP Lit EnvK";
        const string TmpLitShader = "TextMeshPro/SRP/TMP_SDF-URP Lit";
        const string TextMatDir = "Assets/Corrigible/Desk/Art/Siginak/Materials/Text/";

        static SerializedProperty P(Object o, string f) => new SerializedObject(o).FindProperty(f);

        /// <summary>Hata işlevi (Abramowitz–Stegun 7.1.26, hata &lt; 1,5·10⁻⁷): gölge dokusunun kenar profili Φ için.</summary>
        static float Erf(float x)
        {
            float s = Mathf.Sign(x); x = Mathf.Abs(x);
            float t = 1 / (1 + 0.3275911f * x);
            float y = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * Mathf.Exp(-x * x);
            return s * y;
        }

        // E1 8a: sahne, profil ve varlık değerleri tokenla karşılaştırılır (8d kalibrasyonu yalnız token + sahneyi birlikte değiştirir).
        // Number'ın 0 yedeği eksik tokenı sessizce geçirmesin diye her okuma tokenın varlığını da sınar.
        static float Tok(string key)
        {
            Assert.IsTrue(SiginakTheme.Active.TryNumber(key, out var v), "token yok: " + key);
            return v;
        }

        static float RaidTok(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), "raid tokenı yok: " + key);
            return v;
        }

        static string TokText(string key)
        {
            Assert.IsTrue(SiginakTheme.Active.TryText(key, out var v), "token yok: " + key);
            return v;
        }

        static string TokHex(string key)
        {
            Assert.IsTrue(SiginakTheme.Active.TryGet(key, out var c), "token yok: " + key);
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }

        /// <summary>Giris'i eklemeli açar; dolabın iç kökü açık (M1'deki gibi) çalışır, sahne kaydedilmeden kapanır.</summary>
        static void WithMenu(Action<Transform, SettingsCabinet> body)
        {
            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                var wall = scene.GetRootGameObjects().Single(g => g.name == "Entrance").transform.Find("Menu wall");
                var cab = wall.GetComponentInChildren<SettingsCabinet>(true);
                ((GameObject)P(cab, "interior").objectReferenceValue).SetActive(true);
                body(wall, cab);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Yazının taban noktası (dünya): ortalıda satır tabanı ve yatay merkez, sola dayalıda ilk karakterin kalemi.</summary>
        static Vector3 Baseline(TMP_Text t, bool left)
        {
            t.ForceMeshUpdate(true, true);
            var info = t.textInfo;
            Assert.Greater(info.lineCount, 0, t.name);
            float x = left ? info.characterInfo[0].origin : t.rectTransform.rect.center.x;
            return t.transform.TransformPoint(new Vector3(x, info.lineInfo[0].baseline, 0));
        }

        /// <summary>Görünen karakterlerin mürekkep kutusu (dünya köşeleri).</summary>
        static IEnumerable<Vector3> InkCorners(TMP_Text t)
        {
            t.ForceMeshUpdate(true, true);
            var info = t.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                yield return t.transform.TransformPoint(c.bottomLeft);
                yield return t.transform.TransformPoint(c.topRight);
            }
        }

        /// <summary>
        /// §4 genel kurallar: Menu wall altındaki etkin her yazı (dolabın iç kökü açık sayılır) 3B TextMeshPro, lossy ölçek 1, shader
        /// TMP_SDF-URP Lit EnvK (8d alan 1b: TMP Lit'in proje kopyası, Occlusion ← _EnvK, Smoothness ← _Smoothness), otomatik boyut
        /// kapalı, taban hizası. Harf aralıklı yazıda kern yok (tasarımın Chrome canvas'ı harf aralığı
        /// varken çift aralığı uygulamaz). Kaldırılanlar yok: PUANTAJ saat gövdesinde değil, AYARLAR plakası, DİL · LANGUAGE (K5),
        /// VARDİYA, KYGA · SİVİL SAVUNMA, KOMUTAN, SIĞINAK 07; AYARLAR şablon yazısı (TXT_Stencil) ve eski SES · DİL plakası (TXT_LeafPlate)
        /// menü dolabı prefab'ında silinmiş: iç içe Rev3 dolap örneğinde removed-GameObject geçersiz kılması (ortak Rev3/cabinet prefab'ı ve
        /// DeskGame değişmez). Levhalarda otomatik boyut <c>menu.rev6.plates.autosize</c>. İPTAL EDİLİR fişinin yazısı (kapalı durur, yeni
        /// harekât kurulunca açılır) da kurala uyar: ölçeksiz tutucu "Fiş yazısı"nda (fişin gövdesi ×2,291 / ×2,054 / ×1,58), lossy 1, taban hizası.
        /// </summary>
        [Test]
        public void MenuTexts_AreLitUnscaledBaselineTmp_WithoutAutosize()
        {
            Assert.IsFalse(SiginakTheme.Active.Bool("menu.rev6.plates.autosize", true), "menu.rev6.plates.autosize false");
            WithMenu((wall, cab) =>
            {
                var all = wall.GetComponentsInChildren<TMP_Text>(false);
                Assert.GreaterOrEqual(all.Length, 40, "menü yazıları");
                foreach (var t in all)
                {
                    string at = t.name + " (" + t.text + ")";
                    Assert.IsInstanceOf<TextMeshPro>(t, at + " 3B");
                    Assert.AreEqual(1, t.transform.lossyScale.x, 0.01f, at + " lossy x");
                    Assert.AreEqual(1, t.transform.lossyScale.y, 0.01f, at + " lossy y");
                    Assert.AreEqual(LitTextShader, t.fontSharedMaterial.shader.name, at);
                    Assert.IsFalse(t.enableAutoSizing, at + " otomatik boyut");
                    CollectionAssert.Contains(new[] { TextAlignmentOptions.Baseline, TextAlignmentOptions.BaselineLeft, TextAlignmentOptions.BaselineRight }, t.alignment, at);
                    if (Mathf.Abs(t.characterSpacing) > 1e-4f) Assert.IsFalse(t.fontFeatures.Contains(OTL_FeatureTag.kern), at + ": harf aralığı varken kern yok");
                }
                Assert.IsNull(wall.Find("PunchClock/Body/TXT_Plate"), "PUANTAJ saat gövdesinin (×1,25) içinde değil");
                Assert.IsNotNull(wall.Find("Saat yazıları/TXT_Plate"));
                Assert.IsNull(wall.Find("ÇIKIŞ/TXT_Caution"), "DİKKAT ÇIKIŞ yazıları'nda");
                Assert.IsFalse(wall.GetComponentsInChildren<Transform>(true).Any(t => t.name == "AYARLAR plakası"), "AYARLAR plakası kalktı");
                var everyText = wall.GetComponentsInChildren<TMP_Text>(true);
                foreach (var gone in new[] { "DİL · LANGUAGE", "VARDİYA", "KYGA · SİVİL SAVUNMA", "KOMUTAN", "SIĞINAK 07" })
                    Assert.IsFalse(everyText.Any(t => t.text == gone), gone + " kalktı");
                foreach (var old in new[] { "TXT_Stencil", "TXT_LeafPlate" })
                    Assert.IsFalse(wall.GetComponentsInChildren<Transform>(true).Any(t => t.name == old), old + " sahnede yok (silindi, kapalı değil)");

                // İPTAL EDİLİR fişi: kapalı durduğu için yukarıdaki etkin yazı taramasına girmez, ayrıca sınanır
                var clock = wall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TimeClock>(true)).Single();
                var stamp = (TMP_Text)P(clock, "voidText").objectReferenceValue;
                Assert.IsInstanceOf<TextMeshPro>(stamp, "fiş yazısı 3B");
                Assert.AreEqual("TXT_Stamp", stamp.name);
                Assert.AreEqual("Fiş yazısı", stamp.transform.parent.name, "fiş yazısı ölçeksiz tutucuda");
                Assert.IsTrue(stamp.transform.IsChildOf(((GameObject)P(clock, "voidTag").objectReferenceValue).transform), "fişle birlikte açılır ve kapanır");
                Assert.Less((stamp.transform.parent.lossyScale - Vector3.one).magnitude, 1e-4f, "tutucunun lossy ölçeği 1");
                Assert.AreEqual(Vector3.one, stamp.transform.localScale, "yazının kendi ölçeği 1");
                Assert.Less((stamp.transform.lossyScale - Vector3.one).magnitude, 1e-4f, "fiş yazısı lossy 1");
                Assert.AreEqual(TextAlignmentOptions.Baseline, stamp.alignment, "fiş yazısı taban hizalı");
                Assert.IsFalse(stamp.enableAutoSizing);
                Assert.AreEqual(LitTextShader, stamp.fontSharedMaterial.shader.name);
                var slipModel = stamp.GetComponentInParent<Rev3Model>(true);
                Assert.AreSame(stamp, slipModel.Slot("TXT_Stamp").Text, "Rev3 yuvası yeni yazıyı gösterir");
            });

            // Prefab düzeyi: menü dolabının iç içe Rev3 örneğinde iki yazı silinmiş; ortak Rev3 prefab'ında duruyor (DeskGame değişmez)
            var menuCabinet = AssetDatabase.LoadAssetAtPath<GameObject>(MenuCabinetPrefab);
            var inner = menuCabinet.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "SettingsCabinetMenu");
            CollectionAssert.AreEquivalent(new[] { "TXT_Stencil", "TXT_LeafPlate" },
                PrefabUtility.GetRemovedGameObjects(inner.gameObject).Select(r => r.assetGameObject.name), "removed-GameObject geçersiz kılmaları");
            var shared = AssetDatabase.LoadAssetAtPath<GameObject>(SharedCabinetPrefab);
            foreach (var old in new[] { "TXT_Stencil", "TXT_LeafPlate" })
                Assert.IsTrue(shared.GetComponentsInChildren<Transform>(true).Any(t => t.name == old), old + " ortak Rev3/cabinet prefab'ında durur");
        }

        const string MenuCabinetPrefab = "Assets/Corrigible/Desk/Prefabs/Siginak/SettingsCabinetMenu.prefab";
        const string SharedCabinetPrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/cabinet/SettingsCabinetMenu.prefab";

        /// <summary>
        /// Yazı tablosu (E1_plan §4, yazi.md §2): dünya taban noktası (±0,3 mm), punto = em × 10, harf aralığı, renk, malzeme, hiza. Başlık,
        /// 2. geçiş, altyazı ve levha satırlarının punto, harf aralığı, renk ve alfası tokenlardan (<c>menu.rev6.title</c>, <c>.subtitle</c>,
        /// <c>.plates</c>; 8a): kalibrasyon token ile sahneyi birlikte değiştirir.
        /// </summary>
        static (string path, Vector3 at, float size, float cs, string hex, float alpha, string mat, bool left, string loc)[] Table()
        {
            const string R = "menu.rev6.";
            float title = Tok(R + "title.fontSize"), titleCs = Tok(R + "title.trackEm") * 100, ghostCs = Tok(R + "title.ghostPass.trackEm") * 100;
            string ink = TokHex(R + "title.ink");
            float sub = Tok(R + "subtitle.fontSize"), subCs = Tok(R + "subtitle.trackEm") * 100;
            float main = Tok(R + "plates.mainFontSize"), mainCs = Tok(R + "plates.mainTrackMm") / Tok(R + "plates.mainCapMm") * 100, line = Tok(R + "plates.subFontSizeMax");
            string mainInk = TokHex(R + "plates.ink[0]"), lineInk = TokHex(R + "plates.ink[1]");
            return new (string, Vector3, float, float, string, float, string, bool, string)[]
            {
            ("Title root/TitleStencil/Body/TXT_Title", new Vector3(2.2005f, 2.4400f, 0.2500f), title, titleCs, ink, 1, "BSS-ExtraBold SDF URP Lit Duvar", false, null),
            ("Title root/TXT_Title · 2. geçiş", new Vector3(2.2006f, 2.4400f, 0.2500f), title, ghostCs, ink, Tok(R + "title.ghostPass.alpha"), "BSS-ExtraBold SDF URP Lit Sprey", false, null),
            ("Title root/TXT_Subtitle", new Vector3(2.2005f, 2.2940f, 0.2500f), sub, subCs, ink, 1, "CP-Bold SDF URP Lit Duvar", false, "SIĞINAK 07 · KYGA SİVİL SAVUNMA"),
            ("Levha · DEVAM/TXT_Main", new Vector3(2.2067f, 0.9660f, -0.6301f), main, mainCs, mainInk, 1, "CP-Bold SDF URP Lit Menu", false, "DEVAM"),
            ("Levha · YENİ HAREKÂT/TXT_Main", new Vector3(2.2067f, 0.9660f, -0.0900f), main, mainCs, mainInk, 1, "CP-Bold SDF URP Lit Menu", false, "YENİ HAREKÂT"),
            ("Levha · AYARLAR/TXT_Main", new Vector3(2.2067f, 0.9660f, 0.6000f), main, mainCs, mainInk, 1, "CP-Bold SDF URP Lit Menu", false, "AYARLAR"),
            ("Levha · ÇIKIŞ/TXT_Main", new Vector3(2.2067f, 0.9660f, 1.1401f), main, mainCs, mainInk, 1, "CP-Bold SDF URP Lit Menu", false, "ÇIKIŞ"),
            ("Levha · DEVAM/TXT_Sub", new Vector3(2.2067f, 0.9050f, -0.6298f), line, 0, lineInk, 1, "LF-SemiBold SDF URP Lit", false, "kartını saate bas"),
            ("Levha · YENİ HAREKÂT/TXT_Sub", new Vector3(2.2067f, 0.9050f, -0.0901f), line, 0, lineInk, 1, "LF-SemiBold SDF URP Lit", false, "boş kartı saate bas"),
            ("Levha · AYARLAR/TXT_Sub", new Vector3(2.2067f, 0.9050f, 0.6001f), line, 0, lineInk, 1, "LF-SemiBold SDF URP Lit", false, "ses · dil"),
            ("Levha · ÇIKIŞ/TXT_Sub", new Vector3(2.2067f, 0.9050f, 1.1398f), line, 0, lineInk, 1, "LF-SemiBold SDF URP Lit", false, "ana şalteri indir"),
            ("Saat yazıları/TXT_Plate", new Vector3(2.4247f, 1.2362f, -0.3444f), 0.26f, 9.62f, "#25221D", 1, "CP-Bold SDF URP Lit Menu", false, "PUANTAJ"),
            ("Saat yazıları/TXT_Pencere1", new Vector3(2.4321f, 1.3118f, -0.4046f), 0.19f, 0, "#1A1814", 1, "CP-Bold SDF URP Lit Menu", false, null),
            ("Saat yazıları/TXT_Pencere2", new Vector3(2.4321f, 1.3120f, -0.3446f), 0.19f, 0, "#1A1814", 1, "CP-Bold SDF URP Lit Menu", false, null),
            ("Saat yazıları/TXT_Pencere3", new Vector3(2.4321f, 1.3122f, -0.2846f), 0.19f, 0, "#1A1814", 1, "CP-Bold SDF URP Lit Menu", false, null),
            ("ÇIKIŞ yazıları/TXT_Caution", new Vector3(2.4011f, 1.3931f, 1.2258f), 0.1948f, 7.7f, "#151310", 1, "LF-Bold SDF URP Lit", false, "DİKKAT"),
            ("SettingsCabinet/Dolap · kapalı/TXT_SES · DİL", new Vector3(2.4236f, 1.5561f, 0.6231f), 0.1771f, 9.3f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "SES · DİL"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_SES · DİL", new Vector3(2.4256f, 1.5558f, 0.6200f), 0.1771f, 9.3f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "SES · DİL"),
            ("SettingsCabinet/Interior/Etiketler/TXT_GENEL", new Vector3(2.2336f, 1.3805f, 0.4520f), 0.1646f, 9.9f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "GENEL"),
            ("SettingsCabinet/Interior/Etiketler/TXT_MÜZİK", new Vector3(2.2336f, 1.3805f, 0.5640f), 0.1646f, 9.9f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "MÜZİK"),
            ("SettingsCabinet/Interior/Etiketler/TXT_ORTAM", new Vector3(2.2336f, 1.3805f, 0.6760f), 0.1646f, 9.9f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "ORTAM"),
            ("SettingsCabinet/Interior/Etiketler/TXT_EFEKT", new Vector3(2.2336f, 1.3805f, 0.7880f), 0.1646f, 9.9f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "EFEKT"),
            ("SettingsCabinet/Interior/Etiketler/TXT_SES", new Vector3(2.2336f, 1.1981f, 0.4550f), 0.1759f, 9.3f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "SES"),
            ("SettingsCabinet/Interior/Etiketler/TXT_YALNIZ OYUNDA", new Vector3(2.2336f, 1.1995f, 0.7880f), 0.1396f, 11.8f, "#EFEEE9", 1, "CP-Bold SDF URP Lit Etiket", false, "YALNIZ OYUNDA"),
            ("SettingsCabinet/Interior/Etiketler/TXT_KAPALI", new Vector3(2.2320f, 1.3249f, 0.4317f), 0.1398f, 0, "#ECEBE6", 1, "LF-Bold SDF URP Lit Etiket", false, null),
            ("SettingsCabinet/Interior/Etiketler/TXT_AÇIK", new Vector3(2.2320f, 1.3249f, 0.4806f), 0.1422f, 0, "#ECEBE6", 1, "LF-Bold SDF URP Lit Etiket", false, null),
            ("SettingsCabinet/Interior/Etiketler/TXT_TÜRKÇE", new Vector3(2.2320f, 1.3249f, 0.5950f), 0.1398f, 0, "#ECEBE6", 1, "LF-Bold SDF URP Lit Etiket", false, null),
            ("SettingsCabinet/Interior/Etiketler/TXT_ENGLISH", new Vector3(2.2320f, 1.3249f, 0.6610f), 0.1398f, 0, "#ECEBE6", 1, "LF-Bold SDF URP Lit Etiket", false, null),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_AYAR KARTI", new Vector3(2.3890f, 1.3743f, 0.7556f), 0.2067f, 9.38f, "#22201C", 1, "CP-Bold SDF URP Lit Menu", true, "AYAR KARTI"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_Satır1", new Vector3(2.3890f, 1.3388f, 0.7556f), 0.1744f, 0, "#2C2924", 1, "LF-SemiBold SDF URP Lit", true, "Sürgüler: kanal sesi (0–10)"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_Satır2", new Vector3(2.3890f, 1.3091f, 0.7556f), 0.1744f, 0, "#2C2924", 1, "LF-SemiBold SDF URP Lit", true, "SES: bütün kanallar açık / kapalı"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_Satır3", new Vector3(2.3890f, 1.2794f, 0.7556f), 0.1744f, 0, "#2C2924", 1, "LF-SemiBold SDF URP Lit", true, "DİL: Türkçe · English"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_Satır4", new Vector3(2.3890f, 1.2512f, 0.7556f), 0.155f, 0, "#2C2924", 1, "LF-SemiBold SDF URP Lit", true, "ÇÖZÜNÜRLÜK: baskın tahtası 1× / 2×"),
            ("SettingsCabinet/Interior/Pivot_kapak/TXT_Satır5", new Vector3(2.3890f, 1.2230f, 0.7556f), 0.1744f, 0, "#2C2924", 1, "LF-SemiBold SDF URP Lit", true, "Dönmek için kapağı kapat."),
            };
        }

        /// <summary>
        /// Yazılar tablodaki yerinde ve stilinde (E1_plan §4; harf aralığı K13, başlığın 2. geçişi K14: sıra +1, α 0,26, yumuşak malzeme).
        /// Çevrilen sabit yazılar DeskLocText taşır; KAPALI / AÇIK CabinetToggle'ın yeni yazılarıdır (switch bağlamı), TÜRKÇE / ENGLISH
        /// sabittir. Yazılar birim tutucularda (Saat yazıları, ÇIKIŞ yazıları, Interior/Etiketler, Pivot_kapak, Dolap · kapalı).
        /// </summary>
        [Test]
        public void MenuTexts_SitOnTheirSurfaces_WithThePlanStyle()
        {
            WithMenu((wall, cab) =>
            {
                foreach (var e in Table())
                {
                    var tr = wall.Find(e.path);
                    Assert.IsNotNull(tr, e.path);
                    var t = tr.GetComponent<TextMeshPro>();
                    Assert.Less(Vector3.Distance(e.at, Baseline(t, e.left)) * 1000, 0.3f, e.path + " taban noktası (mm)");
                    Assert.AreEqual(e.size, t.fontSize, 1e-5f, e.path + " punto");
                    Assert.AreEqual(e.cs, t.characterSpacing, 1e-4f, e.path + " harf aralığı");
                    Assert.AreEqual(e.hex, "#" + ColorUtility.ToHtmlStringRGB(t.color), e.path + " renk");
                    Assert.AreEqual(e.alpha, t.color.a, 0.005f, e.path + " alfa");
                    Assert.AreEqual(e.mat, t.fontSharedMaterial.name, e.path);
                    Assert.AreEqual(e.left ? TextAlignmentOptions.BaselineLeft : TextAlignmentOptions.Baseline, t.alignment, e.path);
                    var loc = t.GetComponent<DeskLocText>();
                    if (e.loc == null) Assert.IsNull(loc, e.path + ": DeskLocText olmamalı");
                    else { Assert.IsNotNull(loc, e.path); Assert.AreEqual(e.loc, loc.Source, e.path); }
                    for (var x = t.transform.parent; x != wall; x = x.parent)
                        Assert.Less((x.lossyScale - Vector3.one).magnitude, 1e-4f, e.path + ": ebeveyn " + x.name + " ölçekli");
                }
                var title = wall.Find("Title root/TitleStencil/Body/TXT_Title").GetComponent<TextMeshPro>();
                Assert.AreEqual(title.sortingOrder + 1, wall.Find("Title root/TXT_Title · 2. geçiş").GetComponent<TextMeshPro>().sortingOrder, "2. geçiş üstte");
                var spray = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Siginak/Materials/Text/BSS-ExtraBold SDF URP Lit Sprey.mat");
                Assert.Greater(spray.GetVector("_Softness").x, 0.5f, "2. geçiş yumuşak (σ 5 mm)");
                Assert.AreEqual(0, spray.GetColor("_UnderlayColor").a, "2. geçişte alt katman yok");
                foreach (var (name, _) in MenuTextMaterials)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(TextMatDir + name + ".mat");
                    Assert.IsNotNull(m, name);
                    Assert.AreEqual(LitTextShader, m.shader.name, name);
                    var spec = m.GetColor("_SpecularColor");
                    Assert.AreEqual(0, spec.r + spec.g + spec.b, 1e-6f, name + ": speküler yok (mat boya)");
                }
                var sound = (CabinetToggle)P(cab, "sound").objectReferenceValue;
                Assert.AreSame(wall.Find("SettingsCabinet/Interior/Etiketler/TXT_KAPALI").GetComponent<TMP_Text>(), P(sound, "offLabel").objectReferenceValue);
                Assert.AreSame(wall.Find("SettingsCabinet/Interior/Etiketler/TXT_AÇIK").GetComponent<TMP_Text>(), P(sound, "onLabel").objectReferenceValue);
                // Kart, damga satırları ve İPTAL fişi de Lit
                foreach (var t in wall.GetComponentsInChildren<TMP_Text>(true).Where(x => x.GetComponentInParent<Rev3Model>(true) != null && x.GetComponentInParent<Rev3Model>(true).ModelName == "ShiftCard" || x.name == "TXT_Stamp"))
                    Assert.AreEqual(LitTextShader, t.fontSharedMaterial.shader.name, t.name);
            });
        }

        /// <summary>Menünün TMP Lit malzemeleri ve grupları (8d alan 1b; <c>menu.rev6.textEnvK</c> / <c>.textSmoothness</c>).</summary>
        static readonly (string name, string group)[] MenuTextMaterials =
        {
            ("BSS-ExtraBold SDF URP Lit Duvar", "wall"), ("BSS-ExtraBold SDF URP Lit Sprey", "wall"), ("CP-Bold SDF URP Lit Duvar", "wall"),
            ("CP-Bold SDF URP Lit Menu", "surface"), ("LF-SemiBold SDF URP Lit", "surface"), ("LF-Bold SDF URP Lit", "surface"),
            ("CP-Regular SDF URP Lit", "surface"), ("CP-Bold SDF URP Lit Etiket", "label"), ("LF-Bold SDF URP Lit Etiket", "label"),
        };

        /// <summary>
        /// 8d alan 1b (kalibrasyon.md tur 2–5): menü yazılarının ortamı ve düzgünlüğü. Shader TMP_SDF-URP Lit EnvK, TMP grafiğinin proje
        /// kopyası (<c>Art/Rev6/Ek4/Menu</c>): Occlusion ← <c>_EnvK</c>, Smoothness ← <c>_Smoothness</c>; varsayılanları (1; 0,5) TMP
        /// grafiğiyle aynı. Malzemelerde değer = token (gruplar: wall duvara boyalı yazılar, surface levha / saat / kart / fiş / DİKKAT, label
        /// dolabın kazınmış etiketleri). DeskGame'in de kullandığı BSS-ExtraBold ve CP-Bold Lit malzemeleri TMP grafiğinde kalır, envK
        /// taşımaz (oda değişmez). Menüde etkin her yazı (iç kök açık) bu dokuz malzemeden birini kullanır.
        /// </summary>
        [Test]
        public void MenuTextMaterials_EnvKAndSmoothness_FollowTokens()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu/TMP_SDF-URP Lit EnvK.shadergraph");
            Assert.IsNotNull(shader, "EnvK grafiği");
            Assert.AreEqual(LitTextShader, shader.name);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "derleme hatası");
            int envK = shader.FindPropertyIndex("_EnvK"), smooth = shader.FindPropertyIndex("_Smoothness");
            Assert.GreaterOrEqual(envK, 0, "_EnvK"); Assert.GreaterOrEqual(smooth, 0, "_Smoothness");
            Assert.AreEqual(1f, shader.GetPropertyDefaultFloatValue(envK), "_EnvK varsayılanı 1 (TMP grafiği)");
            Assert.AreEqual(0.5f, shader.GetPropertyDefaultFloatValue(smooth), 1e-6f, "_Smoothness varsayılanı 0,5 (TMP grafiğinin sabiti)");
            foreach (var (name, group) in MenuTextMaterials)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(TextMatDir + name + ".mat");
                Assert.IsNotNull(m, name);
                Assert.AreSame(shader, m.shader, name);
                Assert.AreEqual(Tok("menu.rev6.textEnvK." + group), m.GetFloat("_EnvK"), 1e-5f, name + " _EnvK");
                Assert.AreEqual(Tok("menu.rev6.textSmoothness." + group), m.GetFloat("_Smoothness"), 1e-5f, name + " _Smoothness");
            }
            foreach (var shared in new[] { "BSS-ExtraBold SDF URP Lit", "CP-Bold SDF URP Lit" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(TextMatDir + shared + ".mat");
                Assert.AreEqual(TmpLitShader, m.shader.name, shared + " DeskGame'le ortak: TMP grafiğinde kalır");
                Assert.IsFalse(m.HasProperty("_EnvK"), shared + ": envK yok");
            }
            var names = MenuTextMaterials.Select(x => x.name).ToList();
            WithMenu((wall, cab) =>
            {
                foreach (var t in wall.GetComponentsInChildren<TMP_Text>(false))
                    CollectionAssert.Contains(names, t.fontSharedMaterial.name, t.name + " (" + t.text + ")");
            });
        }

        /// <summary>
        /// M1 okunurluğu (E1_plan §4, K6–K8): dolabın M1 pozundan (EntranceController.cabinetPose; fiziksel kamera, 1920×1080, dikey FOV,
        /// lens kaydırması) etiketlerin ekrandaki puntosu (em, punto taramasının ölçüsü) ≥ <c>menu.rev6.cabinet.labelMinPx</c> (16).
        /// KAPALI, TÜRKÇE, ENGLISH ve YALNIZ OYUNDA eşikte tasarlandı (16,00–16,02 px); ölçünün kayan nokta payı 0,01 px. AYAR KARTI ve
        /// satırları kapak açık (+118°) ölçülür.
        /// </summary>
        [Test]
        public void Cabinet_M1Labels_ReadAtLeast16Px()
        {
            WithMenu((wall, cab) =>
            {
                float min = SiginakTheme.Active.NumberOf("menu.rev6.cabinet.labelMinPx", -1);
                Assert.AreEqual(16, min);
                var ctrl = wall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EntranceController>(true)).Single();
                var pose = P(ctrl, "cabinetPose");
                var anchor = (Transform)pose.FindPropertyRelative("anchor").objectReferenceValue;
                var go = new GameObject("M1 ölçü") { hideFlags = HideFlags.HideAndDontSave };
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
                cam.usePhysicalProperties = true;
                cam.sensorSize = new Vector2(36, 20.25f);
                cam.gateFit = Camera.GateFitMode.Vertical;
                cam.focalLength = Camera.FieldOfViewToFocalLength(pose.FindPropertyRelative("fieldOfView").floatValue, 20.25f);
                cam.lensShift = new Vector2(0, pose.FindPropertyRelative("lensShiftY").floatValue);
                cam.nearClipPlane = 0.03f;
                go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                var hinge = (Transform)P(cab, "leafHinge").objectReferenceValue;
                try
                {
                    var labels = new[] { "GENEL", "MÜZİK", "ORTAM", "EFEKT", "SES", "YALNIZ OYUNDA", "KAPALI", "AÇIK", "TÜRKÇE", "ENGLISH" };
                    foreach (var n in labels)
                    {
                        var t = wall.Find("SettingsCabinet/Interior/Etiketler/TXT_" + n).GetComponent<TMP_Text>();
                        var (px, _) = SiginakTextScan.MeasureWorld(t, new[] { ("M1", cam) }, true, false);
                        Assert.GreaterOrEqual(px, min - 0.01f, n + " M1'de (px)");
                    }
                    hinge.localRotation = Quaternion.Euler(0, P(cab, "leafOpenDeg").floatValue, 0);
                    foreach (var n in new[] { "TXT_AYAR KARTI", "TXT_Satır1", "TXT_Satır2", "TXT_Satır3", "TXT_Satır4", "TXT_Satır5" })
                    {
                        var t = hinge.Find(n).GetComponent<TMP_Text>();
                        var (px, _) = SiginakTextScan.MeasureWorld(t, new[] { ("M1", cam) }, true, false);
                        Assert.GreaterOrEqual(px, min, n + " kapak açıkken M1'de (px)");
                    }
                }
                finally
                {
                    var rt = cam.targetTexture; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
                }
            });
        }

        /// <summary>
        /// EN genişlemeleri (K16, PROMPT §2.8): LocVariant İngilizcede punto küçültmeden yüzeyi genişletir. Değerler <c>menu.rev6.en</c>
        /// tokenıyla aynı: PUANTAJ plakası ×1,283 ve krom çerçeve ×1,270 (EN dokusu), SES · DİL etiketi iki yapıda gövde ×1,571 / yüz ×1,577
        /// (EN dokusu), yalnız ORTAM etiketi ×1,07 (EN dokusu), CAUTION kutusu yalnız İngilizcede. İngilizce metinlerin
        /// mürekkebi genişleyen yüzeyin içinde kalır; Türkçeye dönünce her şey kayıtlı hâline döner. Oyunun adı 23 Aralık 2026'dan beri iki
        /// dilde CORRIGIBLE: başlığın EN damlaları (CORRIGIBLE'ın harflerine göre) iki dilde açık, TR damlaları kapalı ve LocVariant'ta değil.
        /// </summary>
        [Test]
        public void LocVariant_English_WidensTheSurfaces_TextKeepsItsSize()
        {
            WithMenu((wall, cab) =>
            {
                var T = SiginakTheme.Active;
                var variants = wall.GetComponentsInChildren<LocVariant>(true);
                Assert.AreEqual(2, variants.Length, "menü ve dolap");
                Transform clock = wall.Find("GLB_kok/puantaj_saati"), closed = wall.Find("SettingsCabinet/Dolap · kapalı/GLB_kok_kapali/ayarlar_dolabi"),
                    leaf = wall.Find("SettingsCabinet/Interior/Pivot_kapak/ayarlar_dolabi_kapak"), body = wall.Find("SettingsCabinet/Interior/GLB_kok_govde/ayarlar_dolabi_govde");
                var expect = new (Transform node, float x, string enMat)[]
                {
                    (clock.Find("Node-19"), T.Number("menu.rev6.en.timeClock.plateX"), "e4m_MAT11_puantaj_plaka_EN"),
                    (clock.Find("Node-18"), T.Number("menu.rev6.en.timeClock.frameX"), null),
                    (closed.Find("Node-23"), T.Number("menu.rev6.en.soundLanguage.bodyX"), null),
                    (closed.Find("Node-24"), T.Number("menu.rev6.en.soundLanguage.faceX"), "e4m_MAT22_dolap_kapak_etiketi_EN"),
                    (leaf.Find("Node-21"), T.Number("menu.rev6.en.soundLanguage.bodyX"), null),
                    (leaf.Find("Node-22"), T.Number("menu.rev6.en.soundLanguage.faceX"), "e4m_MAT22_dolap_kapak_etiketi_EN"),
                    (body.Find("Node-75"), T.Number("menu.rev6.en.ambience.x"), null),
                    (body.Find("Node-76"), T.Number("menu.rev6.en.ambience.x"), "e4m_MAT22_dolap_kanal_etiketi_EN"),
                };
                // Token kendi içinde tutarlı: X ölçeği = EN genişliği / TR genişliği (mm)
                foreach (var (x, mm) in new[] { ("timeClock.plateX", "timeClock.plateMm"), ("timeClock.frameX", "timeClock.frameMm"), ("soundLanguage.bodyX", "soundLanguage.bodyMm"),
                             ("soundLanguage.faceX", "soundLanguage.faceMm"), ("ambience.x", "ambience.bodyMm") })
                    Assert.AreEqual(Tok("menu.rev6.en." + mm + "[1]") / Tok("menu.rev6.en." + mm + "[0]"), Tok("menu.rev6.en." + x), 1e-3f, "menu.rev6.en." + x);
                var trMats = expect.Select(e => e.node.GetComponent<Renderer>().sharedMaterial).ToArray();
                var box = wall.Find("ÇIKIŞ yazıları/CAUTION kutusu").gameObject;
                var dripTr = wall.Find("Title root/Damlalar · TR").gameObject;
                var dripEn = wall.Find("Title root/Damlalar · EN").gameObject;
                // Kayıtlı hâl Türkçedir
                foreach (var e in expect) Assert.Less((e.node.localScale - Vector3.one).magnitude, 1e-4f, e.node.name);
                Assert.IsFalse(box.activeSelf); Assert.IsFalse(dripTr.activeSelf, "TR damlaları kapalı"); Assert.IsTrue(dripEn.activeSelf, "EN damlaları iki dilde");
                foreach (var v in variants)
                    for (int i = 0; i < v.Count; i++)
                        Assert.IsFalse(v.At(i).enOnly == dripEn || v.At(i).trOnly == dripTr, "başlık damlaları dile bağlı değil");
                var boxSize = T.Vector("menu.rev6.en.caution.boxM");
                Assert.AreEqual(boxSize.x, box.transform.lossyScale.x, 1e-4f); Assert.AreEqual(boxSize.y, box.transform.lossyScale.y, 1e-4f);
                Assert.AreEqual("e4m_MAT03_cikis_dikkat_EN", box.GetComponent<Renderer>().sharedMaterial.name);
                Assert.AreEqual(T.Number("menu.rev6.en.titleDrips.trSizeM[0]"), dripTr.transform.lossyScale.x, 1e-5f);
                Assert.AreEqual(T.Number("menu.rev6.en.titleDrips.enSizeM[0]"), dripEn.transform.lossyScale.x, 1e-5f);
                Assert.AreEqual("e4m_baslik_damla_EN", dripEn.GetComponent<Renderer>().sharedMaterial.name);
                foreach (var q in new[] { box, dripTr, dripEn }) Assert.IsNull(q.GetComponent<Collider>(), q.name + ": tıklamayı kesmez");

                var texts = new (string path, string surface, Func<Transform> face)[]
                {
                    ("Saat yazıları/TXT_Plate", "PUANTAJ", () => clock.Find("Node-19")),
                    ("SettingsCabinet/Dolap · kapalı/TXT_SES · DİL", "SES · DİL", () => closed.Find("Node-24")),
                    ("SettingsCabinet/Interior/Pivot_kapak/TXT_SES · DİL", "SES · DİL", () => leaf.Find("Node-22")),
                    ("SettingsCabinet/Interior/Etiketler/TXT_ORTAM", "ORTAM", () => body.Find("Node-76")),
                    ("ÇIKIŞ yazıları/TXT_Caution", "DİKKAT", () => box.transform),
                };
                var sizes = texts.Select(x => wall.Find(x.path).GetComponent<TMP_Text>().fontSize).ToArray();
                foreach (var v in variants) v.Apply(true);
                try
                {
                    for (int i = 0; i < expect.Length; i++)
                    {
                        var e = expect[i];
                        Assert.AreEqual(e.x, e.node.localScale.x, 1e-5f, e.node.parent.name + "/" + e.node.name + " EN genişliği");
                        Assert.AreEqual(1, e.node.localScale.y, 1e-6f);
                        Assert.AreEqual(e.enMat ?? trMats[i].name, e.node.GetComponent<Renderer>().sharedMaterial.name, e.node.name + " malzemesi");
                    }
                    Assert.IsTrue(box.activeSelf, "CAUTION kutusu EN'de açık"); Assert.IsFalse(dripTr.activeSelf); Assert.IsTrue(dripEn.activeSelf);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        var t = wall.Find(texts[i].path).GetComponent<TMP_Text>();
                        t.text = DeskLoc.Instance.In(texts[i].surface, Corrigible.Core.Loc.English);
                        Assert.AreNotEqual(texts[i].surface, t.text, "çevirisi var");
                        Assert.AreEqual(sizes[i], t.fontSize, 1e-6f, t.text + ": punto küçülmez");
                        var b = texts[i].face().GetComponent<Renderer>().bounds;
                        float z0 = InkCorners(t).Min(p => p.z), z1 = InkCorners(t).Max(p => p.z);
                        Assert.GreaterOrEqual(z0, b.min.z, t.text + ": sol uç yüzeyde");
                        Assert.LessOrEqual(z1, b.max.z, t.text + ": sağ uç yüzeyde");
                    }
                }
                finally { foreach (var v in variants) v.Apply(false); }
                for (int i = 0; i < expect.Length; i++)
                {
                    Assert.Less((expect[i].node.localScale - Vector3.one).magnitude, 1e-4f, "TR'ye dönüş");
                    Assert.AreSame(trMats[i], expect[i].node.GetComponent<Renderer>().sharedMaterial);
                }
                Assert.IsFalse(box.activeSelf); Assert.IsFalse(dripTr.activeSelf); Assert.IsTrue(dripEn.activeSelf);
            });
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 2b. grup: yerleşim (E1_plan §3b ve §8a: menu.rev6.card)
        // ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// İki vardiya kartı <c>menu.rev6.card</c> tokenında (3b; K2, K10, K52): kök ölçek 1; yüz dörtgeni (Body/Tilt/Yüz) sizeMm, merkezi
        /// centerV014 / centerV001'de (±0,1 mm; GLB düğüm 7); Menu wall'a göre yalnız Z dönüşü rollDeg (±0,01°). DEVAM kartında stampRows.count
        /// damga satırı, kart yerelinde sağ sütun x, tabanlar y0 − dy·i (±0,1 mm); boş kartın ilk satırı (freshRow) aynı yerde.
        /// </summary>
        [Test]
        public void Layout_ShiftCards_MatchTheCardToken()
        {
            const string C = "menu.rev6.card.";
            WithMenu((wall, cab) =>
            {
                var clock = wall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TimeClock>(true)).Single();
                var size = new Vector2(Tok(C + "sizeMm[0]"), Tok(C + "sizeMm[1]")) / 1000f;
                foreach (var (field, center, roll) in new[] { ("card", "centerV014", 0), ("blank", "centerV001", 1) })
                {
                    var card = (Transform)P(clock, field).objectReferenceValue;
                    Assert.Less((card.lossyScale - Vector3.one).magnitude, 1e-4f, field + ": kök ölçek 1");
                    var face = card.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Yüz");
                    Assert.AreEqual(size.x, face.lossyScale.x, 1e-5f, field + " yüz genişliği");
                    Assert.AreEqual(size.y, face.lossyScale.y, 1e-5f, field + " yüz yüksekliği");
                    var want = new Vector3(Tok(C + center + "[0]"), Tok(C + center + "[1]"), Tok(C + center + "[2]"));
                    Assert.Less(Vector3.Distance(want, face.position) * 1000, 0.1f, field + " yüz merkezi (mm)");
                    var rel = Quaternion.Inverse(wall.rotation) * card.rotation;
                    Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 0, Tok(C + "rollDeg[" + roll + "]")), rel), 0.01f, field + ": Menu wall'a göre yalnız Z dönüşü");
                }
                var main = (Transform)P(clock, "card").objectReferenceValue;
                var rows = P(clock, "stampRows");
                Assert.AreEqual((int)Tok(C + "stampRows.count"), rows.arraySize, "damga satırı sayısı");
                float x = Tok(C + "stampRows.x"), y0 = Tok(C + "stampRows.y0"), dy = Tok(C + "stampRows.dy");
                for (int i = 0; i < rows.arraySize; i++)
                {
                    var r = (TMP_Text)rows.GetArrayElementAtIndex(i).objectReferenceValue;
                    var l = main.InverseTransformPoint(r.transform.position);
                    Assert.AreEqual(x, l.x, 1e-4f, r.name + ": sağ (damga) sütun");
                    Assert.AreEqual(y0 - dy * i, l.y, 1e-4f, r.name + " tabanı");
                }
                var fresh = (TMP_Text)P(clock, "freshRow").objectReferenceValue;
                var fl = ((Transform)P(clock, "blank").objectReferenceValue).InverseTransformPoint(fresh.transform.position);
                Assert.AreEqual(x, fl.x, 1e-4f, "boş kartın ilk satırı: sütun");
                Assert.AreEqual(y0, fl.y, 1e-4f, "boş kartın ilk satırı: taban");
            });
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 3. grup: ışık, ortam, son işlem, renderer ve Rev6SonDriver (E1_plan §5a–5f)
        // ---------------------------------------------------------------------------------------------------------------------

        const string GirisLightingDir = "Assets/Corrigible/Desk/Scenes/Giris";
        /// <summary>Giris'in gökyüzü dönüşü (E1 5a ölçümü, K21): duvar normali Unity +x, HDR'nin −z'sini (tasarımın three +z'si, E/π 1,3845) görür.</summary>
        const float GirisSkyRotation = 90f;

        /// <summary>
        /// §5b ışık tablosu (PROMPT §4.0; E1 8a: sahne = <c>menu.rev6.lights</c>): beş spotun şiddeti (three ÷ π; kabin lambasınınki
        /// SettingsCabinet'in token anahtarıyla da okunur, K24), rengi, menzili, dış açısı ve iç açı = dış − innerGapDeg ile çerezi (birebir
        /// ad), gölge Soft · Custom (tier −1 ve Light.shadowResolution; URP 17.3 UniversalRenderPipeline.cs:1868 bunu okur) · usePipelineSettings
        /// false (sapma ışıktan) · yakın düzlem; iki lamba dolgusu (Point, gölgesiz). Levha dolgusu kapalı (token kaldırıldı) ve ışık gruplarında
        /// yok (titleLights = Başlık lekesi, fillLights = Uzak dolgu; adım 7); K23 (m1ShadowOff): dolap açıkken Başlık lekesinin gölgesi
        /// kapanır, gölgeli ışık M0'da da M1'de de 4 ve atlasa (4096²) sığar.
        /// </summary>
        [Test]
        public void Lights_MatchTheTokenTable_CustomShadows()
        {
            const string L = "menu.rev6.lights.";
            var root = JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
            Assert.IsTrue(SiginakThemeSetup.IsRemoved(root["menu"]["rev6"]["lights"]["plateFill"]), "plateFill tokenı kaldırıldı (Levha dolgusu kapalı)");
            WithMenu((wall, cab) =>
            {
                var spots = new (string key, string path, string intensity, string color)[]
                {
                    ("left", "Lamba · sol (saat)/Sol lamba spotu", "leftLamp", "color"),
                    ("right", "Lamba · sağ (dolap)/Sağ lamba spotu", "rightLamp", "color"),
                    ("title", "Işıklar/Başlık lekesi", "title", "colors.title"),
                    ("fill", "Işıklar/Uzak dolgu", "fill", "colors.fill"),
                    ("cabinetLamp", "SettingsCabinet/Interior/Kabin lambası", "cabinetLamp", "colors.cabinetLamp"),
                };
                float gap = Tok(L + "innerGapDeg"), bias = Tok(L + "shadow.bias"), normalBias = Tok(L + "shadow.normalBias");
                var lights = new Dictionary<string, Light>();
                foreach (var s in spots)
                {
                    var t = wall.Find(s.path);
                    Assert.IsNotNull(t, s.path);
                    var l = t.GetComponent<Light>();
                    lights[s.key] = l;
                    Assert.AreEqual(LightType.Spot, l.type, s.path);
                    if (s.key == "cabinetLamp")
                    {
                        Assert.AreSame(l, P(cab, "bulb").objectReferenceValue, "SettingsCabinet.bulb");
                        Assert.AreEqual(L + "cabinetLamp", P(cab, "bulbIntensityKey").stringValue, "K24: kod token × seviye yazar");
                    }
                    Assert.AreEqual(Tok(L + s.intensity), l.intensity, 1e-5f, s.path + " şiddet");
                    Assert.AreEqual(TokHex(L + s.color), "#" + ColorUtility.ToHtmlStringRGB(l.color), s.path + " renk");
                    Assert.IsFalse(l.useColorTemperature, s.path + " renk sıcaklığı yok");
                    Assert.AreEqual(Tok(L + "rangeM." + s.key), l.range, 1e-4f, s.path + " menzil");
                    Assert.AreEqual(Tok(L + "outerDeg." + s.key), l.spotAngle, 1e-3f, s.path + " dış açı");
                    Assert.AreEqual(l.spotAngle - gap, l.innerSpotAngle, 1e-3f, s.path + " iç açı = dış − innerGapDeg (çerezli yol)");
                    Assert.AreEqual(TokText(L + "cookies." + s.key), l.cookie != null ? l.cookie.name : null, s.path + " çerez");
                    Assert.AreEqual(LightShadows.Soft, l.shadows, s.path + " gölge");
                    Assert.AreEqual((int)Tok(L + "shadow.res." + s.key), (int)l.shadowResolution, s.path + " Custom çözünürlük");
                    Assert.AreEqual(bias, l.shadowBias, 1e-6f, s.path + " derinlik sapması");
                    Assert.AreEqual(normalBias, l.shadowNormalBias, 1e-6f, s.path + " normal sapması");
                    Assert.AreEqual(Tok(L + "shadow.near." + s.key), l.shadowNearPlane, 1e-6f, s.path + " yakın düzlem");
                    var u = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                    Assert.IsNotNull(u, s.path);
                    Assert.IsFalse(u.usePipelineSettings, s.path + ": sapma ışıktan okunur");
                    Assert.AreEqual(UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom,
                        u.additionalLightsShadowResolutionTier, s.path + " tier Custom (−1)");
                }
                foreach (var path in new[] { "Lamba · sol (saat)/Sol lamba dolgusu", "Lamba · sağ (dolap)/Sağ lamba dolgusu" })
                {
                    var l = wall.Find(path).GetComponent<Light>();
                    Assert.AreEqual(LightType.Point, l.type, path);
                    Assert.AreEqual(Tok(L + "bulbFill"), l.intensity, 1e-5f, path + " şiddet");
                    Assert.AreEqual(Tok(L + "rangeM.bulbFill"), l.range, 1e-4f, path + " menzil");
                    Assert.AreEqual(TokHex(L + "color"), "#" + ColorUtility.ToHtmlStringRGB(l.color), path + " renk");
                    Assert.AreEqual(LightShadows.None, l.shadows, path);
                }

                var plate = wall.Find("Işıklar/Levha dolgusu");
                Assert.IsNotNull(plate, "Levha dolgusu silinmez, kapatılır");
                Assert.IsFalse(plate.gameObject.activeSelf, "Levha dolgusu kapalı (tasarımda yok)");
                var ctrl = wall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EntranceController>(true)).Single();
                Light[] Refs(string field)
                {
                    var p = P(ctrl, field);
                    return Enumerable.Range(0, p.arraySize).Select(i => p.GetArrayElementAtIndex(i).objectReferenceValue as Light).ToArray();
                }
                // Adım 7 (M3): başlık lekesi ve uzak dolgu ayrı gruplar; Levha dolgusu ikisinde de yok
                CollectionAssert.AreEqual(new[] { lights["title"] }, Refs("titleLights"), "titleLights yalnız Başlık lekesi");
                CollectionAssert.AreEqual(new[] { lights["fill"] }, Refs("fillLights"), "fillLights yalnız Uzak dolgu");
                string off = TokText(L + "m1ShadowOff");
                Assert.IsTrue(lights.ContainsKey(off), "m1ShadowOff spot anahtarı: " + off);
                CollectionAssert.AreEqual(new[] { lights[off] }, Refs("shadowOffInCabinet"), "K23: dolap açıkken m1ShadowOff'un gölgesi kapanır");

                // Gölge bütçesi (PROMPT §2.4 en çok 4; atlas 4096²). WithMenu iç kökü açar; kabin lambası yalnız kapak açıkken (M1) yanar.
                var interior = ((GameObject)P(cab, "interior").objectReferenceValue).transform;
                var menuShadows = wall.GetComponentsInChildren<Light>(false).Where(l => l.enabled && l.shadows != LightShadows.None && !l.transform.IsChildOf(interior)).ToList();
                CollectionAssert.AreEquivalent(new[] { "Sol lamba spotu", "Sağ lamba spotu", "Başlık lekesi", "Uzak dolgu" }, menuShadows.Select(l => l.name), "M0, M2, MS: dört gölgeli ışık");
                var cabinetShadows = menuShadows.Except(Refs("shadowOffInCabinet")).Append(lights["cabinetLamp"]).ToList();
                Assert.AreEqual(4, cabinetShadows.Count, "M1: kabin lambası eklenir, K23 biri kapanır");
                foreach (var set in new[] { menuShadows, cabinetShadows })
                    Assert.LessOrEqual(set.Sum(l => (long)l.shadowResolution * (long)l.shadowResolution), 4096L * 4096L, "gölge atlası 4096²'ye sığar");
            });
        }

        /// <summary>
        /// §5c ortam (PROMPT §2.5): Giris'in kendi LightingSettings'i (Baked GI, Realtime GI ve Auto Generate kapalı), gökyüzü R90 (K21),
        /// ortam ve yansıma Skybox ×1, yansıma 256, sekme 1, sis kapalı; Generate Lighting çıktısı (LightingData ve yansıma küpü) sahnenin
        /// klasöründe; pişmiş ortam sondasında duvar normali (Unity +x) tasarımın E/π 1,3845'ini ±%7 içinde alır.
        /// </summary>
        [Test]
        public void Environment_SkyboxR90_LightingSettingsWithoutGi_AndBakedLightingData()
        {
            Assert.AreEqual("skybox R" + (int)GirisSkyRotation, TokText("menu.rev6.lights.ambient"), "menu.rev6.lights.ambient (8a)");
            var sky = Rev6EnvLighting.SkyboxFor(GirisSkyRotation);
            Assert.IsNotNull(sky, "Rev6Env_R90 üretilmiş olmalı");
            Assert.AreEqual(Rev6Ek4Assets.Skybox90Path, AssetDatabase.GetAssetPath(sky));
            Assert.AreEqual("-z", Rev6EnvLighting.SourceKey(Vector3.right, GirisSkyRotation), "K21: duvar normali tasarımın three +z'si (JSON −z)");
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                Assert.AreSame(sky, RenderSettings.skybox, "gökyüzü R90");
                Assert.AreEqual(AmbientMode.Skybox, RenderSettings.ambientMode);
                Assert.AreEqual(1f, RenderSettings.ambientIntensity, 1e-6f);
                Assert.AreEqual(DefaultReflectionMode.Skybox, RenderSettings.defaultReflectionMode);
                Assert.AreEqual(256, RenderSettings.defaultReflectionResolution);
                Assert.AreEqual(1f, RenderSettings.reflectionIntensity, 1e-6f);
                Assert.AreEqual(1, RenderSettings.reflectionBounces);
                Assert.IsFalse(RenderSettings.fog, "Giris'te sis kapalı");
                Assert.IsTrue(Lightmapping.TryGetLightingSettings(out var ls), "Giris'in LightingSettings'i var");
                Assert.AreEqual(GirisLightingDir + "/Giris.lighting", AssetDatabase.GetAssetPath(ls));
                Assert.IsFalse(ls.bakedGI, "Baked GI kapalı");
                Assert.IsFalse(ls.realtimeGI, "Realtime GI kapalı");
                Assert.IsFalse(ls.autoGenerate, "Auto Generate kapalı");
                Assert.AreEqual(GirisLightingDir + "/LightingData.asset", AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset), "Generate Lighting çıktısı sahneyle");
                Assert.IsTrue(File.Exists(GirisLightingDir + "/ReflectionProbe-0.exr"), "yansıma küpü");
                var wall = new Color[1];
                RenderSettings.ambientProbe.Evaluate(new[] { Vector3.right }, wall);
                float e = (wall[0].r + wall[0].g + wall[0].b) / 3f;
                Assert.AreEqual(1.3845f, e, 1.3845f * Rev6EnvLighting.Tolerance, "duvarın ortam ışığı (E/π)");
            }
            finally
            {
                if (previous.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        const string MenuProfilePath = "Assets/Corrigible/Desk/Art/Rev6/MenuVolumeProfile.asset";
        const string MenuRendererPath = "Assets/Settings/PC_Renderer_Menu.asset";
        const string RoomRendererPath = "Assets/Settings/PC_Renderer_Oda.asset";
        const string RoomK9RendererPath = "Assets/Settings/PC_Renderer_Oda_K9.asset";
        const string RaidRendererPath = "Assets/Settings/PC_Renderer_Baskin.asset";
        const string DeskScene = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";

        /// <summary>
        /// §5d hacim (PROMPT §2.6, K27; E1 8a: profil = <c>menu.rev6.post</c>): Giris'in tek global hacmi MenuVolumeProfile'ı kullanır.
        /// ACES; Post Exposure 0,737 = log₂(1/0,6) (three'nin sabiti); Bloom eşik / şiddet / saçılma tokendan (K27 başlangıcı 0,95 / 0,22 /
        /// 0,55; 8d'de token ve profil birlikte kalibre edilir); Vinyet, Film Grain, Lens Distortion ve Chromatic Aberration override AÇIK ve
        /// tokendaki değerde (0): kapalı kalsalar URP varlık profilinin (SampleSceneProfile) vinyeti 0,2 sızardı. Bunları Rev6Son yapar.
        /// </summary>
        [Test]
        public void Volume_MenuProfile_AcesExposureBloom_RestOverriddenToZero()
        {
            const string R = "menu.rev6.post.";
            Assert.AreEqual(Mathf.Log(1 / 0.6f, 2), Tok(R + "postExposure"), 1e-3f, "Post Exposure three'nin sabiti (8d'de değişmez)");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MenuProfilePath);
            Assert.IsNotNull(profile, MenuProfilePath);
            T Get<T>() where T : VolumeComponent
            {
                Assert.IsTrue(profile.TryGet<T>(out var c), typeof(T).Name + " profilde yok");
                Assert.IsTrue(c.active, typeof(T).Name + " etkin");
                return c;
            }
            void On(VolumeParameter p, string what) => Assert.IsTrue(p.overrideState, what + " override açık");
            var tone = Get<UnityEngine.Rendering.Universal.Tonemapping>();
            On(tone.mode, "Tonemapping");
            Assert.AreEqual(UnityEngine.Rendering.Universal.TonemappingMode.ACES, tone.mode.value);
            Assert.AreEqual(TokText(R + "tonemapping"), tone.mode.value.ToString(), "ton eşleme tokenı");
            var color = Get<UnityEngine.Rendering.Universal.ColorAdjustments>();
            On(color.postExposure, "Post Exposure");
            Assert.AreEqual(Tok(R + "postExposure"), color.postExposure.value, 1e-5f, "Post Exposure");
            Assert.AreEqual(0f, color.contrast.value, 1e-6f);
            Assert.AreEqual(0f, color.saturation.value, 1e-6f);
            Assert.AreEqual(0f, color.hueShift.value, 1e-6f);
            Assert.AreEqual(Color.white, color.colorFilter.value);
            var bloom = Get<UnityEngine.Rendering.Universal.Bloom>();
            foreach (var p in new VolumeParameter[] { bloom.threshold, bloom.intensity, bloom.scatter }) On(p, "Bloom");
            Assert.AreEqual(Tok(R + "bloom.threshold"), bloom.threshold.value, 1e-5f, "Bloom eşiği");
            Assert.AreEqual(Tok(R + "bloom.intensity"), bloom.intensity.value, 1e-5f, "Bloom şiddeti");
            Assert.AreEqual(Tok(R + "bloom.scatter"), bloom.scatter.value, 1e-5f, "Bloom saçılması");
            var vig = Get<UnityEngine.Rendering.Universal.Vignette>();
            On(vig.intensity, "Vinyet");
            Assert.AreEqual(Tok(R + "vignette"), vig.intensity.value, 1e-6f, "URP vinyeti (Rev6Son'da)");
            Assert.AreEqual(0f, vig.intensity.value, "URP vinyeti 0");
            var grain = Get<UnityEngine.Rendering.Universal.FilmGrain>();
            On(grain.intensity, "Film Grain");
            Assert.AreEqual(Tok(R + "filmGrain"), grain.intensity.value, 1e-6f, "URP greni (Rev6Son'da)");
            Assert.AreEqual(0f, grain.intensity.value, "URP greni 0");
            var lens = Get<UnityEngine.Rendering.Universal.LensDistortion>();
            On(lens.intensity, "Lens Distortion");
            Assert.AreEqual(Tok(R + "lensDistortion"), lens.intensity.value, 1e-6f, "URP merceği (Rev6Son'da)");
            Assert.AreEqual(0f, lens.intensity.value, "URP merceği 0");
            var chroma = Get<UnityEngine.Rendering.Universal.ChromaticAberration>();
            On(chroma.intensity, "Chromatic Aberration");
            Assert.AreEqual(Tok(R + "chromaticAberration"), chroma.intensity.value, 1e-6f, "URP renk saçılması (Rev6Son'da)");
            Assert.AreEqual(0f, chroma.intensity.value, "URP renk saçılması 0");

            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                var volumes = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Volume>(true)).ToList();
                Assert.AreEqual(1, volumes.Count, "Giris'te tek hacim");
                Assert.IsTrue(volumes[0].isGlobal, "global");
                Assert.AreEqual(1f, volumes[0].weight, 1e-6f);
                Assert.AreSame(profile, volumes[0].sharedProfile, "Menu volume → MenuVolumeProfile");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>
        /// §5e renderer ve MSAA (PROMPT §2.6, K25, K26): PC_RPAsset MSAA 4×; renderer listesi [0] PC_Renderer (varsayılan),
        /// [1] PC_Renderer_Menu (menü SSAO'su: Radius · Intensity · Direct tokendan, <c>menu.rev6.post.ssao</c> (0,08 / 1,0 / 0,9; 8d yalnız
        /// şiddeti değiştirir) · After Opaque · Blue Noise · Samples High · Downsample yok · Blur High · DepthNormals · Falloff 100) ve
        /// [2] PC_Renderer_Oda (Ek 4 · E2 4a, K17: PC_Renderer'ın kopyası + post sonrası PostWorld geçişi; SSAO'su PC_Renderer'ınkiyle aynı).
        /// PC_Renderer'ın SSAO'su değişmez. Ek 4 · E5 B3d: [4] PC_Renderer_Baskin (PC_Renderer'ın kopyası; SSAO raid_tokens post.ssao: 0,30 /
        /// 1,0, Direct 0,9, After Opaque; Ek5-B4'e dek şiddet 0,85), listenin sonuna.
        /// </summary>
        [Test]
        public void Renderer_Msaa4_MenuRendererAtIndex1_WithMenuSsao()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(Rev6Ek4Assets.PipelineAssetPath);
            Assert.IsNotNull(rp);
            Assert.AreEqual(4, rp.msaaSampleCount, "MSAA 4×");
            Assert.AreEqual(0, P(rp, "m_DefaultRendererIndex").intValue, "varsayılan renderer 0 kalır");
            var renderers = Rev6Ek4Assets.PipelineRenderers();
            // Ek 4 · E4 3d: [3] PC_Renderer_Oda_K9 (K9 pozu; oda renderer'ının kopyası, SSAO'su menününkiyle aynı: PROMPT §2.6 K9 sütunu "aynı")
            // Ek 4 · E5 B3d: [4] PC_Renderer_Baskin (sona)
            CollectionAssert.AreEqual(new[] { Rev6Ek4Assets.RendererPath, MenuRendererPath, RoomRendererPath, RoomK9RendererPath, RaidRendererPath }, renderers.Select(AssetDatabase.GetAssetPath).ToArray(), "renderer listesi");
            foreach (var (path, radius, intensity, direct, afterOpaque, samples) in new[]
                     {
                         (Rev6Ek4Assets.RendererPath, 0.3f, 0.4f, 0.25f, false, 1), // baskın (ve E2 4a'ya dek oda): değişmez (Samples Medium)
                         (MenuRendererPath, Tok("menu.rev6.post.ssao.radiusM"), Tok("menu.rev6.post.ssao.intensity"), Tok("menu.rev6.post.ssao.directLighting"), true, 0), // menü (Samples High; 8a tokenı)
                         (RoomRendererPath, 0.3f, 0.4f, 0.25f, false, 1), // oda (E2 4a): PC_Renderer'ın kopyası, SSAO aynı
                         (RoomK9RendererPath, 0.08f, 1f, 0.9f, true, 0), // K9 (E4 3d): k9.post.ssao, menünün SSAO'su (Samples High)
                         (RaidRendererPath, RaidTok("post.ssao.radius"), RaidTok("post.ssao.intensity"), RaidTok("post.ssao.directLightingStrength"), true, 1), // baskın (E5 B3d): raid_tokens post.ssao (Samples Medium, PC_Renderer'dan)
                     })
            {
                var data = renderers.Single(r => AssetDatabase.GetAssetPath(r) == path);
                var ssao = data.rendererFeatures.OfType<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>().Single();
                Assert.IsTrue(ssao.isActive, path + " SSAO");
                var s = P(ssao, "m_Settings");
                Assert.AreEqual(radius, s.FindPropertyRelative("Radius").floatValue, 1e-5f, path + " Radius");
                Assert.AreEqual(intensity, s.FindPropertyRelative("Intensity").floatValue, 1e-5f, path + " Intensity");
                Assert.AreEqual(direct, s.FindPropertyRelative("DirectLightingStrength").floatValue, 1e-5f, path + " Direct Lighting Strength");
                Assert.AreEqual(afterOpaque, s.FindPropertyRelative("AfterOpaque").boolValue, path + " After Opaque");
                Assert.AreEqual(samples, s.FindPropertyRelative("Samples").intValue, path + " Samples (0 High, 1 Medium)");
                Assert.AreEqual(0, s.FindPropertyRelative("AOMethod").intValue, path + " Blue Noise");
                Assert.IsFalse(s.FindPropertyRelative("Downsample").boolValue, path + " Downsample yok");
                Assert.AreEqual(0, s.FindPropertyRelative("BlurQuality").intValue, path + " Blur High");
                Assert.AreEqual(1, s.FindPropertyRelative("Source").intValue, path + " DepthNormals");
                Assert.AreEqual(100f, s.FindPropertyRelative("Falloff").floatValue, 1e-4f, path + " Falloff");
            }
        }

        /// <summary>
        /// §5e kameralar (K25): Giris kamerası menü renderer'ında (indeks 1), AA yok, allowMSAA açık (MSAA 4× varlıktan). DeskGame "Main
        /// Camera" Ek 4 · E2 adım 0d'den beri (K1) aynı: allowMSAA açık, AA yok (kare deterministik; K9 da MSAA 4× istiyor); renderer E2 4a'dan
        /// beri oda renderer'ı (indeks 2, PC_Renderer_Oda: post sonrası PostWorld katmanı, K17). Baskin "Raid Camera" Ek 4 · E5 B2'den beri (Ek4-S7, kenar
        /// yumuşatma kararı; DURUM'un "allowMSAA" devri) odanınki gibi: allowMSAA açık (MSAA 4× varlıktan), AA yok (TAA'nın titreşimi ve geçmişi kare
        /// zincirini belirsizleştiriyordu; tasarım ss 2). Renderer'ı Ek 4 · E5 B3d'den beri baskın renderer'ı (indeks 4, PC_Renderer_Baskin).
        /// </summary>
        [Test]
        public void Cameras_MenuRenderer1WithoutAa_RoomMsaaWithoutAa_RaidMsaaWithoutAa()
        {
            foreach (var (path, name, renderer, aa, msaa) in new[]
                     {
                         (GirisScene, "Main Camera", 1, UnityEngine.Rendering.Universal.AntialiasingMode.None, true),
                         (DeskScene, "Main Camera", 2, UnityEngine.Rendering.Universal.AntialiasingMode.None, true),
                         (RaidScene, "Raid Camera", 4, UnityEngine.Rendering.Universal.AntialiasingMode.None, true),
                     })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var cams = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).ToList();
                    Assert.AreEqual(1, cams.Count, path + ": tek kamera");
                    var cam = cams[0];
                    Assert.AreEqual(name, cam.name, path);
                    Assert.IsNull(cam.targetTexture, path + ": ekrana çizer");
                    Assert.AreEqual(msaa, cam.allowMSAA, path + " allowMSAA");
                    var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    Assert.AreEqual(renderer, P(data, "m_RendererIndex").intValue, path + " renderer indeksi");
                    Assert.AreEqual(aa, data.antialiasing, path + " AA");
                    if (aa == UnityEngine.Rendering.Universal.AntialiasingMode.TemporalAntiAliasing)
                        Assert.AreEqual(UnityEngine.Rendering.Universal.AntialiasingQuality.High, data.antialiasingQuality, path + " TAA High");
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        /// <summary>
        /// §5f Rev6SonDriver (isik_post §2.9, sahne_bag §0.7): Giris Main Camera'da tek sürücü (targetCamera = Main Camera, initialPose M0),
        /// EntranceCamera.son ona bağlı; EntranceController'ın dört pozu Rev6Son adını taşır (overview M0, clockPose M2, switchPose MS,
        /// cabinetPose M1) ve her ad tokenlarda (post.rev6Son.poses) var. İstek kamera yolunda: kare çekici de EntranceCamera.Go'yu çağırır.
        /// </summary>
        [Test]
        public void SonDriver_OnMenuCamera_FourPosesNamed()
        {
            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                var cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Single();
                var drivers = cam.GetComponents<Rev6SonDriver>();
                Assert.AreEqual(1, drivers.Length, "Main Camera'da tek Rev6SonDriver");
                Assert.AreSame(cam, P(drivers[0], "targetCamera").objectReferenceValue, "targetCamera = Main Camera");
                Assert.AreEqual("M0", P(drivers[0], "initialPose").stringValue);
                var entranceCam = cam.GetComponent<EntranceCamera>();
                Assert.AreSame(drivers[0], P(entranceCam, "son").objectReferenceValue, "EntranceCamera.son");
                var ctrl = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EntranceController>(true)).Single();
                foreach (var (field, pose) in new[] { ("overview", "M0"), ("clockPose", "M2"), ("switchPose", "MS"), ("cabinetPose", "M1") })
                {
                    Assert.AreEqual(pose, P(ctrl, field).FindPropertyRelative("sonPose").stringValue, field + ".sonPose");
                    Assert.IsTrue(Rev6Son.TryFromTheme(SiginakTheme.Active, pose, out var v), pose + " tokenlarda");
                    Assert.IsFalse(v.IsIdentity, pose + " değerleri sıfır değil");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 4. grup: üzerine gelme etiketi (E1_plan §6)
        // ---------------------------------------------------------------------------------------------------------------------

        const string HoverShadowSprite = "Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e4u_hover_golge.png";
        const string HoverFrameSprite = "Assets/Corrigible/Desk/Art/Rev6/Ek4/UI/e4u_hover_cerceve.png";

        /// <summary>
        /// Giris'in etiketi Rev6Menu düzeninde (K39: yalnız Giris; oda Classic): gölge önceden bulanıklaştırılmış 9 dilim sprite (kenar
        /// pad + iç = 60, Tools/ek4/hover_golge.py; alfası doğrusal karışıma pişirilmiş, shadow.linearK), dolgu keskin köşe (sprite yok), grain kapalı, iç çerçeve 2 px 9 dilim (merkez çizilmez,
        /// renk kâğıtla önceden karıştırılmış opak), işaretçi UIPolygonGraphic (eski 45° kare Image kalktı), düzen grupları ve
        /// ContentSizeFitter kapalı, yazılar taban hizalı ve sarmasız, başlık CP 700 24 cs 0 #22201C, satırlar LF 600 19 #38332B / 18 #5A5348.
        /// Çapalar tasarımın dünya noktası (PROMPT §4.0). Tokenlar temada.
        /// </summary>
        [Test]
        public void HoverTag_GirisIsRev6Menu_WithTheDesignPaper()
        {
            var t = SiginakTheme.Active;
            float N(string k) => t.NumberOf("menu.rev6.hoverTag." + k, float.NaN);
            Assert.AreEqual(18, N("padX")); Assert.AreEqual(36, N("extraW")); Assert.AreEqual(30, N("h0")); Assert.AreEqual(28, N("rowH"));
            CollectionAssert.AreEqual(new[] { 36f, 64f, 90f }, new[] { N("baselines[0]"), N("baselines[1]"), N("baselines[2]") });
            Assert.AreEqual(26, N("gap")); Assert.AreEqual(18, N("top")); Assert.AreEqual(19, N("measure3At"));
            Assert.AreEqual(N("gap") - N("pointer.tipIn"), N("pointer.out"), "uç kenardan gap − tipIn dışarıda");
            Assert.AreEqual("ECE3CBFF", ColorUtility.ToHtmlStringRGBA(t.ColorOf("menu.rev6.hoverTag.paper")));
            Assert.AreEqual("28241ED9", ColorUtility.ToHtmlStringRGBA(t.ColorOf("menu.rev6.hoverTag.frame")));

            var shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HoverShadowSprite);
            var frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HoverFrameSprite);
            Assert.IsNotNull(shadowSprite, HoverShadowSprite); Assert.IsNotNull(frameSprite, HoverFrameSprite);
            float inner = Mathf.Ceil(3 * N("shadow.blur") / 2) + 1;
            Assert.AreEqual(Vector4.one * (N("shadow.pad") + inner), shadowSprite.border, "gölge dilim kenarı = pad + ⌈3σ⌉ + 1");
            Assert.AreEqual(Vector4.one * (N("frame.w") + 1), frameSprite.border, "çerçeve dilim kenarı = w + 1");
            // 8d tur 14: gölge dokusu doğrusal karışıma pişirilmiş, t' = (1 − (1 − α·g)^k) / (1 − (1 − α)^k) (Tools/ek4/hover_golge.py);
            // HoverTag Image alfasını 1 − (1 − α)^k yapar. Kutu kenarındaki texel g = Φ(0,5 / σ) (profilin ortası 1)
            float k = N("shadow.linearK"), a = N("shadow.alpha"), sigma = N("shadow.blur") / 2;
            Assert.That(k, Is.InRange(1f, 2.4f), "linearK: doğrusal karışımın üssü (1 = pişirilmemiş)");
            var png = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(png.LoadImage(File.ReadAllBytes(HoverShadowSprite)), HoverShadowSprite);
                int mid = png.width / 2, pad = (int)N("shadow.pad");
                var px = png.GetPixels32();
                int A(int x, int y) => px[y * png.width + x].a;
                float g = 0.5f * (1 + Erf(0.5f / sigma / Mathf.Sqrt(2)));
                float baked = (1 - Mathf.Pow(1 - a * g, k)) / (1 - Mathf.Pow(1 - a, k));
                Assert.AreEqual(Mathf.Round(baked * 255), A(pad, mid), 1, "kutu kenarı pişirilmiş alfa (linearK token = doku)");
                Assert.AreEqual(255, A(mid, mid), "düz alan"); Assert.AreEqual(0, A(0, 0), "köşe");
            }
            finally { Object.DestroyImmediate(png); }
            foreach (var path in new[] { HoverShadowSprite, HoverFrameSprite })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(100, ti.spritePixelsPerUnit, path + " PPU 100 (1 texel = 1 tuval px)");
                Assert.IsFalse(ti.mipmapEnabled, path); Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression, path);
            }

            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                var tag = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HoverTag>(true)).Single();
                Assert.AreEqual(HoverTag.Layout.Rev6Menu, tag.TagLayout);
                var paper = (RectTransform)P(tag, "paper").objectReferenceValue;
                var shadow = (UnityEngine.UI.Image)P(tag, "menuShadow").objectReferenceValue;
                var fill = (UnityEngine.UI.Image)P(tag, "menuFill").objectReferenceValue;
                var frame = (UnityEngine.UI.Image)P(tag, "menuFrame").objectReferenceValue;
                Assert.AreSame(shadowSprite, shadow.sprite); Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, shadow.type);
                Assert.IsNull(fill.sprite, "keskin köşe"); Assert.AreEqual("ECE3CBFF", ColorUtility.ToHtmlStringRGBA(fill.color));
                Assert.AreEqual(TokHex("menu.rev6.hoverTag.paper"), "#" + ColorUtility.ToHtmlStringRGB(fill.color), "kâğıt = token");
                Assert.AreSame(frameSprite, frame.sprite); Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, frame.type); Assert.IsFalse(frame.fillCenter);
                Assert.AreEqual(1, frame.color.a, "çerçeve kâğıtla önceden karıştırılmış, opak");
                foreach (var part in new Component[] { shadow, fill, frame }) Assert.IsTrue(part.transform.IsChildOf(paper), part.name);
                Assert.IsFalse(paper.GetComponentsInChildren<Transform>(true).Single(x => x.name == "Grain").gameObject.activeSelf, "grain yok");
                Assert.IsFalse(paper.GetComponentsInChildren<UnityEngine.UI.LayoutGroup>(true).Any(g => g.enabled), "düzen grupları kapalı");
                Assert.IsFalse(paper.GetComponentsInChildren<UnityEngine.UI.ContentSizeFitter>(true).Any(f => f.enabled), "ContentSizeFitter kapalı");
                var pointer = (RectTransform)P(tag, "pointer").objectReferenceValue;
                Assert.IsNotNull(pointer.GetComponent<UIPolygonGraphic>(), "üçgen işaretçi");
                Assert.IsNull(pointer.GetComponent<UnityEngine.UI.Image>(), "45° kare kalktı");
                Assert.IsFalse(paper.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Any(g => g.raycastTarget), "etiket tıklamayı yutmaz");
                // Punto menu.rev6.hoverM2 tokenlarından (titlePx, linePx; 8a)
                var rows = new[] { ("title", "CP-Bold SDF", Tok("menu.rev6.hoverM2.titlePx"), "22201CFF"), ("line", "LF-SemiBold SDF", Tok("menu.rev6.hoverM2.linePx[0]"), "38332BFF"), ("line2", "LF-SemiBold SDF", Tok("menu.rev6.hoverM2.linePx[1]"), "5A5348FF") };
                foreach (var (field, font, size, hex) in rows)
                {
                    var text = (TMP_Text)P(tag, field).objectReferenceValue;
                    Assert.AreEqual(font, text.font.name, field); Assert.AreEqual(size, text.fontSize, field); Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGBA(text.color), field);
                    Assert.AreEqual(0, text.characterSpacing, field + " harf aralığı 0");
                    Assert.AreEqual(TextAlignmentOptions.BaselineLeft, text.alignment, field); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, field);
                }
                var anchored = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DeskTarget>(true)).Where(d => d.TagAnchor != null).ToList();
                Assert.AreEqual(2, anchored.Count, "çapalı iki hedef: DEVAM kartı, ÇIKIŞ");
                foreach (var d in anchored)
                {
                    var want = d.TagSide == HoverSide.Left ? new Vector3(2.240f, 1.530f, -0.853f) : new Vector3(2.320f, 1.770f, 1.465f);
                    Assert.Less(Vector3.Distance(want, d.TagAnchor.position), 0.0002f, d.name + " çapası tasarımın dünya noktası");
                    Assert.AreSame(tag, d.Tag, d.name);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 5. grup: M3 dizisi (E1_plan §7)
        // ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// E1_plan §7 (isik_post §3.3, K37): örtü #050505 (token fadeHex; örtünün tuvalinde vertexColorAlwaysGammaSpace, 8d tur 23); örtünün çocuğu "Hayalet başlık" TMP UGUI, BSS-ExtraBold'un UI
        /// malzemesi, #EDE6D6 ve sahnede alfa 0, punto 142,8, harf aralığı 3,12, ortalı taban hizası; tabanı 1920 × 1080 referansında
        /// üstten 517,7 px'te (TMP taban hizasında taban dikdörtgenin ortası), yazı iki dilde sabit "CORRIGIBLE" (oyunun adı, 23 Aralık 2026;
        /// DeskLocText yok, eski "SON ŞALTER" anahtarı tablodan kalktı);
        /// tıklamayı yutmaz; "· · ·" satırı yok. Denetleyicinin bağı ve ışık grupları (titleLights = Başlık lekesi, fillLights = Uzak dolgu).
        /// </summary>
        [Test]
        public void M3_FadeIs050505_WithTheGhostTitle()
        {
            Assert.AreEqual("050505", ColorUtility.ToHtmlStringRGB(SiginakTheme.Active.ColorOf("motion.entrance.m3.fadeHex")));
            var scene = EditorSceneManager.OpenScene(GirisScene, OpenSceneMode.Additive);
            try
            {
                var ctrl = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EntranceController>(true)).Single();
                var fade = (UnityEngine.UI.Image)P(ctrl, "fade").objectReferenceValue;
                Assert.AreEqual("050505", ColorUtility.ToHtmlStringRGB(fade.color), "örtü rengi");
                // 8d tur 23: örtünün kendi tuvalinde köşe rengi gamada (#050505 ekranda 5; doğrusal 8 bitte 0'a yuvarlanıyordu);
                // kök EntranceUI (hover etiketi) değişmez
                var fadeCanvas = fade.GetComponent<Canvas>();
                Assert.IsNotNull(fadeCanvas, "örtünün kendi tuvali");
                Assert.IsTrue(fadeCanvas.vertexColorAlwaysGammaSpace, "örtü tuvali: vertexColorAlwaysGammaSpace");
                var rootCanvas = fade.transform.parent.GetComponent<Canvas>();
                Assert.IsTrue(rootCanvas != null && rootCanvas.isRootCanvas, "örtü EntranceUI'nin çocuğu");
                Assert.IsFalse(rootCanvas.vertexColorAlwaysGammaSpace, "kök EntranceUI değişmez");
                var ghost = (TMP_Text)P(ctrl, "ghostTitle").objectReferenceValue;
                Assert.IsNotNull(ghost, "EntranceController.ghostTitle");
                Assert.IsInstanceOf<TextMeshProUGUI>(ghost);
                Assert.AreEqual("Hayalet başlık", ghost.name);
                Assert.AreSame(fade.transform, ghost.transform.parent, "örtünün çocuğu");
                Assert.AreEqual(1, fade.transform.childCount, "örtüde yalnız hayalet (\"· · ·\" yok, K37)");
                Assert.AreEqual("BSS-ExtraBold SDF", ghost.font.name);
                Assert.AreSame(ghost.font.material, ghost.fontSharedMaterial, "UI malzemesi (fontun kendi malzemesi)");
                Assert.AreEqual("EDE6D6", ColorUtility.ToHtmlStringRGB(ghost.color));
                Assert.AreEqual(0, ghost.color.a, "sahnede görünmez");
                Assert.AreEqual(142.8f, ghost.fontSize, 1e-3f);
                Assert.AreEqual(3.12f, ghost.characterSpacing, 1e-3f);
                Assert.IsFalse(ghost.fontFeatures.Contains(OTL_FeatureTag.kern), "harf aralığı varken kern yok (adım 4 kuralı)");
                Assert.IsFalse(ghost.enableAutoSizing);
                Assert.AreEqual(TextAlignmentOptions.Baseline, ghost.alignment);
                Assert.AreEqual(TextWrappingModes.NoWrap, ghost.textWrappingMode);
                Assert.IsFalse(ghost.raycastTarget, "tıklamayı yutmaz");
                Assert.AreEqual("CORRIGIBLE", ghost.text, "oyunun adı iki dilde aynı");
                Assert.IsNull(ghost.GetComponent<DeskLocText>(), "başlık çevrilmez (DeskLocText yok)");
                var rt = ghost.rectTransform;
                Assert.AreEqual(new Vector2(0.5f, 1), rt.anchorMin); Assert.AreEqual(new Vector2(0.5f, 1), rt.anchorMax);
                Assert.AreEqual(new Vector2(0.5f, 0.5f), rt.pivot);
                Assert.AreEqual(new Vector2(0, -517.7f), rt.anchoredPosition, "taban üstten 517,7 px (dikdörtgenin ortası)");
                var scaler = fade.GetComponentInParent<UnityEngine.UI.CanvasScaler>(true);
                Assert.AreEqual(new Vector2(1920, 1080), scaler.referenceResolution); Assert.AreEqual(1, scaler.matchWidthOrHeight, "yükseklik 1080 referans");

                Light[] Refs(string field)
                {
                    var p = P(ctrl, field);
                    return Enumerable.Range(0, p.arraySize).Select(i => p.GetArrayElementAtIndex(i).objectReferenceValue as Light).ToArray();
                }
                CollectionAssert.AreEqual(new[] { "Başlık lekesi" }, Refs("titleLights").Select(l => l.name));
                CollectionAssert.AreEqual(new[] { "Uzak dolgu" }, Refs("fillLights").Select(l => l.name));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static void CheckBake(string glb, int materialIndex, string msFile, float metallicFactor)
        {
            var src = LoadGlbMrImage(glb, materialIndex);
            var ms = LoadPng(Path.Combine(Rev6Ek4MenuGlb.TextureDir, msFile));
            try
            {
                Assert.AreEqual(src.width, ms.width); Assert.AreEqual(src.height, ms.height);
                var a = src.GetPixels32(); var b = ms.GetPixels32();
                for (int k = 1; k <= 5; k++)
                {
                    int x = src.width * k / 6, y = src.height * (k + 1) / 8, i = y * src.width + x;
                    string at = msFile + " (" + x + ", " + y + ")";
                    Assert.AreEqual(255 - a[i].g, b[i].a, at + ": A = 255 − G");
                    Assert.AreEqual(Mathf.RoundToInt(a[i].b * metallicFactor), b[i].r, at + ": R = B · metallicFactor");
                    Assert.AreEqual(0, b[i].g, at); Assert.AreEqual(0, b[i].b, at);
                }
            }
            finally { Object.DestroyImmediate(src); Object.DestroyImmediate(ms); }
        }

        static Texture2D LoadPng(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path);
            return t;
        }

        /// <summary>GLB'den (JSON + BIN parçası) bir malzemenin metallicRoughness görüntüsünü çözer.</summary>
        static Texture2D LoadGlbMrImage(string glb, int materialIndex)
        {
            var bytes = File.ReadAllBytes(Rev6Ek4MenuGlb.ModelPath(glb));
            int jsonLen = System.BitConverter.ToInt32(bytes, 12);
            var js = JObject.Parse(System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLen));
            int binStart = 20 + jsonLen + 8;
            int texIndex = (int)js["materials"][materialIndex]["pbrMetallicRoughness"]["metallicRoughnessTexture"]["index"];
            int image = (int)js["textures"][texIndex]["source"];
            var bv = js["bufferViews"][(int)js["images"][image]["bufferView"]];
            int off = (int?)bv["byteOffset"] ?? 0, len = (int)bv["byteLength"];
            var png = new byte[len];
            System.Array.Copy(bytes, binStart + off, png, 0, len);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(png), glb + " MR görüntüsü");
            return t;
        }
    }
}
