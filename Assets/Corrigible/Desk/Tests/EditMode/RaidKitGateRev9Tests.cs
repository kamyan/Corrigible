using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Gate = Corrigible.Desk.EditorTools.RaidKitGate;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-G3a · Rev9 kit kapısı (PROMPT_rev6_ek5.md §4.2; <see cref="RaidKitGate.Rev9"/>, <see cref="RaidKitGate.Rev9Surfaces"/>): eşiklerin
    /// tokendan okunması (yedeksiz), her eşiğin bir kalan ve bir geçen örneği, yüzey kümesi (Ek5-S37 (a): §4.1 tablosu + parça başına ana
    /// dolgu, kanalda taban), ölçünün C6 tablosuyla aynılığı ve bugün kapıda kalan yüzeylerin açık sorularla aynı olması. Ek5-G5: ölçü
    /// recolor8.js <c>texAvg</c>'in 64 noktası (Ek5-S145 (b)), Ek5-S144'ün altı yüzeyi gerekçeli token istisnası (malzemeye bağlı).
    /// </summary>
    public sealed class RaidKitGateRev9Tests
    {
        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);

        /// <summary>On iki bölge kiti (Kit_default Rev9 kapısında değil; Ek5-S38).</summary>
        static IEnumerable<RaidRoomKit> Kits => Lib.kits.Where(k => k != null && k.id != "default");

        static Dictionary<string, List<Gate.Rev9Surface>> measured;

        /// <summary>Kitlerin ve ortak parçaların yüzeyleri (sınıf başına bir kez ölçülür).</summary>
        static Dictionary<string, List<Gate.Rev9Surface>> Measured
        {
            get
            {
                if (measured != null) return measured;
                Gate.ReloadGate();
                var all = Kits.ToDictionary(k => k.id, k => Gate.Rev9Surfaces(k, Lib));
                all[Gate.Rev9Common] = Gate.Rev9CommonSurfaces(Lib);
                return measured = all;
            }
        }

        [OneTimeTearDown]
        public void Forget() => measured = null;

        /// <summary>
        /// Rev9 kapısında bugün kalan yüzeyler (kit + " " + malzeme) ve bağlı oldukları açık soru (Ek5-G5'in ölçümü; plan Ek5-G3 kabulü "kalan varsa
        /// yüzey ve değer SORU"). Ek5-G5: Rev3 molozunun yüzleri (Ek5-S143) tasarımın molozuyla, Ek5-S144'ün yüzeyleri istisnayla, Ek5-S145'inkiler
        /// 64 nokta ölçüsüyle düştü; TESSEL'in tasarım molozu (kendi GLB'si, kahve tahta) Ek5-G7'den beri S144 gibi malzemeye bağlı istisna
        /// (Ek5-S147 (b)). Kalan yalnız QUORUM :775 (Ek5-S103).
        /// <see cref="Rev9Gate_Remaining_AreOpenQuestions"/> listeyi ölçümle bire bir tutar; Ek5-G3b'nin
        /// <c>RaidRoomKitTests.Rev9Gate_EveryKitPasses</c>, <c>ColourGate_FaceMeansStayInTheReadableRange</c> ve <c>EveryKit_PassesTheWholeGate</c>'i
        /// yalnız bu yüzeyleri ayrı yazar. Soru yanıtlanınca satırı çıkar; liste boşalınca o testler tek başına "12 kit 0 KALDI"dır.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> OpenQuestions = new Dictionary<string, string>
        {
            ["eeu e5b_QUORUM_duvar_m0"] = "Ek5-S103",
        };

        /// <summary>Yüzey açık soruya bağlı mı (<see cref="OpenQuestions"/>); bağlıysa sorunun numarası.</summary>
        public static string OpenQuestionOf(Gate.Rev9Surface s) => OpenQuestions.TryGetValue(s.Kit + " " + s.Material.name, out var q) ? q : null;

        // ------------------------------------------------------------------ eşiklerin kaynağı

        /// <summary>raid_tokens.json › kits.gate.rev9 eksiksiz ve PROMPT §4.2'nin değerlerinde (Ek5-G1 yazdı).</summary>
        [Test]
        public void Rev9Gate_ParsesKitsGateRev9_FromTokens()
        {
            Gate.ReloadGate();
            var cfg = Gate.Rev9;
            Assert.IsTrue(cfg.FromTokens, cfg.Source);
            CollectionAssert.IsEmpty(cfg.MissingKeys, cfg.Source);
            CollectionAssert.IsEmpty(Gate.Rev9ConfigFailures(cfg));
            Assert.AreEqual(27f, cfg.LMin);
            Assert.AreEqual(56f, cfg.LMax);
            Assert.AreEqual(30f, cfg.ChromaMax);
            Assert.AreEqual(30f, cfg.ChannelLMax);
            Assert.AreEqual("#DADCD7", ColorDE00.Hex(cfg.Floor.Value));
            Assert.AreEqual(27f, cfg.FloorMinDE00);
            Assert.AreEqual(13f, cfg.ReservedMinDE00);
            Assert.AreEqual(13f, cfg.WoodMinDE00);
            Assert.AreEqual(16, cfg.Reserved.Length, "PROMPT §4.2: on altı ayrılmış renk");
            Assert.AreEqual(16, cfg.Reserved.Select(r => ColorDE00.Hex(r.color)).Distinct().Count());
            CollectionAssert.AreEquivalent(new[] { "jk" }, cfg.Wood.Keys, "ahşap yalnız TESSEL (V7)");
            CollectionAssert.AreEqual(new[] { "#9B7B52", "#6E5536" }, cfg.WoodFor("jk").Select(w => ColorDE00.Hex(w.color)));
            CollectionAssert.IsEmpty(cfg.WoodFor("sa"));
            CollectionAssert.AreEquivalent(new[] { "sea·civil", "sea·bridge", "na·bridge", "*·film", "me·isolated", "weu·bridge", "sa·logs", "sa·channel", "jk·rubble",
                    "weu·wallDamaged", "weu·wallBroken", "sea·wallBroken", "eeu·isolatedBroken", "me·isolatedBroken" },
                cfg.Exceptions.Select(e => e.Kit + "·" + e.Part));
            Assert.IsTrue(cfg.Exceptions.All(e => e.Why.Length > 0), "her istisnanın gerekçesi var");
            CollectionAssert.IsEmpty(cfg.Exceptions.Where(e => e.TransparentOnly), "film köprüsünün çerçevesi de istisnada (Ek5-S144 (a))");
            CollectionAssert.AreEquivalent(new[] { "me·isolated·e5b_EMBER_duvar2_m1", "weu·bridge·e5b_VERITY_kopru_m0", "sa·logs·e5b_kural_kereste_yigini_m0",
                    "sa·channel·e5b_HEADWATER_kanal_3kare_m0", "jk·rubble·e5b_TESSEL_gedik_molozu_m0",
                    "weu·wallDamaged·e5b_VERITY_veri_blogu_hasarli_m2", "weu·wallBroken·e5b_VERITY_veri_blogu_yikik_m8", "sea·wallBroken·e5b_EDDY_duvar_yikik_m2",
                    "eeu·isolatedBroken·e5b_QUORUM_duvar2_yikik_m4", "me·isolatedBroken·e5b_EMBER_duvar2_yikik_m4" },
                cfg.Exceptions.Where(e => e.Material != null).Select(e => e.Kit + "·" + e.Part + "·" + e.Material),
                "Ek5-S144'ün tasarım rengindeki yüzeyleri (Ek5-G5), TESSEL'in molozu (Ek5-S147 (b), Ek5-G7) ve hasarlı/yıkık duvarın kırık yeri " +
                "(SonSalter_DuvarHasari §4) malzemeye bağlı istisna");
            // Duvar hasarı (SonSalter_DuvarHasari §4): kırık yerin içi bilerek farklı; istisna gerekçesiyle, renk değişmez
            static bool DamagePart(string part) => part.EndsWith("Damaged") || part.EndsWith("Broken");
            Assert.IsTrue(cfg.Exceptions.Where(e => (e.Material != null || e.Part == "bridge") && !DamagePart(e.Part)).All(e => e.Why.Contains(e.Kit == "jk" ? "Ek5-S147" : "Ek5-S144")), "gerekçe soruya bağlı");
            Assert.IsTrue(cfg.Exceptions.Where(e => DamagePart(e.Part)).All(e => e.Material != null && e.Why.Contains("SonSalter_DuvarHasari §4")), "duvar hasarının istisnası malzemeye bağlı, gerekçesi §4");
            Assert.IsNotNull(cfg.View);
            Assert.Less(Quaternion.Angle(cfg.View.Value, Quaternion.Euler(45, 45, 0)), 0.01f, "raid kamerası camera.eulerDeg");
        }

        [Test]
        public void Rev9Gate_ParsesSampleJson()
        {
            var cfg = Gate.ParseRev9(@"{ ""camera"": { ""eulerDeg"": [30, 60, 0] }, ""kits"": { ""gate"": { ""rev9"": {
                ""lMin"": 20, ""lMax"": 50.5, ""chromaMax"": 25, ""channelLMax"": 28, ""floor"": ""#C0C0C0"", ""floorMinDE00"": 21,
                ""reserved"": { ""birinci"": ""#FF0000"", ""ikinci"": ""#00FF00"" }, ""reservedMinDE00"": 11,
                ""wood"": { ""_"": ""açıklama"", ""ab"": [""#996633""] }, ""woodMinDE00"": 9,
                ""exceptions"": [ { ""kit"": ""ab"", ""part"": ""civil"", ""why"": ""neden"" }, { ""kit"": """", ""part"": ""x"" },
                    { ""kit"": ""ab"", ""part"": ""bridge"", ""transparentOnly"": true, ""why"": ""cam"" },
                    { ""kit"": ""ab"", ""part"": ""pair"", ""transparentOnly"": ""evet"", ""why"": ""metin"" },
                    { ""kit"": ""ab"", ""part"": ""logs"", ""material"": ""m_kabuk"", ""why"": ""kabuk"" }, { ""kit"": ""ab"", ""part"": ""rubble"", ""material"": 5, ""why"": ""sayı"" } ] } } } }");
            CollectionAssert.IsEmpty(cfg.MissingKeys);
            Assert.AreEqual(20f, cfg.LMin);
            Assert.AreEqual(50.5f, cfg.LMax);
            Assert.AreEqual(25f, cfg.ChromaMax);
            Assert.AreEqual(28f, cfg.ChannelLMax);
            Assert.AreEqual("#C0C0C0", ColorDE00.Hex(cfg.Floor.Value));
            Assert.AreEqual(21f, cfg.FloorMinDE00);
            CollectionAssert.AreEqual(new[] { "birinci", "ikinci" }, cfg.Reserved.Select(r => r.name));
            Assert.AreEqual(11f, cfg.ReservedMinDE00);
            CollectionAssert.AreEqual(new[] { "ab" }, cfg.Wood.Keys, "'_' açıklaması atlanır");
            Assert.AreEqual(9f, cfg.WoodMinDE00);
            Assert.AreEqual(5, cfg.Exceptions.Count, "kitsiz istisna atlanır");
            Assert.AreEqual("neden", cfg.ExceptionFor("ab", "civil").Why);
            Assert.IsFalse(cfg.ExceptionFor("ab", "civil").TransparentOnly, "transparentOnly yoksa istisna parçanın her yüzeyini kapsar");
            Assert.IsNull(cfg.ExceptionFor("ab", "bridge"), "transparentOnly: opak yüzeye uymaz");
            Assert.AreEqual("cam", cfg.ExceptionFor("ab", "bridge", opaque: false)?.Why, "transparentOnly: saydam yüzeye uyar");
            Assert.IsFalse(cfg.ExceptionFor("ab", "pair").TransparentOnly, "boole olmayan transparentOnly okunmaz");
            Assert.AreEqual("m_kabuk", cfg.ExceptionFor("ab", "logs", material: "m_kabuk")?.Material, "material: yalnız o malzeme");
            Assert.IsNull(cfg.ExceptionFor("ab", "logs", material: "m_kesit"), "material: parçanın öteki malzemesine uymaz");
            Assert.IsNull(cfg.ExceptionFor("ab", "logs"), "material: malzemesi verilmeyen yüzeye uymaz");
            Assert.IsNull(cfg.ExceptionFor("ab", "rubble", material: "5")?.Material, "dizgi olmayan material okunmaz (istisna parçanın tamamı)");
            Assert.IsNull(cfg.ExceptionFor("ab", "civil").Material, "material yoksa parçanın her malzemesi");
            Assert.Less(Quaternion.Angle(cfg.View.Value, Quaternion.Euler(30, 60, 0)), 0.01f);

            var list = Gate.ParseRev9(@"{ ""camera"": { ""eulerDeg"": [45, 45, 0] }, ""kits"": { ""gate"": { ""rev9"": { ""reserved"": [""#FF0000"", ""#0000FF""] } } } }");
            Assert.AreEqual(2, list.Reserved.Length, "ayrılmış renkler liste de olabilir");
        }

        /// <summary>Eşik koda gömülmez: düğüm ya da anahtar yoksa değer NaN, anahtar eksik listesinde, kapı "eşik yok" ile kalır.</summary>
        [Test]
        public void Rev9Gate_MissingThresholds_NoFallback()
        {
            foreach (var json in new[] { "{}", @"{ ""kits"": { ""gate"": { ""topLMin"": 58 } } }", @"{ ""kits"": { ""gate"": { ""rev9"": { ""removed"": true } } } }", "{ bozuk" })
            {
                var none = Gate.ParseRev9(json);
                Assert.IsFalse(none.FromTokens, json);
                CollectionAssert.AreEquivalent(Gate.Rev9Keys, none.MissingKeys, json);
                Assert.IsTrue(float.IsNaN(none.LMin) && float.IsNaN(none.LMax) && float.IsNaN(none.ChannelLMax), json);
                Assert.IsNull(none.Floor, json);
                Assert.IsNull(none.View, json);
                Assert.AreEqual(Gate.Rev9Keys.Length, Gate.Rev9ConfigFailures(none).Count, json);
            }

            var part = Gate.ParseRev9(@"{ ""kits"": { ""gate"": { ""rev9"": { ""lMin"": 27, ""lMax"": ""56"", ""floor"": 5 } } } }");
            Assert.IsTrue(part.FromTokens);
            Assert.AreEqual(27f, part.LMin);
            Assert.IsTrue(float.IsNaN(part.LMax), "sayı olmayan değer okunmaz");
            CollectionAssert.Contains(part.MissingKeys, "kits.gate.rev9.lMax");
            CollectionAssert.Contains(part.MissingKeys, "kits.gate.rev9.floor");
            CollectionAssert.Contains(part.MissingKeys, "camera.eulerDeg");
            CollectionAssert.DoesNotContain(part.MissingKeys, "kits.gate.rev9.lMin");
            Assert.IsTrue(Gate.Rev9ConfigFailures(part).Any(f => f.StartsWith("eşik yok: kits.gate.rev9.lMax")));

            // Eşiği eksik kapı kiti geçirmez
            var kit = Kits.First(k => k.id == "oc");
            Assert.IsTrue(Gate.Rev9Check(kit, Lib, part).Any(f => f.StartsWith("eşik yok: camera.eulerDeg")));
        }

        // ------------------------------------------------------------------ eşik başına bir kalan, bir geçen örnek

        /// <summary>Yalnız verilen eşikleri olan ayar (ötekiler NaN / boş: denetlenmez).</summary>
        static Gate.Rev9Config Only(Action<Gate.Rev9Config> set)
        {
            var cfg = new Gate.Rev9Config();
            set(cfg);
            return cfg;
        }

        static Color C(string hex) => ColorDE00.TryParseHex(hex, out var c) ? c : throw new ArgumentException(hex);

        static List<string> Fails(Gate.Rev9Config cfg, string hex, Gate.Rev9Role role = Gate.Rev9Role.Wall, string kit = "xx") =>
            Gate.Rev9ColourFailures(kit, C(hex), role, cfg);

        [Test]
        public void Rev9Gate_LightnessBand_RedAndGreen()
        {
            var cfg = Only(c => { c.LMin = 27; c.LMax = 56; });
            Assert.That(ColorDE00.FromHex("#5E5E5E").L, Is.InRange(27, 56));
            CollectionAssert.IsEmpty(Fails(cfg, "#5E5E5E"), "L* ~40 geçer");
            Assert.Greater(ColorDE00.FromHex("#A0A0A0").L, 56);
            StringAssert.StartsWith("L* ", Fails(cfg, "#A0A0A0").Single(), "açık yüzey kalır");
            Assert.Less(ColorDE00.FromHex("#2A2A2A").L, 27);
            StringAssert.StartsWith("L* ", Fails(cfg, "#2A2A2A").Single(), "koyu yüzey kalır");
        }

        [Test]
        public void Rev9Gate_ChannelFloor_RedAndGreen()
        {
            var cfg = Only(c => { c.LMin = 27; c.LMax = 56; c.ChannelLMax = 30; });
            CollectionAssert.IsEmpty(Fails(cfg, "#2A2A2A", Gate.Rev9Role.Channel), "koyu taban geçer; büyük yüzeyin alt sınırı kanalda yok");
            StringAssert.Contains("kanal ≤ 30", Fails(cfg, "#5E5E5E", Gate.Rev9Role.Channel).Single(), "L* ~40 taban kalır");
        }

        [Test]
        public void Rev9Gate_Chroma_RedAndGreen()
        {
            var cfg = Only(c => c.ChromaMax = 30);
            Assert.Less(ColorDE00.FromHex("#7D6D42").Chroma, 30);
            CollectionAssert.IsEmpty(Fails(cfg, "#7D6D42"), "QUORUM hardal kuşağı (C* ~26) geçer");
            Assert.Greater(ColorDE00.FromHex("#A0522D").Chroma, 30);
            StringAssert.StartsWith("C* ", Fails(cfg, "#A0522D").Single());
        }

        [Test]
        public void Rev9Gate_FloorDistance_RedAndGreen()
        {
            var cfg = Only(c => { c.Floor = C("#DADCD7"); c.FloorMinDE00 = 27; });
            Assert.GreaterOrEqual(ColorDE00.DeltaE00(C("#5E5E5E"), C("#DADCD7")), 27);
            CollectionAssert.IsEmpty(Fails(cfg, "#5E5E5E"));
            Assert.Less(ColorDE00.DeltaE00(C("#B0B0B0"), C("#DADCD7")), 27);
            StringAssert.StartsWith("zemine #DADCD7", Fails(cfg, "#B0B0B0").Single());
        }

        [Test]
        public void Rev9Gate_Reserved_RedAndGreen()
        {
            var cfg = Only(c => { c.Reserved = new[] { ("sartA", C("#7A44C8")), ("yolMavisi", C("#1D4F9E")) }; c.ReservedMinDE00 = 13; });
            CollectionAssert.IsEmpty(Fails(cfg, "#5E5E5E"), "nötr gri şart morundan ve yol mavisinden uzak");
            StringAssert.StartsWith("ayrılmış yolMavisi", Fails(cfg, "#24559F").Single(), "yol mavisine yakın yüzey kalır");
        }

        [Test]
        public void Rev9Gate_Wood_OnlyTessel()
        {
            var cfg = Only(c => { c.Wood["jk"] = new[] { ("tahta", C("#9B7B52")), ("dikme", C("#6E5536")) }; c.WoodMinDE00 = 13; });
            StringAssert.StartsWith("ahşap tahta", Fails(cfg, "#9D7B52", kit: "jk").Single(), "TESSEL'de kalasa yakın yüzey kalır");
            CollectionAssert.IsEmpty(Fails(cfg, "#9D7B52", kit: "sa"), "HEADWATER'da ahşap serbest");
            CollectionAssert.IsEmpty(Fails(cfg, "#66696E", kit: "jk"), "TESSEL'in arduvaz grisi geçer");
        }

        [Test]
        public void Rev9Gate_Exceptions_MatchKitAndPart()
        {
            var cfg = Only(c => c.Exceptions = new List<Gate.Rev9Exception>
            {
                new Gate.Rev9Exception { Kit = "sea", Part = "civil", Why = "kiosk" },
                new Gate.Rev9Exception { Kit = "*", Part = "film", Why = "film" },
                new Gate.Rev9Exception { Kit = "na", Part = "bridge", TransparentOnly = true, Why = "köprü filmi" },
                new Gate.Rev9Exception { Kit = "me", Part = "isolated", Material = "e5b_EMBER_duvar2_m1", Why = "varil" },
            });
            Assert.IsNotNull(cfg.ExceptionFor("sea", "civil"));
            Assert.IsNull(cfg.ExceptionFor("na", "civil"), "kiosk yalnız EDDY'de");
            Assert.IsNull(cfg.ExceptionFor("sea", "wall"));
            Assert.IsNotNull(cfg.ExceptionFor("cn", "film"), "'*' her kit");
            Assert.IsNotNull(cfg.ExceptionFor("na", "bridge", opaque: false), "yalnız saydamı kapsayan istisna: saydam yüzey dışarıda");
            Assert.IsNull(cfg.ExceptionFor("na", "bridge", opaque: true), "yalnız saydamı kapsayan istisna: opak yüzey kapıda");
            Assert.IsNotNull(cfg.ExceptionFor("me", "isolated", material: "e5b_EMBER_duvar2_m1"), "malzemeye bağlı istisna: o malzeme dışarıda");
            Assert.IsNull(cfg.ExceptionFor("me", "isolated", material: "e5b_EMBER_duvar2_m3"), "malzemeye bağlı istisna: parçanın öteki malzemesi kapıda");

            // Gerçek kitlerde: kiosk ve saydam yüzeyler kapı dışı (yine de ölçülür)
            var sea = Measured["sea"];
            var kiosk = sea.Single(s => s.Row?.Line == 772);
            Assert.IsNotNull(kiosk.Excluded);
            Assert.IsNotNull(kiosk.Mean, "kapı dışı yüzey de ölçülür");
            Assert.IsTrue(Measured.Values.SelectMany(v => v).Where(s => !s.Opaque).All(s => s.Excluded != null && s.Failures.Count == 0));

            // Film köprüsü (EDDY, WAYPOINT): camı, filmi ve opak çerçevesi kendi istisnasıyla dışarıda (Ek5-S144 (a); yine de ölçülür)
            foreach (var id in new[] { "sea", "na" })
            {
                var bridge = Measured[id].Where(s => s.Parts.Contains("bridge")).ToList();
                Assert.IsNotEmpty(bridge.Where(s => !s.Opaque), id + ": köprünün saydam yüzeyi");
                Assert.IsNotEmpty(bridge.Where(s => s.Opaque), id + ": köprünün opak çerçevesi");
                Assert.IsTrue(bridge.All(s => s.Excluded != null && s.Exception != null && s.Exception.Kit == id && s.Exception.Part == "bridge"),
                    id + ": köprü kendi istisnasıyla dışarıda: " + string.Join(", ", bridge.Select(s => s.Material.name + " " + s.Verdict)));
                Assert.IsTrue(bridge.Where(s => s.Opaque).All(s => s.Mean != null), id + ": çerçeve ölçülür");
            }

            // Ek5-S144'ün öteki yüzeyleri malzemesiyle dışarıda; aynı parçanın öteki malzemeleri kapıda
            foreach (var (id, part, material) in new[] { ("weu", "bridge", "e5b_VERITY_kopru_m0"),
                         ("sa", "logs", "e5b_kural_kereste_yigini_m0"), ("sa", "channel", "e5b_HEADWATER_kanal_3kare_m0") })
            {
                var s = Measured[id].Single(x => x.Material.name == material);
                Assert.IsNotNull(s.Excluded, id + " " + material + ": istisnayla dışarıda");
                Assert.AreEqual(material, s.Exception?.Material, id + " " + material);
                Assert.IsNotNull(s.Mean, id + " " + material + ": yine de ölçülür");
            }
            // Duvar hasarının beş kırık iç yüzü (SonSalter_DuvarHasari §4): kapı hasarlı ve yıkık parçaları ölçer; istisna gerçek bir yüzeyi dışarıda tutar
            foreach (var (id, part, material) in new[] { ("weu", "wallDamaged", "e5b_VERITY_veri_blogu_hasarli_m2"), ("weu", "wallBroken", "e5b_VERITY_veri_blogu_yikik_m8"),
                         ("sea", "wallBroken", "e5b_EDDY_duvar_yikik_m2"), ("eeu", "isolatedBroken", "e5b_QUORUM_duvar2_yikik_m4"), ("me", "isolatedBroken", "e5b_EMBER_duvar2_yikik_m4") })
            {
                var hit = Measured[id].Where(x => x.Material.name == material).ToList();
                Assert.IsNotEmpty(hit, id + " " + material + ": ölçülür");
                Assert.IsTrue(hit.Any(s => s.Parts.Contains(part)), id + " " + material + ": " + part + " parçasında");
                Assert.IsTrue(hit.All(s => s.Excluded != null && s.Exception?.Material == material), id + " " + material + ": istisnayla dışarıda");
            }
            foreach (var part in new[] { "wallDamaged", "wallBroken", "isolatedDamaged", "isolatedBroken" })
                Assert.IsTrue(Measured.Values.SelectMany(v => v).Any(s => s.Parts.Contains(part) && s.Gated), part + " parçasının yüzeyleri kapıda");
            // EMBER varil istifi: kapaklar 0,0025 yükselince (SonSalter_DuvarHasari §5) varillerin üstünde kapak görünür; ana dolgu kapak (m3, tablonun
            // satırı, kapıda), varilin beyaz gövdesi (m1) ne ana dolgu ne tablo satırı, ölçülmez. İstisnası (Ek5-S144 (a)) listede kalır, yüzeyi yok
            var emberLid = Measured["me"].Single(x => x.Material.name == "e5b_EMBER_duvar2_m3");
            Assert.IsTrue(emberLid.Gated, "EMBER ayrık duvarın kapağı kapıda");
            CollectionAssert.Contains(emberLid.FillParts, "isolated", "EMBER ayrık duvarın ana dolgusu kapak");
            Assert.IsFalse(Measured["me"].Any(x => x.Material.name == "e5b_EMBER_duvar2_m1"), "varilin gövdesi ölçülmez");
            Assert.IsTrue(Measured["sa"].Single(x => x.Material.name == "e5b_kural_kereste_yigini_m1").Gated, "kereste yığınının kesiti kapıda");
        }

        // ------------------------------------------------------------------ görünen alan ve kanal tabanı

        /// <summary>Dış normali <paramref name="n"/> olan dikdörtgen yüz: yarı kenarlar <paramref name="u"/> ve n × u yönünde
        /// <paramref name="halfW"/> (ön yüz = Cross(b − a, c − a)).</summary>
        static void Quad(List<Vector3> v, List<int> t, Vector3 center, Vector3 n, Vector3 u, float halfW)
        {
            var w = Vector3.Cross(u.normalized, n) * halfW;
            int i = v.Count;
            v.AddRange(new[] { center - u - w, center - u + w, center + u + w, center + u - w });
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        static Mesh BuildMesh(params (Vector3 center, Vector3 n, Vector3 u, float halfW)[][] submeshes)
        {
            var v = new List<Vector3>();
            var tris = submeshes.Select(faces =>
            {
                var t = new List<int>();
                foreach (var f in faces) Quad(v, t, f.center, f.n, f.u, f.halfW);
                return t;
            }).ToList();
            var mesh = new Mesh { subMeshCount = tris.Count };
            mesh.SetVertices(v);
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            return mesh;
        }

        static Material[] Materials(int n) =>
            Enumerable.Range(0, n).Select(i => new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "test_" + i }).ToArray();

        /// <summary>Birim küp: alt yüz ayrı malzemede. Kameradan görünen yalnız üst, batı ve güney (izdüşüm alanı √½ + ½ + ½); alt yüz görünmez.</summary>
        [Test]
        public void Rev9Gate_VisibleArea_CountsOnlyFacesTheCameraSees()
        {
            var mats = Materials(2);
            var mesh = BuildMesh(
                new[] { (new Vector3(0, 0, 0), Vector3.down, new Vector3(.5f, 0, 0), .5f) },
                new[]
                {
                    (new Vector3(0, 1, 0), Vector3.up, new Vector3(.5f, 0, 0), .5f),
                    (new Vector3(-.5f, .5f, 0), Vector3.left, new Vector3(0, 0, .5f), .5f),
                    (new Vector3(.5f, .5f, 0), Vector3.right, new Vector3(0, 0, .5f), .5f),
                    (new Vector3(0, .5f, -.5f), Vector3.back, new Vector3(.5f, 0, 0), .5f),
                    (new Vector3(0, .5f, .5f), Vector3.forward, new Vector3(.5f, 0, 0), .5f),
                });
            try
            {
                var piece = Gate.Rev9Piece.FromModel(new RaidModelMesh { mesh = mesh, materials = mats });
                var areas = piece.VisibleAreas(Quaternion.Euler(45, 45, 0));
                Assert.IsFalse(areas.ContainsKey(mats[0]), "kutunun altı görünmez");
                Assert.AreEqual(Mathf.Sqrt(.5f) + 1f, areas[mats[1]], 0.03, "üst + batı + güney");
                Assert.AreEqual(2, piece.Materials.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                foreach (var m in mats) UnityEngine.Object.DestroyImmediate(m);
            }
        }

        /// <summary>Kanal: gömülü yüz örten zeminin altında kalır; taban oluğun içinde yukarı bakan en geniş yüzeydir.</summary>
        [Test]
        public void Rev9Gate_ChannelFloor_AndBuriedFaces()
        {
            var mats = Materials(4);
            var mesh = BuildMesh(
                new[] { (new Vector3(0, -.25f, 0), Vector3.up, new Vector3(1.5f, 0, 0), .5f) },   // taban 3 × 1 (oyukta)
                new[] { (new Vector3(0, -.1f, 0), Vector3.up, new Vector3(1.4f, 0, 0), .15f) },   // tava 2,8 × 0,3 (oyukta)
                new[] { (new Vector3(0, .1f, 3f), Vector3.up, new Vector3(3f, 0, 0), 1f) },       // zeminin üstünde, en geniş (6 × 2)
                new[] { (new Vector3(0, -.2f, -2f), Vector3.up, new Vector3(1.5f, 0, 0), .3f) }); // izin dışında, zeminin altında (3 × 0,6)
            try
            {
                var piece = Gate.Rev9Piece.FromModel(new RaidModelMesh { mesh = mesh, materials = mats });
                Assert.AreSame(mats[0], piece.ChannelFloor(m => true), "en geniş, oyukta, yukarı bakan");
                Assert.AreSame(mats[3], piece.ChannelFloor(m => m != mats[0]), "uygun olmayan malzeme atlanır; görünürlüğe bakılmaz");
                Assert.AreSame(mats[1], piece.ChannelFloor(m => m == mats[1] || m == mats[2]));
                Assert.IsNull(piece.ChannelFloor(m => m == mats[2]), "zeminin üstündeki yüz taban değil");

                var open = piece.VisibleAreas(Quaternion.Euler(45, 45, 0));
                Assert.IsTrue(open.ContainsKey(mats[3]), "örten zemin yokken görünür");
                piece.AddFloor(new Rect(-1.5f, -.5f, 3, 1), 0);
                var covered = piece.VisibleAreas(Quaternion.Euler(45, 45, 0));
                Assert.IsFalse(covered.ContainsKey(mats[3]), "izin dışındaki gömülü yüz zeminin altında");
                Assert.IsTrue(covered.ContainsKey(mats[1]), "oyuktaki yüz görünür");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                foreach (var m in mats) UnityEngine.Object.DestroyImmediate(m);
            }
        }

        // ------------------------------------------------------------------ yüzey kümesi

        [Test]
        public void Rev9Gate_SingleSidedCopies_CarryTheirSourceRow()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "e5_WAYPOINT_duvar2_m1_tek_yuz" };
            try
            {
                Assert.AreEqual("e5b_WAYPOINT_duvar2_m1", Gate.Rev9SourceName(m));
                m.name = "e5b_WAYPOINT_duvar2_m1";
                Assert.AreEqual("e5b_WAYPOINT_duvar2_m1", Gate.Rev9SourceName(m));
            }
            finally { UnityEngine.Object.DestroyImmediate(m); }
            Assert.AreEqual(792, Measured["na"].Single(s => s.Material.name == "e5_WAYPOINT_duvar2_m1_tek_yuz").Row.Line);
            Assert.AreEqual(798, Measured["cn"].Single(s => s.Material.name == "e5_PARAGON_duvar_m1_tek_yuz").Row.Line);
        }

        /// <summary>
        /// Her kitte duvarın ana dolgusu ve kanalın tabanı var; kapı ölçülmez; tablo satırı malzemesine eşli. §4.1'in 64 satırından kitlerde
        /// ve ortak parçalarda bulunmayanlar yalnız oyunda bağlı olmayan GLB'ninkiler (EDDY <c>duvar3</c> G8b'nin prefabında); gedik molozları
        /// (773, 785) Ek5-G5'ten beri kitlerin <c>wallRubble</c>'ı.
        /// </summary>
        [Test]
        public void Rev9Gate_SurfaceSet_TableRowsAndMainFill()
        {
            Assert.AreEqual(12, Kits.Count());
            foreach (var kit in Kits)
            {
                var s = Measured[kit.id];
                Assert.IsTrue(s.Any(x => x.FillParts.Contains("wall") && x.Role == Gate.Rev9Role.Wall), kit.id + ": duvarın ana dolgusu");
                var channel = s.Single(x => x.Role == Gate.Rev9Role.Channel);
                Assert.AreEqual(new[] { "channel" }, channel.Parts.ToArray(), kit.id);
                Assert.AreEqual("kanal tabanı", channel.Name, kit.id);
                CollectionAssert.Contains(kit.channelMaterials, channel.Material, kit.id + ": taban kitin kanal malzemesi");
                Assert.IsFalse(s.Any(x => x.Parts.Contains("door")), kit.id + ": kapı ölçülmez");
                Assert.IsTrue(s.Where(x => x.Row != null).All(x => x.Row.Material == Gate.Rev9SourceName(x.Material)), kit.id);
                Assert.IsTrue(s.Where(x => x.Parts.Contains("civil")).All(x => x.Row != null), kit.id + ": sivil sunucudan yalnız tablo satırı");
            }
            Assert.AreEqual(Gate.Rev9Common, Gate.Rev9Owner(Lib.cooling.gameObject));
            Assert.AreEqual("HEADWATER", Gate.Rev9Owner(Lib.logs.gameObject), "kereste yığını tabloda HEADWATER'ın");
            Assert.IsTrue(Measured["sa"].Any(x => x.Parts.Contains("logs")));
            CollectionAssert.AreEquivalent(new[] { "cooling", "pallet" }, Measured[Gate.Rev9Common].SelectMany(x => x.Parts).Distinct());

            var found = new HashSet<int>(Measured.Values.SelectMany(v => v).Where(x => x.Row != null).Select(x => x.Row.Line));
            var missing = Gate.Rev9Table().Where(r => !r.Twin && !found.Contains(r.Line)).Select(r => r.Line).Distinct().OrderBy(l => l);
            Assert.AreEqual(64, Gate.Rev9Table().Where(r => !r.Twin).Select(r => r.Line).Distinct().Count(), "§4.1'in 64 satırı");
            CollectionAssert.AreEqual(new[] { 769, 770 }, missing, "kitlerde olmayan satırlar: EDDY duvar3 (769, 770)");
            foreach (var kit in Kits)
                Assert.IsTrue(Measured[kit.id].Any(x => x.Parts.Contains("rubble") && x.FillParts.Contains("rubble")), kit.id + ": molozun ana dolgusu ölçülür");
        }

        /// <summary>
        /// Kapının ölçüsü (Ek5-G5: 64 nokta) C6'nın tasarım ölçüsüyle aynı (rev9_malzeme.tsv <c>sonra_tasarim</c>), bilgi sütunu (kutu) C6'nın kutu
        /// ölçüsüyle (<c>sonra_kutu</c>): kanal başına en çok bir hex basamağı (yuvarlama; koyu, nötre yakın renkte bir basamak ΔE00 0,7 edebildiği
        /// için karşılaştırma sRGB'de).
        /// </summary>
        [Test]
        public void Rev9Gate_Measure_MatchesC6Table()
        {
            int compared = 0, boxes = 0;
            float Step(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)) * 255;
            foreach (var s in Measured.Values.SelectMany(v => v).Where(x => x.Row != null && x.Mean != null))
            {
                string at = s.Kit + " " + s.Name + " " + s.Material.name + " ";
                if (ColorDE00.TryParseHex(s.Row.TableDesign, out var design))
                {
                    Assert.LessOrEqual(Step(s.Mean.Value, design), 1.5f, at + ColorDE00.Hex(s.Mean.Value) + " ↔ " + s.Row.TableDesign + " (64 nokta)");
                    compared++;
                }
                if (s.BoxMean != null && ColorDE00.TryParseHex(s.Row.TableBox, out var box))
                {
                    Assert.LessOrEqual(Step(s.BoxMean.Value, box), 1.5f, at + ColorDE00.Hex(s.BoxMean.Value) + " ↔ " + s.Row.TableBox + " (kutu)");
                    boxes++;
                }
            }
            Assert.GreaterOrEqual(compared, 50);
            Assert.GreaterOrEqual(boxes, 50);
        }

        /// <summary>
        /// C6'nın muaf satırları da ölçülür. QUORUM perçinli perdesi (64 nokta L* 60,3) kapıda kalır (Ek5-S103); BOREALIS klima ızgarası 64 nokta
        /// ölçüsüyle (L* ~52; kutuyla 56,7) ve öteki muaf satırlar (743, 745, 750, 758, 764, 767, 777, 800) kapıyı geçer (Ek5-S145 (b)).
        /// </summary>
        [Test]
        public void Rev9Gate_C6ExemptRows_Measured()
        {
            var all = Measured.Values.SelectMany(v => v).Where(x => x.Row != null && !x.Row.Twin).ToList();
            var quorum = all.Single(x => x.Row.Line == 775);
            Assert.AreEqual(60.3, quorum.Lab.L, 0.1, "64 nokta");
            Assert.IsTrue(quorum.Failures.Any(f => f.StartsWith("L* ")) && quorum.Failures.Any(f => f.StartsWith("zemine")));
            var borealis = all.Single(x => x.Row.Line == 779);
            Assert.AreEqual(56.7, ColorDE00.FromHex(ColorDE00.Hex(borealis.BoxMean.Value)).L, 0.05, "kutu ölçüsüyle (bilgi) bandın üstünde");
            Assert.IsTrue(borealis.BoxFailures.Any(f => f.StartsWith("L* ")));
            foreach (int line in new[] { 743, 745, 750, 758, 764, 767, 777, 779, 800 })
            {
                var s = all.Single(x => x.Row.Line == line);
                Assert.IsNotNull(s.Mean, ":" + line);
                CollectionAssert.IsEmpty(s.Failures, ":" + line);
            }
        }

        /// <summary>
        /// Bugün kapıda kalan yüzeyler (Ek5-G3a'nın ölçümü) açık sorularla (<see cref="OpenQuestions"/>) bire bir: yeni bir kalan ya da kapanan bir
        /// soru bu testi kırar. Ek5-G3b'nin <c>RaidRoomKitTests.Rev9Gate_EveryKitPasses</c>'i listedeki yüzeyleri ayrı yazar; sorular yanıtlanıp liste
        /// boşalınca bu test kalkar (EveryKitPasses tek başına yeter).
        /// </summary>
        [Test]
        public void Rev9Gate_Remaining_AreOpenQuestions()
        {
            var expected = OpenQuestions;
            var remaining = Measured.Values.SelectMany(v => v).Where(s => s.Failures.Count > 0)
                .ToDictionary(s => s.Kit + " " + s.Material.name, s => string.Join("; ", s.Failures));
            CollectionAssert.AreEquivalent(expected.Keys, remaining.Keys,
                "kalanlar:\n" + string.Join("\n", remaining.Select(kv => kv.Key + ": " + kv.Value)));
            foreach (var id in new[] { "af", "in", "oc", "cn", "me", "na", "ru", "sa", "sea", "weu", "jk" })
                CollectionAssert.IsEmpty(Gate.Rev9Check(Kits.First(k => k.id == id), Lib), id + " geçer");
            CollectionAssert.IsEmpty(Measured[Gate.Rev9Common].SelectMany(s => s.Failures), "ortak parçalar geçer");
        }
    }
}
