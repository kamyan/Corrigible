using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Kişi portreleri: NPC296Portraits'in saydam men / women sprite'larını kimlik fotoğrafına çevirir (krem stüdyo zemini, ince koyu çerçeve),
    /// portre kitaplığına ad ad bağlar ve pano fişlerinin baskılarını yeniler. Kimin hangi yüz olduğu <c>Desk/Data/Rev3/portreler.json</c>'da.
    /// Kaynak paket değişmez.
    /// </summary>
    public static class PortraitPhotoBaker
    {
        const string DataPath = "Assets/Corrigible/Desk/Data/Rev3/portreler.json";
        public const string OutputDir = "Assets/Corrigible/Desk/Art/Rev6/Portreler";

        [MenuItem("Corrigible/Portreler/Yeniden bas")]
        static void Menu() => Debug.Log("[Portre] " + Build());

        public static string Build()
        {
            var data = JObject.Parse(File.ReadAllText(DataPath));
            string sprites = (string)data["sprites"];
            int w = (int)data["sizePx"][0], h = (int)data["sizePx"][1];
            Directory.CreateDirectory(OutputDir);
            var people = ((JObject)data["people"]).Properties().ToList();
            var missing = people.Where(p => !File.Exists(Source(sprites, p))).Select(p => p.Name).ToList();
            if (missing.Count > 0) throw new InvalidOperationException("sprite yok: " + string.Join(", ", missing));

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var p in people) File.WriteAllBytes(Output(p.Name), Photo(File.ReadAllBytes(Source(sprites, p)), w, h, data));
            }
            finally { AssetDatabase.StopAssetEditing(); }

            var library = AssetDatabase.LoadAssetAtPath<PortraitLibrary>(Rev6Ek5PersonSlip.LibraryPath);
            if (library == null) throw new InvalidOperationException("portre kitaplığı yok: " + Rev6Ek5PersonSlip.LibraryPath);
            library.Configure(people.Select(p => new PortraitLibrary.Entry { key = p.Name, tex = Import(Output(p.Name)) }).ToArray(),
                library.Template, library.Placeholder);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            return people.Count + " portre; " + Rev6Ek5PersonSlip.BakePortraits() + " fiş baskısı";
        }

        static string Source(string dir, JProperty p) => dir + "/" + (string)p.Value + ".png";
        static string Output(string key) => OutputDir + "/portre_" + key + ".png";

        /// <summary>Zemin (ortası aydınlık), üstüne tabana oturan ve eni dolduran büst, en üstte çerçeve. sRGB'de karışır.</summary>
        static byte[] Photo(byte[] png, int w, int h, JObject data)
        {
            Color light = Hex(data["ground"]), edge = Hex(data["groundEdge"]), frame = Hex(data["frame"]);
            int border = (int)data["framePx"];
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(png);
            var from = src.GetPixels32();
            int sw = src.width, sh = src.height;
            UnityEngine.Object.DestroyImmediate(src);
            float step = (float)sw / w;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)   // alttan yukarı
                for (int x = 0; x < w; x++)
                {
                    if (x < border || y < border || x >= w - border || y >= h - border) { px[y * w + x] = frame; continue; }
                    float r = new Vector2(((float)x / w - 0.5f) / 0.75f, (1 - (float)y / h - 0.40f) / 0.85f).magnitude;
                    var ground = Color.Lerp(light, edge, Mathf.SmoothStep(0, 1, r));
                    var c = Area(from, sw, sh, x * step, y * step, step);
                    px[y * w + x] = new Color(c.r + ground.r * (1 - c.a), c.g + ground.g * (1 - c.a), c.b + ground.b * (1 - c.a), 1);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            var bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return bytes;
        }

        /// <summary>Kaynağın <paramref name="size"/> kenarlı karesinin kapsam ağırlıklı ortalaması, alfayla çarpılmış; kaynağın üstü boş.</summary>
        static Color Area(Color32[] from, int sw, int sh, float x0, float y0, float size)
        {
            float x1 = Mathf.Min(x0 + size, sw), y1 = y0 + size, r = 0, g = 0, b = 0, a = 0;
            for (int y = (int)y0; y < Mathf.Min(Mathf.CeilToInt(y1), sh); y++)
                for (int x = (int)x0; x < Mathf.CeilToInt(x1); x++)
                {
                    float k = (Mathf.Min(x + 1, x1) - Mathf.Max(x, x0)) * (Mathf.Min(y + 1, y1) - Mathf.Max(y, y0));
                    var c = from[y * sw + x];
                    float alpha = k * c.a / 255f;
                    r += alpha * c.r; g += alpha * c.g; b += alpha * c.b; a += alpha;
                }
            float all = size * size;
            return new Color(r / 255f / all, g / 255f / all, b / 255f / all, a / all);
        }

        static Color Hex(JToken t) => ColorUtility.TryParseHtmlString((string)t, out var c) ? c : throw new FormatException("renk: " + t);

        static Texture2D Import(string path)
        {
            AssetDatabase.ImportAsset(path);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            im.textureType = TextureImporterType.Default;
            im.sRGBTexture = true;
            im.mipmapEnabled = true;
            im.wrapMode = TextureWrapMode.Clamp;
            im.filterMode = FilterMode.Trilinear;
            im.anisoLevel = 4;
            im.npotScale = TextureImporterNPOTScale.None;
            im.alphaSource = TextureImporterAlphaSource.None;
            im.textureCompression = TextureImporterCompression.CompressedHQ;
            im.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
