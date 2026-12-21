using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// IBM Plex Mono kurulumu: Rev6 Aşama 1 (S10) 400/700, Ek 5 (Ek5-E1a) 500 ve 600. Enum sırası serileştirildiği için yeni üyeler
    /// yalnız sonda; TTF'ler ve durağan atlaslar Türkçe harfleri ve oyunun işaretlerini taşır (Ek4-V215). SDF asset'leri editörde
    /// "Corrigible/Rev6/Baskın etiket fontunu kur (IBM Plex Mono)" ile kurulur. Dört ağırlığın dördü de kuruludur (600: Ek5-E1b).
    /// </summary>
    public class Rev6FontTests
    {
        const string Required = "ÇçĞğİıÖöŞşÜü·×→±−’", TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";

        /// <summary>Aile: asset adı, TTF, ağırlık, ağırlık tablosundaki sıra, DejaVu yedeği (400–500 Regular, 600+ Bold).</summary>
        static readonly (string Name, string Ttf, int Weight, int Slot, string Dejavu)[] Family =
        {
            (DeskFontSetup.PlexMonoRegular, "IBMPlexMono-Regular.ttf", 400, 4, "DejaVuSans SDF"),
            (DeskFontSetup.PlexMonoMedium, "IBMPlexMono-Medium.ttf", 500, 5, "DejaVuSans SDF"),
            (DeskFontSetup.PlexMonoSemiBold, "IBMPlexMono-SemiBold.ttf", 600, 6, "DejaVuSans-Bold SDF"),
            (DeskFontSetup.PlexMonoBold, "IBMPlexMono-Bold.ttf", 700, 7, "DejaVuSans-Bold SDF"),
        };

        static TMP_FontAsset Asset(string name) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DeskFontSetup.AssetPath(name));

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        [Test]
        public void DeskFont_PlexMembersAppendedAtEnd()
        {
            // Var olan sıra değişmez (tema rolleri int tutar)
            CollectionAssert.AreEqual(new[] { "CpRegular", "CpBold", "LfRegular", "LfMedium", "LfSemiBold", "LfBold", "LfExtraBold", "KalamRegular", "KalamBold",
                "StencilExtraBold", "PlexMonoRegular", "PlexMonoBold", "PlexMonoSemiBold", "PlexMonoMedium" }, Enum.GetNames(typeof(DeskFont)));
            CollectionAssert.AreEqual(Enumerable.Range(0, 14), Enum.GetValues(typeof(DeskFont)).Cast<DeskFont>().Select(f => (int)f));
        }

        /// <summary>İki temanın içe aktarımı Plex ağırlığını kendi yüzüne bağlar (Ek5-E2b; 600 eskiden Bold'a, 500 Regular'a düşerdi).</summary>
        [TestCase(400, DeskFont.PlexMonoRegular)]
        [TestCase(500, DeskFont.PlexMonoMedium)]
        [TestCase(600, DeskFont.PlexMonoSemiBold)]
        [TestCase(700, DeskFont.PlexMonoBold)]
        public void ThemeImports_MapPlexWeights(int weight, DeskFont font)
        {
            Assert.AreEqual(font, SadeThemeSetup.Font("IBM Plex Mono", weight), "SadeThemeSetup");
            Assert.AreEqual(font, SiginakThemeSetup.Font("IBM Plex Mono", weight), "SiginakThemeSetup");
        }

        [Test]
        public void FontSetup_HasPlexSpecs()
        {
            var table = DeskFontSetup.SpecTable;
            foreach (var f in Family)
            {
                var s = table.SingleOrDefault(x => x.Name == f.Name);
                Assert.AreEqual(f.Ttf, s.Ttf);
                Assert.AreEqual(f.Weight, s.Weight);
                Assert.IsFalse(s.Symbol, s.Name + " ana font (sembol yedeği değil)");
                Assert.IsTrue(s.NoKern, s.Name + " eşaralıklı: tam kurulum atlası her seferinde baştan çizmesin");
                Assert.IsTrue(File.Exists(DeskFontSetup.FontsDir + "/" + f.Ttf), f.Ttf);
            }
            Assert.IsTrue(File.Exists(DeskFontSetup.FontsDir + "/OFL-IBMPlexMono.txt"), "OFL lisansı TTF'nin yanında");
            // Yedek zincirinin hedefleri de tabloda
            Assert.IsTrue(table.Any(s => s.Name == "DejaVuSans" && s.Symbol));
            Assert.IsTrue(table.Any(s => s.Name == "DejaVuSans-Bold" && s.Symbol));
        }

        [Test]
        public void PlexGlyphs_CoverTurkishAndSigns()
        {
            var charset = File.ReadAllText(DeskFontSetup.FontsDir + "/charset.txt");
            foreach (var c in Required) Assert.IsTrue(charset.IndexOf(c) >= 0, "charset.txt " + c);

            foreach (var ttf in Family.Select(f => f.Ttf))
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(DeskFontSetup.FontsDir + "/" + ttf);
                Assert.IsNotNull(font, ttf + " içe aktarılmamış");
                Assert.AreEqual(FontEngineError.Success, FontEngine.LoadFontFace(font, 90), ttf);
                foreach (var c in Required)
                    Assert.IsTrue(FontEngine.TryGetGlyphIndex(c, out uint gi) && gi != 0, ttf + " glifi yok: " + c);
            }
        }

        [Test]
        public void Theme_PlexFallsBackToCourier()
        {
            var active = DeskTheme.Active;
            Assert.IsNotNull(active);
            var t = ScriptableObject.CreateInstance<DeskTheme>();
            try
            {
                t.cpRegular = active.cpRegular; t.cpBold = active.cpBold;
                Assert.AreSame(active.cpRegular, t.Font(DeskFont.PlexMonoRegular), "Plex yoksa CP 400");
                Assert.AreSame(active.cpBold, t.Font(DeskFont.PlexMonoBold), "Plex yoksa CP 700");
                Assert.AreSame(active.cpRegular, t.Font(DeskFont.PlexMonoMedium), "Plex ailesi hiç yoksa 500 → CP 400");
                Assert.AreSame(active.cpBold, t.Font(DeskFont.PlexMonoSemiBold), "Plex ailesi hiç yoksa 600 → CP 700");
                t.plexMonoRegular = active.kalamRegular; t.plexMonoBold = active.kalamBold;
                Assert.AreSame(active.kalamRegular, t.Font(DeskFont.PlexMonoRegular));
                Assert.AreSame(active.kalamBold, t.Font(DeskFont.PlexMonoBold));
                Assert.AreSame(active.kalamRegular, t.Font(DeskFont.PlexMonoMedium), "500 yoksa Plex 400");
                Assert.AreSame(active.kalamBold, t.Font(DeskFont.PlexMonoSemiBold), "600 yoksa Plex 700");
                t.plexMonoMedium = active.lfMedium; t.plexMonoSemiBold = active.lfSemiBold;
                Assert.AreSame(active.lfMedium, t.Font(DeskFont.PlexMonoMedium));
                Assert.AreSame(active.lfSemiBold, t.Font(DeskFont.PlexMonoSemiBold));
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Dört ağırlığın SDF asset'i kurulu ve temada; 600 isteyen yazı artık 700'e düşmez (Ek5-E1b).</summary>
        [Test]
        public void Theme_PlexFieldsAreTheInstalledFonts()
        {
            var theme = AssetDatabase.LoadAssetAtPath<DeskTheme>(DeskThemeSetup.ThemePath);
            var fields = new Dictionary<string, TMP_FontAsset>
            {
                { DeskFontSetup.PlexMonoRegular, theme.plexMonoRegular }, { DeskFontSetup.PlexMonoMedium, theme.plexMonoMedium },
                { DeskFontSetup.PlexMonoSemiBold, theme.plexMonoSemiBold }, { DeskFontSetup.PlexMonoBold, theme.plexMonoBold },
            };
            foreach (var f in Family)
            {
                var asset = Asset(f.Name);
                Assert.IsNotNull(asset, f.Name + " SDF asset'i");
                Assert.AreSame(asset, fields[f.Name], f.Name + " tema alanı");
            }
            Assert.AreSame(theme.plexMonoSemiBold, theme.Font(DeskFont.PlexMonoSemiBold));
            Assert.AreSame(theme.plexMonoMedium, theme.Font(DeskFont.PlexMonoMedium));
        }

        [Test]
        public void PlexAssets_WhenBuilt_HaveFallbackChainAndWeights()
        {
            foreach (var f in Family)
            {
                var fa = Asset(f.Name);
                Assert.IsNotNull(fa, f.Name + " asset'i eksik");
                Assert.AreEqual(AtlasPopulationMode.Static, fa.atlasPopulationMode, fa.name);
                var chain = fa.fallbackFontAssetTable;
                Assert.GreaterOrEqual(chain.Count, 2, fa.name + " yedek zinciri");
                Assert.IsNotNull(chain[0], fa.name + " dinamik kopya");
                Assert.AreEqual(fa.name.Replace(" SDF", " Dyn SDF"), chain[0].name, fa.name + " önce kendi dinamik kopyası");
                Assert.IsNotNull(chain[1], fa.name + " DejaVu yedeği");
                Assert.AreEqual(f.Dejavu, chain[1].name, fa.name + " sonra DejaVu (ağırlığa göre)");
                foreach (var c in " " + Required) Assert.IsTrue(fa.characterLookupTable.ContainsKey(c), fa.name + " '" + c + "'");
                // <b> ve <font-weight> sahte kalın değil, ailenin gerçek asset'ine gider
                foreach (var other in Family)
                    Assert.IsTrue(Asset(other.Name) == fa.fontWeightTable[other.Slot].regularTypeface, fa.name + " ağırlık tablosu " + other.Weight);
            }
        }

        /// <summary>Ağırlık değişince satır kaymaz: aile aynı satır ölçüsünde ve aynı harf eninde (0,6 em).</summary>
        [Test]
        public void PlexAssets_ShareLineMetricsAndAdvance()
        {
            foreach (var f in Family)
            {
                var fa = Asset(f.Name);
                Assert.IsNotNull(fa, f.Name + " asset'i eksik");
                var face = fa.faceInfo;
                Assert.AreEqual(1.025f, face.ascentLine / face.pointSize, 0.002f, fa.name + " tavan");
                Assert.AreEqual(-0.275f, face.descentLine / face.pointSize, 0.002f, fa.name + " alt");
                Assert.AreEqual(1.3f, face.lineHeight / face.pointSize, 0.002f, fa.name + " satır");
                foreach (var c in "AİĞŞ0−’")
                    Assert.AreEqual(0.6f, fa.characterLookupTable[c].glyph.metrics.horizontalAdvance / face.pointSize, 0.002f, fa.name + " '" + c + "' eni");
            }
        }

        /// <summary>
        /// Çeviri tablosundaki (Türkçe ve İngilizce) her karakter, HUD'un Plex yazılarında durağan atlastan ya da durağan DejaVu yedeğinden
        /// çizilir; dinamik atlasa iş kalmaz.
        /// </summary>
        [Test]
        public void PlexText_EveryTranslatedCharacterIsInAStaticAtlas()
        {
            var used = new HashSet<char>(File.ReadLines(TablePath).Where(l => l.Length > 0 && l[0] != '#').SelectMany(Loc.Unescape).Where(c => !char.IsWhiteSpace(c)));
            CollectionAssert.IsSupersetOf(used, "İĞŞÇÖÜığşçöü·−’→");
            foreach (var f in new[] { DeskFont.PlexMonoRegular, DeskFont.PlexMonoMedium, DeskFont.PlexMonoSemiBold, DeskFont.PlexMonoBold })
            {
                var fa = DeskTheme.Active.Font(f);
                var symbols = fa.fallbackFontAssetTable[1];
                var missing = new string(used.Where(c => !fa.characterLookupTable.ContainsKey(c) && !symbols.characterLookupTable.ContainsKey(c)).ToArray());
                Assert.IsEmpty(missing, f + " (" + fa.name + ") durağan atlaslarda yok");
            }
        }

        /// <summary>600 ve 500 isteyen yazı iki dilde de Plex'in kendi atlasından çizilir; Türkçe büyük harfler yedek fonta düşmez (Ek4-V215).</summary>
        [Test]
        public void PlexText_DrawsTurkishCapitalsFromItsOwnAtlas([Values(DeskFont.PlexMonoSemiBold, DeskFont.PlexMonoMedium)] DeskFont font, [Values(false, true)] bool english)
        {
            if (english) Loc.SetLanguage(Loc.English, Loc.ParseTable(File.ReadAllText(TablePath))[Loc.English]);
            var go = new GameObject("Plex", typeof(TextMeshPro));
            try
            {
                var text = go.GetComponent<TextMeshPro>();
                text.font = DeskTheme.Active.Font(font);
                text.text = Loc.T("MAKİNELER OYNUYOR") + " " + Loc.T("TELSİZ İSTASYONLARI") + " " + Loc.T("Boşluk · hızlı yürüt") + " ĞÜŞİÖÇ ğüşıöç";
                text.ForceMeshUpdate();
                Assert.AreEqual(text.text.Length, text.textInfo.characterCount);
                for (int i = 0; i < text.textInfo.characterCount; i++)
                {
                    var c = text.textInfo.characterInfo[i];
                    Assert.AreSame(text.font, c.fontAsset, "'" + c.character + "'");
                    Assert.AreEqual(text.text[i], (char)c.textElement.unicode, "yerine başka karakter çizildi");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
