using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G4a · şart işareti dokusu (<see cref="RaidRuleMarkTexture"/>, <c>aboard8.js</c> ruleTex'in taşıması). Paketin
    /// <c>dokular/yerler/dizin.json</c>'undaki bütün <c>isaret</c> dokuları (46) aynı anahtarla üretilir ve piksel piksel karşılaştırılır:
    /// iki zemin üstünde (açık plaka #D2D0CD, koyu #1F2326; sRGB'de "source-over") piksel başına ortalama ΔE00 ≤ 2 ve ortalama
    /// |Δα| ≤ 0,05. Anahtar her doku farkını ayırır (aynı anahtar = aynı piksel), önbellek aynı dokuyu verir.
    /// <para>Pakette iki bilinen fark var (adim_Ek5-G4a.md): dosyaların harfi tarayıcının yedek serif fontuyla çizilmiş (dışa aktarma
    /// sayfası Plex Mono'yu yüklememiş; hedef kareler Plex Mono 700), AK1'in iki dosyası mor şeritle (dışa aktarıcı <c>rtx8.js</c> :6–7
    /// işaretin kendi şeridini durumunkiyle eziyor: AK1'in durumunda <c>rc</c> yok, o yüzden <c>rc = RC</c>, mor; hedef kare ve oyun
    /// camgöbeği). Ölçüt dosyanın kendi anahtarıyla, harfli dokularda harf alanı dışarıda bırakılarak da yazılır.</para>
    /// </summary>
    public sealed class RaidRuleMarkTextureTests
    {
        public const string IndexPath = Rev6Paths.Ek5Package + "/dokular/yerler/dizin.json";
        public const string LettersPath = "Assets/Corrigible/Desk/Resources/Fonts & Materials/PlexMono-Bold SDF.asset";
        public const string MaterialPath = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_sart_isaret.mat";
        public const double MaxDeltaE = 2.0, MaxAlpha = 0.05;
        public static readonly Color32 Light = new Color32(0xD2, 0xD0, 0xCD, 255), Dark = new Color32(0x1F, 0x23, 0x26, 255);

        /// <summary>Simgesinin beyaz yuvarlağı olmayan dosyalar (astates8.js :171, A11 <c>iconA: 0</c>; dizin.json bunu yazmıyor).</summary>
        public static readonly string[] NoDisc = { "A11_sart_01.png" };

        /// <summary>dizin.json'un şeridi → aile ve o ailenin bir kuralı (rules.&lt;kural&gt;.family).</summary>
        public static string RuleOfLane(string lane) => lane == "B" ? "yangin" : lane == "C" ? "su" : "vinc";

        /// <summary>Paketin bir işaret dokusu: dosya, kart, şerit ve tarif.</summary>
        public sealed class Entry
        {
            public string File, Card, Lane;
            public RaidRuleMarkTexture.Spec Spec;
            public override string ToString() => File + " (" + Lane + ", " + Spec + ")";
        }

        /// <summary>dizin.json'un bütün işaretleri; z yönündeki işaretin tuvali döndürülmüş boyla (rtx8.js: w ↔ d).</summary>
        public static List<Entry> Entries()
        {
            Assert.IsTrue(File.Exists(IndexPath), IndexPath);
            var root = JObject.Parse(File.ReadAllText(IndexPath));
            var list = new List<Entry>();
            foreach (var card in root.Properties())
                foreach (JObject e in (JArray)card.Value["isaret"])
                {
                    bool z = (bool?)e["zYonu"] ?? false;
                    int w = (int)e["w"], d = (int)e["d"];
                    string file = (string)e["dosya"];
                    list.Add(new Entry
                    {
                        File = file, Card = card.Name, Lane = (string)card.Value["serit"],
                        Spec = new RaidRuleMarkTexture.Spec((string)e["tur"], z ? d : w, z ? w : d, (string)e["desen"], (string)e["simge"],
                            (int?)e["yon"] ?? 1, Array.IndexOf(NoDisc, file) < 0),
                    });
                }
            return list;
        }

        /// <summary>Etkin temanın şeride ait stili (aynı tema → aynı stil ve ölçü nesnesi; anahtarlar karşılaştırılabilir).</summary>
        public static RaidRuleStyle Style(string lane)
        {
            var styles = RaidRuleStyles.Active;
            Assert.IsNotNull(styles, "RaidTheme yok");
            var s = styles.For(RuleOfLane(lane));
            Assert.IsNotNull(s?.MarkTexture, "rules.marks.texture okunmadı: raid_tokens.json içe aktarılmalı");
            return s;
        }

        public static TMP_FontAsset Letters()
        {
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LettersPath);
            Assert.IsNotNull(f, LettersPath);
            return f;
        }

        /// <summary>Paketin dosyası (Unity satır sırası).</summary>
        public static Texture2D Package(string file)
        {
            var path = Rev6Paths.Ek5Package + "/dokular/yerler/" + file;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path);
            return t;
        }

        /// <summary>Bir karşılaştırmanın sonucu.</summary>
        public struct Score
        {
            public double Light, Dark, Alpha;
            public int Pixels;
            public bool Pass => Light <= MaxDeltaE && Dark <= MaxDeltaE && Alpha <= MaxAlpha;
            public override string ToString() => $"ΔE00 açık {Light:F3} · koyu {Dark:F3} · |Δα| {Alpha:F4} ({Pixels} px)";
        }

        static readonly Dictionary<int, ColorDE00.Lab> LabCache = new Dictionary<int, ColorDE00.Lab>();
        static readonly Dictionary<long, double> DeCache = new Dictionary<long, double>();

        static int Over(Color32 c, Color32 g)
        {
            int Ch(byte v, byte b) => (int)Math.Round((v * c.a + b * (255 - c.a)) / 255.0);
            return (Ch(c.r, g.r) << 16) | (Ch(c.g, g.g) << 8) | Ch(c.b, g.b);
        }

        static ColorDE00.Lab Lab(int rgb)
        {
            if (LabCache.TryGetValue(rgb, out var l)) return l;
            double R(int v) => ColorDE00.ToLinear(v / 255.0);
            l = ColorDE00.FromLinear(R((rgb >> 16) & 255), R((rgb >> 8) & 255), R(rgb & 255));
            LabCache[rgb] = l;
            return l;
        }

        static double De(int a, int b)
        {
            if (a == b) return 0;
            long key = a < b ? ((long)a << 24) | (uint)b : ((long)b << 24) | (uint)a;
            if (DeCache.TryGetValue(key, out var d)) return d;
            d = ColorDE00.DeltaE00(Lab(a), Lab(b));
            DeCache[key] = d;
            return d;
        }

        /// <summary>İki doku (aynı boy, Unity satır sırası): iki zemin üstünde ortalama ΔE00 ve ortalama |Δα|; <paramref name="skip"/> true olan pikseller dışarıda.</summary>
        public static Score Compare(Color32[] ours, Color32[] theirs, Func<int, bool> skip = null)
        {
            Assert.AreEqual(theirs.Length, ours.Length, "boy");
            double l = 0, d = 0, a = 0; int n = 0;
            for (int i = 0; i < ours.Length; i++)
            {
                if (skip != null && skip(i)) continue;
                l += De(Over(ours[i], Light), Over(theirs[i], Light));
                d += De(Over(ours[i], Dark), Over(theirs[i], Dark));
                a += Math.Abs(ours[i].a - theirs[i].a) / 255.0;
                n++;
            }
            return new Score { Light = l / n, Dark = d / n, Alpha = a / n, Pixels = n };
        }

        /// <summary>Bir dosyanın ölçümü (kendi anahtarıyla); harfli dokuda harf alanı dışarıda bırakılmış ikinci sonuç da (yoksa null).</summary>
        public static (Score all, Score? noLetter, Color32[] ours, int w, int h) Measure(Entry e, TMP_FontAsset letters)
        {
            var px = RaidRuleMarkTexture.Render(Style(e.Lane), e.Spec, letters, out int w, out int h);
            Assert.IsNotNull(px, e.ToString());
            var pkg = Package(e.File);
            Assert.AreEqual((w, h), (pkg.width, pkg.height), e + " boy");
            var theirs = pkg.GetPixels32();
            Object.DestroyImmediate(pkg);
            var all = Compare(px, theirs);
            Score? noLetter = null;
            if (!string.IsNullOrEmpty(e.Spec.Icon) && !RaidRuleMarkTexture.IsShape(e.Spec.Icon))
            {
                // harf alanı: yuvarlağın içi (yarıçap 0,3 kare; tuvalin ortası)
                float r = Style(e.Lane).MarkTexture.DiscRadiusOfTile * Style(e.Lane).MarkTexture.PxPerUnit;
                noLetter = Compare(px, theirs, i =>
                {
                    float x = i % w + 0.5f - w / 2f, y = i / w + 0.5f - h / 2f;
                    return x * x + y * y < r * r;
                });
            }
            return (all, noLetter, px, w, h);
        }

        // ------------------------------------------------------------------ testler

        [Test]
        public void PackageMarks_AllMatchTheGenerator()
        {
            var entries = Entries();
            Assert.AreEqual(46, entries.Count, "dizin.json'daki işaret sayısı");
            var letters = Letters();
            var bad = new List<string>();
            foreach (var e in entries)
            {
                var (all, _, _, _, _) = Measure(e, letters);
                if (!all.Pass) bad.Add(e + ": " + all);
            }
            Assert.IsEmpty(bad, "ΔE00 > " + MaxDeltaE + " ya da |Δα| > " + MaxAlpha + ":\n" + string.Join("\n", bad));
        }

        [Test]
        public void AnchorRobot_PermNoStop_HasNoDisc_MatchesA11()
        {
            var e = Entries().Single(x => x.File == "A11_sart_01.png");
            Assert.AreEqual(("perm", "nostop", false), (e.Spec.State, e.Spec.Icon, e.Spec.IconDisc));
            var (all, _, _, _, _) = Measure(e, Letters());
            Assert.IsTrue(all.Pass, "A11_sart_01: " + all);
            // yuvarlaklı hâl ayrı anahtar ve ayrı doku
            var style = Style("A");
            var disc = e.Spec; disc.IconDisc = true;
            Assert.AreNotEqual(RaidRuleMarkTexture.KeyOf(style, e.Spec), RaidRuleMarkTexture.KeyOf(style, disc));
            var with = RaidRuleMarkTexture.Render(style, disc, null, out _, out _);
            var without = RaidRuleMarkTexture.Render(style, e.Spec, null, out _, out _);
            Assert.IsFalse(with.SequenceEqual(without), "yuvarlak dokuyu değiştirmeli");
        }

        [Test]
        public void Key_IsUniquePerTexture()
        {
            var letters = Letters();
            var byKey = new Dictionary<RaidRuleMarkTexture.Key, string>();
            var byPixels = new Dictionary<string, RaidRuleMarkTexture.Key>();
            foreach (var e in Entries())
            {
                var style = Style(e.Lane);
                var key = RaidRuleMarkTexture.KeyOf(style, e.Spec, letters);
                var px = RaidRuleMarkTexture.Render(style, e.Spec, letters, out int w, out int h);
                string hash = w + "x" + h + ":" + Hash(px);
                if (byKey.TryGetValue(key, out var seen)) Assert.AreEqual(seen, hash, e + ": aynı anahtar, başka piksel");
                else byKey[key] = hash;
                if (byPixels.TryGetValue(hash, out var k)) Assert.AreEqual(k, key, e + ": aynı piksel, başka anahtar");
                else byPixels[hash] = key;
            }
            Assert.AreEqual(byKey.Count, byPixels.Count);

            // her alan anahtarı ayırır; çizime etkisi olmayan alan ayırmaz
            var s = Style("A");
            var b = new RaidRuleMarkTexture.Spec("event", icon: "hook");
            var k0 = RaidRuleMarkTexture.KeyOf(s, b);
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("next", icon: "hook")), "hâl");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", icon: "flame")), "simge");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", 2, 1, icon: "hook")), "w");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", 1, 2, icon: "hook")), "d");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", pattern: "dots", icon: "hook")), "desen");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", icon: "hook", iconDisc: false)), "yuvarlak");
            Assert.AreNotEqual(k0, RaidRuleMarkTexture.KeyOf(Style("B"), b), "şerit");
            Assert.AreEqual(k0, RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("event", icon: "hook", dir: -1)), "yön kare işaretinde etkisiz");
            var belt = new RaidRuleMarkTexture.Spec("belt", 4, 1);
            Assert.AreNotEqual(RaidRuleMarkTexture.KeyOf(s, belt), RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("belt", 4, 1, dir: -1)), "yön yürüyen yolda");
            Assert.AreEqual(RaidRuleMarkTexture.KeyOf(s, belt), RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec("belt", 4, 1, icon: "hook")), "simge yürüyen yolda etkisiz");
            Assert.IsNull(RaidRuleMarkTexture.KeyOf(s, new RaidRuleMarkTexture.Spec(null)).State, "hâlsiz türde doku yok");
        }

        [Test]
        public void Cache_ReturnsTheSameTexture_AndCountsHits()
        {
            RaidRuleMarkTexture.Clear();
            try
            {
                var s = Style("C");
                var spec = new RaidRuleMarkTexture.Spec("flat", 2, 2, "wave2");
                var a = RaidRuleMarkTexture.Get(s, spec);
                Assert.IsNotNull(a);
                Assert.AreEqual((512, 512, 1, 0), (a.width, a.height, RaidRuleMarkTexture.Misses, RaidRuleMarkTexture.Hits));
                Assert.IsFalse(a.isReadable, "CPU kopyası bırakılır");
                Assert.AreEqual((TextureWrapMode.Clamp, true), (a.wrapMode, a.mipmapCount > 1));
                Assert.AreSame(a, RaidRuleMarkTexture.Get(s, spec));
                Assert.AreSame(a, RaidRuleMarkTexture.Get(s, new RaidRuleMarkTexture.Spec("flat", 2, 2, "wave2", dir: -1)));
                Assert.AreEqual((1, 2, 1), (RaidRuleMarkTexture.Misses, RaidRuleMarkTexture.Hits, RaidRuleMarkTexture.Count));
                Assert.AreNotSame(a, RaidRuleMarkTexture.Get(s, new RaidRuleMarkTexture.Spec("flat", 2, 3, "wave2")));
                Assert.AreEqual(2, RaidRuleMarkTexture.Count);
                Assert.IsNull(RaidRuleMarkTexture.Get(s, new RaidRuleMarkTexture.Spec(null)), "hâlsiz tür");
                Assert.IsNull(RaidRuleMarkTexture.Get(null, spec), "stil yok");
                RaidRuleMarkTexture.Clear();
                Assert.IsTrue(a == null, "Clear dokuyu yok eder");
                Assert.AreEqual((0, 0, 0), (RaidRuleMarkTexture.Count, RaidRuleMarkTexture.Hits, RaidRuleMarkTexture.Misses));
            }
            finally { RaidRuleMarkTexture.Clear(); }
        }

        [Test]
        public void Ink_ComesFromTheLane_NotHardCoded()
        {
            // AK1: dosyalar mor (dışa aktarıcının hatası), oyun ve hedef kare camgöbeği; aynı tarif şeridin mürekkebini alır
            var spec = new RaidRuleMarkTexture.Spec("perm", icon: "cloud");
            foreach (var lane in new[] { "A", "B", "C" })
            {
                var style = Style(lane);
                var px = RaidRuleMarkTexture.Render(style, spec, null, out int w, out int h);
                // çerçevenin ortası (sol kenar, y ortada): mürekkep, tam opak
                var c = px[(h / 2) * w + (int)style.MarkTexture.InsetPx];
                Assert.AreEqual(255, c.a, lane);
                Assert.AreEqual((Color32)style.Ink, new Color32(c.r, c.g, c.b, 255), lane);
            }
        }

        [Test]
        public void MarkTexture_IsReadFromRulesMarksTexture()
        {
            var m = Style("A").MarkTexture;
            Assert.AreEqual((256, 4), (m.PxPerUnit, m.Supersample));
            var widths = new Dictionary<string, float> { ["event"] = 13, ["next"] = 9, ["land"] = 9, ["perm"] = 9, ["preview"] = 8, ["edge"] = 11, ["flat"] = 8, ["thin"] = 6, ["solid"] = 18 };
            foreach (var kv in widths) Assert.AreEqual(kv.Value, m.LineWidth(kv.Key), kv.Key);
            Assert.AreEqual(9, m.LineWidth("belt"), "listede olmayan hâl: default");
            Assert.AreEqual((12f, 18f, 4f, 30f, 14f), (m.InsetPx, m.InnerInsetPx, m.InnerWidthPx, m.HatchSpacingPx, m.HatchClipPx));
            Assert.AreEqual((6f, 0.42f, 5f), (m.HatchWidthPx["event"], m.HatchAlpha["event"], m.HatchWidthPx["perm"]));
            Assert.AreEqual(0.3f, m.HatchAlpha["perm"], 1e-6f, "kalıcının alfası rules.state.perm.hatch");
            CollectionAssert.AreEqual(new[] { 0.38f, 0.64f }, m.WaveRows);
            CollectionAssert.AreEqual(new[] { 0.32f, 0.5f, 0.68f }, m.LineRows);
            Assert.AreEqual(0.55f * 0.9f, m.DiscColor.a * m.DiscOpacity, 1e-5f);
        }

        /// <summary>
        /// Kodda yedek değer yok (Ek5-G4a Düzeltmeler 2; G3a'nın kuralı): <see cref="RaidRuleStyles.RequiredMarkTextureKeys"/>'ten biri
        /// gizlenince ölçü nesnesi ve stilin <c>MarkTexture</c>'ı null, doku üretilmez. İsteğe bağlı anahtar tokendan tokena düşer.
        /// </summary>
        [Test]
        public void MarkTexture_MissingKey_TurnsTexturesOff_NoCodeFallback()
        {
            var t = RaidTheme.Active;
            Assert.IsNotNull(t, "RaidTheme yok");
            RaidRuleStyles Without(string hidden) => new RaidRuleStyles(
                k => k != hidden && t.TryGet(k, out var c) ? c : (Color?)null,
                k => k != hidden && t.TryNumber(k, out var v) ? v : (float?)null,
                k => t.TryText(k, out var x) ? x : null);
            var spec = new RaidRuleMarkTexture.Spec("event", icon: "hook");
            Assert.IsNotNull(Without(null).MarkTexture(), "tam tema");
            Assert.IsNotNull(RaidRuleMarkTexture.Render(Without(null).For("vinc"), spec, null, out _, out _), "tam tema: doku");
            Assert.AreEqual(27, RaidRuleStyles.RequiredMarkTextureKeys.Length);
            foreach (var key in RaidRuleStyles.RequiredMarkTextureKeys)
            {
                Assert.IsTrue(key == RaidRuleStyles.MarkTextureRoot + "icon.disc.color" ? t.TryGet(key, out _) : t.TryNumber(key, out _), key + " temada yok");
                var styles = Without(key);
                Assert.IsNull(styles.MarkTexture(), key + " yokken ölçü nesnesi");
                var style = styles.For("vinc");
                Assert.IsNotNull(style, key + ": kuralın stili kalır");
                Assert.IsNull(style.MarkTexture, key + ": stilin ölçüsü");
                Assert.IsNull(RaidRuleMarkTexture.Render(style, spec, null, out _, out _), key + ": doku üretilmez");
            }
            var optional = Without(RaidRuleStyles.MarkTextureRoot + "lineWidthPx.event").MarkTexture();
            Assert.IsNotNull(optional, "hâlin çizgisi isteğe bağlı");
            Assert.AreEqual(optional.DefaultLineWidthPx, optional.LineWidth("event"), "lineWidthPx.default'a düşer");
        }

        /// <summary>
        /// <see cref="RaidRuleMarks"/>'ın varsayılanları ve <c>e5_sart_isaret.mat</c>'ın kuyruğu tokenın kopyası (Ek5-G4a Düzeltmeler 2):
        /// <c>rules.marks.{scale, y, order, heights.*}</c> ile aynı kalmalı. Sahnedeki değerlerin testi düzlemleri tahtaya bağlayan G4b'nin.
        /// </summary>
        [Test]
        public void RuleMarks_DefaultsAndMaterialQueue_AreTheTokens()
        {
            float Tok(string key)
            {
                Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), "raid tokenı yok: " + key);
                return v;
            }
            var d = new RaidRuleMarks();
            Assert.AreEqual(Tok("rules.marks.scale"), d.scale, 1e-6f, "scale");
            Assert.AreEqual(Tok("rules.marks.y"), d.y, 1e-6f, "y");
            Assert.AreEqual(Mathf.RoundToInt(Tok("rules.marks.order")), d.order, "order");
            Assert.AreEqual(Tok("rules.marks.heights.belt"), d.yBelt, 1e-6f, "heights.belt");
            Assert.AreEqual(Tok("rules.marks.heights.flood"), d.yFlood, 1e-6f, "heights.flood");
            Assert.AreEqual(Tok("rules.marks.heights.stop"), d.yStop, 1e-6f, "heights.stop");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, MaterialPath);
            Assert.AreEqual(3000 + Mathf.RoundToInt(Tok("rules.marks.order")), mat.renderQueue, "kuyruk 3000 + rules.marks.order");
        }

        /// <summary>Tuval koordinatındaki (x sağa, y aşağı; tuvalin pikseli) piksel; dokunun satır 0'ı altta.</summary>
        static Color32 CanvasAt(Color32[] px, int w, int h, float x, float y) => px[(h - 1 - Mathf.FloorToInt(y)) * w + Mathf.FloorToInt(x)];

        static bool IsInk(Color32 c, Color ink)
        {
            var k = (Color32)ink;
            return c.a == 255 && Math.Abs(c.r - k.r) <= 2 && Math.Abs(c.g - k.g) <= 2 && Math.Abs(c.b - k.b) <= 2;
        }

        /// <summary>
        /// Paketin dokularında olmayan simgeler (Ek5-G4a Düzeltmeler 1): girdap, kar, damla ve iki harf. Paket karşılığı yok; biçim
        /// <c>aboard8.js</c> :61–72'nin geometrisiyle sınanır. Her biri yalnız yuvarlağın içini değiştirir, mürekkeple çizilir, ötekilerden
        /// farklıdır; yoklama noktaları simge boyu <c>s</c> cinsinden, tuvalin ekseninde (y aşağı).
        /// </summary>
        [Test]
        public void Icons_NotInPackage_DrawTheirShapeInsideTheDisc()
        {
            var style = Style("A");
            var m = style.MarkTexture;
            var letters = Letters();
            float S = m.PxPerUnit, c = S / 2, s = m.IconSizeOfTile * S, r = m.DiscRadiusOfTile * S;
            // yalnız yuvarlak: harf fontu verilmezse harf çizilmez, yuvarlağı çizilir (Render'ın sözü)
            var discOnly = RaidRuleMarkTexture.Render(style, new RaidRuleMarkTexture.Spec("event", icon: "A"), null, out int w, out int h);
            Assert.AreEqual((256, 256), (w, h));
            var drawn = new Dictionary<string, Color32[]>();
            var inkCount = new Dictionary<string, int>();
            var spanX = new Dictionary<string, (float min, float max)>();
            foreach (var icon in new[] { "swirl", "snow", "drop", "AB", "A" })
            {
                var px = RaidRuleMarkTexture.Render(style, new RaidRuleMarkTexture.Spec("event", icon: icon), letters, out int iw, out int ih);
                Assert.AreEqual((w, h), (iw, ih), icon);
                int changed = 0, ink = 0, outside = 0;
                float minX = float.MaxValue, maxX = float.MinValue;
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i].Equals(discOnly[i])) continue;
                    changed++;
                    float x = i % w + 0.5f - c, y = i / w + 0.5f - c;
                    if (x * x + y * y > (r + 1) * (r + 1)) outside++;
                    if (!IsInk(px[i], style.Ink)) continue;
                    ink++;
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                }
                Assert.AreEqual(0, outside, icon + ": yuvarlağın dışına taşmaz");
                Assert.Greater(ink, 500, icon + ": şeridin mürekkebiyle çizilir (" + changed + " değişen piksel)");
                drawn[icon] = px; inkCount[icon] = ink; spanX[icon] = (minX, maxX);
            }
            var names = drawn.Keys.ToList();
            for (int i = 0; i < names.Count; i++)
                for (int j = i + 1; j < names.Count; j++)
                {
                    Assert.IsFalse(drawn[names[i]].SequenceEqual(drawn[names[j]]), names[i] + " ile " + names[j] + " aynı");
                    Assert.AreNotEqual(RaidRuleMarkTexture.KeyOf(style, new RaidRuleMarkTexture.Spec("event", icon: names[i]), letters),
                        RaidRuleMarkTexture.KeyOf(style, new RaidRuleMarkTexture.Spec("event", icon: names[j]), letters), names[i] + " / " + names[j] + " anahtarı");
                }

            void Probe(string icon, float dx, float dy, bool ink) =>
                Assert.AreEqual(ink, IsInk(CanvasAt(drawn[icon], w, h, c + dx * s, c + dy * s), style.Ink), icon + " (" + dx + ", " + dy + ") s");

            // kar: 0°, 60°, 120°'de merkezden geçen üç çizgi (± 0,45 s, yuvarlak uç); dikey çizgi yok
            Probe("snow", 0, 0, true);
            Probe("snow", 0.4f, 0, true); Probe("snow", -0.4f, 0, true);
            Probe("snow", 0.2f, 0.3464f, true); Probe("snow", -0.2f, -0.3464f, true);
            Probe("snow", -0.2f, 0.3464f, true); Probe("snow", 0.2f, -0.3464f, true);
            Probe("snow", 0, 0.4f, false); Probe("snow", 0, -0.4f, false);
            Probe("snow", 0.56f, 0, false);
            // damla: ucu yukarıda (y −0,48 s), altı çember (merkez y +0,18 s, yarıçap 0,34 s); dolgu
            Probe("drop", 0, 0, true); Probe("drop", 0, -0.3f, true); Probe("drop", 0, 0.45f, true); Probe("drop", 0.3f, 0.2f, true);
            Probe("drop", 0, -0.6f, false); Probe("drop", 0, 0.6f, false); Probe("drop", 0.3f, -0.3f, false); Probe("drop", -0.45f, 0, false);
            // girdap: yarıçap 0,06 s + 0,42 s × t, açı 3,2π × t; x ekseninde kollar 0,06 / 0,3225 (sağ) ve 0,191 / 0,454 (sol)
            Probe("swirl", 0.3225f, 0, true); Probe("swirl", -0.191f, 0, true); Probe("swirl", -0.454f, 0, true);
            Probe("swirl", 0.19f, 0, false); Probe("swirl", 0.45f, 0, false); Probe("swirl", -0.32f, 0, false);
            // iki harf: ortalanmış, iki yana yayılır, tek harften geniş ve fazla mürekkepli
            var (abMin, abMax) = spanX["AB"];
            var (aMin, aMax) = spanX["A"];
            Assert.Less(abMin, -0.3f * s, "AB solda"); Assert.Greater(abMax, 0.3f * s, "AB sağda");
            Assert.Less(Math.Abs((abMin + abMax) / 2), 0.06f * s, "AB ortada");
            Assert.Greater(abMax - abMin, 1.6f * (aMax - aMin), "AB, A'dan geniş");
            Assert.Greater(inkCount["AB"], 1.5f * inkCount["A"], "AB'de iki harf");
        }

        // ------------------------------------------------------------------ süre (bilgi; ölçüt yok)

        /// <summary>Bütün işaretlerin üretim süresi (önbelleksiz, ms) ve önbellekle ikinci tur; adim_Ek5-G4a.md §5.</summary>
        public static string Timing()
        {
            var letters = Letters();
            var entries = Entries();
            RaidRuleMarkTexture.Clear();
            var sw = Stopwatch.StartNew();
            foreach (var e in entries) RaidRuleMarkTexture.Get(Style(e.Lane), e.Spec, letters);
            double first = sw.Elapsed.TotalMilliseconds;
            int misses = RaidRuleMarkTexture.Misses, count = RaidRuleMarkTexture.Count;
            sw.Restart();
            foreach (var e in entries) RaidRuleMarkTexture.Get(Style(e.Lane), e.Spec, letters);
            double second = sw.Elapsed.TotalMilliseconds;
            string r = $"ilk tur {first:F1} ms ({entries.Count} istek, {misses} üretim, {count} doku); ikinci tur {second:F2} ms, isabet {RaidRuleMarkTexture.Hits}";
            RaidRuleMarkTexture.Clear();
            return r;
        }

        static string Hash(Color32[] px)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                foreach (var c in px) { h = (h ^ c.r) * 1099511628211UL; h = (h ^ c.g) * 1099511628211UL; h = (h ^ c.b) * 1099511628211UL; h = (h ^ c.a) * 1099511628211UL; }
                return h.ToString("X16");
            }
        }
    }
}
