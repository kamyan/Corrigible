using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Sığınak Aşama 1 (ilk tur ve Revizyon 2): token içe aktarımı, font glifleri ve sprite içe aktarma ayarları.</summary>
    public class SiginakFoundationTests
    {
        static string Json => File.ReadAllText(SiginakThemeSetup.TokensPath);
        static string RaidJson => File.ReadAllText(SadeThemeSetup.RaidTokensPath);

        static RaidTheme FreshRaid()
        {
            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            SadeThemeSetup.FillRaid(theme, RaidJson);
            return theme;
        }

        /// <summary>JSON alt ağacında temaya girecek bir değer (sayı ya da renk) var mı; yalnız metin taşıyan dallar atlanır.</summary>
        static bool HasValue(JToken t) => t is JValue v
            ? v.Type == JTokenType.Integer || v.Type == JTokenType.Float || v.Type == JTokenType.Boolean || v.Type == JTokenType.String && ((string)v).StartsWith("#")
            : !(SiginakThemeSetup.IsRemoved(t) && !SiginakThemeSetup.Restorable(t)) && t.Children().Any(c => c is JProperty p ? !p.Name.StartsWith("_") && HasValue(p.Value) : HasValue(c));

        static SiginakTheme Fresh(out SiginakThemeSetup.Report report)
        {
            var theme = ScriptableObject.CreateInstance<SiginakTheme>();
            report = SiginakThemeSetup.Fill(theme, Json);
            return theme;
        }

        static bool HasKey(SiginakTheme t, string key) =>
            t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key)) || t.strings.Any(s => Matches(s.key, key));

        /// <summary>Yol kaldırılmış bir düğümün kendisi ya da altı mı ve o düğüm temaya geri konmuyor mu (<c>restore: false</c>; Ek5-F10). Eski sürümlerin
        /// listeleri yolu tutar; dosyada değeri, temada karşılığı yoktur, son değeri kaldıran sürümün <c>_was</c>'ındadır.</summary>
        static bool Gone(JObject root, string path)
        {
            JToken node = root;
            foreach (var key in path.Split('.'))
            {
                node = (node as JObject)?[key];
                if (SiginakThemeSetup.IsRemoved(node) && !SiginakThemeSetup.Restorable(node)) return true;
            }
            // bütün alt yolları kalkan düğüm (board.colors.orderSlot)
            var children = (node as JObject)?.Properties().Where(p => !p.Name.StartsWith("_")).Select(p => p.Value).ToList();
            return children != null && children.Count > 0 && children.All(c => SiginakThemeSetup.IsRemoved(c) && !SiginakThemeSetup.Restorable(c));
        }

        static bool Matches(string have, string key) => have == key || have.StartsWith(key + ".") || have.StartsWith(key + "[");

        [Test]
        public void Tokens_AllColorsParse()
        {
            var theme = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                int hexInJson = 0;
                void Count(JToken t, bool skip)
                {
                    if (skip) return;
                    // Ek5-F9c: kurucuların boya ızgaraları (board.k4v8.*.look, .paint) temaya girmez
                    if (t is JObject o) foreach (var p in o.Properties()) Count(p.Value, p.Name.StartsWith("_") || p.Name == "meta" || p.Name == "reuse" || SiginakThemeSetup.BuilderOnly(o.Path, p.Name));
                    else if (t is JArray a) foreach (var x in a) Count(x, false);
                    else if (t is JValue v && v.Type == JTokenType.String && ((string)v).StartsWith("#")) hexInJson++;
                }
                Count(JObject.Parse(Json), false);
                // Her renk yazısı bir renk anahtarı ya da gölge katmanı olur (dal dışındaki gölgeler ikisi birden)
                int parsed = theme.colors.Count + theme.shadows.Sum(s => s.layers.Length);
                Assert.GreaterOrEqual(parsed, hexInJson, "JSON'daki renklerin hepsi temaya girmeli");
                Assert.IsFalse(theme.colors.Any(c => c.color == Color.magenta), "eflatun renk");
                Assert.IsNotNull(JObject.Parse(Json).SelectToken("board.k4v8.surface.frame.look"), "ızgaralar token dosyasında");
                foreach (var key in theme.colors.Select(c => c.key).Concat(theme.numbers.Select(n => n.key)).Concat(theme.strings.Select(s => s.key)))
                    Assert.IsFalse(key.StartsWith("board.k4v8.") && (key.Contains(".look[") || key.Contains(".paint.")), "kurucunun boya ızgarası temada: " + key);
            }
            finally { Object.DestroyImmediate(theme); }
        }

        [Test]
        public void Tokens_EveryNewPathResolves()
        {
            var theme = Fresh(out _);
            try
            {
                var paths = ((JArray)JObject.Parse(Json)["_new"]).Select(p => (string)p).ToList();
                Assert.Greater(paths.Count, 250);
                var missing = paths.Where(p =>
                    p.StartsWith("colors.") ? !HasKey(theme, p.Substring(7)) :
                    p.StartsWith("type.") ? !theme.type.Any(t => t.role == p.Substring(5)) :
                    p.StartsWith("shadows.") ? !theme.shadows.Any(s => s.key == p.Substring(8)) :
                    !HasKey(theme, p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan yeni tokenlar: " + string.Join(", ", missing));
            }
            finally { Object.DestroyImmediate(theme); }
        }

        [Test]
        public void Tokens_ReusedSadeKeysExist()
        {
            var sade = SadeTheme.Active;
            Assert.IsNotNull(sade);
            var reuse = (JArray)JObject.Parse(Json)["reuse"]["colors"];
            var missing = reuse.Select(r => (string)r).Where(k => k.EndsWith(".*")
                ? !sade.colors.Any(c => c.key.StartsWith(k.Substring(0, k.Length - 1)))
                : !sade.TryGet(k, out _) && !sade.colors.Any(c => c.key.StartsWith(k + "["))).ToList();   // [gövde, kenar] çiftleri
            Assert.IsEmpty(missing, "Sade temasında olmayan ortak anahtarlar: " + string.Join(", ", missing));
            foreach (var shadow in new[] { "card", "hoverCard", "plaque", "eventSlip", "topButton", "action", "actionHover" })
                Assert.IsNotEmpty(sade.Shadow(shadow), "Sade gölgesi: " + shadow);
        }

        [Test]
        public void Tokens_SpotValues()
        {
            var t = Fresh(out _);
            try
            {
                Assert.AreEqual("B8955A", ColorUtility.ToHtmlStringRGB(t.ColorOf("brass.metal")));
                Assert.AreEqual(0.3f, t.ColorOf("crt.scanline").a, 1e-4);
                Assert.AreEqual("6E5A40", ColorUtility.ToHtmlStringRGB(t.ColorOf("bunker.soil[0]")));
                Assert.AreEqual("D9C08B", ColorUtility.ToHtmlStringRGB(t.ColorOf("ui.folder[0]")));
                Assert.AreEqual("round", t.Text("stamp.free.edge"));
                Assert.AreEqual("1A4789", ColorUtility.ToHtmlStringRGB(t.ColorOf("stamp.free")));
                Assert.AreEqual(5, t.Number("mapLiberation.frontContour.width"));
                Assert.AreEqual(-45, t.Number("mapLiberation.occupiedHatch[1].angle"));
                // Ek 4 · E4 adım 9a (S57): okra tarama, iki yön de α 0,26 (planın 0,40'ı 9b kalibrasyonunda × 0,65; 1.4: 0,32; _was_1_5)
                Assert.AreEqual(0.26f, t.ColorOf("mapLiberation.occupiedHatch[1]").a, 1e-4);
                Assert.AreEqual(new Vector3(0, 1.52f, -0.15f), t.Vector("cameras.K1.pos"));
                Assert.AreEqual(56.7f, t.Number("cameras.K1.fovV"), 1e-4);
                Assert.AreEqual(0.36f, t.Number("materials.brass.roughness"), 1e-4);
                Assert.AreEqual("A6E8B8", ColorUtility.ToHtmlStringRGB(t.ColorOf("materials.crtScreen.emissive")));
                Assert.AreEqual(1, t.Number("lights.bulb.shadows"));
                Assert.AreEqual(4, t.Number("motion.coverAutoCloseS"));
                Assert.AreEqual(new Vector2(960, 44), new Vector2(t.Number("space.telexStrip.w"), t.Number("space.telexStrip.h")), "alt teleks şeridi (Rev6 1.4)");
                Assert.IsTrue(t.TryType("plateLabel", out var plate));
                Assert.AreEqual(DeskFont.CpBold, plate.font); Assert.AreEqual(16, plate.size); Assert.AreEqual(0.06f, plate.letterSpacingEm, 1e-4);
                Assert.IsTrue(t.TryType("analystNote", out var note)); Assert.AreEqual(DeskFont.KalamBold, note.font);
                Assert.IsTrue(t.TryType("sectorName", out var sector)); Assert.AreEqual(DeskFont.LfSemiBold, sector.font);
                Assert.IsTrue(t.TryType("wallStencil", out var stencil)); Assert.AreEqual(DeskFont.StencilExtraBold, stencil.font, "Big Shoulders Stencil (Revizyon 3)");
                Assert.IsFalse(t.strings.Any(x => x.key == "type.wallStencil.fallback"), "eşlenen ailede yedek notu yok");
                Assert.IsTrue(t.TryType("hoverTitle", out _), "ortak rol Sade'den okunur");
                var report = t.Shadow("report");
                Assert.AreEqual(1, report.Length); Assert.AreEqual(new Vector2(5, 7), report[0].offset); Assert.AreEqual(0.45f, report[0].color.a, 1e-4);
                Assert.IsNotEmpty(t.Shadow("hoverCard"), "ortak gölge Sade'den okunur");
                Assert.AreEqual("1E1B16", ColorUtility.ToHtmlStringRGB(t.ColorOf("ink")), "ortak renk Sade'den okunur");
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Resources'taki asset JSON'la güncel olmalı (token değişince “Tokenları içe aktar” çalıştırılmalı).</summary>
        [Test]
        public void Tokens_AssetIsUpToDate()
        {
            var asset = SiginakTheme.Active;
            Assert.IsNotNull(asset, "Resources/SiginakTheme.asset yok");
            var fresh = Fresh(out _);
            try
            {
                CollectionAssert.AreEquivalent(fresh.colors.Select(c => c.key + "=" + c.color), asset.colors.Select(c => c.key + "=" + c.color));
                CollectionAssert.AreEquivalent(fresh.numbers.Select(n => n.key + "=" + n.value), asset.numbers.Select(n => n.key + "=" + n.value));
                CollectionAssert.AreEquivalent(fresh.strings.Select(s => s.key + "=" + s.value), asset.strings.Select(s => s.key + "=" + s.value));
                CollectionAssert.AreEquivalent(fresh.type.Select(s => s.role + s.font + s.size), asset.type.Select(s => s.role + s.font + s.size));
                Assert.AreEqual(fresh.shadows.Count, asset.shadows.Count);
            }
            finally { Object.DestroyImmediate(fresh); }
        }

        /// <summary>Revizyon 2 (token 1.1): “_new_1_1” listesindeki her yol temada karşılık bulur.</summary>
        [Test]
        public void Tokens_Rev2NewPathsResolve()
        {
            var theme = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "Revizyon 6 Aşama 1 (1.3: Revizyon 3 + ek 11-05)");
                var paths = ((JArray)root["_new_1_1"]).Select(p => (string)p).ToList();
                Assert.AreEqual(87, paths.Count);
                // Ek 4 · E6: son raporun kalkan göstergelerinin ve işaretlerinin yolları silindi (_changed_1_6)
                var gone = paths.Where(p => Gone(root, p)).ToList();
                CollectionAssert.IsSubsetOf(new[] { "type.finalStamp", "type.finalCause", "type.finalIndicator", "motion.finalMarkS" }, gone, "E6'da kalkanlar");
                var missing = paths.Except(gone).Where(p =>
                    p.StartsWith("colors.") ? !HasKey(theme, p.Substring(7)) :
                    p.StartsWith("type.") ? !theme.type.Any(t => t.role == p.Substring(5)) :
                    p.StartsWith("shadows.") ? !theme.shadows.Any(s => s.key == p.Substring(8)) :
                    !HasKey(theme, p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.1 tokenları: " + string.Join(", ", missing));
            }
            finally { Object.DestroyImmediate(theme); }
        }

        /// <summary>
        /// Revizyon 2: “_changed_1_1”in dokuz değeri yenidir, eski değerler (“_was_1_1”) temaya girmez. Listede olmayan iki farkta
        /// projenin değeri korunur (IMPLEMENTATION_MAP › Kararlar 3): taskHead 14 px (punto kuralı), K6a pozu sahnedeki.
        /// </summary>
        [Test]
        public void Tokens_Rev2ChangedValues()
        {
            var t = Fresh(out _);
            try
            {
                var root = JObject.Parse(Json);
                var changed = ((JArray)root["_changed_1_1"]).Select(p => (string)p).ToList();
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_1"]).Properties().Select(p => p.Name));
                Assert.IsFalse(t.colors.Any(c => c.key.StartsWith("_")) || t.numbers.Any(n => n.key.StartsWith("_")), "eski değerler temaya girmemeli");

                Assert.AreEqual("E9DDBE", ColorUtility.ToHtmlStringRGB(t.ColorOf("counter.tenths")), "onda bir çarkı açık renk");
                Assert.AreEqual("D4B06E", ColorUtility.ToHtmlStringRGB(t.ColorOf("counter.decimalDot")));
                Assert.IsTrue(t.TryType("stamp", out var stamp)); Assert.AreEqual(14, stamp.size); Assert.AreEqual(0.04f, stamp.letterSpacingEm, 1e-4);
                Assert.IsTrue(t.TryType("roomCardNameTex", out var name)); Assert.AreEqual(84, name.size);
                Assert.IsTrue(t.TryType("roomCardLineTex", out var line)); Assert.AreEqual(68, line.size);
                // Rev6 3.10 (K23): görev fişi 600 px (eski 432 _was_1_4'te)
                Assert.AreEqual(600, t.Number("space.slipW.tr")); Assert.AreEqual(600, t.Number("space.slipW.en"));
                Assert.AreEqual(new Vector2(72, 28), t.Vector2Of("space.deltaTag"));
                Assert.AreEqual(540, t.Number("space.reportW"));
                Assert.AreEqual(0.25f, t.Number("motion.stringS"), 1e-4);

                Assert.IsTrue(t.TryType("taskHead", out var task)); Assert.AreEqual(14, task.size, "ikincil yazı ≥ 14 px");
                Assert.AreEqual(new Vector3(0.32f, 1.28f, 0.36f), t.Vector("cameras.K6a.pos"));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Revizyon 2: baskın tokenları 1.1; yeni grupların sayı ve renkleri temaya girer, on bir değişen grup yeni değerini verir.</summary>
        [Test]
        public void RaidTokens_Rev2()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "Revizyon 6 Aşama 1 (1.3: Revizyon 3 + ek 11-05)");
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key));
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_1"]).Select(p => (string)p).ToList();
                Assert.AreEqual(13, paths.Count);
                // Ek5-Za: TUR şeridi, evre çipi, sonuç ve KURALLAR kartının eski grupları okuyansız kalınca temadan çıktı (restore: false; Gone)
                var missing = paths.Where(p => !Gone(root, p)).Where(p => At(p) == null || HasValue(At(p)) && !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.1 tokenları: " + string.Join(", ", missing));
                var changed = ((JArray)root["_changed_1_1"]).Select(p => (string)p).ToList();
                Assert.AreEqual(11, changed.Count);
                Assert.IsEmpty(changed.Where(p => !Has(p) && !Gone(root, p)), "değişen gruplar temada olmalı");
                Assert.IsFalse(t.colors.Any(c => c.key.StartsWith("_")) || t.numbers.Any(n => n.key.StartsWith("_")), "eski değerler temaya girmemeli");

                Assert.AreEqual(24, t.Number("labels.hpTag.heightPx"));
                Assert.AreEqual(11, t.Number("labels.hpTag.pip.sizePx"));
                Assert.AreEqual(28, t.Number("labels.orderFlag.heightPx"));
                Assert.AreEqual(3.4f, t.Number("intents.fire.strokePx"), 1e-4);
                Assert.AreEqual(14, t.Number("intents.melee.arcRisePx[0]")); Assert.AreEqual(26, t.Number("intents.melee.arcRisePx[1]"));
                // Baskın HUD'u Rev6 1.4'te yeniden yerleşti (TABLOLAR Token; eski değerler _was_1_4'te)
                Assert.AreEqual(300, t.Number("layout1080.teamCards[0][2]")); Assert.AreEqual(920, t.Number("layout1080.teamCards[2][1]"));
                Assert.AreEqual(6, t.Number("layout1080.teamCardSelectedLiftPx"));
                Assert.AreEqual(392, t.Number("layout1080.targetForm[2]"));
                Assert.AreEqual(248, t.Number("layout1080.endTurnButton[2]"));
                Assert.AreEqual(116, t.Number("layout1080.undoButton[2]"));
                Assert.AreEqual(1780, t.Number("layout1080.retreatButton[0]"));
                Assert.AreEqual("C9A36B", ColorUtility.ToHtmlStringRGB(t.Get("panel.plywood.top")));
                Assert.AreEqual(1528, t.Number("trainingNote.rect[0]"), "rehber notu sağ sütunda (Rev6 1.4)");
                // Ek 4 · E5 B2 (Ek4-S7): oyunun baskın kamerası raid_tokens › camera'yı okur (SadeRaidCameraFraming). Ek 5 · Ek5-B1: 114,905 px/birim;
                // Ek 4'ün 89,27'si _was_1_6'da, 1.4'ün 88,388'i _was_1_5'te. tokens_sade › raid.camera (132,58) yalnız DeskGame'in CRT dalış
                // ızgarasınındır, değişmez (Ek4-S147)
                Assert.AreEqual(114.905f, t.Number("camera.pixelsPerUnitAt1080"), 1e-3);
                Assert.AreEqual(89.27f, (float)root["_was_1_6"]["camera.pixelsPerUnitAt1080"], 1e-3);
                Assert.AreEqual(88.388f, (float)root["_was_1_5"]["camera.pixelsPerUnitAt1080"], 1e-3);
                Assert.AreEqual(132.58f, SadeTheme.Active.Number("raid.camera.pixelsPerUnitAt1080"), 1e-3);
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>1.2 eki yalnız ekleme: üç makine, dört niyet, kopyalama halkası, etiketteki zırh, bölge özelliği işaretleri.</summary>
        [Test]
        public void RaidTokens_Rev2Addendum12()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key));
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_2"]).Select(p => (string)p).ToList();
                Assert.AreEqual(21, paths.Count);
                Assert.IsEmpty(paths.Where(p => At(p) == null), "1.2 listesinde olup dosyada olmayan yollar");
                var missing = paths.Where(p => HasValue(At(p)) && !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.2 tokenları: " + string.Join(", ", missing));

                Assert.AreEqual(0.53f, t.Number("materials3d.armorDrone.topZ"), 1e-4);
                Assert.AreEqual("9A9C98", ColorUtility.ToHtmlStringRGB(t.Get("materials3d.armorDrone.armourBand.color")));
                Assert.AreEqual(7, t.Number("materials3d.bomber.horns.count"));
                Assert.AreEqual(0.45f, t.Number("materials3d.replicator.miniDrone.scale"), 1e-4);
                Assert.AreEqual(0.4f, t.Number("intents.lob.arcRise.ratioOfChord"), 1e-4);
                Assert.AreEqual(90, t.Number("intents.lob.arcRise.minPx"));
                Assert.AreEqual(3.2f, t.Number("intents.shield.gapPx"), 1e-4);
                Assert.AreEqual(4, t.Number("intents.clone.dashPx[1]"));
                Assert.AreEqual(12, t.Number("marks.ghostWake.dashes"));
                Assert.AreEqual(12.5f, t.Number("labels.hpTag.armorIcon.sizePx[1]"), 1e-4);
                // Zarar vermeyen niyetler kırmızı değil (S9 kuralı); onarım 1.1'deki gibi kaldı
                foreach (var key in new[] { "intents.shield.color", "intents.clone.color", "marks.ghostWake.color", "intents.nonHarmful.color" })
                    Assert.AreEqual("854005", ColorUtility.ToHtmlStringRGB(t.Get(key)), key);
                Assert.AreEqual("B8241A", ColorUtility.ToHtmlStringRGB(t.Get("intents.lob.color")));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Revizyon 3 + ek 11-05 (token 1.3): “_new_1_3”teki her yol temada karşılık bulur. Kartlı oyundan kaldırılan 26 düğüm
        /// eski değerleriyle (“_was_1_3”) temada kalır, çünkü eski yol onları okur (Rev3 IMPLEMENTATION_MAP › Soru 5);
        /// kaldırılmamış değişiklikler (K4 kamerası) yeni değerini verir.
        /// </summary>
        [Test]
        public void Tokens_Rev3()
        {
            var t = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_3"]).Select(p => (string)p).ToList();
                Assert.AreEqual(117, paths.Count);
                var missing = paths.Where(p => At(p) == null ||
                    (p.StartsWith("colors.") ? !HasKey(t, p.Substring(7)) :
                     p.StartsWith("type.") ? !t.type.Any(x => x.role == p.Substring(5)) :
                     HasValue(At(p)) && !HasKey(t, p))).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.3 tokenları: " + string.Join(", ", missing));

                Assert.AreEqual(0.55f, t.Number("lights.roomBulb.k4Scale"), 1e-4, "kaldırılan düğüm eski değeriyle");
                Assert.AreEqual("C0281C", ColorUtility.ToHtmlStringRGB(t.ColorOf("door.fatalRoomLight")), "eski yolun ölümcül kapı ışığı");
                Assert.AreEqual(0.12f, t.Number("motion.summaryStaggerS"), 1e-4);
                Assert.IsFalse(t.numbers.Any(n => n.key.EndsWith(".removed")), "kaldırma işaretleri temaya girmemeli");

                // Rev6 A3 · K4 (S73): pano büyüdü, K4 bütün panoyu teleks şeridinin üstünde gösterir (1,235 px/mm). Ek 4 · E3 11.1 (cevap Q1 C):
                // pano × 0,918, kamera 10,65 cm geri (1,132 px/mm); fovV sahne değeri 41 (1.4'ün 42,5'i bayattı); 1.4 değerleri _was_1_5'te
                Assert.AreEqual(new Vector3(0.135f, 1.159f, -1.29f), t.Vector("cameras.K4.localPos"), "K4 panoya bağlı (E3 11.1)");
                Assert.AreEqual(41f, t.Number("cameras.K4.fovV"), 1e-4);
                Assert.AreEqual(-1.1835f, (float)root["_was_1_5"]["cameras.K4.localPos"][2], 1e-5f, "1.4 değeri");
                Assert.AreEqual(42.5f, (float)root["_was_1_5"]["cameras.K4.fovV"], 1e-4f, "1.4 değeri");
                Assert.AreEqual(10, t.Number("board.limits.people"));
                Assert.AreEqual(60, t.Number("board.limits.rationCap"));
                // 1.3'ün kişi kartı 80 × 120 mm; 1.4'te 84 × 128 (Tokens_Rev6), eski değer _was_1_4'te
                CollectionAssert.AreEqual(new[] { 80, 120 }, ((JArray)root["_was_1_4"]["cards.sizesMm.person"]).Select(x => (int)x));
                Assert.AreEqual(0.35f, t.Number("shiftClose.slip.exitS"), 1e-4);
                Assert.AreEqual("PLAN KİLİTLİ", t.Text("board.plates.tr.flapB"));
                Assert.AreEqual("PLAN LOCKED", t.Text("board.plates.en.flapB"));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>“_pending_1_4” kayıtlarının biçimi: {value, stage "A2"…"A8", why}; yolun üst düğümü
        /// dosyada var ve bekleyen değer henüz canlı yolda değil (aşamasında taşınır, kayıt silinir).</summary>
        static void AssertPending(JObject root, string file)
        {
            JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
            var pending = root["_pending_1_4"] as JObject;
            Assert.IsNotNull(pending, file + ": _pending_1_4");
            foreach (var p in pending.Properties())
            {
                var entry = p.Value as JObject;
                Assert.IsNotNull(entry, file + ": " + p.Name);
                Assert.IsNotNull(entry["value"], file + ": " + p.Name + ".value");
                StringAssert.IsMatch(@"^A[2-8]$", (string)entry["stage"], file + ": " + p.Name + ".stage");
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)entry["why"]), file + ": " + p.Name + ".why");
                int dot = p.Name.LastIndexOf('.');
                if (dot > 0) Assert.IsNotNull(At(p.Name.Substring(0, dot)), file + ": " + p.Name + " üst düğümü yok");
                var live = At(p.Name);
                Assert.IsFalse(live != null && JToken.DeepEquals(live, entry["value"]), file + ": " + p.Name + " zaten canlı yolda; kaydı sil");
            }
        }

        /// <summary>
        /// Revizyon 6 · Aşama 1 (token 1.4): “_new_1_4”teki her yol temada karşılık bulur; “_changed_1_4” = “_was_1_4” anahtarları;
        /// kaldırılan düğümler (ustalık pip yarıçapı) eski değerleriyle temada kalır (S12), <c>restore: false</c> olanlar (Rev6 A3 · K4: EĞİTİM
        /// plakası, cebi ve konuları) geri konmaz; değişenler yeni değerini,
        /// bugün okunan ve sahneyle ya da testle kilitli olanlar (“_pending_1_4”) eski değerini verir (D1).
        /// </summary>
        [Test]
        public void Tokens_Rev6()
        {
            var t = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                Assert.AreEqual("1.4", (string)root["meta"]["version"]);
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_4"]).Select(p => (string)p).ToList();
                Assert.AreEqual(159, paths.Count, "Aşama 1: 47, Aşama 2 (menü): +23, Aşama 3: +1 (colors.counterPlate); Rev6 A3 grupları: " +
                    "k1 +7 (exposure.window.*), k23 +14 (fiş ve pafta), k4-kart +15 (kişi kartı), k4-pano +19 (gelişim, iş emri yuvaları, personFile.readPose), " +
                    "k6 +11 (ekran fişi, EVRAK), k8-mekan +1 (layout3d.door.swingOut; drawerSpot zaten 1.4'te, admission.docDrawer _changed_1_4'te), " +
                    "k8-okuma +18 (tutanak, type.readCard*), k9 +3 (cabinet.controls.menuButton, colors.report.opDim, space.opReport)");
                var missing = paths.Where(p => !Gone(root, p)).Where(p => At(p) == null ||
                    (p.StartsWith("colors.") ? !HasKey(t, p.Substring(7)) :
                     p.StartsWith("type.") ? !t.type.Any(x => x.role == p.Substring(5)) :
                     HasValue(At(p)) && !HasKey(t, p))).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.4 tokenları: " + string.Join(", ", missing));

                var changed = ((JArray)root["_changed_1_4"]).Select(p => (string)p).ToList();
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_4"]).Properties().Select(p => p.Name));
                Assert.IsEmpty(changed.Where(p => At(p) == null && !Gone(root, p)), "değişen yollar dosyada olmalı");
                AssertPending(root, "tokens_siginak.json");

                // Kaldırılanlar eski değeriyle (en yeni _was_1_N'den); restore:false olan geri konmaz (Rev6 A3 · K4: EĞİTİM sahneden silindi)
                Assert.IsTrue(string.IsNullOrEmpty(t.Text("board.plates.tr.egit")), "restore:false: kaldırılan düğüm geri konmaz");
                Assert.IsTrue(string.IsNullOrEmpty(t.Text("board.plates.en.egit")), "restore:false: kaldırılan düğüm geri konmaz");
                Assert.IsFalse(t.numbers.Any(n => n.key.StartsWith("board.layoutMm.pockets.egit") || n.key.StartsWith("board.layoutMm.topics")), "EĞİTİM cebi ve konuları temada yok");
                Assert.IsFalse(HasKey(t, "cards.person"), "Ek5-F10: kişi kartının ölçüleri kalktı (fiş board.k4v8.slip)");
                Assert.IsFalse(t.numbers.Any(n => n.key.EndsWith(".removed")), "kaldırma işaretleri temaya girmemeli");

                // Değişenler
                Assert.IsTrue(t.TryType("edgeLine", out var edge)); Assert.AreEqual(19, edge.size, "§4: 18 değil 19 px"); Assert.AreEqual(0.04f, edge.letterSpacingEm, 1e-4);
                Assert.IsTrue(t.TryType("telexMessage", out var msg)); Assert.AreEqual(19, msg.size); Assert.AreEqual(DeskFont.CpRegular, msg.font);
                Assert.IsTrue(t.TryType("telexCode", out var code)); Assert.AreEqual(19, code.size); Assert.AreEqual(0.026f, code.letterSpacingEm, 1e-4);
                Assert.IsTrue(t.TryType("telexKind", out var kind)); Assert.AreEqual(DeskFont.CpBold, kind.font); Assert.AreEqual(19, kind.size);
                Assert.IsTrue(t.TryType("trainingNote", out var guideNote)); Assert.AreEqual(DeskFont.KalamRegular, guideNote.font); Assert.AreEqual(19, guideNote.size);
                Assert.IsTrue(t.TryType("readCardHead", out var head)); Assert.GreaterOrEqual(head.size, 14, "ikincil yazı ≥ 14 px");
                Assert.AreEqual(376, t.Number("space.trainingNoteW"));
                Assert.AreEqual(new Vector4(480, 1021, 960, 44), new Vector4(t.Number("space.telexStrip.x"), t.Number("space.telexStrip.y"),
                    t.Number("space.telexStrip.w"), t.Number("space.telexStrip.h")));
                Assert.AreEqual(176.6f, t.Number("cards.sizesMm.person[0]"), 1e-4f, "Ek5-F3: fiş 200 × 116 px"); Assert.AreEqual(102.4f, t.Number("cards.sizesMm.person[1]"), 1e-4f);
                Assert.AreEqual(5, (int)root["_was_1_6"]["cards.person"]["masteryRows"]);
                Assert.AreEqual("1E1B16", ColorUtility.ToHtmlStringRGB(t.ColorOf("board.colors.flapLocked.fill")));
                Assert.AreEqual("FFB060", ColorUtility.ToHtmlStringRGB(t.ColorOf("board.colors.flapLocked.text")));

                // S22 damgaları: kırmızı yalnız YZ, tehdit ve kayıp
                void Stamp(string key, string hex, string edgeStyle)
                {
                    Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(t.ColorOf(key)), key);
                    Assert.AreEqual(edgeStyle, t.Text(key + ".edge"), key + ".edge");
                }
                Stamp("stamp.injured", "8A4A12", "solid");
                Stamp("stamp.noPower", "8A4A12", "solid");
                Stamp("stamp.closed", "675F50", "dashed");
                Stamp("stamp.closedAi", "9A1E14", "dashed");
                Stamp("stamp.won", "1A4789", "double");
                Stamp("stamp.siege", "9A1E14", "solid");
                Stamp("stamp.connected", "1F2A44", "solid");
                // Aşama 3: HAZIR yeşil, DURDU amber (artık _changed_1_4'te; _pending_1_4'ten çıktılar)
                Stamp("stamp.ready", "24592E", "solid");
                Stamp("stamp.stopped", "8A4A12", "solid");
                var changedSet = new System.Collections.Generic.HashSet<string>(changed);
                Assert.IsTrue(changedSet.Contains("colors.stamp.ready") && changedSet.Contains("colors.stamp.stopped"), "Aşama 3 damgaları _changed_1_4'te");
                var pendingNode = root["_pending_1_4"] as JObject;
                Assert.IsTrue(pendingNode == null || (pendingNode["colors.stamp.ready"] == null && pendingNode["colors.stamp.stopped"] == null),
                    "Aşama 3 damgaları artık bekleyen değil");
                // Aşama 3: şeridin delik aralığı 13 → 12 px
                Assert.AreEqual(12, t.Number("space.telexStrip.holePitch"));
                Assert.AreEqual(13, (int)root["_was_1_4"]["space.telexStrip.holePitch"]);
                Assert.IsTrue(changedSet.Contains("space.telexStrip.holePitch"));

                // Rev6 A3 (k8-mekan 3.14, 3.16): K8A tezgâhla birlikte 0,59 m sağa (Run3_K8Frame); KABUL mavi, GERİ ÇEVİR ve kademe koyu (artık _changed_1_4'te)
                Assert.AreEqual(new Vector3(1.44f, 1.69f, -0.86f), t.Vector("cameras.K8A.pos"), "A3: tezgâh 0,59 m sağa");
                Assert.AreEqual(new Vector3(2.08f, 1f, -0.86f), t.Vector("cameras.K8A.target"));
                CollectionAssert.AreEqual(new[] { 1.44f, 1.69f, -0.27f }, ((JArray)root["_was_1_4"]["cameras.K8A.pos"]).Select(x => (float)x));
                Assert.AreEqual("2C4C8E", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.stampMarks.admit.color")));
                Assert.AreEqual("2B2722", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.stampMarks.reject.color")));
                Assert.AreEqual("2B2722", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.candidates.tier0")), "S29: kademe renksiz");
                Assert.AreEqual("2B2722", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.candidates.tier2")), "S29: kademe renksiz");
                // Rev6 A3 (k8-okuma): tutanağın KAPALI izi ve mürekkebi YZ'siz kapalıda gri (S22)
                Assert.AreEqual("675F50", ColorUtility.ToHtmlStringRGB(t.ColorOf("shelterEvent.stamp.closed.color")));
                Assert.AreEqual("675F50", ColorUtility.ToHtmlStringRGB(t.ColorOf("shelterEvent.ink.closed")));
                // Rev6 A3 (3.15): beş durumlu çekmecenin değerleri canlı (PassDrawer okur; passDrawer.* hiç yazılmadı)
                // Belge çekmecesi paketi (25 Aralık 2026): yeni model; eski lamba, kol ve yanıp sönme değerleri kalktı
                Assert.AreEqual(0.24f, t.Number("admission.docDrawer.trayOutM"), 1e-4);
                Assert.AreEqual(-48f, t.Number("admission.docDrawer.lever.downDeg"), 1e-4);
                Assert.AreEqual(62f, t.Number("admission.docDrawer.lever.upDeg"), 1e-4);
                Assert.AreEqual("FFB060", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.docDrawer.glow.color")));
                foreach (string old in new[] { "blinkS", "leverS", "leverHoldS", "leverRestDeg", "leverPulledDeg", "lampRangeM", "lampLight", "lamp", "model" })
                    Assert.IsFalse(HasKey(t, "admission.docDrawer." + old), "eski çekmece tokenı temada kaldı: " + old);
                // Ek 4 · E3 8f: kapı pozunun turu açıyı değiştirdi; 1.4 değeri _was_1_5'te
                Assert.AreEqual(52f, (float)(root["_was_1_5"]?["lights.drawerSpot.unitySpotAngle"] ?? At("lights.drawerSpot.unitySpotAngle")), 1e-4);
                Assert.AreEqual(1f, t.Number("layout3d.door.swingOut"), 1e-4, "Kararlar 8: kapı koridora açılır (bool → 1)");
                Assert.IsFalse(HasKey(t, "passDrawer"));
                // Rev6 A3 değişenleri: İFŞA panosu (S72), son şalter yakın pozu 12° yörüngede (3.20), K9 kadrajı (3.19)
                // Ek 4 · E2 1c, 2e: KLS şalterle birlikte geçici olarak kaydı, İFŞA kutusu büyüdü (_changed_1_5); 1.4 değerleri _was_1_5'te
                Vector3 V14(string path)
                {
                    var a = (JArray)(root["_was_1_5"]?[path] ?? At(path));
                    return new Vector3((float)a[0], (float)a[1], (float)a[2]);
                }
                Vector2 V2_14(string path)
                {
                    var a = (JArray)(root["_was_1_5"]?[path] ?? At(path));
                    return new Vector2((float)a[0], (float)a[1]);
                }
                Assert.AreEqual(new Vector2(0.58f, 0.226f), V2_14("layout3d.exposureBoard.size"), "S72: pano büyüdü (1.4)");
                Assert.AreEqual(new Vector3(0.251f, 1.12f, 1.472f), V14("cameras.KLS.pos"), "KLS çapası şalterin çevresinde 12° yörüngede (1.4)");
                Assert.AreEqual(new Vector3(0.682f, 1.14f, 2.243f), V14("cameras.KLS.target"));
                // Ek 4 · E4 5a: KLS tasarımın kamerasına geçti (fovV 45,754); 1.4 değeri _was_1_5'te
                Assert.AreEqual(44f, (float)(root["_was_1_5"]?["cameras.KLS.fovV"] ?? At("cameras.KLS.fovV")), 1e-4);
                Assert.AreEqual(new Vector3(-0.167f, 0.325f, -2.303f), V14("cameras.K9.cabinetLocalPos"), "K9 dolap çapası (3.19; Ek 4 · E4 2e'den beri 1.4 değeri _was_1_5'te)");
                Assert.AreEqual(24f, t.Number("cameras.K9.fovV"), 1e-4);
                Assert.IsTrue(changedSet.Contains("cameras.K8A.pos") && changedSet.Contains("cameras.KLS") && changedSet.Contains("cameras.K9")
                    && changedSet.Contains("layout3d.exposureBoard.size") && changedSet.Contains("space.slipW.tr") && changedSet.Contains("admission.docDrawer"),
                    "Rev6 A3 değişenleri _changed_1_4'te");

                // Bekleyenler eski değerini verir. Ek 4 · E3 11.6: BOŞTA bandı dinamik yazıya geçmişti (_was_1_6); Ek 5 · F2: sayısız "BOŞTA"; 1.4 değeri _was_1_5'te
                Assert.AreEqual("BOŞTA", t.Text("board.plates.tr.bosta"));
                Assert.AreEqual("IDLE", t.Text("board.plates.en.bosta"));
                Assert.AreEqual("BOŞTA — {0} kişi", (string)root["_was_1_6"]["board.plates.tr.bosta"]);
                Assert.AreEqual("BOŞTA / DİNLENME", (string)root["_was_1_5"]["board.plates.tr.bosta"]);

                // Aşama 2, 3 ve 7 ölçüleri
                Assert.AreEqual(118, t.Number("menu.rev6.cabinet.leafDeg"));
                Assert.AreEqual(1.2f, t.Number("motion.entrance.m3.deskLampAtS"), 1e-4, "Ek 4 E1 adım 7: K1 masa lambası damgadan 1,2 s sonra");
                // Aşama 2 (menü): doğal objektif. Ek 4 E1 adım 7 (isik_post §3.3) M3 sırası, damgadan: zil, sağ lamba, sol lamba, uzak dolgu,
                // başlık lekesi yarıda (kararma o anda başlar), başlık lekesinin sönüşü, kararmanın sonu
                Assert.AreEqual(0.0912f, t.Number("cameras.M0.lensShiftY"), 1e-4);
                Assert.AreEqual(31.41f, t.Number("cameras.M0.fovV"), 1e-3);
                float M3(string k) => t.Number("motion.entrance.m3." + k, float.NaN);
                Assert.AreEqual(0.05f, M3("bellAtS"), 1e-4, "zil damgadan hemen sonra (zımba sesiyle üst üste binmez)");
                Assert.Less(M3("rightLampAtS"), M3("leftLampAtS"), "önce sağ, sonra sol");
                Assert.Less(M3("leftLampAtS"), M3("fillAtS"), "sonra uzak dolgu");
                Assert.Less(M3("fillAtS"), M3("titleHalfAtS"), "başlık lekesi yarıya lambalardan sonra iner");
                Assert.LessOrEqual(M3("titleHalfAtS"), M3("fadeAtS"), "kararma başlık lekesi yarıdayken başlar");
                Assert.Less(M3("fadeAtS"), M3("titleAtS"), "başlık lekesi kararma sürerken söner");
                Assert.Less(M3("titleAtS"), M3("fadeAtS") + M3("blackS"), "başlık lekesi kararma bitmeden sönmeye başlar");
                Assert.LessOrEqual(M3("titleAtS") + M3("titleOffS"), M3("fadeAtS") + M3("blackS") + 1e-4f, "kararma bitince başlık lekesi sönük");
                // 8d (Ek 4 · E1 kalibrasyonu, tasarımın dizi panosu): 0,6 s'de başlık lekesi %110 (tur 22), ortam ışığı başlık lekesiyle
                // %16'nın altına inmez (tur 20), lamba camları ışıktan yavaş, kendi lambalarının anından glassOffAtS'e dek söner (tur 18);
                // hayaletin alfası doğrusal uzayda 0,02 (tasarımın gama %7'si; tur 24)
                Assert.AreEqual(1.1f, M3("titleHalfLevel"), 1e-4, "8d tur 22");
                Assert.AreEqual(0.16f, M3("ambientFloor"), 1e-4, "8d tur 20");
                Assert.AreEqual(0.3f, M3("cabinetIndicatorFloor"), 1e-4, "8d tur 29: dolabın gösterge lambaları M3'te kısılır, sönmez");
                Assert.AreEqual(0.75f, M3("glassOffAtS"), 1e-4, "8d tur 18");
                Assert.Less(M3("leftLampAtS"), M3("glassOffAtS"), "camlar ışıktan sonra söner");
                Assert.LessOrEqual(M3("glassOffAtS"), M3("fadeAtS") + M3("blackS") + 1e-4f, "kararma bitince camlar sönük");
                Assert.AreEqual(0.4f, M3("cameraS"), 1e-4, "K36: M2'den M0'a 0,4 s");
                Assert.AreEqual(0.02f, M3("ghostAlpha"), 1e-4, "hayalet başlık: doğrusal alfa 0,02 (tasarımın gama %7'si; 8d tur 24)");
                Assert.AreEqual("050505", ColorUtility.ToHtmlStringRGB(t.Get("motion.entrance.m3.fadeHex")), "örtü #050505");
                Assert.AreEqual(0.05f, t.Number("motion.entrance.blackHoldS"), 1e-4, "siyah bekleme (örtü ve hayalet DeskGame'de masa lambasına dek kalır, 8d tur 25)");
                Assert.AreEqual(0.205f, t.Number("menu.rev6.cabinet.labelFontSize"), 1e-4);
                Assert.AreEqual("8A4A12", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexKind.belge")));
                Assert.AreEqual("A49A84", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexStripInk.hole")));
                Assert.AreEqual(0.58f, t.Number("admission.readCard.dimAlpha"), 1e-4);
                Assert.AreEqual(14, t.Number("space.mapGen.labelMinScreenPxK1"));
                Assert.AreEqual(t.ColorOf("lastSwitch.plate.line2InkEvac"), t.ColorOf("lastSwitch.plate.line2InkOpen"), "açık hâlin kırmızısı yeni adla (S13)");
                Assert.AreEqual(366, t.Number("lastSwitch.plate.line2FitPx"));
                Assert.AreEqual(-55, t.Number("lastSwitch.states.final.lever"));
                Assert.AreEqual("final", t.Text("lastSwitch.plate.states[10]"));
                Assert.IsFalse(t.strings.Any(s => s.key.StartsWith("lastSwitch.plate.states") && (s.value == "wd" || s.value == "evac")), "ÇEKİLME/TAHLİYE yok (S13)");
                Assert.IsFalse(HasKey(t, "board.plates.tr.revir"), "REVİR yok (S14)");
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Ek 4 (token 1.5, aşama aşama işaretlenir; meta.version E6'ya dek 1.4): “_new_1_5”teki her yol dosyada ve temada; “_changed_1_5” =
        /// “_was_1_5” anahtarları, değişen yollar dosyada, bir yol hem yeni hem değişen değil. E1 8a: menünün canlı değerleri (ışıklar, son
        /// işlem, başlık, levhalar, dolap, kartlar) tokenda; Levha dolgusu tokenı kaldırıldı ve eski değeriyle temada kalır (S12);
        /// cabinet.menu.leafOpenDeg belge tokenı +118 (K51), menu.rev6.cabinet.leafDeg ile aynı. Değerlerin sahneyle eşitliği
        /// Rev6Ek4MenuTests ve Rev3Stage8EntranceTests'te.
        /// </summary>
        [Test]
        public void Tokens_Ek4()
        {
            var t = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "sürüm E6'da 1.5 olur");
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(paths);
                // "colors." öneksiz temaya girer (Tokens_Rev6'daki kural; Ek 4 · E2 4b: colors.counterPlate.lightFactor); yazı rolleri
                // (type.*) temanın yazı tablosundadır (öbür sürüm testlerindeki kural; Ek 4 · E2 6c: type.guideHead / guideTitle / guideButton)
                var missing = paths.Where(p => !Gone(root, p)).Where(p => At(p) == null || (p.StartsWith("type.") ? !t.type.Any(x => x.role == p.Substring(5))
                    : !HasKey(t, p.StartsWith("colors.") ? p.Substring(7) : p))).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.5 tokenları: " + string.Join(", ", missing));
                var changed = ((JArray)root["_changed_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(changed);
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_5"]).Properties().Select(p => p.Name), "_changed_1_5 = _was_1_5 anahtarları");
                Assert.IsEmpty(changed.Where(p => At(p) == null && !Gone(root, p)), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(paths.Intersect(changed), "bir yol hem yeni hem değişen olamaz");
                foreach (var p in changed.Where(p => !SiginakThemeSetup.IsRemoved(At(p))))
                    Assert.IsFalse(JToken.DeepEquals(At(p), root["_was_1_5"][p]), p + ": değişen yolun eski değeri yenisiyle aynı");

                // E1 8a: kaldırılan Levha dolgusu eski değeriyle temada (okuyan yok, S12 kuralı)
                Assert.IsTrue(SiginakThemeSetup.IsRemoved(At("menu.rev6.lights.plateFill")));
                Assert.AreEqual(1.6f, t.Number("menu.rev6.lights.plateFill", -1), 1e-4);
                // Tür değiştiren yollar: yeni hâl temada, eski hâl girmez
                Assert.AreEqual("skybox R90", t.Text("menu.rev6.lights.ambient"), "ortam Skybox (K21)");
                Assert.IsFalse(HasKey(t, "menu.rev6.lights.ambient.sky"), "eski üçlü ortam renkleri temada yok");
                Assert.IsTrue(t.TryNumber("menu.rev6.post.bloom.threshold", out _) && !t.TryNumber("menu.rev6.post.bloom[0]", out _), "bloom adlı alanlar");
                Assert.IsTrue(t.TryNumber("menu.rev6.lights.rangeM.fill", out var fillRange) && !t.TryNumber("menu.rev6.lights.rangeM", out _));
                Assert.AreEqual(40, fillRange, "uzak dolgu menzili 40");
                // Belge tokenı ve sahne değerinin tokenı aynı (K51); dolap K47, K48
                Assert.AreEqual(118, t.Number("cabinet.menu.leafOpenDeg"), "K51: +118");
                Assert.AreEqual(t.Number("menu.rev6.cabinet.leafDeg"), t.Number("cabinet.menu.leafOpenDeg"));
                Assert.AreEqual(-118, (int)root["_was_1_5"]["cabinet.menu.leafOpenDeg"]);
                Assert.AreEqual(45, t.Number("menu.rev6.cabinet.knobDeg"), "K47");
                Assert.AreEqual(0.065f, t.Number("menu.rev6.cabinet.faderTravelM"), 1e-5, "K48");
                Assert.AreEqual(t.Number("menu.rev6.lights.cabinetLamp"), 0.42f / Mathf.PI, 1e-4, "K24");
                Assert.AreEqual(8, t.Number("menu.rev6.card.stampRows.count"), "K10: son 8 vardiya");
                Assert.IsFalse(t.Bool("menu.rev6.plates.autosize", true), "levhalarda otomatik boyut yok");
                Assert.AreEqual("title", t.Text("menu.rev6.lights.m1ShadowOff"), "K23");

                // Ek 4 · E2 adım 4 (K16–K18, S4, D10): sayaç plakaları. Sayaç rayı (22 Aralık 2026): EN de tek satır 26 px, satır adımı kalktı
                Assert.AreEqual(26, t.Number("space.counterPlate.hEnPx"), "sayaç rayı: EN plakası TR'ninki gibi 26 px (S4'te 40)");
                Assert.IsTrue(Gone(root, "space.counterPlate.lineStepEnPx"), "EN satır adımı kalktı (restore: false)");
                Assert.IsFalse(t.TryNumber("space.counterPlate.lineStepEnPx", out _), "EN satır adımı temada yok");
                Assert.AreEqual(13, t.Number("space.counterPlate.padXEnPx"), "EN iç pay 13 (TR ile aynı)");
                Assert.AreEqual(8, (int)root["_was_1_5"]["space.counterPlate.padXEnPx"]);
                Assert.AreEqual(26, t.Number("space.counterPlate.hPx"), "TR 26 px");
                Assert.AreEqual(-2.25f, t.Number("space.counterPlate.labelYPx"), 1e-4f, "taban 548,76 = merkez + 5,76 px");
                Assert.IsTrue(t.TryType("counterPlateLabel", out var plateType), "type.counterPlateLabel");
                Assert.AreEqual(18.75f, plateType.size, 1e-4f, "punto (tuval birimi) 16 → 16,5 (Ek 4 · E3 1d, Q2) → 16,75 (E3 düzen ek talimat 2) → 18,75 (sayaç rayı: plakalar 169 birim)");
                Assert.AreEqual(DeskFont.CpBold, plateType.font);
                // Ek 4 · E3 plaka: plakalar aynı boyda; ortak harf aralığı 0,5 (kfix) → 0,3 birim (sayaç rayında da aynı)
                Assert.AreEqual(0.3f, plateType.letterSpacingEm * plateType.size, 1e-4f, "harf aralığı 0,3 birim (E3 plaka; kfix 0,5)");
                Assert.IsTrue(t.TryType("counterPlateLabelEn", out var plateTypeEn), "type.counterPlateLabelEn (sayaç rayı)");
                Assert.AreEqual(17.25f, plateTypeEn.size, 1e-4f, "EN punto 17,25: RAW MATERIALS tek satıra sığsın");
                Assert.AreEqual(DeskFont.CpBold, plateTypeEn.font);
                Assert.AreEqual(0.3f, plateTypeEn.letterSpacingEm * plateTypeEn.size, 1e-4f, "EN harf aralığı da 0,3 birim");
                Assert.AreEqual(0.06f, (float)root["_was_1_5"]["type.counterPlateLabel"][3], 1e-5f);
                // Ek 4 · E3 1d (Q2): plakalar rafla 24,4 cm geride (plateZ 1,490 → 1,734); K1 yerleri E2'ninkilerin (xPx 522 … 1260, üst 530,
                // taban 548,76) K1'in ana noktasına (960; v0) doğru × r izdüşümü, r = E2 derinliği / yeni derinlik ≈ 0,8705. Ek 4 · E3 düzen:
                // raf haritayla 7,92 cm öne (plateZ 1,734 → 1,6548; r 0,908688). Ek talimat 2 (11:00, plakalar rafa yapışık): plateZ kalktı,
                // plakalar rafın 45° eğik yüzüne yaslı (rackMount, Body yereli); sol kenarlar ve genişlikler düzenin (× 0,908688) yerinde, üst kenar
                // ve TR taban eğik plakanın K1 izdüşümü (497,86; 513,96)
                Assert.IsFalse(t.TryNumber("space.counterPlate.k1.plateZ", out _), "dikey düzlem (plateZ) kalktı");
                float r1d = 0.908688f;
                Assert.AreEqual(45f, t.Number("space.counterPlate.k1.rackMount.tiltDeg"), 1e-5f, "rafın eğik yüzü 45°");
                // Ek 4 · E3 plaka ("rafa tam yapıştır"): pay 0 (yalnız derinlik testi için ε); plaka rafın düz eğik yüzünde (d 0,107834 + ε)
                Assert.That(t.Number("space.counterPlate.k1.rackMount.gapM"), Is.InRange(0.0002f, 0.0005f), "pay 0 (derinlik testi için ε)");
                Assert.Less(t.Number("space.counterPlate.k1.rackMount.topU"), 0.1670f, "üst kenar eğimin üst kenarının altında");
                Assert.AreEqual(0.107834f + t.Number("space.counterPlate.k1.rackMount.gapM") / 0.935f, t.Number("space.counterPlate.k1.rackMount.plateD"), 2e-6f, "plaka düzlemi rafın yüzü + pay");
                Assert.IsTrue(Gone(root, "space.counterPlate.k1.rackMount.enLiftM"), "sayaç rayı: EN kaldırması kalktı (EN tek satır, pencereyi örtmez)");
                Assert.IsFalse(t.TryNumber("space.counterPlate.k1.rackMount.enLiftM", out _), "EN kaldırması temada yok");
                // Ek 4 · E3 plaka: plaka rafın yüzüne yattı (vidaların 1 mm önünden yüzün 0,3 mm önüne), üst kenar geliştiricinin yerinde
                Assert.AreEqual(499.64f, t.Number("space.counterPlate.k1.screenY"), 0.005f, "üst kenar (E3 plaka; eğik plakada 497,86, düzende 498,96)");
                Assert.AreEqual(516.11f, t.Number("space.counterPlate.k1.baseline"), 0.005f, "TR taban (sayaç rayı, 18,75 punto; E3 plakada 515,73, eğik plakada 513,96, düzende 516,12)");
                // Ek 4 · E3 plaka: hepsi aynı genişlikte ve modül eksenlerinde (eşit adım): K1'de sol kenarlar eşit aralıklı (raf K1 kamerasının
                // x eksenine paralel); düzende E2'ninkilerin × r'siydi. Sayaç rayı (22 Aralık 2026): beş plaka 169 birim (önce altı × 140)
                for (int i = 0; i < 5; i++)
                    Assert.AreEqual(169f, t.Number("space.counterPlate.k1.wPx[" + i + "]"), 1e-4f, "plaka " + i + " genişliği beşinde aynı (169)");
                Assert.That(Enumerable.Range(0, 5).Select(i => t.Number("space.counterPlate.k1.xPx[" + i + "]")).ToArray(), Is.EqualTo(new[] { 570.89f, 728.33f, 885.76f, 1043.20f, 1200.63f }).Within(1e-3f),
                    "sayaç rayı: K1 sol kenarları (PROMPT §4)");
                float pitch = t.Number("space.counterPlate.k1.xPx[1]") - t.Number("space.counterPlate.k1.xPx[0]");
                Assert.Greater(pitch, 169 * r1d, "K1'de plakalar değmez");
                for (int i = 1; i < 5; i++)
                    Assert.AreEqual(pitch, t.Number("space.counterPlate.k1.xPx[" + i + "]") - t.Number("space.counterPlate.k1.xPx[" + (i - 1) + "]"), 0.1f, "plaka " + i + ": K1'de eşit adım");
                Assert.IsTrue(t.Bool("space.counterPlate.k1.pivotTop", false), "pivot üstte");
                for (int i = 0; i < 5; i++)
                {
                    Assert.IsTrue(t.TryNumber("space.counterPlate.k1.xPx[" + i + "]", out _) && t.TryNumber("space.counterPlate.k1.wPx[" + i + "]", out _), "plaka " + i);
                    Assert.That(t.Number("counterPlate.lightFactor[" + i + "]", -1), Is.InRange(0f, 1.2f), "lightFactor " + i + " aralığı 0–1,2");
                }
                Assert.IsFalse(t.TryNumber("space.counterPlate.k1.xPx[5]", out _), "beş plaka (sayaç rayı: FON kalktı)");
                Assert.IsFalse(t.TryNumber("space.counterPlate.k1.wPx[5]", out _), "beş plaka genişliği");
                Assert.IsFalse(t.TryNumber("counterPlate.lightFactor[5]", out _), "beş lightFactor");
                Assert.That(Enumerable.Range(0, 5).Select(i => t.Number("counterPlate.lightFactor[" + i + "]")).ToArray(), Is.EqualTo(new[] { 0.906f, 0.969f, 1.000f, 1.031f, 0.958f }).Within(1e-5f),
                    "sayaç rayı: plakaların yerindeki ışık (PROMPT §2)");
                float shadowA = t.Number("space.counterPlate.shadow.alpha"), shadowK = t.Number("space.counterPlate.shadow.linearK");
                Assert.AreEqual(0.731f, 1 - Mathf.Pow(1 - shadowA, shadowK), 0.001f, "gölgenin doğrusal eşdeğeri (E2 plan 4b)");

                // Ek 4 · E2 adım 5 (K40, K41, S26, S27; kfix.js:19–26): alt teleks şeridi
                Assert.IsTrue(t.TryType("telexStatus", out var statusType), "type.telexStatus");
                Assert.AreEqual(DeskFont.CpRegular, statusType.font, "durum ileti stilinde CP 400 (YZ satırı hariç; <b> ile)");
                Assert.AreEqual(19, statusType.size);
                Assert.AreEqual(0.026f, statusType.letterSpacingEm, 1e-5f);
                Assert.AreEqual(700, (int)root["_was_1_5"]["type.telexStatus"][1], "1.4: CP 700");
                Assert.IsTrue(t.TryType("telexMessage", out var messageType));
                Assert.AreEqual(DeskFont.CpRegular, messageType.font);
                Assert.AreEqual(0.026f, messageType.letterSpacingEm, 1e-5f, "harf aralığı 0,5 px (sahnedeki Text'in characterSpacing'i)");
                Assert.AreEqual(0f, (float)root["_was_1_5"]["type.telexMessage"][3], 1e-6f);
                Assert.IsTrue(t.TryType("telexCode", out var codeType));
                Assert.IsTrue(t.TryType("telexKind", out var kindType));
                Assert.AreEqual(DeskFont.CpBold, codeType.font, "kod CP 700");
                Assert.AreEqual(DeskFont.CpBold, kindType.font, "etiket CP 700");
                Assert.AreEqual(40, t.Number("space.paperPad.telexStrip[1]"), "yazının sol payı 40 (ekranda x 520)");
                Assert.AreEqual(34, (int)root["_was_1_5"]["space.paperPad.telexStrip"][1]);
                Assert.AreEqual(t.Number("space.paperPad.telexStrip[1]"), t.Number("space.telexStrip.textXPx"));
                Assert.AreEqual(22, t.Number("space.telexStrip.gapCodePx"), "kodun sonu + 22");
                Assert.AreEqual(16, t.Number("space.telexStrip.gapTagPx"), "etiketin sonu + 16");
                Assert.AreEqual(29, t.Number("space.telexStrip.baselinePx"), "taban 1050 = 1021 + 29");
                Assert.AreEqual(2, t.Number("space.telexStrip.bottomLinePx"));
                Assert.AreEqual("D3C9A5", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexStripInk.bottomLine")));
                Assert.AreEqual(1, t.ColorOf("telexStripInk.bottomLine").a, 1e-5f, "opak");
                // Değişmeyenler (K41): dolgu, mürekkepler, delikler, etiket renkleri
                Assert.AreEqual("EFE4BC", ColorUtility.ToHtmlStringRGB(t.ColorOf("ui.telexStrip[0]")));
                Assert.AreEqual("6E665A", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexStripInk.code")));
                Assert.AreEqual("2B2722", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexStripInk.message")));
                Assert.AreEqual("A49A84", ColorUtility.ToHtmlStringRGB(t.ColorOf("telexStripInk.hole")));
                // hud.telex: PROMPT §8.1 belge kaydı; canlı değerlerle tutarlı
                Assert.AreEqual(t.Number("space.telexStrip.y") + t.Number("space.telexStrip.baselinePx"), t.Number("hud.telex.shift.baseline"));
                Assert.AreEqual(t.Number("space.telexStrip.x") + t.Number("space.telexStrip.textXPx"), t.Number("hud.telex.shift.x"));
                Assert.AreEqual(t.Number("space.telexStrip.gapCodePx"), t.Number("hud.telex.kind.gapAfterShift"));
                Assert.AreEqual(t.Number("space.telexStrip.gapTagPx"), t.Number("hud.telex.message.gapAfterKind"));
                Assert.AreEqual(t.Number("space.telexStrip.bottomLinePx"), t.Number("hud.telex.bottomShadow[3]"));
                Assert.AreEqual(t.Number("space.telexStrip.y") + t.Number("space.telexStrip.h") - t.Number("space.telexStrip.bottomLinePx"),
                    t.Number("hud.telex.bottomShadow[1]"), "alt çizgi şeridin son iki satırı (1063–1064)");
                for (int i = 0; i < 4; i++)
                    Assert.AreEqual(t.Number(new[] { "space.telexStrip.x", "space.telexStrip.y", "space.telexStrip.w", "space.telexStrip.h" }[i]),
                        t.Number("hud.telex.rect[" + i + "]"), "hud.telex.rect[" + i + "]");
                Assert.AreEqual("", t.Text("hud.telex.topEdge"), "S26: üst kenar yok");
                // Ek 4 · E3 1b (Ek4-V46): şeridin köşesi kare; belge kaydı canlı değerle aynı
                Assert.AreEqual(0, t.Number("space.telexStrip.cornerPx", -1), "teleks şeridi köşesiz");
                Assert.AreEqual(t.Number("space.telexStrip.cornerPx", -1), t.Number("hud.telex.cornerPx", -2), "hud.telex.cornerPx = space.telexStrip.cornerPx");
                // Ek 4 · E3 1c (Ek4-S38): sol duvar 16 cm sola; pivot iç yüzden bir duvar kalınlığı geride, şeritler dış yüzden eski kenara
                Assert.AreEqual(-2.356f, t.Number("layout3d.shell.leftWallX"), 1e-5f, "iç yüz −2,196 → −2,356");
                Assert.AreEqual(t.Number("layout3d.shell.leftWallX") - t.Number("layout3d.shell.wallThicknessM") / 2, t.Number("layout3d.shell.wallLocalX"), 1e-5f,
                    "SM_Wall4x4 pivotu duvarın ortasında (kalınlık 0,2)");
                Assert.AreEqual(t.Number("layout3d.shell.leftWallX") - t.Number("layout3d.shell.wallThicknessM"), t.Number("layout3d.shell.stripX[0]"), 1e-5f,
                    "zemin/tavan şeridi duvarın dış yüzüne dek");
                Assert.AreEqual(t.Number("layout3d.shell.leftWallX") + 0.025f, t.Vector("board.place.pos").x, 1e-5f, "pano kökü duvarla birlikte (−2,331)");
                // Ek 4 · E3 1d (Q2 ve teyidi): raf yalnız z'de +0,244 m (ön-alt kenar kökle aynı Δz), harita payı 1 cm; duvar kutuları E2
                // yerlerinden wallBoxLiftM (22 mm) yukarı, ikisine aynı Δy; tasarım kayıtları (layout3d.k1.design) değişmedi.
                // Ek 4 · E3 düzen (geliştiricinin 3 Aralık talimatı): harita rayına yaklaştı (layout3d.mapMount, yeni yol; z 1,3175 → 1,2383),
                // raf aynı Δz (−0,0792) ile öne; harita payı aynı; kutular kaldırmasız (wallBoxLiftM 0)
                const float dz = -0.0792f;
                Assert.AreEqual(1.3175f + dz, t.Vector("layout3d.mapMount.pos").z, 1e-5f, "harita kökü z 1,3175 → 1,2383");
                Assert.AreEqual(0.01f, t.Number("layout3d.mapMount.railClearM"), 1e-5f, "rayla 1 cm pay");
                CollectionAssert.Contains(paths, "layout3d.mapMount");
                Assert.AreEqual(0.1025f + dz, t.Vector("layout3d.counterBank.pos").z, 1e-5f, "raf kökü z −0,1415 → +0,1025 → 0,0233");
                Assert.AreEqual(0.244f + dz, t.Vector("layout3d.counterBank.frontBottomEdge").z - 1.421f, 1e-5f, "ön-alt kenar kökle aynı Δz (1,421 → 1,665 → 1,5858)");
                // Plakalar Counter bank'ın çocuğu, yerleri rafın Body yerelinde (rackMount): rafla birlikte taşınır (düzende plateZ rafla aynı Δz)
                Assert.AreEqual(0.01f, t.Number("layout3d.counterBank.mapClearM"), 1e-5f, "haritayla 1 cm pay");
                float lift = t.Number("layout3d.k1.wallBoxLiftM");
                Assert.AreEqual(0f, lift, 1e-5f, "E3 düzen: kutular tasarım yüksekliğinde (1d'de 22 mm)");
                Assert.AreEqual(1.078f + lift, t.Vector("layout3d.alarmBoard.pos").y, 1e-5f, "YZ ALARMI: E2 + kaldırma");
                Assert.AreEqual(1.0565f + lift, t.Vector("layout3d.exposureBoard.pos").y, 1e-5f, "İFŞA: E2 + kaldırma");
                Assert.AreEqual(1.3155f + lift, t.Vector("layout3d.exposureBeacon.pos").y, 1e-5f, "tepe lambası İFŞA'yla");
                Assert.AreEqual(1.071f, t.Number("layout3d.k1.design.alarmPanel.center[1]"), 1e-5f, "tasarım kaydı değişmedi");
                Assert.AreEqual(1.44f, t.Number("layout3d.k1.design.counterBank.frontBottomEdgeMid[2]"), 1e-5f, "tasarım kaydı değişmedi");
                // Ek 4 · E3 2 (Ek4-S44, Q4; K64, K65): ölçer cihazı × 0,6 CRT'nin ayağı, CRT ölçeği modelde, telsiz yükseltide; ekran camının
                // ışıması #011208 (yeni yol); E2'nin ertelemesi (deferred) kalktı; tasarım kaydı (layout3d.k1.design.crt) değişmedi
                Assert.AreEqual(0.6f, t.Number("layout3d.crt.device.scale"), 0.05f, "K64: ayak × 0,6 ± 0,05");
                Assert.That(t.Number("layout3d.crt.scale"), Is.InRange(0.75f, 1.15f), "CRT modelinin ölçeği");
                Assert.AreEqual(t.Number("layout3d.crt.yawDeg") + t.Number("layout3d.crt.device.localYawDeg"), t.Number("layout3d.crt.device.yawDeg"), 1e-4f,
                    "ayağın dünya yaw'ı = kök + yerel (önü CRT'nin önüyle aynı yöne)");
                Assert.IsFalse(HasKey(t, "layout3d.crt.deferred"), "E2'nin ertelemesi kalktı");
                Assert.IsTrue(t.TryNumber("layout3d.crt.radio.localPos[2]", out _), "telsizin yeri tokenda");
                Assert.AreEqual("011208", ColorUtility.ToHtmlStringRGB(t.ColorOf("crt.screenBase")), "ekran camının ışıması (K65)");
                CollectionAssert.Contains(paths, "colors.crt.screenBase");
                CollectionAssert.Contains(paths, "layout3d.crt.device");
                Assert.AreEqual(1.732f, t.Number("layout3d.k1.design.crt.screenCenter[0]"), 1e-5f, "tasarım kaydı değişmedi");

                // Ek 4 · E3 adım 5 (op_fin §2; K22, K71, OP-S1…S4, OP-V1/V2): operasyon raporu. Kâğıt 1062 × 598, +0,30° (yeni rot);
                // karartma siyah, doğrusal α (yeni arka planla kalibre); raporun damga mürekkebi ve dipnot rengi yeni; yazı rolleri
                // type.op*; yerleşim papers.op (yeni düğüm)
                foreach (var (k, v) in new[] { ("x", 430f), ("y", 65f), ("w", 1060f), ("h", 600f) })
                {
                    CollectionAssert.Contains(changed, "space.opReport." + k);
                    Assert.AreEqual(v, (float)root["_was_1_5"]["space.opReport." + k], 1e-5f, "1.4 değeri");
                }
                Assert.AreEqual(new Vector4(426.8f, 64.5f, 1062, 598), new Vector4(t.Number("space.opReport.x"), t.Number("space.opReport.y"),
                    t.Number("space.opReport.w"), t.Number("space.opReport.h")), "kâğıt 1062 × 598, pivot (957,8; −64,5)");
                Assert.AreEqual(959.4f, t.Number("space.opReport.x") + t.Number("space.opReport.w") / 2 + t.Number("space.opReport.h") / 2
                    * Mathf.Sin(t.Number("space.opReport.rot") * Mathf.Deg2Rad), 0.05f, "dönük kâğıdın merkezi x 959,4 (kanonik)");
                Assert.AreEqual(0.3f, t.Number("space.opReport.rot"), 1e-5f);
                CollectionAssert.Contains(paths, "space.opReport.rot");
                CollectionAssert.Contains(changed, "colors.report.opDim");
                Assert.AreEqual("#0E0906", (string)root["_was_1_5"]["colors.report.opDim"]["hex"], "1.4 karartması");
                Assert.AreEqual(0.55f, (float)root["_was_1_5"]["colors.report.opDim"]["alpha"], 1e-5f);
                Assert.AreEqual("000000", ColorUtility.ToHtmlStringRGB(t.ColorOf("report.opDim")), "K22: siyah");
                Assert.That(t.ColorOf("report.opDim").a, Is.InRange(0.5f, 0.9f), "doğrusal α");
                Assert.AreEqual("34495E", ColorUtility.ToHtmlStringRGB(t.ColorOf("report.stampInk")), "OP-S4");
                Assert.AreEqual("1A4789", ColorUtility.ToHtmlStringRGB(t.ColorOf("stamp.sectorRetaken")), "haritanın damgası değişmedi");
                Assert.AreEqual("78705F", ColorUtility.ToHtmlStringRGB(t.ColorOf("report.footnote")));
                CollectionAssert.IsSubsetOf(new[] { "colors.report.stampInk", "colors.report.footnote", "papers.op" }, paths);
                foreach (var (role, font, px, ls) in new[] { ("opHead", DeskFont.CpBold, 15f, 1f), ("opRegion", DeskFont.CpBold, 44f, 0.5f),
                    ("opSub", DeskFont.LfSemiBold, 20f, 0f), ("opStamp", DeskFont.CpBold, 32f, 0.5f), ("opBlockTitle", DeskFont.CpBold, 14f, 2f),
                    ("opBody", DeskFont.LfRegular, 18f, 0f), ("opName", DeskFont.CpBold, 19f, 0f), ("opInjury", DeskFont.LfSemiBold, 16f, 0f),
                    ("opTitleStamp", DeskFont.CpBold, 16f, 0f), ("opFootnote", DeskFont.LfRegular, 17f, 0f) })
                {
                    Assert.IsTrue(t.TryType(role, out var s), "type." + role);
                    Assert.AreEqual(font, s.font, role);
                    Assert.AreEqual(px, s.size, 1e-4f, role);
                    Assert.AreEqual(ls, s.letterSpacingEm * s.size, 0.01f, role + " harf aralığı (px)");
                    CollectionAssert.Contains(paths, "type." + role);
                }
                Assert.AreEqual(313, t.Number("papers.op.people.rowsTop"), "rowsTop 328 → 313");
                Assert.AreEqual(44, t.Number("papers.op.people.rowH"), "rowHeight 40 → 44");
                Assert.AreEqual(58, t.Number("papers.op.people.injuredRowH"));
                Assert.AreEqual(506, t.Number("papers.op.people.rowsBottom"));
                Assert.AreEqual(22, t.Number("papers.op.people.gapBelowBlocks"), "OP-V1");
                Assert.AreEqual(58, t.Number("papers.op.action.h"), "düğme 62 → 58");
                Assert.AreEqual(19.4f, t.Number("papers.op.blocks.lineSpacing"), 1e-4f, "gövde adımı 25,3");
                // Adım 5 düzeltmesi: damganın çift çerçevesi × 0,8 (2,5 · 2,5 · 2,5, merkezler arası 5) ve kutu 61 (dış merkezler arası 56)
                Assert.AreEqual(0.8f, t.Number("papers.op.stamp.frameScale"), 1e-4f, "çift çerçeve 2 · 3 · 2'ye en yakın (merkezler arası 5)");
                Assert.AreEqual(61, t.Number("papers.op.stamp.h"), "damga kutusu 57 → 61 (görünen dış kenar ≈ 58,5)");
                Assert.AreEqual(new Vector3(5, 7, 1), t.Vector("space.inkButtonDrop"), "düğme gölgesi (görev fişiyle ortak)");

                // Ek 4 · E3 adım 6 (op_fin §3; K22, K24, K26, K60; FIN-S8…S10): son rapor. Kâğıt 1242 × 784, sol üst (340,4; 43,3), −0,20°
                // (space.finalReport 1.4'te [1620, 952] dizisiydi: düğüm {size, pos, rot}); karartma siyah, doğrusal α (OP'nin kararı: bütün
                // arka planla kalibre); mürekkepler colors.report.fin, yazı rolleri type.fin*, yerleşim papers.fin (yeni düğüm)
                CollectionAssert.Contains(changed, "space.finalReport");
                Assert.AreEqual(1620, (int)root["_was_1_5"]["space.finalReport"][0], "1.4 değeri");
                Assert.AreEqual(952, (int)root["_was_1_5"]["space.finalReport"][1]);
                Assert.AreEqual(new Vector2(1242, 784), t.Vector2Of("space.finalReport.size"));
                Assert.AreEqual(new Vector2(340.4f, 43.3f), t.Vector2Of("space.finalReport.pos"));
                Assert.AreEqual(-0.2f, t.Number("space.finalReport.rot"), 1e-5f);
                var finCenter = t.Vector2Of("space.finalReport.pos") + (Vector2)(Quaternion.Euler(0, 0, 0.2f) * new Vector3(621, 392));
                Assert.AreEqual(960f, finCenter.x, 0.1f, "dönük kâğıdın merkezi (960; 437,5) (kanonik; ekran y aşağı)");
                Assert.AreEqual(437.5f, finCenter.y, 0.1f);
                CollectionAssert.Contains(changed, "colors.report.dim");
                Assert.AreEqual("#0E0906", (string)root["_was_1_5"]["colors.report.dim"]["hex"], "1.4 karartması");
                Assert.AreEqual(0.62f, (float)root["_was_1_5"]["colors.report.dim"]["alpha"], 1e-5f);
                Assert.AreEqual("000000", ColorUtility.ToHtmlStringRGB(t.ColorOf("report.dim")), "K22: siyah");
                Assert.That(t.ColorOf("report.dim").a, Is.InRange(0.5f, 0.95f), "doğrusal α");
                CollectionAssert.IsSubsetOf(new[] { "colors.report.fin", "papers.fin", "finalReport.record.lossNamesMaxChars" }, paths);
                foreach (var (key, hex) in new[] { ("free", "3C5E8E"), ("occupied", "FFE5DA"), ("hatch", "926963"), ("wing", "2B4F8E"), ("headline", "22201C"),
                    ("motto", "2B2722"), ("tone", "3A352C"), ("toneShadow", "5A2A24"), ("number", "5A5348"), ("event", "9A1E14") })
                    Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(t.ColorOf("report.fin." + key)), "report.fin." + key);
                foreach (var (role, font, px, ls) in new[] { ("finNumber", DeskFont.CpBold, 14f, 2f), ("finStamp", DeskFont.CpBold, 46.5f, 2.5f),
                    ("finHeadline", DeskFont.CpBold, 33f, 1f), ("finMotto", DeskFont.CpBold, 19f, 3f), ("finTone", DeskFont.LfMedium, 17f, 0f),
                    ("finLabel", DeskFont.CpBold, 14f, 2f), ("finCaps", DeskFont.CpBold, 14f, 0f), ("finLegend", DeskFont.LfMedium, 15f, 0f),
                    ("finMarsTitle", DeskFont.CpBold, 15f, 2f), ("finWing", DeskFont.LfSemiBold, 16f, 0f), ("finMoment", DeskFont.LfMedium, 15f, 0f),
                    ("finMomentLast", DeskFont.LfSemiBold, 15f, 0f), ("finStatLabel", DeskFont.LfRegular, 18f, 0f), ("finStatValue", DeskFont.CpBold, 16f, 0f),
                    ("finMenu", DeskFont.LfBold, 18f, 0.5f), ("finRestart", DeskFont.LfBold, 22f, 0.5f), ("finTab", DeskFont.CpBold, 15f, 2f),
                    ("finRecordTitle", DeskFont.CpBold, 14f, 2f), ("finRecordBody", DeskFont.LfRegular, 18f, 0f) })
                {
                    Assert.IsTrue(t.TryType(role, out var s), "type." + role);
                    Assert.AreEqual(font, s.font, role);
                    Assert.AreEqual(px, s.size, 1e-4f, role);
                    Assert.AreEqual(ls, s.letterSpacingEm * s.size, 0.01f, role + " harf aralığı (px)");
                    CollectionAssert.Contains(paths, "type." + role);
                }
                // Izgara: adımlar tasarımın (sütun 15, satır 20, en çok 690; P5, S6); hücre tasarımın görünen hücresine (fin_izgara.py: %50
                // geçişte 12,95 × 15,0) uydurulmuş 13,2 × 15,2, sol üst (160,85; 216,45) (adlandırılmış 12 × 14, (161; 217); adim_6 t3)
                Assert.AreEqual(new Vector2(15, 20), new Vector2(t.Number("papers.fin.grid.colStep"), t.Number("papers.fin.grid.rowStep")), "adım 15 × 20");
                Assert.AreEqual(690, t.Number("papers.fin.grid.maxWidth"), "en çok 690 (S6)");
                Assert.AreEqual(161, t.Number("papers.fin.grid.x0"), 0.5f, "ilk sütun x ≈ 161");
                Assert.AreEqual(217, t.Number("papers.fin.grid.y0"), 1f, "ilk satır y ≈ 217 (P5)");
                Assert.AreEqual(t.Number("papers.fin.grid.colStep") - t.Number("papers.fin.grid.cellW"), t.Number("papers.fin.grid.cellGap"), 1e-4f, "n > 46'da hücre = adım − ara");
                Assert.AreEqual(228.5f, t.Number("papers.fin.grid.y0") + t.Number("papers.fin.grid.labelBaseline"), 0.01f, "bölge adlarının tabanı 228,5");
                Assert.AreEqual(new Vector2(1.5f, 7), new Vector2(t.Number("papers.fin.grid.hatchWidth"), t.Number("papers.fin.grid.hatchPitch")), "tarama 1,5 px, adım 7");
                Assert.AreEqual(498.5f, t.Number("papers.fin.right.limit"), 1e-4f, "sağ sütun: SİCİL başlık çizgisinin (510,5) 12 px üstü");
                Assert.AreEqual(new Vector3(20, 19, 18), t.Vector("papers.fin.right.momentStep"), "an adımı 20 → 19 → 18 (Q9)");
                Assert.AreEqual(17, t.Number("papers.fin.right.momentStep[3]"), "dördüncü sıkışma: an 14 px, adım 17");
                Assert.AreEqual(14, t.Number("papers.fin.right.momentMinPx"), "an yazısı okunurluk eşiğinin altına inmez");
                Assert.AreEqual(0.8f, t.Number("papers.fin.stamp.frameScale"), 1e-4f, "damganın çift çerçevesi OP'nin yöntemiyle (merkezler arası 5)");
                Assert.AreEqual(40, t.Number("finalReport.record.lossNamesMaxChars"));

                // Ek 4 · E3 adım 7 (K6): kamera (7a; 1.4 değeri _was_1_5'te), alçak EVRAK tepsisi (7b; E2 düğümünün altı, işaretsiz), eldeki fişin
                // kâğıdı (7c) ve yüzü (7d; tasarımın tabanları), yeni düğümler _new_1_5'te
                var changed7 = ((JArray)root["_changed_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.IsSubsetOf(new[] { "cameras.K6.pos", "cameras.K6.target", "cameras.K6.fovV", "shiftClose.slip.handPx", "shiftClose.slip.handAtPx",
                    "shiftClose.slip.handRotDeg", "shiftClose.evrakLamp.localPos", "shiftClose.slip.screenMetrics.bodyTop", "shiftClose.slip.screenMetrics.pad",
                    "shiftClose.slip.screenMetrics.duty.labelColumn", "shiftClose.slip.screenMetrics.warn.gap" }, changed7);
                Assert.AreEqual(42f, (float)root["_was_1_5"]["cameras.K6.fovV"], 1e-4f, "1.4 değeri");
                Assert.AreEqual(1.5f, (float)root["_was_1_5"]["shiftClose.slip.handRotDeg"], 1e-4f);
                CollectionAssert.IsSubsetOf(new[] { "shiftClose.slip.paper", "shiftClose.slip.inks", "shiftClose.slip.rules", "shiftClose.evrakLamp.scale",
                    "materials.room.e3.evrakKagit", "shiftClose.slip.screenMetrics.title.baseline", "shiftClose.slip.screenMetrics.duty.next" }, paths);
                Assert.AreEqual(new Vector3(0.3109f, 1.2691f, 0.4355f), t.Vector("cameras.K6.pos"), "7a: şalterin sekiz noktasıyla çözülen K6");
                Assert.AreEqual(43.91f, t.Number("cameras.K6.fovV"), 1e-4f);
                Assert.AreEqual(new Vector3(0.30f, 0.045f, 0.2614f), t.Vector("layout3d.paperTray.model.size"), "7b: alçak tepsi (≈ 45 mm)");
                Assert.AreEqual(new Vector3(0.76f, 0.76f, 1.2272f), t.Vector("layout3d.paperTray.pos"));
                Assert.AreEqual("e3_evrak_tepsi", t.Text("layout3d.paperTray.model.mesh"));
                Assert.AreEqual(new Vector2(560, 731), new Vector2(t.Number("shiftClose.slip.handPx[0]"), t.Number("shiftClose.slip.handPx[1]")), "7c: kenar ölçümü");
                Assert.AreEqual(1.8f, t.Number("shiftClose.slip.handRotDeg"), 1e-4f);
                Assert.AreEqual(new Vector3(11, 10, 14), new Vector3(t.Number("shiftClose.slip.paper.comb.depth"), t.Number("shiftClose.slip.paper.comb.tooth"), t.Number("shiftClose.slip.paper.comb.step")), "tarak");
                Assert.AreEqual(0.45f, t.Number("shiftClose.slip.paper.shadow.alpha"), 1e-4f);
                Assert.AreEqual(112, t.Number("shiftClose.slip.screenMetrics.title.baseline"), "7d: başlık tabanı");
                Assert.AreEqual(48, t.Number("shiftClose.slip.screenMetrics.title.em"));
                Assert.AreEqual(120, t.Number("shiftClose.slip.screenMetrics.duty.labelColumn"));
                Assert.AreEqual("352C14", ColorUtility.ToHtmlStringRGB(t.ColorOf("shiftClose.slip.inks.dutyLabel")));
                Assert.AreEqual("786D4F", ColorUtility.ToHtmlStringRGB(t.ColorOf("shiftClose.slip.inks.soft")));

                // Ek 4 · E3 adım 8 (K8-amber, K8-yeşil): kapı pozunun belge kaydı (8b; kod okumuyor), çekmecenin kökü ve spotun dünyada sabit
                // yüksekliği (8c), kafes lambası, silinen interkom, çekmecenin lamba ve şalter modeli, KABUL şablonu (8d), ortak ışık renkleri (8e)
                var changed8 = ((JArray)root["_changed_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.IsSubsetOf(new[] { "cameras.door.pos", "cameras.door.target", "cameras.door.fovV", "lights.drawerSpot.drawerLocalPos",
                    "lights.drawerSpot.color", "layout3d.door.knockLampY", "layout3d.door.intercom" }, changed8);
                CollectionAssert.IsSubsetOf(new[] { "admission.docDrawer.rootPos", "admission.docDrawer.model", "admission.counterStencil",
                    "admission.counterSpot.color", "layout3d.door.knockLampLocal", "lights.drawerSpot.drawerLocalEuler" }, paths);
                // adım 8 düzeltmesi (koni kenarı, bağlı çift): spotun eğimi ve konisi; iç/dış oranı 28/32 ile aynı
                Assert.AreEqual(new Vector3(56.2f, 0f, 0f), t.Vector("lights.drawerSpot.drawerLocalEuler"), "8f düzeltmesi: spotun eğimi");
                Assert.AreEqual(20.5f, t.Number("lights.drawerSpot.unitySpotAngle"), 1e-4f, "8f düzeltmesi: dış koni");
                Assert.AreEqual(17.94f, t.Number("lights.drawerSpot.unityInnerSpotAngle"), 1e-4f, "8f düzeltmesi: iç koni");
                Assert.AreEqual(62f, (float)root["_was_1_5"]["cameras.door.fovV"], 1e-4f, "1.4 değeri (★2 referans renderı)");
                Assert.AreEqual(53.1f, t.Number("cameras.door.fovV"), 1e-4f, "8b: K30");
                Assert.AreEqual(new Vector3(0.05f, 1.35f, 0.6832f), t.Vector("cameras.door.pos"), "8b: konum aynı");
                // Ek 4 · E4 S74: kök × 0,93, sol kenar pervazda sabit (z −0,085 → −0,0686), y +11,6 mm; spot dünyada aynı yerde
                // (1,108 + 1,212 = 1,1196 + 0,93 × 1,2908 = 2,32)
                Assert.AreEqual(new Vector3(2.2f, 1.1196f, -0.0686f), t.Vector("admission.docDrawer.rootPos"), "E4 S74 (8c: K31, z pervaza 0,5 mm)");
                Assert.AreEqual(0.93f, t.Number("admission.docDrawer.scale"), 1e-5f, "E4 S74: kök ölçeği");
                Assert.AreEqual(1.2908f, t.Number("lights.drawerSpot.drawerLocalPos[1]"), 1e-5f, "E4 S74: spot dünyada aynı yükseklikte (1,1196 + 0,93 × 1,2908 = 2,32)");
                Assert.AreEqual(2.32f, t.Vector("admission.docDrawer.rootPos").y + t.Number("admission.docDrawer.scale") * t.Number("lights.drawerSpot.drawerLocalPos[1]"), 2e-4f, "spot dünyada y 2,32");
                Assert.AreEqual(0.2f, (float)root["_was_1_5"]["admission.docDrawer.trayOutM"], 1e-5f, "1.4 tabla");
                Assert.AreEqual(new Vector3(0.4164f, 0.3084f, -1.1f), t.Vector("cameras.K8D.drawerLocalPos"), "E4 S74: K8D dünyada sabit");
                Assert.AreEqual(0.32f, (float)root["_was_1_5"]["cameras.K8D.drawerLocalPos"][1], 1e-5f, "1.4 K8D");
                Assert.AreEqual(1.35f, (float)root["_was_1_5"]["lights.drawerSpot.drawerLocalPos"][1], 1e-5f);
                Assert.IsTrue(SiginakThemeSetup.IsRemoved(At("layout3d.door.intercom")), "8d: interkom silindi (cevap Q10)");
                Assert.AreEqual(2.165f, t.Number("layout3d.door.knockLampY"), 1e-5f, "8d: kafes lambası başlığın ortasında");
                Assert.AreEqual("FFEBD0", ColorUtility.ToHtmlStringRGB(t.ColorOf("lights.drawerSpot.color")), "8e");
                Assert.AreEqual("FFEBD0", ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.counterSpot.color")), "8e");
                Assert.AreEqual("#FFE2B8", (string)root["_was_1_5"]["lights.drawerSpot.color"]);
                Assert.AreEqual(0.35f, t.Number("admission.counterStencil.fontSize"), 1e-5f, "8d: KABUL şablonu × 0,35");
                Assert.IsTrue(SiginakThemeSetup.IsRemoved(At("admission.docDrawer.model")), "25 Aralık 2026: lamba ve şalter modeli yerine belge_cekmecesi.glb");

                // Ek 4 · E3 adım 9 (K8R): kâğıdın boyu ve K8D yerleşimi (9b), elde PostWorld kâğıdı (9c), yüzün sabitleri ve renkleri (9d)
                var changed9 = ((JArray)root["_changed_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.IsSubsetOf(new[] { "shelterEvent.paper.heightMm", "shelterEvent.hand.k8d.heightFraction", "shelterEvent.hand.k8d.centre",
                    "shelterEvent.layout.decisionColMm", "shelterEvent.layout.costColMm", "shelterEvent.row.selectedBand", "shelterEvent.ink.note",
                    "shelterEvent.confirm.fill", "shelterEvent.confirm.ink" }, changed9);
                CollectionAssert.IsSubsetOf(new[] { "shelterEvent.hand.k8d.rollDeg", "shelterEvent.paper.postWorld", "shelterEvent.layout.padMm",
                    "shelterEvent.layout.head", "shelterEvent.layout.title", "shelterEvent.layout.person", "shelterEvent.layout.body",
                    "shelterEvent.layout.table", "shelterEvent.layout.row", "shelterEvent.layout.note", "shelterEvent.layout.confirm",
                    "shelterEvent.layout.clip", "shelterEvent.ink.mark" }, paths);
                Assert.AreEqual(148f, (float)root["_was_1_5"]["shelterEvent.paper.heightMm"], 1e-4f, "1.4 değeri");
                Assert.AreEqual(0.62f, (float)root["_was_1_5"]["shelterEvent.hand.k8d.heightFraction"], 1e-4f, "1.4 değeri");
                Assert.AreEqual(145.2f, t.Number("shelterEvent.paper.heightMm"), 1e-4f, "9b: 240 × 145,2 (SORU K8R-10)");
                Assert.AreEqual(0.5602f, t.Number("shelterEvent.hand.k8d.heightFraction"), 1e-5f, "9b: 605 px");
                Assert.AreEqual(1080f * 0.5602f / 145.2f, ShelterEventPaperFace.PxPerMm, 1e-4f, "4,1667 px/mm");
                Assert.AreEqual(0.5f, t.Number("shelterEvent.hand.k8d.rollDeg"), 1e-5f, "9b: +0,5° (saat yönünün tersi)");
                Assert.AreEqual(44f, t.Number("shelterEvent.layout.title.px"), 1e-4f, "9d: başlık 44 px");
                Assert.AreEqual(101.6f, t.Number("shelterEvent.layout.decisionColMm"), 1e-4f, "9d: BEDEL x 115,6 mm");
                Assert.AreEqual(50.8f, t.Number("shelterEvent.layout.costColMm"), 1e-4f, "9d: RİSK x 170,4 mm");
                Assert.AreEqual(115.6f, ShelterEventPaperFace.CostColumnX, 1e-3f);
                Assert.AreEqual(170.4f, ShelterEventPaperFace.RiskColumnX, 1e-3f);
                Assert.AreEqual(7.2f, t.Number("shelterEvent.layout.row.markMm"), 1e-4f, "9d: işaret kutusu 30 px");
                Assert.AreEqual(91f, t.Number("shelterEvent.layout.confirm.wMm"), 1e-4f, "9d: KARAR 379 px");
                Assert.AreEqual("F0E3AC", ColorUtility.ToHtmlStringRGB(t.ColorOf("shelterEvent.row.selectedBand")), "9d: opak bant");
                Assert.AreEqual(1f, t.ColorOf("shelterEvent.row.selectedBand").a, 1e-4f);
                Assert.AreEqual("F0E7D4", ColorUtility.ToHtmlStringRGB(t.ColorOf("shelterEvent.paper.postWorld")), "9c: elde ışıksız kâğıt");
                Assert.AreEqual("1E1B16", ColorUtility.ToHtmlStringRGB(t.ColorOf("shelterEvent.confirm.fill")), "9d: siyah düğme");
                Assert.AreEqual("#2B2722", (string)root["_was_1_5"]["shelterEvent.confirm.fill"]);
                // adım 9 düzeltmesi: yoldaki kâğıdın örtüsü çekmecedeki parlaklıktan başlar (bulgu 1); iz yazıdan bu payla uzak (bulgu 2)
                CollectionAssert.IsSubsetOf(new[] { "shelterEvent.paper.drawerGain", "shelterEvent.layout.stamp" }, paths);
                Assert.AreEqual(0.97f, t.Number("shelterEvent.paper.drawerGain"), 1e-4f, "çekmecedeki ışıklı kâğıdın parlaklığı (Play ölçümü)");
                Assert.AreEqual(3f, t.Number("shelterEvent.layout.stamp.clearMm"), 1e-4f, "izin yazıdan payı (eski 6 mm'nin yarısı, her yanda)");

                // Ek 4 · E3 adım 10 (K8A, K8A-oku): kartlar ve fiş (10c), pirinç ağız (10b), KABUL levhası (10a), kalem (10d), damga rafı (10e),
                // MASA tuşu (10f), okuma kartı (10g)
                CollectionAssert.IsSubsetOf(new[] { "admission.candidates.gapMm", "admission.candidates.rowCenterX", "admission.candidates.rowZ",
                    "admission.candidates.slipX", "admission.candidates.slipZ", "type.readCardHead", "type.readCardName", "lightsRecipe.K8A" }, changed);
                CollectionAssert.IsSubsetOf(new[] { "admission.candidates.cardRot", "admission.candidates.three", "admission.mouth", "admission.sign",
                    "admission.pencil", "admission.stampRack", "admission.deskKey", "admission.readCard.layout", "admission.readCard.shadow",
                    "admission.readCard.dimLinearK", "admission.signFill", "admission.counterSpot.innerSpotAngle", "type.readCardShift" }, paths);
                Assert.AreEqual(8f, (float)root["_was_1_5"]["admission.candidates.gapMm"], 1e-4f, "1.4 değeri");
                Assert.AreEqual(-0.075f, (float)root["_was_1_5"]["admission.candidates.rowCenterX"], 1e-5f, "1.4 değeri");
                Assert.AreEqual(-0.235f, (float)root["_was_1_5"]["admission.candidates.slipZ"], 1e-5f, "1.4 değeri");
                Assert.AreEqual(0f, (float)root["_was_1_5"]["type.readCardHead"][3], 1e-5f, "1.4: künye aralıksız");
                Assert.AreEqual(28f, t.Number("admission.candidates.gapMm"), 1e-4f, "10c: adım 176 mm");
                Assert.AreEqual(-0.198f, t.Number("admission.candidates.rowCenterX"), 1e-5f, "10c");
                Assert.AreEqual(0.105f, t.Number("admission.candidates.slipX"), 1e-5f, "10c: fiş kartların sağında (plan 0,120; rafın solunda kalsın diye)");
                CollectionAssert.DoesNotContain(changed, "admission.counterSpot.spotAngle", "10h: koni turu geri alındı (68°)");
                Assert.AreEqual(68f, t.Number("admission.counterSpot.spotAngle"), 1e-4f);
                Assert.AreEqual(2f, t.Number("admission.readCard.dimLinearK"), 1e-4f, "10g: karartma doğrusal karışımda (dimAlpha 0,58 aynı)");
                Assert.AreEqual(-2.5f, t.Number("admission.candidates.cardRot[0]"), 1e-5f, "10c: kart dönüşü tokenda");
                Assert.AreEqual(0.40f, t.Number("admission.sign.title.fontSize"), 1e-5f, "10a: KABUL em 40 mm");
                Assert.AreEqual(0.20f, t.Number("admission.sign.line.fontSize"), 1e-5f, "10a: alt satır em 20 mm");
                Assert.Greater(t.Number("admission.sign.en.scaleX"), 1f, "10a: EN levha genişler (punto küçülmez)");
                Assert.AreEqual(0.65f, t.Number("admission.deskKey.labelScale"), 1e-5f, "10f");
                Assert.AreEqual(21.2f, t.Number("admission.readCard.layout.buttonTitleY"), 1e-4f, "10g: düğme başlığı");
                Assert.AreEqual(4.3f, t.Number("admission.readCard.layout.labelDropPx"), 1e-4f, "10g: satır etiketi +4,3 px");
                Assert.AreEqual(0.6f, t.Number("admission.readCard.shadow.alpha"), 1e-5f, "10g: gölge α 0,6");
                Assert.IsTrue(t.TryType("readCardShift", out var shiftType) && shiftType.font == DeskFont.CpBold && shiftType.size == 15, "10g: vardiya rolü CP 700 15");
                Assert.AreEqual(0.0667f, shiftType.letterSpacingEm, 1e-4f);
                Assert.IsTrue(t.TryType("readCardHead", out var headType10) && Mathf.Abs(headType10.letterSpacingEm - 0.1333f) < 1e-4f, "10g: künye 2 px");
                // adım 10 düzeltmesi: kâğıtlar keçenin üstünden ağzın önündeki giriş noktasına kayar, lipAt'te ağza girer (bulgu 1); damganın
                // kullanılmış pozu kâğıtların dışında (bulgu 3; admission.stamp yeni düğüm, 1.4'te kod sabiti)
                CollectionAssert.Contains(paths, "admission.stamp");
                CollectionAssert.DoesNotContain(changed, "admission.stamp.usedLocal", "1.4'te token değildi");
                Assert.AreEqual(0.8f, t.Number("admission.mouth.lipAt"), 1e-5f, "son %20'de ağza girer");
                Assert.AreEqual(-0.0735f, t.Number("admission.mouth.lipLocal[2]"), 1e-5f, "giriş noktası ağzın önünde");
                Assert.AreEqual(-0.0063f, t.Number("admission.mouth.lipLocal[1]"), 1e-5f, "kâğıdın dinlenme yüksekliği (istasyon y 0,0043)");
                Assert.AreEqual(0.3f, t.Number("admission.stamp.usedLocal[0]"), 1e-5f, "damga rafın arkasında");
                // Ek 4 · E3 12ab (adım 10'un devri): damga keçeye oturur (kökü lastik yüzün ortası, keçe Top yerelinde 0,003; 1.4'ün 38 mm'si
                // havada duruyordu); basış → kullanılmış poz yolu 25 mm kavisli (kâğıtların içinden geçmez)
                Assert.AreEqual(0.003f, t.Number("admission.stamp.usedLocal[1]"), 1e-5f, "12ab: damga keçenin üstünde (y 0,003)");
                Assert.AreEqual(25f, t.Number("admission.stamp.arcMm"), 1e-5f, "12ab: kullanılmış poza giden yolun kavisi");
                CollectionAssert.DoesNotContain(paths, "admission.stamp.arcMm", "12ab: E3'ün yeni düğümünün altında (işaretsiz)");
                // Ek 4 · E3 12a: yerleşim bekçisinin dönüş kayıtları (sahnenin değerleri)
                CollectionAssert.Contains(paths, "admission.docDrawer.yawDeg", "12a: 1.4 düğümüne yeni anahtar");
                Assert.AreEqual(90f, t.Number("admission.docDrawer.yawDeg"), 1e-5f, "12a: belge çekmecesinin yaw'ı");
                Assert.AreEqual(180f, t.Number("layout3d.shell.wallYawDeg"), 1e-5f, "12a: sol duvarın yaw'ı");
                CollectionAssert.DoesNotContain(paths, "layout3d.shell.wallYawDeg", "12a: E3'ün yeni düğümünün altında (işaretsiz)");

                // Ek 4 · E3 adım 11a (K4'ün ilk bölümü: 11.1 ölçek ve kamera, 11.3 üst şerit, 11.4 cepler, 11.5 eşya çipleri, 11.6 BOŞTA ve GÖZETİM)
                CollectionAssert.IsSubsetOf(new[] { "board.frameMm", "board.innerMm", "board.readability.k4PxPerMm", "cameras.K4.localPos", "cameras.K4.fovV",
                    "cameras.K4.pxPerMm", "recipeBook.readPoseLocal.pos", "recipeBook.lowPoseLocal.pos", "personFile.readPose.pos", "board.layoutMm.pockets.tek",
                    "board.layoutMm.cardCentres.gozet", "board.layoutMm.bosta", "board.layoutMm.deck", "board.layoutMm.deckNoWatch", "board.layoutMm.handLeft",
                    "board.layoutMm.header.back", "board.layoutMm.order", "board.layoutMm.kitsX", "cards.person.nameMm", "board.plates.tr.back", "board.plates.tr.bosta" }, changed);
                CollectionAssert.IsSubsetOf(new[] { "board.k4", "board.layoutMm.itemColumn", "board.layoutMm.depotY", "cards.sizesMm.itemChip", "cards.person.pinMm",
                    "board.plates.tr.sub", "board.plates.en.sub", "materials.room.e3.k4Kraft", "materials.room.e3.k4SekmeY" }, paths);
                CollectionAssert.AreEqual(new[] { 1512, 1007 }, ((JArray)root["_was_1_5"]["board.frameMm"]).Select(x => (int)x), "1.4 çerçevesi");
                CollectionAssert.AreEqual(new[] { 980, 128 }, ((JArray)root["_was_1_5"]["board.layoutMm.deck"]).Select(x => (int)x), "1.4 destesi");
                Assert.AreEqual(462f, (float)root["_was_1_5"]["board.layoutMm.handLeft"], 1e-4f, "1.4 el ucu");
                Assert.AreEqual(1388f, t.Number("board.frameMm[0]"), 1e-4f, "11.1: × 0,918");
                Assert.AreEqual(924f, t.Number("board.frameMm[1]"), 1e-4f);
                Assert.AreEqual(BoardLayout.InnerWidthMm, t.Number("board.innerMm[0]"), 1e-4f, "board.innerMm BoardLayout const'unun kaydı");
                Assert.AreEqual(BoardLayout.InnerHeightMm, t.Number("board.innerMm[1]"), 1e-4f);
                Assert.AreEqual(1.132f, t.Number("board.readability.k4PxPerMm"), 1e-4f);
                Assert.AreEqual(0.315f, t.Number("recipeBook.readPoseLocal.pos[2]") - t.Number("cameras.K4.localPos[2]"), 1e-4f, "okuma pozu kamerayla birlikte");
                Assert.AreEqual(new[] { 0f, 68f, 25.6f }, Enumerable.Range(0, 3).Select(i => t.Number("board.layoutMm.itemColumn[" + i + "]")).ToArray(), "kit kâğıtları fişin altında (Ek5-F4)");
                Assert.AreEqual(718f, t.Number("board.layoutMm.deck[0]"), 1e-4f, "BOŞTA destesi tasarımın yerinde (Ek5-F5)");
                Assert.AreEqual(121f, t.Number("board.layoutMm.handLeft"), 1e-4f, "açık elin sol sütunu (Ek5-F5)");
                Assert.AreEqual(15.9f, (float)root["_was_1_6"]["cards.person"]["nameMm"], 1e-4f, "11.4: kart adı CP 700 em 15,9 (kart Ek5-F3'te fiş oldu, ölçüleri Ek5-F10'da kalktı)");
                Assert.AreEqual("MASAYA DÖN", t.Text("board.plates.tr.back"), "11.3: ok yok");

                // Ek 4 · E3 adım 11b (K4'ün ikinci bölümü: 11.7 KİŞİ DOSYASI, 11.8 İŞ EMRİ, 11.9 DEPO, 11.10 KARAKTER GELİŞTİRME). 11a'nın yeni kökene
                // taşıdığı yollar tasarımın değerini aldı (işaretsiz; 1.4 değerleri _was_1_5'te kaldı); 1.4'ün ilk kez değişen yolları işaretli
                CollectionAssert.AreEqual(new[] { 250, 244, 900, 194 }, ((JArray)root["_was_1_5"]["board.layoutMm.order"]).Select(x => (int)x), "1.4 iş emri (_was yazılmaz)");
                Assert.AreEqual(new Rect(425.7f, 319.3f, 589.9f, 136f), new Rect(t.Number("board.layoutMm.order[0]"), t.Number("board.layoutMm.order[1]"),
                    t.Number("board.layoutMm.order[2]"), t.Number("board.layoutMm.order[3]")), "Ek5-F6: form k4v8'in yerinde");
                Assert.AreEqual(1029.7f, t.Number("board.layoutMm.folder[0]"), 1e-4f, "Ek5-F7: dosya kâğıdı k4v8'in yerinde");
                Assert.AreEqual(503f, t.Number("board.layoutMm.depotY"), 1e-4f, "Ek5-F8: DEPO bantların üstünden");
                Assert.AreEqual(211.9f, t.Number("board.layoutMm.develop.band[0]"), 1e-4f, "Ek5-F9: gelişim bandı k4v8'in yerinde");
                CollectionAssert.IsSubsetOf(new[] { "cards.sizesMm.material", "cards.sizesMm.chip", "board.newTag.color", "board.newTag.sizeMm", "board.colors.orderSlot.missing",
                    "board.colors.orderSlot.empty", "board.layoutMm.depotH", "board.layoutMm.orderSlotSize" }, changed, "11b: 1.4 yolları ilk kez değişti");
                CollectionAssert.AreEqual(new[] { 56, 40 }, ((JArray)root["_was_1_5"]["cards.sizesMm.chip"]).Select(x => (int)x), "1.4 fişi");
                Assert.AreEqual("#B4291C", (string)root["_was_1_5"]["board.newTag.color"], "1.4 YENİ kırmızı");
                CollectionAssert.IsSubsetOf(new[] { "board.layoutMm.orderSlotsX4", "board.layoutMm.orderSlotSize4", "board.layoutMm.inputs4", "board.layoutMm.orderOutput4",
                    "board.layoutMm.kitStepMax", "board.layoutMm.materialBand", "board.layoutMm.kitBand", "cards.sizesMm.recipeStrip", "cards.sizesMm.itemDepot",
                    "board.newTag.cardOffsetMm", "materials.room.e3" }, paths, "11b: yeni yollar (malzemeler e3 düğümünün altında)");
                Assert.AreEqual(new Vector2(91.8f, 61.8f), t.Vector2Of("cards.sizesMm.chip"), "Ek5-F6: fiş yuva kadar (104 × 70 px)");
                Assert.AreEqual(new Vector2(98.9f, 67.1f), t.Vector2Of("cards.sizesMm.material"), "Ek5-F8: hammadde kartı 112 × 76 px");
                Assert.AreEqual(-0.57f, t.Number("board.k4v8.tiltDeg.develop"), 1e-4f, "Ek5-F3 (§2.2): gelişimdeki fişin açısı");

                // Ek 4 · E3 adım 11c (11.11 KAYIPLAR, HURDA, TARİF DEFTERİ): 11a'nın yeni kökene taşıdığı üç yol tasarımın değerini aldı (işaretsiz;
                // 1.4 değerleri _was_1_5'te kaldı); recipeBook.hookScale ve yeni metinlerin belge kayıtları yeni; board.k4 ve materials.room.e3'ün altı işaretsiz
                Assert.AreEqual(new[] { 952, 740 }, root["_was_1_6"]["board.layoutMm.lostCentre"].Select(x => (int)x).ToArray(), "11.11: KAYIPLAR klasörünün merkezi (Ek5-F10'da kalktı)");
                Assert.AreEqual(new Rect(1122, 631, 276, 259), new Rect(t.Number("board.layoutMm.hurda[0]"), t.Number("board.layoutMm.hurda[1]"),
                    t.Number("board.layoutMm.hurda[2]"), t.Number("board.layoutMm.hurda[3]")), "11.11: HURDA'nın K4 izdüşümü");
                CollectionAssert.AreEqual(new[] { 1266, 676, 130, 126 }, ((JArray)root["_was_1_5"]["board.layoutMm.hurda"]).Select(x => (int)x), "1.4 hurda (_was yazılmaz)");
                Assert.AreEqual(1.493f, t.Number("recipeBook.hookScale"), 1e-4f, "Ek5-F9b: kancada × 1,493 (11.11'de × 1,55)");
                Assert.AreEqual(1.55f, (float)root["_was_1_6"]["recipeBook.hookScale"], 1e-4f, "11.11 (K4-S8) değeri _was_1_6'da");
                CollectionAssert.IsSubsetOf(new[] { "recipeBook.hookScale", "board.plates.tr.lostTitle", "board.plates.en.bookSub" }, paths, "11c: yeni yollar");
                CollectionAssert.DoesNotContain(paths, "board.k4.hurda", "board.k4'ün altı işaretsiz");
                Assert.IsTrue(changed.Contains("board.layoutMm.hurda") && changed.Contains("board.layoutMm.book") && changed.Contains("board.layoutMm.lostCentre"),
                    "11a'nın işaretleri yerinde (11c yalnız değer)");
                Assert.Less(t.Number("board.k4.hurda.body.z[0]"), t.Number("board.k4.hurda.body.z[1]"), "kutunun ön yüzü arka yüzünün önünde");
                Assert.AreEqual(4f, (float)root["_was_1_6"]["board.k4.lost"]["tab"]["max"], "en çok dört KAYIPLAR sekmesi (Ek5-F10'da kalktı)");
                // 11.11b: pano lambasının rengi (K57) ve yeni yer/çerez/tarif kayıtları. E4C C3 (Yol B, cevap 7 (b), Ek4-S116): renk
                // #FFDCAE → #FFE6C4, şiddet 9,575 → 8,834 (Y'yi koruyan çift, k4.md §1.5); _was_1_5 ve _changed_1_5 değişmez (1.4 değeri #FFE2B8)
                Assert.AreEqual("FFE6C4", ColorUtility.ToHtmlStringRGB(t.ColorOf("board.lamp.color")), "E4C C3: lamba #FFE6C4 (Yol B)");
                Assert.AreEqual("#FFE2B8", (string)root["_was_1_5"]["board.lamp.color"], "1.4 lamba rengi");
                CollectionAssert.IsSubsetOf(new[] { "board.lamp.color", "board.lamp.preview.K4" }, changed, "11.11b: 1.4 yolları ilk kez değişti");
                CollectionAssert.IsSubsetOf(new[] { "board.lamp.modelPos", "board.lamp.tiltDeg", "board.lamp.cookie", "board.lamp.k4Recipe" }, paths, "11.11b: yeni yollar");
                Assert.AreEqual(0.25f, t.Number("board.lamp.k4Recipe.ambientScale"), 1e-4f, "11.11b: K4 ortamı × 0,25");

                // Ek 4 · E2 adım 6c (K42): masa kipindeki rehber notu ve işaretçi (baskın kipi E5'e dek bugünkü; 1.4 değerleri değişmedi)
                Assert.AreEqual("F5D646", ColorUtility.ToHtmlStringRGB(t.ColorOf("guide.marker.color")));
                Assert.AreEqual(6, t.Number("guide.marker.px"), "kol kalınlığı 6");
                Assert.AreEqual(25, t.Number("guide.marker.armPx"), "kolun toplam boyu 25");
                Assert.AreEqual(2, t.Number("guide.frame.w"), "ince çerçeve 2 px");
                Assert.AreEqual(0.21f, t.Number("guide.frame.alpha"), 1e-4f, "doğrusal karışımda tasarımın çizgi rengi (sRGB'de ≈ 0,35)");
                Assert.AreEqual(2, t.Number("guide.frame.gap"), "kollar çerçeveden 2 px aralı");
                Assert.AreEqual(11, t.Number("guide.tab.padX"), "sekme yazı + 2 × 11 (ölçüm: 54 px)");
                Assert.AreEqual(8, t.Number("guide.tab.gapPx"), "sekme kol tepesinin 8 px üstünde");
                Assert.IsTrue(t.TryType("guideTab", out var tabType) && tabType.size == 16, "baskın sekmesi 1.4 değerinde (16)");
                Assert.AreEqual(376, t.Number("space.trainingNoteW"), "not 376 px");
                Assert.IsTrue(t.TryType("trainingNote", out var noteType));
                Assert.AreEqual(DeskFont.KalamRegular, noteType.font, "metin Kalam 400");
                Assert.AreEqual(19, noteType.size);
                Assert.IsTrue(t.TryType("guideHead", out var headType) && headType.font == DeskFont.CpBold && headType.size == 15, "REHBER / ADIM CP 700 15");
                Assert.IsTrue(t.TryType("guideTitle", out var titleType) && titleType.font == DeskFont.CpBold && titleType.size == 20, "başlık CP 700 20");
                Assert.IsTrue(t.TryType("guideButton", out var buttonType) && buttonType.font == DeskFont.LfSemiBold && buttonType.size == 16, "düğmeler LF 600 16");
                Assert.AreEqual("F6EFDC", ColorUtility.ToHtmlStringRGB(t.ColorOf("guide.note.paper")), "düz kâğıt (N15)");
                Assert.AreEqual("F5D646", ColorUtility.ToHtmlStringRGB(t.ColorOf("guide.note.tape.color")));
                Assert.That(t.Number("guide.note.tape.alpha"), Is.InRange(0.3f, 0.8f), "bant α (doğrusal karışım; karede ölçümle)");
                Assert.AreEqual(-16, t.Number("guide.note.anchorTopRight[0]"), "sağdan 16 px");
                Assert.Less(t.Number("guide.note.anchorTopRight[1]"), 0, "sağ üst köşeden aşağı");
                Assert.Greater(t.Number("guide.frame.targetPx[2]"), t.Number("guide.frame.targetPx[0]"), "hedef dikdörtgen [x0, y0, x1, y1]");
                Assert.Greater(t.Number("guide.frame.targetPx[3]"), t.Number("guide.frame.targetPx[1]"), "hedef dikdörtgen (y aşağı)");

                // Ek 4 · E2 8b: CRT'nin sönük fosforu ikiye ayrıldı: masadaki monitör (7. adım d15) kendi anahtarında, baskın geçişi (K5b) 1.4
                // değerinde; K1'in PROMPT §8.1 belge kaydı (layout3d.k1.design) ve bütünüyle yeni düğümler düğüm adıyla
                Assert.AreEqual("5E9C73", ColorUtility.ToHtmlStringRGB(t.ColorOf("crt.phosphorDim")), "geçişin sönük fosforu (K5b) 1.4 değerinde");
                Assert.AreEqual("88C09C", ColorUtility.ToHtmlStringRGB(t.ColorOf("crt.deskPhosphorDim")), "masadaki CRT'nin satırları (7. adım d15)");
                CollectionAssert.DoesNotContain(changed, "colors.crt.phosphorDim", "phosphorDim değişmedi");
                CollectionAssert.Contains(paths, "colors.crt.deskPhosphorDim");
                CollectionAssert.IsSubsetOf(new[] { "layout3d.k1", "layout3d.settingsCabinet" }, paths, "1.4'te olmayan düğümler düğüm adıyla");
                Assert.AreEqual(1.97f, t.Number("layout3d.k1.design.settingsCabinetAxisX"), 1e-5f, "PROMPT §8.1 belge kaydı");
                Assert.AreEqual(t.Number("layout3d.k1.designToday.shiftSwitch[0]"), t.Number("layout3d.shiftSwitch.pos[0]"), 1e-5f, "K12: vardiya şalteri yerinde");

                // Ek 4 · E4 adım 9a (S57, cevap 3 (b)): harita paleti. 1.4 yolları _changed_1_5 (eski değer _was_1_5), kıyı/hale/sınır/etiket
                // yeni colors.map düğümünde (Sade'yi Sığınak'ta ezer); kare ve karşıtlık tabanları GeneratedMapDrawingTests.MapPalette_PaperAndContrast
                CollectionAssert.IsSubsetOf(new[] { "colors.mapLiberation.occupiedHatch", "colors.mapLiberation.frontHatch", "colors.mapLiberation.freeGhost",
                    "colors.mapLiberation.land", "space.mapGen.coastWidth", "space.mapGen.waterlineAlpha" }, changed);
                CollectionAssert.Contains(paths, "colors.map");
                Assert.AreEqual("#9A1E14", (string)root["_was_1_5"]["colors.mapLiberation.occupiedHatch"][0]["hex"], "1.4 taraması");
                Assert.AreEqual(0.32f, (float)root["_was_1_5"]["colors.mapLiberation.occupiedHatch"][1]["alpha"], 1e-5f);
                Assert.AreEqual(0.78f, (float)root["_was_1_5"]["colors.mapLiberation.land"]["alpha"], 1e-5f);
                Assert.AreEqual(3f, (float)root["_was_1_5"]["space.mapGen.coastWidth"], 1e-5f);
                // Ek 4 · E4C C2a (Ek4-S120, cevap 1 (c)): dört okra yolu birlikte daha kırmızıya, #C08C43 → #C8743E (α'lar aynı; adim_C2.md)
                Assert.AreEqual("C8743E", ColorUtility.ToHtmlStringRGB(t.ColorOf("mapLiberation.frontHatch")), "okra cephe taraması");
                Assert.AreEqual(0.36f, t.ColorOf("mapLiberation.frontHatch").a, 1e-4f, "planın 0,55'i × 0,65 (9b)");
                Assert.AreEqual("7B5E3B", ColorUtility.ToHtmlStringRGB(t.ColorOf("map.coast")), "Sığınak'ın kıyısı Sade'ninkini ezer");
                Assert.AreEqual("3E3529", ColorUtility.ToHtmlStringRGB(SadeTheme.Active.Get("map.coast")), "Sade tokenı değişmedi");
                // Ek 4 · E4 adım 9c (S64, cevap 9; cevaptaki "(b)" etiketi kayıtta düzeltildi): karartmalar tasarımın kendi değerinde
                Assert.AreEqual(0.81f, t.ColorOf("report.opDim").a, 1e-4f, "OP karartması α 0,81");
                Assert.AreEqual(0.87f, t.ColorOf("report.dim").a, 1e-4f, "FIN karartması α 0,87");
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Ek 5 (tokens_siginak “_1_6”, adım adım işaretlenir; meta.version 1.4 kalır; plan E5_Ek5 §0.4, Ek5-V8): <see cref="RaidTokens_Ek5"/>'in
        /// Sığınak eşi, aynı sözleşme. Yön denetimi adımın betiğinde, Ek5-A0'ın anlık kopyasına karşı. Ek5-B4 (PROMPT_rev6_ek5.md §3.3): Rev6Son
        /// "raid" pozu; "raidKit" değişmez.
        /// </summary>
        [Test]
        public void Tokens_Ek5()
        {
            var t = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "Ek5-V8: sürüm değişmez");
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                // "colors." öneksiz temaya girer; yazı rolleri (type.*) temanın yazı tablosunda (Tokens_Ek4'teki kural)
                bool Has(string p) => p.StartsWith("type.") ? t.type.Any(x => x.role == p.Substring(5)) : HasKey(t, p.StartsWith("colors.") ? p.Substring(7) : p);
                var paths = ((JArray)root["_new_1_6"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(paths);
                Assert.IsEmpty(paths.Where(p => At(p) == null || !Has(p)), "temada karşılığı olmayan 1.6 tokenları");
                var changed = ((JArray)root["_changed_1_6"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(changed);
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_6"]).Properties().Select(p => p.Name), "_changed_1_6 = _was_1_6 anahtarları");
                Assert.IsEmpty(changed.Where(p => At(p) == null), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(paths.Intersect(changed), "bir yol hem yeni hem değişen olamaz");
                Assert.IsEmpty(changed.Where(c => paths.Any(p => c.StartsWith(p + "."))), "yeni düğümün içindeki değişiklik işaretsizdir");
                foreach (var p in changed.Where(p => !SiginakThemeSetup.IsRemoved(At(p))))
                {
                    Assert.IsFalse(JToken.DeepEquals(At(p), root["_was_1_6"][p]), p + ": değişen yolun eski değeri yenisiyle aynı");
                    Assert.IsTrue(Has(p), p + ": değişen yol temada");
                }

                // Ek5-B4 · Rev6Son "raid" pozu; yazılmış SiginakTheme asset'i de aynı (yeniden doldurma yapıldı)
                const string raid = "post.rev6Son.poses.raid.", kit = "post.rev6Son.poses.raidKit.";
                foreach (var (key, was, now) in new[] { ("vig", 0.42f, 0.38f), ("grain", 0.03f, 0.028f) })
                {
                    Assert.AreEqual(was, (float)root["_was_1_6"][raid + key], 1e-6f, key + " Ek 4");
                    Assert.AreEqual(now, t.Number(raid + key), 1e-6f, "raid " + key);
                    Assert.AreEqual(now, SiginakTheme.Active.Number(raid + key), 1e-6f, "SiginakTheme.asset › raid " + key);
                }
                foreach (var key in new[] { "k", "ca", "lift", "edgeBlur" }) Assert.AreEqual(0f, t.Number(raid + key, float.NaN), "baskında mercek yok: " + key);
                Assert.AreEqual(0.25f, t.Number(kit + "vig"), 1e-6f, "raidKit aynı");
                Assert.AreEqual(0.02f, t.Number(kit + "grain"), 1e-6f, "raidKit aynı");

                // Ek5-F1 · K4'ün ölçü tabanı: board.k4v8 yeni; panonun okuduğu yollar F2–F9'da yeni değerini aldı (Rev6Ek5K4LayoutTests onları
                // tasarımın pikselleriyle karşılaştırır), bekleyen kayıt kalmadı (Ek5-F10). Yazılmış SiginakTheme asset'i de aynı
                Assert.IsNull(root["_pending_1_6"], "bekleyen 1.6 değeri yok");
                CollectionAssert.IsSubsetOf(new[] { "tek", "emp", "ana", "uret", "mutf", "gozet" }.Select(k => "board.layoutMm.pockets." + k).Append("board.layoutMm.bosta"), changed, "Ek5-F2: yedi cep canlı yolda");
                CollectionAssert.IsSubsetOf(new[] { "tek", "emp", "ana", "uret", "mutf", "gozet" }.Select(k => "board.layoutMm.cardCentres." + k).Append("cards.sizesMm.person").Append("board.newTag.color"),
                    changed, "Ek5-F3: altı fişin yeri ve boyu canlı yolda");
                CollectionAssert.IsSubsetOf(new[] { "cards.sizesMm.itemChip", "board.layoutMm.itemColumn" }, changed, "Ek5-F4: kit kâğıdının boyu ve yeri canlı yolda");
                CollectionAssert.IsSubsetOf(new[] { "board.layoutMm.deck", "board.layoutMm.deckNoWatch", "board.layoutMm.handLeft" }, changed, "Ek5-F5: destenin yeri canlı yolda");
                Assert.AreEqual(new[] { 731f, 197f }, root["_was_1_6"]["board.layoutMm.deck"].Select(x => (float)x).ToArray(), "Ek 4 destesi");
                foreach (var gone in new[] { "board.k4.ghost", "board.k4.pafta", "board.plates.tr.ghost", "board.plates.tr.sheet", "board.plates.en.sheetLine" })
                    Assert.IsTrue(SiginakThemeSetup.IsRemoved(root.SelectToken(gone)), gone + ": kaldırıldı (Ek5-F5)");
                foreach (var gone in new[] { "color", "ink", "sizeMm", "capMm", "cardOffsetMm" }.Select(k => "board.newTag." + k).Append("board.k4.depot"))
                    Assert.IsTrue(SiginakThemeSetup.IsRemoved(root.SelectToken(gone)) && changed.Contains(gone), gone + ": kaldırıldı (Ek5-F8)");
                CollectionAssert.IsSubsetOf(new[] { "board.layoutMm.depotY", "board.layoutMm.depotH", "board.layoutMm.materialBand", "board.layoutMm.kitBand", "cards.sizesMm.material",
                    "cards.sizesMm.itemDepot", "board.plates.tr.ham", "board.plates.tr.kit" }, changed, "Ek5-F8: DEPO canlı yolda");
                Assert.AreEqual(new[] { 72f, 26.5f }, root["_was_1_6"]["cards.sizesMm.itemChip"].Select(x => (float)x).ToArray(), "Ek 4 çipi");
                Assert.AreEqual(new[] { 86f, -49f, 32.5f }, root["_was_1_6"]["board.layoutMm.itemColumn"].Select(x => (float)x).ToArray(), "Ek 4 sütunu (F3'ün ara yeri değil)");
                // Ek5-F10 · bu aşamada kalkan yollar: temada (yazılmış asset'te de) hiçbir anahtarı yok, eski değeri _was_1_6'da
                var removed = changed.Where(p => SiginakThemeSetup.IsRemoved(At(p))).ToList();
                CollectionAssert.IsSubsetOf(new[] { "board.layoutMm.lostCentre", "board.layoutMm.gearX", "board.depot.reservedInk", "board.k4.lost", "board.k4.chip", "board.k4.hurda.cup",
                    "board.k4.slate.screws", "board.plates.tr.lostTitle", "cards.person", "materials.room.e3.k4Kraft", "materials.room.e4.kayipKagit" }, removed, "Ek5-F10: kalkanlar");
                foreach (var p in removed)
                {
                    Assert.IsTrue(Gone(root, p), p + ": restore: false");
                    foreach (var theme in new[] { t, SiginakTheme.Active }) Assert.IsFalse(HasKey(theme, p), theme.name + ": " + p + " temada kalmış");
                }
                foreach (var theme in new[] { t, SiginakTheme.Active })
                {
                    Assert.AreEqual(0.5f, theme.Number("board.layoutMm.paperLiftMm"), 1e-6f, theme.name + " kâğıt 0,5 mm önde");
                    Assert.AreEqual(1.13234f, theme.Number("board.k4v8.pxPerMm"), 1e-6f, theme.name + " px/mm");
                    Assert.AreEqual(new[] { -0.46f, 0.34f, -0.23f, 0.23f, 0.29f, -0.34f }, new[] { "tek", "emp", "ana", "gozet", "uret", "mutf" }.Select(k => theme.Number("board.k4v8.tiltDeg." + k)).ToArray(), theme.name + " fiş eğimleri");
                    Assert.AreEqual("2B2722", ColorUtility.ToHtmlStringRGB(theme.ColorOf("board.k4v8.colors.ink")), theme.name + " mürekkep");
                    foreach (var c in ((JObject)root["board"]["k4v8"]["colors"]).Properties())
                        Assert.IsTrue(theme.colors.Any(x => x.key == "board.k4v8.colors." + c.Name), theme.name + ": " + c.Name + " renk olarak okunmuyor (saydam renk {hex, alpha} yazılır)");
                    Assert.AreEqual("F2E9CC59", ColorUtility.ToHtmlStringRGBA(theme.ColorOf("board.k4v8.colors.deckFrame")), theme.name + " deste arka yüzünün çerçevesi, alfa 0,35");
                    Assert.AreEqual(new[] { 1.5f, 16f, 0.08f }, new[] { "pocket.frameWidth", "pocket.shadeHeight", "px.order.missing.fillAlpha" }.Select(k => theme.Number("board.k4v8." + k)).ToArray(), theme.name + " cep çerçevesi, iç gölgesi, EKSİK dolgusu");
                    Assert.AreEqual(new[] { 1f, 0.15f }, new[] { "onPaper", "stackStep" }.Select(k => theme.Number("board.k4v8.liftMm." + k)).ToArray(), theme.name + " kart derinliği (Ek5-V248)");
                    // Ek5-F2 · cepler ve bantlar canlıda; bant yazıları §2.3 (BASKIN KADROSU hedef karesinde ve k4v8.js'te 16 / 2)
                    Assert.AreEqual(new[] { 17f, 1.5f, 13f, 21f }, new[] { "em", "spacing", "left", "baseline" }.Select(k => theme.Number("board.k4v8.type.band." + k)).ToArray(), theme.name + " bant yazısı");
                    Assert.AreEqual(new[] { 16f, 2f, 18f }, new[] { "em", "spacing", "baseline" }.Select(k => theme.Number("board.k4v8.type.field." + k)).ToArray(), theme.name + " BASKIN KADROSU");
                    // Ek5-F4 · kit kâğıdı: k4v8.js slip() (0,003 ve 0,004 rad; gölge 5, kayma 2 2), slipEmpty()
                    Assert.AreEqual(new[] { -0.172f, 0.229f }, new[] { 0, 1 }.Select(i => theme.Number("board.k4v8.tiltDeg.kit[" + i + "]")).ToArray(), theme.name + " kit eğimi");
                    Assert.AreEqual(new[] { 15f, 0f, 12f, 18f }, new[] { "em", "spacing", "left", "baseline" }.Select(k => theme.Number("board.k4v8.type.kitPaper." + k)).ToArray(), theme.name + " kit adı");
                    Assert.AreEqual(new[] { 5f, 2f, 2f }, new[] { "blur", "offset[0]", "offset[1]" }.Select(k => theme.Number("board.k4v8.shadow.kit." + k)).ToArray(), theme.name + " kit gölgesi");
                    Assert.AreEqual(new[] { 1f, 1.6f, 5f, 4f }, new[] { "inset", "line", "dash[0]", "dash[1]" }.Select(k => theme.Number("board.k4v8.kit.empty." + k)).ToArray(), theme.name + " boş yuvanın kesik çizgisi");
                    // Ek5-F5 · kapalı destenin sayısı, çerçevesi, iğnesi; açık el
                    Assert.AreEqual(new[] { 84f, 92f, 2f, 100f, 8f, 5f }, new[] { "type.deckDigit.em", "type.deckDigit.baseline", "deck.frameWidth", "deck.pin.centre[0]", "deck.pin.centre[1]", "deck.pin.r" }.Select(k => theme.Number("board.k4v8." + k)).ToArray(), theme.name + " deste");
                    Assert.AreEqual(new[] { 4f, 2f, 190f }, new[] { "columns", "rows", "rowPx" }.Select(k => theme.Number("board.k4v8.hand." + k)).ToArray(), theme.name + " açık el");
                    Assert.AreEqual(0f, theme.Number("board.k4v8.post.bloomIntensity", -1f), theme.name + " K4 parıltısı (S124)");
                    Assert.AreEqual("ÜRETİM", theme.Text("board.plates.tr.uret"));
                    Assert.AreEqual("BASKIN KADROSU", theme.Text("board.plates.tr.field"));
                }
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Sayaç rayı (22 Aralık 2026, SonSalter_SayacRayi; tokens_siginak “_1_7”, meta.version 1.4 kalır): <see cref="Tokens_Ek5"/>'in sözleşmesi.
        /// “_new_1_7”teki yol dosyada ve temada; “_changed_1_7” = “_was_1_7” anahtarları; değişen yol dosyada, eskisinden farklı ve değeri
        /// varsa temada; kaldırılanlar (<c>restore: false</c>) temada yok (yazılmış SiginakTheme asset'inde de). Somut değerler: FON kalktı,
        /// beş plaka, EN rolü, gövde kopyasında boşaltılan yuva yok.
        /// </summary>
        [Test]
        public void Tokens_SayacRayi()
        {
            var t = Fresh(out var report);
            try
            {
                Assert.IsEmpty(report.BadHex, "okunamayan renkler");
                var root = JObject.Parse(Json);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "sürüm değişmez");
                StringAssert.Contains("_new_1_7", (string)root["meta"]["newMarker"], "işaret kuralı anlatılır");
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                bool Has(string p) => p.StartsWith("type.") ? t.type.Any(x => x.role == p.Substring(5)) : HasKey(t, p.StartsWith("colors.") ? p.Substring(7) : p);
                var paths = ((JArray)root["_new_1_7"]).Select(p => (string)p).ToList();
                CollectionAssert.AreEquivalent(new[] { "type.counterPlateLabelEn" }, paths);
                Assert.IsEmpty(paths.Where(p => At(p) == null || !Has(p)), "temada karşılığı olmayan 1.7 tokenları");
                var changed = ((JArray)root["_changed_1_7"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(changed);
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_7"]).Properties().Where(p => !p.Name.StartsWith("_")).Select(p => p.Name), "_changed_1_7 = _was_1_7 anahtarları");
                Assert.IsEmpty(changed.Where(p => At(p) == null), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(paths.Intersect(changed), "bir yol hem yeni hem değişen olamaz");
                foreach (var p in changed.Where(p => !SiginakThemeSetup.IsRemoved(At(p))))
                {
                    Assert.IsFalse(JToken.DeepEquals(At(p), root["_was_1_7"][p]), p + ": değişen yolun eski değeri yenisiyle aynı");
                    if (HasValue(At(p))) Assert.IsTrue(Has(p), p + ": değişen yol temada");
                }
                var removed = changed.Where(p => SiginakThemeSetup.IsRemoved(At(p))).ToList();
                CollectionAssert.AreEquivalent(new[] { "space.counterPlate.lineStepEnPx", "space.counterPlate.k1.rackMount.enLiftM" }, removed, "kalkanlar: EN satır adımı ve kaldırması");
                foreach (var p in removed)
                {
                    Assert.IsTrue(Gone(root, p), p + ": restore: false");
                    foreach (var theme in new[] { t, SiginakTheme.Active }) Assert.IsFalse(HasKey(theme, p), theme.name + ": " + p + " temada kalmış");
                }
                foreach (var theme in new[] { t, SiginakTheme.Active })
                {
                    string who = theme.name + " ";
                    Assert.IsTrue(theme.TryType("counterPlateLabel", out var tr), who + "TR plaka rolü");
                    Assert.IsTrue(theme.TryType("counterPlateLabelEn", out var en), who + "EN plaka rolü");
                    Assert.AreEqual(18.75f, tr.size, 1e-4f, who + "TR punto");
                    Assert.AreEqual(17.25f, en.size, 1e-4f, who + "EN punto");
                    Assert.AreEqual(26f, theme.Number("space.counterPlate.hEnPx"), who + "EN 26");
                    for (int i = 0; i < 5; i++)
                    {
                        Assert.AreEqual(169f, theme.Number("space.counterPlate.k1.wPx[" + i + "]"), 1e-4f, who + "wPx " + i);
                        Assert.IsTrue(theme.TryNumber("counterPlate.lightFactor[" + i + "]", out _), who + "lightFactor " + i);
                    }
                    Assert.IsFalse(theme.TryNumber("space.counterPlate.k1.xPx[5]", out _), who + "beş plaka");
                    Assert.IsFalse(theme.TryNumber("counterPlate.lightFactor[5]", out _), who + "beş lightFactor");
                }
                CollectionAssert.IsEmpty((JArray)At("layout3d.counterBank.bodyMesh.emptySlots"), "gövde kopyasında boşaltılan yuva yok");
                CollectionAssert.AreEqual(new[] { "counterFraction" }, ((JArray)At("layout3d.counterBank.bodyMesh.splitSlots")).Select(x => (string)x), "kesir levhaları yine ayrı renderer'da");
                Assert.AreEqual(499.64f, (float)At("space.counterPlate.k1.screenY"), 1e-4f, "üst kenar aynı");
                Assert.AreEqual(0.0018159f, (float)At("space.counterPlate.k1.rackMount.rootScale"), 1e-7f, "kök ölçeği aynı");
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Ek 4 · E5 (raid_tokens 1.5, adım adım işaretlenir; meta.version E6'ya dek 1.4; plan §0.5): <see cref="Tokens_Ek4"/>'ün baskın eşi.
        /// “_new_1_5”teki her yol dosyada ve temada; “_changed_1_5” = “_was_1_5” anahtarları; değişen yol dosyada, temada ve eski değerinden
        /// farklı; bir yol hem yeni hem değişen değil. Yolun 1.4'te olup olmadığını (testin göremediği yön) her token düzenlemesinden sonra
        /// adımın betiği git HEAD'e karşı denetler (adım günlüğü). B2 (Ek4-S7): kamera tasarımın sboard.js:54–56'sıydı; Ek5-B1'den beri o
        /// değerler _was_1_6'da, yenileri <see cref="RaidTokens_Ek5"/>'te. Yakın/uzak 0,1 / 200 ve uzaklık 20 (Ek4-V156) sürer.
        /// </summary>
        [Test]
        public void RaidTokens_Ek4()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "sürüm E6'da 1.5 olur");
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key)) || t.strings.Any(s => Matches(s.key, key));
                var paths = ((JArray)root["_new_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(paths);
                // labels.rev6 bütün düğümleriyle Ek 5'te kalktı (Ek5-B6a, Ek5-Za; restore: false)
                var missing = paths.Where(p => !Gone(root, p)).Where(p => At(p) == null || !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.5 tokenları: " + string.Join(", ", missing));
                var changed = ((JArray)root["_changed_1_5"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(changed);
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_5"]).Properties().Select(p => p.Name), "_changed_1_5 = _was_1_5 anahtarları");
                Assert.IsEmpty(changed.Where(p => At(p) == null), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(paths.Intersect(changed), "bir yol hem yeni hem değişen olamaz");
                foreach (var p in changed.Where(p => !SiginakThemeSetup.IsRemoved(At(p))))
                {
                    Assert.IsFalse(JToken.DeepEquals(At(p), root["_was_1_5"][p]), p + ": değişen yolun eski değeri yenisiyle aynı");
                    Assert.IsTrue(Has(p), p + ": değişen yol temada");
                }
                Assert.IsFalse(t.colors.Any(c => c.key.StartsWith("_")) || t.numbers.Any(n => n.key.StartsWith("_")) || t.strings.Any(s => s.key.StartsWith("_")),
                    "sürüm işaretleri temaya girmez");

                // B2 · kamera (PROMPT Ek 4 §6.1, §8.2; sboard.js:54–56): Ek 5'te aşıldı (Ek5-B1), Ek 4'ün değerleri _was_1_6'da
                var was16 = (JObject)root["_was_1_6"];
                CollectionAssert.AreEqual(new[] { 35.3f, 45f, 0f }, ((JArray)was16["camera.eulerDeg"]).Select(x => (float)x));
                Assert.AreEqual(89.27f, (float)was16["camera.pixelsPerUnitAt1080"], 1e-4f);
                Assert.AreEqual(6.04891f, (float)was16["camera.orthographicSizeAt1080"], 1e-5f);
                Assert.AreEqual(72.9f, (float)was16["camera.heightPxPerUnit"], 1e-4f);
                CollectionAssert.AreEqual(new[] { 960, 528 }, ((JArray)was16["camera.framing.boardCenterAt1080"]).Select(x => (int)x));
                // Ek 5'te değişmeyenler
                Assert.AreEqual(20f, t.Number("camera.distance"), "Ek4-V156");
                Assert.AreEqual(0.1f, t.Number("camera.nearFar[0]"), 1e-5f);
                Assert.AreEqual(200f, t.Number("camera.nearFar[1]"));
                CollectionAssert.AreEqual(new[] { 35f, 45f, 0f }, ((JArray)root["_was_1_5"]["camera.eulerDeg"]).Select(x => (float)x));
                Assert.AreEqual(88.388f, (float)root["_was_1_5"]["camera.pixelsPerUnitAt1080"], 1e-4f);
                // Yazılmış RaidTheme asset'i dosyayla aynı (içe aktarım yapıldı)
                var live = RaidTheme.Active;
                foreach (var key in new[] { "camera.eulerDeg[0]", "camera.pixelsPerUnitAt1080", "camera.distance", "camera.nearFar[0]", "camera.nearFar[1]" })
                    Assert.AreEqual(t.Number(key), live.Number(key, float.NaN), 1e-5f, "RaidTheme.asset › " + key);
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Ek 5 (raid_tokens “_1_6”, adım adım işaretlenir; meta.version 1.4 kalır; plan E5_Ek5 §0.4, Ek5-V8): “_new_1_6”daki her yol dosyada ve
        /// temada; “_changed_1_6” = “_was_1_6” anahtarları; değişen yol dosyada, temada ve eski değerinden farklı; bir yol hem yeni hem değişen
        /// değil; yeni düğümün içi ayrıca işaretlenmez. Yolun Ek 5'ten önce olup olmadığını (testin göremediği yön) her token düzenlemesinden
        /// sonra adımın betiği Ek5-A0'ın anlık kopyasına karşı denetler (adım günlüğü). Ek5-B1 (PROMPT_rev6_ek5.md §3.2): kamera; yazılmış
        /// RaidTheme asset'i dosyayla aynı.
        /// </summary>
        [Test]
        public void RaidTokens_Ek5()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                Assert.AreEqual("1.4", (string)root["meta"]["version"], "Ek5-V8: sürüm değişmez");
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key)) || t.strings.Any(s => Matches(s.key, key));
                var paths = ((JArray)root["_new_1_6"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(paths);
                var missing = paths.Where(p => At(p) == null || !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.6 tokenları: " + string.Join(", ", missing));
                var changed = ((JArray)root["_changed_1_6"]).Select(p => (string)p).ToList();
                CollectionAssert.AllItemsAreUnique(changed);
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_6"]).Properties().Select(p => p.Name), "_changed_1_6 = _was_1_6 anahtarları");
                Assert.IsEmpty(changed.Where(p => At(p) == null), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(paths.Intersect(changed), "bir yol hem yeni hem değişen olamaz");
                Assert.IsEmpty(changed.Where(c => paths.Any(p => c.StartsWith(p + "."))), "yeni düğümün içindeki değişiklik işaretsizdir");
                foreach (var p in changed.Where(p => !SiginakThemeSetup.IsRemoved(At(p))))
                {
                    Assert.IsFalse(JToken.DeepEquals(At(p), root["_was_1_6"][p]), p + ": değişen yolun eski değeri yenisiyle aynı");
                    Assert.IsTrue(Has(p), p + ": değişen yol temada");
                }
                Assert.IsFalse(t.colors.Any(c => c.key.StartsWith("_")) || t.numbers.Any(n => n.key.StartsWith("_")) || t.strings.Any(s => s.key.StartsWith("_")),
                    "sürüm işaretleri temaya girmez");

                // Ek5-B1 · kamera (PROMPT_rev6_ek5.md §3.2)
                CollectionAssert.AreEqual(new[] { 45f, 45f, 0f }, new[] { t.Number("camera.eulerDeg[0]"), t.Number("camera.eulerDeg[1]"), t.Number("camera.eulerDeg[2]") });
                Assert.AreEqual(114.905f, t.Number("camera.pixelsPerUnitAt1080"), 1e-4f);
                Assert.AreEqual(4.69954f, t.Number("camera.orthographicSizeAt1080"), 1e-5f);
                Assert.AreEqual(540f / 114.905f, t.Number("camera.orthographicSizeAt1080"), 2e-5f, "boy = 540 / ppu");
                Assert.AreEqual(162.5f, t.Number("camera.tileDiamondPx[0]"), 1e-4f);
                Assert.AreEqual(115f, t.Number("camera.tileDiamondPx[1]"), 1e-4f);
                Assert.AreEqual(81.25f, t.Number("camera.heightPxPerUnit"), 1e-4f);
                Assert.AreEqual(960f, t.Number("camera.framing.boardCenterAt1080[0]"));
                Assert.AreEqual(532f, t.Number("camera.framing.boardCenterAt1080[1]"));
                CollectionAssert.AreEqual(new[] { -16.0348f, 28.2351f, -24.0348f },
                    new[] { t.Number("camera.positionShifted[0]"), t.Number("camera.positionShifted[1]"), t.Number("camera.positionShifted[2]") }, "yalnız referans (uzaklık 40)");
                Assert.AreEqual("0C0E0F", ColorUtility.ToHtmlStringRGB(t.Get("table.cameraBg")));

                // Ek5-C3 · parçaların durum malzemeleri (PROMPT_rev6_ek5.md §4); oyundaki kopyası RaidPieceLibrary.pieceState (RaidPieceStateTests)
                CollectionAssert.AreEqual(new[] { "6A120C", "FF2A18", "3E1310", "6A8D7E", "4D5558" },
                    new[] { "machine.ring", "machine.glow", "machine.done", "pawn.doneFront", "pawn.doneBand" }.Select(k => ColorUtility.ToHtmlStringRGB(t.Get("pieceState." + k))));
                CollectionAssert.AreEqual(new[] { 1.4f, 2.6f, 0.4f, 0.4f, 0.5f },
                    new[] { "machine.normal", "machine.active", "machine.doneSmoothness", "pawn.doneBandMetallic", "pawn.doneBandSmoothness" }.Select(k => t.Number("pieceState." + k)));

                // Ek5-C5 · parçaların çevrilen yazıları (PROMPT_rev6_ek5.md §5.2; Ek5-S97 b); prefab ve malzemeler aynı değerde (RaidPieceTextTests)
                CollectionAssert.AreEqual(new[] { "E9E4D6", "F2F6EF", "ECE6CF", "9A9A9A" },
                    new[] { "doorSign.entry", "doorSign.exit", "crate.color", "cooling.color" }.Select(k => ColorUtility.ToHtmlStringRGB(t.Get("pieceText." + k))));
                CollectionAssert.AreEqual(new[] { 0.35f, 0.7f, 0.55f, 0.86f, 0.215f, 0.14109f, 0.0375f },
                    new[] { "envK", "doorSign.envK", "doorSign.emission", "doorSign.sizeU[0]", "doorSign.sizeU[1]", "doorSign.emU", "cooling.emU" }.Select(k => t.Number("pieceText." + k)));

                // Ek5-B2b · pafta (PROMPT_rev6_ek5.md §3.4): Ek 4'ün değerleri _was_1_6'da
                foreach (var (key, was, now) in new[] { ("board.topSizeUnits", 8.84f, 8.92f), ("board.rimUnits", 0.42f, 0.46f), ("board.thickness", 0.3f, 0.32f),
                             ("board.bodyDropUnits", 0.003f, 0.05f), ("board.metallic", 0.3f, 0.18f), ("board.side.metallic", 0.85f, 0.8f), ("board.side.smoothness", 0.68f, 0.64f) })
                {
                    Assert.AreEqual(was, (float)root["_was_1_6"][key], 1e-5f, key + " Ek 4");
                    Assert.AreEqual(now, t.Number(key), 1e-5f, key);
                }
                foreach (var (key, hex) in new[] { ("board.base", "7F898D"), ("board.rim", "4B545A"), ("board.side.color", "3A4146"), ("board.joints.color", "4A5054"),
                             ("board.edgeStrip.color", "C3CBCF"), ("board.labels.color", "EEF2F3") })
                    Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(t.Get(key)), key);
                Assert.AreEqual(8 + 2 * t.Number("board.rimUnits"), t.Number("board.topSizeUnits"), 1e-5f, "dış ölçü = 8 + 2 · kenar");
                Assert.AreEqual(t.Number("board.plates.sizeUnits[1]"), t.Number("board.bodyDropUnits"), 1e-6f, "gövdenin üstü plakanın altında");
                Assert.AreEqual(9f, t.Number("board.plates.toneSeed"));
                CollectionAssert.AreEqual(new[] { 0.97f, 0.982f, 0.994f, 1.006f, 1.018f, 1.03f }, Enumerable.Range(0, 6).Select(i => t.Number("board.plates.tones[" + i + "]")));
                Assert.AreEqual(0.12f, t.Number("board.edgeStrip.emission"), 1e-6f);

                // Ek5-B3 · masa ve envK (PROMPT_rev6_ek5.md §3.3, §3.4; Ek5-S15 a)
                foreach (var (key, was, now) in new[] { ("table.y", -0.36f, -0.43f), ("table.metallic", 0.75f, 0.7f), ("table.smoothness", 0.58f, 0.48f), ("table.envK", 0.35f, 0.22f),
                             ("board.envK", 0.45f, 0.4f), ("light.ambient.reflectionIntensity", 0.55f, 1f) })
                {
                    Assert.AreEqual(was, (float)root["_was_1_6"][key], 1e-5f, key + " Ek 4");
                    Assert.AreEqual(now, t.Number(key), 1e-5f, key);
                }
                Assert.AreEqual("2B2F32", ((string)root["_was_1_6"]["table.color"]).TrimStart('#'));
                Assert.AreEqual("131517", ColorUtility.ToHtmlStringRGB(t.Get("table.color")));
                Assert.AreEqual(t.Number("table.y"), t.Number("table.center[1]"), 1e-6f); Assert.AreEqual(t.Number("table.y"), t.Number("table.centerBoard[1]"), 1e-6f);
                Assert.AreEqual(0.35f, t.Number("board.side.envK"), 1e-6f); Assert.AreEqual(0.35f, t.Number("board.joints.envK"), 1e-6f); Assert.AreEqual(1f, t.Number("board.edgeStrip.envK"), 1e-6f);
                Assert.AreEqual(0.55f, t.Number("kitPages.ek4Frozen.reflectionIntensity"), 1e-6f, "Baskin-ortamlari sayfası Ek 4 değerinde donuk");
                // Ek5-I1b (Ek5-S174, Ek5-V408) · yönlü ortam: kip ve baskının kendi küpü; sonda Unity'nin yazmadığı alan, varlıkta
                foreach (var (key, was, now) in new[] { ("light.ambient.mode", "Gradient", "SH"),
                             ("light.ambient.reflectionCube", "Assets/Corrigible/Desk/Art/Rev6/Ek4/Env/e4_roomenv_kup.hdr", "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Env/e5_baskin_kup.hdr") })
                {
                    Assert.AreEqual(was, (string)root["_was_1_6"][key], key + " Ek 4");
                    Assert.IsTrue(t.TryText(key, out var text), key); Assert.AreEqual(now, text, key);
                }
                Assert.IsTrue(t.TryText("light.ambient.probe", out var probe)); Assert.AreEqual("Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Env/e5_baskin_ortam_sh.asset", probe);
                Assert.AreEqual("BFD2E6", ColorUtility.ToHtmlStringRGB(t.Get("light.ambient.probeSource.hemiSky"))); Assert.AreEqual("1C1A1C", ColorUtility.ToHtmlStringRGB(t.Get("light.ambient.probeSource.hemiGround")));
                Assert.AreEqual(0.62f, t.Number("light.ambient.probeSource.hemiIntensityThree"), 1e-6f, "yarımkürenin şiddeti (SonSalter_BaskinYenileme; hedef kareyle ölçüldü)");
                // Ek5-B7 (Ek5-S15 a): ortamın içindeki ortalama envK; sahne token ÷ bu değeri taşır. Gradient'in renk tokenları değişmez (Ek5-I1b'den beri ışığa girmez,
                // geri dönüş için durur; Baskin-ortamlari sayfası kendi donuk kopyasını okur)
                Assert.AreEqual(0.35f, t.Number("light.ambient.gradientEnvK"), 1e-6f);
                foreach (var (key, same) in new[] { ("light.ambient.sky[1]", 0.69f), ("light.ambient.equator[1]", 0.33f), ("light.ambient.ground[1]", 0.25f) })
                    Assert.AreEqual(same, t.Number(key), 1e-6f, key + " değişmedi");

                // Ek5-B4 · son işlem (PROMPT_rev6_ek5.md §3.3; Ek5-V11: sahne/R01.json'un GTAO'su değil); sayfanın donuk kopyası = Ek 4 değeri.
                // Bloom şiddeti Ek5-C7'de hedef karedeki lamba halesinden (0,32; PROMPT'un 0,16'sı three'nin beş katmanlı toplamı)
                foreach (var (key, was, now) in new[] { ("post.exposureEV", 0.737f, 0.648f), ("post.bloom.intensity", 0.16f, 0.52f), ("post.bloom.scatter", 0.4f, 0.62f), ("post.ssao.intensity", 0.85f, 1.05f) })
                {
                    Assert.AreEqual(was, (float)root["_was_1_6"][key], 1e-5f, key + " Ek 4");
                    Assert.AreEqual(now, t.Number(key), 1e-5f, key);
                    Assert.AreEqual(was, t.Number("kitPages.ek4Frozen." + key), 1e-5f, key + " · Baskin-ortamlari sayfasında donuk");
                }
                Assert.AreEqual(0.737f + Mathf.Log(0.94f, 2), t.Number("post.exposureEV"), 1e-3f, "Ek 4'ün pozlaması + log₂ 0,94");
                foreach (var (key, same) in new[] { ("post.bloom.threshold", 1f), ("post.ssao.radius", 0.3f), ("post.ssao.directLightingStrength", 0.9f) })
                    Assert.AreEqual(same, t.Number(key), 1e-5f, key + " değişmedi");
                // Ek5-B5 · işaretler ve yol (PROMPT_rev6_ek5.md §3.5); menfez (Ek5-S72, Ek5-V91) yeni düğüm; gate ve needle Ek5-B6a'da kalktı (aşağıda)
                foreach (var (key, was, now) in new[] { ("marks.rev6.sizes.default", 0.985f, 0.96f), ("marks.rev6.y.walk", 0.005f, 0.006f), ("marks.rev6.y.exit", 0.005f, 0.006f),
                             ("marks.rev6.y.hover", 0.006f, 0.007f), ("marks.rev6.y.target", 0.006f, 0.0065f), ("marks.rev6.y.incoming", 0.006f, 0.0065f), ("marks.rev6.y.rings", 0.0065f, 0.007f),
                             ("marks.rev6.y.brackets", 0.007f, 0.0075f), ("marks.rev6.y.sel", 0.007f, 0.0085f), ("marks.path.y", 0.012f, 0.013f), ("marks.path.jointR", 0.07f, 0.075f),
                             ("marks.path.jointY", 0.013f, 0.014f), ("marks.path.arrowY", 0.013f, 0.014f) })
                {
                    Assert.AreEqual(was, (float)root["_was_1_6"][key], 1e-6f, key + " Ek 4");
                    Assert.AreEqual(now, t.Number(key), 1e-6f, key);
                }
                foreach (var (key, now) in new[] { ("marks.rev6.sizes.hoverObj", 1f), ("marks.rev6.y.hoverObj", 0.007f), ("marks.rev6.y.targetX", 0.0065f), ("marks.rev6.vent.size", 0.96f),
                             ("marks.rev6.vent.renderOrder", 1f), ("marks.path.segUnits[0]", 0.16f), ("marks.path.segUnits[1]", 0.08f), ("marks.path.arrow[0][0]", 0.21f), ("marks.path.arrow[1][1]", 0.16f) })
                    Assert.AreEqual(now, t.Number(key), 1e-6f, key);
                foreach (var (key, same) in new[] { ("marks.rev6.sizes.guide", 1.02f), ("marks.rev6.sizes.rings", 1.04f), ("marks.rev6.sizes.sel", 0.96f), ("marks.rev6.y.guide", 0.008f),
                             ("marks.rev6.renderOrder.default", 2f), ("marks.rev6.renderOrder.sel", 3f), ("marks.path.renderOrder", 4f), ("marks.path.stepUnits", 0.26f), ("marks.path.trimStart", 0.42f), ("marks.path.trimEnd", 0.38f) })
                    Assert.AreEqual(same, t.Number(key), 1e-6f, key + " değişmedi");
                // Ek5-B6a · kalkanlar (Ek 4'ün yordamsal paftası ve cıvataları, oda kayması, okunmayan kamera ve işaret tokenları): düğüm
                // {"removed": true, "restore": false}, değer _was_1_6'da, temada yok (Ek5-Za, Ek5-V100: okuyanı yok; öncesinde temada eski değeriyle
                // duruyordu). Ek5-G3b · bekleyen kit listesi (kits.gate.rev6Pending) aynı yolla kalktı: on iki kiti Rev9 kapısı ölçer. Ek5-Za ·
                // Ek 4'ün etiketleri ve eski HUD'un okuyansız kalan grupları
                var removed = new[] { "board.pagePitchUnits", "board.noise", "board.noiseScalePx", "board.brush", "board.grid", "board.gridWUnits", "board.cross",
                    "board.edgeLine", "board.edgeWUnits", "board.bolts", "board.textures", "board.texturePxPerUnit", "board.unity", "camera.diamondWidthOverHeight",
                    "camera.framing.viewportUI", "camera.framing.rule", "marks.rev6.sizes.needle", "marks.rev6.y.gate", "marks.rev6.y.needle",
                    "labels.rev6.flag", "labels.rev6.anchors", "intents.rev6", "kits.gate.rev6Pending",
                    "labels.rev6.tag", "labels.rev6.place", "labels.rev6.damage", "labels.rev6.unity", "labels.rev6.font", "turnStrip", "phaseChip", "resultCard", "layout1080.resultMemo",
                    "layout1080.rulesCard", "strings.tr2.result", "strings.en.result", "radioDesk", "blueprint.hoverS", "motion.blueprintStampS", "marks.belt", "marks.beltStopped" };
                CollectionAssert.AreEquivalent(removed, changed.Where(p => SiginakThemeSetup.IsRemoved(At(p))), "1.6'da kalkan yollar");
                foreach (var p in removed)
                {
                    Assert.IsTrue(Gone(root, p), p + ": restore: false");
                    foreach (var theme in new[] { t, RaidTheme.Active })
                        Assert.IsFalse(theme.colors.Any(c => Matches(c.key, p)) || theme.numbers.Any(n => Matches(n.key, p)) || theme.strings.Any(s => Matches(s.key, p)), theme.name + ": " + p + " temada kalmış");
                }
                Assert.AreEqual(8.9f, (float)root["_was_1_6"]["board.pagePitchUnits"], 1e-6f); Assert.AreEqual(1.743f, (float)root["_was_1_6"]["camera.diamondWidthOverHeight"], 1e-6f);
                // Ek5-D2a · etiketler (PROMPT_rev6_ek5.md §3.6): Ek 5'in bütün değerleri yeni düğümde; iğneli bayrak kalktı. Prefab eşliği RaidLabelFocusTests'te.
                // Parçanın etiketi, sıra kutusu ve hasar damgası SonSalter_BaskinYenileme'den (veri/hud_olculer.json › etiket, can, hasar)
                foreach (var (key, now) in new[] { ("tag.heightPx", 32f), ("tag.radiusPx", 4f), ("tag.edge.width", 1.5f), ("tag.edgeSel.width", 2.4f), ("tag.leadWidthPx", 24f), ("tag.pipPx", 14f), ("tag.pipGapPx", 4f),
                             ("tag.armorPx[0]", 13f), ("tag.armorWidthPx", 20f), ("tag.loadWidthPx", 24f), ("place.fontPx", 16f), ("place.letterSpacingPx", 1f), ("order.boxPx", 44f), ("order.fontPx", 25f), ("order.frame.width", 2.2f),
                             ("unit.heightPx", 44f), ("unit.linePx", 5f), ("unit.pipPx", 18f), ("unit.pipGapPx", 5f), ("unit.pipStrokePx", 2.5f),
                             ("damage.boxPx[0]", 78f), ("damage.boxPx[1]", 56f), ("damage.fontPx", 40f), ("damage.framePx", 3f), ("damage.seconds", 1.05f), ("damage.popSeconds", 0.09f), ("damage.settleSeconds", 0.2f),
                             ("damage.start", 0.4f), ("damage.peak", 1.28f), ("damage.risePx", 26f), ("damage.fadeSeconds", 0.25f), ("order.glowLinearK", 1f), ("damage.glowLinearK", 0.75f), ("guide.heightPx", 32f), ("guide.fontPx", 16f), ("guide.letterSpacingPx", 1.5f),
                             // Ek5-D2b · bağlantı noktaları ve tepeler (sr7.js / sa8.js TOP; Ek 4'ün çapaları ve kapı alanları kalktı)
                             ("tag.iconPx", 26f), ("tag.leadCenterPx", 8f), ("guide.offsetPx[0]", 6f), ("guide.offsetPx[1]", 20f), ("anchors.pawnPx[0]", 0f), ("anchors.pawnPx[1]", 26f),
                             ("anchors.machinePx[0]", 0f), ("anchors.machinePx[1]", 7f), ("anchors.buildingPx[1]", 22f), ("anchors.pawnHeight", 1.2f), ("anchors.dogHeight", 0.72f), ("anchors.robotHeight", 1.34f),
                             ("anchors.droneHeight", 1.18f), ("anchors.armoredDroneHeight", 1.2f), ("anchors.mortarHeight", 1.09f), ("anchors.copierHeight", 1.26f), ("anchors.assemblerHeight", 1.17f), ("anchors.machineHeight", 1.05f), ("anchors.civilHeight", 1.2f), ("anchors.damageHeight", 1.1f) })
                    Assert.AreEqual(now, t.Number("labels.ek5." + key), 1e-6f, "labels.ek5." + key);
                foreach (var (key, hex) in new[] { ("tag.fill", "1F2326"), ("tag.edge", "5B6469"), ("tag.edgeSel", "F5D646"), ("tag.ok", "3DD68C"), ("tag.ai", "EF4B3C"), ("tag.obj", "F0A830"), ("tag.civ", "5AA2F0"), ("place.kinds.civ", "5AA2F0"), ("place.kinds.copy", "E3AE74"), ("place.copyEdge", "B5651D"),
                             ("unit.fill", "141A1C"), ("unit.team", "87E7AB"), ("unit.machine", "FF5C4A"), ("unit.shield", "D7DEDF"), ("order.ink", "1A0705"), ("damage.fill", "D8301F"), ("damage.ink", "FFFFFF") })
                    Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(t.Get("labels.ek5." + key)), "labels.ek5." + key);
                Assert.AreEqual(60f, (float)root["_was_1_6"]["labels.rev6.flag"]["needleToPx"] - (float)root["_was_1_6"]["labels.rev6.flag"]["needleFromPx"], 1e-6f, "iğne 60 px'ti");
                Assert.AreEqual(t.Number("labels.ek5.unit.heightPx"), t.Number("labels.ek5.order.boxPx"), 1e-6f, "sıra kutusu etiketin boyunda"); Assert.AreEqual(t.Number("labels.ek5.order.boxPx") / 2, t.Number("labels.ek5.order.sidePx"), 1e-6f, "kutu etiketin soluna yapışık");
                Assert.AreEqual(-36f, (float)root["_was_1_6"]["labels.rev6.anchors"]["pawnPx"][1], 1e-6f); Assert.AreEqual(8, ((JObject)root["_was_1_6"]["labels.rev6.anchors"]["doors"]).Count, "kapı etiketleri");
                // Ek5-D3 · niyet okları (PROMPT_rev6_ek5.md §3.6; sr7.js, sa8.js intent()); sahnedeki kopyası RaidLabelFocusTests'te, çizimi RaidIntentLayerTests'te
                foreach (var (key, now) in new[] { ("canvasOrder", 9f), ("attack.halfPx[0]", 5.4f), ("attack.halfPx[1]", 12f), ("attack.headPx", 28f), ("attack.headHalfPx", 17.5f), ("push.halfPx[0]", 6f), ("push.halfPx[1]", 14f), ("shield.under.width", 10f),
                             ("shield.underAlpha", 0.92f), ("shield.line.width", 5.5f), ("shield.headPx", 22f), ("shield.headLeadPx", 11f), ("copy.dotStepPx", 14f), ("copy.dotOuterPx", 6f), ("copy.dotInnerPx", 3.8f),
                             ("copy.headPx[0]", 27f), ("copy.headPx[1]", 20f), ("copy.headLeadPx[0]", 12f), ("copy.headLeadPx[1]", 10f), ("trimStartPx", 30f), ("trimEndPx", 14f), ("startHeight", 0.34f), ("endHeight", 0.06f),
                             ("pointHeight", 0.3f), ("curvePx", 80f), ("segments", 24f), ("curve.drone", 0.5f), ("curve.mortar", 2.4f), ("curve.other", 0f), ("fadedAlpha", 0.36f), ("fadedLinearK", 1.1f), ("fadedUnderLinearK", 0.35f), ("fadedUnitHeadLinearK", 0.5f), ("beamGlowLinearK", 0.5f), ("beam.width", 20f), ("beamAlpha", 0.55f),
                             ("beamGlowBlurPx", 16f), ("cancel.width", 4f), ("cancelHalfPx", 13f), ("cancelDashPx[0]", 5f), ("cancelDashPx[1]", 3f) })
                    Assert.AreEqual(now, t.Number("intents.ek5." + key), 1e-6f, "intents.ek5." + key);
                foreach (var (key, hex) in new[] { ("attack.color", "E8402E"), ("attack.edge", "F4EAD8"), ("push.color", "2F8FE0"), ("shield.line", "854005"), ("copy.under", "FFFFFF"), ("copy.color", "854005"), ("beam", "F5D646"), ("beamGlow", "F5D646"), ("cancel", "6FA6FF") })
                    Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(t.Get("intents.ek5." + key)), "intents.ek5." + key);
                Assert.AreEqual(20f, (float)root["_was_1_6"]["intents.rev6"]["headPx"], 1e-6f, "Ek 4'ün değerleri _was_1_6'da");
                // SonSalter_BaskinYenileme PROMPT §5 (veri/hud_olculer.json) · panel: düz koyu yüzey, solda türünün çizgisi; çizimi SteelPanelGraphicTests'te
                foreach (var (key, now) in new[] { ("radiusPx", 0f), ("shadowBlurPx", 30f), ("shadowOffsetYPx", 10f), ("edgeSel.width", 2.6f), ("strip.widthPx", 5f) })
                    Assert.AreEqual(now, t.Number("hud.ek5.panel." + key), 1e-6f, "hud.ek5.panel." + key);
                foreach (var (key, rgba) in new[] { ("fill", "141A1CFF"), ("shadow", "00000073"), ("edgeSel", "F5D646FF"), ("strip.team", "87E7ABFF"), ("strip.ai", "FF5C4AFF"), ("strip.selected", "F5D646FF"), ("strip.neutral", "A9B3B2FF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5.panel." + key)), "hud.ek5.panel." + key);
                // Çelik geçişi, çerçeve, perçin, tur hücreleri, evre rozeti, tuş yazıları ve ayrı SIRA düğmesi kalktı: ne dosyada ne temada
                foreach (var gone in new[] { "panel.edge", "panel.highlight", "panel.screw", "cell", "chip", "order", "go.edge", "go.glow", "go.screw", "turn.chip", "turn.mark", "buttons.orders", "end.key", "end.en", "machines.hint" })
                {
                    Assert.IsNull(At("hud.ek5." + gone), "hud.ek5." + gone + " dosyada kalmış"); Assert.IsFalse(Has("hud.ek5." + gone), "hud.ek5." + gone + " temada kalmış");
                }
                // Onay panellerinin tuş başlığı (Ek5-E2b; gösterilmez, RaidKeyCaps) ve yeşil düğme (hud_olculer › emir); çizimleri SteelPanelGraphicTests'te
                foreach (var (key, now) in new[] { ("key.radiusPx", 3f), ("key.edge.width", 1.2f), ("key.edgePathInsetPx", 0.6f) })
                    Assert.AreEqual(now, t.Number("hud.ek5." + key), 1e-6f, "hud.ek5." + key);
                foreach (var (key, rgba) in new[] { ("key.fill", "1B1F22FF"), ("key.edge", "5B6469FF"), ("go.fill.top", "45DB94FF"), ("go.fill.bottom", "22AE6DFF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5." + key)), "hud.ek5." + key);
                // Mürekkepler (hud_olculer › murekkep)
                foreach (var (key, rgba) in new[] { ("ink.ink", "F3EBE1FF"), ("ink.ink2", "D9D3C8FF"), ("ink.mute", "A9B3B2FF"), ("ink.ai", "FF7A69FF"), ("ink.ok", "87E7ABFF"), ("ink.go", "06271AFF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5." + key)), "hud.ek5." + key);
                // TUR paneli (hud_olculer › tur), yerleşimi RaidTurnPanelTests'te
                foreach (var (key, now) in new[] { ("turn.atPx[0]", 16f), ("turn.atPx[1]", 22f), ("turn.sizePx[0]", 420f), ("turn.sizePx[1]", 106f), ("turn.label.xPx", 27f), ("turn.label.font[2]", 16f), ("turn.label.font[3]", 2.6f),
                             ("turn.number.xPx", 27f), ("turn.number.font[2]", 66f), ("turn.phase.xPx", 117f), ("turn.phase.font[2]", 25f), ("turn.box.xPx", 117f), ("turn.box.yPx", 56f), ("turn.box.sizePx[0]", 53f), ("turn.box.sizePx[1]", 36f),
                             ("turn.box.gapPx", 6f), ("turn.box.font[2]", 18f), ("turn.event.fillAlpha", 0.26f), ("turn.event.barPx", 4f), ("turn.event.iconPx", 22f) })
                    Assert.AreEqual(now, t.Number("hud.ek5." + key), 1e-6f, "hud.ek5." + key);
                foreach (var (key, rgba) in new[] { ("turn.now.fill", "F3EBE1FF"), ("turn.now.ink", "14181AFF"), ("turn.next.fill", "F3EBE112"), ("turn.next.ink", "A9B3B2FF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5." + key)), "hud.ek5." + key);
                // Sağ üstteki dört düğme (hud_olculer › ustDugme), yerleşimi ve görünüşü RaidTopButtonsTests'te; key onay panellerinin
                foreach (var (key, now) in new[] { ("buttons.rightPx", 16f), ("buttons.yPx", 22f), ("buttons.sizePx[0]", 84f), ("buttons.sizePx[1]", 84f), ("buttons.gapPx", 8f), ("buttons.icon.sizePx", 34f), ("buttons.label.font[2]", 15f),
                             ("buttons.badge.sizePx", 26f), ("buttons.badge.overPx", 8f), ("buttons.badge.font[2]", 15f), ("buttons.key.rightPx", 36f), ("buttons.key.heightPx", 24f), ("buttons.key.minWidthPx", 24f), ("buttons.key.padPx", 12f),
                             ("buttons.key.font[2]", 14f) })
                    Assert.AreEqual(now, t.Number("hud.ek5." + key), 1e-6f, "hud.ek5." + key);
                foreach (var (key, rgba) in new[] { ("badge.fill", "FF5C4AFF"), ("buttons.badge.ink", "FFFFFFFF"), ("buttons.ink", "D9D3C8FF"), ("buttons.held", "F5D646FF"), ("buttons.retreat.ink", "FF7A69FF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5." + key)), "hud.ek5." + key);
                // Geri al, EMRİ İLET ve makine paneli (hud_olculer › geriAl, emir, makineler), yerleşimi ve görünüşü RaidCommandTests'te
                foreach (var (key, now) in new[] { ("undo.atPx[0]", 400f), ("undo.atPx[1]", 16f), ("undo.sizePx[0]", 104f), ("undo.sizePx[1]", 104f), ("undo.icon.sizePx", 40f), ("undo.label.font[2]", 16f), ("undo.offAlpha", 0.42f),
                             ("end.atPx[0]", 16f), ("end.atPx[1]", 16f), ("end.sizePx[0]", 372f), ("end.sizePx[1]", 104f), ("end.label.xPx", 26f), ("end.label.font[2]", 35f), ("end.sub.xPx", 27f), ("end.sub.font[2]", 17f), ("end.enter.rightPx", 20f),
                             ("end.enter.sizePx", 50f), ("end.pressed.scale", 0.97f), ("end.pressed.light", 1.22f), ("machines.atPx[0]", 16f), ("machines.atPx[1]", 16f), ("machines.sizePx[0]", 488f), ("machines.sizePx[1]", 104f),
                             ("machines.title.xPx", 27f), ("machines.title.font[2]", 27f), ("machines.count.rightPx", 20f), ("machines.count.font[2]", 22f), ("machines.slice.xPx", 27f), ("machines.slice.yPx", 55f), ("machines.slice.heightPx", 30f),
                             ("machines.slice.gapPx", 7f) })
                    Assert.AreEqual(now, t.Number("hud.ek5." + key), 1e-6f, "hud.ek5." + key);
                foreach (var (key, rgba) in new[] { ("machines.fill", "180C0BFF"), ("machines.title.ink", "FF8573FF"), ("machines.slice.now", "FF5C4AFF"), ("machines.slice.done", "F3EBE124"), ("machines.slice.next", "FF5C4A33") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5." + key)), "hud.ek5." + key);
                // Sağ alt köşenin üç kutusu aynı boyda ve kenarda; makine paneli iki düğmenin toplam eninde. KURALLAR kartı düğmelerin üst kenarını geçmez
                Assert.AreEqual(t.Number("hud.ek5.undo.atPx[0]") + t.Number("hud.ek5.undo.sizePx[0]"), t.Number("hud.ek5.machines.atPx[0]") + t.Number("hud.ek5.machines.sizePx[0]"), 1e-4f, "makine paneli Geri al'ın sol kenarına kadar");
                Assert.AreEqual(1080 - t.Number("hud.ek5.end.atPx[1]") - t.Number("hud.ek5.end.sizePx[1]"), t.Number("hud.ek5.rules.maxBottomPx"), 1e-4f, "kuralların alt sınırı EMRİ İLET'in üst kenarı");
                // Ek5-E12a · sonucun karartması (PROMPT_rev6_ek5.md §3.3; sr7.js:16–17), çizimi ve yeri RaidOutcomeDimTests'te
                foreach (var (key, now) in new[] { ("canvasOrder", 8f), ("alpha", 0.72f), ("radiusPx", 340f), ("stops[0][0]", 0f), ("stops[0][1]", 1f), ("stops[1][0]", 0.55f), ("stops[1][1]", 0.85f), ("stops[2][0]", 1f), ("stops[2][1]", 0f),
                             ("glow.alpha", 0.16f), ("glow.radiusPx", 272f), ("point.outside", 0.1f), ("point.height", 0.6f), ("dimS", 0.4f), ("openS[0]", 0.1f), ("openS[1]", 0.4f) })
                    Assert.AreEqual(now, t.Number("hud.ek5.outcomeDim." + key), 1e-6f, "hud.ek5.outcomeDim." + key);
                foreach (var (key, rgba) in new[] { ("color", "050709FF"), ("glow.color", "FFECC8FF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("hud.ek5.outcomeDim." + key)), "hud.ek5.outcomeDim." + key);
                // Ek5-G1 · şart şeritleri ve kural tokenları (PROMPT_rev6_ek5.md §7.2, §7.3, §4.2; aboard8.js ruleTex, sa8.js), hâller ve renkler Rev6RuleStyleTests'te
                foreach (var (key, now) in new[] { ("state.preview.fill", 0.18f), ("state.preview.frameUnits", 8f / 256), ("state.belt.fill", 0f), ("state.belt.chevron.atUnits[0]", 0.3f), ("state.belt.chevron.atUnits[1]", 0.7f),
                             ("state.belt.chevron.alpha", 0.96f), ("state.belt.stripe.alpha", 0.92f), ("state.beltStop.fill", 0f), ("state.edge.fill", 0f), ("marks.scale", 0.985f), ("marks.y", 0.0055f), ("marks.order", 2f), ("marks.texturePxPerUnit", 256f),
                             ("marks.heights.belt", 0.0058f), ("marks.heights.flood", 0.012f), ("marks.heights.stop", 0.05f), ("marks.floor.y", 0.004f), ("marks.floor.order", 1f), ("marks.ice.y", 0.004f), ("marks.ice.order", 2f), ("marks.rail.y", 0.05f), ("marks.rail.order", 2f), ("marks.edge.y", 0.05f), ("marks.edge.order", 3f),
                             ("marks.rail.depthUnits", 0.42f), ("marks.edge.depthUnits", 0.44f), ("marks.floor.shadowWidthUnits", 0.6f), ("marks.edge.lineUnits", 0.32f), ("marks.edge.capUnits", 0.12f), // Ek5-G5 (zemin örtüleri)
                             ("arrow.height", 0.03f), ("arrow.trimStartPx", 20f), ("arrow.trimEndPx", 16f), ("arrow.under.width", 14f), ("arrow.underAlpha", 0.95f), ("arrow.linePx", 8f), ("arrow.headPx[0]", 33f), ("arrow.headPx[1]", 25f),
                             ("arrow.headLeadPx[0]", 13f), ("arrow.headLeadPx[1]", 10f), ("arc.height", 2.2f), ("arc.curvePx", 50f), ("arc.under.width", 11f), ("arc.underAlpha", 0.9f), ("arc.linePx", 6f), ("arc.dashPx[0]", 16f), ("arc.dashPx[1]", 10f),
                             ("arc.headPx[0]", 28f), ("arc.headPx[1]", 21f), ("arc.headLeadPx[0]", 10f), ("arc.headLeadPx[1]", 7f), ("damage.heightPx", 32f), ("damage.padPx", 22f), ("damage.edgePx", 2.4f), ("damage.fontPx", 21f),
                             ("damage.glowBlurPx", 12f), ("label.edgePx", 2.2f), ("label.shadowAlpha", 0.45f) })
                    Assert.AreEqual(now, t.Number("rules." + key), 1e-6f, "rules." + key);
                foreach (var (key, rgba) in new[] { ("family.move.text", "E4D4FFFF"), ("family.heat.text", "FBD5F0FF"), ("family.env.text", "CFF3F7FF"), ("family.move.sh", "7A44C899"), ("family.heat.sh", "CB57B599"), ("family.env.sh", "13909A99"),
                             ("state.beltStop.arrow", "9AA1A552"), ("arrow.under", "FFFFFFFF"), ("arc.under", "FFFFFFFF") })
                    Assert.AreEqual(rgba, ColorUtility.ToHtmlStringRGBA(t.Get("rules." + key)), "rules." + key);
                Assert.AreEqual("mark", t.Text("rules.state.preview.line"), "önizlemenin çerçevesi işaret renginde");
                // Kural etiketinin ortak ölçüleri labels.ek5'ten (ikinci kez yazılmadı)
                foreach (var (key, now) in new[] { ("tag.heightPx", 32f), ("tag.radiusPx", 4f), ("place.fontPx", 16f), ("place.letterSpacingPx", 1f), ("place.baselinePx", 6f) })
                    Assert.AreEqual(now, t.Number("labels.ek5." + key), 1e-6f, "labels.ek5." + key);
                // Rev9 renk kapısı (okuyanı Ek5-G3)
                var rev9 = (JObject)At("kits.gate.rev9");
                foreach (var (key, now) in new[] { ("lMin", 27f), ("lMax", 56f), ("chromaMax", 30f), ("channelLMax", 30f), ("floorMinDE00", 27f), ("reservedMinDE00", 13f), ("woodMinDE00", 13f) })
                    Assert.AreEqual(now, (float)rev9[key], "kits.gate.rev9." + key);
                Assert.AreEqual("#DADCD7", (string)rev9["floor"]);
                CollectionAssert.AreEqual(new[] { "#1A4789", "#3D7BE0", "#1D4F9E", "#5AA2F0", "#EF4B3C", "#8A1C15", "#4A1712", "#854005", "#F5D646", "#1C9F68", "#7A44C8", "#9B6BE6", "#CB57B5", "#D86BC2", "#13909A", "#3FB6C0" },
                    ((JObject)rev9["reserved"]).Properties().Select(p => (string)p.Value), "on altı ayrılmış renk");
                CollectionAssert.AreEqual(new[] { "jk" }, ((JObject)rev9["wood"]).Properties().Select(p => p.Name), "ahşap yalnız TESSEL'de");
                CollectionAssert.AreEqual(new[] { "#9B7B52", "#6E5536" }, rev9["wood"]["jk"].Select(x => (string)x));
                // Yazılmış RaidTheme asset'i dosyayla aynı (yeniden doldurma yapıldı)
                var live = RaidTheme.Active;
                foreach (var p in paths.Concat(changed))
                {
                    foreach (var n in t.numbers.Where(n => Matches(n.key, p))) Assert.AreEqual(n.value, live.Number(n.key, float.NaN), 1e-5f, "RaidTheme.asset › " + n.key);
                    foreach (var c in t.colors.Where(c => Matches(c.key, p))) Assert.AreEqual(ColorUtility.ToHtmlStringRGBA(c.color), ColorUtility.ToHtmlStringRGBA(live.Get(c.key)), "RaidTheme.asset › " + c.key);
                }
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Revizyon 3: baskın tokenları 1.3 yalnız ekleme (kit modelleri, kit ve parça malzemeleri).</summary>
        [Test]
        public void RaidTokens_Rev3()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key));
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_3"]).Select(p => (string)p).ToList();
                Assert.AreEqual(72, paths.Count);
                Assert.IsEmpty(paths.Where(p => At(p) == null), "1.3 listesinde olup dosyada olmayan yollar");
                var missing = paths.Where(p => HasValue(At(p)) && !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.3 tokenları: " + string.Join(", ", missing));
                Assert.AreEqual(0, ((JArray)root["_changed_1_3"]).Count, "baskında değişen yol yok");
                Assert.AreEqual("A8A194", ColorUtility.ToHtmlStringRGB(t.Get("kits.weu.wallTop")));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Yolun bir parçası “_” ile başlıyor mu (“kits.jk._ref_name”, “kits._rule”): referans ya da not, temaya girmez.</summary>
        static bool IsNote(string path) => path.Split('.').Any(k => k.StartsWith("_"));

        /// <summary>
        /// Revizyon 6 · Aşama 1 (baskın tokenları 1.4): TABLOLAR Token, E-token, Aşama 4 VERITY kiti, Ek 3 yaması (rules.*, kits.mars,
        /// kits.jk, kits.sea.wings, models.*) ve kit kapısı (kits.gate, S23). Yeni yolların hepsi dosyada ve temada; oyun metinleri
        /// “_ref_*” referansıdır, temaya girmez (D3); kaldırılan opLog eski değeriyle kalır; bekleyenler (“_pending_1_4”) eski değerini verir.
        /// </summary>
        [Test]
        public void RaidTokens_Rev6()
        {
            var t = FreshRaid();
            try
            {
                var root = JObject.Parse(RaidJson);
                Assert.AreEqual("1.4", (string)root["meta"]["version"]);
                bool Has(string key) => t.colors.Any(c => Matches(c.key, key)) || t.numbers.Any(n => Matches(n.key, key)) || t.strings.Any(s => Matches(s.key, key));
                JToken At(string path) => path.Split('.').Aggregate((JToken)root, (n, k) => n?[k]);
                var paths = ((JArray)root["_new_1_4"]).Select(p => (string)p).ToList();
                Assert.AreEqual(46, paths.Count);
                // Ek5-Za: TUR şeridinin 10 hücreli ölçüsü ve bant işaretleri okuyansız kaldı, temadan çıktı (restore: false; Gone)
                paths = paths.Where(p => !Gone(root, p)).ToList();
                Assert.IsEmpty(paths.Where(p => At(p) == null), "1.4 listesinde olup dosyada olmayan yollar");
                var missing = paths.Where(p => !IsNote(p) && HasValue(At(p)) && !Has(p)).ToList();
                Assert.IsEmpty(missing, "temada karşılığı olmayan 1.4 tokenları: " + string.Join(", ", missing));
                Assert.IsEmpty(paths.Where(p => IsNote(p) && Has(p)), "referans metinleri temaya girmemeli");

                var changed = ((JArray)root["_changed_1_4"]).Select(p => (string)p).ToList();
                CollectionAssert.AreEquivalent(changed, ((JObject)root["_was_1_4"]).Properties().Select(p => p.Name));
                Assert.IsEmpty(changed.Where(p => At(p) == null && !Gone(root, p)), "değişen yollar dosyada olmalı");
                Assert.IsEmpty(changed.Where(p => !Gone(root, p) && !IsNote(p) && HasValue(At(p)) && !Has(p)), "değişen yollar temada olmalı");
                AssertPending(root, "raid_tokens.json");

                // TABLOLAR Token · HUD (kaldırılan opLog eski değeriyle, S12)
                Assert.AreEqual(952, t.Number("layout1080.dogCard[0]"));
                Assert.AreEqual(760, t.Number("layout1080.logDrawer[1]"));
                Assert.AreEqual(1512, t.Number("layout1080.radioButton[0]"));
                Assert.AreEqual(1528, t.Number("layout1080.opLog[0]"), "kaldırılan düğüm eski değeriyle");
                Assert.IsFalse(t.numbers.Any(n => n.key.EndsWith(".removed")), "kaldırma işaretleri temaya girmemeli");
                Assert.AreEqual(19, t.Number("trainingNote.font[2]"));
                Assert.AreEqual(16, t.Number("trainingNote.rectAlt[0]"));
                Assert.AreEqual("F5D646", ColorUtility.ToHtmlStringRGB(t.Get("marks.guideDiamond.color")));
                // Ek 4 · E5 B3b: yolun rengi tasarımın #1D4F9E'si (★1.5, _changed_1_5); 1.4 değeri _was_1_5'te
                Assert.AreEqual("1D4F9E", ColorUtility.ToHtmlStringRGB(t.Get("marks.path.color")));
                Assert.AreEqual("#1A4789", (string)root["_was_1_5"]["marks.path.color"], "yolun 1.4 rengi _was_1_5'te");
                Assert.AreEqual("9A1E14", ColorUtility.ToHtmlStringRGB(t.Get("labels.incoming.color")));

                // E-token: yeni alanlar eklendi, kilitli olanlar bekliyor
                Assert.AreEqual(0.5f, t.Number("marks.ghostWake.ghostAlpha"), 1e-4);
                Assert.AreEqual("854005", ColorUtility.ToHtmlStringRGB(t.Get("marks.ghostWake.color")));
                Assert.AreEqual("343A33", ColorUtility.ToHtmlStringRGB(t.Get("kits.sea.channel")), "kanal nesnesi A6'da (bekleyen)");
                Assert.AreEqual(994, t.Number("kits.sea.walkway.tris"));
                Assert.AreEqual("9CA09F", ColorUtility.ToHtmlStringRGB(t.Get("kits.weu.wall.top")));

                // Ek 3 · rules.*: renk aileleri, hâller, kural başına aile, desen ve glif
                Assert.AreEqual("7A44C8", ColorUtility.ToHtmlStringRGB(t.Get("rules.family.move.mark")));
                Assert.AreEqual("CB57B5", ColorUtility.ToHtmlStringRGB(t.Get("rules.family.heat.mark")));
                Assert.AreEqual("13909A", ColorUtility.ToHtmlStringRGB(t.Get("rules.family.env.mark")));
                Assert.AreEqual(0.16f, t.Get("rules.family.move.uiBg").a, 1e-4, "rgba(…) {hex, alpha} olarak");
                Assert.AreEqual(0.18f, t.Get("rules.family.env.uiBg").a, 1e-4);
                Assert.AreEqual("families", t.Text("rules.options.family"), "öneri açık (D6)");
                Assert.AreEqual("ink", t.Text("rules.state.event.flicker"));
                Assert.AreEqual(0.117f, t.Number("rules.state.next.dashUnits[0]"), 1e-5);
                Assert.AreEqual("land", t.Text("rules.vinc.pattern"));
                Assert.AreEqual("", t.Text("rules.bant.glyph"), "null glif boş metin");
                Assert.AreEqual(0, t.Number("rules.dokum.flicker", -1));
                Assert.AreEqual("move", t.Text("rules.firtina.float.family"));
                var ruleKeys = new[] { "vinc", "kabin", "bant", "yalpa", "katar", "yangin", "dokum", "varil", "kaynak", "firtina", "su", "soguk", "bulut" };
                var textKeys = new[] { "label", "card", "wait", "countdown", "tags", "chip", "unitTag", "after", "events" };
                foreach (var r in ruleKeys)
                {
                    CollectionAssert.Contains(new[] { "move", "heat", "env" }, t.Text("rules." + r + ".family"), r);
                    Assert.IsFalse(string.IsNullOrEmpty(t.Text("rules." + r + ".pattern")), r + ".pattern");
                    foreach (var k in textKeys) Assert.IsFalse(Has("rules." + r + "." + k), $"rules.{r}.{k}: oyun metni temaya girmez (D3)");
                }

                // kits.mars, kits.jk, kits.sea.wings, models.*: metinler referans
                foreach (var k in new[] { "kits.mars.name", "kits.mars.region", "kits.mars.ai", "kits.mars.wings", "kits.mars.rooms", "kits.mars.targets",
                             "kits.mars.buildingNote", "kits.mars.signature.name", "kits.mars.signature.range", "kits.mars.rule.card", "kits.jk.name",
                             "kits.jk.wings", "kits.jk.labels", "kits.jk.rule.wait", "kits.jk.signature.name", "kits.sea.wings", "kits.sea.name" })
                    Assert.IsFalse(Has(k), k + ": oyun metni temaya girmez (D3)");
                Assert.AreEqual("FFB347", ColorUtility.ToHtmlStringRGB(t.Get("kits.mars.wingLight.reaktor[1]")));
                Assert.AreEqual("firtina", t.Text("kits.mars.rule.key"));
                Assert.AreEqual(t.Text("kits.mars.signature.model"), t.Text("models.itkiDrone"), "İtki dronu modeli tek");
                Assert.AreEqual("5A6A7E", ColorUtility.ToHtmlStringRGB(t.Get("kits.jk.texture.sides[4]")));
                Assert.AreEqual(1, t.Number("kits.jk.texture.rust"));

                // kits.gate (S23, D4): ahşap, ayrılmış renkler (şart işaretleri dahil), eşikler, bekleyen kitler
                Assert.AreEqual("B58A57", ColorUtility.ToHtmlStringRGB(t.Get("kits.gate.wood")));
                Assert.AreEqual(20, t.Number("kits.gate.reservedMinDE00"));
                Assert.AreEqual(15, t.Number("kits.gate.woodMinDE00"));
                var reserved = Enumerable.Range(0, 32).TakeWhile(i => t.TryGet($"kits.gate.reserved[{i}]", out _))
                    .Select(i => ColorUtility.ToHtmlStringRGB(t.Get($"kits.gate.reserved[{i}]"))).ToList();
                foreach (var hex in new[] { "1A4789", "3D7BE0", "9A1E14", "B8241A", "D2483F", "854005", "F5D646" })
                    CollectionAssert.Contains(reserved, hex, "PROMPT §3 ayrılmış renk");
                foreach (var fam in new[] { "move", "heat", "env" })
                    CollectionAssert.Contains(reserved, ColorUtility.ToHtmlStringRGB(t.Get("rules.family." + fam + ".mark")), "şart işareti " + fam);
                // Bekleyen kit listesi Ek5-G3b'de kalktı (okuyanı yok; on iki kiti Rev9 kapısı ölçer): dosyada kaldırma işareti, son değeri _was_1_6'da
                Assert.IsTrue(SiginakThemeSetup.IsRemoved(root["kits"]["gate"]["rev6Pending"]), "kits.gate.rev6Pending kaldırma işaretli");
                CollectionAssert.AreEqual(new[] { "default", "af", "cn", "eeu", "jk", "na", "ru", "sa" },
                    ((JArray)root["_was_1_6"]["kits.gate.rev6Pending"]).Select(x => (string)x).ToArray(), "_was_1_6 › kits.gate.rev6Pending");
                CollectionAssert.Contains(((JArray)root["_changed_1_6"]).Select(x => (string)x).ToList(), "kits.gate.rev6Pending");
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>
        /// Oyundaki her bölge özelliğinin ve makine türünün işareti var; <see cref="SiginakGlyphs"/> tablosu raid_tokens.json'la
        /// aynı sprite'ı verir, sprite (düz ve "_frame") içe aktarılmış ve kayıtta.
        /// </summary>
        [Test]
        public void Glyphs_CoverGameTraitsAndMachines()
        {
            var root = JObject.Parse(RaidJson);
            CollectionAssert.AreEquivalent(Corrigible.Core.Baskin.RegionTraits.Keys, SiginakGlyphs.Traits.Select(r => r.Id));
            CollectionAssert.AreEquivalent(Corrigible.Core.Baskin.UnitTypes.Values.Where(u => u.Side == 'e').Select(u => u.Id),
                SiginakGlyphs.Machines.Select(r => r.Id));
            var traitKeys = ((JObject)root["regionTraits"]).Properties().Where(p => p.Value is JObject).Select(p => p.Name);
            CollectionAssert.AreEquivalent(traitKeys, SiginakGlyphs.Traits.Select(r => r.TokenKey), "regionTraits anahtarları");
            var machineKeys = ((JObject)root["machineTypes"]["glyph"]).Properties().Where(p => !p.Name.StartsWith("_")).Select(p => p.Name);
            CollectionAssert.AreEquivalent(machineKeys, SiginakGlyphs.Machines.Select(r => r.TokenKey).Distinct(), "machineTypes.glyph anahtarları");

            foreach (var r in SiginakGlyphs.Traits)
                Assert.AreEqual((string)root["regionTraits"][r.TokenKey]["glyph"], r.Sprite, r.Id);
            foreach (var r in SiginakGlyphs.Machines)
                Assert.AreEqual((string)root["machineTypes"]["glyph"][r.TokenKey], r.Sprite, r.Id);

            foreach (var r in SiginakGlyphs.Traits.Concat(SiginakGlyphs.Machines))
                foreach (var name in new[] { r.Sprite, r.Sprite + "_frame" })
                {
                    Assert.IsNotNull(SiginakSpriteManifest.Get(name), name + " sprite tablosunda yok");
                    Assert.IsTrue(DeskSprites.Instance.TryGet(name, out var e) && e.sprite != null, name + " kayıtta yok");
                }
            Assert.AreEqual("glyph_crowd_frame", SiginakGlyphs.Trait("kalabalik", framed: true));
            Assert.AreEqual("glyph_armordrone", SiginakGlyphs.Machine("zdron"));
            Assert.IsNull(SiginakGlyphs.Trait("kopya"));
        }

        /// <summary>Resources'taki baskın teması JSON'la güncel olmalı (“Sade UI/Tokenları içe aktar”).</summary>
        [Test]
        public void RaidTokens_AssetIsUpToDate()
        {
            var asset = RaidTheme.Active;
            Assert.IsNotNull(asset, "Resources/RaidTheme.asset yok");
            var fresh = FreshRaid();
            try
            {
                CollectionAssert.AreEquivalent(fresh.colors.Select(c => c.key + "=" + c.color), asset.colors.Select(c => c.key + "=" + c.color));
                CollectionAssert.AreEquivalent(fresh.numbers.Select(n => n.key + "=" + n.value), asset.numbers.Select(n => n.key + "=" + n.value));
                // Rev6 S11: RaidTheme metinleri de (eski asset metinsiz geçmesin)
                CollectionAssert.AreEquivalent(fresh.strings.Select(x => x.key + "=" + x.value), asset.strings.Select(x => x.key + "=" + x.value));
            }
            finally { Object.DestroyImmediate(fresh); }
        }

        /// <summary>Sığınak kodunda geçen her tema anahtarı (ColorOf / Number / NumberOf / Vector / Shadow / ApplyType) çözülür.</summary>
        [Test]
        public void ThemeKeys_UsedInSiginakCode_Resolve()
        {
            var theme = SiginakTheme.Active;
            var rx = new System.Text.RegularExpressions.Regex(@"\b(ColorOf|Number|NumberOf|Vector|Vector2Of)\(""([A-Za-z0-9_.\[\]]+)""");
            var files = Directory.GetFiles(DeskSpriteManifest.Root + "/Scripts", "*.cs", SearchOption.AllDirectories)
                .Where(f => f.Replace('\\', '/').Contains("/Siginak/") || Path.GetFileName(f).StartsWith("Siginak")).ToList();
            Assert.Greater(files.Count, 20);
            var missing = files.SelectMany(f => rx.Matches(File.ReadAllText(f)).Cast<System.Text.RegularExpressions.Match>()
                    .Select(m => (kind: m.Groups[1].Value, key: m.Groups[2].Value, file: Path.GetFileName(f))))
                .Where(k => !k.key.EndsWith(".") && !Resolves(theme, k.kind, k.key))
                .Select(k => k.file + ": " + k.key).Distinct().ToList();
            Assert.IsEmpty(missing, "temada olmayan anahtarlar: " + string.Join(", ", missing));
        }

        static bool Resolves(SiginakTheme t, string kind, string key)
        {
            if (kind == "ColorOf") return t.TryGet(key, out _) || SadeTheme.Active.TryGet(key, out _);
            if (kind == "Vector") return t.TryNumber(key + "[0]", out _) && t.TryNumber(key + "[2]", out _);
            if (kind == "Vector2Of") return t.TryNumber(key + "[0]", out _);
            // CueGlow baskının kartında da durur: hud.* RaidTheme'den
            return t.TryNumber(key, out _) || SadeTheme.Active.TryNumber(key, out _) || key.StartsWith("hud.") && !float.IsNaN(RaidTheme.Active.Number(key, float.NaN));
        }

        /// <summary>PROMPT §2: zorunlu glifler her yüzde statik atlas zincirinde (kendi atlası ya da DejaVu yedeği) bulunur.</summary>
        [Test]
        public void Fonts_CoverRequiredGlyphs()
        {
            var theme = SiginakTheme.Active;
            var desk = DeskTheme.Active;
            var faces = theme.type.Select(t => t.font).Distinct().ToList();
            Assert.That(faces, Is.SupersetOf(new[] { DeskFont.CpRegular, DeskFont.CpBold, DeskFont.LfRegular, DeskFont.LfSemiBold, DeskFont.LfBold, DeskFont.KalamBold }));
            foreach (var face in faces)
            {
                var font = desk.Font(face);
                Assert.IsNotNull(font, face.ToString());
                Assert.AreEqual("", SiginakFontPreview.MissingStatic(font, SiginakFontPreview.RequiredGlyphs), face + " eksik glif");
            }
        }

        [Test]
        public void Sprites_ImportedWithManifestSettings()
        {
            foreach (var dir in new[] { SiginakSpriteManifest.SourceDir, SiginakSpriteManifest.Rev2SourceDir })
            {
                if (!Directory.Exists(dir)) continue;
                var packaged = Directory.GetFiles(dir, "*.png").Select(Path.GetFileNameWithoutExtension);
                Assert.IsEmpty(packaged.Where(n => SiginakSpriteManifest.Get(n) == null && !SiginakSpriteManifest.Retired.Contains(n)), "tabloda olmayan paket sprite'ı: " + dir);
            }
            foreach (var name in SiginakSpriteManifest.Retired) Assert.IsNull(SiginakSpriteManifest.Get(name), name + ": çıkan sprite tabloda (Ek5-Za)");
            foreach (var e in SiginakSpriteManifest.All)
            {
                var ti = AssetImporter.GetAtPath(e.AssetPath) as TextureImporter;
                Assert.IsNotNull(ti, e.AssetPath);
                Assert.AreEqual(e.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, ti.wrapMode, e.Name);
                Assert.AreEqual(e.Filter, ti.filterMode, e.Name);
                Assert.AreEqual(e.Mip, ti.mipmapEnabled, e.Name);
                if (e.Kind == SiginakSpriteManifest.Kind.Texture)
                {
                    Assert.AreEqual(TextureImporterType.Default, ti.textureType, e.Name);
                    Assert.IsTrue(ti.mipmapEnabled, e.Name);
                    continue;
                }
                Assert.AreEqual(TextureImporterType.Sprite, ti.textureType, e.Name);
                Assert.AreEqual(SiginakSpriteManifest.PixelsPerUnit, ti.spritePixelsPerUnit, e.Name);
                Assert.AreEqual(e.SpriteBorder, ti.spriteBorder, e.Name);
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                Assert.AreEqual(SpriteMeshType.FullRect, s.spriteMeshType, e.Name);
            }
        }
    }
}
