using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Corrigible.EditorTools;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// "Rev6/Okunurluk" (PROMPT §7 Aşama 1 madde 3): 1920×1080'de, okunduğu pozda, görünen TMP metinlerinin ekrandaki puntosunu Rev6
    /// eşikleriyle (<see cref="Rev6TextRoles"/>: gövde 18, ikincil 14, kart adı 18, kart değeri 14, Kalam 15) karşılaştırır ve eşik
    /// altındakileri listeler. <b>Yalnız raporlar</b>: Revizyon 3 kapısı (<see cref="SiginakTextScan"/>, 14 px; SiginakTextScanTests)
    /// değişmez, kırmızı test üretmez; düzeltmeler sonraki aşamalarda.
    /// <list type="bullet">
    /// <item><b>Statik</b> (Edit modda): üç sahneyi (açık değilse eklemeli açıp kaydetmeden kapatarak) SiginakTextScan'in public
    /// tarayıcılarıyla ölçer: oda (<c>Scan</c>; dünya metni rig pozlarının kameralarıyla izdüşülür), vardiya kapanışı, kart yüzleri,
    /// tarif defteri ve kabul kâğıtları (TR ve EN), baskın Overlay'i (<c>ScanRaid</c>) ve menü çapaları (<c>ScanEntrance</c>). Ölçüm
    /// sahne açıkken çözülen TMP'ye göre sınıflanır; çözülemeyen satır (geçici kart, prefab) bileşenin Rev3 eşiğiyle sınıflanır.</item>
    /// <item><b>Canlı</b> (Play): <see cref="Rev6Captures.CaptureNow"/> her karede <c>SiginakTextScan.ScanLiveAll</c>'u <c>rev6:&lt;kart&gt;</c>
    /// etiketiyle çağırır ve <see cref="RecordLiveFeatures"/> ile rol girdilerini yazar; rapor bu satırları birleştirir. Rev3 kanıt dosyası
    /// (<see cref="SiginakTextScan.LiveAllPath"/>) yazılmaz: ara satırlar Temp'ten okunur, Rev6 çıktısı <see cref="DefaultLivePath"/>'e gider.</item>
    /// <item><b>Çıktı:</b> <see cref="DefaultReportPath"/> (parametreli): üst bilgi ve eşikler, sahne × dil × rol özeti, İHLALLER (eksiğe göre
    /// sıralı), GEREKÇELİ İSTİSNALAR, BELİRSİZ ROLLER, eşiğe en yakın 20 satır.</item>
    /// </list>
    /// Kullanım: <c>Rev6Legibility.Start()</c> (adım adım, eval hemen döner; durum <see cref="StatusPath"/>), ya da menü.
    /// </summary>
    public static class Rev6Legibility
    {
        public const string DefaultReportPath = DocsPaths.Root + "/UI_Rev6/rapor/okunurluk.md";
        public const string DefaultLivePath = DocsPaths.Root + "/UI_Rev6/rapor/okunurluk_canli.json";
        public const string StatusPath = "Temp/rev6_okunurluk.txt";
        /// <summary>Canlı karelerin rol girdileri (<see cref="RecordLiveFeatures"/>); ölçüm satırları SiginakTextScan'in ara dosyasında.</summary>
        public const string LiveFeaturesPath = "Temp/rev6_okunurluk_roller.jsonl";
        /// <summary>Rev6 canlı satırlarının etiket öneki (Rev3 koşularının satırlarından ayrılır).</summary>
        public const string LiveTagPrefix = "rev6:";

        /// <summary>Raporun bir satırı.</summary>
        public sealed class Row
        {
            public string Scene, Lang, Pose, Path, Text, Kind = "statik";
            public float Px;
            public Rev6TextRoles.Result Role;
            /// <summary>Rev3 taramasının gerekçeli istisnası (varsa).</summary>
            public string Exception;
            /// <summary>Eşikten bağımsız sorun ya da bayrak (taşma, otomatik punto, .notdef, EN'de Türkçe).</summary>
            public string Flag;
            public float Minimum => Role.Minimum;
            public bool Small => Px > 0 && Px < Minimum;
            public bool Violation => Small && string.IsNullOrEmpty(Exception);
        }

        static Rev6StepRunner current;

        [MenuItem("Corrigible/Rev6/Okunurluk")]
        static void Menu() => Debug.Log("[Rev6] " + Start());

        /// <summary>Adım adım koşu (eval hemen döner). Play açıksa statik tarama atlanır, yalnız canlı satırlar birleşir.</summary>
        public static string Start(string reportPath = null, string livePath = null)
        {
            if (current != null && current.Running) return "koşu sürüyor · " + StatusPath;
            if (Protected(reportPath, livePath) is string refusal) return refusal;
            current = Build(reportPath ?? DefaultReportPath, livePath ?? DefaultLivePath);
            return current.Start();
        }

        /// <summary>Aynı işi tek seferde (uzun zaman aşımlı eval ya da menü).</summary>
        public static string RunNow(string reportPath = null, string livePath = null) =>
            Protected(reportPath, livePath) ?? Build(reportPath ?? DefaultReportPath, livePath ?? DefaultLivePath).RunAll();

        /// <summary>Çıktı yolu korunuyorsa <see cref="Rev6Paths.Guard"/>'ın ret metni: Rev3 kanıtı (SiginakTextScan.LiveAllPath ve ReportPath
        /// ezilmez) ya da Ek 4 / Ek 5 tasarım paketi.</summary>
        static string Protected(string reportPath, string livePath)
        {
            try { foreach (var p in new[] { reportPath ?? DefaultReportPath, livePath ?? DefaultLivePath }) Rev6Paths.Guard(p); }
            catch (InvalidOperationException e) { return e.Message; }
            return null;
        }

        public static string Status() => Rev6StepRunner.ReadStatus(StatusPath);

        public static string Stop() => current != null ? current.Stop() : "koşu yok";

        // ---------------------------------------------------------------- statik tarama

        sealed class SceneSlot
        {
            public string Path;
            public Scene Scene;
            public bool Opened;
        }

        static Rev6StepRunner Build(string reportPath, string livePath)
        {
            var runner = new Rev6StepRunner("Rev6/Okunurluk", StatusPath);
            var rows = new List<Row>();
            var slots = new List<SceneSlot>();
            bool staticScan = !EditorApplication.isPlayingOrWillChangePlaymode;
            if (staticScan)
            {
                var desk = new SceneSlot { Path = SiginakTextScan.DeskScene };
                var raid = new SceneSlot { Path = SiginakTextScan.RaidScene };
                var entrance = new SceneSlot { Path = SiginakTextScan.EntranceScene };
                slots.AddRange(new[] { desk, raid, entrance });
                runner.Add("DeskGame aç", () => Open(desk));
                runner.Add("oda (TR)", () => Collect(rows, desk, "DeskGame", "TR", () => SiginakTextScan.Scan(desk.Scene)));
                runner.Add("vardiya kapanışı (EN)", () => Collect(rows, desk, "DeskGame", "EN", () => SiginakTextScan.ScanShiftClose(desk.Scene, true)));
                runner.Add("kart yüzleri (TR)", () => Collect(rows, desk, "DeskGame", "TR", () => SiginakTextScan.ScanBoardCards(desk.Scene, false)));
                runner.Add("kart yüzleri (EN)", () => Collect(rows, desk, "DeskGame", "EN", () => SiginakTextScan.ScanBoardCards(desk.Scene, true)));
                runner.Add("tarif defteri (TR)", () => Collect(rows, desk, "DeskGame", "TR", () => SiginakTextScan.ScanRecipeBook(desk.Scene, false)));
                runner.Add("tarif defteri (EN)", () => Collect(rows, desk, "DeskGame", "EN", () => SiginakTextScan.ScanRecipeBook(desk.Scene, true)));
                runner.Add("kabul kâğıtları (TR)", () => Collect(rows, desk, "DeskGame", "TR", () => SiginakTextScan.ScanAdmissionPapers(desk.Scene, false)));
                runner.Add("kabul kâğıtları (EN)", () => Collect(rows, desk, "DeskGame", "EN", () => SiginakTextScan.ScanAdmissionPapers(desk.Scene, true)));
                runner.Add("DeskGame kapat", () => Close(desk));
                runner.Add("Baskin aç", () => Open(raid));
                runner.Add("baskın Overlay (TR)", () => Collect(rows, raid, "Baskin", "TR", () => SiginakTextScan.ScanRaid(raid.Scene)));
                runner.Add("Baskin kapat", () => Close(raid));
                runner.Add("Giris aç", () => Open(entrance));
                runner.Add("menü çapaları (TR)", () => Collect(rows, entrance, "Giris", "TR", () => SiginakTextScan.ScanEntrance(entrance.Scene)));
                runner.Add("Giris kapat", () => Close(entrance));
            }
            runner.Add("canlı satırlar", () =>
            {
                var live = LiveRows();
                rows.AddRange(live);
                WriteLiveJson(livePath, live);
                return live.Count + " canlı satır" + (live.Count > 0 ? " · " + livePath : " (Rev6/Kareler ile Play'de CaptureNow çağrılmadı)");
            });
            runner.OnFinish(() =>
            {
                // Durdurulan ya da yarıda kalan koşu: açık kalan sahneler kaydetmeden kapanır, rapor yazılmaz (eski rapor ezilmez)
                foreach (var slot in slots) if (slot.Opened) Close(slot);
                if (runner.Stopped) return "durduruldu · rapor yazılmadı";
                string header = staticScan ? "statik (Edit modda üç sahne) + canlı" : "yalnız canlı (Play açıktı, statik tarama atlandı)";
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath) ?? ".");
                File.WriteAllText(reportPath, BuildReport(rows, header, DateTime.Now));
                return $"{rows.Count} metin · {rows.Count(r => r.Violation)} ihlal · {rows.Count(r => r.Small && !r.Violation)} istisna · " +
                       $"{rows.Count(r => r.Role.Unclear)} belirsiz · {reportPath}";
            });
            return runner;
        }

        static string Open(SceneSlot slot)
        {
            slot.Scene = SceneManager.GetSceneByPath(slot.Path);
            slot.Opened = !slot.Scene.isLoaded;
            if (slot.Opened) slot.Scene = EditorSceneManager.OpenScene(slot.Path, OpenSceneMode.Additive);
            return slot.Opened ? "eklemeli açıldı" : "zaten açık";
        }

        static string Close(SceneSlot slot)
        {
            if (!slot.Opened || !slot.Scene.IsValid()) return "açık bırakıldı (kullanıcının sahnesi)";
            EditorSceneManager.CloseScene(slot.Scene, true);
            slot.Opened = false;
            return "kaydetmeden kapatıldı";
        }

        static string Collect(List<Row> rows, SceneSlot slot, string sceneName, string lang, Func<List<SiginakTextScan.Entry>> scan)
        {
            if (!slot.Scene.IsValid() || !slot.Scene.isLoaded) return "sahne açık değil: " + slot.Path;
            var entries = scan();
            foreach (var e in entries)
            {
                var t = Resolve(slot.Scene, e.Path);
                // Bileşen eşiği yalnız ad sınıfında anlamlı (Rev3 tarayıcıları adlara 18, öteki her şeye 14 verir)
                float component = e.Minimum >= Rev6TextRoles.DefaultCardName ? e.Minimum : 0;
                var input = Rev6TextRoles.InputOf(t, e.Path, e.Pixels, component);
                if (t == null)
                {
                    input.Text = e.Text ?? "";
                    // Geçici kart ve kâğıt: rol özellikleri ölçüm anında girdiye yazıldı
                    if (e.HasRole) { input.Unresolved = false; input.FontName = e.Font; input.Wrapping = e.Wrapping; input.LineCount = e.Lines; input.BoxLines = e.BoxLines; }
                }
                rows.Add(new Row
                {
                    Scene = sceneName, Lang = lang, Pose = e.Pose ?? "-", Path = e.Path, Text = e.Text, Px = e.Pixels,
                    Role = Rev6TextRoles.Classify(input), Exception = e.Exception, Flag = e.Problem,
                });
            }
            return entries.Count + " metin";
        }

        /// <summary>SiginakTextScan'in yolundan (kök adı + alt yol) sahnedeki TMP; çözülemezse null (geçici kart, prefab).</summary>
        static TMP_Text Resolve(Scene scene, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                var tr = slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
                if (tr != null && tr.TryGetComponent<TMP_Text>(out var t)) return t;
            }
            return null;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        // ---------------------------------------------------------------- canlı satırlar

        /// <summary>SiginakTextScan'in ara satırıyla aynı alan adları (JsonUtility).</summary>
        [Serializable]
        sealed class LiveRowData
        {
            public string tag, lang, pose, path, text, flag, exception;
            public float px, min;
            public int lines;
            public long block;
        }

        /// <summary>Canlı karenin rol girdisi (<see cref="RecordLiveFeatures"/>).</summary>
        [Serializable]
        sealed class LiveFeature
        {
            public string tag, lang, path, text, font, cls;
            public float componentMin, boxLines;
            public bool wrapping;
            public int lines;
        }

        /// <summary>
        /// Play'de, <c>SiginakTextScan.ScanLiveAll(cam, tag)</c> ile aynı karede: görünen her yazının rol girdisini (font, satır kırma, satır
        /// sayısı, bileşen sınıfı) <see cref="LiveFeaturesPath"/>'e ekler. Rapor bunu ölçüm satırıyla (tag, dil, yol) birleştirir.
        /// </summary>
        public static string RecordLiveFeatures(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "tag gerekli";
            var classes = new Dictionary<TMP_Text, (float min, string cls)>();
            foreach (var face in UnityEngine.Object.FindObjectsByType<CardFace>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                foreach (var f in SiginakTextScan.FieldsOf(face)) if (f.Text != null) classes[f.Text] = (f.Minimum, f.Class);
            foreach (var slip in UnityEngine.Object.FindObjectsByType<HandoverSlipFace>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                foreach (var t in slip.NameTexts) if (t != null) classes[t] = (SiginakTextScan.SlipNameMinimum, "ad");
            foreach (var page in UnityEngine.Object.FindObjectsByType<RecipeBookPage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                foreach (var t in page.NameTexts) if (t != null) classes[t] = (SiginakTextScan.BookNameMinimum, "ad");
            foreach (var card in UnityEngine.Object.FindObjectsByType<CandidateCardFace>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (card.NameText != null) classes[card.NameText] = (SiginakTextScan.AdmissionNameMinimum, "ad");

            string lang = Corrigible.Core.Loc.Lang;
            var sb = new StringBuilder();
            int n = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                var x = Rev6TextRoles.InputOf(t, PathOf(t.transform), 0);
                classes.TryGetValue(t, out var c);
                sb.AppendLine(JsonUtility.ToJson(new LiveFeature
                {
                    tag = tag, lang = lang, path = x.Path, text = x.Text, font = x.FontName, cls = c.cls, componentMin = c.min,
                    boxLines = x.BoxLines, wrapping = x.Wrapping, lines = x.LineCount,
                }));
                n++;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LiveFeaturesPath) ?? ".");
            File.AppendAllText(LiveFeaturesPath, sb.ToString());
            return n + " yazının rol girdisi · " + LiveFeaturesPath;
        }

        /// <summary>Rev6 canlı satırları (<see cref="LiveTagPrefix"/>): aynı (tag, dil) için son blok; rol girdisiyle sınıflanmış.</summary>
        static List<Row> LiveRows()
        {
            var result = new List<Row>();
            if (!File.Exists(SiginakTextScan.LiveAllRowsPath)) return result;
            var raw = File.ReadAllLines(SiginakTextScan.LiveAllRowsPath)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => { try { return JsonUtility.FromJson<LiveRowData>(l); } catch (ArgumentException) { return null; } })
                .Where(r => r != null && r.tag != null && r.tag.StartsWith(LiveTagPrefix) && r.path != "Loc.Missing")
                .ToList();
            var last = raw.GroupBy(r => (r.tag, r.lang)).ToDictionary(g => g.Key, g => g.Max(r => r.block));
            var features = new Dictionary<(string, string, string), LiveFeature>();
            if (File.Exists(LiveFeaturesPath))
                foreach (var l in File.ReadAllLines(LiveFeaturesPath).Where(l => !string.IsNullOrWhiteSpace(l)))
                {
                    LiveFeature f;
                    try { f = JsonUtility.FromJson<LiveFeature>(l); } catch (ArgumentException) { continue; }
                    if (f != null) features[(f.tag, f.lang, f.path)] = f;
                }
            foreach (var r in raw.Where(x => x.block == last[(x.tag, x.lang)]))
            {
                Rev6TextRoles.Input input;
                if (features.TryGetValue((r.tag, r.lang, r.path), out var f))
                    input = new Rev6TextRoles.Input
                    {
                        Path = r.path, Text = f.text ?? r.text, Px = r.px, FontName = string.IsNullOrEmpty(f.font) ? null : f.font,
                        ComponentClass = string.IsNullOrEmpty(f.cls) ? null : f.cls, ComponentMinimum = f.componentMin,
                        Wrapping = f.wrapping, LineCount = f.lines, BoxLines = f.boxLines,
                    };
                else
                    input = new Rev6TextRoles.Input
                    {
                        Path = r.path, Text = r.text, Px = r.px, LineCount = r.lines, Unresolved = true,
                        ComponentMinimum = r.min >= Rev6TextRoles.DefaultCardName ? r.min : 0,
                    };
                result.Add(new Row
                {
                    Scene = r.tag.Substring(LiveTagPrefix.Length), Lang = (r.lang ?? "").ToUpperInvariant(), Pose = r.pose, Path = r.path, Text = r.text,
                    Px = r.px, Role = Rev6TextRoles.Classify(input), Exception = string.IsNullOrEmpty(r.exception) ? null : r.exception,
                    Flag = string.IsNullOrEmpty(r.flag) ? null : r.flag, Kind = "canlı",
                });
            }
            return result;
        }

        static void WriteLiveJson(string path, List<Row> rows)
        {
            if (rows.Count == 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            var sb = new StringBuilder("[\n");
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                sb.Append("  {\"kare\": ").Append(Json(r.Scene)).Append(", \"dil\": ").Append(Json(r.Lang)).Append(", \"poz\": ").Append(Json(r.Pose))
                  .Append(", \"yol\": ").Append(Json(r.Path)).Append(", \"metin\": ").Append(Json(r.Text))
                  .Append(", \"px\": ").Append(r.Px.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append(", \"esik\": ").Append(r.Minimum.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append(", \"rol\": ").Append(Json(Rev6TextRoles.Name(r.Role.Role))).Append(", \"kaynak\": ").Append(Json(r.Role.Source))
                  .Append(", \"ihlal\": ").Append(r.Violation ? "true" : "false")
                  .Append(", \"istisna\": ").Append(Json(r.Exception)).Append(", \"bayrak\": ").Append(Json(r.Flag)).Append('}')
                  .Append(i < rows.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("]\n");
            File.WriteAllText(path, sb.ToString());
        }

        static string Json(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        // ---------------------------------------------------------------- rapor (saf)

        /// <summary>Markdown rapor: üst bilgi, özet, ihlaller, istisnalar, belirsiz roller, eşiğe en yakın 20 satır.</summary>
        public static string BuildReport(List<Row> rows, string source, DateTime when)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Rev6 · Okunurluk raporu");
            sb.AppendLine();
            sb.AppendLine($"- Tarih: {when:yyyy-MM-dd HH:mm} · çözünürlük 1920×1080 · kaynak: {source}");
            sb.AppendLine("- Eşikler (PROMPT §3): " + string.Join(" · ", Rev6TextRoles.Describe(Rev6TextRoles.Minimum)));
            sb.AppendLine("- Rol sırası: tablo → bileşen → font (Kalam) → sezgisel; “belirsiz” satırlar ikincil eşiğiyle sayılır, gövdeyse ihlaldir.");
            sb.AppendLine("- Yalnız rapor: Revizyon 3 kapısı (SiginakTextScan, 14 px) değişmedi; düzeltmeler sonraki aşamalarda.");
            sb.AppendLine("- Statik EN: kart, fiş, defter ve kabul aileleri; öteki EN metinler ve koddan dolan yazılar (sayaç, teleks, harita) canlı kareden ölçülür.");
            sb.AppendLine();

            sb.AppendLine("## Özet");
            sb.AppendLine();
            sb.AppendLine("| sahne / kare | dil | rol | metin | ihlal | istisna |");
            sb.AppendLine("|---|---|---|---:|---:|---:|");
            foreach (var g in rows.GroupBy(r => (r.Scene, r.Lang, role: Rev6TextRoles.Name(r.Role.Role))).OrderBy(k => k.Key.Scene).ThenBy(k => k.Key.Lang).ThenBy(k => k.Key.role))
                sb.AppendLine($"| {g.Key.Scene} | {g.Key.Lang} | {g.Key.role} | {g.Count()} | {g.Count(r => r.Violation)} | {g.Count(r => r.Small && !r.Violation)} |");
            sb.AppendLine($"| **toplam** | | | {rows.Count} | {rows.Count(r => r.Violation)} | {rows.Count(r => r.Small && !r.Violation)} |");
            sb.AppendLine();

            sb.AppendLine("## İhlaller");
            sb.AppendLine();
            var bad = rows.Where(r => r.Violation).ToList();
            if (bad.Count == 0) sb.AppendLine("Yok.");
            foreach (var g in bad.GroupBy(r => (r.Scene, r.Pose, r.Lang)).OrderBy(k => k.Key.Scene).ThenBy(k => k.Key.Pose).ThenBy(k => k.Key.Lang))
            {
                sb.AppendLine($"### {g.Key.Scene} › {g.Key.Pose} › {g.Key.Lang}");
                sb.AppendLine();
                sb.AppendLine("| px / eşik | rol | kaynak | yol | metin | bayrak |");
                sb.AppendLine("|---|---|---|---|---|---|");
                foreach (var r in g.OrderByDescending(x => x.Minimum - x.Px)) sb.AppendLine(Line(r, false));
                sb.AppendLine();
            }

            sb.AppendLine("## Gerekçeli istisnalar");
            sb.AppendLine();
            var excused = rows.Where(r => r.Small && !r.Violation).ToList();
            if (excused.Count == 0) sb.AppendLine("Yok.");
            else
            {
                sb.AppendLine("| px / eşik | rol | sahne › poz › dil | yol | gerekçe |");
                sb.AppendLine("|---|---|---|---|---|");
                foreach (var r in excused.OrderBy(x => x.Scene).ThenBy(x => x.Path))
                    sb.AppendLine($"| {r.Px:0.0} / {r.Minimum:0} | {Rev6TextRoles.Name(r.Role.Role)} | {r.Scene} › {r.Pose} › {r.Lang} | `{Cell(r.Path)}` | {Cell(r.Exception)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## Belirsiz roller");
            sb.AppendLine();
            var unclear = rows.Where(r => r.Role.Unclear).ToList();
            if (unclear.Count == 0) sb.AppendLine("Yok.");
            else
            {
                sb.AppendLine("Tek satırlık Libre Franklin, 14–18 px. Gövdeyse ihlal; karar `Rev6TextRoles.Table`'a yol parçası olarak eklenir.");
                sb.AppendLine();
                sb.AppendLine("| px | sahne › poz › dil | yol | metin |");
                sb.AppendLine("|---|---|---|---|");
                foreach (var r in unclear.OrderBy(x => x.Px)) sb.AppendLine($"| {r.Px:0.0} | {r.Scene} › {r.Pose} › {r.Lang} | `{Cell(r.Path)}` | “{Cell(r.Text)}” |");
            }
            sb.AppendLine();

            sb.AppendLine("## Eşiğe en yakın 20 satır (geçenler)");
            sb.AppendLine();
            var near = rows.Where(r => r.Px > 0 && !r.Small).OrderBy(r => r.Px - r.Minimum).Take(20).ToList();
            if (near.Count == 0) sb.AppendLine("Yok.");
            else
            {
                sb.AppendLine("| px / eşik | rol | kaynak | yol | metin | bayrak |");
                sb.AppendLine("|---|---|---|---|---|---|");
                foreach (var r in near) sb.AppendLine(Line(r, true));
            }
            sb.AppendLine();
            sb.AppendLine("## Açık eşleme tablosu");
            sb.AppendLine();
            foreach (var line in Rev6TextRoles.TableLines()) sb.AppendLine("- " + line);
            return sb.ToString();
        }

        static string Line(Row r, bool withScene) =>
            $"| {r.Px:0.0} / {r.Minimum:0} | {Rev6TextRoles.Name(r.Role.Role)} | {r.Role.Source} | `{Cell(r.Path)}`{(withScene ? " (" + r.Scene + " › " + r.Pose + " › " + r.Lang + ")" : "")} | “{Cell(r.Text)}” | {Cell(r.Flag)} |";

        static string Cell(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("|", "\\|").Replace("\n", " ");
    }
}
