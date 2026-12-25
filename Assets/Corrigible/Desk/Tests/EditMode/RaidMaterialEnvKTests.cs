using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-C2 · baskının envK kuralı (Ek5-V105) ve GLB setinin içe aktarılmış hâli. Baskin'in ortam ışığı token ÷
    /// <c>light.ambient.gradientEnvK</c> yazılıdır; bu yüzden baskında çizilen her Lit malzeme envK'sını Occlusion olarak taşır, taşımayan
    /// 1 / 0,35 = 2,86 kat ortam ışığı alır. Çizilen = <see cref="RaidPieceLibrary"/>'nin ve kitlerinin prefabları, malzeme alanları ve
    /// Baskin sahnesinin renderer'ları. Komuta odasının ya da menünün de kullandığı malzeme değiştirilmez, baskın kopyasını çizer.
    /// </summary>
    public sealed class RaidMaterialEnvKTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";
        const string RoomMaterials = "Assets/Corrigible/Desk/Art/Rev3/Materials/";
        const string RaidCopies = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_";
        static readonly string[] OtherScenes = { "Assets/Corrigible/Desk/Scenes/DeskGame.unity", "Assets/Corrigible/Desk/Scenes/Giris.unity" };
        static readonly string[] Copied = { "brassWorn", "pawn", "rp_rope", "steelBare", "steelCast", "woodRaw" };

        /// <summary>envK'sı 1 olan (Occlusion'suz) Lit malzemeler, adıyla ve nedeniyle.</summary>
        static readonly Dictionary<string, string> Exempt = new Dictionary<string, string>
        {
            ["e5b_pafta_pafta_bos_m9"] = "pah şeridi: board.edgeStrip.envK = 1 (Ek5-B3)",
            ["e5b_kural_kul_izi_m0"] = "kül izi: tasarım malzemesine envMapIntensity yazmaz, three'nin varsayılanı 1 (sk.js; Ek5-G2a)",
        };

        static float GradientEnvK
        {
            get { Assert.IsTrue(RaidTheme.Active.TryNumber("light.ambient.gradientEnvK", out float v)); return v; }
        }

        static bool IsLit(Material m) => m != null && m.HasProperty("_OcclusionMap");

        /// <summary>Bileşenin malzemeleri: renderer'da <c>sharedMaterials</c>, öbürlerinde serileştirilmiş malzeme alanları (karo giydirmesinin ağları gibi).</summary>
        static IEnumerable<Material> Of(Object o)
        {
            if (o is Renderer r) return r.sharedMaterials.Where(m => m != null);
            var list = new List<Material>();
            var it = new SerializedObject(o).GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Material m) list.Add(m);
            return list;
        }

        static void Collect(GameObject root, string user, Dictionary<Material, string> into)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                if (c is Renderer || c is MonoBehaviour)
                    foreach (var m in Of(c).Where(m => !into.ContainsKey(m))) into[m] = user + "/" + c.name;
        }

        /// <summary>Varlığın kendi malzemeleri ve başvurduğu prefablar (kitlerde bir kat daha).</summary>
        static void Collect(ScriptableObject asset, Dictionary<Material, string> into, HashSet<Object> seen)
        {
            if (asset == null || !seen.Add(asset)) return;
            var it = new SerializedObject(asset).GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var o = it.objectReferenceValue;
                if (o is Material m) { if (!into.ContainsKey(m)) into[m] = asset.name + "." + it.propertyPath; }
                else if (o is RaidRoomKit kit) Collect(kit, into, seen);
                else if ((o as GameObject ?? (o as Component)?.gameObject) is GameObject go && seen.Add(go)) Collect(go, asset.name + "." + go.name, into);
            }
        }

        static Dictionary<Material, string> LibraryMaterials()
        {
            var found = new Dictionary<Material, string>();
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            Assert.IsNotNull(lib);
            Collect(lib, found, new HashSet<Object>());
            return found;
        }

        static void CheckEnvK(Dictionary<Material, string> drawn)
        {
            float standard = GradientEnvK;
            var missing = new List<string>();
            foreach (var (m, user) in drawn.Where(p => IsLit(p.Key)).Select(p => (p.Key, p.Value)))
            {
                float envK = Rev6EnvK.Read(m);
                if (Exempt.ContainsKey(m.name)) { Assert.AreEqual(1f, envK, 1e-5f, m.name + " muaf"); continue; }
                // GLB setinin değeri JSON'dan (aşağıdaki test), çelik masanın ve paftanın değeri tokendan; GLB dışındakilerin hepsi ortalama envK
                bool design = m.name.StartsWith("e5b_") || m.name == "e5_masa" || m.name.StartsWith("e5_pafta");
                if (!m.IsKeywordEnabled("_OCCLUSIONMAP") || envK >= 1f || (!design && Mathf.Abs(envK - standard) > 1e-5f))
                    missing.Add(m.name + " (" + envK.ToString("0.###") + ") ← " + user);
            }
            // Ek5-C5: ışık alan TMP 3B yazılar envK'yı kendi _EnvK'sında taşır (Occlusion'a bağlı); tabelanınki kendi tokenında (Ek5-C7)
            Assert.IsTrue(RaidTheme.Active.TryNumber("pieceText.doorSign.envK", out float sign));
            foreach (var (m, user) in drawn.Where(p => p.Key.HasProperty("_EnvK")).Select(p => (p.Key, p.Value)))
                if (Mathf.Abs(m.GetFloat("_EnvK") - (m.name == "e5_yazi_tabela" ? sign : standard)) > 1e-5f) missing.Add(m.name + " (" + m.GetFloat("_EnvK").ToString("0.###") + ") ← " + user);
            Assert.IsEmpty(missing, "envK taşımayan Lit malzeme: " + string.Join("; ", missing));
        }

        /// <summary>Kütüphanenin ve 13 kitin çizdiği Lit malzemelerin hepsinde envK.</summary>
        [Test]
        public void LibraryAndKits_EveryLitMaterialCarriesEnvK()
        {
            var drawn = LibraryMaterials();
            Assert.Greater(drawn.Keys.Count(IsLit), 500, "toplama çalışıyor");
            Assert.AreEqual(5, drawn.Keys.Count(m => m.HasProperty("_EnvK")), "ışık alan yazılar: tabela, kasa, soğutma (Ek5-C5), durak (Ek5-G2a), kit kapısının levhası (Ek5-G2b)");
            CheckEnvK(drawn);
        }

        /// <summary>Baskin sahnesinin renderer'ları ve tahtanın malzeme alanları (hayalet, eski taban) da.</summary>
        [Test]
        public void RaidScene_EveryLitMaterialCarriesEnvK()
        {
            var drawn = new Dictionary<Material, string>();
            var scene = EditorSceneManager.OpenScene(RaidScene, OpenSceneMode.Additive);
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true)) foreach (var m in Of(r)) drawn[m] = r.name;
                    foreach (var board in root.GetComponentsInChildren<RaidBoard3D>(true)) foreach (var m in Of(board)) drawn[m] = board.name;
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            Assert.IsTrue(drawn.Keys.Any(m => m.name == "e5_masa"), "çelik masa toplandı");
            Assert.IsTrue(drawn.Keys.Any(m => m.name == "Ghost"), "tahtanın hayalet malzemesi toplandı");
            CheckEnvK(drawn);
        }

        /// <summary>
        /// Komuta odasının ve menünün malzemeleri envK almaz: baskın onları çizmez, ortak yedi malzemenin baskın kopyasını
        /// (<c>Art/Rev6/Ek5/Baskin/Materials/e5_*</c>) çizer. Kopya envK dışında aslıyla aynı.
        /// </summary>
        /// <summary>
        /// Odanın ve menünün bağımlılıkları; masanın baskın kütüphanesini bellekte tutan bağı (<c>RaidAssetPreload</c>, donma düzeltmesi)
        /// sayılmaz: kütüphane orada çizilmez.
        /// </summary>
        static string[] RoomDependencies()
        {
            var skip = new HashSet<string>(OtherScenes) { LibraryPath };
            var direct = AssetDatabase.GetDependencies(OtherScenes, false).Where(p => !skip.Contains(p)).ToArray();
            return AssetDatabase.GetDependencies(direct, true);
        }

        [Test]
        public void RoomMaterials_StayUntouched_RaidDrawsCopies()
        {
            var room = new HashSet<string>(RoomDependencies().Where(p => p.EndsWith(".mat", StringComparison.Ordinal)));
            var drawn = LibraryMaterials();
            var shared = drawn.Where(p => IsLit(p.Key) && room.Contains(AssetDatabase.GetAssetPath(p.Key))).Select(p => p.Key.name + " ← " + p.Value).ToList();
            Assert.IsEmpty(shared, "baskın, odanın ya da menünün malzemesini çiziyor: " + string.Join("; ", shared));
            foreach (var name in Copied)
            {
                string path = RoomMaterials + name + ".mat";
                Assert.IsTrue(room.Contains(path), name + " odada ya da menüde kullanılıyor (kullanılmıyorsa kopya gereksiz)");
                var original = AssetDatabase.LoadAssetAtPath<Material>(path);
                var copy = AssetDatabase.LoadAssetAtPath<Material>(RaidCopies + name + ".mat");
                Assert.IsNotNull(copy, "e5_" + name);
                Assert.IsTrue(drawn.ContainsKey(copy), "e5_" + name + " baskında kullanılıyor");
                Assert.IsNull(original.GetTexture("_OcclusionMap"), name + ": odanın malzemesinde Occlusion yok");
                Assert.AreEqual(original.shader, copy.shader, name);
                Assert.AreEqual(original.renderQueue, copy.renderQueue, name + " kuyruk");
                foreach (var p in new[] { "_BaseColor", "_EmissionColor" }) Assert.AreEqual(original.GetColor(p), copy.GetColor(p), name + p);
                foreach (var p in new[] { "_Metallic", "_Smoothness", "_Surface", "_SrcBlend", "_DstBlend", "_Cull" }) Assert.AreEqual(original.GetFloat(p), copy.GetFloat(p), 1e-6f, name + p);
                foreach (var p in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }) Assert.AreEqual(original.GetTexture(p), copy.GetTexture(p), name + p);
            }
        }

        /// <summary>GLB setinin 471 malzemesinin envK'sı üretecin JSON'undaki değer (kaynağı tasarımın envMapIntensity'si).</summary>
        [Test]
        public void GlbSet_EnvKFollowsTheGeneratedTable()
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var mats = Rev6Ek4MenuGlb.Load(set).unityMaterials;
            Assert.Greater(mats.Count(), 400);
            foreach (var v in mats)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name));
                Assert.IsNotNull(m, v.name);
                Assert.AreEqual(Mathf.Min(1f, v.envK), Rev6EnvK.Read(m), 1e-4f, v.name + " envK");
            }
        }

        /// <summary>
        /// Maskesiz malzemenin pürüzsüzlüğü de JSON'dan. Piyon harflerinin kromu kareye göre ayarlıdır (Ek5-V243: kaynakta 0,68, burada 0,73)
        /// ve o malzemeyi yalnız T, E ve A taşları kullanır. Asansör kabininin kapı çerçevesi de öyle (Ek5-V385: kaynakta 0,7, burada 0,82;
        /// yalnız asansörde).
        /// </summary>
        [Test]
        public void GlbSet_SmoothnessFollowsTheGeneratedTable_LetterChromeIsFitted()
        {
            const string chrome = "e5b_ortak_tas_A_m3";
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var table = Rev6Ek4MenuGlb.Load(set);
            int count = 0;
            foreach (var v in table.unityMaterials.Where(v => v.smoothness.HasValue))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name));
                if (!m.HasProperty("_Smoothness") || m.GetTexture("_MetallicGlossMap") != null) continue;
                count++;
                Assert.AreEqual(v.smoothness.Value, m.GetFloat("_Smoothness"), 1e-4f, v.name + " pürüzsüzlük");
            }
            Assert.Greater(count, 200);
            Assert.AreEqual(0.73f, AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(chrome)).GetFloat("_Smoothness"), 1e-4f);
            var users = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Corrigible/Desk/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AssetDatabase.GetDependencies(p, false).Contains(set.MaterialPath(chrome))).Select(Path.GetFileNameWithoutExtension).OrderBy(n => n);
            CollectionAssert.AreEqual(new[] { "tas_A", "tas_E", "tas_T" }, users, "harflerin kromu yalnız harflerde");
            // Ek5-G9 düzeltmesi (Ek5-V385): asansör kabininin kapı çerçevesi kaynakta 0,7, A5'e göre 0,82; yalnız asansörde
            const string cabin = "e5b_kural_asansor_kabini_m3";
            Assert.AreEqual(0.82f, AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(cabin)).GetFloat("_Smoothness"), 1e-4f);
            var cabinUsers = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Corrigible/Desk/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AssetDatabase.GetDependencies(p, false).Contains(set.MaterialPath(cabin))).Select(Path.GetFileNameWithoutExtension).OrderBy(n => n);
            CollectionAssert.AreEqual(new[] { "asansor_kabini", "RaidLift" }, cabinUsers, "kabin çerçevesi yalnız asansörde");
            // Ek5-I1b (Ek5-V431): yürüyen yolun rayı kaynakta 0,72, burada 0,90; taban rengi kaynağında (sonraki test)
            Assert.AreEqual(0.9f, AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath("e5b_kural_yuruyen_yol_4kare_m1")).GetFloat("_Smoothness"), 1e-4f);
        }

        /// <summary>
        /// Ek5-I1b (Ek5-V431): malzemenin taban rengi ve alfası JSON'dan. Dört malzeme yönlü ortamın (Ek5-V408) ışığına göre ayarlıdır
        /// (<c>baskin_glb.py</c> COLOR_FIT): paftanın derzi, iki kanal çerçevesi ve EDDY'nin giriş kapısı. Kaynağın rengi GLB
        /// girdisinin <c>baseHex</c>'inde kalır; tasarımın paletinden gelen üç makine malzemesi (<see cref="Palette"/>) dışında ikisi ayrılmaz.
        /// </summary>
        [Test]
        public void GlbSet_BaseColourFollowsTheGeneratedTable_FourAreFitted()
        {
            var fit = new Dictionary<string, (string source, string value)>
            {
                ["e5b_pafta_pafta_bos_m1"] = ("#4A5054", "#3C4144"),
                ["e5b_ortak_kanal_3kare_m8"] = ("#FFFFFF", "#E4E4E4"), ["e5b_HEADWATER_kanal_3kare_m2"] = ("#FFFFFF", "#E4E4E4"),
                ["e5b_EDDY_kapi_giris_m0"] = ("#BABEBD", "#A6A9A9"),
            };
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var units = Rev6Ek4MenuGlb.Load(set).unityMaterials.ToDictionary(v => v.name);
            foreach (var v in units.Values)
            {
                var c = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name)).GetColor("_BaseColor");
                Assert.AreEqual(v.baseHex.TrimStart('#').ToUpperInvariant(), ColorUtility.ToHtmlStringRGB(c), v.name + " taban rengi");
                Assert.AreEqual(v.alpha, c.a, 1e-4f, v.name + " alfa");
            }
            var fitted = new HashSet<string>();
            foreach (var entry in Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(set.jsonPath)).SelectTokens("glbs.*.materials[*]"))
            {
                string name = (string)entry["unity"], source = (string)entry["baseHex"];
                if (name == null || source == units[name].baseHex || Palette.ContainsKey(name)) continue;   // paletten gelen üç makine malzemesi: sonraki test
                fitted.Add(name);
                Assert.IsTrue(fit.TryGetValue(name, out var want), name + ": rengi kaynaktan ayrı, COLOR_FIT'te olmalı");
                Assert.AreEqual(want, (source, units[name].baseHex), name);
            }
            CollectionAssert.AreEquivalent(fit.Keys, fitted, "dört malzeme");
        }

        /// <summary>Ek5-I2: GLB'de çoğaltıcı kopyasının açık grisiyle çıkmış makine malzemesi → (kaynağın rengi, tasarımın palet malzemesi,
        /// Ek5-I8: ms dokusunun pürüzsüzlüğüne çarpan).</summary>
        static readonly Dictionary<string, (string source, string palette, float gloss)> Palette = new Dictionary<string, (string, string, float)>
        {
            ["e5b_makine_capa_robotu_m4"] = ("#8D9196", "e5b_makine_alev_robotu_m6", 0.84f),
            ["e5b_makine_capa_robotu_m3"] = ("#777B80", "e5b_makine_alev_robotu_m9", 0.72f),
            ["e5b_makine_montajci_m11"] = ("#777B80", "e5b_makine_alev_robotu_m9", 0.72f),
        };

        /// <summary>
        /// Ek5-I2 (Ek5-S173 (b), S178 (b)): dokuz makinenin gövdesi ve yanı, montajcının hunisi tasarımın boyalı metalini çizer
        /// (<c>baskin_glb.py</c> PALETTE_FIT; mmat.js body ve side): taban, normal ve ms dokusu, döşeme ve normalin gücü paletin
        /// malzemesinin. Dokular UV ister: bu malzemeyi çizen her ağda UV0 var. Huninin iki yüzü sonraki testte. Ek5-I8 (Ek5-V444): pürüzsüzlük
        /// paletinkinden düşük (dar açıda URP'nin çevre yansıması tasarımdan çok açılıyordu); değer üretecin tablosunda ve paletin kendisinde 1.
        /// </summary>
        [Test]
        public void GlbSet_MachineBodiesAndHopper_DrawTheDesignPalette()
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var table = Rev6Ek4MenuGlb.Load(set).unityMaterials.ToDictionary(v => v.name);
            foreach (var (name, (source, palette, gloss)) in Palette.Select(p => (p.Key, p.Value)))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(name));
                var want = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(palette));
                foreach (var t in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                {
                    Assert.IsNotNull(want.GetTexture(t), palette + t);
                    Assert.AreSame(want.GetTexture(t), m.GetTexture(t), name + t + " paletinki");
                }
                Assert.AreEqual(want.GetTextureScale("_BaseMap"), m.GetTextureScale("_BaseMap"), name + " döşeme");
                Assert.AreEqual(want.GetColor("_BaseColor"), m.GetColor("_BaseColor"), name + " renk dokudan");
                foreach (var f in new[] { "_BumpScale", "_OcclusionStrength" }) Assert.AreEqual(want.GetFloat(f), m.GetFloat(f), 1e-5f, name + f);
                Assert.AreEqual((1f, (float?)null), (want.GetFloat("_Smoothness"), table[palette].smoothness), palette + " paletin kendisi değişmez");
                Assert.AreEqual(gloss, table[name].smoothness.Value, 1e-5f, name + " üretecin tablosu");
                Assert.AreEqual(gloss, m.GetFloat("_Smoothness"), 1e-5f, name + " pürüzsüzlük");
                CollectionAssert.AreEquivalent(want.shaderKeywords, m.shaderKeywords, name + " anahtarlar");
                Assert.AreEqual(2f, m.GetFloat("_Cull"), name + " tek yüzlü");

                var users = new List<string>();
                foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/makine" }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    var drawn = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterials.Contains(m)).ToList();
                    if (drawn.Count == 0) continue;
                    users.Add(Path.GetFileNameWithoutExtension(path));
                    foreach (var r in drawn) Assert.IsTrue(r.GetComponent<MeshFilter>().sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0), path + "/" + r.name + " UV0");
                }
                // Kopya (cogaltici_kopyasi) çizilmiyor; çizilirse kendi açık grisini ister
                CollectionAssert.AreEquivalent(name.EndsWith("montajci_m11") ? new[] { "montajci" } : new[]
                {
                    "capa_robotu", "cogaltici_kopyasi", "itki_dronu", "kilitleyici", "kiragi_dronu", "kizgin_robot", "montajci", "muhurleyici", "tampon", "zirhli_dron",
                }, users, name + " kullanıcıları");
                foreach (var entry in Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(set.jsonPath)).SelectTokens("glbs.*.materials[*]").Where(e => (string)e["unity"] == name))
                    Assert.AreEqual(source, (string)entry["baseHex"], name + ": GLB girdisi kaynağın rengini söyler");
            }
            var library = LibraryMaterials();
            Assert.IsFalse(AssetDatabase.GetDependencies(LibraryPath, true).Any(p => p.EndsWith("/cogaltici_kopyasi.prefab", StringComparison.Ordinal)), "çoğaltıcının kopyası çizilmiyor");
            foreach (var name in Palette.Keys) Assert.IsTrue(library.Keys.Any(m => m.name == name), name + " baskında çiziliyor");
        }

        /// <summary>
        /// Ek5-I2: tasarımın iki yüzlü hunisi (sk2.js assembler, DoubleSide) ağda iki tek yüzlü kabuktur (<c>baskin_glb.py</c> TWO_FACED): her
        /// üçgenin aynı köşelerde ters yüzlü eşi var, normal üçgenin kendi yüzünden. URP Lit arka yüzün normalini çevirmez; tek ağla huninin
        /// içi ve dışı tasarımdan çok açık çıkıyordu.
        /// </summary>
        [Test]
        public void AssemblerHopper_IsTwoSingleSidedShells()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/makine/montajci.prefab");
            var mesh = go.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.sharedMaterials.Any(m => m.name == "e5b_makine_montajci_m11")).GetComponent<MeshFilter>().sharedMesh;
            var (v, n, t) = (mesh.vertices, mesh.normals, mesh.triangles);
            Assert.AreEqual(16 * 3, t.Length, "sekiz üçgenin iki yüzü");
            string At(Vector3 p) => p.ToString("F4");
            var faces = new List<(string corners, Vector3 normal)>();
            for (int i = 0; i < t.Length; i += 3)
            {
                var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                for (int j = 0; j < 3; j++) Assert.Greater(Vector3.Dot(face, n[t[i + j]]), 0.999f, "normal üçgenin yüzünden");
                faces.Add((string.Join("|", new[] { At(v[t[i]]), At(v[t[i + 1]]), At(v[t[i + 2]]) }.OrderBy(c => c, StringComparer.Ordinal)), face));
            }
            foreach (var pair in faces.GroupBy(f => f.corners))
                Assert.IsTrue(pair.Count() == 2 && Vector3.Dot(pair.First().normal, pair.Last().normal) < -0.999f, "ters yüzlü eş: " + pair.Key);
        }

        /// <summary>
        /// Ek5-H2 düzeltmesi (Ek5-V393): maskesiz malzemenin metalliği JSON'dan (üretecin tablosu). EDDY'nin kopya kabininin kırmızı gövdesi
        /// kareye göre ayarlıdır (<c>baskin_glb.py</c> METAL_FIT: kaynakta 0,35, burada 0,15; E1 / E2 / E3'te güney ve eğri yüz ΔE00 ≤ 5) ve o
        /// malzemeyi yalnız kabin kullanır.
        /// </summary>
        [Test]
        public void GlbSet_MetallicFollowsTheGeneratedTable_CopyCabinetIsFitted()
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var table = Rev6Ek4MenuGlb.Load(set);
            int count = 0;
            foreach (var v in table.unityMaterials.Where(v => v.metallic.HasValue))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name));
                if (!m.HasProperty("_Metallic") || m.GetTexture("_MetallicGlossMap") != null) continue;
                count++;
                Assert.AreEqual(v.metallic.Value, m.GetFloat("_Metallic"), 1e-4f, v.name + " metallik");
            }
            Assert.Greater(count, 400);
            const string cabin = "e5b_EDDY_kopya_kabini_m1";
            Assert.AreEqual(0.15f, AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(cabin)).GetFloat("_Metallic"), 1e-4f);
            var users = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Corrigible/Desk/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AssetDatabase.GetDependencies(p, false).Contains(set.MaterialPath(cabin))).Select(Path.GetFileNameWithoutExtension).OrderBy(n => n);
            CollectionAssert.AreEqual(new[] { "kopya_kabini" }, users, "kabinin gövdesi yalnız kopya kabininde");
        }

        /// <summary>
        /// Saydam ve dokulu malzemelerin taban dokusu alfasını içe aktarır (B4'ten kalma hata: 12'sinde alfa atılıyor, saydam düzlem dolu
        /// çiziliyordu). İçe aktarılmış alfa kaynağın PNG'siyle karşılaştırılır; pay BC7 sıkıştırmasının.
        /// </summary>
        [Test]
        public void GlbSet_TransparentTextures_KeepTheSourceAlpha()
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            int count = 0;
            foreach (var v in Rev6Ek4MenuGlb.Load(set).unityMaterials.Where(v => v.surface == "Transparent"))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name));
                if (!(m.GetTexture("_BaseMap") is Texture2D texture)) continue;
                count++;
                var (max, mean) = AlphaDifference(texture);
                Assert.LessOrEqual(max, 16, v.name + ": " + texture.name + " alfasının en büyük farkı (0–255)");
                Assert.LessOrEqual(mean, 2.0, v.name + ": " + texture.name + " alfasının ortalama farkı (0–255)");
            }
            // SonSalter_DuvarHasari: yıkık modellerin tel örgüsü (WAYPOINT duvar_yikik m4, duvar2_yikik m5; PARAGON duvar_yikik m6; EDDY duvar3_yikik m6, m9)
            Assert.AreEqual(28, count, "saydam ve dokulu malzeme (Ek5-C1'in 15'i, Ek5-G2a'nın 8'i, duvar hasarının 5'i)");
        }

        static (int max, double mean) AlphaDifference(Texture2D imported)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var read = new Texture2D(imported.width, imported.height, TextureFormat.RGBA32, false, true);
            var target = RenderTexture.GetTemporary(imported.width, imported.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                source.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(imported)));
                Assert.AreEqual((source.width, source.height), (imported.width, imported.height), imported.name + " boyutu");
                Graphics.Blit(imported, target);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, imported.width, imported.height), 0, 0);
                var a = source.GetPixels32(); var b = read.GetPixels32();
                int max = 0; long sum = 0;
                for (int i = 0; i < a.Length; i++) { int d = Mathf.Abs(a[i].a - b[i].a); max = Mathf.Max(max, d); sum += d; }
                return (max, sum / (double)a.Length);
            }
            finally
            {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(source); Object.DestroyImmediate(read);
            }
        }
    }
}
