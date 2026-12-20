using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E2 2.0 (K36): odanın kendi malzeme kopyaları, token <c>materials.room.e2.*</c> → <see cref="Dir"/>/<c>&lt;file&gt;.mat</c>.
    /// Paylaşımlı Rev3 malzemeleri (paintOlive, plate, bakelite, wood, cork, bakeliteBlack, paintOliveDark …), M_Office ve menünün
    /// <c>e4m_*</c> malzemeleri değişmez: yalnız DeskGame'in K1 nesneleri bu kopyalara bağlanır (2c bu adımda, öbürleri kendi adımlarında).
    /// <para>
    /// İdempotent: malzeme yoksa <c>from</c> kaynağından kopyalanır (yoksa URP/Lit), her koşuda token değerleri yazılır (renk, pürüzsüzlük,
    /// metal; varsa <c>alpha</c> ve <c>texture</c> (_BaseMap), doku Rev6Ek4RoomMeshes'in üretimi olduğundan önce o koşar). <c>e4m_*</c> kopyalarında envK için taşınan Occlusion haritası kaldırılır (<c>occlusion: false</c>; odanın ortamı roomenv
    /// değil, harita ortamı fazladan kısardı). Leartes'in S_SimpleAsset kopyasında (<c>tint</c>) renk çarpanı <c>_BaseColor_Value</c>,
    /// pürüzsüzlük = 1 − ORM.g × <c>_Roughness</c>: ölçek SM_Lamp LOD0'ın UV'lerindeki ortalama ORM.g'den çözülür; varsa <c>emissivePower</c>
    /// ampulün ışıma çarpanıdır (<c>_Emissive_Power</c>; Ek 4 · E2 3f). 7. adımdan beri kaynaksız malzeme <c>shader</c> anahtarıyla başka
    /// shader'la yaratılabilir (PostWorld levhası URP/Unlit); <c>surface: transparent</c> saydam yüzeyi, <c>queue</c> kuyruğu yazar. Yalnız kendi
    /// malzemelerini kaydeder (<c>SaveAssetIfDirty</c>); sahneye dokunmaz.
    /// </para>
    /// <para>
    /// Ek 4 · E3: aynı kurallarla <c>materials.room.e3.*</c> (<c>e3_*.mat</c>, aynı klasör; anahtarlar e2'ninkilerle çakışmaz).
    /// <c>emission</c> [r, g, b] verilirse ışıma HDR doğrusal olarak <c>_EmissionColor</c>'a yazılır (URP/Lit onu malzemede doğrusal okur;
    /// E3 2 bulgusu), <c>_EMISSION</c> açılır; yoksa ışımaya dokunulmaz.
    /// </para>
    /// <para>Ek 4 · E4: <c>materials.room.e4.*</c> (<c>e4_*.mat</c>; ör. BELGE levhasının emayesi). Yalnız E4'ünkini kurmak için
    /// <c>Build(TokenRootE4)</c> (bütün kökleri kurmak e2/e3 malzemelerini de yeniden yazar).</para>
    /// </summary>
    public static class Rev6Ek4RoomMaterials
    {
        public const string Dir = Rev6Paths.Ek4AssetsDir + "/Oda/Materials";
        public const string TokenRoot = "materials.room.e2";
        /// <summary>Ek 4 · E3'ün oda kopyaları (<c>e3_*</c>).</summary>
        public const string TokenRootE3 = "materials.room.e3";
        /// <summary>Ek 4 · E4'ün oda kopyaları (<c>e4_*</c>; aynı kurallar, aynı klasör).</summary>
        public const string TokenRootE4 = "materials.room.e4";
        static readonly string[] Roots = { TokenRoot, TokenRootE3, TokenRootE4 };
        const string LampPrefab = "Assets/3rdParty/LeartesStudios/ColdWarUndergroundBunker/Art/Prefabs/SM_Lamp.prefab";

        [MenuItem("Corrigible/Rev6/Ek 4/Oda malzemeleri")]
        static void Menu() => Debug.Log("[Ek4] " + Build());

        static JObject Tokens() => JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));

        /// <summary>Kökün malzeme düğümleri (e2 zorunlu; e3 yoksa boş). Kaldırıldı işaretli düğümün malzemesi yoktur, yeniden üretilmez (Ek5-F10).</summary>
        static IEnumerable<JProperty> Specs(JObject t, string root)
        {
            var node = t.SelectToken(root) as JObject;
            if (node == null)
            {
                if (root == TokenRoot) throw new InvalidOperationException("token yok: " + root);
                return Enumerable.Empty<JProperty>();
            }
            return node.Properties().Where(p => !p.Name.StartsWith("_") && p.Value is JObject && !SiginakThemeSetup.IsRemoved(p.Value));
        }

        /// <summary>Tokendaki her malzemenin yolu (anahtar → asset yolu; e2 ve e3).</summary>
        public static Dictionary<string, string> Paths()
        {
            var t = Tokens();
            return Roots.SelectMany(r => Specs(t, r)).ToDictionary(p => p.Name, p => Dir + "/" + (string)p.Value["file"] + ".mat");
        }

        /// <summary>Token anahtarının malzemesi (ör. <c>ceviz</c>); yoksa null.</summary>
        public static Material Load(string key) => Paths().TryGetValue(key, out var p) ? AssetDatabase.LoadAssetAtPath<Material>(p) : null;

        /// <summary>Bütün malzemeleri kurar; satır satır ne yapıldığını döner.</summary>
        public static string Build() => Build(null);

        /// <summary>Malzemeleri kurar; <paramref name="only"/> verilirse yalnız o köklerinkini (ör. <see cref="TokenRootE3"/>).</summary>
        public static string Build(string only)
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            var t = Tokens();
            var log = new List<string>();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var p in Roots.Where(r => only == null || r == only).SelectMany(r => Specs(t, r)))
            {
                if (p.Name.StartsWith("_") || !(p.Value is JObject spec)) continue;
                string file = (string)spec["file"];
                if (string.IsNullOrEmpty(file)) throw new InvalidOperationException(p.Name + ": file yok");
                string path = Dir + "/" + file + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                string made = "var";
                if (m == null)
                {
                    string from = (string)spec["from"];
                    var source = string.IsNullOrEmpty(from) ? null : AssetDatabase.LoadAssetAtPath<Material>(from);
                    if (!string.IsNullOrEmpty(from) && source == null) throw new InvalidOperationException(p.Name + ": kaynak yok " + from);
                    // Ek 4 · E2 7. adım: "shader" verilirse (ör. PostWorld levhası URP/Unlit) kaynaksız yeni malzeme o shader'la
                    string shaderName = (string)spec["shader"];
                    var shader = string.IsNullOrEmpty(shaderName) ? lit : Shader.Find(shaderName) ?? throw new InvalidOperationException(p.Name + ": shader yok " + shaderName);
                    m = source != null ? new Material(source) : new Material(shader);
                    m.name = file;
                    AssetDatabase.CreateAsset(m, path);
                    made = source != null ? "kopyalandı (" + source.name + ")" : "yeni (URP/Lit)";
                }
                log.Add(file + ": " + made + " · " + Apply(m, spec));
                AssetDatabase.SaveAssetIfDirty(m);
            }
            return string.Join("\n", log);
        }

        static string Apply(Material m, JObject spec)
        {
            var notes = new List<string>();
            if (m.HasProperty("_BaseColor_Value"))
            {
                // Leartes S_SimpleAsset (M_Office kopyası): atlas dokusu kalır, renk çarpanı ve pürüzlülük ölçeği
                var tint = Hex((string)spec["tint"] ?? (string)spec["hex"]);
                m.SetColor("_BaseColor_Value", tint);
                notes.Add("çarpan #" + ColorUtility.ToHtmlStringRGB(tint));
                // Ek 4 · E4 8a: atlasın oda kopyası (ör. K4 panosunun e4_k4_pano_bc'si); yalnız token verirse, yoksa kaynağın atlası kalır
                if (spec["texture"] != null && m.HasProperty("_BaseMap"))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>((string)spec["texture"]) ?? throw new InvalidOperationException("doku yok: " + spec["texture"]);
                    m.SetTexture("_BaseMap", tex);
                    notes.Add("doku " + tex.name);
                }
                if (spec["smoothness"] != null && m.HasProperty("_Roughness"))
                {
                    float g = MeanOrmGreen(m);
                    float want = (float)spec["smoothness"];
                    float scale = g > 1e-3f ? Mathf.Clamp((1f - want) / g, 0f, 10f) : 1f;
                    m.SetFloat("_Roughness", scale);
                    notes.Add("ORM.g ort. " + g.ToString("0.000") + " → _Roughness " + scale.ToString("0.000") + " (pürüzsüzlük ≈ " + want.ToString("0.00") + ")");
                }
                // Ek 4 · E2 3f (K22): ampulün ışıması (Leartes _Emissive dokusu × _Emissive_Power); kaynağın 40'ı bloom hâlesi çiziyordu
                if (spec["emissivePower"] != null && m.HasProperty("_Emissive_Power"))
                {
                    m.SetFloat("_Emissive_Power", (float)spec["emissivePower"]);
                    notes.Add("ışıma × " + m.GetFloat("_Emissive_Power").ToString("0.##"));
                }
            }
            else
            {
                var c = Hex((string)spec["hex"]);
                if (spec["alpha"] != null) c.a = (float)spec["alpha"];
                m.SetColor("_BaseColor", c);
                if (spec["texture"] != null)
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>((string)spec["texture"]) ?? throw new InvalidOperationException("doku yok: " + spec["texture"]);
                    m.SetTexture("_BaseMap", tex);
                    if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                    notes.Add("doku " + tex.name);
                }
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (spec["smoothness"] != null && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", (float)spec["smoothness"]);
                if (spec["metal"] != null && m.HasProperty("_Metallic")) m.SetFloat("_Metallic", (float)spec["metal"]);
                notes.Add("#" + ColorUtility.ToHtmlStringRGB(c) + (m.HasProperty("_Smoothness") ? " · pürüzsüzlük " + m.GetFloat("_Smoothness").ToString("0.00") +
                          " · metal " + m.GetFloat("_Metallic").ToString("0.00") : " · " + m.shader.name));
                // Ek 4 · E2 7. adım: saydam yüzey (PostWorld levhası; RenderObjects geçişi saydam kuyruğu çizer) ve kuyruk
                if ((string)spec["surface"] == "transparent")
                {
                    m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_AlphaClip", 0);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent");
                    notes.Add("saydam");
                }
                if (spec["queue"] != null)
                {
                    // URP malzeme doğrulaması kuyruğu yüklemede yüzeyden yeniden kurar (saydam 3000 + _QueueOffset): ofset de yazılır
                    int q = (int)spec["queue"];
                    if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", q - (int)UnityEngine.Rendering.RenderQueue.Transparent);
                    m.renderQueue = q;
                    notes.Add("kuyruk " + m.renderQueue);
                }
                // Ek 4 · E3 3b: HDR ışıma (doğrusal; İFŞA'nın yanık merceği)
                if (spec["emission"] is JArray em && m.HasProperty("_EmissionColor"))
                {
                    var e = new Color((float)em[0], (float)em[1], (float)em[2], 1);
                    m.SetColor("_EmissionColor", e);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    notes.Add("ışıma (doğrusal) " + e.r.ToString("0.###") + "; " + e.g.ToString("0.###") + "; " + e.b.ToString("0.###"));
                }
                if (spec["occlusion"] != null && !(bool)spec["occlusion"] && m.HasProperty("_OcclusionMap"))
                {
                    if (m.GetTexture("_OcclusionMap") != null) notes.Add("Occlusion kaldırıldı");
                    m.SetTexture("_OcclusionMap", null);
                    m.DisableKeyword("_OCCLUSIONMAP");
                    if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 1f);
                }
            }
            EditorUtility.SetDirty(m);
            return string.Join(" · ", notes);
        }

        /// <summary>SM_Lamp LOD0'ın köşe UV'lerinde ORM dokusunun ortalama yeşil kanalı (pürüzlülük; doğrusal 0–1).</summary>
        static float MeanOrmGreen(Material m)
        {
            var orm = m.HasProperty("_ORM") ? m.GetTexture("_ORM") as Texture2D : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefab);
            var mesh = prefab != null ? prefab.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).FirstOrDefault(x => x != null) : null;
            if (orm == null || mesh == null) return 0;
            string path = AssetDatabase.GetAssetPath(orm);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return 0;
                var uv = mesh.uv;
                if (uv.Length == 0) return 0;
                double sum = 0;
                foreach (var t in uv) sum += tex.GetPixelBilinear(Mathf.Repeat(t.x, 1f), Mathf.Repeat(t.y, 1f)).g;
                return (float)(sum / uv.Length);
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex, out var c)) throw new InvalidOperationException("renk okunamadı: " + hex);
            return c;
        }
    }
}
