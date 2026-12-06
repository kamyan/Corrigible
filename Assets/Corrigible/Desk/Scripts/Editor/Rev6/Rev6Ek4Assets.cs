using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E0 temel varlıkları (PROMPT_rev6_ek4 §2.4–§2.6, §7.2): paketin çerezlerini, ortam haritasını (roomenv HDR) ve
    /// envK için siyah Occlusion dokusunu <see cref="Rev6Paths.Ek4AssetsDir"/>'e alır ve içe aktarma ayarlarını kurar; Rev6Son
    /// malzemesini, dönüş başına bir gökyüzü malzemesini (Skybox/Panoramic, <c>Rev6Env_R{dönüş}</c>; <see cref="SkyboxRotations"/>) üretir;
    /// PC_RPAsset'in bütün renderer'larına Rev6Son geçişini (<see cref="Rev6SonFeature"/>: Full Screen Pass, yalnız
    /// <see cref="Rev6SonDriver"/>'ın kamerasında) ekler. Tekrar koşmak güvenlidir: değişmeyen dosyaya dokunmaz, var olan geçişi yeniden eklemez;
    /// yalnız kendi kirlettiği varlıkları kaydeder (<c>SaveAssetIfDirty</c>; Play'de kirlenen TMP font varlıkları yazılmaz).
    /// Sahnelere dokunmaz (ortam ışığı ve poz değerleri sahnesinin aşamasında açılır: menü E1, K9 E4, baskın E5).
    /// </summary>
    public static class Rev6Ek4Assets
    {
        public const string CookieDir = Rev6Paths.Ek4AssetsDir + "/Cookies";
        public const string EnvDir = Rev6Paths.Ek4AssetsDir + "/Env";
        public const string EnvHdrPath = EnvDir + "/roomenv_unity.hdr";
        public const string BlackOcclusionPath = EnvDir + "/ek4_siyah_4x4.png";
        public const string ShaderPath = Rev6Paths.Ek4AssetsDir + "/Rev6Son.shader";
        public const string SonMaterialPath = Rev6Paths.Ek4AssetsDir + "/Rev6Son.mat";
        public const string Skybox270Path = EnvDir + "/Rev6Env_R270.mat";
        public const string Skybox0Path = EnvDir + "/Rev6Env_R0.mat";
        public const string Skybox90Path = EnvDir + "/Rev6Env_R90.mat";
        /// <summary>
        /// Üretilen gökyüzü dönüşleri: 0 (DeskGame, Baskin), 90 (Giris; E1 5a ölçümü, K21: duvar normali Unity +x tasarımın three +z'sini
        /// görür) ve 270 (PROMPT §2.5'in Giris değeri; ölçümde duvarın arka yarıküresini verdi, karşılaştırma için kalır).
        /// </summary>
        public static readonly float[] SkyboxRotations = { 0f, 90f, 270f };
        /// <summary>PC kalitesinin URP varlığı; renderer listesinin her elemanı Rev6Son geçişini taşır.</summary>
        public const string PipelineAssetPath = "Assets/Settings/PC_RPAsset.asset";
        /// <summary>Varsayılan renderer (listede indeks 0).</summary>
        public const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        public const string FeatureName = "Rev6Son";

        /// <summary>Skybox/Panoramic renk tonu #808080: doğrusal uzayda unity_ColorSpaceDouble (4,595) ile ≈ 1 çarpan.</summary>
        static readonly Color SkyTint = new Color(128f / 255f, 128f / 255f, 128f / 255f, 128f / 255f);

        [MenuItem("Corrigible/Rev6/Ek 4/Temel varlıkları içe aktar")]
        static void Menu() => Debug.Log("[Ek4] " + Import());

        /// <summary>Hepsini kurar; ne yapıldığını satır satır döner.</summary>
        public static string Import()
        {
            var log = new List<string>();
            Directory.CreateDirectory(CookieDir);
            Directory.CreateDirectory(EnvDir);

            string pkg = Rev6Paths.Ek4Package;
            var copied = new List<string>();
            foreach (var src in Directory.GetFiles(Path.Combine(pkg, "unity/cerez"), "cerez_*.png").OrderBy(p => p))
                if (CopyIfChanged(src, Path.Combine(CookieDir, Path.GetFileName(src)))) copied.Add(Path.GetFileName(src));
            if (CopyIfChanged(Path.Combine(pkg, "ortam/roomenv_unity.hdr"), EnvHdrPath)) copied.Add("roomenv_unity.hdr");
            if (CopyIfChanged(Path.Combine(pkg, "unity/ek4_siyah_4x4.png"), BlackOcclusionPath)) copied.Add("ek4_siyah_4x4.png");
            log.Add(copied.Count > 0 ? "kopyalandı: " + string.Join(", ", copied) : "dosyalar güncel");
            AssetDatabase.Refresh();

            foreach (var path in Directory.GetFiles(CookieDir, "cerez_*.png").Select(Norm)) ConfigureCookie(path);
            ConfigureEnvHdr(EnvHdrPath);
            ConfigureBlack(BlackOcclusionPath);
            log.Add("içe aktarma ayarları: " + Directory.GetFiles(CookieDir, "cerez_*.png").Length + " çerez, ortam HDR, siyah doku");

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) return string.Join("\n", log) + "\nHATA: shader yok: " + ShaderPath;
            var son = EnsureMaterial(SonMaterialPath, shader, out bool sonNew);
            log.Add("Rev6Son malzemesi " + (sonNew ? "üretildi" : "var"));

            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(EnvHdrPath);
            var pano = Shader.Find("Skybox/Panoramic");
            if (pano == null || hdr == null) return string.Join("\n", log) + "\nHATA: Skybox/Panoramic ya da HDR yok";
            var skies = new List<string>();
            foreach (float rot in SkyboxRotations)
            {
                var sky = EnsureMaterial(SkyboxPath(rot), pano, out bool skyNew);
                bool skyChanged = ConfigureSkybox(sky, hdr, rot);
                skies.Add(sky.name + (skyNew ? " (üretildi)" : skyChanged ? " (güncellendi)" : ""));
                AssetDatabase.SaveAssetIfDirty(sky);
            }
            log.Add("gökyüzü malzemeleri: " + string.Join(", ", skies) + " · Giris R90 (K21), DeskGame ve Baskin R0");

            log.AddRange(EnsureRendererFeatures(son));
            AssetDatabase.SaveAssetIfDirty(son);
            return string.Join("\n", log);
        }

        /// <summary>Dönüşün gökyüzü malzemesinin yolu: <c>Env/Rev6Env_R{dönüş}.mat</c> (dönüş 0–359, tam sayı).</summary>
        public static string SkyboxPath(float rotation) =>
            EnvDir + "/Rev6Env_R" + Mathf.RoundToInt(Mathf.Repeat(rotation, 360f)).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".mat";

        /// <summary>PC_RPAsset'in renderer listesi (boş elemanlar atlanır; sıra listedeki sıra).</summary>
        public static List<ScriptableRendererData> PipelineRenderers()
        {
            var list = new List<ScriptableRendererData>();
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (asset == null) return list;
            var prop = new SerializedObject(asset).FindProperty("m_RendererDataList");
            for (int i = 0; i < prop.arraySize; i++)
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererData data && !list.Contains(data)) list.Add(data);
            return list;
        }

        static string Norm(string p) => p.Replace('\\', '/');

        static bool CopyIfChanged(string from, string to)
        {
            if (!File.Exists(from)) throw new FileNotFoundException("Ek 4 paketinde yok", from);
            if (File.Exists(to) && File.ReadAllBytes(from).SequenceEqual(File.ReadAllBytes(to))) return false;
            File.Copy(from, to, true);
            return true;
        }

        /// <summary>
        /// Spot çerezi: gri tonlu PNG, RGB olarak (renkli çerez atlasında üç kanal da aynı; tek kanal R8 atlasa kırmızı geçerdi),
        /// doğrusal (sRGB kapalı), Clamp, mip yok, sıkıştırmasız (düşüş eğrisi bloklanmasın).
        /// </summary>
        static void ConfigureCookie(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            bool dirty = ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.mipmapEnabled ||
                         ti.wrapMode != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed ||
                         ti.alphaSource != TextureImporterAlphaSource.None || ti.npotScale != TextureImporterNPOTScale.None;
            if (!dirty) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        /// <summary>Ortam haritası: 2B enlem-boylam, HDR (doğrusal), yatayda sarmalı, dikeyde Clamp, mip yok, sıkıştırmasız.</summary>
        static void ConfigureEnvHdr(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            bool dirty = ti.textureShape != TextureImporterShape.Texture2D || ti.mipmapEnabled || ti.wrapModeU != TextureWrapMode.Repeat ||
                         ti.wrapModeV != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed ||
                         ti.maxTextureSize != 1024 || ti.npotScale != TextureImporterNPOTScale.None;
            if (!dirty) return;
            ti.textureType = TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        /// <summary>envK Occlusion haritası (§2.5): 4×4 siyah, doğrusal, mip yok, Point.</summary>
        static void ConfigureBlack(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            if (!ti.sRGBTexture && !ti.mipmapEnabled && ti.filterMode == FilterMode.Point && ti.textureCompression == TextureImporterCompression.Uncompressed) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        static Material EnsureMaterial(string path, Shader shader, out bool created)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            created = m == null;
            if (created)
            {
                m = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        /// <summary>§2.5: Mapping Latitude Longitude, Image Type 360°, Exposure 1, Tint #808080, dönüş sahneye göre. Değer değiştiyse true.</summary>
        static bool ConfigureSkybox(Material m, Texture2D hdr, float rotation)
        {
            bool same = m.GetTexture("_MainTex") == hdr && m.GetFloat("_Mapping") == 1f && m.GetFloat("_ImageType") == 0f &&
                        m.GetFloat("_MirrorOnBack") == 0f && m.GetFloat("_Layout") == 0f && m.GetFloat("_Exposure") == 1f &&
                        Mathf.Approximately(m.GetFloat("_Rotation"), rotation) && m.GetColor("_Tint") == SkyTint &&
                        // Anahtar sözcükler shader'da bildirili değil (malzemede m_InvalidKeywords): IsKeywordEnabled false döner, dizi okunur
                        m.shaderKeywords.Contains("_MAPPING_LATITUDE_LONGITUDE_LAYOUT") && !m.shaderKeywords.Contains("_MAPPING_6_FRAMES_LAYOUT");
            if (same) return false;
            m.SetTexture("_MainTex", hdr);
            m.SetFloat("_Mapping", 1f);
            m.SetFloat("_ImageType", 0f);
            m.SetFloat("_MirrorOnBack", 0f);
            m.SetFloat("_Layout", 0f);
            m.SetFloat("_Exposure", 1f);
            m.SetFloat("_Rotation", rotation);
            m.SetColor("_Tint", SkyTint);
            m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            m.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>Renderer'daki Rev6Son geçişi (yoksa null).</summary>
        public static Rev6SonFeature FindFeature(ScriptableRendererData data) =>
            data == null ? null : data.rendererFeatures.OfType<Rev6SonFeature>().FirstOrDefault(f => f != null && f.name == FeatureName);

        /// <summary>Aynı adlı ama türü <see cref="Rev6SonFeature"/> olmayan eski geçişi (ilk E0 denemesindeki düz Full Screen Pass) kaldırır.</summary>
        static bool RemoveStale(ScriptableRendererData data)
        {
            var stale = data.rendererFeatures.Where(f => f != null && f.name == FeatureName && !(f is Rev6SonFeature)).ToList();
            if (stale.Count == 0) return false;
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (!stale.Contains(list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererFeature)) continue;
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
                if (i < map.arraySize) map.DeleteArrayElementAtIndex(i);
            }
            so.ApplyModifiedProperties();
            foreach (var f in stale)
            {
                AssetDatabase.RemoveObjectFromAsset(f);
                Object.DestroyImmediate(f, true);
            }
            EditorUtility.SetDirty(data);
            return true;
        }

        /// <summary>PC_RPAsset'in her renderer'ında Rev6Son geçişini kurar (E1 5a: menü renderer'ı da kapsansın; renderer başına bir satır).</summary>
        static List<string> EnsureRendererFeatures(Material mat)
        {
            var renderers = PipelineRenderers();
            if (renderers.Count == 0) return new List<string> { "HATA: renderer listesi boş ya da URP varlığı yok: " + PipelineAssetPath };
            var lines = new List<string>();
            foreach (var data in renderers)
            {
                lines.Add(EnsureRendererFeature(data, mat));
                AssetDatabase.SaveAssetIfDirty(data);
            }
            return lines;
        }

        /// <summary>
        /// URP renderer'ına Full Screen Pass ekler (After Rendering Post Processing, Requirements: Color, renk tamponunu alır).
        /// URP'nin kendi “Add Renderer Feature” yolunun aynısı: alt varlık, özellik listesi ve yerel kimlik haritası birlikte.
        /// </summary>
        static string EnsureRendererFeature(ScriptableRendererData data, Material mat)
        {
            string path = AssetDatabase.GetAssetPath(data);
            bool replaced = RemoveStale(data);
            var feature = FindFeature(data);
            bool created = feature == null;
            if (created)
            {
                feature = ScriptableObject.CreateInstance<Rev6SonFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedProperties();
            }
            bool changed = created || feature.passMaterial != mat || feature.injectionPoint != FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing ||
                           !feature.fetchColorBuffer || feature.requirements != ScriptableRenderPassInput.Color || feature.passIndex != 0 || !feature.isActive;
            feature.passMaterial = mat;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Color;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            feature.SetActive(true);
            if (changed)
            {
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(data);
            }
            return "renderer geçişi " + (created ? (replaced ? "yenilendi (düz Full Screen Pass → Rev6SonFeature)" : "eklendi") : changed ? "güncellendi" : "var") +
                   ": " + path + " › " + FeatureName + " (yalnız Rev6SonDriver'ın kamerasında koşar)";
        }
    }
}
