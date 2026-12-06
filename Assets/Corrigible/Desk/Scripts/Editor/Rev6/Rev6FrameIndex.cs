using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6/Kareler'in HTML dizini (<c>Docs/UI_Rev6/uygulama_kareleri/index.html</c>): kart dizinindeki her kart için hedef kare ile
    /// uygulama karesi yan yana. Hedef yolu ve uzantısı kart dizininden okunur (<c>../uygulama/SonSalter_Rev6_Unity/</c> + gorsel); uygulama
    /// karesi aynı taban adla (<see cref="Rev6CardMap.AppNames"/>) klasörde aranır. Sütunlar: kart · başlık · hedef · uygulama · durum ·
    /// kaynak adım · okunurluk ihlali. Düz HTML, dış kitaplık yok, görüntüler <c>loading=lazy</c>. Saf: dosya sistemi <see cref="Write"/>'ta.
    /// </summary>
    public static class Rev6FrameIndex
    {
        /// <summary>index.html'den paket köküne göreli yol.</summary>
        public const string TargetPrefix = "../uygulama/SonSalter_Rev6_Unity/";
        /// <summary>Uygulama karesinin uzantıları (arama sırası).</summary>
        public static readonly string[] Extensions = { ".png", ".jpg" };

        /// <summary>Uygulama karesi: dosya adı (index'e göreli) ve kaynağı (manifest satırı).</summary>
        public struct AppFrame
        {
            public string File, Source;
        }

        /// <summary>
        /// HTML'i kurar. <paramref name="frames"/>: taban ad (uzantısız; “K1”, “3b/K1”) → kare. <paramref name="violations"/>: kart → canlı
        /// okunurluk ihlali sayısı (yoksa boş).
        /// </summary>
        public static string Build(IList<Rev6CardMap.Card> cards, IDictionary<string, AppFrame> frames, Func<string, Rev6CardMap.Source> sourceOf,
            Func<string, int?> violations, DateTime when)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!doctype html>");
            sb.AppendLine("<html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.AppendLine("<title>Rev6 uygulama kareleri</title>");
            sb.AppendLine("<style>body{font:14px/1.4 system-ui,sans-serif;margin:16px;background:#1d1d1d;color:#e8e4da}table{border-collapse:collapse;width:100%}" +
                          "th,td{border:1px solid #444;padding:6px;vertical-align:top}th{background:#2a2a2a;position:sticky;top:0}img{width:420px;max-width:100%;height:auto;display:block}" +
                          ".yok{color:#d9a441}.var{color:#8fc98f}.bilesen{color:#9fb6d9}.fail{color:#e0675c}td.k{white-space:nowrap;font-weight:600}</style></head><body>");
            int shot = cards.Count(c => Rev6CardMap.AppNames(c).Any(n => frames.ContainsKey(n)));
            sb.AppendLine($"<h1>Rev6 · uygulama kareleri</h1><p>{when:yyyy-MM-dd HH:mm} · {cards.Count} kart · {shot} kartın uygulama karesi var · hedef kareler: <code>{TargetPrefix}</code></p>");
            sb.AppendLine("<table><thead><tr><th>kart</th><th>başlık</th><th>hedef</th><th>uygulama</th><th>durum</th><th>kaynak adım</th><th>okunurluk ihlali</th></tr></thead><tbody>");
            foreach (var card in cards)
            {
                var source = sourceOf(card.Id);
                var names = Rev6CardMap.AppNames(card);
                for (int i = 0; i < Math.Max(1, card.Images.Length); i++)
                {
                    string target = i < card.Images.Length ? card.Images[i] : null;
                    string name = names[Math.Min(i, names.Length - 1)];
                    frames.TryGetValue(name, out var app);
                    bool has = !string.IsNullOrEmpty(app.File);
                    bool only3d = false;
                    if (!has && frames.TryGetValue("3b/" + name, out var room) && !string.IsNullOrEmpty(room.File)) { app = room; has = true; only3d = true; }
                    string status, cls;
                    if (has && app.Source != null && app.Source.StartsWith("FAIL")) { status = app.Source; cls = "fail"; }
                    else if (has) { status = only3d ? "yalnız 3B (Edit, Overlay'siz)" : "çekildi" + (string.IsNullOrEmpty(app.Source) ? "" : " · " + app.Source); cls = "var"; }
                    else { status = Rev6CardMap.PendingText(source); cls = source != null && source.Kind == Rev6CardMap.Kind.Component ? "bilesen" : "yok"; }
                    int? v = violations?.Invoke(card.Id);
                    sb.Append("<tr>");
                    sb.Append("<td class=\"k\">").Append(H(i == 0 ? card.Id : card.Id + " · " + (i + 1))).Append("</td>");
                    sb.Append("<td>").Append(H(card.Title)).Append("</td>");
                    sb.Append("<td>").Append(target != null ? Img(TargetPrefix + target) : "").Append("</td>");
                    sb.Append("<td>").Append(has ? Img(app.File) : "").Append("</td>");
                    sb.Append("<td class=\"").Append(cls).Append("\">").Append(H(status));
                    if (!string.IsNullOrEmpty(source?.Note)) sb.Append("<br><small>").Append(H(source.Note)).Append("</small>");
                    sb.Append("</td>");
                    sb.Append("<td>").Append(H(Rev6CardMap.SourceText(source))).Append("</td>");
                    sb.Append("<td>").Append(v.HasValue ? v.Value.ToString() : "").Append("</td>");
                    sb.AppendLine("</tr>");
                }
            }
            sb.AppendLine("</tbody></table></body></html>");
            return sb.ToString();
        }

        static string Img(string src) => "<a href=\"" + H(src) + "\"><img loading=\"lazy\" src=\"" + H(src) + "\" alt=\"\"></a>";

        /// <summary>Asgari HTML kaçışı (&amp; &lt; &gt; " '); Türkçe harfler UTF-8 kalır (WebUtility 160–255 aralığını sayısal varlığa çevirirdi).</summary>
        public static string H(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>Klasördeki uygulama kareleri (kök ve “3b/”): taban ad → dosya; kaynaklar <paramref name="manifest"/>'ten (ad TAB kaynak).</summary>
        public static Dictionary<string, AppFrame> Scan(string dir, string manifest)
        {
            var sources = new Dictionary<string, string>();
            if (File.Exists(manifest))
                foreach (var line in File.ReadAllLines(manifest))
                {
                    int tab = line.IndexOf('\t');
                    if (tab > 0) sources[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            var frames = new Dictionary<string, AppFrame>();
            foreach (var sub in new[] { "", "3b/" })
            {
                string d = Path.Combine(dir, sub);
                if (!Directory.Exists(d)) continue;
                foreach (var file in Directory.GetFiles(d).OrderBy(f => Array.IndexOf(Extensions, Path.GetExtension(f).ToLowerInvariant())))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (!Extensions.Contains(ext)) continue;
                    string key = sub + Path.GetFileNameWithoutExtension(file);
                    if (frames.ContainsKey(key)) continue;
                    string rel = sub + Path.GetFileName(file);
                    sources.TryGetValue(key, out var src);
                    frames[key] = new AppFrame { File = rel, Source = src };
                }
            }
            return frames;
        }

        /// <summary>Dizini yazar: kart dizini + klasörün kareleri + canlı okunurluk ihlalleri (okunurluk_canli.json, varsa).</summary>
        public static string Write(string dir, string manifest, string livePath)
        {
            var cards = Rev6CardMap.LoadCards();
            var frames = Scan(dir, manifest);
            var counts = ViolationCounts(livePath);
            string html = Build(cards, frames, Rev6CardMap.For, card => counts.TryGetValue(card, out var n) ? n : (int?)null, DateTime.Now);
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "index.html");
            File.WriteAllText(path, html);
            return $"{cards.Count} kart · {frames.Count} kare · {path}";
        }

        /// <summary>okunurluk_canli.json → kart → ihlal sayısı.</summary>
        public static Dictionary<string, int> ViolationCounts(string livePath)
        {
            var counts = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(livePath) || !File.Exists(livePath)) return counts;
            try
            {
                foreach (var row in Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText(livePath)).OfType<Newtonsoft.Json.Linq.JObject>())
                {
                    string card = (string)row["kare"];
                    if (string.IsNullOrEmpty(card)) continue;
                    counts.TryGetValue(card, out int n);
                    counts[card] = n + ((bool?)row["ihlal"] == true ? 1 : 0);
                }
            }
            catch (Newtonsoft.Json.JsonException) { }
            return counts;
        }
    }
}
