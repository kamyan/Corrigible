using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 5 · Ek5-F2b: K4 panosunun mantar ve çerçeve malzemeleri ile duvardaki lamba izi, token <c>board.k4v8.surface</c>'ten (Ek5-S125 (b)).
    /// Çerçevenin rengi ve pürüzlülüğü Ek 4'ün malzemesinden okunur (<c>materials.room.e4.k4Cerceve</c>; değişmez). Mantarın dokusu Ek5-F9c'den beri
    /// kendinindir (<see cref="CorkTexture"/>): tasarımın karesindeki gibi düz zemin, küçük koyu ve açık benekler; sayıları, boyları ve koyulukları
    /// token'da (<c>cork.specks</c>, hedefte ölçüldü), yerleri rastgele. Üstlerine ışık payı haritası gelir (<c>Corrigible/K4/BoardLit</c>). Haritalar
    /// ölçümün ürünüdür (raporlar/F/Ek5-F2b ve Ek5-F9c/betikler); burada yalnız içe aktarma ayarları ve yerleri kurulur. Payın ağırlığı malzemede
    /// durmaz: <see cref="BoardPoseLight"/>. Duvardaki iz sağ dıştaki betonun kabartmasını da taşır (<see cref="ReliefTexture"/>, <c>wall.relief</c>).
    /// İdempotent; sahneye dokunmaz.
    /// </summary>
    public static class Rev6Ek5BoardSurface
    {
        [MenuItem("Corrigible/Rev6/Ek 5/K4 mantarı ve çerçevesi")]
        static void Menu() => Debug.Log("[Ek5] " + Build());

        static JObject Root() => JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        static JToken Surface(JObject root) => root.SelectToken(Rev6Ek5BoardPapers.Node + ".surface");
        static string MaterialPath(JToken part) => Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)part["file"] + ".mat";
        static Material Load(string part) => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(Surface(Root())[part]));

        public static Material Cork => Load("cork");
        public static Material Frame => Load("frame");
        public static Material Wall => Load("wall");

        /// <summary>Alt mesh sırasıyla (<see cref="Rev6Ek4RoomMeshes.K4BoardSlotKeys"/>) SM_Board LOD'larının malzemeleri.</summary>
        public static Material[] BoardMaterials()
        {
            var s = Surface(Root());
            var slots = Rev6Ek4RoomMeshes.K4BoardSlotKeys();
            return Array.ConvertAll(slots, key => key == (string)s["cork"]["from"] ? Cork : key == (string)s["frame"]["from"] ? Frame
                : throw new InvalidOperationException("pano alt mesh'i tanınmadı: " + key));
        }

        /// <summary>Mantarın UV0'ından 0–1'e: UV eski atlasın mantar dikdörtgeni (<c>corkUv</c>); dokusu ve pay haritası mantarın tamamına yayılır.</summary>
        public static Vector4 CorkTiling(JObject root)
        {
            var uv = root.SelectToken("board.k4.frame.corkUv");
            float w = (float)uv[2] - (float)uv[0], h = (float)uv[3] - (float)uv[1];
            return new Vector4(1 / w, 1 / h, -(float)uv[0] / w, -(float)uv[1] / h);
        }

        /// <summary>Duvardaki izin pano mm'sindeki dikdörtgeni (y aşağı) ve pano yerelindeki derinliği.</summary>
        public static (Rect mm, float z) WallRect()
        {
            var w = Surface(Root())["wall"];
            var r = w["rectMm"];
            return (new Rect((float)r[0], (float)r[1], (float)r[2], (float)r[3]), (float)w["z"]);
        }

        public static string Build() => Build(null);

        /// <param name="dump">Verilirse çerçevenin pay haritasının her noktasında K4 pikseli ve token'ın görünüşü (<c>frame.look</c>) buraya yazılır:
        /// payın ölçümü (raporlar/F/Ek5-F9c/betikler/pay3.py) onu okur.</param>
        public static string Build(string dump)
        {
            var root = Root();
            var s = Surface(root);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>((string)s["shader"]);

            var cork = Rev6Ek5BoardPapers.Open(MaterialPath(s["cork"]), shader, null);
            var tiling = CorkTiling(root);
            cork.SetColor("_BaseColor", Color.white);
            cork.SetTexture("_BaseMap", CorkTexture(root, s["cork"]));
            cork.SetTextureScale("_BaseMap", new Vector2(tiling.x, tiling.y));   // gölgelendirici payı da bu UV'den okur
            cork.SetTextureOffset("_BaseMap", new Vector2(tiling.z, tiling.w));
            cork.SetTexture("_BumpMap", null);
            cork.DisableKeyword("_NORMALMAP");
            cork.SetTexture("_ORM", null);
            cork.SetFloat("_Roughness", 1);
            cork.SetFloat("_Metallic", 0);
            Matte(cork);
            Share(cork, s["cork"]);
            cork.renderQueue = Source(s["cork"]).renderQueue;
            Rev6Ek5BoardPapers.Save(cork);

            var from = Source(s["frame"]);
            var frame = Rev6Ek5BoardPapers.Open(MaterialPath(s["frame"]), shader, null);
            frame.SetColor("_BaseColor", from.GetColor("_BaseColor"));
            frame.SetFloat("_Roughness", 1 - from.GetFloat("_Smoothness"));
            frame.SetFloat("_Metallic", from.GetFloat("_Metallic"));
            Matte(frame);
            if (dump != null) DumpFrame(root, s["frame"], dump);
            Share(frame, s["frame"]);
            Rev6Ek5BoardPapers.Save(frame);

            var wall = Rev6Ek5BoardPapers.Open(MaterialPath(s["wall"]), AssetDatabase.LoadAssetAtPath<Shader>((string)s["wall"]["shader"]), null);
            Share(wall, s["wall"]);
            Relief(wall, root, s["wall"]);
            Rev6Ek5BoardPapers.Save(wall);
            return string.Join(", ", cork.name, frame.name, wall.name) + " → " + Rev6Ek5BoardPapers.MaterialsDir;
        }

        static Material Source(JToken part)
        {
            string key = (string)part["from"];
            var m = Rev6Ek4RoomMaterials.Load(key);
            return m != null ? m : throw new InvalidOperationException("kaynak malzeme yok: materials.room.e4." + key);
        }

        /// <summary>Parlama ve oda yansıması kapalı: yansıma payla çarpılmaz, tasarımın karanlık köşelerinde yüzey haritanın değerine inemezdi.</summary>
        internal static void Matte(Material m)
        {
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        static void Share(Material m, JToken part)
        {
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)part["map"];
            m.SetTexture("_ShareMap", File.Exists(path) ? Import(path) : null);
            m.SetTextureScale("_ShareMap", Vector2.one);
            m.SetTextureOffset("_ShareMap", Vector2.zero);
        }

        // ---------------------------------------------------------------- mantarın dokusu

        /// <summary>
        /// Mantarın dokusu (token <c>cork.texture</c>, <c>size</c>; mantarın tamamı, K4'te bir nokta ≈ bir piksel): düz zemin (<c>base</c>, doğrusal)
        /// üstünde ince gren ve benekler. Benek bir Gauss lekesidir, albedoyu çarpar: kanal başına exp(∓ derinlik · <c>channel</c>); sayısı 1000 K4
        /// pikselinde <c>per1000px</c> (her hücreye bir tane, hücrenin içinde rastgele: öbekleşmez), derinliği log-normal (<c>depth</c>: ortanca, σ).
        /// <c>contrast</c>: benek ve grenin yere göre gücü (seyrek ızgara, mantarın tamamı). Dokunun ortalaması <c>base</c>'te kalır (ışık payı onu bekler).
        /// </summary>
        static Texture2D CorkTexture(JObject root, JToken c)
        {
            int nx = (int)c["size"][0], ny = (int)c["size"][1];
            var rect = Rev6Ek4RoomMeshes.K4FrameRects(root).cork;
            var view = new Rev6Ek5BoardProps.View(root);
            Vector2 p0 = view.Px(new Vector3(rect.xMin, rect.yMax, BoardLayout.FaceZ)), p1 = view.Px(new Vector3(rect.xMax, rect.yMin, BoardLayout.FaceZ));
            float w = p1.x - p0.x, h = p1.y - p0.y, sx = w / nx, sy = h / ny;   // K4 pikseli / doku noktası
            var log = new Vector3[nx * ny];
            float[][] power = c["contrast"].Select(q => q.Select(v => (float)v).ToArray()).ToArray();
            float Power(float u, float v) => Grid(power, u, v);   // u soldan, v üstten (0–1)
            foreach (var g in c["grain"])
            {
                var rnd = new System.Random((int)g["seed"]);
                var noise = new float[nx * ny];
                for (int i = 0; i < noise.Length; i++) noise[i] = (float)Normal(rnd);
                noise = Blur(noise, nx, ny, (float)g["px"] / sx, (float)g["px"] / sy);
                float k = (float)g["amount"] / Mathf.Max(1e-6f, Mathf.Sqrt(noise.Average(v => v * v)));
                for (int i = 0; i < noise.Length; i++) log[i] += Vector3.one * (noise[i] * k * Power(i % nx / (float)nx, 1 - i / nx / (float)ny));
            }
            foreach (var s in c["specks"])
            {
                var rnd = new System.Random((int)s["seed"]);
                float cell = Mathf.Sqrt(1000f / (float)s["per1000px"]);
                int cols = Mathf.RoundToInt(w / cell), count = cols * Mathf.RoundToInt(h / cell);
                float sign = (bool)s["dark"] ? -1 : 1, median = (float)s["depth"][0], spread = (float)s["depth"][1], most = (float)s["most"];
                float s0 = (float)s["sigmaPx"][0], s1 = (float)s["sigmaPx"][1], stretch = (float)s["stretch"];
                var channel = new Vector3((float)s["channel"][0], (float)s["channel"][1], (float)s["channel"][2]);
                for (int n = 0; n < count; n++)
                {
                    float x = (n % cols + (float)rnd.NextDouble()) * w / cols, y = (n / cols + (float)rnd.NextDouble()) * h / (count / cols), turn = (float)rnd.NextDouble() * Mathf.PI;
                    float depth = Mathf.Min(most, median * Power(x / w, y / h) * Mathf.Exp(spread * (float)Normal(rnd))), size = Mathf.Lerp(s0, s1, (float)rnd.NextDouble()), longer = size * Mathf.Lerp(1, stretch, (float)rnd.NextDouble());
                    float reach = 3 * longer, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                    for (int j = Mathf.Max(0, (int)((y - reach) / sy)); j <= Mathf.Min(ny - 1, (int)((y + reach) / sy)); j++)
                        for (int i = Mathf.Max(0, (int)((x - reach) / sx)); i <= Mathf.Min(nx - 1, (int)((x + reach) / sx)); i++)
                        {
                            float dx = (i + 0.5f) * sx - x, dy = (j + 0.5f) * sy - y, a = (dx * cos + dy * sin) / longer, b = (dy * cos - dx * sin) / size;
                            log[(ny - 1 - j) * nx + i] += channel * (sign * depth * Mathf.Exp(-0.5f * (a * a + b * b)));
                        }
                }
            }
            var mean = Vector3.zero;
            foreach (var l in log) mean += new Vector3(Mathf.Exp(l.x), Mathf.Exp(l.y), Mathf.Exp(l.z)) / log.Length;
            var zero = new Vector3((float)c["base"][0], (float)c["base"][1], (float)c["base"][2]);
            var px = new Color[log.Length];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color(zero.x * Mathf.Exp(log[i].x) / mean.x, zero.y * Mathf.Exp(log[i].y) / mean.y, zero.z * Mathf.Exp(log[i].z) / mean.z).gamma;
            var tex = new Texture2D(nx, ny, TextureFormat.RGB24, false, false);
            tex.SetPixels(px);
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)c["texture"];
            Rev6Ek5BoardProps.Write(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            var map = Rev6Ek5BoardParts.Import(path, compress: true);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            int aniso = (int)c["aniso"];   // masadan sola bakışta pano ekranın kenarında, eğik
            if (im.anisoLevel != aniso) { im.anisoLevel = aniso; im.SaveAndReimport(); }
            return map;
        }

        // ---------------------------------------------------------------- yan duvarın kabartması

        static void Relief(Material m, JObject root, JToken wall)
        {
            var r = wall["relief"];
            var (mm, z) = WallRect();
            var view = new Rev6Ek5BoardProps.View(root);
            Vector2 a = BoardLayout.LocalToMm(view.At((float)r["px"][0], (float)r["px"][1], z)), b = BoardLayout.LocalToMm(view.At((float)r["px"][2], (float)r["px"][3], z));
            m.SetTexture("_ReliefMap", ReliefTexture(r));
            m.SetTextureScale("_ReliefMap", new Vector2(mm.width / (b.x - a.x), mm.height / (b.y - a.y)));   // izin UV'sinden kabartmanın 0–1'ine
            m.SetTextureOffset("_ReliefMap", new Vector2((mm.xMin - a.x) / (b.x - a.x), (b.y - mm.yMax) / (b.y - a.y)));
            m.SetFloat("_ReliefRange", (float)r["range"]);
        }

        /// <summary>
        /// Sağ dıştaki betonun kabartması (token <c>wall.relief</c>; yalnız <c>px</c> dikdörtgeni, K4 pikseli): duvarı çarpan izin ince ayrıntısı. Her çukur
        /// bir çift leke: ışığın geldiği yanda (<c>lightDeg</c>) koyu oyuk, karşısında aydınlık kenar; ışığa dik uzar (<c>swayDeg</c>: çukurdan çukura sapma). Sayıları, boyları ve derinlikleri
        /// hedefte ölçüldü, yerleri rastgele (mantar gibi: her hücreye bir tane). <c>power</c>: yere göre gücü (seyrek ızgara). Değer çarpanın
        /// logaritmasıdır: 128 = 1, 255 = exp(<c>range</c>); kenarlarında (<c>fadePx</c>) 1'e söner.
        /// </summary>
        static Texture2D ReliefTexture(JToken r)
        {
            float[] px = r["px"].Select(q => (float)q).ToArray(), fade = r["fadePx"].Select(q => (float)q).ToArray();
            float density = (float)r["texelsPerPx"], w = px[2] - px[0], h = px[3] - px[1], range = (float)r["range"];
            int nx = Mathf.RoundToInt(w * density), ny = Mathf.RoundToInt(h * density);
            float[][] power = r["power"].Select(q => q.Select(v => (float)v).ToArray()).ToArray();
            var log = new float[nx * ny];
            foreach (var s in r["pits"])
            {
                var rnd = new System.Random((int)s["seed"]);
                float cell = Mathf.Sqrt(1000f / (float)s["per1000px"]);
                int cols = Mathf.RoundToInt(w / cell), rows = Mathf.RoundToInt(h / cell);
                float median = (float)s["depth"][0], spread = (float)s["depth"][1], most = (float)s["most"], bright = (float)s["bright"], apart = (float)s["apart"];
                float s0 = (float)s["sigmaPx"][0], s1 = (float)s["sigmaPx"][1], stretch = (float)s["stretch"], sway = (float)s["swayDeg"];
                for (int n = 0; n < cols * rows; n++)
                {
                    float x = (n % cols + (float)rnd.NextDouble()) * w / cols, y = (n / cols + (float)rnd.NextDouble()) * h / rows;
                    float depth = Mathf.Min(most, median * Mathf.Exp(spread * (float)Normal(rnd)) * Grid(power, x / w, y / h));
                    float size = Mathf.Lerp(s0, s1, (float)rnd.NextDouble()), longer = size * Mathf.Lerp(1, stretch, (float)rnd.NextDouble()), reach = 3 * longer + apart * size;
                    float turn = ((float)r["lightDeg"] + sway * (float)(2 * rnd.NextDouble() - 1)) * Mathf.Deg2Rad, lx = Mathf.Sin(turn), ly = Mathf.Cos(turn);   // ışığın gittiği yön (y aşağı)
                    for (int j = Mathf.Max(0, (int)((y - reach) * density)); j <= Mathf.Min(ny - 1, (int)((y + reach) * density)); j++)
                        for (int i = Mathf.Max(0, (int)((x - reach) * density)); i <= Mathf.Min(nx - 1, (int)((x + reach) * density)); i++)
                        {
                            float dx = (i + 0.5f) / density - x, dy = (j + 0.5f) / density - y, along = (dx * ly - dy * lx) / longer, down = (dx * lx + dy * ly) / size;
                            float edge = Mathf.Exp(-0.5f * along * along);
                            log[(ny - 1 - j) * nx + i] += depth * edge * (bright * Mathf.Exp(-0.5f * (down - apart) * (down - apart)) - Mathf.Exp(-0.5f * (down + apart) * (down + apart)));
                        }
                }
            }
            float middle = log.OrderBy(v => v).ElementAt(log.Length / 2);   // ortanca renk ışık payında kalır
            var tex = new Texture2D(nx, ny, TextureFormat.R8, false, true);
            var bytes = new byte[log.Length];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = (i + 0.5f) / density, y = h - (j + 0.5f) / density;
                    float edge = Mathf.SmoothStep(0, 1, x / fade[0]) * Mathf.SmoothStep(0, 1, (w - x) / fade[2]) * Mathf.SmoothStep(0, 1, y / fade[1]) * Mathf.SmoothStep(0, 1, (h - y) / fade[3]);
                    bytes[j * nx + i] = i == 0 || j == 0 || i == nx - 1 || j == ny - 1 ? (byte)128 : (byte)Mathf.Clamp(Mathf.RoundToInt(128 + 127 * (log[j * nx + i] - middle) * edge / range), 1, 255);
                }
            tex.LoadRawTextureData(bytes);
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)r["texture"];
            Rev6Ek5BoardProps.Write(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return Rev6Ek5BoardPapers.ImportR8(path, TextureWrapMode.Clamp, FilterMode.Bilinear);
        }

        /// <summary>Seyrek ızgaranın (satırlar yukarıdan) u, v'deki değeri; kenarda sabit.</summary>
        static float Grid(float[][] g, float u, float v)
        {
            float x = Mathf.Clamp01(u) * (g[0].Length - 1), y = Mathf.Clamp01(v) * (g.Length - 1);
            int i = Mathf.Min((int)x, g[0].Length - 2), j = Mathf.Min((int)y, g.Length - 2);
            return Mathf.Lerp(Mathf.Lerp(g[j][i], g[j][i + 1], x - i), Mathf.Lerp(g[j + 1][i], g[j + 1][i + 1], x - i), y - j);
        }

        static double Normal(System.Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

        /// <summary>Ayrılabilir Gauss (kenarda sabit).</summary>
        internal static float[] Blur(float[] a, int w, int h, float sx, float sy)
        {
            float[] Kernel(float s) { int r = Mathf.Max(1, Mathf.CeilToInt(3 * s)); var k = Enumerable.Range(-r, 2 * r + 1).Select(i => Mathf.Exp(-0.5f * i * i / Mathf.Max(1e-4f, s * s))).ToArray(); float sum = k.Sum(); return k.Select(v => v / sum).ToArray(); }
            float[] kx = Kernel(sx), ky = Kernel(sy), b = new float[a.Length], c = new float[a.Length];
            int rx = kx.Length / 2, ry = ky.Length / 2;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) { float v = 0; for (int k = -rx; k <= rx; k++) v += kx[k + rx] * a[j * w + Mathf.Clamp(i + k, 0, w - 1)]; b[j * w + i] = v; }
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) { float v = 0; for (int k = -ry; k <= ry; k++) v += ky[k + ry] * b[Mathf.Clamp(j + k, 0, h - 1) * w + i]; c[j * w + i] = v; }
            return c;
        }

        // ---------------------------------------------------------------- payın ölçümü için döküm

        static void DumpFrame(JObject root, JToken frame, string dump)
        {
            int w = (int)frame["size"][0], h = (int)frame["size"][1];
            var (o, c) = Rev6Ek4RoomMeshes.K4FrameRects(root);
            var view = new Rev6Ek5BoardProps.View(root);
            float z = BoardLayout.FaceZ - (float)root.SelectToken("board.k4.frame.raiseMm") / 1000f, pad = Rev6Ek4RoomMeshes.K4FrameStripPad;
            Dump(dump, (string)frame["file"], w, h, frame["look"], (i, j) =>
            {
                float row = (1 - (j + 0.5f) / h) * 4;   // j üstten
                int band = Mathf.Clamp((int)row, 0, 3);
                float along = (i + 0.5f) / w, across = Mathf.Clamp01((row - band - pad) / (1 - 2 * pad));
                var p = band == 0 ? new Vector2(Mathf.Lerp(o.xMin, o.xMax, along), Mathf.Lerp(o.yMin, c.yMin, across)) : band == 1 ? new Vector2(Mathf.Lerp(o.xMax, c.xMax, across), Mathf.Lerp(o.yMin, o.yMax, along))
                    : band == 2 ? new Vector2(Mathf.Lerp(o.xMin, o.xMax, along), Mathf.Lerp(o.yMax, c.yMax, across)) : new Vector2(Mathf.Lerp(o.xMin, c.xMin, across), Mathf.Lerp(o.yMin, o.yMax, along));
                return view.Px(new Vector3(p.x, p.y, z));
            });
        }

        /// <summary>Haritanın her noktası (üst satır önce): K4 pikseli ve token'ın boya katmanlarının rengi (sRGB), 32 bit sayı.</summary>
        internal static void Dump(string dir, string name, int w, int h, JToken look, Func<int, int, Vector2> at)
        {
            var layers = look.OfType<JObject>().Where(l => !l.ContainsKey("_")).Select(Rev6Ek5BoardProps.Layer.Of).ToArray();
            using var px = new BinaryWriter(File.Create(dir + "/" + name + "_px.bin"));
            using var rgb = new BinaryWriter(File.Create(dir + "/" + name + "_look.bin"));
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    var p = at(i, j);
                    var c = Color.black;
                    foreach (var l in layers) c = l.Over(p, c);
                    px.Write(p.x); px.Write(p.y);
                    rgb.Write(c.r); rgb.Write(c.g); rgb.Write(c.b);
                }
        }

        /// <summary>Pay haritası: doğrusal, HDR (kanal başına 16 bit), mip'siz, kenarda sabit; test okuyabilsin diye okunabilir.</summary>
        internal static Texture2D Import(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter im)) throw new InvalidOperationException("pay haritası yok: " + path);
            var format = im.GetDefaultPlatformTextureSettings();
            bool same = !im.sRGBTexture && !im.mipmapEnabled && im.isReadable && im.wrapMode == TextureWrapMode.Clamp && im.npotScale == TextureImporterNPOTScale.None &&
                        im.alphaSource == TextureImporterAlphaSource.None && format.format == TextureImporterFormat.RGBAHalf;
            if (!same)
            {
                im.textureType = TextureImporterType.Default;
                im.sRGBTexture = false;
                im.mipmapEnabled = false;
                im.isReadable = true;
                im.wrapMode = TextureWrapMode.Clamp;
                im.filterMode = FilterMode.Bilinear;
                im.npotScale = TextureImporterNPOTScale.None;
                im.alphaSource = TextureImporterAlphaSource.None;
                im.textureCompression = TextureImporterCompression.Uncompressed;
                format.format = TextureImporterFormat.RGBAHalf;
                im.SetPlatformTextureSettings(format);
                im.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
