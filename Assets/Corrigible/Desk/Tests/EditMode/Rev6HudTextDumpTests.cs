using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 · Ek 5 HUD yazı dökümü (Ek5-E13a): bilinen yere konan yazı aynı yerde, aynı aile, ağırlık, punto ve harf aralığıyla okunur;
    /// renkli parça ayrı satırdır; görünmeyen yazı yazılmaz. Kareyle aynı boyda (1920 × 1080) kameralı bir tuvalde, sahne açmadan.
    /// </summary>
    public class Rev6HudTextDumpTests
    {
        GameObject cameraObject, canvasObject;
        RenderTexture target;

        [SetUp]
        public void SetUp()
        {
            target = new RenderTexture(1920, 1080, 24);
            cameraObject = new GameObject("dump camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.targetTexture = target;
            canvasObject = new GameObject("dump canvas", typeof(Canvas));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            Canvas.ForceUpdateCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvasObject);
            Object.DestroyImmediate(cameraObject);
            target.Release();
            Object.DestroyImmediate(target);
        }

        /// <summary>Sol kenarı x'te, tabanı baseline'da duran tek satırlık yazı (sol üst köken).</summary>
        TMP_Text Write(string name, string text, float x, float baseline, DeskFont font, float size, float spacing, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvasObject.transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = DeskTheme.Active.Font(font); t.fontSize = size; t.characterSpacing = spacing / size * 100f; t.color = colour;
            t.alignment = TextAlignmentOptions.BaselineLeft; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f); r.sizeDelta = new Vector2(400, 60); r.anchoredPosition = new Vector2(x, -baseline);
            t.text = text; t.ForceMeshUpdate();
            return t;
        }

        Rev6HudTextDump.Run[] Scan()
        {
            Canvas.ForceUpdateCanvases();
            return Rev6HudTextDump.Scan().Where(r => r.Canvas == "dump canvas").ToArray();
        }

        [Test]
        public void Run_GivesPlaceFaceSizeAndSpacing()
        {
            Write("title", "ROBOT SIRASI", 120, 240, DeskFont.PlexMonoSemiBold, 20, 2, new Color32(0xF5, 0x4A, 0x3A, 255));
            Write("body", "Bir kare yürür.", 300, 500, DeskFont.LfRegular, 18, 0, Color.white);
            var runs = Scan();
            Assert.AreEqual(2, runs.Length);
            var title = runs.Single(r => r.Text == "ROBOT SIRASI");
            Assert.AreEqual(120, title.X, 0.1f, "x");
            Assert.AreEqual(240, title.Baseline, 0.1f, "taban");
            Assert.AreEqual("IBM Plex Mono", title.Family);
            Assert.AreEqual(600, title.Weight);
            Assert.AreEqual(20, title.Px, 0.01f, "punto");
            Assert.AreEqual(2, title.Spacing, 0.05f, "harf aralığı");
            Assert.AreEqual("#F54A3A", title.Colour);
            Assert.IsFalse(title.Overflow);
            var body = runs.Single(r => r.Text == "Bir kare yürür.");
            Assert.AreEqual("Libre Franklin", body.Family);
            Assert.AreEqual(400, body.Weight);
            Assert.AreEqual(0, body.Spacing, 0.05f);
        }

        [Test]
        public void ColouredPart_IsItsOwnRun_AndHiddenTextIsNotListed()
        {
            Write("mixed", "Hasar <color=#FF5A48>2</color>", 100, 100, DeskFont.PlexMonoRegular, 16, 0, Color.white);
            Write("off", "KAPALI", 100, 200, DeskFont.PlexMonoRegular, 16, 0, Color.white).gameObject.SetActive(false);
            Write("clear", "SAYDAM", 100, 300, DeskFont.PlexMonoRegular, 16, 0, new Color(1, 1, 1, 1)).canvasRenderer.SetAlpha(0);
            var runs = Scan();
            CollectionAssert.AreEqual(new[] { "Hasar", "2" }, runs.Select(r => r.Text).ToArray());
            Assert.AreEqual("#FF5A48", runs[1].Colour);
            Assert.Greater(runs[1].X, runs[0].X + runs[0].Width);
        }

        [Test]
        public void Json_IsTheToolsFormat()
        {
            Write("quoted", "\"E4\" SEÇİLDİ", 64, 80, DeskFont.PlexMonoSemiBold, 16, 1, Color.white);
            string json = Rev6HudTextDump.Json("R01", Scan());
            StringAssert.StartsWith("{\"kare\":\"R01\",\"kagitlar\":[", json);
            StringAssert.Contains("\"metin\":\"\\\"E4\\\" SEÇİLDİ\"", json);
            foreach (var field in new[] { "solX", "taban", "font", "aile", "agirlik", "px", "harfAraligiPx", "renk" }) StringAssert.Contains("\"" + field + "\":", json);
            StringAssert.IsMatch("\"solX\":6[34]\\.\\d\\d", json);
            Assert.AreEqual(Regex.Matches(json, "[{]").Count, Regex.Matches(json, "[}]").Count, "ayraçlar");
        }
    }
}
