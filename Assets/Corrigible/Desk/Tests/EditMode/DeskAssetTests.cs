using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Desk;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>F1 varlık hattı: içe aktarma ayarları, sprite kaydı, tema anahtarları ve font asset'leri.</summary>
    public class DeskAssetTests
    {
        [Test]
        public void SpriteImport_FollowsManifest()
        {
            foreach (var e in DeskSpriteManifest.All)
            {
                var path = DeskSpriteManifest.SpritesDir + "/" + e.file;
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(ti, path);
                Assert.AreEqual(200f, ti.spritePixelsPerUnit, path);
                Assert.IsFalse(ti.mipmapEnabled, path);
                Assert.AreEqual(e.Border, ti.spriteBorder, path + " 9-dilim kenarı");
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var pivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                Assert.That(Vector2.Distance(pivot, e.Pivot), Is.LessThan(0.01f), path + " pivot");
            }
        }

        [Test]
        public void Textures_RepeatAndOutsideAtlas()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { DeskSpriteManifest.TexturesDir }))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
                Assert.AreEqual(TextureWrapMode.Repeat, ti.wrapMode, ti.assetPath);
                Assert.AreEqual(TextureImporterType.Default, ti.textureType, ti.assetPath);
            }
        }

        [Test]
        public void Registry_HasEverySpriteWithImageType()
        {
            var reg = DeskSprites.Instance;
            Assert.IsNotNull(reg);
            int glyphs = SiginakSpriteManifest.All.Count(e => e.Name.StartsWith("glyph_"));
            Assert.AreEqual(40, glyphs);
            // Üretilen küçük resimler (ikmal sandığı) de adla aranır
            int thumbs = SiginakSpriteManifest.All.Count(e => e.Generated && e.Name.StartsWith("thumb_"));
            // Tesis aşama 9 (K20): Revizyon 3 panosunun ekipman piktogramları ve erzak simgesi de adla aranır
            int gear = Corrigible.Desk.EditorTools.Rev3BoardTextureBaker.GearSpriteNames.Length;
            Assert.AreEqual(8, gear);
            Assert.AreEqual(DeskSpriteManifest.All.Count() + SadeSpriteManifest.All.Count() + glyphs + thumbs + gear, reg.sprites.Count);
            Assert.IsTrue(reg.TryGet("picto_dog", out var dog) && dog.type == Image.Type.Simple && dog.sprite != null);
            Assert.IsTrue(reg.TryGet("thumb_crate", out var crate) && crate.type == Image.Type.Simple && !crate.tint);
            Assert.AreEqual(reg.sprites.Count, reg.sprites.Select(s => s.name).Distinct().Count(), "kayıtta aynı ad iki kez");
            Assert.IsTrue(reg.TryGet("glyph_armordrone_frame", out var glyph) && glyph.type == Image.Type.Simple && glyph.tint);
            Assert.IsTrue(reg.TryGet("sh_dash_r3_1", out var dash) && dash.type == Image.Type.Tiled);
            Assert.IsTrue(reg.TryGet("stamp_frame", out var stamp) && stamp.type == Image.Type.Sliced);
            Assert.IsNotNull(reg.Texture("tx_felt"));
            // Sade (KARARLAR UI_Sade › F1): aynı kayıtta, kendi atlasında
            Assert.IsTrue(reg.TryGet("sh_frame_r7_top_1", out var tab) && tab.type == Image.Type.Sliced);
            Assert.IsTrue(reg.TryGet("mark_seal_14", out _));
            Assert.IsNotNull(reg.Texture("tx_carbon_hatch"));
        }

        /// <summary>Paketteki tx_carbon_hatch tamamen saydamdı; yeniden üretildi (KARARLAR UI_Sade › F1).</summary>
        [Test]
        public void SadeTextures_AreNotBlank()
        {
            foreach (var path in Directory.GetFiles(SadeSpriteManifest.TexturesDir, "*.png"))
            {
                var tex = new Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)), path);
                    Assert.IsTrue(tex.GetPixels32().Any(p => p.a > 0), path + " tamamen saydam");
                }
                finally { Object.DestroyImmediate(tex); }
            }
        }

        /// <summary>Bileşen kodunda geçen her tema anahtarı temada tanımlı olmalı (eksik anahtar eflatun çizer). Önüne sabit eklenen anahtar
        /// (<c>K + "ink.off"</c>) sabitin yazısıyla birlikte aranır; <c>hud.</c> ile başlayan baskın temasındadır.</summary>
        [Test]
        public void ThemeKeys_UsedInCode_Exist()
        {
            var theme = DeskTheme.Active;
            var rx = new Regex(@"(?:\b(\w+)\s*\+\s*)?""((?:ink|paper|desk|trust|status|badges|lamp|envelope|modal|button|speed|close|action|dockTabs|advisor)\.[A-Za-z.]+|black|white)""");
            string Key(string source, Match m) => (m.Groups[1].Success ? Regex.Match(source, @"\b" + m.Groups[1].Value + @"\s*=\s*""([^""]*)""").Groups[1].Value : "") + m.Groups[2].Value;
            // Sade tema içe aktarıcısı ön eksiz Sade yollarını tanımlar (kullanmaz); onları aşağıdaki test denetler
            var missing = Directory.GetFiles(DeskSpriteManifest.Root + "/Scripts", "*.cs", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f) != "SadeThemeSetup.cs" && Path.GetFileName(f) != "SadePanelText.cs")
                // Sığınak kodu kendi temasını okur (SiginakTheme → Sade); anahtarlarını SiginakFoundationTests denetler
                .Where(f => !f.Replace('\\', '/').Contains("/Siginak/") && !Path.GetFileName(f).StartsWith("Siginak"))
                .SelectMany(f => { string source = File.ReadAllText(f); return rx.Matches(source).Cast<Match>().Select(m => Key(source, m)); })
                .Distinct().Where(k => k.StartsWith("hud.") ? !RaidTheme.Active.TryGet(k, out _) : !theme.TryGet(k, out _)).ToList();
            Assert.IsEmpty(missing, "temada olmayan anahtarlar: " + string.Join(", ", missing));
        }

        /// <summary>Koddaki her “sade.” anahtarı Sade temasında tanımlı olmalı (DeskTheme.TryGet onu SadeTheme'e yönlendirir).</summary>
        [Test]
        public void SadeThemeKeys_UsedInCode_Exist()
        {
            var theme = DeskTheme.Active;
            var rx = new Regex(@"""(sade\.[A-Za-z.]*[A-Za-z])""");
            var keys = Directory.GetFiles(DeskSpriteManifest.Root + "/Scripts", "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => rx.Matches(File.ReadAllText(f)).Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().ToList();
            Assert.IsNotEmpty(keys);
            var missing = keys.Where(k => !theme.TryGet(k, out _)).ToList();
            Assert.IsEmpty(missing, "Sade temasında olmayan anahtarlar: " + string.Join(", ", missing));
        }

        [Test]
        public void Fonts_FallbackAndWeights()
        {
            var t = DeskTheme.Active;
            foreach (var f in new[] { t.cpRegular, t.cpBold, t.lfRegular, t.lfSemiBold, t.lfExtraBold, t.kalamRegular })
            {
                Assert.IsNotNull(f);
                Assert.AreEqual(AtlasPopulationMode.Static, f.atlasPopulationMode, f.name);
                Assert.IsTrue(f.fallbackFontAssetTable.Any(x => x.name.StartsWith("DejaVuSans")), f.name + " DejaVu yedeği");
                foreach (var c in "İıĞğŞşÇçÖöÜü%") Assert.IsTrue(f.characterLookupTable.ContainsKey(c), f.name + " " + c);
            }
            Assert.AreEqual(t.lfBold, t.lfRegular.fontWeightTable[7].regularTypeface, "<b> gerçek Bold asset'e gider");
            Assert.AreEqual(t.cpBold, t.cpRegular.fontWeightTable[7].regularTypeface);
            var dejavu = t.cpRegular.fallbackFontAssetTable.First(x => x.name.StartsWith("DejaVuSans"));
            foreach (var c in "←→↑↓↔✓✗⠿№") Assert.IsTrue(dejavu.characterLookupTable.ContainsKey(c), "DejaVu " + c);
            Assert.IsNotNull(t.styleSheet.GetStyle("num"));
            Assert.IsNotNull(t.styleSheet.GetStyle("hand"));
            // <font="…"> etiketi Resources yolundan bulunur (TMP Settings değişmeden)
            Assert.IsNotNull(Resources.Load<TMP_FontAsset>(TMP_Settings.defaultFontAssetPath + "CP-Bold SDF"));
        }
    }
}
