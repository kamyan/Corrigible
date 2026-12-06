using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// "Rev6/Kareler" (PROMPT §7 Aşama 1 madde 4): uygulamanın 1920×1080 kareleri <see cref="Rev6Paths.FramesDir"/>'e, Rev6 kart adlarıyla
    /// (<see cref="Rev6CardMap"/>), ve hedef karelerle yan yana HTML dizini (<see cref="Rev6FrameIndex"/>). Revizyon 3 kanıt klasörlerine
    /// yazmaz (<see cref="Rev6Paths.Guard"/>); Rev3 yakalama setini (<see cref="Rev3CaptureSet"/>, çıktısı sabit olarak Rev3 klasöründe)
    /// koşmaz. Oturumlar (<see cref="Start"/>, adım adım; eval hemen döner, durum <see cref="StatusPath"/>):
    /// <list type="bullet">
    /// <item><c>kit</c> (Edit): kit sayfaları (Baskin-ortamlari, AK1, AK2, TK, E-kit; <see cref="RaidKitPreview.PageKits"/>) ve model ailesi
    /// sayfaları (MDL-makine, MDL-nesne; <see cref="Rev3ModelSheet.RenderFamily"/> boş sahne açar: kirli sahne varsa atlanır, sonra açık
    /// sahneler geri yüklenir);</item>
    /// <item><c>oda3b</c> (Edit, DeskGame açık): rig pozlarından 3B kareler (Overlay'siz; <see cref="SiginakCapture.Render"/>): RoomPose
    /// kartları (KLS, S1-muhurlu) kök klasöre, pozu olan Rev3 kartları <c>3b/</c> altına (yalnız yedek görünüm);</item>
    /// <item><c>rev3</c>: Rev3 · A10 koşusunun var olan karelerini (<c>A10_&lt;adım&gt;_&lt;TR|EN&gt;</c>) kart adıyla kopyalar (Rev3 klasörü yalnız
    /// okunur); kaynak sütununa “Rev3 A10 kopyası · tarih” yazılır;</item>
    /// <item><c>dizin</c>: yalnız index.html.</item>
    /// </list>
    /// Canlı durum (Play): <see cref="CaptureNow"/> açık durumu karta yazar ve aynı karede okunurluk satırlarını toplar
    /// (<see cref="SiginakTextScan.ScanLiveAll"/> <c>rev6:&lt;kart&gt;</c> etiketiyle + <see cref="Rev6Legibility.RecordLiveFeatures"/>).
    /// Kart dizininde ulaşılamayan kartlar dizinde “henüz yok · Aşama n” görünür.
    /// </summary>
    public static class Rev6Captures
    {
        public const string StatusPath = "Temp/rev6_kareler.txt";
        /// <summary>Karelerin kaynak listesi (taban ad TAB kaynak), çıktı klasöründe.</summary>
        public const string ManifestName = "kaynaklar.tsv";
        /// <summary>Kit sayfalarının taban planı (RaidKitPreview.MenuPage ile aynı oda).</summary>
        const uint KitPlanSeed = 20261102;

        static Rev6StepRunner current;

        [MenuItem("Corrigible/Rev6/Kareler/Kit ve model sayfaları")]
        static void MenuKit() => Debug.Log("[Rev6] " + Start("kit"));

        [MenuItem("Corrigible/Rev6/Kareler/Oda pozları (3B, Edit)")]
        static void MenuRoom() => Debug.Log("[Rev6] " + Start("oda3b"));

        [MenuItem("Corrigible/Rev6/Kareler/Rev3 karelerinden topla")]
        static void MenuRev3() => Debug.Log("[Rev6] " + Start("rev3"));

        [MenuItem("Corrigible/Rev6/Kareler/Dizini yaz")]
        static void MenuIndex() => Debug.Log("[Rev6] " + WriteIndex());

        /// <summary>Oturumu başlatır: <c>kit</c>, <c>oda3b</c>, <c>rev3</c>, <c>dizin</c> ya da <c>hepsi</c> (Edit'te üçü + dizin). Bitince dizin yazılır.</summary>
        public static string Start(string session, string outDir = null, string only = null)
        {
            if (current != null && current.Running) return "koşu sürüyor · " + StatusPath;
            var runner = Build(session, outDir, only, out string error);
            if (runner == null) return error;
            current = runner;
            return runner.Start();
        }

        /// <summary><see cref="Start"/> ile aynı, tek seferde (uzun zaman aşımlı eval).</summary>
        public static string RunNow(string session, string outDir = null, string only = null)
        {
            var runner = Build(session, outDir, only, out string error);
            return runner == null ? error : runner.RunAll();
        }

        public static string Status() => Rev6StepRunner.ReadStatus(StatusPath);

        public static string Stop() => current != null ? current.Stop() : "koşu yok";

        /// <summary>Oturumların adımları (bilgi).</summary>
        public static string Sessions() => string.Join("\n", new[] { "kit", "oda3b", "rev3" }.Select(s =>
            s + ": " + string.Join(" ", Rev6CardMap.Table.Where(x => SessionOf(x) == s).Select(x => x.Card))));

        static string SessionOf(Rev6CardMap.Source s)
        {
            switch (s.Kind)
            {
                case Rev6CardMap.Kind.KitPage:
                case Rev6CardMap.Kind.ModelFamily: return "kit";
                case Rev6CardMap.Kind.RoomPose: return "oda3b";
                case Rev6CardMap.Kind.Rev3Step: return "rev3";
                default: return null;
            }
        }

        static Rev6StepRunner Build(string session, string outDir, string only, out string error)
        {
            error = null;
            string dir = outDir ?? Rev6Paths.FramesDir;
            try { Rev6Paths.Guard(dir); }
            catch (InvalidOperationException e) { error = e.Message; return null; }
            session = (session ?? "").Trim().ToLowerInvariant();
            var picks = string.IsNullOrWhiteSpace(only) ? null : new HashSet<string>(only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            bool Pick(Rev6CardMap.Source s) => picks == null || picks.Contains(s.Card);
            var sessions = session == "hepsi" ? new[] { "rev3", "kit", "oda3b" } : new[] { session };
            if (sessions.Any(s => s != "kit" && s != "oda3b" && s != "rev3" && s != "dizin"))
            {
                error = "oturum yok: " + session + " (kit, oda3b, rev3, dizin, hepsi)\n" + Sessions();
                return null;
            }
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            if (playing && sessions.Any(s => s == "kit" || s == "oda3b"))
            {
                error = "kit ve oda3b Edit modda koşar (Play kapalı olmalı); Play'de CaptureNow(kart) kullan";
                return null;
            }
            var runner = new Rev6StepRunner("Rev6/Kareler · " + session, StatusPath);
            runner.Add("klasör", () => { Directory.CreateDirectory(dir); return dir; });
            foreach (var s in sessions)
            {
                if (s == "rev3")
                    foreach (var src in Rev6CardMap.Table.Where(x => x.Kind == Rev6CardMap.Kind.Rev3Step && Pick(x)))
                        runner.Add(src.Card + " ← Rev3 " + src.Step, () => CopyRev3(src, dir));
                if (s == "kit")
                {
                    foreach (var src in Rev6CardMap.Table.Where(x => x.Kind == Rev6CardMap.Kind.KitPage && Pick(x)))
                        runner.Add(src.Card + " kit sayfası", () => KitPage(src, dir));
                    var families = Rev6CardMap.Table.Where(x => x.Kind == Rev6CardMap.Kind.ModelFamily && Pick(x)).ToList();
                    if (families.Count > 0) runner.Add("model aileleri", () => ModelFamilies(families, dir));
                }
                if (s == "oda3b")
                    foreach (var src in Rev6CardMap.Table.Where(x => x.Pose != null && x.Lang == "tr" && (x.Kind == Rev6CardMap.Kind.RoomPose || x.Kind == Rev6CardMap.Kind.Rev3Step) && Pick(x)))
                        runner.Add(src.Card + " 3B " + src.Pose, () => RoomPose(src, dir));
            }
            runner.OnFinish(() => WriteIndex(dir));
            return runner;
        }

        // ---------------------------------------------------------------- adımlar

        static string Manifest(string dir) => Path.Combine(dir, ManifestName);

        /// <summary>Manifest'e (taban ad → kaynak) yazar; aynı adın eski satırı değişir.</summary>
        static void Note(string dir, string key, string source)
        {
            string path = Manifest(dir);
            var lines = File.Exists(path) ? File.ReadAllLines(path).Where(l => !l.StartsWith(key + "\t")).ToList() : new List<string>();
            lines.Add(key + "\t" + source.Replace('\t', ' ').Replace('\n', ' '));
            lines.Sort(StringComparer.Ordinal);
            File.WriteAllLines(path, lines);
        }

        /// <summary>Aynı taban adlı eski kareyi (öteki uzantı) siler: dizin tek kareyi göstersin.</summary>
        static void ClearOther(string dir, string key, string keepExt)
        {
            foreach (var ext in Rev6FrameIndex.Extensions)
            {
                if (ext == keepExt) continue;
                string other = Path.Combine(dir, key + ext);
                if (File.Exists(other)) File.Delete(other);
            }
        }

        static string CopyRev3(Rev6CardMap.Source src, string dir)
        {
            string stem = Path.Combine(Rev3CaptureSet.OutDir, Rev6CardMap.Rev3ShotBase(src.Step, src.Lang));
            string from = Rev6FrameIndex.Extensions.Select(e => stem + e).FirstOrDefault(File.Exists);
            if (from == null) return "Rev3 karesi yok: " + stem + ".{png,jpg} (Rev3CaptureSet koşusu gerekir)";
            string ext = Path.GetExtension(from).ToLowerInvariant();
            string to = Path.Combine(dir, src.Card + ext);
            File.Copy(from, to, true);
            ClearOther(dir, src.Card, ext);
            Note(dir, src.Card, "Rev3 A10 kopyası (" + src.Step + " " + src.Lang.ToUpperInvariant() + ", " + File.GetLastWriteTime(from).ToString("yyyy-MM-dd") + ")");
            return Path.GetFileName(from) + " → " + to;
        }

        static string KitPage(Rev6CardMap.Source src, string dir)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
            if (lib == null) return "parça kütüphanesi yok: " + RaidKitPreview.LibraryPath;
            var ids = src.Kits.Length == 1 && src.Kits[0] == "*"
                ? new[] { "default" }.Concat((lib.kits ?? new RaidRoomKit[0]).Where(k => k != null).Select(k => k.id)).ToList()
                : src.Kits.ToList();
            var kits = ids.Select(lib.KitById).ToList();
            var B = RaidKitPreview.RoomSample(KitPlanSeed, Corrigible.Core.RaidMaps.Grid);
            string key = Rev6CardMap.AppNames(CardOf(src.Card))[0];
            string temp = "Temp/rev6_kit_" + key + ".png";
            RaidKitPreview.PageKits(B, kits, temp);
            string to = Path.Combine(dir, key + ".png");
            File.Copy(temp, to, true);
            ClearOther(dir, key, ".png");
            Note(dir, key, "kit sayfası (" + string.Join(", ", ids) + "; şebeke giriş odası, Edit)");
            return to;
        }

        static string ModelFamilies(List<Rev6CardMap.Source> families, string dir)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) return "atlandı: kaydedilmemiş sahne var (" + SceneManager.GetSceneAt(i).name + "); model sayfası boş sahne açar";
            var setup = EditorSceneManager.GetSceneManagerSetup();
            // Adsız sahne geri yüklenemez: kullanıcı boş sahnede kalmasın
            if (setup.Any(s => string.IsNullOrEmpty(s.path))) return "atlandı: adsız sahne açık; model sayfası sahne düzenini değiştirir";
            var done = new List<string>();
            try
            {
                foreach (var src in families)
                {
                    string key = Rev6CardMap.AppNames(CardOf(src.Card))[0];
                    string to = Path.Combine(dir, key + ".jpg");
                    string result = Rev3ModelSheet.RenderFamily(src.Family, false, to);
                    if (!File.Exists(to)) { done.Add(src.Card + ": " + result); continue; }
                    ClearOther(dir, key, ".jpg");
                    Note(dir, key, "model ailesi " + src.Family + " (bugünkü modeller, TR örnek, Edit)");
                    done.Add(src.Card + " → " + to);
                }
            }
            finally
            {
                if (setup.Length > 0 && setup.All(s => !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            return string.Join(" · ", done);
        }

        static string RoomPose(Rev6CardMap.Source src, string dir)
        {
            if (UnityEngine.Object.FindFirstObjectByType<SiginakCameraRig>(FindObjectsInactive.Include) == null) return "atlandı: SiginakCameraRig yok (DeskGame açık mı?)";
            bool main = src.Kind == Rev6CardMap.Kind.RoomPose;
            string key = (main ? "" : "3b/") + src.Card;
            string to = Path.GetFullPath(Path.Combine(dir, key + ".png"));
            Directory.CreateDirectory(Path.GetDirectoryName(to) ?? dir);
            // SiginakCapture.Render dosya adını kendi klasörüyle birleştirir; tam yol verilince Path.Combine onu olduğu gibi kullanır
            string result = SiginakCapture.Render(src.Pose, to);
            if (!File.Exists(to)) return "FAIL " + result;
            Note(dir, key, src.Pose + " pozu (3B, Overlay'siz, Edit)");
            return result;
        }

        static Rev6CardMap.Card CardOf(string id) =>
            Rev6CardMap.LoadCards().FirstOrDefault(c => c.Id == id) ?? new Rev6CardMap.Card { Id = id, Title = "", Images = new string[0] };

        // ---------------------------------------------------------------- canlı

        /// <summary>
        /// Açık durumun karesi (Play ya da Edit; 1920×1080, Overlay dahil, <see cref="CorrigibleDebug.Capture"/>) kartın adıyla. EN dilinde,
        /// kartın kendi EN kartı yoksa <c>en/&lt;kart&gt;.png</c>'ye yazar (dizine girmez). Play'de aynı karede okunurluk satırları toplanır
        /// (<c>rev6:&lt;kart&gt;</c>). Durumu çağıran kurar (ör. Rev3 adımlarının fikstürleri, el ile).
        /// </summary>
        public static string CaptureNow(string card, string outDir = null)
        {
            if (string.IsNullOrWhiteSpace(card)) return "kart gerekli";
            string dir = outDir ?? Rev6Paths.FramesDir;
            try { Rev6Paths.Guard(dir); }
            catch (InvalidOperationException e) { return e.Message; }
            bool english = Corrigible.Core.Loc.Lang == Corrigible.Core.Loc.English;
            var cards = Rev6CardMap.LoadCards();
            bool hasEnCard = cards.Any(c => c.Id == card + "-EN");
            string key = english && !card.EndsWith("-EN") && hasEnCard ? card + "-EN" : card;
            bool sideEn = english && !key.EndsWith("-EN");
            string file = Path.Combine(dir, (sideEn ? "en/" : "") + key + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(file) ?? dir);
            string scan = "-";
            if (EditorApplication.isPlaying)
            {
                try
                {
                    scan = SiginakTextScan.ScanLiveAll(Camera.main, Rev6Legibility.LiveTagPrefix + key);
                    Rev6Legibility.RecordLiveFeatures(Rev6Legibility.LiveTagPrefix + key);
                }
                catch (Exception e) { scan = "tarama hatası: " + e.Message; }
            }
            string shot = CorrigibleDebug.Capture(file);
            if (!sideEn)
            {
                ClearOther(dir, key, ".png");
                Note(dir, key, (EditorApplication.isPlaying ? "canlı" : "Edit") + " kare (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
            }
            return shot + " · " + scan;
        }

        /// <summary>Dizini (index.html) yazar.</summary>
        public static string WriteIndex(string outDir = null)
        {
            string dir = outDir ?? Rev6Paths.FramesDir;
            Rev6Paths.Guard(dir);
            return Rev6FrameIndex.Write(dir, Manifest(dir), Rev6Legibility.DefaultLivePath);
        }
    }
}
