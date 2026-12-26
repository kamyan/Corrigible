using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E1 · menü GLB seti (E1_plan §1c): <c>Tools/ek4/menu_glb.py</c>'nin ürettiği <c>menu_glb_malzeme.json</c>'dan
    /// <list type="number">
    /// <item>dokuların içe aktarma ayarlarını (taban/ışıma sRGB, MS doğrusal ve alfası girişten, normal Flip Green; hepsinde mip, Trilinear,
    /// Aniso 8, NPOT None, 4096, High Quality; 4'ün katı olmayan sıkıştırmasız; sarma JSON'dan),</item>
    /// <item>URP/Lit malzemelerini (<c>Menu/Materials/e4m_*.mat</c>; var olanın GUID'i korunur, değerler yeniden yazılır),</item>
    /// <item>kullanılan 18 GLB'nin prefab varyantlarını (<see cref="Rev6Paths.Ek4MenuPrefabDir"/>: düğüm adıyla malzeme ataması, gizli
    /// düğümler, gölge) kurar ve</item>
    /// <item>raporu <see cref="StatusPath"/>'e yazar (glTF shader'ı kullanan renderer sayısı 0 olmalı).</item>
    /// </list>
    /// Tekrar koşmak güvenlidir: değişmeyen içe aktarmaya dokunmaz. Sahnelere dokunmaz (varyantlar önizleme sahnesinde kurulur).
    /// GLB yeniden içe aktarılırsa araç yeniden koşulur.
    /// <para>Ek 4 · E4 adım 2a: ikinci küme <see cref="K9Set"/> (odadaki K9 dolabı; <c>menu_glb.py --k9</c>'un <c>Oda/K9/k9_glb_malzeme.json</c>'u):
    /// malzemeler <c>Oda/K9/Materials/e4k9_*.mat</c>, varyantlar <c>Prefabs/Rev6Ek4/Oda</c>, menü dokularına salt okunur başvuru. Menü kümesinin
    /// yolları ve davranışı değişmedi (<see cref="MenuSet"/>; eski sabitler ve metotlar menü kümesidir).</para>
    /// <para>Ek 4 · E4 adım 4a: üçüncü küme <see cref="SalterSet"/> (son şalterin Ek 3 modeli; <c>Tools/ek4/salter_glb.py</c>'nin
    /// <c>Salter/salter_glb_malzeme.json</c>'u): malzemeler <c>Salter/Materials/e4_salter_*.mat</c>, varyantlar <c>Prefabs/Rev6Ek4/Salter</c>.
    /// Bu küme JSON'un isteğe bağlı alanlarını kullanır: <see cref="Glb.nodeNames"/> (adlı düğümler), <see cref="Glb.nodeMaterials"/>
    /// (alt ağ başına malzeme), <see cref="Mat.bumpScale"/>, <see cref="Mat.cull"/>, <see cref="Tex.wrapV"/>. Alanlar yoksa (menü ve K9)
    /// davranış öncekiyle aynı.</para>
    /// <para>Ek 5 · Ek5-B2a: <see cref="BaskinSet"/>'e paftanın GLB'si katıldı. JSON'da <see cref="Glb.rootPose"/> varsa prefab GLB'nin varyantı
    /// değil sarılı prefab'dır: kök (tahta dünyasındaki yeri) → <see cref="PosedChild"/> (dönüş) → GLB örneği. Kurulum bir gruba
    /// daraltılabilir (<see cref="StartBaskin(string)"/>): öteki grupların malzeme, doku ve prefab'larına dokunulmaz.</para>
    /// </summary>
    public static class Rev6Ek4MenuGlb
    {
        /// <summary>Bir GLB kümesinin yolları (menü ya da oda).</summary>
        public sealed class GlbSet
        {
            public string title, jsonPath, glbDir, materialDir, prefabDir, statusPath, script;
            /// <summary>
            /// Ek 4 · E5 B3f (Ek4-V220): ışıma <c>_EmissionColor</c>'a doğrusal × güç yazılır (<see cref="Color.gamma"/> yok). URP/Lit'in [HDR]
            /// <c>_EmissionColor</c>'ı doğrusal renk uzayında shader'a dönüşümsüz gider; tasarımın (three.js) ışıması doğrusaldır. Yalnız
            /// <see cref="BaskinSet"/>'te açık; menü, K9 ve şalter setleri E1–E4'te ölçülen hâlleriyle <c>.gamma</c>'da kalır (Ek4-S167).
            /// </summary>
            public bool linearEmission;
            public string MaterialPath(string name) => materialDir + "/" + name + ".mat";
            public string VariantPath(string glb) => prefabDir + "/" + glb + ".prefab";
            public string ModelPath(string glb) => glbDir + "/" + glb + ".glb";
        }

        public static readonly GlbSet MenuSet = new GlbSet
        {
            title = "Ek 4 · menü GLB seti", jsonPath = Rev6Paths.Ek4MenuDir + "/menu_glb_malzeme.json", glbDir = Rev6Paths.Ek4MenuDir + "/Glb",
            materialDir = Rev6Paths.Ek4MenuDir + "/Materials", prefabDir = Rev6Paths.Ek4MenuPrefabDir, statusPath = "Temp/ek4_menu_glb.txt",
            script = "Tools/ek4/menu_glb.py",
        };

        /// <summary>Ek 4 · E4 2a: odadaki K9 dolabının üç GLB'si (gövde, kapak, duvar ve boru).</summary>
        public static readonly GlbSet K9Set = new GlbSet
        {
            title = "Ek 4 · oda K9 GLB seti", jsonPath = Rev6Paths.Ek4AssetsDir + "/Oda/K9/k9_glb_malzeme.json", glbDir = Rev6Paths.Ek4AssetsDir + "/Oda/K9/Glb",
            materialDir = Rev6Paths.Ek4AssetsDir + "/Oda/K9/Materials", prefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Oda",
            statusPath = "Temp/ek4_k9_glb.txt", script = "Tools/ek4/menu_glb.py --k9",
        };

        /// <summary>Ek 4 · E4 4a: son şalterin altı GLB'si (gövde, tabela, bant, düşmüş bant, mühür, kesik mühür).</summary>
        public static readonly GlbSet SalterSet = new GlbSet
        {
            title = "Ek 4 · son şalter GLB seti", jsonPath = Rev6Paths.Ek4AssetsDir + "/Salter/salter_glb_malzeme.json",
            glbDir = Rev6Paths.Ek4AssetsDir + "/Salter/Glb", materialDir = Rev6Paths.Ek4AssetsDir + "/Salter/Materials",
            prefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Salter", statusPath = "Temp/ek4_salter_glb.txt", script = "Tools/ek4/salter_glb.py",
        };

        /// <summary>Belge çekmecesi (25 Aralık 2026): kapının yanındaki çekmecenin tek GLB'si; ışıması koddan, doğrusal.</summary>
        public static readonly GlbSet CekmeceSet = new GlbSet
        {
            title = "Belge çekmecesi GLB seti", jsonPath = Rev6Paths.Ek4AssetsDir + "/Oda/Cekmece/cekmece_glb_malzeme.json",
            glbDir = Rev6Paths.Ek4AssetsDir + "/Oda/Cekmece/Glb", materialDir = Rev6Paths.Ek4AssetsDir + "/Oda/Cekmece/Materials",
            prefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Oda", statusPath = "Temp/ek4_cekmece_glb.txt", script = "Tools/ek4/cekmece_glb.py",
            linearEmission = true,
        };

        /// <summary>
        /// Ek 4 · E5 B4: baskının GLB'leri (131; ortak, makine, 13 YZ kiti, kural (Ek5-G2a: 22), pafta). GLB anahtarı "&lt;grup&gt;/&lt;ad&gt;"; varyantlar
        /// <c>Prefabs/Rev6Ek4/Baskin/&lt;grup&gt;/&lt;ad&gt;</c>. envK her malzemede yazılı (Ek5-B3 pafta, Ek5-C1/C2 ötekiler; çoğu 0,35, pah şeridi 1). Işıma doğrusal yazılır
        /// (<see cref="GlbSet.linearEmission"/>, E5 B3f, Ek4-V220).
        /// Ek5-B2a: + <c>pafta/pafta_bos</c> (sarılı prefab, <see cref="Glb.rootPose"/>); <c>pafta/pafta_tek_oda</c> yalnız test kâhini
        /// (<see cref="Data.glbs"/>'te var, <see cref="Data.usedGlbs"/>'te yok: prefab'ı ve malzemesi kurulmaz).
        /// </summary>
        public static readonly GlbSet BaskinSet = new GlbSet
        {
            title = "Ek 4 · baskın GLB seti", jsonPath = Rev6Paths.Ek4AssetsDir + "/Baskin/baskin_glb_malzeme.json",
            glbDir = Rev6Paths.Ek4AssetsDir + "/Baskin/Glb", materialDir = Rev6Paths.Ek4AssetsDir + "/Baskin/Materials",
            prefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin", statusPath = "Temp/ek4_baskin_glb.txt", script = "Tools/ek4/baskin_glb.py",
            linearEmission = true,
        };

        public const string JsonPath = Rev6Paths.Ek4MenuDir + "/menu_glb_malzeme.json";
        public const string GlbDir = Rev6Paths.Ek4MenuDir + "/Glb";
        public const string TextureDir = Rev6Paths.Ek4MenuDir + "/Textures";
        public const string MaterialDir = Rev6Paths.Ek4MenuDir + "/Materials";
        public const string StatusPath = "Temp/ek4_menu_glb.txt";
        public const string GltfShaderName = "Shader Graphs/glTF-pbrMetallicRoughness";
        /// <summary>Sarılı prefab'da GLB'yi taşıyan dönük düğüm (baskın parçalarındaki adla aynı).</summary>
        public const string PosedChild = "GLB_kok";
        const int TexturesPerStep = 8;

        // ---------------------------------------------------------------------------------------------------------------------
        // JSON (Tools/ek4/menu_glb.py biçimi)
        // ---------------------------------------------------------------------------------------------------------------------

        public sealed class Data
        {
            public List<string> usedGlbs;
            public Dictionary<string, Glb> glbs;
            public List<Mat> unityMaterials;
            public List<Tex> textures;
        }

        public sealed class Glb
        {
            public List<Entry> materials;
            public List<int> hiddenNodes;
            /// <summary>İsteğe bağlı (son şalter): adlı düğümler (glTFast düğümü adıyla kurar) → glTF indisi.</summary>
            public Dictionary<string, int> nodeNames;
            /// <summary>İsteğe bağlı (son şalter): ağlı düğüm → alt ağ (primitif) sırasıyla Unity malzemeleri.</summary>
            public Dictionary<int, List<string>> nodeMaterials;
            /// <summary>İsteğe bağlı (Ek 5 paftası, Ek5-V14, V15): doluysa prefab sarılıdır: kök <see cref="RootPose.position"/>'da, altında
            /// <see cref="PosedChild"/> <see cref="RootPose.euler"/> dönüşüyle, onun altında GLB. Yoksa prefab GLB'nin varyantıdır.</summary>
            public RootPose rootPose;
        }

        public sealed class RootPose
        {
            public float[] position, euler;
            public Vector3 Position => new Vector3(position[0], position[1], position[2]);
            public Quaternion Rotation => Quaternion.Euler(euler[0], euler[1], euler[2]);
        }

        public sealed class Entry
        {
            public int materialIndex;
            public string catalogId, unity, raw, surface;
            public List<int> nodes;
            public bool castShadows, receiveShadows;
        }

        public sealed class Mat
        {
            public string name, kind, catalogId, baseHex, surface, wrap;
            public float alpha, envK;
            public float? metallic, smoothness;
            public float[] emissionLinear, tiling;
            /// <summary>İsteğe bağlı (baskın): taban dokusunun kayması (glTF ölçeği tam sayı değilse 1 − sv; glTFast V'yi çevirir); yoksa 0.</summary>
            public float[] offset;
            public Dictionary<string, string> textures;
            public bool receiveShadows;
            /// <summary>İsteğe bağlı: normal haritasının ölçeği (glTF normalTexture.scale); yoksa 1.</summary>
            public float? bumpScale;
            /// <summary>İsteğe bağlı: "Off" çift yüzlü (glTF doubleSided); yoksa arka yüz kırpılır.</summary>
            public string cull;
            /// <summary>İsteğe bağlı (kural nesneleri, Ek5-G2a): saydam malzemenin kuyruk kayması (kaynağın renderOrder'ı); yoksa 0.</summary>
            public int? queueOffset;
        }

        public sealed class Tex
        {
            public string file, role, wrap, compression;
            /// <summary>İsteğe bağlı: V sarması U'dan farklıysa (bandın kayışı: U Repeat, V Clamp).</summary>
            public string wrapV;
            public int w, h;
        }

        public static Data Load() => Load(MenuSet);

        public static Data Load(GlbSet set)
        {
            if (!File.Exists(set.jsonPath)) throw new FileNotFoundException("önce " + set.script + " koşulmalı", set.jsonPath);
            return JsonConvert.DeserializeObject<Data>(File.ReadAllText(set.jsonPath));
        }

        public static string MaterialPath(string name) => MaterialDir + "/" + name + ".mat";
        public static string VariantPath(string glb) => Rev6Paths.Ek4MenuPrefabDir + "/" + glb + ".prefab";
        public static string ModelPath(string glb) => GlbDir + "/" + glb + ".glb";

        /// <summary>glTFast düğüm adı <c>Node-&lt;i&gt;</c> → glTF düğüm indisi (alt varlık sırası glTF sırası değildir, K32).</summary>
        public static bool TryNodeIndex(string name, out int index)
        {
            index = -1;
            return name != null && name.StartsWith("Node-", StringComparison.Ordinal) && int.TryParse(name.Substring(5), out index);
        }

        /// <summary>Renderer adı → glTF düğüm indisi: <c>Node-i</c> ya da (son şalter) JSON'un adlı düğümü.</summary>
        public static bool TryNode(Glb g, string name, out int index)
        {
            if (TryNodeIndex(name, out index)) return true;
            return g.nodeNames != null && name != null && g.nodeNames.TryGetValue(name, out index);
        }

        /// <summary>Düğümün beklenen malzeme adları (alt ağ sırasıyla; gizli/boşsa boş dizi).</summary>
        public static string[] Expected(Glb g, int node, Entry e)
            => g.nodeMaterials != null && g.nodeMaterials.TryGetValue(node, out var list) ? list.ToArray()
                : e.unity != null ? new[] { e.unity } : new string[0];

        /// <summary>GLB'nin düğüm → girdi tablosu.</summary>
        public static Dictionary<int, Entry> ByNode(Glb g)
        {
            var map = new Dictionary<int, Entry>();
            foreach (var e in g.materials)
                foreach (var n in e.nodes) map[n] = e;
            return map;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // Koşu
        // ---------------------------------------------------------------------------------------------------------------------

        static Rev6StepRunner runner;

        [MenuItem("Corrigible/Rev6/Ek 4/Menü GLB setini kur")]
        static void Menu() => Debug.Log("[Ek4] " + Start());

        [MenuItem("Corrigible/Rev6/Ek 4/Oda K9 GLB setini kur")]
        static void MenuK9() => Debug.Log("[Ek4] " + StartK9());

        /// <summary>Adım adım kurulumu başlatır ve hemen döner; durum <see cref="StatusPath"/>'te (son satır "bitti").</summary>
        public static string Start() => Start(MenuSet);

        /// <summary>Ek 4 · E4 2a: K9 kümesinin kurulumu; durum <c>Temp/ek4_k9_glb.txt</c>'te.</summary>
        public static string StartK9() => Start(K9Set);

        [MenuItem("Corrigible/Rev6/Ek 4/Son şalter GLB setini kur")]
        static void MenuSalter() => Debug.Log("[Ek4] " + StartSalter());

        /// <summary>Ek 4 · E4 4a: son şalter kümesinin kurulumu; durum <c>Temp/ek4_salter_glb.txt</c>'te.</summary>
        public static string StartSalter() => Start(SalterSet);

        public static string StatusSalter() => Rev6StepRunner.ReadStatus(SalterSet.statusPath);

        [MenuItem("Corrigible/Rev6/Ek 4/Belge çekmecesi GLB setini kur")]
        static void MenuCekmece() => Debug.Log("[Ek4] " + StartCekmece());

        /// <summary>Belge çekmecesi kümesinin kurulumu; durum <c>Temp/ek4_cekmece_glb.txt</c>'te.</summary>
        public static string StartCekmece() => Start(CekmeceSet);

        [MenuItem("Corrigible/Rev6/Ek 4/Baskın GLB setini kur")]
        static void MenuBaskin() => Debug.Log("[Ek4] " + StartBaskin());

        /// <summary>Ek 4 · E5 B4: baskın kümesinin kurulumu; durum <c>Temp/ek4_baskin_glb.txt</c>'te.</summary>
        public static string StartBaskin() => Start(BaskinSet);

        /// <summary>Ek5-B2a: baskın kümesinin yalnız bir grubu (ör. <c>"pafta"</c>): o grubun prefab'ları, kullandıkları malzemeler ve dokular.</summary>
        public static string StartBaskin(string group) => Start(BaskinSet, group);

        public static string StatusBaskin() => Rev6StepRunner.ReadStatus(BaskinSet.statusPath);

        public static string Start(GlbSet set, string group = null)
        {
            if (runner != null && runner.Running) return "koşu sürüyor · " + set.statusPath;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "HATA: Play modunda koşmaz";
            runner = Build(set, group);
            return runner.Start();
        }

        /// <summary>JSON'u bir gruba daraltır (GLB anahtarı "<paramref name="group"/>/…"): kullanılan GLB'ler, onların malzemeleri ve o
        /// malzemelerin dokuları. Grup boşsa JSON olduğu gibi.</summary>
        public static Data Load(GlbSet set, string group)
        {
            var data = Load(set);
            if (string.IsNullOrEmpty(group)) return data;
            data.usedGlbs = data.usedGlbs.Where(k => k.StartsWith(group + "/", StringComparison.Ordinal)).ToList();
            if (data.usedGlbs.Count == 0) throw new InvalidOperationException("grupta GLB yok: " + group);
            var names = new HashSet<string>(data.usedGlbs.Select(k => data.glbs[k]).SelectMany(g => g.materials.Select(e => e.unity)
                .Concat(g.nodeMaterials == null ? Enumerable.Empty<string>() : g.nodeMaterials.Values.SelectMany(l => l))).Where(n => n != null));
            data.unityMaterials = data.unityMaterials.Where(m => names.Contains(m.name)).ToList();
            var files = new HashSet<string>(data.unityMaterials.Where(m => m.textures != null).SelectMany(m => m.textures.Values));
            data.textures = data.textures.Where(t => files.Contains(t.file)).ToList();
            return data;
        }

        /// <summary>Bütün adımları şimdi koşar (menüden ya da uzun zaman aşımlı çağrıdan).</summary>
        public static string RunAll() => Build(MenuSet).RunAll();

        public static string Status() => Rev6StepRunner.ReadStatus(StatusPath);

        public static string StatusK9() => Rev6StepRunner.ReadStatus(K9Set.statusPath);

        static Rev6StepRunner Build(GlbSet set, string group = null)
        {
            var r = new Rev6StepRunner(set.title, set.statusPath);
            Data data = null;
            r.Add("veri", () =>
            {
                data = Load(set, group);
                AssetDatabase.Refresh();
                return (string.IsNullOrEmpty(group) ? "" : "grup " + group + ": ") + data.glbs.Count + " GLB, " + data.glbs.Values.Sum(g => g.materials.Count) + " glTF malzemesi, " +
                       data.unityMaterials.Count + " Unity malzemesi, " + data.textures.Count + " doku, " + data.usedGlbs.Count + " varyant";
            });
            var plan = Load(set, group);
            int texSteps = (plan.textures.Count + TexturesPerStep - 1) / TexturesPerStep;
            for (int s = 0; s < texSteps; s++)
            {
                int from = s * TexturesPerStep;
                r.Add("doku ayarları " + (s + 1) + "/" + texSteps, () => ConfigureTextures(data.textures.Skip(from).Take(TexturesPerStep)));
            }
            r.Add("malzemeler", () => BuildMaterials(set, data));
            r.Add("malzemeler (ikinci yazım)", () => BuildMaterials(set, data));
            foreach (var glb in plan.usedGlbs)
                r.Add("varyant " + glb, () => BuildVariant(set, data, glb));
            r.OnFinish(() => Report(set, data ?? Load(set, group)));
            return r;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // Adım 1: doku içe aktarma ayarları (glb_malzeme §7.2)
        // ---------------------------------------------------------------------------------------------------------------------

        static string ConfigureTextures(IEnumerable<Tex> list)
        {
            int changed = 0, same = 0;
            var missing = new List<string>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var t in list)
                {
                    if (!(AssetImporter.GetAtPath(t.file) is TextureImporter ti)) { missing.Add(Path.GetFileName(t.file)); continue; }
                    if (Configure(ti, t)) { ti.SaveAndReimport(); changed++; }
                    else same++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            if (missing.Count > 0) throw new InvalidOperationException("içe aktarılmamış doku: " + string.Join(", ", missing));
            return changed + " yeniden içe aktarıldı, " + same + " güncel";
        }

        struct Want
        {
            public bool normal, srgb, drip;
            public TextureImporterType type;
            public TextureImporterAlphaSource alpha;
            public TextureWrapMode wrap, wrapV;
            public TextureImporterCompression comp;
        }

        static Want WantFor(Tex t)
        {
            // "saydam" (Ek5-B2a): saydam malzemenin taban dokusu, alfası örtü ("damla" ile aynı ayar)
            bool normal = t.role == "normal", ms = t.role == "ms" || t.role == "ao", drip = t.role == "damla" || t.role == "saydam";
            return new Want
            {
                normal = normal, drip = drip, srgb = !normal && !ms,
                type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default,
                alpha = t.role == "ms" || drip ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None,
                wrap = t.wrap == "Repeat" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                wrapV = (t.wrapV ?? t.wrap) == "Repeat" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                comp = t.compression == "Uncompressed" ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ,
            };
        }

        /// <summary>İçe aktarıcı rol kuralına uyuyor mu (yalnız okur).</summary>
        public static bool Matches(TextureImporter ti, Tex t)
        {
            var w = WantFor(t);
            return ti.textureType == w.type && ti.sRGBTexture == w.srgb && ti.flipGreenChannel == w.normal && ti.alphaSource == w.alpha &&
                   ti.alphaIsTransparency == w.drip && ti.mipmapEnabled && ti.filterMode == FilterMode.Trilinear && ti.anisoLevel == 8 &&
                   ti.npotScale == TextureImporterNPOTScale.None && ti.maxTextureSize == 4096 && ti.textureCompression == w.comp &&
                   ti.wrapModeU == w.wrap && ti.wrapModeV == w.wrapV && !ti.isReadable && ti.textureShape == TextureImporterShape.Texture2D &&
                   !(w.normal && ti.convertToNormalmap);
        }

        /// <summary>Rol kuralını uygular; bir şey değiştiyse true (çağıran yeniden içe aktarır).</summary>
        public static bool Configure(TextureImporter ti, Tex t)
        {
            if (Matches(ti, t)) return false;
            var w = WantFor(t);
            ti.textureType = w.type;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = w.srgb;
            if (w.normal) ti.convertToNormalmap = false;
            ti.flipGreenChannel = w.normal;         // K33: dışa aktarıcı görüntüyü çevirmiş, G'yi çevirmemiş
            ti.alphaSource = w.alpha;
            ti.alphaIsTransparency = w.drip;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 4096;
            ti.textureCompression = w.comp;
            ti.wrapMode = w.wrap;
            if (w.wrapV != w.wrap) ti.wrapModeV = w.wrapV;
            ti.isReadable = false;
            return true;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // Adım 2: malzemeler (glb_malzeme §6.2)
        // ---------------------------------------------------------------------------------------------------------------------

        static string BuildMaterials(GlbSet set, Data data)
        {
            Directory.CreateDirectory(set.materialDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("URP/Lit yok");
            var black = AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek4Assets.BlackOcclusionPath);
            if (black == null) throw new InvalidOperationException("envK siyah dokusu yok: " + Rev6Ek4Assets.BlackOcclusionPath);
            int created = 0;
            var touched = new List<Material>();
            foreach (var v in data.unityMaterials)
            {
                string path = set.MaterialPath(v.name);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(lit) { name = v.name };
                    AssetDatabase.CreateAsset(m, path);
                    created++;
                }
                Apply(m, v, lit, black, set.linearEmission);
                EditorUtility.SetDirty(m);
                touched.Add(m);
            }
            // URP malzeme postprocessor'ı yeni malzemeyi ilk kayıtta yükseltir; değerler ikinci adımda yeniden yazılır (Rev3MaterialSetup).
            // Yalnız bu malzemeler kaydedilir (SaveAssets bellekte kirli başka varlıkları, ör. URP'nin yükselttiği RP varlıklarını da yazardı).
            foreach (var m in touched) AssetDatabase.SaveAssetIfDirty(m);
            return data.unityMaterials.Count + " malzeme (" + created + " yeni)";
        }

        static Texture2D TexOf(Mat v, string role)
        {
            if (v.textures == null || !v.textures.TryGetValue(role, out var path) || string.IsNullOrEmpty(path)) return null;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) throw new InvalidOperationException(v.name + ": doku yok: " + path);
            return t;
        }

        /// <summary>JSON değerlerini URP/Lit malzemesine yazar (glb_malzeme §6.2; E1_plan §1c Adım 2). <paramref name="linearEmission"/>:
        /// ışıma doğrusal × güç olarak yazılır (<see cref="GlbSet.linearEmission"/>, yalnız baskın seti); kapalıyken E1'in K29 yazımı
        /// (<c>.gamma</c>).</summary>
        public static void Apply(Material m, Mat v, Shader lit, Texture2D black, bool linearEmission = false)
        {
            if (m.shader != lit) m.shader = lit;
            m.SetFloat("_WorkflowMode", 1f);
            ColorUtility.TryParseHtmlString(v.baseHex, out var baseColor);
            baseColor.a = v.alpha;
            m.SetColor("_BaseColor", baseColor);
            var baseMap = TexOf(v, "taban");
            m.SetTexture("_BaseMap", baseMap);
            var tiling = v.tiling != null && v.tiling.Length == 2 ? new Vector2(v.tiling[0], v.tiling[1]) : Vector2.one;
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureOffset("_BaseMap", v.offset != null && v.offset.Length == 2 ? new Vector2(v.offset[0], v.offset[1]) : Vector2.zero);

            var msMap = TexOf(v, "ms");
            m.SetTexture("_MetallicGlossMap", msMap);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (msMap != null)
            {
                // URP haritanın A'sını _Smoothness ile çarpar (LitInput.hlsl); metal haritanın R'si, _Metallic yok sayılır. Tabloda değer varsa
                // (baskin_glb.py PALETTE_FIT, Ek5-I8) çarpan odur; kaynağın haritalı malzemelerinde boştur
                m.SetFloat("_Smoothness", v.smoothness ?? 1f);
                m.SetFloat("_Metallic", v.metallic ?? 1f);
            }
            else
            {
                m.SetFloat("_Metallic", v.metallic ?? 0f);
                m.SetFloat("_Smoothness", v.smoothness ?? 0.5f);
            }

            m.SetTexture("_BumpMap", TexOf(v, "normal"));
            m.SetFloat("_BumpScale", v.bumpScale ?? 1f);

            var emissionMap = TexOf(v, "isima");
            m.SetTexture("_EmissionMap", emissionMap);
            var e = v.emissionLinear;
            if (e != null && e.Length == 4 && e[3] > 0f && Mathf.Max(e[0], e[1], e[2]) > 0f)
            {
                // KHR_materials_emissive_strength glTFast'ta yok (K29): doğrusal × güç. E1'in varsayımı "SetColor gama bekler" idi; B3f'nin
                // denetimli deneyi gösterdi ki [HDR] _EmissionColor shader'a dönüşümsüz gider (Ek4-V220). Baskın seti doğrusal yazar; menü,
                // K9 ve şalter setleri ölçüldükleri hâlde (.gamma) kalır (Ek4-S167).
                var linear = new Color(e[0] * e[3], e[1] * e[3], e[2] * e[3], 1f);
                m.SetColor("_EmissionColor", linearEmission ? linear : linear.gamma);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // K30
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            bool transparent = v.surface == "Transparent";
            m.SetFloat("_Surface", transparent ? 1f : 0f);
            m.SetFloat("_Blend", 0f);
            // three NormalBlending'de yansıma da opaklıkla çarpılır; açık kalırsa cam yansıması 6–10 kat parlar (glb_malzeme §5.10)
            m.SetFloat("_BlendModePreserveSpecular", transparent ? 0f : 1f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_ZWriteControl", 0f);
            m.SetFloat("_Cull", (float)(v.cull == "Off" ? CullMode.Off : CullMode.Back));
            m.SetFloat("_ReceiveShadows", v.receiveShadows ? 1f : 0f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_QueueOffset", v.queueOffset ?? 0);
            m.renderQueue = -1;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            Rev6EnvK.Apply(m, v.envK, black);
            // İsteğe bağlı "ao": modelin örtmesi envK ile çarpılmış tek dokuda (belge çekmecesi); siyah dokunun yerine geçer
            if (TexOf(v, "ao") is Texture2D ao)
            {
                m.SetTexture("_OcclusionMap", ao);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // Adım 3: prefab varyantları
        // ---------------------------------------------------------------------------------------------------------------------

        static string BuildVariant(GlbSet set, Data data, string glb)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(set.ModelPath(glb));
            if (model == null) throw new InvalidOperationException("GLB yok: " + set.ModelPath(glb));
            if (!data.glbs.TryGetValue(glb, out var g)) throw new InvalidOperationException("JSON'da yok: " + glb);
            string path = set.VariantPath(glb);
            // Baskın kümesinin anahtarı "<grup>/<ad>": varyant grup klasörüne
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var preview = default(UnityEngine.SceneManagement.Scene);
            GameObject root;
            if (exists) root = PrefabUtility.LoadPrefabContents(path);
            else
            {
                preview = EditorSceneManager.NewPreviewScene();
                root = g.rootPose == null ? (GameObject)PrefabUtility.InstantiatePrefab(model, preview) : NewPosed(model, Path.GetFileName(glb), preview);
            }
            try
            {
                if (g.rootPose != null) Pose(root, g.rootPose);
                var summary = Dress(set, root, g);
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                if (!ok) throw new InvalidOperationException("kaydedilemedi: " + path);
                return (exists ? "güncellendi" : "yaratıldı") + " · " + summary;
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        /// <summary>Sarılı prefab'ın ağacı: kök (GLB'nin adı) → <see cref="PosedChild"/> → GLB örneği.</summary>
        static GameObject NewPosed(GameObject model, string name, UnityEngine.SceneManagement.Scene scene)
        {
            var root = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var child = new GameObject(PosedChild);
            child.transform.SetParent(root.transform, false);
            PrefabUtility.InstantiatePrefab(model, child.transform);
            return root;
        }

        static void Pose(GameObject root, RootPose pose)
        {
            var child = root.transform.Find(PosedChild);
            if (child == null) throw new InvalidOperationException("sarılı prefab'da " + PosedChild + " yok: " + root.name);
            root.transform.SetLocalPositionAndRotation(pose.Position, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            child.SetLocalPositionAndRotation(Vector3.zero, pose.Rotation);
            child.localScale = Vector3.one;
        }

        /// <summary>Sarılı prefab'ın kusuru (yoksa null): GLB'ye bağlı örnek, kökün yeri, <see cref="PosedChild"/>'ın dönüşü.</summary>
        static string PoseProblem(GlbSet set, string glb, GameObject prefab, RootPose pose)
        {
            var child = prefab.transform.Find(PosedChild);
            if (child == null || child.childCount != 1) return PosedChild + " yok ya da tek çocuklu değil";
            var source = PrefabUtility.GetCorrespondingObjectFromSource(child.GetChild(0).gameObject);
            if (AssetDatabase.GetAssetPath(source) != set.ModelPath(glb)) return "altındaki örnek GLB'den değil";
            if ((prefab.transform.localPosition - pose.Position).sqrMagnitude > 1e-10f) return "kökün yeri " + prefab.transform.localPosition;
            return Quaternion.Angle(child.localRotation, pose.Rotation) > 0.001f ? "dönüş " + child.localEulerAngles : null;
        }

        /// <summary>Örnek ağacında her <c>Node-i</c> renderer'ına JSON'un malzemesini, gölge ayarını ve gizliliği yazar.</summary>
        static string Dress(GlbSet set, GameObject root, Glb g)
        {
            var byNode = ByNode(g);
            var hidden = new HashSet<int>(g.hiddenNodes ?? new List<int>());
            var cache = new Dictionary<string, Material>();
            Material Load(string name)
            {
                if (name == null) return null;
                if (!cache.TryGetValue(name, out var m))
                {
                    m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(name));
                    if (m == null) throw new InvalidOperationException("malzeme yok: " + name);
                    cache[name] = m;
                }
                return m;
            }
            int n = 0, off = 0, noCast = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!TryNode(g, r.name, out int i)) throw new InvalidOperationException("düğüm adı çözülemedi: " + r.name);
                if (!byNode.TryGetValue(i, out var e)) throw new InvalidOperationException("JSON'da düğüm yok: " + r.name);
                var mat = Load(e.unity);
                var want = g.nodeMaterials != null && g.nodeMaterials.TryGetValue(i, out var list)
                    ? list.Select(Load).ToArray()
                    : mat != null ? new[] { mat } : new Material[0];
                if (!r.sharedMaterials.SequenceEqual(want)) r.sharedMaterials = want;
                var cast = e.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (r.shadowCastingMode != cast) r.shadowCastingMode = cast;
                if (r.receiveShadows != e.receiveShadows) r.receiveShadows = e.receiveShadows;
                bool enabled = mat != null && !hidden.Contains(i);
                if (r.enabled != enabled) r.enabled = enabled;
                n++;
                if (!enabled) off++;
                if (!e.castShadows) noCast++;
            }
            return n + " renderer, " + off + " gizli, " + noCast + " gölgesiz";
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // Rapor
        // ---------------------------------------------------------------------------------------------------------------------

        /// <summary>Kurulumun denetimi: varyantlarda glTF shader'ı, beklenmeyen malzeme, eksik malzeme/doku sayıları.</summary>
        public static string Report(Data data) => Report(MenuSet, data);

        public static string Report(GlbSet set, Data data)
        {
            var sb = new StringBuilder();
            int renderers = 0, gltf = 0, wrong = 0, hiddenCount = 0, noCast = 0, variants = 0;
            var problems = new List<string>();
            foreach (var glb in data.usedGlbs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(set.VariantPath(glb));
                if (prefab == null) { problems.Add("varyant yok: " + glb); continue; }
                variants++;
                var g = data.glbs[glb];
                if (g.rootPose != null) { if (PoseProblem(set, glb, prefab, g.rootPose) is string fault) problems.Add(glb + ": " + fault); }
                else if (!PrefabUtility.IsPartOfVariantPrefab(prefab)) problems.Add("varyant değil: " + glb);
                var byNode = ByNode(g);
                var hidden = new HashSet<int>(g.hiddenNodes ?? new List<int>());
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    if (r.sharedMaterials.Any(m => m != null && m.shader != null && m.shader.name == GltfShaderName)) gltf++;
                    if (!TryNode(g, r.name, out int i) || !byNode.TryGetValue(i, out var e)) { wrong++; continue; }
                    var want = Expected(g, i, e);
                    var got = r.sharedMaterials.Select(m => m != null ? m.name : null).ToArray();
                    bool same = want.Length == 0 ? got.Length == 0 || got.Length == 1 && got[0] == null : got.SequenceEqual(want);
                    if (!same) { wrong++; if (problems.Count < 20) problems.Add(glb + "/" + r.name + ": " + string.Join("+", got) + " ≠ " + string.Join("+", want)); }
                    if (!r.enabled) hiddenCount++;
                    if (r.enabled == (hidden.Contains(i) || e.unity == null)) { wrong++; problems.Add(glb + "/" + r.name + ": gizlilik yanlış"); }
                    if (r.shadowCastingMode == ShadowCastingMode.Off) noCast++;
                }
            }
            int mats = data.unityMaterials.Count(v => AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name)) != null);
            int texs = 0, uncompressed = 0;
            foreach (var t in data.textures)
            {
                if (!(AssetImporter.GetAtPath(t.file) is TextureImporter ti)) continue;
                if (Matches(ti, t)) texs++;
                else problems.Add("doku ayarı güncel değil: " + Path.GetFileName(t.file));
                if (ti.textureCompression == TextureImporterCompression.Uncompressed) uncompressed++;
            }
            sb.Append("varyant ").Append(variants).Append('/').Append(data.usedGlbs.Count)
              .Append(" · renderer ").Append(renderers).Append(" (gizli ").Append(hiddenCount).Append(", gölge atmayan ").Append(noCast).Append(')')
              .Append(" · glTF shader'lı renderer ").Append(gltf)
              .Append(" · yanlış malzeme/gizlilik ").Append(wrong)
              .Append(" · malzeme ").Append(mats).Append('/').Append(data.unityMaterials.Count)
              .Append(" · doku ayarı ").Append(texs).Append('/').Append(data.textures.Count).Append(" (sıkıştırmasız ").Append(uncompressed).Append(')');
            if (problems.Count > 0) sb.Append("\nSORUN: ").Append(string.Join("; ", problems));
            return sb.ToString();
        }
    }
}
