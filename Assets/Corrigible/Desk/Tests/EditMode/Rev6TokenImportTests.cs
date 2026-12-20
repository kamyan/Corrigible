using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 6 · Aşama 1 (S11, S12): token içe aktarıcıları. Kaldırılmış düğümler bütün “_was_M_N” bloklarından yeniden
    /// eskiye geri konur (ilk geri koyan kazanır); baskın teması metin değerlerini alır; “_” ile başlayan anahtarlar her düzeyde
    /// atlanır; renk düz hex ya da {hex, alpha} nesnesi olabilir; geri konmayan {"removed": true} düğümü temaya girmez.
    /// Testler çoğunlukla sentetik JSON kullanır; böylece token dosyalarının içeriğinden bağımsızdır.
    /// </summary>
    public class Rev6TokenImportTests
    {
        static string RaidJson => File.ReadAllText(SadeThemeSetup.RaidTokensPath);
        static string SiginakJson => File.ReadAllText(SiginakThemeSetup.TokensPath);

        // Bloklar bilerek eskiden yeniye dizili değil: sıra belge sırasına değil sürüme göre olmalı. “_was_1_10” sürüm olarak
        // “_was_1_4”ten yenidir (sözlük sırasında değil).
        const string RestoreJson = @"{
            ""meta"": { ""version"": ""9.9"" },
            ""grp"": {
                ""x"": { ""removed"": true },
                ""y"": { ""_"": ""KALDIRILDI (Rev6 1.4)"", ""removed"": true, ""why"": ""deneme"" },
                ""z"": 5,
                ""v"": { ""removed"": true },
                ""gone"": { ""_"": ""KALDIRILDI (Rev6 1.4)"", ""removed"": true, ""why"": ""eski değeri yok"" },
                ""obj"": { ""removed"": true }
            },
            ""_was_1_1"":  { ""grp.x"": 1, ""grp.y"": 2, ""grp.z"": 99, ""grp.v"": 1, ""grp.obj"": { ""w"": 11, ""tex"": ""eski"" } },
            ""_was_1_10"": { ""grp.v"": 10 },
            ""_was_1_4"":  { ""grp.x"": 4, ""grp.v"": 4, ""grp.obj"": { ""w"": 44, ""tex"": ""yeni"" } }
        }";

        static bool Matches(string have, string key) => have == key || have.StartsWith(key + ".") || have.StartsWith(key + "[");

        static bool HasKey(TokenTheme t, string key) =>
            t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key)) || t.strings.Any(s => Matches(s.key, key));

        static IEnumerable<string> AllKeys(TokenTheme t) =>
            t.colors.Select(c => c.key).Concat(t.numbers.Select(n => n.key)).Concat(t.strings.Select(s => s.key));

        /// <summary>Anahtarın herhangi bir parçası “_” ile başlıyor mu (“a._not”, “_was_1_3.x”, “b[0]._draws”).</summary>
        static readonly Regex UnderscoreSegment = new Regex(@"(^|[.\]])_");

        static RaidTheme Raid(string json, out SadeThemeSetup.Report report)
        {
            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            report = SadeThemeSetup.FillRaid(theme, json);
            return theme;
        }

        [Test]
        public void RestoreRemoved_NewestBlockWins_OnJson()
        {
            var root = JObject.Parse(RestoreJson);
            SiginakThemeSetup.RestoreRemoved(root);
            Assert.AreEqual(4, (int)root["grp"]["x"], "1.4 bloğu 1.1'den yeni; ilk geri koyan kazanır");
            Assert.AreEqual(2, (int)root["grp"]["y"], "yalnız eski blokta olan düğüm o blokla geri gelir");
            Assert.AreEqual(5, (int)root["grp"]["z"], "kaldırılmamış düğüme eski değer yazılmaz");
            Assert.AreEqual(10, (int)root["grp"]["v"], "sürümler sayı olarak sıralanır (1_10 > 1_4)");
            Assert.AreEqual(44, (int)root["grp"]["obj"]["w"], "nesne değeri de en yeni bloktan");
            Assert.IsTrue(SiginakThemeSetup.IsRemoved(root["grp"]["gone"]), "eski değeri olmayan düğüm kaldırılmış kalır");
            Assert.IsFalse(SiginakThemeSetup.IsRemoved(root["grp"]["x"]));
        }

        [Test]
        public void RestoreRemoved_NewestBlockWins_InBothImporters()
        {
            var raid = Raid(RestoreJson, out var report);
            var siginak = ScriptableObject.CreateInstance<SiginakTheme>();
            try
            {
                Assert.IsEmpty(report.BadHex);
                SiginakThemeSetup.Fill(siginak, RestoreJson);
                foreach (var t in new TokenTheme[] { raid, siginak })
                {
                    string name = t.GetType().Name;
                    Assert.AreEqual(4, t.Number("grp.x", -1), name);
                    Assert.AreEqual(2, t.Number("grp.y", -1), name);
                    Assert.AreEqual(5, t.Number("grp.z", -1), name);
                    Assert.AreEqual(10, t.Number("grp.v", -1), name);
                    Assert.AreEqual(44, t.Number("grp.obj.w", -1), name);
                    Assert.AreEqual("yeni", t.Text("grp.obj.tex"), name);
                    Assert.IsFalse(HasKey(t, "grp.gone"), name + ": geri konmayan kaldırılmış düğüm temaya girmez");
                    Assert.IsFalse(AllKeys(t).Any(k => k.EndsWith(".removed") || k.EndsWith(".why")), name + ": kaldırma işareti sayı ya da metin olmaz");
                    Assert.IsFalse(AllKeys(t).Any(k => UnderscoreSegment.IsMatch(k)), name + ": sürüm blokları ve notlar temaya girmez");
                }
            }
            finally { Object.DestroyImmediate(raid); Object.DestroyImmediate(siginak); }
        }

        [Test]
        public void RaidImport_KeepsTechnicalStrings_SkipsUnderscoreKeys_ReadsHexAlpha()
        {
            const string json = @"{
                ""meta"": { ""version"": ""1.4"", ""note"": ""meta temaya girmez"" },
                ""_new_1_4"": [ ""rules.vinc"" ],
                ""rules"": {
                    ""_not"": ""açıklama"",
                    ""family"": {
                        ""move"": { ""ink"": ""#7A44C8"", ""uiBg"": { ""hex"": ""#9B6BE6"", ""alpha"": 0.16 }, ""solid"": { ""hex"": ""#13909A"" } }
                    },
                    ""vinc"": {
                        ""family"": ""move"", ""pattern"": ""land"", ""glyph"": null,
                        ""tags"": [ ""ilk"", ""ikinci"" ],
                        ""_ref_label"": ""VİNÇ"", ""_ref_card"": ""Konteyner vinci""
                    },
                    ""state"": {
                        ""solid"": { ""flicker"": false, ""alwaysOn"": true },
                        ""next"": { ""dashUnits"": [ 0.117, 0.06 ] }
                    }
                },
                ""kits"": { ""x"": { ""_draws"": ""iç not"", ""wallTop"": ""#112233"", ""rooms"": [ [ ""a"", ""b"" ], [ ""c"" ] ] } }
            }";
            var t = Raid(json, out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renk yok");
                Assert.Greater(report.Strings, 0);

                Assert.AreEqual("land", t.Text("rules.vinc.pattern"));
                Assert.AreEqual("move", t.Text("rules.vinc.family"));
                Assert.AreEqual("", t.Text("rules.vinc.glyph"), "null boş metin olur");
                CollectionAssert.AreEqual(new[] { "ilk", "ikinci" }, t.Texts("rules.vinc.tags"), "metin dizisi anahtar[i]");
                Assert.AreEqual("ilk", t.Text("rules.vinc.tags[0]"));
                Assert.AreEqual("c", t.Text("kits.x.rooms[1][0]"), "iç içe dizi anahtar[i][j]");
                Assert.IsEmpty(t.Texts("rules.vinc.yok"));

                Assert.IsNull(t.Text("rules.vinc._ref_label"), "referans metinleri temaya girmez");
                Assert.IsNull(t.Text("rules._not"));
                Assert.IsNull(t.Text("kits.x._draws"));
                Assert.IsFalse(AllKeys(t).Any(k => UnderscoreSegment.IsMatch(k)), "“_” anahtarı yok: " + string.Join(", ", AllKeys(t).Where(k => UnderscoreSegment.IsMatch(k))));
                Assert.IsFalse(AllKeys(t).Any(k => k.StartsWith("meta")), "meta temaya girmez");

                Assert.IsTrue(t.TryNumber("rules.state.solid.flicker", out var flicker)); Assert.AreEqual(0, flicker);
                Assert.IsFalse(t.Bool("rules.state.solid.flicker", true));
                Assert.IsTrue(t.Bool("rules.state.solid.alwaysOn"));
                Assert.IsTrue(t.Bool("rules.state.yok", true), "eksik anahtarda yedek değer");
                Assert.AreEqual(0.117f, t.Number("rules.state.next.dashUnits[0]"), 1e-5);
                Assert.AreEqual(0.06f, t.Number("rules.state.next.dashUnits[1]"), 1e-5);

                Assert.IsTrue(t.TryGet("rules.family.move.ink", out var ink));
                Assert.AreEqual("7A44C8", ColorUtility.ToHtmlStringRGB(ink)); Assert.AreEqual(1f, ink.a, 1e-4, "düz hex opak");
                Assert.IsTrue(t.TryGet("rules.family.move.uiBg", out var bg));
                Assert.AreEqual("9B6BE6", ColorUtility.ToHtmlStringRGB(bg)); Assert.AreEqual(0.16f, bg.a, 1e-4, "{hex, alpha} nesnesi");
                Assert.IsTrue(t.TryGet("rules.family.move.solid", out var solid));
                Assert.AreEqual("13909A", ColorUtility.ToHtmlStringRGB(solid)); Assert.AreEqual(1f, solid.a, 1e-4, "alfasız nesne opak");
                Assert.AreEqual("112233", ColorUtility.ToHtmlStringRGB(t.Get("kits.x.wallTop")));
                Assert.IsFalse(t.TryText("rules.family.move.uiBg", out _), "renk nesnesi metne düşmez");
            }
            finally { Object.DestroyImmediate(t); }
        }

        [Test]
        public void RaidImport_ReportsUnreadableHex()
        {
            const string json = @"{ ""a"": { ""short"": ""#12"", ""obj"": { ""hex"": ""#XYZXYZ"", ""alpha"": 0.5 }, ""ok"": ""#A9520A"" } }";
            var t = Raid(json, out var report);
            try
            {
                Assert.AreEqual(2, report.BadHex.Count, string.Join(", ", report.BadHex));
                Assert.IsTrue(report.BadHex.Any(b => b.StartsWith("a.short")));
                Assert.IsTrue(report.BadHex.Any(b => b.StartsWith("a.obj")));
                Assert.IsNull(t.Text("a.short"), "“#” ile başlayan bozuk renk metne düşmez");
                Assert.AreEqual("A9520A", ColorUtility.ToHtmlStringRGB(t.Get("a.ok")));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Gerçek baskın tokenları: okunamayan renk yok, “_” anahtarı ve kaldırma işareti temaya girmez, metinler gelir.</summary>
        [Test]
        public void RaidTokens_RealFile_ImportsCleanly()
        {
            var t = Raid(RaidJson, out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler: " + string.Join(", ", report.BadHex));
                Assert.Greater(t.strings.Count, 0, "baskın teması metin değerlerini alır (S11)");
                var bad = AllKeys(t).Where(k => UnderscoreSegment.IsMatch(k)).ToList();
                Assert.IsEmpty(bad, "temaya giren “_” anahtarları: " + string.Join(", ", bad.Take(20)));
                Assert.IsFalse(AllKeys(t).Any(k => k.EndsWith(".removed")), "kaldırma işaretleri temaya girmez");

                // “_was_M_N”de eski değeri olan her kaldırılmış düğüm temada eski değeriyle durur; restore: false olanlar (Ek 5'te okuyansız kalanlar;
                // Ek5-V100, Ek5-Za) geri konmaz
                var root = JObject.Parse(RaidJson);
                var missing = new List<string>();
                foreach (var block in root.Properties().Where(p => Regex.IsMatch(p.Name, @"^_was_\d+_\d+$") && p.Value is JObject))
                    foreach (var p in ((JObject)block.Value).Properties())
                    {
                        if (p.Name.StartsWith("_")) continue;
                        var live = p.Name.Split('.').Aggregate((JToken)root, (n, k) => n is JObject o ? o[k] : null);
                        if (SiginakThemeSetup.IsRemoved(live) && SiginakThemeSetup.Restorable(live) && Yields(p.Value) && !HasKey(t, p.Name)) missing.Add(p.Name);
                    }
                Assert.IsEmpty(missing.Distinct(), "geri konmayan kaldırılmış düğümler: " + string.Join(", ", missing.Distinct()));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Gerçek Sığınak tokenları: metin tablosu tabana taşındıktan sonra da “_” anahtarı ve kaldırma işareti yok.</summary>
        [Test]
        public void SiginakTokens_RealFile_StringsOnBase()
        {
            var t = ScriptableObject.CreateInstance<SiginakTheme>();
            try
            {
                var report = SiginakThemeSetup.Fill(t, SiginakJson);
                Assert.IsEmpty(report.BadHex);
                TokenTheme asBase = t;
                Assert.Greater(asBase.strings.Count, 0, "metinler TokenTheme.strings'te");
                // Asset'teki metinler taban sınıf alanına taşındıktan sonra da duruyor (serileştirme alanı korunmuş)
                CollectionAssert.AreEquivalent(asBase.strings.Select(x => x.key + "=" + x.value), SiginakTheme.Active.strings.Select(x => x.key + "=" + x.value));
                Assert.IsFalse(AllKeys(t).Any(k => UnderscoreSegment.IsMatch(k)), "“_” anahtarı temaya girmez");
                Assert.IsFalse(AllKeys(t).Any(k => k.EndsWith(".removed")), "kaldırma işaretleri temaya girmez");
                // 1.1 ve 1.3 bloklarının ikisinde de olan düğüm 1.3 değerini alır (yeniden eskiye)
                Assert.IsTrue(t.TryType("roomCardNameTex", out var name)); Assert.AreEqual(84, name.size);
                Assert.IsTrue(t.TryType("roomCardLineTex", out var line)); Assert.AreEqual(68, line.size);
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Eski değer temaya bir şey verir mi (yalnız “_” notlarından ya da null'dan oluşan değer vermez).</summary>
        static bool Yields(JToken v) => v is JValue jv
            ? jv.Type != JTokenType.Null
            : v.Children().Any(c => c is JProperty p ? !p.Name.StartsWith("_") && Yields(p.Value) : Yields(c));
    }
}
