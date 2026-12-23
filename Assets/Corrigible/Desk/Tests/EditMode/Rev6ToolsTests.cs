using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 araçlarının saf kısımları (PROMPT §7 Aşama 1 madde 3–5): okunurluk rol sınıflandırması (<see cref="Rev6TextRoles"/>),
    /// kart eşlemesi ve HTML dizini (<see cref="Rev6CardMap"/>, <see cref="Rev6FrameIndex"/>), renk kapısının hesabı
    /// (<see cref="RaidKitGate.ParseConfig"/>, <see cref="Rev6ColorGate"/>) ve Rev3 kanıt yollarıyla Ek 4 ve Ek 5 tasarım paketlerinin
    /// korunması (<see cref="Rev6Paths"/>).
    /// Sahne açmaz, tokensuz yedek eşiklerle çalışır.
    /// </summary>
    public class Rev6ToolsTests
    {
        // ------------------------------------------------------------------ okunurluk rolleri

        static float Fallback(Rev6TextRoles.Role role)
        {
            switch (role)
            {
                case Rev6TextRoles.Role.Body: return 18;
                case Rev6TextRoles.Role.CardName: return 18;
                case Rev6TextRoles.Role.CardValue: return 14;
                case Rev6TextRoles.Role.Kalam: return 15;
                default: return 14;
            }
        }

        static Rev6TextRoles.Result Classify(Rev6TextRoles.Input x) => Rev6TextRoles.Classify(x, Fallback);

        [Test]
        public void Roles_KalamFontIsKalam15_EvenForBodyLikeText()
        {
            var r = Classify(new Rev6TextRoles.Input
            {
                Path = "Room/Note/TXT_Hand", FontName = "Kalam-Regular Dyn SDF", Wrapping = true, LineCount = 3, Px = 16,
                Text = "Uzun bir el yazısı not, birkaç satır sürüyor ve gövde gibi görünüyor.",
            });
            Assert.AreEqual(Rev6TextRoles.Role.Kalam, r.Role);
            Assert.AreEqual(15f, r.Minimum);
            Assert.AreEqual(Rev6TextRoles.SourceFont, r.Source);
        }

        [Test]
        public void Roles_ComponentNameIsCardName18()
        {
            var r = Classify(new Rev6TextRoles.Input { Path = "Card/TXT_Name", FontName = "CP-Bold SDF", ComponentClass = "ad", ComponentMinimum = 18, Px = 17 });
            Assert.AreEqual(Rev6TextRoles.Role.CardName, r.Role);
            Assert.AreEqual(18f, r.Minimum);
            Assert.AreEqual(Rev6TextRoles.SourceComponent, r.Source);
            var unresolved = Classify(new Rev6TextRoles.Input { Path = "Kart/TXT_Name", ComponentMinimum = 18, Unresolved = true, Px = 16 });
            Assert.AreEqual(Rev6TextRoles.Role.CardName, unresolved.Role, "Rev3 tarayıcısının ad eşiği (nesne çözülmese de)");
            var value = Classify(new Rev6TextRoles.Input { Path = "Card/TXT_Hp", FontName = "CP-Bold SDF", ComponentClass = "değer", ComponentMinimum = 14, Px = 15 });
            Assert.AreEqual(Rev6TextRoles.Role.CardValue, value.Role);
            Assert.AreEqual(14f, value.Minimum);
        }

        [Test]
        public void Roles_MultiLineFranklinIsBody18()
        {
            var r = Classify(new Rev6TextRoles.Input { Path = "Report/Body/TXT_Body", FontName = "LF-Regular SDF", Wrapping = true, LineCount = 2, Px = 16, Text = "iki satır" });
            Assert.AreEqual(Rev6TextRoles.Role.Body, r.Role);
            Assert.AreEqual(18f, r.Minimum);
            var longText = Classify(new Rev6TextRoles.Input
            {
                Path = "Report/Body/TXT_Line", FontName = "CP-Regular Dyn SDF", Wrapping = true, LineCount = 1, Px = 15,
                Text = "Courier Prime ile yazılmış, kırk karakteri geçen uzun bir satır.",
            });
            Assert.AreEqual(Rev6TextRoles.Role.Body, longText.Role, "uzun düz metin");
            var noWrap = Classify(new Rev6TextRoles.Input { Path = "X/TXT", FontName = "LF-Regular SDF", Wrapping = false, LineCount = 2, Px = 20 });
            Assert.AreEqual(Rev6TextRoles.Role.Secondary, noWrap.Role, "satır kırma kapalıysa gövde değil");
        }

        [Test]
        public void Roles_SingleLineLabelsAreSecondary14_AndShortFranklinIsUnclear()
        {
            var label = Classify(new Rev6TextRoles.Input { Path = "Shelf/Plate/TXT_Label", FontName = "CP-Bold SDF", Wrapping = false, LineCount = 1, Px = 15, Text = "DEPO" });
            Assert.AreEqual(Rev6TextRoles.Role.Secondary, label.Role);
            Assert.AreEqual(14f, label.Minimum);
            var unclear = Classify(new Rev6TextRoles.Input { Path = "Desk/Hint/TXT", FontName = "LF-Regular SDF", Wrapping = true, LineCount = 1, Px = 16, Text = "kısa satır" });
            Assert.AreEqual(Rev6TextRoles.Role.Unclear, unclear.Role, "tek satır LF 14–18 px");
            Assert.AreEqual(14f, unclear.Minimum, "belirsiz ikincil eşiğiyle sayılır");
            var big = Classify(new Rev6TextRoles.Input { Path = "Desk/Hint/TXT", FontName = "LF-Medium SDF", Wrapping = true, LineCount = 1, Px = 19, Text = "kısa satır" });
            Assert.AreEqual(Rev6TextRoles.Role.Secondary, big.Role, "18 px ve üstü tek satır belirsiz değil");
            var unresolved = Classify(new Rev6TextRoles.Input { Path = "RaidLogRow/TXT", Unresolved = true, Px = 15 });
            Assert.AreEqual(Rev6TextRoles.Role.Secondary, unresolved.Role);
            Assert.AreEqual(Rev6TextRoles.SourceUnresolved, unresolved.Source);
        }

        [Test]
        public void Roles_TableComesBeforeHeuristics()
        {
            var code = Classify(new Rev6TextRoles.Input
            {
                Path = "Desk/TelexPaper/Body/TXT_Code", FontName = "LF-Regular SDF", Wrapping = true, LineCount = 3, Px = 12,
                Text = "sezgisel bunu gövde sayardı: kırk karakterden uzun, üç satırlık bir metin",
            });
            Assert.AreEqual(Rev6TextRoles.Role.Secondary, code.Role);
            Assert.AreEqual(Rev6TextRoles.SourceTable, code.Source);
            var message = Classify(new Rev6TextRoles.Input { Path = "Desk/TelexPaper/Body/TXT_Message", FontName = "CP-Bold SDF", Px = 13.7f });
            Assert.AreEqual(Rev6TextRoles.Role.Body, message.Role);
            Assert.AreEqual(Rev6TextRoles.SourceTable, message.Source);
            foreach (var (part, _, why) in Rev6TextRoles.Table)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(part));
                Assert.IsFalse(string.IsNullOrWhiteSpace(why), part + ": gerekçe");
            }
        }

        [Test]
        public void Report_ListsViolationsExceptionsAndUnclearRows()
        {
            var rows = new List<Rev6Legibility.Row>
            {
                new Rev6Legibility.Row { Scene = "DeskGame", Lang = "TR", Pose = "Desk", Path = "A/B", Text = "gövde", Px = 15,
                    Role = new Rev6TextRoles.Result { Role = Rev6TextRoles.Role.Body, Minimum = 18, Source = "sezgisel" } },
                new Rev6Legibility.Row { Scene = "DeskGame", Lang = "TR", Pose = "Desk", Path = "A/C", Text = "afiş", Px = 9, Exception = "anlatı süsü",
                    Role = new Rev6TextRoles.Result { Role = Rev6TextRoles.Role.Secondary, Minimum = 14, Source = "sezgisel" } },
                new Rev6Legibility.Row { Scene = "Giris", Lang = "EN", Pose = "M0", Path = "A/D", Text = "short", Px = 16,
                    Role = new Rev6TextRoles.Result { Role = Rev6TextRoles.Role.Unclear, Minimum = 14, Source = "sezgisel" } },
            };
            Assert.IsTrue(rows[0].Violation);
            Assert.IsFalse(rows[1].Violation); Assert.IsTrue(rows[1].Small);
            Assert.IsFalse(rows[2].Violation);
            string md = Rev6Legibility.BuildReport(rows, "test", new DateTime(2026, 11, 28));
            StringAssert.Contains("## İhlaller", md);
            StringAssert.Contains("### DeskGame › Desk › TR", md);
            StringAssert.Contains("15.0 / 18", md.Replace(',', '.'));
            StringAssert.Contains("anlatı süsü", md);
            StringAssert.Contains("## Belirsiz roller", md);
            StringAssert.Contains("`A/D`", md);
        }

        // ------------------------------------------------------------------ kart eşlemesi ve dizin

        [Test]
        public void CardMap_CoversEveryCardOfTheIndex()
        {
            var cards = Rev6CardMap.LoadCards();
            Assert.AreEqual(84, cards.Count, "kart_dizini.json: 84 kart");
            var ids = cards.Select(c => c.Id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            // Ek5-H3c: kayıt Ek 5'in paketindeki adıyla durabilir (EK); dizindeki adı IndexCard ("E-kit")
            CollectionAssert.AreEquivalent(ids, Rev6CardMap.Table.Select(Rev6CardMap.IndexCardOf).ToList(), "her kartın tek kaydı; kayıtsız ya da fazladan kart yok");
            foreach (var id in ids) Assert.IsNotNull(Rev6CardMap.For(id), id + ": dizinin adıyla bulunur");
            foreach (var s in Rev6CardMap.Table)
            {
                switch (s.Kind)
                {
                    case Rev6CardMap.Kind.Missing: Assert.GreaterOrEqual(s.Stage, 2, s.Card + ": aşama"); break;
                    case Rev6CardMap.Kind.Component: CollectionAssert.IsNotEmpty(s.Links, s.Card + ": bağlantılar"); break;
                    case Rev6CardMap.Kind.KitPage: CollectionAssert.IsNotEmpty(s.Kits, s.Card + ": kitler"); break;
                    case Rev6CardMap.Kind.RoomPose: Assert.IsTrue(Enum.TryParse(s.Pose, out SiginakPose _), s.Card + ": poz " + s.Pose); break;
                    case Rev6CardMap.Kind.Place:
                        // Ek5-G8b: yer kartı yükleyicinin kartı ya da onun takma adı
                        CollectionAssert.Contains(Rev6Ek4RaidScenes.PlaceIds, s.Alias ?? s.Card, s.Card + ": yükleyicinin kartı");
                        break;
                    case Rev6CardMap.Kind.Rev3Step:
                        Assert.IsTrue(s.Lang == "tr" || s.Lang == "en", s.Card);
                        if (s.Pose != null) Assert.IsTrue(Enum.TryParse(s.Pose, out SiginakPose _), s.Card + ": poz " + s.Pose);
                        break;
                }
            }
            // 22 Aralık 2026: öğretici kalktı; K1-rehber kaldırılmış kart (çekilmez, eksik sayılmaz), dizindeki tek kaldırılmış kart
            Assert.AreEqual(Rev6CardMap.Kind.Removed, Rev6CardMap.For("K1-rehber").Kind);
            Assert.AreEqual("kaldırıldı", Rev6CardMap.PendingText(Rev6CardMap.For("K1-rehber")));
            CollectionAssert.AreEqual(new[] { "K1-rehber" }, Rev6CardMap.Table.Where(s => s.Kind == Rev6CardMap.Kind.Removed).Select(s => s.Card).ToArray());
            Assert.AreEqual("K1e", Rev6CardMap.For("K1").Step);
            // Rev6 A3 (k8-okuma 3.18): K8R olay tutanağı K8D'de; Ek 4 · E3 adım 0b (K8): 13. günün ER2 adımıyla (ER1 Rev3 adımı olarak yerinde)
            Assert.AreEqual(Rev6CardMap.Kind.Rev3Step, Rev6CardMap.For("K8R").Kind);
            Assert.AreEqual("ER2", Rev6CardMap.For("K8R").Step);
            Assert.AreEqual("DocRead", Rev6CardMap.For("K8R").Pose);
            // Ek 4 · E3 adım 0b (K59): öbür kâğıt ve istasyon kartları da yeni fikstür adımlarına
            Assert.AreEqual("K3t", Rev6CardMap.For("K23").Step);
            Assert.AreEqual("K3t", Rev6CardMap.For("K23-EN").Step);
            Assert.AreEqual("K4t", Rev6CardMap.For("K4").Step);
            Assert.AreEqual("S6t", Rev6CardMap.For("K6").Step);
            Assert.AreEqual("O1t", Rev6CardMap.For("OP").Step);
            Assert.AreEqual("FR3", Rev6CardMap.For("FIN").Step);
            Assert.AreEqual("FR3", Rev6CardMap.For("S6-son-rapor").Step);
            // Ek 4 · E4 adım 0b: K9 ve KLS kendi fikstür adımlarıyla (K9t 13. gün dolap açık; KLSt 7/12 mühürlü), pozları yerinde
            Assert.AreEqual("K9t", Rev6CardMap.For("K9").Step);
            Assert.AreEqual("Cabinet", Rev6CardMap.For("K9").Pose);
            Assert.AreEqual("KLSt", Rev6CardMap.For("KLS").Step);
            Assert.AreEqual("LastSwitch", Rev6CardMap.For("KLS").Pose);
            Assert.IsNull(Rev6CardMap.For("yok"));
        }

        /// <summary>Eşlemedeki her Rev3 adımı Rev3 yakalama setinde var; kit kimlikleri bölge kitleri.</summary>
        [Test]
        public void CardMap_StepsAndKitsExist()
        {
            var steps = new HashSet<string>(Rev3CaptureSet.Sessions().Split('\n')
                .SelectMany(line => line.Substring(line.IndexOf(':') + 1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)));
            var links = new HashSet<string>(Rev6CardMap.Table.Select(s => s.Card));
            foreach (var s in Rev6CardMap.Table)
            {
                if (s.Kind == Rev6CardMap.Kind.Rev3Step) Assert.IsTrue(steps.Contains(s.Step), s.Card + ": Rev3 adımı " + s.Step);
                if (s.Kind == Rev6CardMap.Kind.Component)
                    foreach (var l in s.Links) Assert.IsTrue(steps.Contains(l) || links.Contains(l), s.Card + ": bağlantı " + l);
                if (s.Kind == Rev6CardMap.Kind.KitPage && !(s.Kits.Length == 1 && s.Kits[0] == "*"))
                    foreach (var k in s.Kits) CollectionAssert.Contains(RaidKitTextureBaker.KitIds, k, s.Card);
            }
        }

        /// <summary>Hedef görseller paketin içinde ve diskte; dizinin göreli yolu paket köküne gider.</summary>
        [Test]
        public void CardIndex_TargetImagesExist()
        {
            foreach (var card in Rev6CardMap.LoadCards())
            {
                CollectionAssert.IsNotEmpty(card.Images, card.Id);
                foreach (var img in card.Images)
                {
                    Assert.IsFalse(Path.IsPathRooted(img), img);
                    Assert.IsTrue(File.Exists(Path.Combine(Rev6Paths.PackageRoot, img)), card.Id + ": " + img);
                }
            }
            string fromIndex = Path.GetFullPath(Path.Combine(Rev6Paths.FramesDir, Rev6FrameIndex.TargetPrefix));
            Assert.AreEqual(Path.GetFullPath(Rev6Paths.PackageRoot).TrimEnd('/', '\\'), fromIndex.TrimEnd('/', '\\'), "index.html → paket kökü");
        }

        [Test]
        public void FrameIndex_PutsTargetAndAppSideBySide_AndMarksMissingCards()
        {
            var cards = new List<Rev6CardMap.Card>
            {
                new Rev6CardMap.Card { Id = "K1", Title = "K1 · masa", Images = new[] { "kareler/oda/K1.jpg" } },
                new Rev6CardMap.Card { Id = "A1", Title = "A1 · TESSEL", Images = new[] { "kareler/ek1/A1.jpg" } },
                // Ek5-G8b: A1 yer kartı oldu; eksik kartın örneği MDL-ek3 (Aşama 5)
                new Rev6CardMap.Card { Id = "MDL-ek3", Title = "Ek 3 modelleri", Images = new[] { "kareler/baskin/MDL-ek3.jpg" } },
                new Rev6CardMap.Card { Id = "C-kisi", Title = "Kişi kartı", Images = new[] { "kareler/bilesen/C-kisi.png" } },
                new Rev6CardMap.Card { Id = "MDL-makine", Title = "Makineler", Images = new[] { "kareler/baskin/MDL-makine_1.jpg", "kareler/baskin/MDL-makine_2.jpg" } },
                new Rev6CardMap.Card { Id = "K4", Title = "K4", Images = new[] { "kareler/oda/K4.jpg" } },
            };
            var frames = new Dictionary<string, Rev6FrameIndex.AppFrame>
            {
                ["K1"] = new Rev6FrameIndex.AppFrame { File = "K1.png", Source = "Rev3 A10 kopyası (K1a TR)" },
                ["MDL-makine_1"] = new Rev6FrameIndex.AppFrame { File = "MDL-makine_1.jpg", Source = "model ailesi" },
                ["3b/K4"] = new Rev6FrameIndex.AppFrame { File = "3b/K4.png", Source = "Shelf pozu" },
            };
            string html = Rev6FrameIndex.Build(cards, frames, Rev6CardMap.For, card => card == "K1" ? 3 : (int?)null, new DateTime(2026, 11, 28));
            StringAssert.StartsWith("<!doctype html>", html);
            StringAssert.Contains("src=\"../uygulama/SonSalter_Rev6_Unity/kareler/oda/K1.jpg\"", html);
            StringAssert.Contains("src=\"K1.png\"", html);
            StringAssert.Contains("loading=\"lazy\"", html);
            StringAssert.Contains("henüz yok · Aşama 5", html);
            StringAssert.Contains("çekilmedi (kaynak: yer kartı, Edit)", html, "A1 yer kartı (Ek5-G8b)");
            StringAssert.Contains("bileşen sayfası, doğrudan karşılığı yok", html);
            StringAssert.Contains("src=\"MDL-makine_1.jpg\"", html);
            StringAssert.Contains("MDL-makine · 2", html, "çok görselli kartın her hedefi kendi satırında");
            StringAssert.Contains("yalnız 3B (Edit, Overlay&#39;siz)", html);
            StringAssert.Contains("<td>3</td>", html, "okunurluk ihlali sütunu");
            StringAssert.DoesNotContain("<script", html, "dış kitaplık ve betik yok");
            Assert.AreEqual(7, html.Split(new[] { "<tr><td" }, StringSplitOptions.None).Length - 1, "altı kart, MDL-makine iki satır");
        }

        [Test]
        public void CardMap_AppNamesFollowTheTargetImages()
        {
            CollectionAssert.AreEqual(new[] { "K1" }, Rev6CardMap.AppNames(new Rev6CardMap.Card { Id = "K1", Images = new[] { "kareler/oda/K1.jpg" } }));
            CollectionAssert.AreEqual(new[] { "TK_1", "TK_2" }, Rev6CardMap.AppNames(new Rev6CardMap.Card { Id = "TK", Images = new[] { "kareler/ek1/TK_1.jpg", "kareler/ek1/TK_2.jpg" } }));
            Assert.AreEqual("A10_K1a_EN", Rev6CardMap.Rev3ShotBase("K1a", "en"));
            Assert.AreEqual("A10_M0a_TR", Rev6CardMap.Rev3ShotBase("M0a", "tr"));
        }

        // ------------------------------------------------------------------ yollar

        [Test]
        public void Paths_Rev3EvidenceIsProtected()
        {
            Assert.IsTrue(Rev6Paths.IsProtected(SiginakTextScan.LiveAllPath), "A10 dil ölçümleri");
            Assert.IsTrue(Rev6Paths.IsProtected(Rev3CaptureSet.OutDir), "screens_unity_rev3");
            Assert.IsTrue(Rev6Paths.IsProtected(SiginakTextScan.ReportPath));
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6Paths.FramesDir));
            // Ek 4 · E3 adım 0a: Rev3 setinin sert koruması uygulama_kareleri'ni de kapsar (Rev6'nın kendi çıktı koruması değişmez)
            Assert.IsTrue(Rev6Paths.IsEvidence(Rev6Paths.FramesDir));
            Assert.IsTrue(Rev6Paths.IsEvidence(Rev3CaptureSet.OutDir));
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6Legibility.DefaultReportPath));
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6ColorGate.DefaultReportPath));
            Assert.IsFalse(Rev6Paths.IsProtected(DocsPaths.Root + "/UI_Siginak_Rev3x/a.png"), "önek benzerliği koruma sayılmaz");
            Assert.Throws<InvalidOperationException>(() => Rev6Paths.Guard(Rev3CaptureSet.OutDir));
            StringAssert.StartsWith("Rev6 çıktısı", Rev6Legibility.RunNow(SiginakTextScan.LiveAllPath));
            StringAssert.StartsWith("Rev6 çıktısı", Rev6ColorGate.Run(Rev3CaptureSet.OutDir + "/renk.md"));
            StringAssert.StartsWith("Rev6 çıktısı", Rev6ColorGate.RunRev9(Rev3CaptureSet.OutDir + "/renk.md"));
            StringAssert.StartsWith("Rev6 çıktısı", Rev6Captures.CaptureNow("K1", Rev3CaptureSet.OutDir));
        }

        /// <summary>
        /// Ek5-A8b (E5_Ek5_plan §2 Ek5-A8b, §0.2 (d)): Ek 5'in kökü ve kare klasörü; <see cref="Rev6Paths.IsProtected"/> Ek 5 tasarım paketini de
        /// korur (bir çekim ya da rapor oraya yazmaz), Ek 5 kareleri ve raporları serbest; Revizyon 3 koruması aynen sürer.
        /// </summary>
        [Test]
        public void Paths_Ek5FramesDir_AndTheEk5PackageIsProtected()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            Assert.AreEqual(Path.Combine(Path.GetDirectoryName(project), "Docs"), Path.GetFullPath(DocsPaths.Root), "Docs projenin yanında");
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek5", Rev6Paths.Ek5Root);
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek5/unity", Rev6Paths.Ek5FramesDir);
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5", Rev6Paths.Ek5Package);
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek5/raporlar", Rev6Paths.Ek5ReportsDir);
            foreach (var p in new[] { Rev6Paths.Ek5Package, Rev6Paths.Ek5Package + "/hedef/R02.png", Rev6Paths.Ek5Package + "/capalar/R01.json",
                         Rev6Paths.Ek5Package + "/PROMPT_rev6_ek5.md", Rev6Paths.Ek5Package + "/kaynak/three/b7/states7.js" })
            {
                Assert.IsTrue(Rev6Paths.IsProtected(p), p);
                var e = Assert.Throws<InvalidOperationException>(() => Rev6Paths.Guard(p), p);
                StringAssert.Contains("Ek 5 tasarım paketine", e.Message, p);
            }
            foreach (var p in new[] { Rev6Paths.Ek5FramesDir, Rev6Paths.Ek5FramesDir + "/R02_3B.png", Rev6Paths.Ek5ReportsDir + "/A/taban/R01.png",
                         Rev6Paths.Ek5Root, "Temp/ek5/Ek5-B7/1", Rev6Paths.Ek4FramesDir })
            {
                Assert.IsFalse(Rev6Paths.IsProtected(p), p);
                Assert.AreEqual(p, Rev6Paths.Guard(p), p);
            }
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6Paths.Ek5Package + "x/a.png"), "önek benzerliği koruma sayılmaz");
            // Bugün korunanlar korunmaya devam eder (Revizyon 3 kökleri; iletileri değişmez)
            foreach (var p in new[] { DocsPaths.Root + "/UI_Siginak_Rev3/a.png", DocsPaths.Root + "/UI_Siginak_Rev2/a.png", DocsPaths.Root + "/UI_Siginak/a.png", Rev3CaptureSet.OutDir })
            {
                Assert.IsTrue(Rev6Paths.IsProtected(p), p);
                StringAssert.Contains("Revizyon 3 kanıtına", Assert.Throws<InvalidOperationException>(() => Rev6Paths.Guard(p)).Message, p);
            }
            CollectionAssert.IsSubsetOf(new[] { DocsPaths.Root + "/UI_Siginak_Rev3", DocsPaths.Root + "/UI_Siginak_Rev2", DocsPaths.Root + "/UI_Siginak", Rev6Paths.Ek5Package }, Rev6Paths.Protected);
        }

        /// <summary>
        /// Ek5-A9c (geliştiricinin cevabı Ek5-S88 a): <see cref="Rev6Paths.IsProtected"/> Ek 4 tasarım paketini de korur; paketin kendi
        /// <c>unity/</c> ve <c>raporlar/</c> klasörleri de korunur, aynı adlı <see cref="Rev6Paths.Ek4FramesDir"/> ve
        /// <see cref="Rev6Paths.Ek4ReportsDir"/> yazılabilir kalır. Araçların bugünkü çıktı yerleri korunan köklerin dışında.
        /// </summary>
        [Test]
        public void Paths_Ek4PackageIsProtected_FramesAndReportsStayWritable()
        {
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4", Rev6Paths.Ek4Package);
            CollectionAssert.IsSubsetOf(new[] { DocsPaths.Root + "/UI_Siginak_Rev3", DocsPaths.Root + "/UI_Siginak_Rev2", DocsPaths.Root + "/UI_Siginak", Rev6Paths.Ek4Package, Rev6Paths.Ek5Package },
                Rev6Paths.Protected);
            foreach (var p in new[] { Rev6Paths.Ek4Package, Rev6Paths.Ek4Package + "/", Rev6Paths.Ek4Package + "/PROMPT_rev6_ek4.md",
                         Rev6Paths.Ek4Package + "/hedef/K1.png", Rev6Paths.Ek4Package + "/capalar/K1.json", Rev6Paths.Ek4Package + "/araclar/rapor.md",
                         Rev6Paths.Ek4Package + "/unity/K1.png", Rev6Paths.Ek4Package + "/raporlar/K1_rapor.md", Path.GetFullPath(Rev6Paths.Ek4Package + "/ortam/x.hdr") })
            {
                Assert.IsTrue(Rev6Paths.IsProtected(p), p);
                var e = Assert.Throws<InvalidOperationException>(() => Rev6Paths.Guard(p), p);
                StringAssert.StartsWith("Rev6 çıktısı", e.Message, p);
                StringAssert.Contains("Ek 4 tasarım paketine", e.Message, p);
            }
            foreach (var p in new[] { Rev6Paths.Ek4Root, Rev6Paths.Ek4FramesDir, Rev6Paths.Ek4FramesDir + "/Baskin-ortamlari.png", Rev6Paths.Ek4ReportsDir,
                         Rev6Paths.Ek4ReportsDir + "/E5/adim.md", Rev6Paths.Ek4AssetsDir, Rev6Paths.Ek4MenuDir, Rev6Paths.Ek4MenuPrefabDir,
                         Rev6Ek4Assets.CookieDir, Rev6Ek4Assets.EnvDir, Rev6Ek4Capture.RawDir })
            {
                Assert.IsFalse(Rev6Paths.IsProtected(p), p);
                Assert.AreEqual(p, Rev6Paths.Guard(p), p);
            }
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6Paths.Ek4Package + "x/a.png"), "önek benzerliği koruma sayılmaz");
            // Kartların varsayılan kare klasörleri Guard'dan geçer (Ek 4 zinciri kendi çıktısına yazabilir)
            foreach (var dir in Rev6CardMap.Table.Select(s => Rev6CardMap.FramesDirOf(s.Card)).Distinct()) Assert.AreEqual(dir, Rev6Paths.Guard(dir), dir);
            // Çıktı yolu verilebilen araçlar paketi reddeder (hiçbir şey yazmadan) ve Guard'ın iletisiyle doğru kökü adlandırır
            StringAssert.Contains("Ek 4 tasarım paketine", Rev6Captures.CaptureNow("K1", Rev6Paths.Ek4Package + "/unity"));
            foreach (var (root, name) in new[] { (Rev6Paths.Ek4Package, "Ek 4 tasarım paketine"), (Rev6Paths.Ek5Package, "Ek 5 tasarım paketine"),
                         (DocsPaths.Root + "/UI_Siginak_Rev3", "Revizyon 3 kanıtına") })
            {
                Assert.IsTrue(Rev6Paths.IsProtected(root), root);
                StringAssert.Contains(name, Rev6Legibility.RunNow(root + "/raporlar/okunurluk.md"));
                StringAssert.Contains(name, Rev6Legibility.RunNow(null, root + "/raporlar/canli.json"), "canlı satırların yolu da korunur");
                StringAssert.Contains(name, Rev6ColorGate.Run(root + "/raporlar/renk.md"));
                StringAssert.Contains(name, Rev6ColorGate.RunRev9(root + "/raporlar/renk.md"));
                StringAssert.Contains(name, Rev6ColorGate.StartRev9(root + "/raporlar/renk.md"), "adım adım kip de yazmadan reddeder");
            }
        }

        /// <summary>
        /// Ek5-A8b: baskın kartları R01–R10 aynı adımlarla (S01–S10; R02-EN S02 EN), kareleri Ek 5'in klasörüne (<see cref="Rev6CardMap.FramesDirOf"/>);
        /// öbür kartlar ve eşlemesizler Ek 4'ünkine. R05'in anlamı Ek 5'inki (G7 üstünde, Alt; Ek 4'ün pafta geçişi değil).
        /// </summary>
        [Test]
        public void CardMap_Ek5RaidCards_SameSteps_FramesToTheEk5Folder()
        {
            for (int n = 1; n <= 10; n++)
            {
                string card = "R" + n.ToString("00");
                var s = Rev6CardMap.For(card);
                Assert.AreEqual(Rev6CardMap.Kind.Rev3Step, s.Kind, card);
                Assert.AreEqual("S" + n.ToString("00"), s.Step, card);
                Assert.AreEqual("tr", s.Lang, card);
                Assert.IsTrue(s.Ek5, card);
                Assert.AreEqual(Rev6Paths.Ek5FramesDir, Rev6CardMap.FramesDirOf(card), card);
            }
            Assert.AreEqual("S02", Rev6CardMap.For("R02-EN").Step);
            Assert.AreEqual("en", Rev6CardMap.For("R02-EN").Lang);
            Assert.AreEqual(Rev6Paths.Ek5FramesDir, Rev6CardMap.FramesDirOf("R02-EN"));
            foreach (var card in new[] { "K1", "K23", "K4", "OP", "Baskin-ortamlari", "AK1", "M3-4", "yok", null })
                Assert.AreEqual(Rev6Paths.Ek4FramesDir, Rev6CardMap.FramesDirOf(card), card ?? "null");
            // Ek5-G8b: Ek 5'in klasörüne giden öbür kartlar yer kartları (CardMap_PlaceCards_Ek5G8b)
            Assert.AreEqual(11, Rev6CardMap.Table.Count(s => s.Ek5 && s.Kind == Rev6CardMap.Kind.Rev3Step), "Ek 5'in baskın kartları yalnız R01–R10 ve R02-EN");
            Assert.IsTrue(Rev6CardMap.Table.Where(s => s.Ek5).All(s => s.Kind == Rev6CardMap.Kind.Rev3Step || s.Kind == Rev6CardMap.Kind.Place), "Ek 5'in kartları: baskın ya da yer");
            StringAssert.Contains("G7", Rev6CardMap.For("R05").Note);
            StringAssert.Contains("Alt", Rev6CardMap.For("R05").Note);
            StringAssert.DoesNotContain("pafta", Rev6CardMap.For("R05").Note);
            foreach (var s in Rev6CardMap.Table.Where(s => s.Ek5 && s.Note != null))
                foreach (var old in new[] { "döndürülmüş", "dönüşte", "geçiş anı" }) StringAssert.DoesNotContain(old, s.Note, s.Card);
        }

        /// <summary>
        /// Ek5-G8b (plan Ek5-G8b "Rev6CardMap"): pakette çapası olan on beş yer kartı (A1–A5, A7–A12, A10B, E1–E3) artık eksik değil, yer kartı
        /// (<see cref="Rev6CardMap.Kind.Place"/>, yükleyicinin kartı, kare Ek 5'in klasörüne); A6 E2'nin takma adı (PROMPT_rev6_ek5 §7 "E2 (= A6)"),
        /// dizinde "A6 → E2"; E-bant eksik kalır ("Ek 5'te hedef yok (Ek5-S66)"); E-kit Ek 5'teki adıyla EK, kit sayfası (Ek5-H3c). Ek 5'in çağrı listesinde
        /// yer kartları ne eksik ne Play işi.
        /// </summary>
        [Test]
        public void CardMap_PlaceCards_Ek5G8b()
        {
            var places = new[] { "A1", "A2", "A3", "A4", "A5", "A7", "A8", "A9", "A10", "A10B", "A11", "A12", "E1", "E2", "E3" };
            CollectionAssert.AreEquivalent(places, Rev6Ek4RaidScenes.PlaceIds, "yükleyicinin yer kartları");
            foreach (var card in places)
            {
                var s = Rev6CardMap.For(card);
                Assert.AreEqual(Rev6CardMap.Kind.Place, s.Kind, card + " eksik değil");
                Assert.IsNull(s.Alias, card);
                Assert.IsTrue(s.Ek5, card);
                Assert.AreEqual(Rev6Paths.Ek5FramesDir, Rev6CardMap.FramesDirOf(card), card);
                Assert.IsTrue(File.Exists(Path.Combine(Rev6Paths.Ek5Package, "capalar", card + ".json")), card + ": paketin çapası");
                // Ek5-G8b düzeltmesi: notun "YZ (kod)"u oyunun bölgesi (GameData; A2 HEADWATER, A3 CAIRN, A4 EMBER, A5 SOLACE)
                var ai = System.Text.RegularExpressions.Regex.Match(s.Note ?? "", @"^([A-Z]+) \(([a-z]+)\)");
                Assert.IsTrue(ai.Success, card + ": notun başı YZ (kod)");
                Assert.AreEqual(Corrigible.Core.GameData.Find(ai.Groups[2].Value)?.Ai, ai.Groups[1].Value, card + ": bölgenin YZ'si");
            }
            var a6 = Rev6CardMap.For("A6");
            Assert.AreEqual(Rev6CardMap.Kind.Place, a6.Kind, "A6");
            Assert.AreEqual("E2", a6.Alias, "A6, E2'nin takma adı");
            Assert.AreEqual("A6 → E2", Rev6CardMap.SourceText(a6));
            Assert.IsFalse(File.Exists(Path.Combine(Rev6Paths.Ek5Package, "capalar", "A6.json")), "A6'nın kendi çapası yok");
            var band = Rev6CardMap.For("E-bant");
            Assert.AreEqual(Rev6CardMap.Kind.Missing, band.Kind, "E-bant eksik kalır");
            Assert.AreEqual("Ek 5'te hedef yok (Ek5-S66)", band.Note);
            Assert.AreEqual(Rev6CardMap.Kind.KitPage, Rev6CardMap.For("E-kit").Kind);
            Assert.AreEqual("EK", Rev6CardMap.For("E-kit").Card, "Ek5-H3c: E-kit → EK (paketin adı)");
            StringAssert.Contains("Ek5-H3c", Rev6CardMap.For("E-kit").Note);
            Assert.IsTrue(File.Exists(Path.Combine(Rev6Paths.Ek5Package, "capalar", "EK.json")), "EK'nin çapası");
            Assert.AreEqual(0, Rev6CardMap.Table.Count(s => s.Kind == Rev6CardMap.Kind.Missing && (places.Contains(s.Card) || s.Card == "A6")), "yer kartlarından eksik kalmadı");
            if (Directory.Exists(Path.Combine(Rev6Paths.Ek5Package, "hedef")))
            {
                var list = Rev6Ek4Capture.Cards(Rev6Paths.Ek5Package).ToDictionary(c => c.Card);
                foreach (var card in places)
                {
                    Assert.IsTrue(list[card].Place, card + ": çağrı listesinde yer kartı");
                    Assert.IsFalse(list[card].Missing, card);
                    Assert.IsNull(list[card].Step, card + ": Play işi değil");
                }
            }
        }

        // ------------------------------------------------------------------ renk kapısı hesabı (Ek5-G3b: Rev6 ölçütü bilgi kipinde, Rev9 yanında)

        /// <summary>
        /// Kapı ayarlarının örneği: Rev6 ölçütü (kits.gate; Kit_default ve eski rapor için, bekleyen kit listesi yok) ve Rev9 düğümü
        /// (kits.gate.rev9; PROMPT_rev6_ek5.md §4.2'nin değerleri, ayrılmış kümenin beşiyle) ve oyunun kamerası.
        /// </summary>
        const string GateJson = @"{ ""camera"": { ""eulerDeg"": [45, 45, 0] }, ""kits"": { ""gate"": {
            ""wood"": ""#B58A57"", ""woodMinDE00"": 15,
            ""reserved"": [""#1A4789"", ""#3D7BE0"", ""#9A1E14"", ""#B8241A"", ""#D2483F"", ""#854005"", ""#F5D646"", ""#7A44C8"", ""#CB57B5"", ""#13909A""],
            ""reservedMinDE00"": 20,
            ""ruleMarks"": [""#7A44C8"", ""#CB57B5"", ""#13909A""],
            ""infoOnly"": [""#2C4C8E"", ""#24592E"", ""#A9520A""],
            ""exceptions"": [ { ""a"": ""#7A44C8"", ""b"": ""#1A4789"", ""_why"": ""desenle ayrılır"" } ],
            ""top"": { ""minL"": 58, ""maxL"": 74, ""maxC"": 22 }, ""side"": { ""minL"": 40 }, ""channel"": { ""maxL"": 30 },
            ""rev6Pending"": { ""removed"": true },
            ""rev9"": { ""lMin"": 27, ""lMax"": 56, ""chromaMax"": 30, ""channelLMax"": 30, ""floor"": ""#DADCD7"", ""floorMinDE00"": 27,
                ""reserved"": { ""sartA"": ""#7A44C8"", ""sartB"": ""#CB57B5"", ""sartC"": ""#13909A"", ""yolMavisi"": ""#1D4F9E"", ""sivilMavi"": ""#5AA2F0"" },
                ""reservedMinDE00"": 13, ""wood"": { ""jk"": [""#9B7B52"", ""#6E5536""] }, ""woodMinDE00"": 13, ""exceptions"": [] }
        } } }";

        /// <summary>
        /// Bilgi kipi (Ek5-G3b): aynı token iki ölçütü yan yana verir. Rev6 (kits.gate) Kit_default ve eski rapor için okunur, bekleyen kit listesi
        /// (rev6Pending) okunmaz ve beklenmez; Rev9 (kits.gate.rev9) on iki bölge kitinin kapısıdır.
        /// </summary>
        [Test]
        public void GateConfig_ParsesKitsGate()
        {
            var rev9 = RaidKitGate.ParseRev9(GateJson);
            Assert.IsTrue(rev9.FromTokens, rev9.Source);
            CollectionAssert.IsEmpty(rev9.MissingKeys);
            Assert.AreEqual(27f, rev9.LMin); Assert.AreEqual(56f, rev9.LMax); Assert.AreEqual(30f, rev9.ChromaMax); Assert.AreEqual(30f, rev9.ChannelLMax);
            Assert.AreEqual("#DADCD7", ColorDE00.Hex(rev9.Floor.Value)); Assert.AreEqual(27f, rev9.FloorMinDE00);
            CollectionAssert.AreEqual(new[] { "sartA", "sartB", "sartC", "yolMavisi", "sivilMavi" }, rev9.Reserved.Select(r => r.name).ToArray());
            Assert.AreEqual(13f, rev9.ReservedMinDE00); Assert.AreEqual(13f, rev9.WoodMinDE00);
            CollectionAssert.AreEqual(new[] { "#9B7B52", "#6E5536" }, rev9.WoodFor("jk").Select(w => ColorDE00.Hex(w.color)).ToArray());
            CollectionAssert.IsEmpty(rev9.WoodFor("weu"), "ahşap yalnız TESSEL");

            var cfg = RaidKitGate.ParseConfig(GateJson);
            Assert.IsTrue(cfg.FromTokens, cfg.Source);
            CollectionAssert.IsEmpty(cfg.MissingKeys);
            Assert.AreEqual(58f, cfg.TopLMin); Assert.AreEqual(74f, cfg.TopLMax); Assert.AreEqual(22f, cfg.ChromaMax);
            Assert.AreEqual(40f, cfg.SideLMin); Assert.AreEqual(30f, cfg.FloorLMax);
            Assert.AreEqual(15f, cfg.WoodMinDE00); Assert.AreEqual(20f, cfg.ReservedMinDE00);
            CollectionAssert.AreEqual(new[] { "#B58A57" }, cfg.Wood.Select(w => ColorDE00.Hex(w.color)).ToArray());
            Assert.AreEqual(10, cfg.Reserved.Length);
            Assert.AreEqual("walk", cfg.Reserved[0].name, "bilinen renk okunaklı adla");
            Assert.AreEqual(3, cfg.RuleMarks.Count);
            Assert.AreEqual(3, cfg.InfoOnly.Length);
            var e = cfg.ExceptionFor(RaidKitGate.Hex("1A4789"), RaidKitGate.Hex("7A44C8"));
            Assert.IsNotNull(e, "istisna iki yönde");
            Assert.AreEqual("desenle ayrılır", e.Why);

            // Öteki biçimler: {ad: hex} ve {mark, reserved, why}, düz sınır adları
            var alt = RaidKitGate.ParseConfig(@"{ ""kits"": { ""gate"": { ""wood"": { ""pawn"": ""#C9A77A"", ""ref"": ""#B58A57"" },
                ""reserved"": { ""aiRed"": ""#9A1E14"" }, ""topLMin"": 50, ""chromaMax"": 30,
                ""exceptions"": [ { ""mark"": ""#13909A"", ""reserved"": ""#3D7BE0"", ""why"": ""x"" } ] } } }");
            Assert.AreEqual(2, alt.Wood.Length);
            Assert.AreEqual("pawn", alt.Wood[0].name);
            Assert.AreEqual(1, alt.Reserved.Length);
            Assert.AreEqual(50f, alt.TopLMin); Assert.AreEqual(30f, alt.ChromaMax);
            Assert.AreEqual(74f, alt.TopLMax, "eksik sınır yedekten");
            CollectionAssert.Contains(alt.MissingKeys, "reservedMinDE00");
            CollectionAssert.DoesNotContain(alt.MissingKeys, "rev6Pending", "bekleyen kit listesi beklenmez");
            Assert.IsNotNull(alt.ExceptionFor(RaidKitGate.Hex("13909A"), RaidKitGate.Hex("3D7BE0")));
        }

        /// <summary>
        /// kits.gate yoksa Rev6 ölçütü D4 yedeğine düşer (Kit_default, bilgi); Rev9'un yedeği yoktur (Ek5-G3a: eşik koda gömülmez), bütün
        /// anahtarları eksik sayılır ve kapı "eşik yok" ile kalır.
        /// </summary>
        [Test]
        public void GateConfig_FallsBackToD4WithoutKitsGate()
        {
            var cfg = RaidKitGate.ParseConfig(@"{ ""kits"": { ""weu"": { ""wallTop"": ""#A0A0A0"" } } }");
            Assert.IsFalse(cfg.FromTokens);
            CollectionAssert.IsNotEmpty(cfg.MissingKeys);
            CollectionAssert.AreEqual(new[] { "#B58A57" }, cfg.Wood.Select(w => ColorDE00.Hex(w.color)).ToArray());
            CollectionAssert.AreEquivalent(new[] { "#1A4789", "#3D7BE0", "#9A1E14", "#B8241A", "#D2483F", "#854005", "#F5D646", "#7A44C8", "#CB57B5", "#13909A" },
                cfg.Reserved.Select(r => ColorDE00.Hex(r.color)).ToArray());
            Assert.AreEqual(20f, cfg.ReservedMinDE00); Assert.AreEqual(15f, cfg.WoodMinDE00);
            Assert.IsNotNull(cfg.ExceptionFor(RaidKitGate.Hex("7A44C8"), RaidKitGate.Hex("1A4789")), "A moru istisnası yedekte de var");
            Assert.IsFalse(RaidKitGate.ParseConfig("{ bozuk").FromTokens);

            var rev9 = RaidKitGate.ParseRev9(@"{ ""kits"": { ""weu"": { ""wallTop"": ""#A0A0A0"" } } }");
            Assert.IsFalse(rev9.FromTokens);
            CollectionAssert.AreEquivalent(RaidKitGate.Rev9Keys, rev9.MissingKeys, "Rev9'un yedeği yok");
            Assert.IsTrue(float.IsNaN(rev9.LMin));
            Assert.AreEqual(RaidKitGate.Rev9Keys.Length, RaidKitGate.Rev9ConfigFailures(rev9).Count);
        }

        [Test]
        public void ColourGate_RuleMarks_AIsAnExceptionBAndCPass()
        {
            var cfg = RaidKitGate.ParseConfig(GateJson);
            var marks = new[] { RaidKitGate.Hex("7A44C8"), RaidKitGate.Hex("CB57B5"), RaidKitGate.Hex("13909A") };
            var a = Rev6ColorGate.EvaluateMark("move", marks[0], marks, cfg);
            Assert.AreEqual(Rev6ColorGate.MarkVerdict.Exception, a.Verdict, a.Why);
            Assert.AreEqual(19.24, a.DeltaE, 0.02, "A ekip mavisine ≈ 19");
            StringAssert.Contains("#1A4789", a.Nearest);
            var b = Rev6ColorGate.EvaluateMark("heat", marks[1], marks, cfg);
            Assert.AreEqual(Rev6ColorGate.MarkVerdict.Pass, b.Verdict, "B öteki şart işaretlerine karşı ölçülmez (A–B 19,4)");
            Assert.AreEqual(29.01, b.DeltaE, 0.02, "B en yakın proje kırmızısına ≈ 29");
            var c = Rev6ColorGate.EvaluateMark("env", marks[2], marks, cfg);
            Assert.AreEqual(Rev6ColorGate.MarkVerdict.Pass, c.Verdict);
            Assert.AreEqual(25.84, c.DeltaE, 0.02, "C yürüme mavisine ≈ 26");

            cfg.Exceptions.Clear();
            Assert.AreEqual(Rev6ColorGate.MarkVerdict.Fail, Rev6ColorGate.EvaluateMark("move", marks[0], marks, cfg).Verdict, "istisnasız A kalır");

            // Rev9 bilgi satırları (Ek5-G3b; analiz yerler.md §4.4): işaretler kendi aralarında ve yol / sivil mavisine ΔE00, geçer/kalır yok
            var rev9 = RaidKitGate.ParseRev9(GateJson);
            var info = Rev6ColorGate.MarkInfo(new[] { ("move", marks[0]), ("heat", marks[1]), ("env", marks[2]) }, rev9);
            Assert.AreEqual(3, info.Count);
            CollectionAssert.AreEqual(new[] { "heat", "env", "yolMavisi", "sivilMavi" }, info[0].Distances.Select(d => d.name).ToArray());
            Assert.AreEqual("#7A44C8", info[0].Hex);
            double D(int row, string name) => info[row].Distances.First(d => d.name == name).deltaE;
            Assert.AreEqual(D(0, "heat"), D(1, "move"), 1e-9, "simetrik");
            Assert.AreEqual(ColorDE00.DeltaE00(marks[0], marks[1]), D(0, "heat"), 1e-9);
            Assert.AreEqual(ColorDE00.DeltaE00(marks[2], RaidKitGate.Hex("1D4F9E")), D(2, "yolMavisi"), 1e-9);
            Assert.AreEqual(19.4, D(0, "heat"), 0.1, "A–B ≈ 19,4");
            var noBlue = RaidKitGate.ParseRev9(@"{ ""kits"": { ""gate"": { ""rev9"": { ""reserved"": { ""sartA"": ""#7A44C8"" } } } } }");
            CollectionAssert.AreEqual(new[] { "heat" }, Rev6ColorGate.MarkInfo(new[] { ("move", marks[0]), ("heat", marks[1]) }, noBlue)[0]
                .Distances.Select(d => d.name).ToArray(), "tokenda olmayan mavi satıra girmez");
        }

        /// <summary>
        /// Rev9 kipi (Ek5-G3b): menü "Corrigible/Rev6/Renk kapısı (Rev9)", rapor Ek 5'in G klasöründe; Rev6 raporunun yolu ayrı (Rev9 kipi onu yazmaz).
        /// </summary>
        [Test]
        public void ColourGateRev9_MenuAndReportPath()
        {
            Assert.AreEqual(DocsPaths.Root + "/UI_Rev6/uygulama_ek5/raporlar/G/renk_kapisi_rev9.md", Rev6ColorGate.Rev9ReportPath);
            Assert.AreNotEqual(Rev6ColorGate.DefaultReportPath, Rev6ColorGate.Rev9ReportPath);
            Assert.AreNotEqual(Rev6ColorGate.StatusPath, Rev6ColorGate.Rev9StatusPath);
            Assert.IsFalse(Rev6Paths.IsProtected(Rev6ColorGate.Rev9ReportPath));
            var menus = typeof(Rev6ColorGate).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .SelectMany(m => m.GetCustomAttributes(typeof(UnityEditor.MenuItem), false).Cast<UnityEditor.MenuItem>()).Select(a => a.menuItem).ToList();
            CollectionAssert.Contains(menus, "Corrigible/Rev6/Renk kapısı (Rev9)");
            CollectionAssert.Contains(menus, "Corrigible/Rev6/Renk kapısı", "Rev6 kipi durur");
            Assert.AreEqual("Corrigible/Rev6/Renk kapısı (Rev9)", Rev6ColorGate.Rev9MenuPath);
        }

        [Test]
        public void ColourGate_ColourFailures_FollowTheFaceLimits()
        {
            var cfg = RaidKitGate.ParseConfig(GateJson);
            // Nötr gri: üstte L* 63,6 geçer; yan yüzde de geçer; kanalda çok açık
            var grey = RaidKitGate.Hex("9A9A9A");
            CollectionAssert.IsEmpty(Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Top, grey, cfg));
            CollectionAssert.IsEmpty(Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Side, grey, cfg));
            Assert.IsTrue(Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Floor, grey, cfg).Any(f => f.StartsWith("L*")), "kanal L* ≤ 30");
            // Ahşabın kendisi: ahşap ΔE00 0 ve C* sınırı
            var wood = Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Top, RaidKitGate.Hex("B58A57"), cfg);
            Assert.IsTrue(wood.Any(f => f.StartsWith("ahşap")), string.Join("; ", wood));
            // Ek5-G3b: raporun satırları ΔE00 uzaklığını sonuca katmaz (kit sonucuyla aynı kural); uzaklık ayrı listede, bilgi
            var woodHard = Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Top, RaidKitGate.Hex("B58A57"), cfg, distances: false);
            Assert.IsFalse(woodHard.Any(f => f.Contains("ΔE00")), string.Join("; ", woodHard));
            CollectionAssert.AreEqual(wood, woodHard.Concat(Rev6ColorGate.DistanceFailures(RaidKitGate.Hex("B58A57"), cfg)).ToList());
            // Ayrılmış rengin kendisi
            var walk = Rev6ColorGate.ColourFailures(null, RaidKitGate.Hex("1A4789"), cfg);
            Assert.IsTrue(walk.Any(f => f.Contains("ΔE00 0.0") || f.Contains("ΔE00 0,0")), string.Join("; ", walk));
            // Koyu kanal: geçer
            CollectionAssert.IsEmpty(Rev6ColorGate.ColourFailures(RaidKitGate.FaceKind.Floor, RaidKitGate.Hex("343A33"), cfg));
        }
    }
}
