using System;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E2b (Ek5-S115) · çelik HUD'un yazı malzemesi (<see cref="SteelTextInk"/>): koyu zemindeki açık yazı fontun ince malzemesinde, koyu yazı
    /// fontun kendi malzemesinde; değerler raid_tokens <c>hud.ek5.text</c>'ten, fontların kendi malzemesi aynı. Sahnesiz.
    /// </summary>
    public class SteelTextInkTests
    {
        const string Key = "hud.ek5.text.", Materials = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_hud_yazi_", LabelPrefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidScreenLabel.prefab";

        static readonly DeskFont[] HudFonts = { DeskFont.PlexMonoRegular, DeskFont.PlexMonoMedium, DeskFont.PlexMonoSemiBold, DeskFont.LfRegular, DeskFont.LfSemiBold, DeskFont.LfBold,
            DeskFont.LfMedium, DeskFont.LfExtraBold, DeskFont.PlexMonoBold };

        static SteelTextInk Ink => RaidTheme.Active.steelText;
        static Color Hex(string hex) { Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + hex, out var c)); return c; }

        /// <summary>Açık malzeme fontun kendi malzemesinin kopyasıdır, yalnız kalınlığı token'dan; dokusu fontun atlası (değilse TMP sessizce fontun malzemesine döner).</summary>
        [TestCaseSource(nameof(HudFonts))]
        public void LightMaterial_IsTheFontsOwn_WithTheTokensWeight(DeskFont kind)
        {
            var font = DeskTheme.Active.Font(kind); var light = Ink.For(font, Color.white); var own = font.material;
            Assert.AreEqual(Materials + kind + ".mat", AssetDatabase.GetAssetPath(light));
            Assert.AreEqual(RaidTheme.Active.Number(Key + "weightNormal." + kind), light.GetFloat(ShaderUtilities.ID_WeightNormal), 1e-5f, "kalınlık hud.ek5.text'ten");
            Assert.AreEqual(.4f, own.GetFloat(ShaderUtilities.ID_WeightNormal), 1e-5f, "fontun kendi malzemesi (oda ve menü) aynı");
            Assert.AreSame(font.atlasTexture, light.GetTexture(ShaderUtilities.ID_MainTex), "atlas"); Assert.AreSame(own.shader, light.shader);
            CollectionAssert.AreEqual(own.shaderKeywords, light.shaderKeywords);
            for (int i = 0; i < own.shader.GetPropertyCount(); i++)
            {
                var name = own.shader.GetPropertyName(i);
                // Oranlar (_ScaleRatio) da karşılaştırılır: fontun dosyasında hesaplanmamış 1 dururken onu ilk çizen Play dosyayı kendiliğinden değiştirir
                if (name == "_WeightNormal") continue;
                switch (own.shader.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Float: case UnityEngine.Rendering.ShaderPropertyType.Range: Assert.AreEqual(own.GetFloat(name), light.GetFloat(name), 1e-5f, name); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color: Assert.AreEqual(own.GetColor(name), light.GetColor(name), name); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector: Assert.AreEqual(own.GetVector(name), light.GetVector(name), name); break;
                }
            }
        }

        /// <summary>Token'daki fontlar HUD'un fontlarıdır; varlığın eşiği token'la aynı.</summary>
        [Test]
        public void Tokens_MatchTheAsset()
        {
            var theme = ScriptableObject.CreateInstance<RaidTheme>();
            try
            {
                SadeThemeSetup.FillRaid(theme, File.ReadAllText(SadeThemeSetup.RaidTokensPath));
                CollectionAssert.AreEquivalent(HudFonts.Select(f => f.ToString()), theme.numbers.Where(n => n.key.StartsWith(Key + "weightNormal.")).Select(n => n.key.Substring((Key + "weightNormal.").Length)));
                foreach (var n in theme.numbers.Where(n => n.key.StartsWith(Key))) Assert.AreEqual(n.value, RaidTheme.Active.Number(n.key, float.NaN), 1e-6f, "RaidTheme.asset › " + n.key);
                var so = new SerializedObject(Ink);
                Assert.AreEqual(theme.Number(Key + "lightFromLuminance"), so.FindProperty("lightFromLuminance").floatValue, 1e-6f); Assert.AreEqual(HudFonts.Length, so.FindProperty("fonts").arraySize);
            }
            finally { Object.DestroyImmediate(theme); }
        }

        /// <summary>Tasarımın koyu yüzeydeki bütün yazı renkleri açık; sarı, yeşil, kırmızı ve açık zemindeki mürekkepleri koyu (raid_tokens › <c>hud.ek5</c>, <c>labels.ek5</c>).</summary>
        [Test]
        public void TheColourDecides()
        {
            var font = DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold); var light = Ink.For(font, Color.white);
            Assert.AreNotSame(font.material, light);
            foreach (var hex in new[] { "E9EDEB", "AEB8BC", "8A959A", "5D676C", "3DD68C", "EF4B3C", "F0A830", "5AA2F0", "8CC2FF", "6FA6FF", "F5D646", "E3AE74", "FFFFFF", "F3EBE1", "D9D3C8", "A9B3B2", "6B7473", "87E7AB", "FF5C4A", "FF7A69", "FF8573" }) Assert.AreSame(light, Ink.For(font, Hex(hex)), "#" + hex + " açık");
            foreach (var hex in new[] { "14181A", "06271A", "17150A", "1A0705" }) Assert.AreSame(font.material, Ink.For(font, Hex(hex)), "#" + hex + " koyu");
            var faded = Hex("E9EDEB"); faded.a = .3f; Assert.AreSame(light, Ink.For(font, faded), "saydamlık kararı değiştirmez");
            var other = DeskTheme.Active.Font(DeskFont.KalamBold); Assert.AreSame(other.material, Ink.For(other, Color.white), "HUD'da olmayan font kendi malzemesinde");
            Assert.IsNull(Ink.For(null, Color.white));
        }

        /// <summary>Paint rengi ve malzemeyi birlikte verir (SIRA düğmesinin rakamı basılıyken koyulaşır); yazı yeniden kurulunca malzeme kalır.</summary>
        [Test]
        public void Paint_SwitchesTheMaterialWithTheColour()
        {
            var canvas = new GameObject("Yazı tuvali", typeof(Canvas));
            try
            {
                var go = new GameObject("Yazı", typeof(RectTransform)); go.transform.SetParent(canvas.transform, false);
                var text = go.AddComponent<TextMeshProUGUI>(); var plex = DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold); text.font = plex; text.text = "1";
                void Painted(string hex, Material want) { Ink.Paint(text, Hex(hex)); text.ForceMeshUpdate(); Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(text.color)); Assert.AreSame(want, text.fontSharedMaterial, "#" + hex); Assert.AreSame(want, text.materialForRendering); }
                var light = Ink.For(plex, Color.white);
                Painted("FFFFFF", light); Painted("14181A", plex.material); Painted("EF4B3C", light);
                text.text = "MAKİNELER 12/35"; text.fontSize = 22; text.ForceMeshUpdate(); Assert.AreSame(light, text.fontSharedMaterial, "yazı ve punto değişince");
                var lf = DeskTheme.Active.Font(DeskFont.LfBold); text.font = lf; Assert.AreSame(lf.material, text.fontSharedMaterial, "font değişince TMP fontun malzemesine döner");
                Painted("EF4B3C", Ink.For(lf, Color.white));
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        /// <summary>
        /// Tahta etiketi (Corrigible.Game, temayı görmez) aynı kararda: her görünüşünde yazının malzemesi temanın o renge verdiği malzemedir; rehber
        /// sekmesinin koyu yazısı fontun kendi malzemesinde kalır.
        /// </summary>
        [Test]
        public void BoardLabels_FollowTheSameRule()
        {
            var canvas = new GameObject("Etiket tuvali", typeof(Canvas)).GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var camera = new GameObject("Etiket kamerası").AddComponent<Camera>();
            try
            {
                var label = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(LabelPrefab), canvas.transform); label.Configure(camera, canvas, label.Style.font, 14);
                var text = (TMP_Text)new SerializedObject(label).FindProperty("caption").objectReferenceValue;
                Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), label.Style.font); Assert.AreSame(Ink.For(label.Style.font, Color.white), label.Style.lightText, "prefab › steel.lightText temanın malzemesi");
                void Check(string what, bool light)
                {
                    label.Refresh(Vector3.zero); Assert.IsTrue(text.gameObject.activeSelf, what);
                    Assert.AreSame(Ink.For(text.font, text.color), text.fontSharedMaterial, what + " #" + ColorUtility.ToHtmlStringRGB(text.color)); Assert.AreEqual(light, text.fontSharedMaterial == label.Style.lightText || text.fontSharedMaterial == label.Style.boldLightText, what);
                }
                foreach (RaidScreenLabel.Kind kind in Enum.GetValues(typeof(RaidScreenLabel.Kind))) { label.ShowBuilding("SUNUCU", kind); Check("yer " + kind, true); }
                foreach (RaidScreenLabel.Order order in Enum.GetValues(typeof(RaidScreenLabel.Order))) { label.ShowOrder("2", order); Check("sıra " + order, order == RaidScreenLabel.Order.Done); }
                label.ShowGuideTab("ÜSTÜNE GEL"); Check("rehber sekmesi", false);
                label.ShowPawn(2, 4, note: "3 TUR"); Check("aygıtın kalan turu", true); label.ShowDamage("−1"); Check("hasar", true);
                label.ShowGuideTab("ÜSTÜNE GEL"); Check("yeniden rehber sekmesi", false);
                label.ShowText("GELDİ", Color.black, Color.black, 14); Check("düz yazı (koyu mürekkep çelikte açılır)", true);
            }
            finally { Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject); }
        }
    }
}
