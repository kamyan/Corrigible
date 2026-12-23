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
    /// Ahşap ve ayrılmış renk uzaklığı (ΔE00) Ek5-G3b'den beri bu kapıda <b>bilgidir</b> (<see cref="DistanceFailures"/>, <see cref="Report"/>):
    /// Rev3 yüzleri yalnız <c>Kit_default</c>'ta çizilir ve o kit eski ölçütle bilgidir (Ek5-S38); on iki bölge kitinin görünen yüzeylerini
    /// aşağıdaki Rev9 kapısı ölçer. Bekleyen kit listesi (<c>kits.gate.rev6Pending</c>) kalktı. <see cref="RaidKitTextureBaker"/> kapıdan
    /// (<see cref="Check"/>) geçmeyen kiti kütüphaneye bağlamaz; RaidRoomKitTests aynı kapıyı her kite uygular.
    /// <para><b>Rev9 kapısı</b> (Ek5-G3a; PROMPT_rev6_ek5.md §4.2): on iki bölge kitinin GLB parçalarını ölçer (<see cref="Rev9Surfaces"/>,
    /// <see cref="Rev9Check"/>); eşikler yalnız raid_tokens.json › <c>kits.gate.rev9</c>'ten (<see cref="Rev9"/>, <see cref="ParseRev9"/>),
    /// kodda yedeği yoktur; raporu <see cref="Rev6ColorGate.RunRev9"/> yazar (menü "Corrigible/Rev6/Renk kapısı (Rev9)", Ek5-G3b). Yukarıdaki Rev6
    /// kapısı <c>Kit_default</c>, baker ve eski rapor için durur.</para>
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

        /// <summary>raid_tokens.json › <c>kits.gate</c>: sınırlar, ahşap, ayrılmış renkler ve şart istisnaları.</summary>
        public sealed class Config
        {
            public float TopLMin = DefaultTopLMin, TopLMax = DefaultTopLMax, SideLMin = DefaultSideLMin, FloorLMax = DefaultFloorLMax;
            public float ChromaMax = DefaultChromaMax, WoodMinDE00 = DefaultWoodDeltaEMin, ReservedMinDE00 = DefaultReservedDeltaEMin;
            public (string name, Color color)[] Wood = FallbackWood;
            public (string name, Color color)[] Reserved = FallbackReserved;
            public List<MarkException> Exceptions = FallbackExceptions();
            /// <summary>Ayrılmış renklerin şart işareti olanları (<c>kits.gate.ruleMarks</c>); boşsa tema (rules.family.*.mark).</summary>
            public List<Color> RuleMarks = new List<Color>();
            /// <summary>Yalnız raporlanan renkler (<c>kits.gate.infoOnly</c>); geçer/kalır hesabına girmez.</summary>
            public (string name, Color color)[] InfoOnly = new (string, Color)[0];
            /// <summary>Değerlerin kaynağı: “raid_tokens.json › kits.gate” ya da “yedek (D4)”; eksik alanlar ayrıca yazılır.</summary>
            public string Source = "yedek (D4)";
            public List<string> MissingKeys = new List<string>();
            public bool FromTokens;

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

        static List<MarkException> FallbackExceptions() => new List<MarkException>
        {
            new MarkException { Mark = "#7A44C8", Reserved = "#1A4789", Why = "A ailesi (hareket moru, Ek 1/2) ekip mavisine ΔE00 ≈ 19; C-sart: desen ve glifle ayrılır" },
        };

        /// <summary>Okunan anahtarlar (eksik olanlar <see cref="Config.MissingKeys"/>'e yazılır).</summary>
        static readonly string[] RequiredKeys = { "wood", "reserved", "reservedMinDE00", "woodMinDE00" };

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

        /// <summary>Önbelleği boşaltır (test ya da token düzenlemesinden sonra); Rev9 ayarları, tablosu ve doku ortalamaları da.</summary>
        public static void ReloadGate()
        {
            cached = null;
            cachedRev9 = null;
            cachedTable = null;
            Rev9Means.Clear();
        }

        /// <summary>
        /// Token metninden kapı ayarları. <c>kits.gate</c> biçimi: <c>wood</c> "#hex" ya da hex listesi ya da {ad: "#hex"};
        /// <c>reserved</c>, <c>ruleMarks</c>, <c>infoOnly</c> hex listesi, {ad: "#hex"} ya da [{hex, name}]; sınırlar <c>top.{minL, maxL, maxC},
        /// side.minL, channel.maxL</c> (ya da düz <c>topLMin, topLMax, chromaMax, sideLMin, floorLMax</c>); <c>reservedMinDE00, woodMinDE00</c>;
        /// <c>exceptions</c> [{a, b, _why}] (ya da {mark, reserved, why}). Eksik alan yedekten gelir. <c>rev6Pending</c> okunmaz (Ek5-G3b; tokenda
        /// kaldırma işaretli).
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
        /// Kapı (baker'ın kütüphaneye bağlarken kullandığı denetim): kitin Rev3 yüzlerinde L*, C*, desen ve malzeme sınırları ve duvar karosunun
        /// renderer bütçesi. Boş liste: kit geçer. Ahşap ve ayrılmış renk uzaklığı (ΔE00) bilgidir, burada denetlenmez (<see cref="DistanceFailures"/>;
        /// Ek5-G3b: bekleyen kit listesi kalktı, on iki bölge kitinin görünen yüzeylerini <see cref="Rev9Check"/> ölçer, <c>Kit_default</c> eski
        /// ölçütle bilgi, Ek5-S38).
        /// </summary>
        public static List<string> Check(RaidRoomKit kit, RaidPieceLibrary lib)
        {
            var failures = new List<string>();
            foreach (var f in Faces(kit)) failures.AddRange(CheckFace(kit.id, f, distances: false));
            failures.AddRange(CheckRenderers(kit, lib));
            return failures;
        }

        /// <summary>Kitin ahşap ve ayrılmış renk uzaklığı (ΔE00) eşiğin altındaki yüzleri: bilgi (<see cref="Check"/> bunları saymaz).</summary>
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
            return kit.id + " (ΔE00 uzaklığı bilgi)\n" + string.Join("\n", lines);
        }

        // ================================================================ Rev9 kapısı (Ek5-G3a; PROMPT_rev6_ek5.md §4.2)

        /// <summary>
        /// PROMPT_rev6_ek5.md §4.1 tablosunun makinece okunan hâli (Ek5-C6; Rev9KitColourTableTests de bunu okur): satır başına bir malzeme.
        /// <c>prompt</c> sütunu tablonun satırı; "=NNN" aynı yüzeyin başka parçadaki eşi; "-" tabloda olmayan GLB malzemesi (kümeye girmez).
        /// </summary>
        public const string Rev9TablePath = Rev6Paths.Ek5ReportsDir + "/C/rev9_malzeme.tsv";

        /// <summary>
        /// Ölçünün tanımı (eşik değil; recolor8.js <c>texAvg</c> / <c>albedo</c>): doku 8 × 8 hücreye bölünür; kapının ölçüsü (Ek5-G5, Ek5-S145 (b))
        /// hücre merkezlerindeki 64 noktadır (alfası ≥ 128 olanların sRGB ortalaması × <c>_BaseColor</c>), hücrelerin alan ortalaması (Ek5-G3a'nın ve
        /// C6'nın ölçüsü) bilgi olarak kalır.
        /// </summary>
        public const int Rev9Grid = 8, Rev9AlphaMin = 128;

        /// <summary>Kitlerin dışındaki ortak parçaların sahibi (§4.1 tablosunun "tesis" sütunundaki "ortak").</summary>
        public const string Rev9Common = "ortak";

        /// <summary>Rev9 ayarlarının token yolları: eşikler <c>kits.gate.rev9.*</c>, ana dolgunun bakış yönü <c>camera.eulerDeg</c>. Kodda yedekleri yoktur.</summary>
        public static readonly string[] Rev9Keys =
        {
            "kits.gate.rev9.lMin", "kits.gate.rev9.lMax", "kits.gate.rev9.chromaMax", "kits.gate.rev9.channelLMax", "kits.gate.rev9.floor",
            "kits.gate.rev9.floorMinDE00", "kits.gate.rev9.reserved", "kits.gate.rev9.reservedMinDE00", "kits.gate.rev9.wood",
            "kits.gate.rev9.woodMinDE00", "kits.gate.rev9.exceptions", "camera.eulerDeg",
        };

        /// <summary>Kapı dışı yüzey (<c>kits.gate.rev9.exceptions</c>): kit kimliği ("*" her kit) ve parça etiketi (<see cref="Rev9Surface.Parts"/>;
        /// saydam yüzeyin ayrıca "film" etiketi var). <see cref="Material"/> (<c>material</c>) verilmişse istisna parçanın yalnız o malzemesini
        /// (tek yüzlü kopyada kaynağın adı, <see cref="Rev9SourceName"/>) kapsar: Ek5-S144'ün tasarım rengindeki yüzeyleri (Ek5-G5).
        /// <see cref="TransparentOnly"/> (<c>transparentOnly: true</c>) istisnası parçanın yalnız saydam yüzeylerini kapsar (Ek5-G3a Düzeltmeler 1;
        /// Ek5-G5'ten beri tokenda kullanan yok: film köprüsünün çerçevesi de istisnada, Ek5-S144).</summary>
        public sealed class Rev9Exception
        {
            public string Kit, Part, Material, Why;
            public bool TransparentOnly;
            public bool Matches(string kitId, string part, bool opaque = true, string material = null) =>
                (Kit == "*" || Kit == kitId) && Part == part && !(TransparentOnly && opaque) && (Material == null || Material == material);
        }

        /// <summary>raid_tokens.json › <c>kits.gate.rev9</c>: Rev9 eşikleri, zemin, ayrılmış renkler, ahşap (kit başına) ve kapı dışı yüzeyler.</summary>
        public sealed class Rev9Config
        {
            /// <summary>Büyük yüzeyin L* aralığı (üst ve yan aynı).</summary>
            public float LMin = float.NaN, LMax = float.NaN;
            public float ChromaMax = float.NaN;
            /// <summary>Kanalın ana dolgusu: L* üst sınırı (L* aralığının yerine).</summary>
            public float ChannelLMax = float.NaN;
            /// <summary>Zemin plakası ve ona en az ΔE00.</summary>
            public Color? Floor;
            public float FloorMinDE00 = float.NaN;
            public (string name, Color color)[] Reserved = new (string, Color)[0];
            public float ReservedMinDE00 = float.NaN;
            /// <summary>Ahşap referansı kit başına (yalnız kalasın çıktığı tesis, V7); listede olmayan kitte ahşap denetlenmez.</summary>
            public Dictionary<string, (string name, Color color)[]> Wood = new Dictionary<string, (string, Color)[]>();
            public float WoodMinDE00 = float.NaN;
            public List<Rev9Exception> Exceptions = new List<Rev9Exception>();
            /// <summary>Oyunun baskın kamerası (raid_tokens.json › <c>camera.eulerDeg</c>): ana dolgunun görünen alanı bu yönden ölçülür.</summary>
            public Quaternion? View;
            /// <summary>Değerlerin kaynağı; eksik anahtarlar (token yolu) <see cref="MissingKeys"/>'te (kapı onları <see cref="Rev9ConfigFailures"/> ile kalır sayar).</summary>
            public string Source = "yok";
            public bool FromTokens;
            public List<string> MissingKeys = new List<string>();

            public (string name, Color color)[] WoodFor(string kitId) =>
                kitId != null && Wood.TryGetValue(kitId, out var w) ? w : new (string, Color)[0];

            /// <summary>Yüzeyi kapsayan istisna; <paramref name="opaque"/> yüzeyin saydam olmadığı (varsayılan): yalnız saydamı kapsayan istisna ona uymaz.
            /// <paramref name="material"/> yüzeyin malzemesi (kaynak adı): malzemeye bağlı istisna yalnız onunla eşleşir.</summary>
            public Rev9Exception ExceptionFor(string kitId, string part, bool opaque = true, string material = null) =>
                Exceptions.FirstOrDefault(e => e.Matches(kitId, part, opaque, material));
        }

        static Rev9Config cachedRev9;
        static System.DateTime cachedRev9Stamp;

        /// <summary>Rev9 kapısının ayarları: raid_tokens.json › kits.gate.rev9 (dosya değişince yeniden okunur). Yedek yoktur.</summary>
        public static Rev9Config Rev9
        {
            get
            {
                string path = SadeThemeSetup.RaidTokensPath;
                var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : System.DateTime.MinValue;
                if (cachedRev9 == null || stamp != cachedRev9Stamp)
                {
                    cachedRev9 = File.Exists(path) ? ParseRev9(File.ReadAllText(path)) : MissingRev9(path + " yok");
                    cachedRev9Stamp = stamp;
                }
                return cachedRev9;
            }
        }

        static Rev9Config MissingRev9(string why)
        {
            var cfg = new Rev9Config { Source = why };
            cfg.MissingKeys.AddRange(Rev9Keys);
            return cfg;
        }

        /// <summary>
        /// Token metninden Rev9 ayarları (<c>kits.gate.rev9</c>): sayılar <c>lMin, lMax, chromaMax, channelLMax, floorMinDE00, reservedMinDE00,
        /// woodMinDE00</c>; <c>floor</c> "#hex"; <c>reserved</c> {ad: "#hex"} (ya da hex listesi); <c>wood</c> {kit: ["#hex", …]};
        /// <c>exceptions</c> [{kit, part, material?, why, transparentOnly?}]; ayrıca <c>camera.eulerDeg</c> (ana dolgunun bakış yönü). Eksik ya da okunamayan anahtar
        /// <see cref="Rev9Config.MissingKeys"/>'e yazılır; değer uydurulmaz.
        /// </summary>
        public static Rev9Config ParseRev9(string json)
        {
            JObject root, rev9;
            try
            {
                root = JObject.Parse(json);
                rev9 = ((root["kits"] as JObject)?["gate"] as JObject)?["rev9"] as JObject;
            }
            catch (Newtonsoft.Json.JsonException e) { return MissingRev9("token okunamadı: " + e.Message); }
            if (rev9 == null || (rev9["removed"]?.Type == JTokenType.Boolean && (bool)rev9["removed"]))
                return MissingRev9("raid_tokens.json › kits.gate.rev9 yok");

            var cfg = new Rev9Config { Source = "raid_tokens.json › kits.gate.rev9", FromTokens = true };
            bool IsNum(JToken t) => t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float);
            void Missing(string key) => cfg.MissingKeys.Add("kits.gate.rev9." + key);
            float Num(string key)
            {
                var t = rev9[key];
                if (IsNum(t)) return (float)t;
                Missing(key);
                return float.NaN;
            }
            cfg.LMin = Num("lMin");
            cfg.LMax = Num("lMax");
            cfg.ChromaMax = Num("chromaMax");
            cfg.ChannelLMax = Num("channelLMax");
            string floor = HexOf(rev9["floor"]);
            if (floor != null) cfg.Floor = Hex(floor);
            else Missing("floor");
            cfg.FloorMinDE00 = Num("floorMinDE00");
            if (rev9["reserved"] == null) Missing("reserved");
            else cfg.Reserved = Colours(rev9["reserved"], "reserved");
            cfg.ReservedMinDE00 = Num("reservedMinDE00");
            if (rev9["wood"] is JObject wood)
            {
                foreach (var p in wood.Properties())
                {
                    if (p.Name.StartsWith("_")) continue;
                    var colours = Colours(p.Value, "wood." + p.Name);
                    if (colours.Length > 0) cfg.Wood[p.Name] = colours;
                }
            }
            else Missing("wood");
            cfg.WoodMinDE00 = Num("woodMinDE00");
            if (rev9["exceptions"] is JArray exceptions)
                cfg.Exceptions = exceptions.OfType<JObject>()
                    .Select(o => new Rev9Exception
                    {
                        Kit = (string)o["kit"], Part = (string)o["part"], Why = (string)(o["why"] ?? o["_why"]) ?? "",
                        Material = o["material"]?.Type == JTokenType.String && ((string)o["material"]).Length > 0 ? (string)o["material"] : null,
                        TransparentOnly = o["transparentOnly"]?.Type == JTokenType.Boolean && (bool)o["transparentOnly"],
                    })
                    .Where(e => !string.IsNullOrEmpty(e.Kit) && !string.IsNullOrEmpty(e.Part))
                    .ToList();
            else Missing("exceptions");
            if ((root["camera"] as JObject)?["eulerDeg"] is JArray euler && euler.Count == 3 && euler.All(IsNum))
                cfg.View = Quaternion.Euler((float)euler[0], (float)euler[1], (float)euler[2]);
            else cfg.MissingKeys.Add("camera.eulerDeg");
            return cfg;
        }

        /// <summary>Eksik eşik anahtarlarının hataları: kapı eşiksiz geçmez.</summary>
        public static List<string> Rev9ConfigFailures(Rev9Config cfg) =>
            cfg.MissingKeys.Select(k => "eşik yok: " + k + " (" + cfg.Source + ")").ToList();

        // ---------------------------------------------------------------- Rev9: §4.1 tablosu

        /// <summary>§4.1 tablosunun satırı (<see cref="Rev9TablePath"/>).</summary>
        public sealed class Rev9Row
        {
            /// <summary>PROMPT satırı; <see cref="Twin"/> ise aynı yüzeyin satırı.</summary>
            public int Line;
            /// <summary>Tablodaki yüzeyin başka parçadaki eşi ("=NNN").</summary>
            public bool Twin;
            public string Facility, Part, Surface, Material, Target, State, Question;
            /// <summary>C6'nın aynı yöntemle ölçtüğü kutu rengi (<c>sonra_kutu</c>, "#RRGGBB" ya da "-").</summary>
            public string TableBox;
            /// <summary>C6'nın tasarımın ölçüsüyle (64 nokta) bulduğu renk (<c>sonra_tasarim</c>, "#RRGGBB" ya da "-"): Ek5-G5'ten beri kapının ölçüsü.</summary>
            public string TableDesign;
            public string Label => (Twin ? "=" : ":") + Line + " " + Surface;
        }

        static List<Rev9Row> cachedTable;
        static System.DateTime cachedTableStamp;

        /// <summary>§4.1 tablosu (dosya değişince yeniden okunur); dosya yoksa boş.</summary>
        public static List<Rev9Row> Rev9Table()
        {
            var stamp = File.Exists(Rev9TablePath) ? File.GetLastWriteTimeUtc(Rev9TablePath) : System.DateTime.MinValue;
            if (cachedTable == null || stamp != cachedTableStamp)
            {
                cachedTable = File.Exists(Rev9TablePath) ? ParseRev9Table(File.ReadAllLines(Rev9TablePath)) : new List<Rev9Row>();
                cachedTableStamp = stamp;
            }
            return cachedTable;
        }

        /// <summary>Tablo metni (sekmeyle ayrılmış, başlık satırlı) → satırlar. "-" satırları atlanır; eşin yüzey adı asıl satırınkidir.</summary>
        public static List<Rev9Row> ParseRev9Table(IList<string> lines)
        {
            var rows = new List<Rev9Row>();
            if (lines == null || lines.Count == 0) return rows;
            var head = lines[0].Split('\t').ToList();
            int line = head.IndexOf("prompt"), facility = head.IndexOf("tesis"), part = head.IndexOf("parca"), surface = head.IndexOf("yuzey"),
                material = head.IndexOf("malzeme"), target = head.IndexOf("tablo_sonra"), state = head.IndexOf("durum"), question = head.IndexOf("soru"),
                box = head.IndexOf("sonra_kutu"), design = head.IndexOf("sonra_tasarim");
            if (line < 0 || material < 0) return rows;
            string At(string[] f, int i) => i >= 0 && i < f.Length ? f[i].Trim() : "";
            foreach (var text in lines.Skip(1))
            {
                var f = text.Split('\t');
                string p = At(f, line);
                bool twin = p.StartsWith("=");
                if (!int.TryParse(twin ? p.Substring(1) : p, out int n)) continue;
                rows.Add(new Rev9Row
                {
                    Line = n, Twin = twin, Facility = At(f, facility), Part = At(f, part), Surface = At(f, surface), Material = At(f, material),
                    Target = At(f, target), State = At(f, state), Question = At(f, question), TableBox = At(f, box), TableDesign = At(f, design),
                });
            }
            foreach (var twin in rows.Where(r => r.Twin))
            {
                var main = rows.FirstOrDefault(r => !r.Twin && r.Line == twin.Line);
                if (main != null) { twin.Surface = main.Surface; twin.Target = main.Target; }
            }
            return rows;
        }

        // ---------------------------------------------------------------- Rev9: ölçüm

        static readonly Dictionary<string, (Vector3? box, Vector3? point)> Rev9Means = new Dictionary<string, (Vector3?, Vector3?)>();

        /// <summary>
        /// Dokunun iki ortalaması (sRGB, 0–1), dosyadan (içe aktarmanın sıkıştırması karışmaz). <b>Kutu</b> (bilgi; Ek5-G3a'nın ve C6'nın ölçüsü):
        /// 8 × 8 hücrenin alan ortalaması, alfası ≥ 128 olan hücrelerin ortalaması. <b>Nokta</b> (kapının ölçüsü, Ek5-G5, Ek5-S145 (b); Ek5-V122): hücre
        /// merkezinde iki doğrusal örnek, recolor8.js <c>texAvg</c>'in süzgeçsiz 8 × 8 çizimi (64 nokta). Opak hücresi kalmayan ölçü boştur; dokusuz
        /// malzemede ikisi de beyaz.
        /// </summary>
        public static (Vector3? box, Vector3? point) Rev9TextureMean(Texture map)
        {
            if (map == null) return (Vector3.one, Vector3.one);
            string path = AssetDatabase.GetAssetPath(map);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("dokunun dosyası yok: " + map.name, path);
            if (Rev9Means.TryGetValue(path, out var known)) return known;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) throw new IOException("doku okunamadı: " + path);
                int w = tex.width, h = tex.height;
                var px = tex.GetPixels32();
                Vector4 At(int x, int y)
                {
                    var c = px[(h - 1 - Mathf.Clamp(y, 0, h - 1)) * w + Mathf.Clamp(x, 0, w - 1)];
                    return new Vector4(c.r, c.g, c.b, c.a);
                }
                Vector3 boxSum = Vector3.zero, pointSum = Vector3.zero;
                int boxCount = 0, pointCount = 0;
                for (int j = 0; j < Rev9Grid; j++)
                    for (int i = 0; i < Rev9Grid; i++)
                    {
                        float x0 = i * w / (float)Rev9Grid, x1 = (i + 1) * w / (float)Rev9Grid, y0 = j * h / (float)Rev9Grid, y1 = (j + 1) * h / (float)Rev9Grid;
                        float weight = 0;
                        var cell = Vector4.zero;
                        for (int y = Mathf.FloorToInt(y0); y < y1; y++)
                            for (int x = Mathf.FloorToInt(x0); x < x1; x++)
                            {
                                float k = (Mathf.Min(x + 1, x1) - Mathf.Max(x, x0)) * (Mathf.Min(y + 1, y1) - Mathf.Max(y, y0));
                                cell += At(x, y) * k;
                                weight += k;
                            }
                        cell /= weight;
                        if (cell.w >= Rev9AlphaMin) { boxSum += (Vector3)cell; boxCount++; }

                        float sx = (i + .5f) * w / Rev9Grid - .5f, sy = (j + .5f) * h / Rev9Grid - .5f;
                        int ix = Mathf.FloorToInt(sx), iy = Mathf.FloorToInt(sy);
                        var s = Vector4.Lerp(Vector4.Lerp(At(ix, iy), At(ix + 1, iy), sx - ix), Vector4.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), sx - ix), sy - iy);
                        if (s.w >= Rev9AlphaMin) { pointSum += (Vector3)s; pointCount++; }
                    }
                var result = (boxCount == 0 ? (Vector3?)null : boxSum / boxCount / 255f, pointCount == 0 ? (Vector3?)null : pointSum / pointCount / 255f);
                Rev9Means[path] = result;
                return result;
            }
            finally { Object.DestroyImmediate(tex); }
        }

        /// <summary>Malzemenin Rev9 rengi (sRGB): <c>_BaseColor</c> × doku ortalaması, iki ölçüde (<see cref="Rev9TextureMean"/>).</summary>
        public static (Color? box, Color? point) Rev9Mean(Material m)
        {
            var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            var (box, point) = Rev9TextureMean(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null);
            Color? Times(Vector3? k) => k == null ? (Color?)null : new Color(c.r * k.Value.x, c.g * k.Value.y, c.b * k.Value.z, 1);
            return (Times(box), Times(point));
        }

        /// <summary>Saydam olmayan malzeme (URP <c>_Surface</c> 0).</summary>
        public static bool Rev9Opaque(Material m) => !(m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f);

        /// <summary>Işıyan malzeme: <c>_EMISSION</c> açık ve ışıma rengi siyah değil.</summary>
        public static bool Rev9Emissive(Material m) =>
            m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 1e-3f;

        /// <summary>Tek yüzlü pus kopyası (<c>e5_X_tek_yuz</c>, Ek5-G2b) kaynağının (<c>e5b_X</c>) yüzeyidir; öteki malzemede adın kendisi.</summary>
        public static string Rev9SourceName(Material m)
        {
            string n = m != null ? m.name : "";
            const string Copy = "e5_", Single = "_tek_yuz";
            return n.StartsWith(Copy) && n.EndsWith(Single) && n.Length > Copy.Length + Single.Length
                ? "e5b_" + n.Substring(Copy.Length, n.Length - Copy.Length - Single.Length) : n;
        }

        // ---------------------------------------------------------------- Rev9: yüzey kümesi

        /// <summary>Yüzeyin ölçütü: büyük yüzey (L* aralığı) ya da kanalın tabanı (L* üst sınırı; token: "channelLMax kanal tabanı").</summary>
        public enum Rev9Role { Wall, Channel }

        /// <summary>Kapının bir yüzeyi: bir kitte (ya da ortak parçalarda) bir malzeme ve rolü.</summary>
        public sealed class Rev9Surface
        {
            /// <summary>Kit kimliği ya da <see cref="Rev9Common"/>.</summary>
            public string Kit;
            public Rev9Role Role;
            public Material Material;
            /// <summary>Yüzeyi kümeye sokan parçalar: wall, isolated, bridge, pair, rubble, civil, channel, logs, cooling, pallet.</summary>
            public List<string> Parts = new List<string>();
            /// <summary>Ana dolgu olduğu parçalar (parça başına görünen alanı en büyük opak, ışımasız, ölçülebilir malzeme; kanalda taban).</summary>
            public List<string> FillParts = new List<string>();
            /// <summary>Kare başına renk bloğunun malzemesi mi (Ek5-I3; <see cref="RaidRoomKit.tilePalette"/>).</summary>
            public bool Palette;
            /// <summary>Parçalarda kameradan görünen toplam alanı (birim², <see cref="Rev9Piece.VisibleAreas"/>).</summary>
            public double Area;
            /// <summary>§4.1 satırı (tek yüzlü kopyada kaynağınki); tablo yüzeyi değilse null.</summary>
            public Rev9Row Row;
            public bool Opaque, Emissive;
            /// <summary>Kapının ölçüsü (tasarımın 64 noktası, sRGB; Ek5-S145 (b)); opak hücresi yoksa null.</summary>
            public Color? Mean;
            /// <summary>Hücrelerin alan ortalaması (kutu, sRGB; bilgi: Ek5-G3a'nın ve C6'nın ölçüsü).</summary>
            public Color? BoxMean;
            public ColorDE00.Lab Lab;
            public double FloorDE00 = double.PositiveInfinity, ReservedDE00 = double.PositiveInfinity, WoodDE00 = double.PositiveInfinity;
            public string NearestReserved = "-", NearestWood = "-";
            /// <summary>Kapı dışıysa nedeni: istisna (token), saydam ya da opak hücre yok.</summary>
            public string Excluded;
            public Rev9Exception Exception;
            public List<string> Failures = new List<string>();
            /// <summary>Aynı eşikler kutu ölçüsüyle (<see cref="BoxMean"/>; bilgi, kapıyı bağlamaz).</summary>
            public List<string> BoxFailures = new List<string>();

            public bool MainFill => FillParts.Count > 0;
            public bool Table => Row != null;
            public bool Gated => Excluded == null;
            public string Name => Row != null ? Row.Label : Role == Rev9Role.Channel ? "kanal tabanı" : MainFill ? "ana dolgu" : Palette ? "kare rengi" : "-";
            public string Verdict => Excluded != null ? "kapı dışı: " + Excluded : Failures.Count == 0 ? "geçer" : "KALIR: " + string.Join("; ", Failures);
            public string BoxVerdict => Excluded != null || BoxMean == null ? "-" : BoxFailures.Count == 0 ? "geçer" : "kalır: " + string.Join("; ", BoxFailures);
        }

        /// <summary>Kitin tesisi (YZ adı; §4.1 tablosunun "tesis" sütunu).</summary>
        public static string Rev9Facility(string kitId) => Corrigible.Core.GameData.Regions.FirstOrDefault(r => r.Id == kitId)?.Ai;

        /// <summary>
        /// Kitlerin dışındaki parçalar (§4.1'in ortak ve kural satırları): soğutma ünitesi (kütüphanenin <c>cooling</c>'i), kereste yığını
        /// (<c>logs</c>), koli paleti (oyunda bağlı değil, yalnız kit sayfası; Ek4-V196). Sahibi tablodan (<see cref="Rev9Owner"/>).
        /// </summary>
        public static List<(string part, GameObject prefab)> Rev9SharedParts(RaidPieceLibrary lib)
        {
            var list = new List<(string, GameObject)>();
            if (lib != null && lib.cooling != null) list.Add(("cooling", lib.cooling.gameObject));
            if (lib != null && lib.logs != null) list.Add(("logs", lib.logs.gameObject));
            var pallet = AssetDatabase.LoadAssetAtPath<GameObject>(Rev6Ek4MenuGlb.BaskinSet.VariantPath("ortak/koli_paleti"));
            if (pallet != null) list.Add(("pallet", pallet));
            return list;
        }

        /// <summary>Ortak parçanın sahibi: malzemelerinin tablodaki tesisi (HEADWATER'ın tomruk yığını) ya da <see cref="Rev9Common"/>; tabloda yoksa null.</summary>
        public static string Rev9Owner(GameObject prefab)
        {
            var rows = Rev9Table();
            foreach (var m in Rev9Piece.FromPrefab(prefab).Materials.OrderBy(m => m.name, System.StringComparer.Ordinal))
            {
                var row = rows.FirstOrDefault(r => r.Material == Rev9SourceName(m));
                if (row != null) return row.Facility;
            }
            return null;
        }

        /// <summary>
        /// Kitin Rev9 yüzey kümesi (Ek5-S37 (a)): §4.1 tablosunun yüzeyleri + parça başına alanı en büyük opak, ışımasız, ölçülebilir malzeme
        /// ("ana dolgu"; alan oyunun kamerasından görünen alandır, <see cref="Rev9Piece.VisibleAreas"/>: koyu çerçeve, kaide ve vida böylece
        /// dışarıda kalır, YER-4 (a)). Parçalar: <c>wallModel</c>, <c>isolatedModel</c>, <c>bridgeModel</c>, <c>pairModel</c>, <c>wallRubble</c>; sivil sunucudan
        /// yalnız tablo satırı (EDDY kiosku; PROMPT §4.1 "Değişmeyenler: sivil sunucu"); tablonun bu tesise verdiği ortak parça (kereste); kanalın
        /// (<c>channelMaterials</c>, 3 karelik ağ) yalnız tabanı (<see cref="Rev9Piece.ChannelFloor"/>), kanal ölçütünde. Kapılar ölçülmez
        /// (§4.1 "Değişmeyenler"). Kare başına renk bloğu olan kitte (<see cref="RaidRoomKit.tilePalette"/>; Ek5-I3) bloğun her malzemesi
        /// ölçülür; kapıyı her renkte ana dolgu yuvası (konteynerin çatısı, bavulun gövdesi) bağlar. Tek yüzlü pus
        /// kopyası (<c>e5_*_tek_yuz</c>) kaynağının tablo satırını taşır. Her yüzey ölçülür ve eşiklerle denetlenir (<see cref="Rev9Failures"/>).
        /// Duvar hasarı (23 Aralık 2026, SonSalter_DuvarHasari §4): düz duvarın ve ayrık bloğun hasarlısı ve yıkığı da parçadır (<c>wallDamaged</c>,
        /// <c>wallBroken</c>, <c>isolatedDamaged</c>, <c>isolatedBroken</c>); kare başına renk yuvaları sağlam duvarın kendi renkleriyle ölçülür
        /// (<see cref="Rev9StatePiece"/>; öbür renkler bloğun yüzeyleri).
        /// </summary>
        public static List<Rev9Surface> Rev9Surfaces(RaidRoomKit kit, RaidPieceLibrary lib, Rev9Config cfg = null)
        {
            var parts = new List<(string part, Rev9Role role, bool fill, Rev9Piece piece)>
            {
                ("wall", Rev9Role.Wall, true, Rev9Piece.FromModel(kit.wallModel)),
                ("isolated", Rev9Role.Wall, true, Rev9Piece.FromModel(kit.isolatedModel)),
                ("bridge", Rev9Role.Wall, true, Rev9Piece.FromModel(kit.bridgeModel)),
                ("pair", Rev9Role.Wall, true, Rev9Piece.FromModel(kit.pairModel)),
            };
            foreach (var (part, model) in new[] { ("wallDamaged", kit.wallDamaged), ("wallBroken", kit.wallBroken), ("isolatedDamaged", kit.isolatedDamaged), ("isolatedBroken", kit.isolatedBroken) })
                if (model != null && model.mesh != null) parts.Add((part, Rev9Role.Wall, true, Rev9StatePiece(kit, model)));
            if (kit.wallRubble != null) parts.Add(("rubble", Rev9Role.Wall, true, Rev9Piece.FromPrefab(kit.wallRubble)));
            if (kit.civilianModel != null) parts.Add(("civil", Rev9Role.Wall, false, Rev9Piece.FromPrefab(kit.civilianModel.gameObject)));
            // Ek5-H2 (Ek5-S162 a): kitin kopya dolabı sivil sunucu gibi (yalnız tablonun yüzeyleri)
            if (kit.spawnerModel != null) parts.Add(("spawner", Rev9Role.Wall, false, Rev9Piece.FromPrefab(kit.spawnerModel.gameObject)));
            string facility = Rev9Facility(kit.id);
            foreach (var (part, prefab) in Rev9SharedParts(lib))
                if (facility != null && Rev9Owner(prefab) == facility) parts.Add((part, Rev9Role.Wall, true, Rev9Piece.FromPrefab(prefab)));
            parts.Add(("channel", Rev9Role.Channel, true, Rev9Piece.FromChannel(kit)));
            return Collect(kit.id, parts, cfg ?? Rev9, kit);
        }

        /// <summary>
        /// Hasarlı ya da yıkık modelin ölçülen parçası: kare başına renk yuvaları (<see cref="RaidModelMesh.paletteSlots"/>) oyunda hep boyanır,
        /// modelin kendi yuva malzemesi çizilmez; yuva sağlam duvarın o parçadaki malzemesiyle (seçim modelin rengine denk gelen kare) ölçülür.
        /// </summary>
        public static Rev9Piece Rev9StatePiece(RaidRoomKit kit, RaidModelMesh model)
        {
            var slots = model.paletteSlots;
            var palette = kit.tilePalette;
            if (slots == null || slots.Length == 0 || palette == null || palette.Empty || kit.wallModel?.mesh == null) return Rev9Piece.FromModel(model);
            var mats = (Material[])model.materials.Clone();
            for (int s = 0; s < slots.Length && s < mats.Length; s++)
            {
                if (slots[s] < 0) continue;
                int i = slots[s] / 4, p = slots[s] % 4;
                var subs = i < palette.items.Length ? palette.items[i].subMeshes : null;
                if (subs != null && p < subs.Length && subs[p] >= 0 && subs[p] < kit.wallModel.materials.Length) mats[s] = kit.wallModel.materials[subs[p]];
            }
            return Rev9Piece.FromMesh(model.mesh, mats);
        }

        /// <summary>Kitlere ait olmayan ortak parçaların yüzeyleri (soğutma ünitesi, koli paleti), <see cref="Rev9Common"/> adıyla.</summary>
        public static List<Rev9Surface> Rev9CommonSurfaces(RaidPieceLibrary lib, Rev9Config cfg = null)
        {
            var parts = Rev9SharedParts(lib).Where(p => Rev9Owner(p.prefab) == Rev9Common)
                .Select(p => (p.part, Rev9Role.Wall, true, Rev9Piece.FromPrefab(p.prefab))).ToList();
            return Collect(Rev9Common, parts, cfg ?? Rev9);
        }

        static List<Rev9Surface> Collect(string kitId, List<(string part, Rev9Role role, bool fill, Rev9Piece piece)> parts, Rev9Config cfg,
            RaidRoomKit paletteKit = null)
        {
            var rows = Rev9Table().GroupBy(r => r.Material).ToDictionary(g => g.Key, g => g.OrderBy(r => r.Twin).First());
            var surfaces = new Dictionary<(Material, Rev9Role), Rev9Surface>();
            var order = new List<Rev9Surface>();
            Rev9Surface Get(Material m, Rev9Role role)
            {
                if (surfaces.TryGetValue((m, role), out var s)) return s;
                s = new Rev9Surface { Kit = kitId, Role = role, Material = m };
                surfaces[(m, role)] = s;
                order.Add(s);
                return s;
            }
            void Join(Rev9Surface s, string part, double area)
            {
                if (s.Parts.Contains(part)) return;
                s.Parts.Add(part);
                s.Area += area;
            }

            foreach (var (part, role, fill, piece) in parts)
            {
                // Bakış yönü yoksa görünen alan ölçülemez: ana dolgu seçilmez (eksik anahtar Rev9ConfigFailures'ta kalır)
                var areas = cfg.View != null ? piece.VisibleAreas(cfg.View.Value) : new Dictionary<Material, double>();
                double Area(Material m) => areas.TryGetValue(m, out var a) ? a : 0;
                bool Eligible(Material m) => Rev9Opaque(m) && !Rev9Emissive(m) && Rev9Mean(m).point != null;
                Material main = fill && role == Rev9Role.Channel ? piece.ChannelFloor(Eligible) : null;
                double best = main != null ? Area(main) : 0;
                foreach (var m in piece.Materials.OrderBy(m => m.name, System.StringComparer.Ordinal))
                {
                    if (fill && role == Rev9Role.Wall && Area(m) > best && Eligible(m)) { best = Area(m); main = m; }
                    if (role == Rev9Role.Wall && rows.TryGetValue(Rev9SourceName(m), out var row))
                    {
                        var s = Get(m, role);
                        s.Row = row;
                        Join(s, part, Area(m));
                    }
                }
                if (main == null) continue;
                var fillSurface = Get(main, role);
                Join(fillSurface, part, best);
                fillSurface.FillParts.Add(part);
            }

            // Ek5-I3: kare başına renk bloğunun bütün malzemeleri düz duvarın yüzeyi (model yalnız bir karenin renklerini taşır). Ana dolgu kuralı
            // (Ek5-S37 (a)) yuvaya uygulanır: görünen alanı en büyük yuva (konteynerin çatısı, bavulun gövdesi) her renkte kapıyı bağlar; öteki
            // yuvalar ölçülür, eşik dışında kalanları kapı dışı nedeninde yazılır (Ek5-S181)
            var measuredOnly = new List<Rev9Surface>();
            var palette = paletteKit != null ? paletteKit.tilePalette : null;
            if (palette != null && !palette.Empty)
            {
                var areas = cfg.View != null ? Rev9Piece.FromModel(paletteKit.wallModel).VisibleAreas(cfg.View.Value) : new Dictionary<Material, double>();
                double SlotArea(int slot) => palette.items.Select(i => paletteKit.wallModel.materials[i.subMeshes[slot]]).Distinct().Sum(m => areas.TryGetValue(m, out var a) ? a : 0);
                int slots = palette.items[0].subMeshes.Length, mainSlot = Enumerable.Range(0, slots).OrderByDescending(SlotArea).First();
                foreach (var colour in palette.colours)
                    for (int slot = 0; slot < slots; slot++)
                    {
                        var s = Get(colour.materials[slot], Rev9Role.Wall);
                        s.Palette = true;
                        if (s.Row == null && rows.TryGetValue(Rev9SourceName(s.Material), out var row)) s.Row = row;
                        Join(s, "wall", 0);
                        if (slot != mainSlot && !s.Table && !s.MainFill) measuredOnly.Add(s);
                    }
            }

            foreach (var s in order) Measure(s, cfg);
            foreach (var s in measuredOnly.Where(s => s.Gated))
            {
                s.Excluded = "ana dolgu değil (Ek5-S37 (a))" + (s.Failures.Count > 0 ? "; eşik dışında (Ek5-S181): " + string.Join("; ", s.Failures) : "");
                s.Failures = new List<string>();
                s.BoxFailures = new List<string>();
            }
            return order;
        }

        static void Measure(Rev9Surface s, Rev9Config cfg)
        {
            var m = s.Material;
            s.Opaque = Rev9Opaque(m);
            s.Emissive = Rev9Emissive(m);
            (s.BoxMean, s.Mean) = Rev9Mean(m);
            if (s.Mean != null)
            {
                var c = s.Mean.Value;
                s.Lab = ColorDE00.FromColor(c);
                if (cfg.Floor != null) s.FloorDE00 = ColorDE00.DeltaE00(c, cfg.Floor.Value);
                (s.NearestReserved, s.ReservedDE00) = Rev6ColorGate.Nearest(c, cfg.Reserved);
                (s.NearestWood, s.WoodDE00) = Rev6ColorGate.Nearest(c, cfg.WoodFor(s.Kit));
            }
            // Kapı dışı: her parçası istisnada olan yüzey (yalnız saydamı kapsayan istisna opak yüzeye, malzemeye bağlı istisna parçanın öteki
            // malzemelerine uymaz);
            // saydam yüzey ("film" etiketi); opak hücresi kalmayan doku (tel ağ)
            string source = Rev9SourceName(m);
            var exceptions = s.Parts.Select(p => cfg.ExceptionFor(s.Kit, p, s.Opaque, source)).ToList();
            if (exceptions.Count > 0 && exceptions.All(e => e != null)) s.Exception = exceptions[0];
            else if (!s.Opaque) s.Exception = cfg.ExceptionFor(s.Kit, "film", opaque: false, material: source);
            if (s.Exception != null)
                s.Excluded = (s.Opaque ? "" : "saydam; ") + "istisna (" + s.Exception.Kit + " · " + s.Exception.Part + "): " + s.Exception.Why;
            else if (!s.Opaque) s.Excluded = "saydam";
            else if (s.Mean == null) s.Excluded = "opak hücre yok (ağ)";
            s.Failures = Rev9Failures(s, cfg);
            s.BoxFailures = s.Excluded != null || s.BoxMean == null ? new List<string>() : Rev9ColourFailures(s.Kit, s.BoxMean.Value, s.Role, cfg);
        }

        /// <summary>Yüzeyin eşik hataları; kapı dışı yüzeyde boş.</summary>
        public static List<string> Rev9Failures(Rev9Surface s, Rev9Config cfg) =>
            s.Excluded != null || s.Mean == null ? new List<string>() : Rev9ColourFailures(s.Kit, s.Mean.Value, s.Role, cfg);

        /// <summary>
        /// Bir rengin Rev9 hataları: büyük yüzeyde L* <c>lMin</c>–<c>lMax</c>, kanalda L* ≤ <c>channelLMax</c>; C* ≤ <c>chromaMax</c>; zemine ΔE00 ≥
        /// <c>floorMinDE00</c>; en yakın ayrılmış renge ΔE00 ≥ <c>reservedMinDE00</c>; kitin ahşabı varsa (<c>wood.&lt;kit&gt;</c>) ona ΔE00 ≥
        /// <c>woodMinDE00</c>. Eksik eşik denetlenmez; onu <see cref="Rev9ConfigFailures"/> kalır sayar.
        /// </summary>
        public static List<string> Rev9ColourFailures(string kitId, Color c, Rev9Role role, Rev9Config cfg)
        {
            var failures = new List<string>();
            var lab = ColorDE00.FromColor(c);
            double L = lab.L, C = lab.Chroma;
            if (role == Rev9Role.Channel) { if (L > cfg.ChannelLMax) failures.Add($"L* {L:F1} (kanal ≤ {cfg.ChannelLMax})"); }
            else if (L < cfg.LMin || L > cfg.LMax) failures.Add($"L* {L:F1} ({cfg.LMin}–{cfg.LMax})");
            if (C > cfg.ChromaMax) failures.Add($"C* {C:F1} (≤ {cfg.ChromaMax})");
            if (cfg.Floor != null)
            {
                double floor = ColorDE00.DeltaE00(c, cfg.Floor.Value);
                if (floor < cfg.FloorMinDE00) failures.Add($"zemine {ColorDE00.Hex(cfg.Floor.Value)} ΔE00 {floor:F1} (≥ {cfg.FloorMinDE00})");
            }
            var (rn, rd) = Rev6ColorGate.Nearest(c, cfg.Reserved);
            if (rd < cfg.ReservedMinDE00) failures.Add($"ayrılmış {rn} ΔE00 {rd:F1} (≥ {cfg.ReservedMinDE00})");
            var (wn, wd) = Rev6ColorGate.Nearest(c, cfg.WoodFor(kitId));
            if (wd < cfg.WoodMinDE00) failures.Add($"ahşap {wn} ΔE00 {wd:F1} (≥ {cfg.WoodMinDE00})");
            return failures;
        }

        /// <summary>Rev9 kapısı: eksik eşikler ve kitin kapıdan geçmeyen yüzeyleri. Boş liste: kit geçer. Renk değiştirmez.</summary>
        public static List<string> Rev9Check(RaidRoomKit kit, RaidPieceLibrary lib, Rev9Config cfg = null)
        {
            cfg = cfg ?? Rev9;
            var failures = Rev9ConfigFailures(cfg);
            foreach (var s in Rev9Surfaces(kit, lib, cfg))
                failures.AddRange(s.Failures.Select(f => $"{kit.id} {string.Join("+", s.Parts)} {s.Material.name} ({s.Name}): {f}"));
            return failures;
        }

        /// <summary>
        /// Ölçüm tablosunun satırları (markdown): kit, parça (* ana dolgu ya da kanal tabanı), yüzey, malzeme, kapının rengi (64 nokta), L*, C*,
        /// zemine ΔE00, en yakın ayrılmış renk, ahşap, sonuç; son sütun aynı eşikler kutu ölçüsüyle (bilgi; Ek5-G3a'nın ölçüsü).
        /// </summary>
        public static List<string> Rev9Report(IEnumerable<Rev9Surface> surfaces)
        {
            var lines = new List<string>
            {
                "| kit | parça | yüzey | malzeme | renk (64 nokta) | L* | C* | zemine ΔE00 | en yakın ayrılmış · ΔE00 | ahşap ΔE00 | sonuç | kutu ölçüsüyle (bilgi) |",
                "|---|---|---|---|---|---:|---:|---:|---|---:|---|---|",
            };
            string F(double v) => double.IsInfinity(v) ? "-" : v.ToString("F1");
            foreach (var s in surfaces)
            {
                string parts = string.Join(", ", s.Parts.Select(p => s.FillParts.Contains(p) ? p + "*" : p)) + (s.Role == Rev9Role.Channel ? " (kanal)" : "");
                string hex = s.Mean != null ? ColorDE00.Hex(s.Mean.Value) : "-";
                string L = s.Mean != null ? s.Lab.L.ToString("F1") : "-", C = s.Mean != null ? s.Lab.Chroma.ToString("F1") : "-";
                string box = s.BoxMean != null ? ColorDE00.Hex(s.BoxMean.Value) + " " + s.BoxVerdict : "-";
                lines.Add($"| {s.Kit} | {parts} | {s.Name} | {s.Material.name} | {hex} | {L} | {C} | {F(s.FloorDE00)} | {s.NearestReserved} · {F(s.ReservedDE00)} | {F(s.WoodDE00)} | {s.Verdict} | {box} |");
            }
            return lines;
        }

        // ---------------------------------------------------------------- Rev9: görünen alan

        /// <summary>Görünen alanın çözünürlüğü: parçanın izdüşümünün uzun kenarı bu kadar piksele çizilir (yöntem, eşik değil).</summary>
        public const int Rev9ViewPixels = 384;

        /// <summary>
        /// Bir kit parçasının üçgenleri, parçanın kendi uzayında ve malzemesiyle (oyunda parça döndürülmeden durur; Ek5-G3a). Ana dolguyu
        /// seçmek için <see cref="VisibleAreas"/>: oyunun baskın kamerasından dik izdüşüm, derinlik sınaması ve malzemenin yüz ayıklaması
        /// (<c>_Cull</c>) ile malzeme başına görünen alan. Kutunun altı, gövdenin örttüğü kaide ve ince çerçeve böylece küçük kalır.
        /// </summary>
        public sealed class Rev9Piece
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<(int a, int b, int c, int material)> triangles = new List<(int, int, int, int)>();
            readonly List<Material> materials = new List<Material>();
            /// <summary>Örten zemin: sayılmayan, yalnız arkasını gizleyen üçgenler (kanalın çevresindeki pafta).</summary>
            readonly List<(Vector3 a, Vector3 b, Vector3 c)> occluders = new List<(Vector3, Vector3, Vector3)>();

            /// <summary>Parçanın bütün malzemeleri (üçgeni olan).</summary>
            public IReadOnlyList<Material> Materials => materials;

            public static Rev9Piece FromModel(RaidModelMesh model)
            {
                var piece = new Rev9Piece();
                if (model != null) piece.Add(model.mesh, model.materials, Matrix4x4.identity);
                return piece;
            }

            /// <summary>Ağ, verilen malzemelerle (alt ağ sırasıyla).</summary>
            public static Rev9Piece FromMesh(Mesh mesh, Material[] materials)
            {
                var piece = new Rev9Piece();
                piece.Add(mesh, materials, Matrix4x4.identity);
                return piece;
            }

            /// <summary>Prefabın görünen (etkin) renderer'ları, kökün uzayında.</summary>
            public static Rev9Piece FromPrefab(GameObject root)
            {
                var piece = new Rev9Piece();
                if (root == null) return piece;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || !ActiveUnder(r.transform, root.transform)) continue;
                    Mesh mesh = null;
                    if (r is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
                    else
                    {
                        var filter = r.GetComponent<MeshFilter>();
                        if (filter != null) mesh = filter.sharedMesh;
                    }
                    piece.Add(mesh, r.sharedMaterials, root.transform.worldToLocalMatrix * r.transform.localToWorldMatrix);
                }
                return piece;
            }

            /// <summary>
            /// Kitin kanalı (3 karelik ağ, <see cref="RaidChannelMesh.Build"/>; yuva = <c>channelMaterials</c> dizini). Malzemeler eksikse boş.
            /// Kanal zemine gömülüdür (oluk y &lt; 0): çevresindeki pafta (y = 0, kanalın 3 × 1 karelik izi dışında) örten zemin olarak eklenir,
            /// gömülü dış duvarlar görünen alana sayılmaz. Ağlar <see cref="RaidChannelMesh"/>'in önbelleğindendir (biçim ve boy başına bir çift,
            /// tahtanın kanallarıyla ortak; tekrar çağrı yeni ağ üretmez): <see cref="Add"/> köşe ve üçgenleri kopyalar, ağlar burada yok edilmez.
            /// </summary>
            public static Rev9Piece FromChannel(RaidRoomKit kit)
            {
                var piece = new Rev9Piece();
                var mats = kit.channelMaterials;
                if (mats == null || mats.Length < RaidChannelMesh.SlotCount(kit.channelStyle) || mats.Any(m => m == null)) return piece;
                // İki parça ayrık üçgenlerdir (gölge atan ve atmayan; RaidChannelMesh.Group.Join): ikisi de çizilir
                foreach (var part in RaidChannelMesh.Build(kit.channelStyle, ChannelLength))
                    piece.Add(part.Mesh, part.Slots.Select(i => mats[i]).ToArray(), Matrix4x4.identity);
                piece.AddFloor(new Rect(-ChannelLength / 2f, -0.5f, ChannelLength, 1), 0);
                return piece;
            }

            /// <summary>Ölçülen kanalın boyu (kare): GLB'nin <c>kanal_3kare</c>'si, RaidChannelMesh'in kâhini.</summary>
            public const int ChannelLength = 3;

            /// <summary>Tabanın "yukarı bakan" yüzü: birim normalin düşey bileşeni en az bu kadar (yöntem, eşik değil).</summary>
            public const float FloorUp = 0.9f;

            /// <summary>
            /// Kanalın tabanı (token: "channelLMax kanal tabanı"; Rev6'nın <c>channelFloor</c>'u): oluğun içinde (üç köşesi y &lt; 0) yukarı bakan
            /// yüzeyi en geniş, <paramref name="eligible"/> malzeme. Görünürlüğe bakılmaz: kablo ve tava altında kalan taban da tabandır. Yoksa null.
            /// </summary>
            public Material ChannelFloor(System.Func<Material, bool> eligible)
            {
                var areas = new double[materials.Count];
                foreach (var (ia, ib, ic, id) in triangles)
                {
                    Vector3 a = points[ia], b = points[ib], c = points[ic];
                    if (a.y >= -1e-3f || b.y >= -1e-3f || c.y >= -1e-3f) continue;
                    var n = Vector3.Cross(b - a, c - a);
                    float len = n.magnitude;
                    if (len < 1e-9f || n.y < FloorUp * len) continue;
                    areas[id] += 0.5 * len;
                }
                Material floor = null;
                double best = 0;
                for (int i = 0; i < materials.Count; i++)
                    if (areas[i] > best && eligible(materials[i])) { best = areas[i]; floor = materials[i]; }
                return floor;
            }

            /// <summary>Örten zemin: <paramref name="y"/> yüksekliğinde, <paramref name="hole"/> (x, z) dışında kalan yatay pafta.</summary>
            public void AddFloor(Rect hole, float y)
            {
                if (points.Count == 0) return;
                float far = points.Max(v => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z), Mathf.Abs(v.y))) + hole.width + hole.height + 1;
                void Quad(float x0, float z0, float x1, float z1)
                {
                    if (x1 <= x0 || z1 <= z0) return;
                    Vector3 a = new Vector3(x0, y, z0), b = new Vector3(x0, y, z1), c = new Vector3(x1, y, z1), d = new Vector3(x1, y, z0);
                    occluders.Add((a, b, c));
                    occluders.Add((a, c, d));
                }
                Quad(-far, -far, far, hole.yMin);
                Quad(-far, hole.yMax, far, far);
                Quad(-far, hole.yMin, hole.xMin, hole.yMax);
                Quad(hole.xMax, hole.yMin, far, hole.yMax);
            }

            static bool ActiveUnder(Transform t, Transform root)
            {
                for (; t != null; t = t.parent)
                {
                    if (!t.gameObject.activeSelf) return false;
                    if (t == root) return true;
                }
                return true;
            }

            void Add(Mesh mesh, IList<Material> mats, Matrix4x4 toRoot)
            {
                if (mesh == null || mats == null) return;
                int start = points.Count;
                foreach (var v in mesh.vertices) points.Add(toRoot.MultiplyPoint3x4(v));
                bool mirrored = toRoot.determinant < 0;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Count; s++)
                {
                    var m = mats[s];
                    if (m == null || mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    int id = materials.IndexOf(m);
                    if (id < 0) { id = materials.Count; materials.Add(m); }
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                        triangles.Add(mirrored ? (start + t[i], start + t[i + 2], start + t[i + 1], id) : (start + t[i], start + t[i + 1], start + t[i + 2], id));
                }
            }

            /// <summary>
            /// Malzeme başına görünen alan (birim²): parça <paramref name="view"/> yönünden dik izdüşümle <see cref="Rev9ViewPixels"/>'lık bir
            /// tampona çizilir; her piksel kameraya en yakın üçgenin malzemesine sayılır (örten zeminin pikseli hiçbir malzemeye). Yüz
            /// ayıklaması malzemenin <c>_Cull</c>'ü (0 kapalı, 1 ön, 2 arka; özelliği yoksa arka). Örtülme parçanın kendisiyle sınırlıdır:
            /// komşu karo ve tahtanın öteki nesneleri hesaba girmez.
            /// </summary>
            public Dictionary<Material, double> VisibleAreas(Quaternion view)
            {
                var areas = new Dictionary<Material, double>();
                if (triangles.Count == 0) return areas;
                var inverse = Quaternion.Inverse(view);
                var forward = view * Vector3.forward;
                var p = points.Select(v => inverse * v).ToArray();
                float minX = p.Min(v => v.x), maxX = p.Max(v => v.x), minY = p.Min(v => v.y), maxY = p.Max(v => v.y);
                float scale = Rev9ViewPixels / Mathf.Max(1e-4f, Mathf.Max(maxX - minX, maxY - minY));
                int w = Mathf.CeilToInt((maxX - minX) * scale) + 1, h = Mathf.CeilToInt((maxY - minY) * scale) + 1;
                var depth = new float[w * h];
                var owner = new int[w * h];
                for (int i = 0; i < depth.Length; i++) { depth[i] = float.PositiveInfinity; owner[i] = -1; }
                var cull = materials.Select(m => m.HasProperty("_Cull") ? Mathf.RoundToInt(m.GetFloat("_Cull")) : 2).ToArray();

                foreach (var (oa, ob, oc) in occluders) Fill(inverse * oa, inverse * ob, inverse * oc, -2);
                foreach (var (ia, ib, ic, id) in triangles)
                {
                    bool front = Vector3.Dot(Vector3.Cross(points[ib] - points[ia], points[ic] - points[ia]), forward) < 0;
                    if (cull[id] == 2 && !front || cull[id] == 1 && front) continue;
                    Fill(p[ia], p[ib], p[ic], id);
                }

                double pixel = 1.0 / ((double)scale * scale);
                foreach (int id in owner)
                    if (id >= 0) areas[materials[id]] = (areas.TryGetValue(materials[id], out var old) ? old : 0) + pixel;
                return areas;

                void Fill(Vector3 a, Vector3 b, Vector3 c, int id)
                {
                    float ax = (a.x - minX) * scale, ay = (a.y - minY) * scale, bx = (b.x - minX) * scale, by = (b.y - minY) * scale,
                        cx = (c.x - minX) * scale, cy = (c.y - minY) * scale;
                    float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                    if (Mathf.Abs(area) < 1e-9f) return;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)))), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + .5f, py = y + .5f;
                            float u = ((bx - px) * (cy - py) - (by - py) * (cx - px)) / area;
                            float v = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area;
                            float k = 1 - u - v;
                            if (u < 0 || v < 0 || k < 0) continue;
                            float z = u * a.z + v * b.z + k * c.z;
                            int at = y * w + x;
                            if (z >= depth[at]) continue;
                            depth[at] = z;
                            owner[at] = id;
                        }
                }
            }
        }
    }
}
