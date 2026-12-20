using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// "Rev6/Renk kapısı" (PROMPT §7 Aşama 1 madde 5, §3 › Kit kabul kapısı): kit malzemelerinin renkleri için L*, C* ve ΔE00
    /// (<see cref="ColorDE00"/>) hesaplar ve kapının ayarlarına (<see cref="RaidKitGate.Gate"/>, raid_tokens.json › kits.gate) göre
    /// geçer/kalır yazar. Her kit yüzü için ayrı ayrı: (a) malzemenin _BaseColor'ı tek başına, (b) doku ortalaması × _BaseColor (kapının
    /// ölçtüğü renk), (c) tokenın ana dolgusu (<c>kits.&lt;id&gt;.wallTop…well</c>); ayrıca (d) GLB kit modellerinin malzemeleri (bilgi).
    /// Şart şeritlerinin işaret renkleri (<c>rules.family.{move, heat, env}.mark</c>) şart işareti olmayan ayrılmış renklere göre ayrıca
    /// ölçülür; bilinen istisna (<c>kits.gate.exceptions</c>: A moru ekip mavisine ≈ 19, desenle ayrılır) “istisna” yazılır.
    /// Ahşap ve ayrılmış renk uzaklığı (ΔE00) Ek5-G3b'den beri bu kipte bilgidir (bekleyen kit listesi <c>rev6Pending</c> kalktı).
    /// Çıktı: <see cref="DefaultReportPath"/>. Yalnız okur; kapıyı ve kitleri değiştirmez.
    /// <para><b>Rev9 kipi</b> (Ek5-G3b; menü "Corrigible/Rev6/Renk kapısı (Rev9)", <see cref="RunRev9"/>, <see cref="StartRev9"/>): on iki bölge
    /// kitini ve ortak parçaları Ek5-G3a'nın Rev9 kapısıyla (<see cref="RaidKitGate.Rev9Surfaces"/>, <see cref="RaidKitGate.Rev9CommonSurfaces"/>;
    /// eşikler yalnız raid_tokens.json › <c>kits.gate.rev9</c>) yüzey yüzey yazar: eşikler, özet, kapıda kalanlar, şart işaretlerinin bilgi
    /// satırları (<see cref="MarkInfo"/>) ve <c>Kit_default</c>'un eski ölçütle bilgi satırı (Ek5-S38). Ölçümü kendisi yapmaz, kapının
    /// sonucunu yazar. Çıktı: <see cref="Rev9ReportPath"/>; Rev6 raporu (<see cref="DefaultReportPath"/>) bu kipte yazılmaz.</para>
    /// </summary>
    public static class Rev6ColorGate
    {
        public const string DefaultReportPath = DocsPaths.Root + "/UI_Rev6/rapor/renk_kapisi.md";

        /// <summary>Şart ailelerinin işaret renkleri (tema anahtarı yoksa ek3_tokens.json'un değerleri).</summary>
        public static readonly (string family, string key, string fallback)[] RuleMarks =
        {
            ("move", "rules.family.move.mark", "#7A44C8"),
            ("heat", "rules.family.heat.mark", "#CB57B5"),
            ("env", "rules.family.env.mark", "#13909A"),
        };

        /// <summary>
        /// Yalnız bilgi sütunu: 1.3 kapısının PROMPT listesinde olmayan ayrılmış renkleri (sivil mavisi, iyi yeşili, tehlike turuncusu)
        /// ve piyon ahşabı. Geçer/kalır hesabına girmez.
        /// </summary>
        public static readonly (string name, string hex)[] InfoColours =
        {
            ("civilianBlue", "#2C4C8E"), ("good", "#24592E"), ("hazard", "#A9520A"), ("pawnWood", "#C9A77A"),
        };

        [MenuItem("Corrigible/Rev6/Renk kapısı")]
        static void Menu() => Debug.Log("[Rev6] " + Run());

        // ---------------------------------------------------------------- saf hesap

        /// <summary>
        /// Bir rengin kapı hataları: yüz türüne göre L*, C*, ahşaba ve ayrılmış renklere ΔE00 (desen ve malzeme hariç). <paramref name="distances"/>
        /// yanlışsa ahşap ve ayrılmış renk uzaklığı atlanır (<see cref="DistanceFailures"/>; raporun satırları böyle çağırır, Ek5-G3b).
        /// </summary>
        public static List<string> ColourFailures(RaidKitGate.FaceKind? kind, Color c, RaidKitGate.Config cfg, bool distances = true)
        {
            var failures = new List<string>();
            var lab = ColorDE00.FromColor(c);
            double L = lab.L, C = lab.Chroma;
            if (kind == RaidKitGate.FaceKind.Top && (L < cfg.TopLMin || L > cfg.TopLMax)) failures.Add($"L* {L:F1} (üst {cfg.TopLMin}–{cfg.TopLMax})");
            if (kind == RaidKitGate.FaceKind.Side && L < cfg.SideLMin) failures.Add($"L* {L:F1} (yan ≥ {cfg.SideLMin})");
            if (kind == RaidKitGate.FaceKind.Floor && L > cfg.FloorLMax) failures.Add($"L* {L:F1} (kanal ≤ {cfg.FloorLMax})");
            if (C > cfg.ChromaMax) failures.Add($"C* {C:F1} (≤ {cfg.ChromaMax})");
            if (distances) failures.AddRange(DistanceFailures(c, cfg));
            return failures;
        }

        /// <summary>Rengin ahşaba ve ayrılmış renklere ΔE00'ı eşiğin altındaysa satırı (Ek5-G3b'den beri bu kipte bilgi, kit sonucuna girmez).</summary>
        public static List<string> DistanceFailures(Color c, RaidKitGate.Config cfg)
        {
            var failures = new List<string>();
            var (wn, wd) = Nearest(c, cfg.Wood);
            if (wd < cfg.WoodMinDE00) failures.Add($"ahşap {wn} ΔE00 {wd:F1} (≥ {cfg.WoodMinDE00})");
            var (rn, rd) = Nearest(c, cfg.Reserved);
            if (rd < cfg.ReservedMinDE00) failures.Add($"{rn} ΔE00 {rd:F1} (≥ {cfg.ReservedMinDE00})");
            return failures;
        }

        public static (string name, double deltaE) Nearest(Color c, (string name, Color color)[] set)
        {
            if (set == null || set.Length == 0) return ("-", double.PositiveInfinity);
            var best = set.Select(s => (s.name, de: ColorDE00.DeltaE00(c, s.color))).OrderBy(s => s.de).First();
            return (best.name, best.de);
        }

        public enum MarkVerdict { Pass, Exception, Fail }

        /// <summary>Şart işaret renginin ölçümü.</summary>
        public struct MarkResult
        {
            public string Family, Hex, Nearest, Why;
            public double DeltaE;
            public MarkVerdict Verdict;
        }

        /// <summary>
        /// İşaret rengi, şart işareti olmayan ayrılmış renklere karşı (öteki aileler desen ve glifle ayrılır; aralarındaki uzaklık
        /// <see cref="MarkToMarks"/>'ta bilgi olarak). Eşiğin altındaki her ayrılmış renk istisna listesinde ise “istisna”, değilse “kalır”.
        /// </summary>
        public static MarkResult EvaluateMark(string family, Color mark, IEnumerable<Color> allMarks, RaidKitGate.Config cfg)
        {
            var marks = new HashSet<string>(allMarks.Concat(cfg.RuleMarks).Select(ColorDE00.Hex));
            var others = cfg.Reserved.Where(r => !marks.Contains(ColorDE00.Hex(r.color))).ToArray();
            var ranked = others.Select(r => (r.name, r.color, de: ColorDE00.DeltaE00(mark, r.color))).OrderBy(x => x.de).ToList();
            var result = new MarkResult { Family = family, Hex = ColorDE00.Hex(mark), Verdict = MarkVerdict.Pass, Nearest = "-", DeltaE = double.PositiveInfinity };
            if (ranked.Count == 0) return result;
            result.Nearest = ranked[0].name + " " + ColorDE00.Hex(ranked[0].color);
            result.DeltaE = ranked[0].de;
            var close = ranked.Where(x => x.de < cfg.ReservedMinDE00).ToList();
            if (close.Count == 0) return result;
            var unexcused = close.Where(x => cfg.ExceptionFor(mark, x.color) == null).ToList();
            if (unexcused.Count > 0)
            {
                result.Verdict = MarkVerdict.Fail;
                result.Why = string.Join(", ", unexcused.Select(x => $"{x.name} {ColorDE00.Hex(x.color)} ΔE00 {x.de:F1}"));
            }
            else
            {
                result.Verdict = MarkVerdict.Exception;
                result.Why = string.Join("; ", close.Select(x => cfg.ExceptionFor(mark, x.color).Why));
            }
            return result;
        }

        /// <summary>İşaret renklerinin birbirine uzaklığı (bilgi).</summary>
        public static string MarkToMarks(IList<(string family, Color color)> marks)
        {
            var parts = new List<string>();
            for (int i = 0; i < marks.Count; i++)
                for (int j = i + 1; j < marks.Count; j++)
                    parts.Add($"{marks[i].family}–{marks[j].family} {ColorDE00.DeltaE00(marks[i].color, marks[j].color):F1}");
            return string.Join(" · ", parts);
        }

        /// <summary>Şart işaret renkleri: tema (rules.family.*.mark), yoksa yedek.</summary>
        public static List<(string family, Color color, bool fromTheme)> Marks()
        {
            var theme = RaidTheme.Active;
            var list = new List<(string, Color, bool)>();
            foreach (var (family, key, fallback) in RuleMarks)
            {
                if (theme != null && theme.TryGet(key, out var c)) list.Add((family, c, true));
                else list.Add((family, RaidKitGate.Hex(fallback), false));
            }
            return list;
        }

        // ---------------------------------------------------------------- rapor

        static Rev6StepRunner current;
        public const string StatusPath = "Temp/rev6_renk_kapisi.txt";

        /// <summary>Raporu tek seferde yazar ve özetini döndürür (menü ya da uzun zaman aşımlı eval).</summary>
        public static string Run(string reportPath = null) => Build(reportPath, out string error)?.RunAll() ?? error;

        /// <summary>Adım adım (kit başına bir adım) koşar; eval hemen döner, durum <see cref="StatusPath"/>'te.</summary>
        public static string Start(string reportPath = null)
        {
            if (current != null && current.Running) return "koşu sürüyor · " + StatusPath;
            var runner = Build(reportPath, out string error);
            if (runner == null) return error;
            current = runner;
            return runner.Start();
        }

        public static string Status() => Rev6StepRunner.ReadStatus(StatusPath);

        static Rev6StepRunner Build(string reportPath, out string error)
        {
            error = null;
            string path = reportPath ?? DefaultReportPath;
            try { Rev6Paths.Guard(path); }
            catch (InvalidOperationException e) { error = e.Message; return null; }
            RaidKitGate.ReloadGate();
            var cfg = RaidKitGate.Gate;
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);
            if (lib == null) { error = "parça kütüphanesi yok: " + RaidKitTextureBaker.LibraryPath; return null; }
            var kits = new List<RaidRoomKit> { lib.defaultKit };
            kits.AddRange((lib.kits ?? new RaidRoomKit[0]).Where(k => k != null));

            var sb = new StringBuilder();
            sb.AppendLine("# Rev6 · Renk kapısı");
            sb.AppendLine();
            sb.AppendLine($"- Tarih: {DateTime.Now:yyyy-MM-dd HH:mm} · renk farkı CIEDE2000 (ΔE00; kL = kC = kH = 1) · sRGB → Lab D65");
            sb.AppendLine($"- Ayarların kaynağı: {cfg.Source}" + (cfg.MissingKeys.Count > 0 ? " · eksik anahtar (yedekten): " + string.Join(", ", cfg.MissingKeys) : ""));
            sb.AppendLine($"- Sınırlar: üst L* {cfg.TopLMin}–{cfg.TopLMax}, yan L* ≥ {cfg.SideLMin}, kanal ve kuyu L* ≤ {cfg.FloorLMax}, C* ≤ {cfg.ChromaMax}, " +
                          $"ahşaba ΔE00 ≥ {cfg.WoodMinDE00}, ayrılmış renklere ΔE00 ≥ {cfg.ReservedMinDE00}, duvar deseni ΔL* ≤ {RaidKitGate.PatternDeltaLMax}");
            sb.AppendLine("- Ahşap: " + string.Join(", ", cfg.Wood.Select(w => w.name + " " + ColorDE00.Hex(w.color))));
            sb.AppendLine("- Ayrılmış: " + string.Join(", ", cfg.Reserved.Select(r => r.name + " " + ColorDE00.Hex(r.color))));
            var info = Info(cfg);
            sb.AppendLine("- Bilgi (geçer/kalır hesabına girmez): " + string.Join(", ", info.Select(i => i.name + " " + ColorDE00.Hex(i.color))));
            sb.AppendLine("- Ahşap ve ayrılmış renk uzaklığı (ΔE00) bilgi: kit ve satır sonucuna girmez, satırda “ΔE00 uzaklığı bilgi” parantezinde (Ek5-G3b; bekleyen kit listesi kalktı). On iki bölge kitini " +
                          "Rev9 kapısı ölçer (" + Rev9ReportPath + "); Kit_default eski ölçütle bilgi (Ek5-S38).");
            sb.AppendLine("- Sütunlar: (a) _BaseColor tek başına · (b) doku ortalaması × _BaseColor (kapının ölçtüğü) · (c) tokenın ana dolgusu · (d) GLB model malzemesi (bilgi)");
            sb.AppendLine();

            var distant = new List<string>();
            var summary = new List<string>();
            var body = new StringBuilder();
            var runner = new Rev6StepRunner("Rev6/Renk kapısı", StatusPath);
            foreach (var kit in kits)
            {
                runner.Add(kit.id, () =>
                {
                    var faces = RaidKitGate.Faces(kit);
                    var faceFailures = faces.SelectMany(f => RaidKitGate.CheckFace(kit.id, f, distances: false)).ToList();
                    var distance = faces.Where(f => f.Material != null).SelectMany(f => RaidKitGate.DistanceFailures(kit.id, f)).ToList();
                    if (distance.Count > 0) distant.Add(kit.id);
                    string verdict = faceFailures.Count > 0 ? "kalır" : distance.Count > 0 ? "geçer (ΔE00 uzaklığı bilgi)" : "geçer";
                    summary.Add($"| {kit.id} | {verdict} | {faceFailures.Count} | {distance.Count} |");

                    body.AppendLine($"### {kit.id} · {verdict}");
                    body.AppendLine();
                    body.AppendLine("| yüz | renk | hex | L* | C* | en yakın ayrılmış · ΔE00 | ahşap ΔE00 | bilgi | sonuç |");
                    body.AppendLine("|---|---|---|---:|---:|---|---:|---|---|");
                    foreach (var f in faces)
                    {
                        if (f.Material == null) { body.AppendLine($"| {f.Name} | | | | | | | | malzeme yok |"); continue; }
                        var baseColor = f.Material.HasProperty("_BaseColor") ? f.Material.GetColor("_BaseColor") : Color.white;
                        body.AppendLine(Row(f.Name, "(a) _BaseColor", f.Kind, baseColor, cfg, null, null, info));
                        // (b) kit sonucuyla aynı kural: ΔE00 uzaklığı bilgi (Ek5-G3b)
                        string at = kit.id + " " + f.Name + ": ";
                        string Cut(string x) => x.Substring(Math.Min(x.Length, at.Length));
                        var hard = RaidKitGate.CheckFace(kit.id, f, distances: false).Select(Cut).ToList();
                        var far = RaidKitGate.DistanceFailures(kit.id, f).Select(Cut).ToList();
                        body.AppendLine(Row(f.Name, "(b) doku × _BaseColor", f.Kind, f.Mean, cfg, hard, far, info));
                        string tokenKey = TokenKey(f.Name);
                        if (tokenKey != null && RaidTheme.Active != null && RaidTheme.Active.TryGet($"kits.{kit.id}.{tokenKey}", out var token))
                            body.AppendLine(Row(f.Name, "(c) kits." + kit.id + "." + tokenKey, f.Kind, token, cfg, null, null, info));
                    }
                    foreach (var (slot, model) in new[] { ("wallModel", kit.wallModel), ("isolatedModel", kit.isolatedModel), ("bridgeModel", kit.bridgeModel) })
                    {
                        if (model == null || model.materials == null) continue;
                        for (int i = 0; i < model.materials.Length; i++)
                        {
                            var m = model.materials[i];
                            if (m == null) continue;
                            var measured = RaidKitGate.Measure(m.name, RaidKitGate.FaceKind.Side, m);
                            body.AppendLine(Row($"{slot}[{i}] {m.name}", "(d) doku × _BaseColor (bilgi)", null, measured.Mean, cfg, null, null, info));
                        }
                    }
                    body.AppendLine();
                    return verdict;
                });
            }

            runner.OnFinish(() =>
            {
                sb.AppendLine("## Özet");
                sb.AppendLine();
                sb.AppendLine("| kit | sonuç (b; ΔE00 uzaklığı bilgi) | hata | ΔE00 (bilgi) |");
                sb.AppendLine("|---|---|---:|---:|");
                foreach (var line in summary) sb.AppendLine(line);
                sb.AppendLine();
                sb.AppendLine($"- ΔE00 uzaklığında eşiğin altında kalan kitler (bilgi): {(distant.Count == 0 ? "yok" : string.Join(", ", distant.OrderBy(x => x, StringComparer.Ordinal)))}");
                sb.AppendLine();

                sb.AppendLine("## Şart şeritlerinin işaret renkleri");
                sb.AppendLine();
                var marks = Marks();
                sb.AppendLine("Her işaret rengi, şart işareti olmayan ayrılmış renklere göre ölçülür (aileler birbirinden desen ve glifle ayrılır). C-sart notu: " +
                              "B en yakın YZ kırmızısına 31, C yürüme mavisine 26 (three kaynaklarının #EF4B3C ve #6FA6FF renkleriyle); A ekip mavisine 19, desenle ayrılır.");
                sb.AppendLine();
                sb.AppendLine("| aile | hex | kaynak | en yakın ayrılmış · ΔE00 | ahşap ΔE00 | sonuç |");
                sb.AppendLine("|---|---|---|---|---:|---|");
                int markFails = 0;
                foreach (var (family, color, fromTheme) in marks)
                {
                    var r = EvaluateMark(family, color, marks.Select(x => x.color), cfg);
                    var (_, wd) = Nearest(color, cfg.Wood);
                    string verdict = r.Verdict == MarkVerdict.Pass ? "geçer" : r.Verdict == MarkVerdict.Exception ? "istisna: " + r.Why : "kalır: " + r.Why;
                    if (r.Verdict == MarkVerdict.Fail) markFails++;
                    sb.AppendLine($"| {family} | {r.Hex} | {(fromTheme ? "RaidTheme" : "yedek")} | {r.Nearest} · {r.DeltaE:F1} | {wd:F1} | {verdict} |");
                }
                sb.AppendLine();
                sb.AppendLine("- Aileler arası (bilgi): " + MarkToMarks(marks.Select(x => (x.family, x.color)).ToList()));
                sb.AppendLine();

                sb.AppendLine("## Kitler");
                sb.AppendLine();
                sb.Append(body);

                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, sb.ToString());
                return $"{kits.Count} kit · ΔE00 uzaklığı (bilgi): {(distant.Count == 0 ? "yok" : string.Join(", ", distant))} · şart işareti kalan {markFails} · {path}";
            });
            return runner;
        }

        /// <summary>Yüzün token anahtarı (RaidKitTextureBaker.TokenKeys): dik istif duvar yüzleriyle aynı rengi taşır.</summary>
        static string TokenKey(string face)
        {
            switch (face)
            {
                case "wallTop": return "wallTop";
                case "wallWest": case "columnWest": return "wallWest";
                case "wallSouth": case "columnSouth": return "wallSouth";
                case "channelFloor": return "channel";
                case "wellFloor": return "well";
                default: return null;
            }
        }

        /// <summary>Bilgi renkleri: kits.gate.infoOnly (yoksa <see cref="InfoColours"/>) ve piyon ahşabı.</summary>
        public static (string name, Color color)[] Info(RaidKitGate.Config cfg)
        {
            var list = new List<(string name, Color color)>();
            if (cfg.InfoOnly != null && cfg.InfoOnly.Length > 0) list.AddRange(cfg.InfoOnly);
            else foreach (var (name, hex) in InfoColours) if (name != "pawnWood") list.Add((name, RaidKitGate.Hex(hex)));
            list.Add(("pawnWood", RaidKitGate.Hex("#C9A77A")));
            return list.ToArray();
        }

        /// <summary>
        /// Yüz tablosunun bir satırı. Sonuç kit sonucuyla aynı kuralı izler: yalnız <paramref name="failures"/> (L*, C*; (b)'de desen ve malzeme)
        /// "kalır" yazdırır; ahşap ve ayrılmış renk uzaklığı (<paramref name="distance"/>, ΔE00) yalnız bilgi olarak eklenir (Ek5-G3b).
        /// </summary>
        static string Row(string face, string what, RaidKitGate.FaceKind? kind, Color c, RaidKitGate.Config cfg, List<string> failures,
            List<string> distance, (string name, Color color)[] infoSet)
        {
            var lab = ColorDE00.FromColor(c);
            var (rn, rd) = Nearest(c, cfg.Reserved);
            var (_, wd) = Nearest(c, cfg.Wood);
            var info = infoSet.Select(i => (i.name, de: ColorDE00.DeltaE00(c, i.color))).OrderBy(x => x.de).First();
            var fails = failures ?? ColourFailures(kind, c, cfg, distances: false);
            var far = distance ?? DistanceFailures(c, cfg);
            string verdict = kind == null ? "bilgi"
                : (fails.Count == 0 ? "geçer" : "kalır: " + string.Join("; ", fails)) +
                  (far.Count == 0 ? "" : " (ΔE00 uzaklığı bilgi: " + string.Join("; ", far) + ")");
            return $"| {face} | {what} | {ColorDE00.Hex(c)} | {lab.L:F1} | {lab.Chroma:F1} | {rn} · {rd:F1} | {wd:F1} | {info.name} {info.de:F1} | {verdict} |";
        }

        // ================================================================ Rev9 kipi (Ek5-G3b; PROMPT_rev6_ek5.md §4.2)

        /// <summary>Rev9 kipinin raporu (plan Ek5-G3b): on iki kit yüzey yüzey, eşik ve sonuç; Kit_default eski ölçütle bilgi (Ek5-S38).</summary>
        public const string Rev9ReportPath = Rev6Paths.Ek5ReportsDir + "/G/renk_kapisi_rev9.md";
        public const string Rev9StatusPath = "Temp/rev6_renk_kapisi_rev9.txt";
        public const string Rev9MenuPath = "Corrigible/Rev6/Renk kapısı (Rev9)";

        /// <summary>
        /// Şart işaretlerinin bilgi satırında işaretlerin karşılaştırıldığı iki mavi: <c>kits.gate.rev9.reserved</c>'in yol ve sivil mavisinin
        /// anahtar adları (renkleri tokendan; analiz yerler.md §4.4 "kendi aralarında ve yol/sivil mavisine ΔE00").
        /// </summary>
        public static readonly string[] Rev9MarkInfoBlues = { "yolMavisi", "sivilMavi" };

        static Rev6StepRunner currentRev9;

        [MenuItem(Rev9MenuPath)]
        static void MenuRev9() => Debug.Log("[Rev6] " + StartRev9(null, log: true));

        /// <summary>Rev9 raporunu tek seferde yazar ve özetini döndürür (ana iş parçacığını on dört adım boyunca tutar).</summary>
        public static string RunRev9(string reportPath = null) => BuildRev9(reportPath, false, out string error)?.RunAll() ?? error;

        /// <summary>Rev9 raporunu adım adım (kit başına bir adım) yazar; hemen döner, durum <see cref="Rev9StatusPath"/>'te (menü bu yolu kullanır).</summary>
        public static string StartRev9(string reportPath = null) => StartRev9(reportPath, false);

        static string StartRev9(string reportPath, bool log)
        {
            if (currentRev9 != null && currentRev9.Running) return "koşu sürüyor · " + Rev9StatusPath;
            var runner = BuildRev9(reportPath, log, out string error);
            if (runner == null) return error;
            currentRev9 = runner;
            return runner.Start();
        }

        public static string StatusRev9() => Rev6StepRunner.ReadStatus(Rev9StatusPath);

        /// <summary>Bir kitin (ya da ortak parçaların) Rev9 sayımı.</summary>
        public struct Rev9Tally
        {
            public int Surfaces, Pass, Remaining, Excluded;
            public string Verdict => Remaining > 0 ? "KALIR" : "geçer";

            public static Rev9Tally Of(IEnumerable<RaidKitGate.Rev9Surface> surfaces)
            {
                var t = new Rev9Tally();
                foreach (var s in surfaces)
                {
                    t.Surfaces++;
                    if (!s.Gated) t.Excluded++;
                    else if (s.Failures.Count > 0) t.Remaining++;
                    else t.Pass++;
                }
                return t;
            }
        }

        /// <summary>Şart işaretinin Rev9 bilgi satırı: öteki işaretlere ve <see cref="Rev9MarkInfoBlues"/>'a ΔE00 (geçer/kalır yok).</summary>
        public struct MarkInfoRow
        {
            public string Family, Hex;
            public List<(string name, double deltaE)> Distances;
        }

        /// <summary>
        /// Rev9'da şart işaretleri ayrılmış kümededir (<c>sartA/B/C</c>): kit yüzeyleri onlara karşı ölçülür. İşaretlerin kendi satırları bilgidir:
        /// her işaretin öteki işaretlere ve yol / sivil mavisine ΔE00'ı. Tokenda olmayan mavi satıra girmez.
        /// </summary>
        public static List<MarkInfoRow> MarkInfo(IList<(string family, Color color)> marks, RaidKitGate.Rev9Config cfg)
        {
            var rows = new List<MarkInfoRow>();
            var blues = Rev9MarkInfoBlues.SelectMany(n => cfg.Reserved.Where(r => r.name == n)).ToList();
            foreach (var (family, color) in marks)
            {
                var row = new MarkInfoRow { Family = family, Hex = ColorDE00.Hex(color), Distances = new List<(string, double)>() };
                foreach (var (other, oc) in marks) if (other != family) row.Distances.Add((other, ColorDE00.DeltaE00(color, oc)));
                foreach (var (name, bc) in blues) row.Distances.Add((name, ColorDE00.DeltaE00(color, bc)));
                rows.Add(row);
            }
            return rows;
        }

        static Rev6StepRunner BuildRev9(string reportPath, bool log, out string error)
        {
            error = null;
            string path = reportPath ?? Rev9ReportPath;
            try { Rev6Paths.Guard(path); }
            catch (InvalidOperationException e) { error = e.Message; return null; }
            RaidKitGate.ReloadGate();
            var cfg = RaidKitGate.Rev9;
            var old = RaidKitGate.Gate;
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);
            if (lib == null) { error = "parça kütüphanesi yok: " + RaidKitTextureBaker.LibraryPath; return null; }
            var kits = (lib.kits ?? new RaidRoomKit[0]).Where(k => k != null).ToList();

            var measured = new Dictionary<string, List<RaidKitGate.Rev9Surface>>();
            RaidKitGate.Face[] defaultFaces = null;
            var runner = new Rev6StepRunner("Rev6/Renk kapısı (Rev9)", Rev9StatusPath);
            foreach (var kit in kits)
                runner.Add(kit.id, () =>
                {
                    var surfaces = RaidKitGate.Rev9Surfaces(kit, lib, cfg);
                    measured[kit.id] = surfaces;
                    var t = Rev9Tally.Of(surfaces);
                    return $"{t.Surfaces} yüzey · {t.Verdict}" + (t.Remaining > 0 ? " " + t.Remaining : "");
                });
            runner.Add(RaidKitGate.Rev9Common, () =>
            {
                var surfaces = RaidKitGate.Rev9CommonSurfaces(lib, cfg);
                measured[RaidKitGate.Rev9Common] = surfaces;
                var t = Rev9Tally.Of(surfaces);
                return $"{t.Surfaces} yüzey · {t.Verdict}" + (t.Remaining > 0 ? " " + t.Remaining : "");
            });
            if (lib.defaultKit != null)
                runner.Add(lib.defaultKit.id, () =>
                {
                    defaultFaces = RaidKitGate.Faces(lib.defaultKit);
                    return "eski ölçüt (bilgi)";
                });

            runner.OnFinish(() =>
            {
                if (runner.Stopped) return "durduruldu; rapor yazılmadı";
                var text = Rev9Text(cfg, old, kits, measured, lib.defaultKit, defaultFaces, out string summary);
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, text);
                string result = summary + " · " + path;
                if (log) Debug.Log("[Rev6] " + result);
                return result;
            });
            return runner;
        }

        static string F1(double v) => double.IsInfinity(v) || double.IsNaN(v) ? "-" : v.ToString("F1");

        static string Rev9Text(RaidKitGate.Rev9Config cfg, RaidKitGate.Config old, List<RaidRoomKit> kits,
            Dictionary<string, List<RaidKitGate.Rev9Surface>> measured, RaidRoomKit defaultKit, RaidKitGate.Face[] defaultFaces, out string summary)
        {
            var configFailures = RaidKitGate.Rev9ConfigFailures(cfg);
            var sb = new StringBuilder();
            sb.AppendLine("# Rev9 · Renk kapısı (on iki bölge kiti)");
            sb.AppendLine();
            sb.AppendLine($"- Tarih: {DateTime.Now:yyyy-MM-dd HH:mm} · menü \"{Rev9MenuPath}\" (Ek5-G3b) · ölçüm ve yüzey kümesi `RaidKitGate.Rev9Surfaces` (Ek5-G3a). Kapı renk değiştirmez.");
            sb.AppendLine($"- Ölçü (Ek5-G5, Ek5-S145 (b)): `_BaseColor` (sRGB) × taban dokusunun {RaidKitGate.Rev9Grid} × {RaidKitGate.Rev9Grid} hücre merkezindeki " +
                          $"{RaidKitGate.Rev9Grid * RaidKitGate.Rev9Grid} noktanın ortalaması (recolor8.js `texAvg`; alfa ≥ {RaidKitGate.Rev9AlphaMin}); sRGB → CIE Lab (D65); " +
                          "renk farkı CIEDE2000 (kL = kC = kH = 1). Son sütun aynı eşikler hücrelerin alan ortalamasıyla (kutu; Ek5-G3a'nın ölçüsü, bilgi, kapıyı bağlamaz).");
            sb.AppendLine($"- Eşiklerin kaynağı: {cfg.Source} ve `camera.eulerDeg` (kodda yedek yok) · eksik anahtar: " +
                          (cfg.MissingKeys.Count == 0 ? "yok" : string.Join(", ", cfg.MissingKeys) + " (kapı eşiksiz geçmez)"));
            string woods = string.Join("; ", cfg.Wood.Select(w => w.Key + ": " + string.Join(", ", w.Value.Select(c => ColorDE00.Hex(c.color)))));
            sb.AppendLine($"- Eşikler: büyük yüzey (üst ve yan) L* {cfg.LMin}–{cfg.LMax} · kanal tabanı L* ≤ {cfg.ChannelLMax} · C* ≤ {cfg.ChromaMax} · zemine " +
                          $"{(cfg.Floor != null ? ColorDE00.Hex(cfg.Floor.Value) : "-")} ΔE00 ≥ {cfg.FloorMinDE00} · ayrılmış renklere ΔE00 ≥ {cfg.ReservedMinDE00} · " +
                          $"ahşaba ΔE00 ≥ {cfg.WoodMinDE00} (yalnız {(woods.Length == 0 ? "-" : woods)})");
            sb.AppendLine($"- Ayrılmış ({cfg.Reserved.Length}): " + string.Join(", ", cfg.Reserved.Select(r => r.name + " " + ColorDE00.Hex(r.color))));
            sb.AppendLine("- Kapı dışı (istisnalar): " + (cfg.Exceptions.Count == 0 ? "yok" :
                string.Join("; ", cfg.Exceptions.Select(e => $"{e.Kit} · {e.Part}{(e.Material != null ? " · " + e.Material : "")}{(e.TransparentOnly ? " (yalnız saydam yüzey)" : "")}: {e.Why}"))));
            sb.AppendLine("- Yüzey kümesi: §4.1 tablosunun yüzeyleri (`" + RaidKitGate.Rev9TablePath + "`) + parça başına ana dolgu (oyunun kamerasından görünen alanı " +
                          "en büyük opak, ışımasız malzeme; parçada `*`); kanalda yalnız taban (kanal ölçütüyle). Kapılar ölçülmez.");
            if (configFailures.Count > 0) sb.AppendLine("- **Eşik eksik:** " + string.Join("; ", configFailures));
            sb.AppendLine();

            // Özet
            var order = kits.Select(k => k.id).Where(measured.ContainsKey).ToList();
            var missingKits = kits.Select(k => k.id).Where(id => !measured.ContainsKey(id)).ToList();
            if (measured.ContainsKey(RaidKitGate.Rev9Common)) order.Add(RaidKitGate.Rev9Common);
            var all = order.SelectMany(id => measured[id]).ToList();
            var total = Rev9Tally.Of(all);
            var remainingKits = order.Where(id => measured[id].Any(s => s.Failures.Count > 0)).ToList();
            int kitCount = order.Count(id => id != RaidKitGate.Rev9Common);
            bool passes = total.Remaining == 0 && configFailures.Count == 0 && missingKits.Count == 0;

            sb.AppendLine("## Özet");
            sb.AppendLine();
            sb.AppendLine("| kit | tesis | yüzey | geçer | KALIR | kapı dışı | sonuç |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---|");
            foreach (var id in order)
            {
                var t = Rev9Tally.Of(measured[id]);
                sb.AppendLine($"| {id} | {(id == RaidKitGate.Rev9Common ? "-" : RaidKitGate.Rev9Facility(id) ?? "-")} | {t.Surfaces} | {t.Pass} | {t.Remaining} | {t.Excluded} | {t.Verdict} |");
            }
            foreach (var id in missingKits) sb.AppendLine($"| {id} | {RaidKitGate.Rev9Facility(id) ?? "-"} | - | - | - | - | ölçülemedi |");
            string verdict = passes ? $"geçer: {kitCount} kit 0 KALDI" :
                $"KALIR: {total.Remaining} yüzey, {remainingKits.Count} grup ({string.Join(", ", remainingKits)})" +
                (missingKits.Count > 0 ? $"; ölçülemeyen: {string.Join(", ", missingKits)}" : "") + (configFailures.Count > 0 ? "; eşik eksik" : "");
            sb.AppendLine($"| **toplam** | {kitCount} kit + ortak | {total.Surfaces} | {total.Pass} | {total.Remaining} | {total.Excluded} | **{verdict}** |");

            // Kit_default: eski ölçüt, bilgi (Ek5-S38)
            string defaultVerdict = "-";
            if (defaultKit != null && defaultFaces != null)
            {
                var hard = defaultFaces.SelectMany(f => RaidKitGate.CheckFace(defaultKit.id, f, distances: false)).ToList();
                var distance = defaultFaces.Where(f => f.Material != null).SelectMany(f => RaidKitGate.DistanceFailures(defaultKit.id, f)).ToList();
                defaultVerdict = (hard.Count == 0 ? "eski ölçütle geçer" : "eski ölçütle kalır (" + hard.Count + ")") + $" · ΔE00 uzaklığı eşiğin altında {distance.Count} yüz";
                sb.AppendLine($"| {defaultKit.id} | (Kit_default) | {defaultFaces.Length} yüz | - | - | - | bilgi (Ek5-S38): {defaultVerdict} |");
            }
            sb.AppendLine();
            if (total.Remaining > 0)
            {
                sb.AppendLine("Kapıda kalan yüzeyler (yüzey ve değer). Kapı renk değiştirmez: her kalan yüzey bir açık soruya bağlıdır (yüzey → soru eşlemesi " +
                              "`RaidKitGateRev9Tests.OpenQuestions` ve Ek5-G3a/G3b adım günlükleri); soru yanıtlanıp malzeme yeniden renklenince satır düşer.");
                sb.AppendLine();
                sb.AppendLine("| kit | parça | malzeme | yüzey | renk (64 nokta) | eşik ve değer | kutu ölçüsüyle (bilgi) |");
                sb.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var s in all.Where(x => x.Failures.Count > 0))
                    sb.AppendLine($"| {s.Kit} | {string.Join(", ", s.Parts.Select(p => s.FillParts.Contains(p) ? p + "*" : p))} | {s.Material.name} | {s.Name} | " +
                                  $"{(s.Mean != null ? ColorDE00.Hex(s.Mean.Value) : "-")} | {string.Join("; ", s.Failures)} | {s.BoxVerdict} |");
                sb.AppendLine();
            }

            // Şart işaretleri (bilgi)
            var marks = Marks().Select(m => (m.family, m.color)).ToList();
            var info = MarkInfo(marks, cfg);
            sb.AppendLine("## Şart işaretleri (bilgi)");
            sb.AppendLine();
            sb.AppendLine("İşaret renkleri Rev9'da ayrılmış kümede (kit yüzeyleri onlara ΔE00 ≥ " + cfg.ReservedMinDE00 + " ile ölçülür). Satırlar bilgidir: geçer/kalır yok.");
            sb.AppendLine();
            // Sütunlar: önce işaretler (aile sırasıyla), sonra tokendaki mavi(ler)
            var columns = marks.Select(m => m.family).Concat(info.SelectMany(r => r.Distances.Select(d => d.name))).Distinct().ToList();
            sb.AppendLine("| aile | hex | " + string.Join(" | ", columns.Select(n => n + " ΔE00")) + " |");
            sb.AppendLine("|---|---|" + string.Concat(columns.Select(_ => "---:|")));
            foreach (var r in info)
                sb.AppendLine($"| {r.Family} | {r.Hex} | " + string.Join(" | ", columns.Select(n => r.Distances.Where(d => d.name == n).Select(d => F1(d.deltaE)).DefaultIfEmpty("-").First())) + " |");
            sb.AppendLine();

            // Kit_default bölümü
            if (defaultKit != null && defaultFaces != null)
            {
                sb.AppendLine("## Kit_default · eski ölçüt (bilgi; Ek5-S38)");
                sb.AppendLine();
                sb.AppendLine($"- Rev3 yüzleri yalnız bu kitte çizilir (örnek tahta, MapSeed 0, Mars yedeği). Ölçüt Rev6 kapısı ({old.Source}): üst L* {old.TopLMin}–{old.TopLMax}, " +
                              $"yan L* ≥ {old.SideLMin}, kanal ve kuyu L* ≤ {old.FloorLMax}, C* ≤ {old.ChromaMax}, duvar deseni ΔL* ≤ {RaidKitGate.PatternDeltaLMax}, URP Lit, mat, ışımasız; " +
                              $"ahşaba (≥ {old.WoodMinDE00}) ve ayrılmış renklere (≥ {old.ReservedMinDE00}) ΔE00 bilgi. Sonuç: {defaultVerdict}.");
                sb.AppendLine();
                sb.AppendLine("| yüz | renk | L* | C* | desen ΔL* | en yakın ayrılmış · ΔE00 | ahşap ΔE00 | eski ölçüt | ΔE00 (bilgi) |");
                sb.AppendLine("|---|---|---:|---:|---:|---|---:|---|---|");
                foreach (var f in defaultFaces)
                {
                    if (f.Material == null) { sb.AppendLine($"| {f.Name} | - | | | | | | malzeme yok | |"); continue; }
                    string at = defaultKit.id + " " + f.Name + ": ";
                    string Cut(string x) => x.StartsWith(at) ? x.Substring(at.Length) : x;
                    var hard = RaidKitGate.CheckFace(defaultKit.id, f, distances: false).Select(Cut).ToList();
                    var distance = RaidKitGate.DistanceFailures(defaultKit.id, f).Select(Cut).ToList();
                    sb.AppendLine($"| {f.Name} | {ColorDE00.Hex(f.Mean)} | {f.Lab.x:F1} | {f.Chroma:F1} | {(f.Kind == RaidKitGate.FaceKind.Floor ? "-" : f.Pattern.ToString("F1"))} | " +
                                  $"{f.NearestReserved} · {f.ReservedDeltaE:F1} | {f.WoodDeltaE:F1} | {(hard.Count == 0 ? "geçer" : "kalır: " + string.Join("; ", hard))} | " +
                                  $"{(distance.Count == 0 ? "-" : string.Join("; ", distance))} |");
                }
                sb.AppendLine();
            }

            // Kitler
            sb.AppendLine("## Kitler");
            sb.AppendLine();
            foreach (var id in order)
            {
                var t = Rev9Tally.Of(measured[id]);
                string facility = id == RaidKitGate.Rev9Common ? "ortak parçalar" : RaidKitGate.Rev9Facility(id) ?? "-";
                sb.AppendLine($"### {id} · {facility} · {t.Verdict}" + (t.Remaining > 0 ? $" ({t.Remaining})" : ""));
                sb.AppendLine();
                foreach (var line in RaidKitGate.Rev9Report(measured[id])) sb.AppendLine(line);
                sb.AppendLine();
            }

            summary = $"{kitCount} kit + ortak · {total.Surfaces} yüzey · geçer {total.Pass} · KALIR {total.Remaining}" +
                      (remainingKits.Count > 0 ? $" ({string.Join(", ", remainingKits)})" : "") + $" · kapı dışı {total.Excluded}" +
                      (missingKits.Count > 0 ? $" · ölçülemeyen {string.Join(", ", missingKits)}" : "") +
                      (configFailures.Count > 0 ? $" · eşik eksik {configFailures.Count}" : "") +
                      $" · Kit_default (bilgi): {defaultVerdict}";
            return sb.ToString();
        }
    }
}
