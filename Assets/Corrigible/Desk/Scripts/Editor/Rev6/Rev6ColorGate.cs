using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// Bekleyen kitler (<c>kits.gate.rev6Pending</c>) raporda işaretlidir; rapor, listenin ölçüme uyup uymadığını da yazar.
    /// Çıktı: <see cref="DefaultReportPath"/>. Yalnız okur; kapıyı ve kitleri değiştirmez.
    /// </summary>
    public static class Rev6ColorGate
    {
        public const string DefaultReportPath = "Docs/UI_Rev6/rapor/renk_kapisi.md";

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

        /// <summary>Bir rengin kapı hataları: yüz türüne göre L*, C*, ahşaba ve ayrılmış renklere ΔE00 (desen ve malzeme hariç).</summary>
        public static List<string> ColourFailures(RaidKitGate.FaceKind? kind, Color c, RaidKitGate.Config cfg)
        {
            var failures = new List<string>();
            var lab = ColorDE00.FromColor(c);
            double L = lab.L, C = lab.Chroma;
            if (kind == RaidKitGate.FaceKind.Top && (L < cfg.TopLMin || L > cfg.TopLMax)) failures.Add($"L* {L:F1} (üst {cfg.TopLMin}–{cfg.TopLMax})");
            if (kind == RaidKitGate.FaceKind.Side && L < cfg.SideLMin) failures.Add($"L* {L:F1} (yan ≥ {cfg.SideLMin})");
            if (kind == RaidKitGate.FaceKind.Floor && L > cfg.FloorLMax) failures.Add($"L* {L:F1} (kanal ≤ {cfg.FloorLMax})");
            if (C > cfg.ChromaMax) failures.Add($"C* {C:F1} (≤ {cfg.ChromaMax})");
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
            if (Rev6Paths.IsProtected(path)) { error = "Rev6 çıktısı Revizyon 3 kanıtına yazılmaz: " + path; return null; }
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
            sb.AppendLine("- Bekleyen kitler (rev6Pending; ΔE00 uzaklığından muaf, Aşama 4/5): " + (cfg.Rev6Pending.Count == 0 ? "yok" : string.Join(", ", cfg.Rev6Pending.OrderBy(x => x, StringComparer.Ordinal))));
            sb.AppendLine("- Sütunlar: (a) _BaseColor tek başına · (b) doku ortalaması × _BaseColor (kapının ölçtüğü) · (c) tokenın ana dolgusu · (d) GLB model malzemesi (bilgi)");
            sb.AppendLine();

            var failing = new List<string>();
            var summary = new List<string>();
            var body = new StringBuilder();
            var runner = new Rev6StepRunner("Rev6/Renk kapısı", StatusPath);
            foreach (var kit in kits)
            {
                runner.Add(kit.id, () =>
                {
                    bool pending = cfg.IsPending(kit.id);
                    var faces = RaidKitGate.Faces(kit);
                    var faceFailures = faces.SelectMany(f => RaidKitGate.CheckFace(kit.id, f, true)).ToList();
                    var distance = faces.Where(f => f.Material != null).SelectMany(f => RaidKitGate.DistanceFailures(kit.id, f)).ToList();
                    bool passes = faceFailures.Count == 0;
                    if (distance.Count > 0) failing.Add(kit.id);
                    string verdict = passes ? "geçer" : pending && faceFailures.All(x => distance.Contains(x)) ? "kalır (bekleyen: yalnız ΔE00 uzaklığı)" : "kalır";
                    summary.Add($"| {kit.id} | {verdict} | {faceFailures.Count} | {(pending ? "evet" : "")} |");

                    body.AppendLine($"### {kit.id}{(pending ? " · bekleyen" : "")} · {verdict}");
                    body.AppendLine();
                    body.AppendLine("| yüz | renk | hex | L* | C* | en yakın ayrılmış · ΔE00 | ahşap ΔE00 | bilgi | sonuç |");
                    body.AppendLine("|---|---|---|---:|---:|---|---:|---|---|");
                    foreach (var f in faces)
                    {
                        if (f.Material == null) { body.AppendLine($"| {f.Name} | | | | | | | | malzeme yok |"); continue; }
                        var baseColor = f.Material.HasProperty("_BaseColor") ? f.Material.GetColor("_BaseColor") : Color.white;
                        body.AppendLine(Row(f.Name, "(a) _BaseColor", f.Kind, baseColor, cfg, null, info));
                        var full = RaidKitGate.CheckFace(kit.id, f, true).Select(x => x.Substring(Math.Min(x.Length, (kit.id + " " + f.Name + ": ").Length))).ToList();
                        body.AppendLine(Row(f.Name, "(b) doku × _BaseColor", f.Kind, f.Mean, cfg, full, info));
                        string tokenKey = TokenKey(f.Name);
                        if (tokenKey != null && RaidTheme.Active != null && RaidTheme.Active.TryGet($"kits.{kit.id}.{tokenKey}", out var token))
                            body.AppendLine(Row(f.Name, "(c) kits." + kit.id + "." + tokenKey, f.Kind, token, cfg, null, info));
                    }
                    foreach (var (slot, model) in new[] { ("wallModel", kit.wallModel), ("isolatedModel", kit.isolatedModel), ("bridgeModel", kit.bridgeModel) })
                    {
                        if (model == null || model.materials == null) continue;
                        for (int i = 0; i < model.materials.Length; i++)
                        {
                            var m = model.materials[i];
                            if (m == null) continue;
                            var measured = RaidKitGate.Measure(m.name, RaidKitGate.FaceKind.Side, m);
                            body.AppendLine(Row($"{slot}[{i}] {m.name}", "(d) doku × _BaseColor (bilgi)", null, measured.Mean, cfg, null, info));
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
                sb.AppendLine("| kit | sonuç (b, ΔE00 dahil) | hata | bekleyen |");
                sb.AppendLine("|---|---|---:|---|");
                foreach (var line in summary) sb.AppendLine(line);
                sb.AppendLine();
                var expected = new HashSet<string>(failing);
                bool listMatches = expected.SetEquals(cfg.Rev6Pending);
                sb.AppendLine($"- ΔE00 uzaklığında kalan kitler (ölçüm): {(failing.Count == 0 ? "yok" : string.Join(", ", failing.OrderBy(x => x, StringComparer.Ordinal)))}");
                sb.AppendLine(listMatches ? "- rev6Pending ölçümle aynı." :
                    $"- rev6Pending ölçümle UYUŞMUYOR: önerilen değer [{string.Join(", ", failing.OrderBy(x => x, StringComparer.Ordinal).Select(x => "\"" + x + "\""))}]");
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
                return $"{kits.Count} kit · ΔE00'da kalan: {(failing.Count == 0 ? "yok" : string.Join(", ", failing))} · rev6Pending {(listMatches ? "uyuşuyor" : "UYUŞMUYOR")} · " +
                       $"şart işareti kalan {markFails} · {path}";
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

        static string Row(string face, string what, RaidKitGate.FaceKind? kind, Color c, RaidKitGate.Config cfg, List<string> failures,
            (string name, Color color)[] infoSet)
        {
            var lab = ColorDE00.FromColor(c);
            var (rn, rd) = Nearest(c, cfg.Reserved);
            var (_, wd) = Nearest(c, cfg.Wood);
            var info = infoSet.Select(i => (i.name, de: ColorDE00.DeltaE00(c, i.color))).OrderBy(x => x.de).First();
            var fails = failures ?? ColourFailures(kind, c, cfg);
            string verdict = kind == null ? "bilgi" : fails.Count == 0 ? "geçer" : "kalır: " + string.Join("; ", fails);
            return $"| {face} | {what} | {ColorDE00.Hex(c)} | {lab.L:F1} | {lab.Chroma:F1} | {rn} · {rd:F1} | {wd:F1} | {info.name} {info.de:F1} | {verdict} |";
        }
    }
}
