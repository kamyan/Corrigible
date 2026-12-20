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
    /// Ek 5 · Ek5-F1: K4 panosunun yeni kâğıt ve yazı malzemeleri, token <c>board.k4v8.paper.*</c> ve <c>board.k4v8.textMaterials.*</c> →
    /// <see cref="MaterialsDir"/>/<c>&lt;file&gt;.mat</c>. Paylaşılan <c>e3_k4_*</c> ve yazı malzemeleri değişmez; pano parçaları kendi F adımında bunlara bağlanır.
    /// <para>
    /// Kâğıt: parlamasız ve yansımasız Lit (token <c>grain.shader</c>); <c>_BaseMap</c> pano lambasını dengeleyen harita (koyu tonlarda
    /// <c>mapDark</c>), <c>_DetailAlbedoMap</c> üstten alta geçiş. Haritanın kâğıttaki yerini <see cref="BoardPaper"/> yazar; bileşensiz kâğıt bütün
    /// haritayı gösterir. Gren (Ek5-F12a): bütün kâğıtların ortak dokusu (<see cref="GrainTexture"/>), kâğıt başına yoğunluk <c>paper.*.grain</c>. Yazı: kaynağın kopyası, <see cref="TextShader"/>, pürüzsüzlük 0; <c>faceMul</c> yüz renginin çarpanı, <c>atlas</c> yazının fontu (kaynağınki değilse),
    /// <c>dilate</c> harf ağırlığı (mürekkep oranı hedefle ölçülür).
    /// </para>
    /// <para>
    /// Eğik kâğıtlar (token <c>edge.papers</c>, Ek5-F12b): ikinci malzeme <c>&lt;file&gt;_kenar</c>, kenarı sürekli yumuşatan saydam şerit
    /// (<see cref="Rev6Ek5BoardParts.EdgedPaperMesh"/>; neden: <c>BoardPaper.shader</c>).
    /// </para>
    /// İdempotent: malzeme yoksa yaratılır, her koşuda token değerleri yazılır. Yalnız kendi malzemelerini kaydeder; sahneye dokunmaz.
    /// </summary>
    public static class Rev6Ek5BoardPapers
    {
        public const string Node = "board.k4v8";
        public const string TextShader = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/TMP_SDF-URP Lit EnvK Emission.shadergraph";

        [MenuItem("Corrigible/Rev6/Ek 5/K4 kâğıt malzemeleri")]
        static void Menu() => Debug.Log("[Ek5] " + Build());

        internal static JObject Tokens() => (JObject)JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath)).SelectToken(Node);

        public static string Dir => (string)Tokens()["light"]["folder"];
        public static string MaterialsDir => Dir + "/Materials";
        public static string TexturesDir => Dir + "/Textures";

        static IEnumerable<JProperty> Specs(JToken node) => ((JObject)node).Properties().Where(p => !p.Name.StartsWith("_"));

        /// <summary>Token anahtarı → malzeme yolu (kâğıtlar).</summary>
        public static Dictionary<string, string> PaperPaths()
        {
            string dir = MaterialsDir;
            return Specs(Tokens()["paper"]).ToDictionary(p => p.Name, p => dir + "/" + (string)p.Value["file"] + ".mat");
        }

        public static string Build()
        {
            var t = Tokens();
            var light = t["light"];
            string dir = MaterialsDir;
            Directory.CreateDirectory(dir);
            Texture2D Tex(string key)
            {
                string path = TexturesDir + "/" + (string)light[key];
                var x = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                return x != null ? x : throw new InvalidOperationException("doku yok: " + path);
            }
            Texture2D map = Tex("map"), mapDark = Tex("mapDark"), shade = Tex("shade"), shadeDark = Tex("shadeDark"), grain = GrainTexture(t["grain"]);
            int n = 0;
            foreach (var p in Specs(t["paper"]))
            {
                bool dark = (bool)p.Value["dark"];
                // Kendi dokusu olan kâğıt (kişi fişi: pay, gölge ve çizgi): üstten alta geçiş de onun içinde
                var own = p.Value["texture"] == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/" + (string)p.Value["texture"]);
                if (p.Value["texture"] != null && own == null) throw new InvalidOperationException("önce Rev6Ek5PersonSlip.Build: " + (string)p.Value["texture"]);
                string path = dir + "/" + (string)p.Value["file"] + ".mat";
                var detail = own != null ? own : dark ? shadeDark : shade;
                Paper(t, p.Value, path, dark ? mapDark : map, detail, grain, false);
                n++;
                if (!t["edge"]["papers"].Select(x => (string)x).Contains(p.Name)) continue;
                Paper(t, p.Value, EdgePath(t, p.Name), dark ? mapDark : map, detail, grain, true);
                n++;
            }
            Texture2D Own(string file)
            {
                var x = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/" + file);
                return x != null ? x : throw new InvalidOperationException("önce Rev6Ek5BoardProps.Build: " + file);
            }
            foreach (var p in Specs(t["textMaterials"]))
            {
                var from = AssetDatabase.LoadAssetAtPath<Material>((string)p.Value["from"]);
                if (from == null) throw new InvalidOperationException("kaynak malzeme yok: " + (string)p.Value["from"]);
                var m = Open(dir + "/" + (string)p.Value["file"] + ".mat", AssetDatabase.LoadAssetAtPath<Shader>(TextShader), from);
                // Işıklı malzemesi olmayan ağırlık (Libre Franklin 400; Ek5-F7): aynı ailenin kopyası, kendi fontunun dokusuyla
                if (p.Value["atlas"] != null)
                {
                    var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>((string)p.Value["atlas"]);
                    if (font == null) throw new InvalidOperationException("font yok: " + (string)p.Value["atlas"]);
                    m.SetTexture("_MainTex", font.atlasTexture);
                }
                // Aşınmış şablon (HURDA; Ek5-F9b): yüz dokusu, alfası kalan boya (Rev6Ek5BoardProps yazar)
                if (p.Value["face"] != null) m.SetTexture("_FaceTex", Own((string)p.Value["face"]));
                m.SetFloat("_Smoothness", 0);
                m.SetFloat("_EnvK", 1);
                m.SetFloat("_Emission", 0);
                // Karanlık uçtaki açık yazı: yüz rengi çarpanı (Ek5-F2; BoardInk katsayıyı buradan okur)
                float mul = (float?)p.Value["faceMul"] ?? 1f;
                m.SetColor("_FaceColor", new Color(mul, mul, mul, 1));
                // Harf ağırlığı: doğrusal uzayda koyu yazı tuvaldekinden ince, açık yazı kalın çıkar
                // (grafikte harf eşiği _IsoPerimeter.x)
                m.SetVector("_IsoPerimeter", new Vector4((float?)p.Value["dilate"] ?? 0f, 0, 0, 0));
                Save(m);
                n++;
            }
            return n + " malzeme → " + dir;
        }

        // ---------------------------------------------------------------- gren

        /// <summary>
        /// Kâğıdın malzemesi: ışık haritası, geçiş ve gren. Grenin ölçeği: K4'te bir doku noktası bir piksel. Gücü: tasarım her piksele, üç kanala
        /// aynı ± <c>grain</c> / 2'yi (8 bit, sRGB) ekler; burada aynı ekleme albedonun çarpanıdır: T⁻¹'in göreli eğimi, kâğıdın K4'te göründüğü
        /// renkte (<c>shown</c> · tasarım rengi; karede ölçülür). Eğik çizilen kâğıtta süzgeç greni yumuşatır, payı <c>resample</c>.
        /// </summary>
        static void Paper(JObject t, JToken spec, string path, Texture2D map, Texture2D detail, Texture2D grain, bool edge)
        {
            var g = t["grain"];
            var shader = AssetDatabase.LoadAssetAtPath<Shader>((string)g["shader"]);
            var m = Open(path, shader, null);
            var fresh = new Material(shader) { name = m.name };   // URP/Lit'ten kalan özellikler kayıtta kalmasın
            var color = Hex((string)spec["base"]);
            fresh.SetColor("_BaseColor", color);
            fresh.SetTexture("_BaseMap", map);
            fresh.SetTexture("_DetailAlbedoMap", detail);
            Rev6Ek5BoardSurface.Matte(fresh);
            float perPx = (float)t["pxPerMm"] / grain.width, amount = (float)spec["grain"] * ((float?)spec["resample"] ?? 1), shown = (float?)spec["shown"] ?? 1;
            fresh.SetTexture("_GrainMap", grain);
            fresh.SetVector("_GrainTiling", new Vector4(BoardLayout.InnerWidthMm * perPx, BoardLayout.InnerHeightMm * perPx, 0, 0));
            var design = Hex((string)spec["design"]);
            fresh.SetVector("_GrainGain", new Vector4(GrainGain(design.r * shown, amount), GrainGain(design.g * shown, amount), GrainGain(design.b * shown, amount), 0));
            if (edge)
            {
                var power = t["edge"]["power"];
                fresh.SetFloat("_Surface", 1);
                fresh.SetVector("_EdgePower", new Vector4((float)power[0], (float)power[1], 0, 0));
                fresh.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                fresh.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                fresh.SetFloat("_SrcBlendA", (float)UnityEngine.Rendering.BlendMode.Zero);
                fresh.SetFloat("_DstBlendA", (float)UnityEngine.Rendering.BlendMode.One);
                fresh.SetFloat("_ZWrite", 0);
                fresh.SetOverrideTag("RenderType", "Transparent");
                fresh.renderQueue = (int)t["edge"]["queue"];
            }
            EditorUtility.CopySerialized(fresh, m);
            UnityEngine.Object.DestroyImmediate(fresh);
            Save(m);
        }

        /// <summary>Eğik kâğıdın (token <c>paper</c> anahtarı) kenar şeridinin malzemesi.</summary>
        public static string EdgePath(JObject t, string paper) => MaterialsDir + "/" + (string)t["paper"][paper]["file"] + (string)t["edge"]["suffix"] + ".mat";

        /// <summary>sRGB'de ± <paramref name="amount"/> / 2 (8 bit) eklemenin ışımadaki göreli karşılığı, ekran değeri <paramref name="shown"/> iken.</summary>
        public static float GrainGain(float shown, float amount)
        {
            float Log(float v) => Mathf.Log(BoardPaperLight.InverseTonemap(Mathf.GammaToLinearSpace(v)));
            const float step = 1f / 255f;
            return amount * 0.5f * (Log(shown + step) - Log(shown - step)) * 0.5f;
        }

        /// <summary>Bütün kâğıtların ortak greni: düzgün dağılımlı beyaz gürültü (tasarımın <c>rnd() − 0,5</c>'i), döşenir; uzak mip'leri ortaya iner.</summary>
        static Texture2D GrainTexture(JToken g)
        {
            int size = (int)g["size"];
            var rnd = new System.Random((int)g["seed"]);
            var bytes = new byte[size * size];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)rnd.Next(256);
            var tex = new Texture2D(size, size, TextureFormat.R8, false, true);
            tex.LoadRawTextureData(bytes);
            string path = TexturesDir + "/" + (string)g["file"];
            Rev6Ek5BoardProps.Write(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return ImportR8(path, TextureWrapMode.Repeat, FilterMode.Trilinear);
        }

        /// <summary>Tek kanallı, doğrusal, sıkıştırılmamış doku; mip'li, okunabilir (testler bakar).</summary>
        internal static Texture2D ImportR8(string path, TextureWrapMode wrap, FilterMode filter)
        {
            AssetDatabase.ImportAsset(path);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            var format = im.GetDefaultPlatformTextureSettings();
            if (im.sRGBTexture || im.wrapMode != wrap || im.filterMode != filter || im.npotScale != TextureImporterNPOTScale.None || !im.isReadable || format.format != TextureImporterFormat.R8)
            {
                im.textureType = TextureImporterType.Default;
                im.sRGBTexture = false;
                im.mipmapEnabled = true;
                im.isReadable = true;
                im.wrapMode = wrap;
                im.filterMode = filter;
                im.npotScale = TextureImporterNPOTScale.None;
                im.textureCompression = TextureImporterCompression.Uncompressed;
                format.format = TextureImporterFormat.R8;
                im.SetPlatformTextureSettings(format);
                im.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- ortak malzeme işleri

        /// <summary>Panonun grensiz parçaları (raf, kutular, portre, damga): parlamasız URP/Lit, ışık haritası ve ayrıntı dokusu (×2 okunur; null = düz renk).</summary>
        internal static Material Lit(string path, Color baseColor, Texture2D map, Texture2D detail)
        {
            var m = Open(path, Shader.Find("Universal Render Pipeline/Lit"), null);
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_Color", baseColor);
            m.SetFloat("_Metallic", 0);
            m.SetFloat("_Smoothness", 0);
            m.SetFloat("_SpecularHighlights", 0);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTexture("_BaseMap", map);
            m.SetTexture("_MainTex", map);
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetFloat("_DetailAlbedoMapScale", 1);
            if (detail != null) m.EnableKeyword("_DETAIL_MULX2");
            else m.DisableKeyword("_DETAIL_MULX2");
            Save(m);
            return m;
        }

        internal static Material Open(string path, Shader shader, Material from)
        {
            if (shader == null) throw new InvalidOperationException("shader yok: " + path);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            if (from != null)
            {
                m.CopyPropertiesFromMaterial(from);
                m.shader = shader;
            }
            return m;
        }

        internal static void Save(Material m)
        {
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : throw new InvalidOperationException("renk okunamadı: " + hex);
    }
}
