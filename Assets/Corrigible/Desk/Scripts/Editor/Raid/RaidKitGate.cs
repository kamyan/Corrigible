using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Bina kitinin okunurluk kapısı (BASKIN-MEKANLARI Katman 3 › Kabul kapısı; Rev6 PROMPT §3 › Kit kabul kapısı). Bir yüzün rengi,
    /// dokusunun doğrusal ortalaması × malzemenin _BaseColor'ı (lamba altındaki ortalama yansıtma); renk farkı CIEDE2000 ΔE00
    /// (<see cref="ColorDE00"/>; sRGB → CIE Lab, D65; Rev6 · S23). Sınırlar ve renkler raid_tokens.json › <c>kits.gate</c>'ten okunur
    /// (<see cref="Gate"/>; anahtar yoksa D4'ün değerleri):
    /// <list type="bullet">
    /// <item>üst yüz L* 58–74; batı ve güney yüzü (dik istif dahil) L* ≥ 40; kanal ve kuyu L* ≤ 30 (koyu oluk: bakır L* 53 ve
    /// turuncu şerit L* 45 üstünde okunur);</item>
    /// <item>bütün yüzlerde doygunluk C* ≤ 22; ahşaba (<c>kits.gate.wood</c>, #B58A57) ΔE00 ≥ 15; ayrılmış renklere
    /// (<c>kits.gate.reserved</c>: yürüyüş ve seçim mavileri, YZ kırmızıları, kalkan, rehber sarısı, şart şeritlerinin işaret renkleri)
    /// ΔE00 ≥ 20;</item>
    /// <item>duvar yüzlerinde desen kontrastı ΔL* ≤ 15 (dokunun × _BaseColor L* dağılımında %5 ile %95 arası);</item>
    /// <item>URP Lit, mat (smoothness ≤ 0,15; kanal ve kuyuda su için ≤ 0,35), metal değil, ışımaz;</item>
    /// <item>duvar karosu her maskede (ayrık, raf) en çok 3 etkin renderer.</item>
    /// </list>
    /// <c>kits.gate.rev6Pending</c>'teki kitler (ΔE00'a geçişte kalan, Aşama 4/5'te yeniden renklenecek) ahşap ve ayrılmış renk
    /// uzaklığından muaftır; öteki sınırlar onlarda da geçerlidir (<see cref="Check"/>). Muaf uzaklıklar <see cref="DistanceFailures"/>'ta.
    /// <see cref="RaidKitTextureBaker"/> kapıdan geçmeyen kiti kütüphaneye bağlamaz; RaidRoomKitTests aynı kapıyı her kite uygular.
    /// </summary>
    public static class RaidKitGate
    {
        /// <summary>Tokenda olmayan sınırların yedekleri (PROMPT §3, D4).</summary>
        public const float DefaultTopLMin = 58, DefaultTopLMax = 74, DefaultSideLMin = 40, DefaultFloorLMax = 30, DefaultChromaMax = 22;
        public const float DefaultWoodDeltaEMin = 15, DefaultReservedDeltaEMin = 20;
        public const float PatternDeltaLMax = 15;
        public const float SmoothnessMax = 0.15f, WaterSmoothnessMax = 0.35f;
        public const int RendererBudget = 3;

        public static float TopLMin => Gate.TopLMin;
        public static float TopLMax => Gate.TopLMax;
        public static float SideLMin => Gate.SideLMin;
        public static float FloorLMax => Gate.FloorLMax;
        public static float ChromaMax => Gate.ChromaMax;
        public static float WoodDeltaEMin => Gate.WoodMinDE00;
        public static float ReservedDeltaEMin => Gate.ReservedMinDE00;

        /// <summary>Ahşap referansı (<c>kits.gate.wood</c>).</summary>
        public static (string name, Color color)[] Wood => Gate.Wood;

        /// <summary>Ayrılmış renkler (<c>kits.gate.reserved</c>): yalnız kendi anlamları için.</summary>
        public static (string name, Color color)[] Reserved => Gate.Reserved;

        // ---------------------------------------------------------------- kapının ayarları (kits.gate)

        /// <summary>Şart işaret renginin bir ayrılmış renge yakınlığı için bilinen istisna (C-sart: desenle ayrılır).</summary>
        public sealed class MarkException
        {
            public string Mark, Reserved, Why;
        }

        /// <summary>raid_tokens.json › <c>kits.gate</c>: sınırlar, ahşap, ayrılmış renkler, bekleyen kitler ve şart istisnaları.</summary>
        public sealed class Config
        {
            public float TopLMin = DefaultTopLMin, TopLMax = DefaultTopLMax, SideLMin = DefaultSideLMin, FloorLMax = DefaultFloorLMax;
            public float ChromaMax = DefaultChromaMax, WoodMinDE00 = DefaultWoodDeltaEMin, ReservedMinDE00 = DefaultReservedDeltaEMin;
            public (string name, Color color)[] Wood = FallbackWood;
            public (string name, Color color)[] Reserved = FallbackReserved;
            /// <summary>ΔE00 uzaklıklarından muaf kitler (Aşama 4/5'te yeniden renklenecek).</summary>
            public HashSet<string> Rev6Pending = new HashSet<string>(FallbackPending);
            public List<MarkException> Exceptions = FallbackExceptions();
            /// <summary>Ayrılmış renklerin şart işareti olanları (<c>kits.gate.ruleMarks</c>); boşsa tema (rules.family.*.mark).</summary>
            public List<Color> RuleMarks = new List<Color>();
            /// <summary>Yalnız raporlanan renkler (<c>kits.gate.infoOnly</c>); geçer/kalır hesabına girmez.</summary>
            public (string name, Color color)[] InfoOnly = new (string, Color)[0];
            /// <summary>Değerlerin kaynağı: “raid_tokens.json › kits.gate” ya da “yedek (D4)”; eksik alanlar ayrıca yazılır.</summary>
            public string Source = "yedek (D4)";
            public List<string> MissingKeys = new List<string>();
            public bool FromTokens;

            public bool IsPending(string kitId) => kitId != null && Rev6Pending.Contains(kitId);

            /// <summary>Şart işaret rengi ile ayrılmış renk arasındaki yakınlık bilinen istisna mı (iki yön de).</summary>
            public MarkException ExceptionFor(Color mark, Color reserved)
            {
                string m = ColorDE00.Hex(mark), r = ColorDE00.Hex(reserved);
                return Exceptions.FirstOrDefault(e => (Same(e.Mark, m) && Same(e.Reserved, r)) || (Same(e.Mark, r) && Same(e.Reserved, m)));
            }

            static bool Same(string a, string b) => string.Equals(Norm(a), Norm(b), System.StringComparison.OrdinalIgnoreCase);
            static string Norm(string h) => string.IsNullOrEmpty(h) ? "" : (h.StartsWith("#") ? h : "#" + h);
        }

        /// <summary>Yedek ahşap (D4): paketin varsaydığı #B58A57.</summary>
        public static readonly (string name, Color color)[] FallbackWood = { ("wood", Hex("B58A57")) };

        /// <summary>Yedek ayrılmış renkler (D4; PROMPT §3 › Kit kabul kapısı ve Renk anlamı).</summary>
        public static readonly (string name, Color color)[] FallbackReserved =
        {
            ("walk", Hex("1A4789")), ("walkLight", Hex("3D7BE0")), ("aiRed", Hex("9A1E14")), ("intentRed", Hex("B8241A")),
            ("standeeRule", Hex("D2483F")), ("shield", Hex("854005")), ("guide", Hex("F5D646")),
            ("rule.move", Hex("7A44C8")), ("rule.heat", Hex("CB57B5")), ("rule.env", Hex("13909A")),
        };

        /// <summary>
        /// Yedek bekleyen kitler: 28 Kasım 2026'da ΔE00 kapısında kalanlar (Rev6 Aşama 1 ölçümü; diskteki dokular × _BaseColor).
        /// default ve na ahşaba, af ahşaba ve #3D7BE0'a, cn #CB57B5'e, eeu ve jk #13909A'ya, ru #3D7BE0'a, sa #3D7BE0 ve #7A44C8'e yakın.
        /// </summary>
        public static readonly string[] FallbackPending = { "default", "af", "cn", "eeu", "jk", "na", "ru", "sa" };

        static List<MarkException> FallbackExceptions() => new List<MarkException>
        {
            new MarkException { Mark = "#7A44C8", Reserved = "#1A4789", Why = "A ailesi (hareket moru, Ek 1/2) ekip mavisine ΔE00 ≈ 19; C-sart: desen ve glifle ayrılır" },
        };

        /// <summary>Okunan anahtarlar (eksik olanlar <see cref="Config.MissingKeys"/>'e yazılır).</summary>
        static readonly string[] RequiredKeys = { "wood", "reserved", "reservedMinDE00", "woodMinDE00", "rev6Pending" };

        static Config cached;
        static System.DateTime cachedStamp;

        /// <summary>Kapının ayarları: raid_tokens.json › kits.gate (dosya değişince yeniden okunur), yoksa yedekler.</summary>
        public static Config Gate
        {
            get
            {
                string path = SadeThemeSetup.RaidTokensPath;
                var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : System.DateTime.MinValue;
                if (cached == null || stamp != cachedStamp)
                {
                    cached = File.Exists(path) ? ParseConfig(File.ReadAllText(path)) : new Config { Source = "yedek (D4): " + path + " yok" };
                    cachedStamp = stamp;
                }
                return cached;
            }
        }

        /// <summary>Önbelleği boşaltır (test ya da token düzenlemesinden sonra).</summary>
        public static void ReloadGate() => cached = null;

        /// <summary>
        /// Token metninden kapı ayarları. <c>kits.gate</c> biçimi: <c>wood</c> "#hex" ya da hex listesi ya da {ad: "#hex"};
        /// <c>reserved</c>, <c>ruleMarks</c>, <c>infoOnly</c> hex listesi, {ad: "#hex"} ya da [{hex, name}]; sınırlar <c>top.{minL, maxL, maxC},
        /// side.minL, channel.maxL</c> (ya da düz <c>topLMin, topLMax, chromaMax, sideLMin, floorLMax</c>); <c>reservedMinDE00, woodMinDE00</c>;
        /// <c>rev6Pending</c> kit kimlikleri; <c>exceptions</c> [{a, b, _why}] (ya da {mark, reserved, why}). Eksik alan yedekten gelir.
        /// </summary>
        public static Config ParseConfig(string json)
        {
            var config = new Config();
            JObject gate;
            try { gate = (JObject.Parse(json)["kits"] as JObject)?["gate"] as JObject; }
            catch (Newtonsoft.Json.JsonException e) { config.Source = "yedek (D4): token okunamadı: " + e.Message; return config; }
            if (gate == null || (gate["removed"]?.Type == JTokenType.Boolean && (bool)gate["removed"]))
            {
                config.Source = "yedek (D4): raid_tokens.json › kits.gate yok";
                config.MissingKeys.AddRange(RequiredKeys);
                return config;
            }
            config.FromTokens = true;
            config.Source = "raid_tokens.json › kits.gate";
            foreach (var key in RequiredKeys) if (gate[key] == null) config.MissingKeys.Add(key);

            float Num(string key, float fallback, string group = null, string member = null)
            {
                var t = group != null && gate[group] is JObject g ? g[member] : null;
                if (t == null || !(t.Type == JTokenType.Integer || t.Type == JTokenType.Float)) t = gate[key];
                return t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (float)t : fallback;
            }
            config.TopLMin = Num("topLMin", config.TopLMin, "top", "minL");
            config.TopLMax = Num("topLMax", config.TopLMax, "top", "maxL");
            config.SideLMin = Num("sideLMin", config.SideLMin, "side", "minL");
            config.FloorLMax = Num("floorLMax", config.FloorLMax, "channel", "maxL");
            config.ChromaMax = Num("chromaMax", config.ChromaMax, "top", "maxC");
            config.ReservedMinDE00 = Num("reservedMinDE00", config.ReservedMinDE00);
            config.WoodMinDE00 = Num("woodMinDE00", config.WoodMinDE00);

            var wood = Colours(gate["wood"], "wood");
            if (wood.Length > 0) config.Wood = wood;
            var reserved = Colours(gate["reserved"], "reserved");
            if (reserved.Length > 0) config.Reserved = reserved;
            config.RuleMarks = Colours(gate["ruleMarks"], "ruleMarks").Select(m => m.color).ToList();
            config.InfoOnly = Colours(gate["infoOnly"], "infoOnly");

            if (gate["rev6Pending"] is JArray pending)
                config.Rev6Pending = new HashSet<string>(pending.Where(t => t.Type == JTokenType.String).Select(t => (string)t));

            if (gate["exceptions"] is JArray exceptions)
                config.Exceptions = exceptions.OfType<JObject>()
                    .Select(o => new MarkException
                    {
                        Mark = HexOf(o["mark"] ?? o["a"]), Reserved = HexOf(o["reserved"] ?? o["b"]),
                        Why = (string)(o["why"] ?? o["_why"]) ?? "",
                    })
                    .Where(e => e.Mark != null && e.Reserved != null)
                    .ToList();
            return config;
        }

        /// <summary>Hex, hex listesi, {ad: hex} ya da [{hex, name}] → adlı renkler (ad yoksa “önek[i]”). Okunamayan öğe atlanır.</summary>
        static (string name, Color color)[] Colours(JToken tok, string prefix)
        {
            var list = new List<(string, Color)>();
            switch (tok)
            {
                case JValue v when HexOf(v) is string valueHex:
                    list.Add((prefix, Hex(valueHex)));
                    break;
                case JArray a:
                    for (int i = 0; i < a.Count; i++)
                    {
                        string itemHex = HexOf(a[i]);
                        if (itemHex == null) continue;
                        string name = a[i] is JObject item && item["name"] != null ? (string)item["name"] : NameOf(itemHex) ?? prefix + "[" + i + "]";
                        list.Add((name, Hex(itemHex)));
                    }
                    break;
                case JObject map:
                    if (HexOf(map) is string single) { list.Add((prefix, Hex(single))); break; }
                    foreach (var p in map.Properties())
                    {
                        if (p.Name.StartsWith("_")) continue;
                        string propHex = HexOf(p.Value);
                        if (propHex != null) list.Add((p.Name, Hex(propHex)));
                    }
                    break;
            }
            return list.ToArray();
        }

        /// <summary>"#hex" dizgisi ya da {hex: "#…"} → "#RRGGBB"; değilse null.</summary>
        static string HexOf(JToken t)
        {
            string s = t is JObject o ? (o["hex"]?.Type == JTokenType.String ? (string)o["hex"] : null)
                : t?.Type == JTokenType.String ? (string)t : null;
            if (s == null) return null;
            s = s.Trim();
            if (!s.StartsWith("#") || (s.Length != 7 && s.Length != 9)) return null;
            return ColorDE00.TryParseHex(s.Substring(0, 7), out _) ? s.Substring(0, 7).ToUpperInvariant() : null;
        }

        /// <summary>Yedek listedeki adı (rapor okunaklı olsun).</summary>
        static string NameOf(string hex)
        {
            foreach (var (name, color) in FallbackReserved) if (ColorDE00.Hex(color) == hex) return name;
            foreach (var (name, color) in FallbackWood) if (ColorDE00.Hex(color) == hex) return name;
            return null;
        }

        // ---------------------------------------------------------------- ölçüm

        public enum FaceKind { Top, Side, Floor }

        /// <summary>Bir yüzün ölçümü.</summary>
        public sealed class Face
        {
            public string Name;
            public FaceKind Kind;
            public Material Material;
            /// <summary>Yüzün ortalama rengi (sRGB): doku ortalaması × _BaseColor, doğrusal uzayda.</summary>
            public Color Mean;
            public Vector3 Lab;
            public float Chroma => Mathf.Sqrt(Lab.y * Lab.y + Lab.z * Lab.z);
            /// <summary>Desen: dokunun × _BaseColor L* dağılımında %5 ve %95 (dokusuz yüzde ikisi de ortalamanın L*'ı).</summary>
            public float PatternLow, PatternHigh;
            public float Pattern => PatternHigh - PatternLow;
            /// <summary>En yakın ahşap ve ayrılmış renk; uzaklıklar ΔE00.</summary>
            public string NearestWood, NearestReserved;
            public float WoodDeltaE, ReservedDeltaE;
        }

        public static Color Hex(string hex) => ColorDE00.TryParseHex(hex, out var c) ? c : Color.magenta;

        /// <summary>sRGB → CIE Lab (D65, 2°).</summary>
        public static Vector3 Lab(Color srgb)
        {
            var c = srgb.linear;
            double r = c.r, g = c.g, b = c.b;
            double x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047;
            double y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b;
            double z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883;
            double F(double t) => t > 216.0 / 24389 ? System.Math.Pow(t, 1.0 / 3) : (24389.0 / 27 * t + 16) / 116;
            double fx = F(x), fy = F(y), fz = F(z);
            return new Vector3((float)(116 * fy - 16), (float)(500 * (fx - fy)), (float)(200 * (fy - fz)));
        }

        /// <summary>Kapının renk farkı: CIEDE2000 (Rev6 · S23).</summary>
        public static float DeltaE00(Color a, Color b) => (float)ColorDE00.DeltaE00(a, b);

        /// <summary>CIE76 (Lab uzayında Öklid uzaklığı): yalnız bilgi; kapı <see cref="DeltaE00"/> kullanır.</summary>
        public static float DeltaE76(Color a, Color b) => Vector3.Distance(Lab(a), Lab(b));

        /// <summary>Kitin yedi yüzü: üst, batı, güney, dik istifin batısı ve güneyi, kanal tabanı, kuyu.</summary>
        public static Face[] Faces(RaidRoomKit kit) => new[]
        {
            Measure("wallTop", FaceKind.Top, kit.wallTop),
            Measure("wallWest", FaceKind.Side, kit.wallWest),
            Measure("wallSouth", FaceKind.Side, kit.wallSouth),
            Measure("columnWest", FaceKind.Side, kit.columnWest),
            Measure("columnSouth", FaceKind.Side, kit.columnSouth),
            Measure("channelFloor", FaceKind.Floor, kit.channelFloor),
            Measure("wellFloor", FaceKind.Floor, kit.wellFloor),
        };

        public static Face Measure(string name, FaceKind kind, Material m)
        {
            var face = new Face { Name = name, Kind = kind, Material = m };
            if (m == null) return face;
            var tint = (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white).linear;
            var px = Pixels(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") as Texture2D : null);
            double r = 0, g = 0, b = 0;
            var ls = new float[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var lin = ((Color)px[i]).linear;
                r += lin.r; g += lin.g; b += lin.b;
                ls[i] = Lab(new Color(lin.r * tint.r, lin.g * tint.g, lin.b * tint.b).gamma).x;
            }
            int n = px.Length;
            face.Mean = new Color((float)(r / n) * tint.r, (float)(g / n) * tint.g, (float)(b / n) * tint.b).gamma;
            face.Lab = Lab(face.Mean);
            System.Array.Sort(ls);
            face.PatternLow = ls[Mathf.Clamp(Mathf.FloorToInt(0.05f * (n - 1)), 0, n - 1)];
            face.PatternHigh = ls[Mathf.Clamp(Mathf.CeilToInt(0.95f * (n - 1)), 0, n - 1)];
            (face.NearestWood, face.WoodDeltaE) = Nearest(face.Mean, Wood);
            (face.NearestReserved, face.ReservedDeltaE) = Nearest(face.Mean, Reserved);
            return face;
        }

        /// <summary>Renge en yakın küme üyesi ve ΔE00 uzaklığı.</summary>
        public static (string name, float deltaE) Nearest(Color c, (string name, Color color)[] set)
        {
            if (set == null || set.Length == 0) return ("-", float.PositiveInfinity);
            var best = set.Select(s => (s.name, de: DeltaE00(c, s.color))).OrderBy(s => s.de).First();
            return (best.name, best.de);
        }

        /// <summary>Dokunun sRGB pikselleri (PNG dosyasından, içe aktarmanın sıkıştırmasından bağımsız); dokusuz yüzde tek beyaz piksel.</summary>
        public static Color32[] Pixels(Texture2D tex)
        {
            if (tex == null) return new[] { new Color32(255, 255, 255, 255) };
            string path = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("dokunun dosyası yok", path);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!t.LoadImage(File.ReadAllBytes(path))) throw new IOException("doku okunamadı: " + path);
                return t.GetPixels32();
            }
            finally { Object.DestroyImmediate(t); }
        }

        // ---------------------------------------------------------------- kapı

        /// <summary>
        /// Kapı: kitin bütün sınırları. Boş liste: kit geçer. <c>kits.gate.rev6Pending</c>'teki kitte ahşap ve ayrılmış renk uzaklığı
        /// denetlenmez (bkz. <see cref="DistanceFailures"/>); baker bu kitleri yine bağlar.
        /// </summary>
        public static List<string> Check(RaidRoomKit kit, RaidPieceLibrary lib)
        {
            var failures = new List<string>();
            bool distances = !Gate.IsPending(kit.id);
            foreach (var f in Faces(kit)) failures.AddRange(CheckFace(kit.id, f, distances));
            failures.AddRange(CheckRenderers(kit, lib));
            return failures;
        }

        /// <summary>Kitin ahşap ve ayrılmış renk uzaklığı hataları (ΔE00), bekleyen kit olsa da.</summary>
        public static List<string> DistanceFailures(RaidRoomKit kit) =>
            Faces(kit).Where(f => f.Material != null).SelectMany(f => DistanceFailures(kit.id, f)).ToList();

        public static List<string> DistanceFailures(string kitId, Face f)
        {
            var failures = new List<string>();
            string at = kitId + " " + f.Name;
            if (f.WoodDeltaE < WoodDeltaEMin) failures.Add($"{at}: {f.NearestWood} ΔE00 {f.WoodDeltaE:F1} (≥ {WoodDeltaEMin})");
            if (f.ReservedDeltaE < ReservedDeltaEMin) failures.Add($"{at}: {f.NearestReserved} ΔE00 {f.ReservedDeltaE:F1} (≥ {ReservedDeltaEMin})");
            return failures;
        }

        /// <summary>Bir yüzün renk, desen ve malzeme sınırları; <paramref name="distances"/> yanlışsa ahşap ve ayrılmış renk uzaklığı atlanır.</summary>
        public static List<string> CheckFace(string kitId, Face f, bool distances = true)
        {
            var failures = new List<string>();
            string at = kitId + " " + f.Name;
            if (f.Material == null) { failures.Add(at + ": malzeme yok"); return failures; }
            float L = f.Lab.x;
            if (f.Kind == FaceKind.Top && (L < TopLMin || L > TopLMax)) failures.Add($"{at}: L* {L:F1} (üst yüz {TopLMin}–{TopLMax})");
            if (f.Kind == FaceKind.Side && L < SideLMin) failures.Add($"{at}: L* {L:F1} (yan yüz ≥ {SideLMin})");
            if (f.Kind == FaceKind.Floor && L > FloorLMax) failures.Add($"{at}: L* {L:F1} (kanal ≤ {FloorLMax})");
            if (f.Chroma > ChromaMax) failures.Add($"{at}: C* {f.Chroma:F1} (≤ {ChromaMax})");
            if (distances) failures.AddRange(DistanceFailures(kitId, f));
            if (f.Kind != FaceKind.Floor && f.Pattern > PatternDeltaLMax) failures.Add($"{at}: desen ΔL* {f.Pattern:F1} (≤ {PatternDeltaLMax})");
            failures.AddRange(CheckMaterial(at, f.Material, f.Kind == FaceKind.Floor ? WaterSmoothnessMax : SmoothnessMax));
            return failures;
        }

        public static List<string> CheckMaterial(string at, Material m, float smoothnessMax)
        {
            var failures = new List<string>();
            if (m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") failures.Add(at + ": URP Lit değil (" + m.shader?.name + ")");
            if (m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") > smoothnessMax + 1e-4f) failures.Add($"{at}: smoothness {m.GetFloat("_Smoothness"):F2} (≤ {smoothnessMax})");
            if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 1e-4f) failures.Add(at + ": metalik");
            if (m.IsKeywordEnabled("_EMISSION")) failures.Add(at + ": ışıma (_EMISSION) açık");
            if (m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 1e-3f) failures.Add(at + ": ışıma rengi siyah değil");
            return failures;
        }

        /// <summary>Duvar karosu bu kitle her maskede, ayrık ve kayar raf hâlinde en çok 3 etkin renderer (gövde + iki köprü; raf: gövde + çark).</summary>
        public static List<string> CheckRenderers(RaidRoomKit kit, RaidPieceLibrary lib)
        {
            var failures = new List<string>();
            string path = lib != null && lib.wall != null ? AssetDatabase.GetAssetPath(lib.wall) : null;
            if (string.IsNullOrEmpty(path)) { failures.Add(kit.id + ": duvar prefab'ı yok"); return failures; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var skin = root.GetComponent<RaidTileSkin>();
                if (skin == null) { failures.Add(kit.id + ": Wall.prefab'da RaidTileSkin yok"); return failures; }
                for (int mask = 0; mask < 16; mask++)
                    foreach (bool isolated in new[] { false, true })
                        foreach (int axis in new[] { RaidTileMask.AxisNone, RaidTileMask.AxisNS, RaidTileMask.AxisEW })
                        {
                            skin.Apply(mask, isolated, axis, kit);
                            int on = root.GetComponentsInChildren<Renderer>().Count(r => r.enabled);
                            if (on > RendererBudget) failures.Add($"{kit.id}: maske {mask} ayrık {isolated} raf {axis}: {on} renderer (≤ {RendererBudget})");
                        }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return failures;
        }

        /// <summary>Kitin ölçüm özeti: yüz başına L*, C*, en yakın ahşap ve ayrılmış renk (ΔE00), desen ΔL*.</summary>
        public static string Report(RaidRoomKit kit)
        {
            var lines = Faces(kit).Select(f => f.Material == null ? $"  {f.Name}: malzeme yok" :
                $"  {f.Name}: #{ColorUtility.ToHtmlStringRGB(f.Mean)} L* {f.Lab.x:F1} C* {f.Chroma:F1} · {f.NearestWood} ΔE00 {f.WoodDeltaE:F1} · {f.NearestReserved} ΔE00 {f.ReservedDeltaE:F1} · desen ΔL* {f.Pattern:F1}");
            string head = kit.id + (Gate.IsPending(kit.id) ? " (Rev6 bekleyen: ΔE00 uzaklığı Aşama 4/5'te)" : "");
            return head + "\n" + string.Join("\n", lines);
        }
    }
}
