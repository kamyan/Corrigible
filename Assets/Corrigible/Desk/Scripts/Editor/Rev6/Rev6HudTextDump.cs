using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 · Ek 5 HUD yazı dökümü (plan §0.3 "Yazılar", Ek5-E13a): açık sahnelerdeki ekran tuvallerinin görünen her TMP yazısı → sol x,
    /// taban, aile, ağırlık, punto, harf aralığı, renk (1920 × 1080 kare pikseli, sol üst köken). Görüntüden okumaz: değerler
    /// <c>TMP_TextInfo</c>'dan, yani ekrana basılan yerden gelir; üstteki ve kameralı ekran tuvalleri okunur, dünyadaki tuvaller okunmaz. Çıktı <c>Tools/ek4/yazi_olc.py</c>'nin satır biçimidir
    /// (<c>--karsilastir</c>); tuval başına bir "kâğıt". Bir satır, biçimi değişen yerden (renkli ya da kalın parça) bölünür: tasarımın
    /// çizimi de her parçayı ayrı basar. Kare zinciri kareyle aynı anda yazar (<see cref="Rev3CaptureSet"/>, <c>&lt;kart&gt;_yazi.json</c>).
    /// </summary>
    public static class Rev6HudTextDump
    {
        /// <summary>Aynı satırda, aynı biçimle yan yana basılan harfler.</summary>
        public struct Run
        {
            public string Canvas, Path, Text, Family, Material, Colour;
            public int Weight;
            public float X, Baseline, Width, Px, Spacing, Alpha, Turn;
            public bool Overflow;
        }

        /// <summary>Açık sahnelerdeki ekran tuvallerinin (üstte ya da kameralı) görünen yazıları (tuval sırası, sonra hiyerarşi sırası).</summary>
        public static List<Run> Scan()
        {
            var runs = new List<Run>();
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.enabled && (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera != null))
                .OrderBy(c => c.sortingOrder).ThenBy(c => c.name, System.StringComparer.Ordinal);
            foreach (var canvas in canvases)
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(false))
                    runs.AddRange(RunsOf(text, canvas));
            return runs;
        }

        static IEnumerable<Run> RunsOf(TMP_Text text, Canvas canvas)
        {
            var info = text.textInfo;
            if (!text.enabled || info == null || string.IsNullOrEmpty(text.text)) yield break;
            float alpha = text.canvasRenderer.GetAlpha() * text.canvasRenderer.GetInheritedAlpha();
            if (alpha <= 0.004f || text.canvasRenderer.cull) yield break;

            for (int i = 0; i < info.characterCount;)
            {
                var first = info.characterInfo[i];
                if (!first.isVisible) { i++; continue; }
                int last = i;
                for (int j = i + 1; j < info.characterCount; j++)
                {
                    var c = info.characterInfo[j];
                    if (c.lineNumber != first.lineNumber) break;
                    if (!c.isVisible) continue;
                    if (!SameStyle(c, first)) break;
                    last = j;
                }
                yield return RunOf(text, canvas, i, last, alpha);
                i = last + 1;
            }
        }

        /// <summary>Yedek fonttan gelen harf (→) satırı bölmez: aile ve ağırlık ilk harften okunur.</summary>
        static bool SameStyle(TMP_CharacterInfo a, TMP_CharacterInfo b) =>
            Mathf.Approximately(a.pointSize, b.pointSize) && a.color.Equals(b.color) && a.style == b.style;

        static Run RunOf(TMP_Text text, Canvas canvas, int from, int to, float alpha)
        {
            var info = text.textInfo.characterInfo;
            var c = info[from];
            var start = Frame(text, canvas, new Vector3(c.origin, c.baseLine));
            var stop = Frame(text, canvas, new Vector3(info[to].xAdvance, c.baseLine));
            float scale = text.transform.lossyScale.x / canvas.transform.lossyScale.x * canvas.scaleFactor * 1920f / Mathf.Max(1f, canvas.pixelRect.width);
            var face = c.fontAsset.faceInfo;
            var sb = new StringBuilder();
            for (int i = from; i <= to; i++) sb.Append(info[i].character);
            Color32 colour = c.color;
            return new Run
            {
                Canvas = canvas.name, Path = PathOf(text.transform, canvas.transform), Text = sb.ToString(),
                Family = face.familyName, Weight = WeightOf(face.styleName), Material = text.fontSharedMaterial != null ? text.fontSharedMaterial.name : "",
                X = start.x, Baseline = start.y, Width = (stop - start).magnitude,
                Px = c.pointSize * scale, Spacing = SpacingOf(info, from, to) * scale,
                Colour = "#" + ColorUtility.ToHtmlStringRGB(colour), Alpha = alpha * colour.a / 255f,
                Turn = Mathf.Atan2(stop.y - start.y, stop.x - start.x), Overflow = text.isTextOverflowing,
            };
        }

        /// <summary>Harfler arasına eklenen boşluk (px, yazının kendi ölçeğinde): iki kalem yeri arası eksi harfin kendi ilerlemesi; ortanca.
        /// Tek harfte 0.</summary>
        static float SpacingOf(TMP_CharacterInfo[] info, int from, int to)
        {
            var gaps = new List<float>();
            for (int i = from; i < to; i++)
            {
                var glyph = info[i].textElement?.glyph;
                if (glyph == null || info[i].fontAsset == null) continue;
                var face = info[i].fontAsset.faceInfo;
                float own = glyph.metrics.horizontalAdvance * info[i].pointSize / face.pointSize * face.scale;
                gaps.Add(info[i + 1].origin - info[i].origin - own);
            }
            if (gaps.Count == 0) return 0f;
            gaps.Sort();
            return gaps[gaps.Count / 2];
        }

        static Vector2 Frame(TMP_Text text, Canvas canvas, Vector3 local)
        {
            var area = canvas.pixelRect;
            // Kameralı tuvalde dünya noktası kameranın pikseline çevrilir; üstteki tuvalde dünya zaten piksel
            var p = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceCamera ? canvas.worldCamera : null, text.transform.TransformPoint(local));
            return new Vector2((p.x - area.x) / Mathf.Max(1f, area.width) * 1920f, (1f - (p.y - area.y) / Mathf.Max(1f, area.height)) * 1080f);
        }

        static int WeightOf(string style)
        {
            switch (style)
            {
                case "Medium": return 500;
                case "SemiBold": return 600;
                case "Bold": return 700;
                case "ExtraBold": return 800;
                default: return 400;
            }
        }

        static string PathOf(Transform t, Transform root)
        {
            var names = new List<string>();
            for (; t != null && t != root; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }

        /// <summary><c>yazi_olc.py</c>'nin biçimi; fazladan alanlar (yol, en, alfa, malzeme, dönüş, taşma) araç tarafından okunmaz.</summary>
        public static string Json(string frame, IEnumerable<Run> runs)
        {
            var sb = new StringBuilder("{\"kare\":" + Quote(frame) + ",\"kagitlar\":[");
            bool firstPaper = true;
            foreach (var paper in runs.GroupBy(r => r.Canvas))
            {
                sb.Append(firstPaper ? "\n" : ",\n").Append(" {\"ad\":").Append(Quote(paper.Key)).Append(",\"satirlar\":[");
                firstPaper = false;
                bool first = true;
                foreach (var r in paper)
                {
                    sb.Append(first ? "\n" : ",\n").Append("  {\"metin\":").Append(Quote(r.Text)).Append(",\"solX\":").Append(F(r.X)).Append(",\"taban\":").Append(F(r.Baseline))
                        .Append(",\"genislik\":").Append(F(r.Width)).Append(",\"font\":{\"aile\":").Append(Quote(r.Family)).Append(",\"agirlik\":").Append(r.Weight)
                        .Append(",\"px\":").Append(F(r.Px)).Append("},\"harfAraligiPx\":").Append(F(r.Spacing)).Append(",\"renk\":").Append(Quote(r.Colour))
                        .Append(",\"alfa\":").Append(F(r.Alpha)).Append(",\"donus\":").Append(r.Turn.ToString("0.0000", CultureInfo.InvariantCulture))
                        .Append(",\"tasma\":").Append(r.Overflow ? "true" : "false").Append(",\"malzeme\":").Append(Quote(r.Material)).Append(",\"yol\":").Append(Quote(r.Path)).Append("}");
                    first = false;
                }
                sb.Append("]}");
            }
            return sb.Append("\n]}\n").ToString();
        }

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        static string Quote(string s) =>
            "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ") + "\"";
    }
}
