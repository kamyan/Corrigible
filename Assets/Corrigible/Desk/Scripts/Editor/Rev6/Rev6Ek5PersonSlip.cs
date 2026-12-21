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
    /// Ek 5 · Ek5-F3: kişi fişinin (§2.4, 200 × 116 px) dokuları, mesh'leri ve malzemeleri, token <c>board.k4v8.slip</c>'ten; ve portre kütüphanesinin
    /// gri tonlu baskıları (<see cref="PortraitLibrary.Prints"/>). Prefab'ı kurmaz: <c>PersonCard.prefab</c> asıl kaynaktır.
    /// <list type="bullet">
    /// <item>Fiş kâğıdı: üstten alta geçiş, fotoğrafın beyaz payı ve gölgesi, adın altındaki çizgi tek dokuda.</item>
    /// <item>Rol diski, YATIYOR / KISITLI / TECRİT etiketleri: kendi dokuları; YENİ, KAYIP ve seçim çerçevesi düz renk.</item>
    /// <item>Portre: kaynak (847 × 960) çerçevesi atılarak gri tona çevrilir; fiş ve dosya kâğıdı kendi oranına <see cref="BoardPaper"/> ile kırpar.</item>
    /// </list>
    /// Dokular kâğıt malzemesinin ayrıntı haritasıdır (×2 okunur): değer = T⁻¹(renk) / T⁻¹(taban) / 2 (<see cref="BoardPaperLight"/>). İdempotent.
    /// </summary>
    public static class Rev6Ek5PersonSlip
    {
        public const string LibraryPath = "Assets/Corrigible/Desk/Data/Rev3/PortraitLibrary.asset";
        public const string FrameMesh = "e5_k4_secili", CornerMesh = "e5_k4_yas_kosesi", PinShadowMesh = "e5_k4_igne_golge_fis";

        /// <summary>Tasarım karesinde kâğıdın ortalama köşe kararması: ton eğrisinin tersi bu düzeyde alınır (Ek5-F1).</summary>
        const float Shade = 0.94f;

        [MenuItem("Corrigible/Rev6/Ek 5/K4 kişi fişi")]
        static void Menu() => Debug.Log("[Ek5] " + Build());

        static JObject Slip(JObject t) => (JObject)t["slip"];
        static Vector2 Size(JObject t) => V(Slip(t)["size"]);
        static Vector2 V(JToken a) => new Vector2((float)a[0], (float)a[1]);
        static string Textures => Rev6Ek5BoardPapers.TexturesDir + "/";

        /// <summary>Fişin gölge mesh'inin adı.</summary>
        public static string ShadowMesh => Rev6Ek5BoardParts.ShadowMesh("slip", Size(Rev6Ek5BoardPapers.Tokens()));

        /// <summary>Token <c>slip.parts</c> ya da <c>slip.stamps</c> satırının malzemesi.</summary>
        public static Material Material(string row)
        {
            var slip = Slip(Rev6Ek5BoardPapers.Tokens());
            var node = row == "photo" ? slip["photo"] : slip["parts"][row] ?? slip["stamps"][row];
            return AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)node["file"] + ".mat");
        }

        public static string Build()
        {
            var t = Rev6Ek5BoardPapers.Tokens();
            var slip = Slip(t);
            BakePaper(t);
            string papers = Rev6Ek5BoardPapers.Build();   // kişi kâğıdı yeni dokusunu alır

            Directory.CreateDirectory(Rev6Ek5BoardParts.MeshDir);
            Rev6Ek5BoardParts.Save(Rev6Ek5BoardParts.Shadow(t, "slip", Size(t)), Rev6Ek5BoardParts.ShadowMesh("slip", Size(t)));
            Rev6Ek5BoardParts.Save(Rev6Ek5BoardParts.PinShadow(t, (float)slip["pin"]["r"]), PinShadowMesh);
            Rev6Ek5BoardParts.Save(Frame(t), FrameMesh);
            Rev6Ek5BoardParts.Save(Corner(), CornerMesh);

            Texture2D Map(bool dark) => Load((string)t["light"][dark ? "mapDark" : "map"]);
            Material Paint(string file, JToken color, bool dark, Texture2D detail) =>
                Rev6Ek5BoardPapers.Lit(Rev6Ek5BoardPapers.MaterialsDir + "/" + file + ".mat", BoardPaperLight.BaseLinear(Rev6Ek5BoardParts.Hex(color)).gamma, Map(dark), detail);

            var parts = slip["parts"];
            Paint((string)parts["isNew"]["file"], parts["isNew"]["color"], (bool)parts["isNew"]["dark"], null);
            Paint((string)parts["selected"]["file"], parts["selected"]["color"], (bool)parts["selected"]["dark"], null);
            Paint((string)parts["role"]["file"], parts["role"]["color"], (bool)parts["role"]["dark"], BakeRole(t));
            foreach (var key in new[] { "bed", "restricted", "isolated" })
            {
                var s = slip["stamps"][key];
                Paint((string)s["file"], s["fill"], false, BakeStamp(s));
            }
            Paint((string)slip["stamps"]["lost"]["file"], slip["stamps"]["lost"]["fill"], true, null);

            var (prints, blank) = BakePortraits(t);
            Paint((string)slip["photo"]["file"], slip["photo"]["white"], false, blank);
            return papers + "; " + prints + " portre baskısı";
        }

        static Texture2D Load(string file)
        {
            var x = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + file);
            return x != null ? x : throw new InvalidOperationException("doku yok: " + file);
        }

        // ---------------------------------------------------------------- dokular (tasarımın sRGB karışımı → ayrıntı değeri)

        /// <summary>Tuvalin üst üste boyaması (sRGB'de).</summary>
        static Color Over(Color under, Color layer, float alpha) => new Color(Mathf.Lerp(under.r, layer.r, alpha), Mathf.Lerp(under.g, layer.g, alpha), Mathf.Lerp(under.b, layer.b, alpha), 1);

        static Color Light(Color design)
        {
            var l = (new Color(design.r * Shade, design.g * Shade, design.b * Shade, 1)).linear;
            return new Color(BoardPaperLight.InverseTonemap(l.r), BoardPaperLight.InverseTonemap(l.g), BoardPaperLight.InverseTonemap(l.b));
        }

        /// <summary>Kâğıdın tasarımdaki rengi: düz renk, üstünde %10 beyazdan %10 kahveye geçiş (<paramref name="v"/> 0 üst, 1 alt).</summary>
        static Color PaperAt(Color paper, float v) => Over(paper, Color.Lerp(Color.white, new Color(90 / 255f, 60 / 255f, 20 / 255f), v), 0.10f);

        /// <summary>Doku yazar: <paramref name="design"/> tasarım rengi (px, sol üstten y aşağı), <paramref name="reference"/> malzeme tabanının rengi.</summary>
        static Texture2D Write(string file, Vector2 size, int perPx, Color reference, Func<Vector2, Color> design, bool compress = false)
        {
            const int Sub = 4;
            int w = Mathf.RoundToInt(size.x * perPx), h = Mathf.RoundToInt(size.y * perPx);
            var top = Light(reference);
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    var sum = Color.clear;
                    for (int s = 0; s < Sub * Sub; s++)
                        sum += design(new Vector2((i + (s % Sub + 0.5f) / Sub) / w * size.x, (j + (s / Sub + 0.5f) / Sub) / h * size.y));
                    var c = Light(sum / (Sub * Sub));
                    px[(h - 1 - j) * w + i] = new Color(c.r / top.r * 0.5f, c.g / top.g * 0.5f, c.b / top.b * 0.5f).gamma;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.SetPixels(px);
            File.WriteAllBytes(Textures + file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return Rev6Ek5BoardParts.Import(Textures + file, compress);
        }

        static Vector2 Turn(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        internal static float Erf(float x)
        {
            float y = 1 / (1 + 0.3275911f * Mathf.Abs(x));
            return Mathf.Sign(x) * (1 - ((((1.061405429f * y - 1.453152027f) * y + 1.421413741f) * y - 0.284496736f) * y + 0.254829592f) * y * Mathf.Exp(-x * x));
        }

        internal static float Soft(float x, float half, float sigma) => 0.5f * (Erf((half - x) / (sigma * 1.41421356f)) + Erf((half + x) / (sigma * 1.41421356f)));

        static void BakePaper(JObject t)
        {
            var slip = Slip(t);
            var paper = Rev6Ek5BoardParts.Hex(t["paper"]["person"]["design"]);
            var photo = slip["photo"];
            Color mat = Rev6Ek5BoardParts.Hex(photo["mat"]), shadow = Rev6Ek5BoardParts.Hex(photo["shadow"]["color"]), line = Rev6Ek5BoardParts.Hex(slip["ruleInk"]);
            var size = Size(t);
            var at = V(slip["portrait"]);
            var half = new Vector2((float)slip["portrait"][2], (float)slip["portrait"][3]) / 2;
            var centre = at + half;
            half += Vector2.one * (float)slip["portraitMargin"];
            float deg = (float)slip["portraitDeg"], sigma = (float)photo["shadow"]["blur"] / 2;
            var drop = V(photo["shadow"]["offset"]);
            Vector2 rule = V(slip["rule"]);
            float ruleW = (float)slip["rule"][2], ruleH = (float)slip["ruleWidth"] / 2;
            Write((string)t["paper"]["person"]["texture"], size, (int)slip["texturePx"], PaperAt(paper, 0.5f), p =>
            {
                var c = PaperAt(paper, p.y / size.y);
                Vector2 q = Turn(p - centre, -deg), d = Turn(p - centre - drop, -deg);
                c = Over(c, shadow, shadow.a * Soft(d.x, half.x, sigma) * Soft(d.y, half.y, sigma));
                if (Mathf.Abs(q.x) <= half.x && Mathf.Abs(q.y) <= half.y) c = mat;
                if (p.x >= rule.x && p.x <= rule.x + ruleW && Mathf.Abs(p.y - rule.y) <= ruleH) c = Over(c, line, line.a);
                return c;
            });
        }

        static Texture2D BakeRole(JObject t)
        {
            var role = Slip(t)["role"];
            float r = (float)role["r"], b = (float)role["border"] / 2, outer = r + b;
            Color fill = Rev6Ek5BoardParts.Hex(t["colors"]["role"]), edge = Rev6Ek5BoardParts.Hex(t["colors"]["roleBorder"]);
            return Write((string)Slip(t)["parts"]["role"]["texture"], Vector2.one * outer * 2, 5, edge, p => (p - Vector2.one * outer).magnitude < r - b ? fill : edge);
        }

        /// <summary>Damga etiketi: krem dolgu, çizgi (tek, çift ya da kesik) kendi mürekkebinde, kenardan 1 px içeride.</summary>
        static Texture2D BakeStamp(JToken s)
        {
            Vector2 size = V(s["size"]), half = size / 2;
            Color fill = Rev6Ek5BoardParts.Hex(s["fill"]), ink = Rev6Ek5BoardParts.Hex(s["ink"]);
            float line = (float)s["line"], gap = (float)s["gap"], on = (float)s["dash"][0], off = (float)s["dash"][1];
            return Write((string)s["file"] + ".png", size, 6, fill, p =>
            {
                var q = new Vector2(half.x - Mathf.Abs(p.x - half.x), half.y - Mathf.Abs(p.y - half.y));   // kenardan uzaklık
                float d = Mathf.Min(q.x, q.y) - 1;
                bool inked = d >= 0 && d < line || gap > 0 && d >= line + gap && d < 2 * line + gap;
                // kesik çizgi: ortadan iki yana, köşeler dolu
                if (inked && on > 0) inked = q.x < 3 && q.y < 3 || Mathf.Repeat((q.y <= q.x ? p.x - half.x : p.y - half.y) + on / 2, on + off) < on;
                return inked ? ink : fill;
            });
        }

        // ---------------------------------------------------------------- portreler

        /// <summary>Yalnız portre baskıları (kitaplığın dokuları değişince); baskı sayısı.</summary>
        internal static int BakePortraits() => BakePortraits(Rev6Ek5BoardPapers.Tokens()).Item1;

        static (int, Texture2D) BakePortraits(JObject t)
        {
            var photo = Slip(t)["photo"];
            int h = (int)photo["heightPx"], w = h * 7 / 8;   // kaynak oranı 0,88; sıkıştırma 4'ün katını ister
            float contrast = (float)photo["contrast"], saturation = (float)photo["saturation"];
            var white = Color.white * Rev6Ek5BoardParts.Hex(photo["white"]).r;   // tonu malzemenin tabanında
            string prefix = (string)photo["prefix"];
            Color Print(Color c)
            {
                float gray = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                float Tone(float v) => Mathf.Clamp01((Mathf.Lerp(gray, v, saturation) - 0.5f) * contrast + 0.5f);
                return new Color(Tone(c.r), Tone(c.g), Tone(c.b));
            }

            var lib = AssetDatabase.LoadAssetAtPath<PortraitLibrary>(LibraryPath);
            if (lib == null) throw new InvalidOperationException("portre kitaplığı yok: " + LibraryPath);
            var list = new List<PortraitLibrary.Entry>();
            foreach (var e in lib.Entries.Where(e => e.tex != null))
            {
                var src = new Texture2D(2, 2);
                src.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(e.tex)));
                var from = src.GetPixels();
                int sw = src.width, sh = src.height;
                float crop = (float)photo["crop"] * sw;
                var area = new Vector2(sw - 2 * crop, sh - 2 * crop);
                float cut = (area.x - area.y * w / h) / 2;   // yanlardan eşit, üst hizalı
                float step = area.y / h / 4;
                list.Add(new PortraitLibrary.Entry
                {
                    key = e.key,
                    // design'ın noktası alt örnekleriyle birlikte kaynakta bir pikselin altında adımlar
                    tex = Write(prefix + e.key + ".png", new Vector2(w, h), 1, white, p =>
                    {
                        int x = Mathf.Clamp((int)(crop + cut + p.x * step * 4), 0, sw - 1), y = Mathf.Clamp((int)(crop + p.y * step * 4), 0, sh - 1);
                        return Print(from[(sh - 1 - y) * sw + x]);
                    }, true)
                });
                UnityEngine.Object.DestroyImmediate(src);
            }
            // Portresi olmayan ad: düz gri fotoğraf, omuz ve baş gölgesi
            var blank = Write(prefix + "yok.png", new Vector2(w, h), 1, white, p =>
            {
                var q = new Vector2(p.x / w - 0.5f, p.y / h);
                bool head = new Vector2(q.x / 0.17f, (q.y - 0.40f) / 0.17f).sqrMagnitude < 1, body = new Vector2(q.x / 0.40f, (q.y - 1.0f) / 0.36f).sqrMagnitude < 1;
                return Print(Color.white * (head || body ? 0.34f : 0.62f));
            }, true);
            lib.ConfigurePrints(list.ToArray(), blank);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
            return (list.Count, blank);
        }

        // ---------------------------------------------------------------- mesh'ler (metre, yüzü −z, UV sınırlarında 0–1)

        /// <summary>Seçim çerçevesi: kâğıdın <c>outset</c> dışından geçen <c>width</c> kalınlığında çizgi (tuval strokeRect).</summary>
        static Mesh Frame(JObject t)
        {
            var s = Slip(t)["selected"];
            float mid = (float)s["outset"], w = (float)s["width"] / 2, metre = Rev6Ek5BoardParts.Metre(t);
            Vector2 half = Size(t) / 2, a = half + Vector2.one * (mid + w), b = half + Vector2.one * (mid - w);
            var corner = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
            var v = corner.Select(c => Vector2.Scale(c, a)).Concat(corner.Select(c => Vector2.Scale(c, b))).ToArray();
            var tri = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                tri.AddRange(new[] { i, j, 4 + j, i, 4 + j, 4 + i });
            }
            return Flat(v.Select(p => p * metre), v.Select(p => new Vector2(p.x / a.x + 1, p.y / a.y + 1) / 2), tri);
        }

        /// <summary>Yas köşesi: birim karenin sağ üst üçgeni.</summary>
        static Mesh Corner()
        {
            var v = new[] { new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, -0.5f) };
            return Flat(v, v.Select(p => p + Vector2.one * 0.5f), new[] { 0, 1, 2 });
        }

        static Mesh Flat(IEnumerable<Vector2> at, IEnumerable<Vector2> uv, IEnumerable<int> tri)
        {
            var v = at.Select(p => (Vector3)p).ToArray();
            return new Mesh
            {
                vertices = v, uv = uv.ToArray(), normals = v.Select(_ => Vector3.back).ToArray(),
                tangents = v.Select(_ => new Vector4(1, 0, 0, -1)).ToArray(), triangles = tri.ToArray()
            };
        }
    }
}
