using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Kare adının Türkçe yönelme eki (Ek5-E0, Ek5-V25) ve inceleme kartının onunla kurulan iki satırı (PROMPT §3.8). Saf sınıf; sahne açmaz.
    /// </summary>
    public class RaidCellTextTests
    {
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        static void English() => Loc.SetLanguage(Loc.English, Loc.ParseTable(File.ReadAllText(TablePath))[Loc.English]);

        [TestCase("E1", "E1’e vurur")]
        [TestCase("G2", "G2’ye vurur")]
        [TestCase("C3", "C3’e vurur")]
        [TestCase("E4", "E4’e vurur")]
        [TestCase("F5", "F5’e vurur")]
        [TestCase("A6", "A6’ya vurur")]
        [TestCase("B7", "B7’ye vurur")]
        [TestCase("H8", "H8’e vurur")]
        [TestCase("2-C6", "2-C6’ya vurur")]
        public void Hits_SuffixFollowsTheRowNumber(string cell, string expected) => Assert.AreEqual(expected, RaidCellText.Hits(cell));

        /// <summary>Tahtanın 64 karesi: 1, 3, 4, 5, 8. satırlar ’e (40), 2 ve 7 ’ye (16), 6 ’ya (8).</summary>
        [Test]
        public void Hits_AllSixtyFourCells()
        {
            var texts = (from x in Enumerable.Range(0, Baskin.N) from y in Enumerable.Range(0, Baskin.N) select RaidCellText.Hits(RaidBoard3D.CellName(x, y))).ToList();
            Assert.AreEqual(64, texts.Distinct().Count());
            Assert.AreEqual(40, texts.Count(t => t.EndsWith("’e vurur")));
            Assert.AreEqual(16, texts.Count(t => t.EndsWith("’ye vurur")));
            Assert.AreEqual(8, texts.Count(t => t.EndsWith("’ya vurur")));
        }

        /// <summary>İngilizcede ek yok: üç biçim tek karşılığa çıkar.</summary>
        [TestCase("E4", "hits E4")]
        [TestCase("G2", "hits G2")]
        [TestCase("A6", "hits A6")]
        public void Hits_English_OneForm(string cell, string expected)
        {
            English();
            Assert.AreEqual(expected, RaidCellText.Hits(cell));
        }

        /// <summary>Kare sayısı (Ek5-E5a, kişi kartının kısa değerleri): bir kare tekil, gerisi sayıyla; İngilizcede de öyle.</summary>
        [TestCase(1, "1 kare", "1 tile")]
        [TestCase(4, "4 kare", "4 tiles")]
        public void Tiles_SingularAndPlural(int count, string turkish, string english)
        {
            Assert.AreEqual(turkish, RaidCellText.Tiles(count));
            English();
            Assert.AreEqual(english, RaidCellText.Tiles(count));
        }

        /// <summary>İnceleme kartının iki satırı (R01, R10) var olan "{0} · {1}" ile kurulur ve tasarımın metnini verir.</summary>
        [Test]
        public void InspectorLines_MatchTheDesignText()
        {
            string Ordered() => Loc.F("{0} · {1}", RaidCellText.Hits("E4"), Loc.F("sıra {0}", 1));
            string Arrived() => Loc.F("{0} · {1}", Loc.T("yeni geldi"), RaidCellText.Hits("G4"));
            Assert.AreEqual("E4’e vurur · sıra 1", Ordered());
            Assert.AreEqual("yeni geldi · G4’e vurur", Arrived());
            English();
            Assert.AreEqual("hits E4 · order 1", Ordered());
            Assert.AreEqual("just arrived · hits G4", Arrived());
        }
    }
}
