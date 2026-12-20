using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// "Rev6/Kareleri çek" (PROMPT_rev6_ek4 §3.1): Ek 4 kartlarının 1920×1080 kareleri <see cref="Rev6Paths.Ek4FramesDir"/>'e,
    /// kart adlarıyla (<c>unity/&lt;kart&gt;.png</c>). Bugünkü yolu genişletir: her kartın durumu, pozu ve dili Revizyon 3 yakalama setinin
    /// adımıyla kurulur (<see cref="Rev3CaptureSet"/>; kart → adım eşlemesi <see cref="Rev6CardMap"/>), kare oradan kart adıyla kopyalanır.
    /// Set zincir boyunca yalıtılır (<see cref="Rev3CaptureSet.Isolate"/>): kareleri ve dil ölçümleri <see cref="RawDir"/>'e gider, Revizyon 3
    /// kanıtına (screens_unity_rev3, A10_dil_olcumleri.json) hiçbir şey yazılmaz.
    /// Zincir Edit modda başlar ve kendini sürer: her iş (sahne, oturum, dil) kendi Play oturumunda koşar; etki alanı yeniden yüklense de
    /// durum <c>SessionState</c>'te kalır. Başlamadan: açık sahnelerin hiçbiri kirli olmamalı (kaydetmez, atmaz); oyuncunun kaydı korunur
    /// (test deposu <c>Temp/ek4_depo</c>, sonunda eski değerine döner); Game görünümü 1920×1080. Bitince açık sahneler geri yüklenir.
    /// Edit modda çekilen kart: Baskin-ortamlari (Ek 4 · E5 B4k'dan beri tasarımın 3 × 3 sayfası, <see cref="Rev6Ek4KitDesignPage"/>). Baskın kartları R01–R10 (R05, R06, R10
    /// dahil) Ek 4 · E5 adım B1'den beri senaryo adımlarıyla (S01–S10, <see cref="Rev6Ek4RaidScenes"/>); eşlemesiz kart "henüz yok" yazılır. M3-4, M3 adımının dördüncü karesidir (M3d: DeskGame'in kısa dönüşü; Ek 4 · E2 adım 0b). Karesi alınamayan kart sonda bir kez yeniden denenir. Play'i kullanıcı kapatırsa
    /// ya da "Kareleri çekmeyi durdur" seçilirse zincir durur; bitiş (sahneler, test deposu) Play tamamen kapanınca yapılır. Durum
    /// <see cref="StatusPath"/>'tedir; son satır "bitti" ile başlar.
    /// <para>Ek5-A8b: Ek 5 çağrı yolu <see cref="StartEk5"/> (kartlar Ek 5 paketinin <c>hedef/</c>'inden, çıktı varsayılanı
    /// <see cref="Rev6Paths.Ek5FramesDir"/>). <see cref="Start"/>'ta çıkış klasörü verilmezse her kart kendi klasörüne gider
    /// (<see cref="Rev6CardMap.FramesDirOf"/>: R01–R10 ve R02-EN Ek 5'inkine). <c>hud: false</c> ("hud: off", PROMPT_rev6_ek5 :866 "önce
    /// yalnız 3B"): kare çekilirken ekran üstü tuvallerin hepsi kapalı (<see cref="WithHud{T}"/>), kare adı kart + <see cref="HudOffSuffix"/>.</para>
    /// </summary>
    [InitializeOnLoad]
    public static class Rev6Ek4Capture
    {
        public const string StatusPath = "Temp/ek4_kareler.txt";
        public const string GirisScene = "Assets/Corrigible/Desk/Scenes/Giris.unity";
        public const string DeskScene = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string StateKey = "Corrigible.Ek4Capture";
        const string StorageKey = "Corrigible.TestStorage";
        const string StorageDir = "Temp/ek4_depo";
        /// <summary>Rev3 setinin bu zincirdeki ham çıktısı (kareler, gri kareler, dil ölçümleri); Rev3 kanıtına yazılmaz.</summary>
        public const string RawDir = "Temp/ek4_rev3";
        const float JobTimeout = 900f;
        /// <summary>Play'e girdikten sonra işe başlamadan en az bu kadar beklenir (açılış dizisi ve sahne kurulumu otursun).</summary>
        const float SettleSeconds = 3f;

        /// <summary>Bir kartın kaynağı: Rev3 adımı ve dili; ya da Edit modda kit sayfası; ya da yer kartı (Ek5-G8b: Edit modda
        /// <see cref="Rev6Ek4RaidScenes.Apply"/>, bu zincir çekmez); ya da yok.</summary>
        public sealed class CardSource
        {
            public string Card, Step, Lang, Note;
            /// <summary>Adımın yazdığı karenin adı (çoğunlukla adımın kendisi; M3 adımı M3, M3b, M3c yazar).</summary>
            public string Shot;
            public bool Kit, Missing;
            /// <summary>Ek5-G8b: yer kartı (<see cref="Rev6CardMap.Kind.Place"/>); eksik değil, Play zincirinin işi de değil.</summary>
            public bool Place;
        }

        /// <summary>Ek 4 dizisinin kareleri (M3 hedefi bir dizi panosu; doğrulama dört anlık kareyle, §4.6). Dördü de M3 adımının karesi:
        /// M3-4 = M3d, menüden KAYITTAN DEVAM'ın DeskGame'deki kısa dönüşü (Ek 4 · E2 adım 0b; eskiden ayrı oturumun K1a kopyasıydı).
        /// Ek 4 · E3 adım 0b: hedefi olmayan ölçüm ve bilgi kareleri (K1i, ER1k, S6r, FIN-sicil = FR3'ün FR3s karesi).</summary>
        static readonly (string card, string step, string shot, string lang)[] Extra =
        {
            ("M3-1", "M3", "M3", "tr"), ("M3-2", "M3", "M3b", "tr"), ("M3-3", "M3", "M3c", "tr"), ("M3-4", "M3", "M3d", "tr"),
            // Ek 4 · E3 adım 0b: ölçüm ve bilgi kareleri (paketin hedefinde yok): İFŞA 2/6 (3b'nin ölçümü), kapalı satırın stili (ER1'in
            // kopyası), gerçek V.014 fişi, son raporun SİCİL sayfası (FR3'ün ikinci karesi; Q9)
            ("K1i", "K1i", "K1i", "tr"), ("ER1k", "ER1k", "ER1k", "tr"), ("S6r", "S6r", "S6r", "tr"), ("FIN-sicil", "FR3", "FR3s", "tr"),
            // Ek 4 · E3 1d düzeltmesi: rehberin "counters" adımı EN'de (K1-rehber'in EN eşi; paketin hedefinde yok, bilgi ve ölçüm)
            ("K1r-EN", "K1r", "K1r", "en"),
            // Ek 4 · E3 adım 2 (CRT ayağın üstünde): CRT pozu K5a (C1) ve baskın kurulmuşken K5a'daki HAT AÇILIYOR ekranı (C3); ikisi de
            // paketin hedefinde yok, CRT taşınınca ekran yerelinde aynı kalmalı (önce ↔ sonra ölçümü)
            ("K5a", "C1", "C1", "tr"), ("K5a-baskin", "C3", "C3", "tr"),
            // Ek 4 · E4 adım 0b: son şalterin bilgi kareleri (KLSa 12/12 amber, çekilebilir; EN taşma denetimi; KLSp 12/12'nin baskını
            // kazanıldı, ödül bekliyor) ve E4'ün tabanındaki bilgi kareleri (K1a kapı köşesi, S73; üzerine gelme etiketli K3a, K4m, K4n:
            // nötr imleçte etiket kaybı denetimi). Hiçbirinin paketin hedefinde karesi yok.
            ("KLSa", "KLSa", "KLSa", "tr"), ("KLSa-EN", "KLSa", "KLSa", "en"), ("KLSp", "KLSp", "KLSp", "tr"),
            ("K1a", "K1a", "K1a", "tr"), ("K3a", "K3a", "K3a", "tr"), ("K4m", "K4m", "K4m", "tr"), ("K4n", "K4n", "K4n", "tr"),
        };

        /// <summary>
        /// Ek 4 kartları (paketin hedef/ klasörü) ve M3-1…4; her birinin kaynağı. Ek5-A8b: <paramref name="package"/>
        /// <see cref="Rev6Paths.Ek5Package"/> ise Ek 5 paketinin hedef/ kartları (Ek 4'ün ölçüm ve bilgi kareleri, <c>Extra</c>, eklenmez);
        /// null ya da başka değer: Ek 4.
        /// </summary>
        public static List<CardSource> Cards(string package = null)
        {
            bool ek5 = package == Rev6Paths.Ek5Package;
            var list = new List<CardSource>();
            string hedef = Path.Combine(ek5 ? Rev6Paths.Ek5Package : Rev6Paths.Ek4Package, "hedef");
            var names = Directory.Exists(hedef)
                ? Directory.GetFiles(hedef, "*.png").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToList()
                : new List<string>();
            foreach (var card in names)
            {
                if (card == "M3") continue; // dizi panosu: M3-1…4 ile doğrulanır
                var src = Rev6CardMap.For(card);
                if (src == null) list.Add(new CardSource { Card = card, Missing = true, Note = "eşleme yok" });
                else if (src.Kind == Rev6CardMap.Kind.Rev3Step) list.Add(new CardSource { Card = card, Step = src.Step, Shot = src.Step, Lang = src.Lang, Note = src.Note });
                else if (src.Kind == Rev6CardMap.Kind.KitPage) list.Add(new CardSource { Card = card, Kit = true, Note = src.Note });
                else if (src.Kind == Rev6CardMap.Kind.Place) list.Add(new CardSource { Card = card, Place = true, Note = Rev6CardMap.SourceText(src) + " · " + src.Note });
                else list.Add(new CardSource { Card = card, Missing = true, Note = Rev6CardMap.PendingText(src) + " (" + src.Note + ")" });
            }
            if (!ek5)
                foreach (var (card, step, shot, lang) in Extra) list.Add(new CardSource { Card = card, Step = step, Shot = shot, Lang = lang, Note = "M3 dizisi" });
            return list;
        }

        // ---------------------------------------------------------------- HUD kapalı kare (Ek5-A8b, "hud: off")

        /// <summary>HUD kapalı karenin adı: kart + bu ek (plan Ek5-B7: <c>unity/R02_3B.png</c>); HUD'lu kareyle (<c>R02.png</c>) karışmaz.</summary>
        public const string HudOffSuffix = "_3B";

        /// <summary>
        /// Ek5-A8b · "hud: off" (PROMPT_rev6_ek5 :866 "önce yalnız 3B: HUD kapalı çek"; sahne3b §2.5): açık sahnelerdeki etkin, kök,
        /// ekran üstü (Screen Space Overlay) tuvallerin <c>Canvas</c> bileşenini kapatır ve kapattıklarını döndürür. Baskında
        /// RaidHUDCanvas (HUD; üstündeki köprü ve komutlar çalışmaya devam eder, yalnız çizim kapanır), RaidPanelCanvas, RaidIntentCanvas,
        /// WorldLabels ve oda tuvalleri: tasarımın 3B karesi (b7/board7.js) ne HUD'u (ui7) ne ekran katmanını (sr7: niyet okları, etiketler)
        /// taşır. Kameraya bağlı tuvaller (BoardBackground) 3B'nin parçasıdır, dokunulmaz (kamerası boş olanı Unity ekran üstü çizer ve
        /// <c>renderMode</c>'u Overlay döner: o da kapanır). Etkin iç içe tuvaller de kapanır (kökün <c>Canvas</c>'ı kapanınca iç içe tuval
        /// kendi başına kök olup çizilebilir). Küme hiçbiri kapanmadan seçilir. GameObject kapatılmaz (OnDisable yok).
        /// </summary>
        public static List<Canvas> HideOverlays()
        {
            var hidden = new List<Canvas>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c == null || !c.enabled) continue;
                var root = c.rootCanvas;
                if (root == null || !root.enabled || root.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                hidden.Add(c);
            }
            foreach (var c in hidden) c.enabled = false;
            return hidden;
        }

        /// <summary>Ek5-A8b: <see cref="HideOverlays"/>'un kapattığı tuvalleri geri açar (yok edilmiş olanı atlar); açılan sayı.</summary>
        public static int RestoreOverlays(IEnumerable<Canvas> hidden)
        {
            int n = 0;
            if (hidden == null) return 0;
            foreach (var c in hidden)
                if (c != null) { c.enabled = true; n++; }
            return n;
        }

        /// <summary>
        /// Ek5-A8b: <paramref name="shot"/>'ı HUD açık (<paramref name="hud"/> true; dokunmaz) ya da kapalı çeker. Kapalıyken tuvaller
        /// yalnız çekim boyunca kapanır ve <c>finally</c>'de geri açılır: çekim atsa da HUD açık kalmaz.
        /// </summary>
        public static T WithHud<T>(bool hud, Func<T> shot)
        {
            if (shot == null) throw new ArgumentNullException(nameof(shot));
            if (hud) return shot();
            var hidden = HideOverlays();
            try { return shot(); }
            finally { RestoreOverlays(hidden); }
        }

        // ---------------------------------------------------------------- durum

        [Serializable]
        sealed class Job
        {
            public string scene, session, lang, ids;
            public string[] cards;
        }

        [Serializable]
        sealed class State
        {
            public List<Job> jobs = new List<Job>();
            public int index = -1;
            /// <summary>open: sahneyi aç ve Play'e gir · entering · wait: Play'de birkaç kare bekle · run: Rev3 oturumu sürüyor · exiting · edit: Edit işleri · finishing: Play'den çıkıp bitir · done.</summary>
            public string phase = "";
            /// <summary>Çıkış klasörü; null ya da boş (JsonUtility'den dönüşte): her kart kendi klasörüne (<see cref="Rev6CardMap.FramesDirOf"/>, Ek5-A8b).</summary>
            public string outDir;
            /// <summary>Ek5-A8b: kartların paketi (null: Ek 4; <see cref="Rev6Paths.Ek5Package"/>: Ek 5); yeniden denemede aynı liste.</summary>
            public string package;
            /// <summary>Ek5-A8b: false ise kareler HUD kapalı ("hud: off", <see cref="WithHud{T}"/>), adı kart + <see cref="HudOffSuffix"/>.</summary>
            public bool hud = true;
            public string[] scenes;
            public string activeScene;
            public string prevStorage;
            public bool hadStorage;
            public string finishReason;
            public double phaseStart;
            public long jobStartTicks;
            public List<string> kitCards = new List<string>();
            public List<string> missing = new List<string>();
            public List<string> log = new List<string>();
            /// <summary>Karesi alınamayan kartlar; zincirin sonunda bir kez yeniden denenir (ilk adımın zamanlaması, ör. "K4'e varılmadı").</summary>
            public List<string> failedCards = new List<string>();
            /// <summary>Bu zincirde karesi alınan kartlar.</summary>
            public List<string> doneCards = new List<string>();
            public bool retried;
            public int ok, fail;
            /// <summary>Kanıt yollarının çekimden önceki git durumu (<see cref="EvidenceStatus"/>); null: git okunamadı, bekçi kapalı.</summary>
            public List<string> evidenceBefore;
            public bool evidenceOff;
        }

        static State state;
        static int waitFrames;

        static Rev6Ek4Capture()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static State Load()
        {
            if (state != null) return state;
            string json = SessionState.GetString(StateKey, "");
            state = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<State>(json);
            return state;
        }

        static void Save()
        {
            if (state == null) SessionState.EraseString(StateKey);
            else SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }

        static void Line(string s)
        {
            if (state == null) return;
            state.log.Add(DateTime.Now.ToString("HH:mm:ss") + " " + s);
            Save();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StatusPath) ?? "Temp");
                File.WriteAllText(StatusPath, string.Join("\n", state.log) + "\n");
            }
            catch (Exception e) { Debug.LogWarning("Ek4 durum dosyası: " + e.Message); }
        }

        public static string Status() => File.Exists(StatusPath) ? File.ReadAllText(StatusPath) : "henüz koşu yok";

        // ---------------------------------------------------------------- kanıt bekçisi (Ek 4 · E4 adım 0a, plan §0.1, test_arac §2.4)

        /// <summary>
        /// Kanıt yoklamasının yolları: <see cref="Rev6Paths.Evidence"/> (Revizyon 3 kökleri, Rev6 kare klasörü, <c>Docs/UI_Rev5</c>, Ek 4
        /// paketinin hedef/capalar/sahne klasörleri), ham dışa aktarım klasörü <c>Assets/Corrigible/Desk/raw</c> ve
        /// <c>Docs/SIMULASYON-DONUSUMU-TASARIMI.md</c>. Elle yapılan üç denetimin (58 satır, kareler klasörünün tek satırı, 0 satır) yol kümesi.
        /// </summary>
        public static readonly string[] EvidencePaths =
            Rev6Paths.Evidence.Concat(new[] { "Assets/Corrigible/Desk/raw", DocsPaths.Root + "/SIMULASYON-DONUSUMU-TASARIMI.md" }).ToArray();

        /// <summary>
        /// Kanıt yollarının durumu, sıralı satırlar (saf okuma): <c>git status --porcelain --untracked-files=all</c>. İzlenmeyen dosyaların
        /// (<c>??</c>; Ek 4 paketi ve A10 kareleri izlenmiyor, git içeriklerinin değişmesini görmez) satırına boyut ve değişme zamanı eklenir:
        /// üzerine yazılan izlenmeyen kare de fark verir. Git okunamazsa null ve <paramref name="error"/>.
        /// <para>Git deposunun dışındaki yollar (<see cref="DocsPaths.Root"/>; git "outside repository" der) dosya dosya okunur ve izlenmeyen
        /// dosya gibi yazılır: <c>?? yol · boyut · zaman</c> (<see cref="AppendOutside"/>).</para>
        /// </summary>
        public static List<string> EvidenceStatus(out string error)
        {
            error = null;
            string root = Path.GetFullPath(".");
            string git = File.Exists("/usr/bin/git") ? "/usr/bin/git" : "git";
            var args = new StringBuilder("--no-optional-locks -c core.quotePath=false -C \"" + root + "\" status --porcelain --untracked-files=all --");
            var outside = new List<string>();
            foreach (var p in EvidencePaths)
            {
                if (InsideProject(p, root)) args.Append(" \"").Append(p).Append('"');
                else outside.Add(p);
            }
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo(git, args.ToString())
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };
                info.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
                using (var proc = System.Diagnostics.Process.Start(info))
                {
                    string output = proc.StandardOutput.ReadToEnd();
                    string err = proc.StandardError.ReadToEnd();
                    if (!proc.WaitForExit(20000)) { try { proc.Kill(); } catch (Exception) { } error = "git 20 s içinde bitmedi"; return null; }
                    if (proc.ExitCode != 0) { error = "git çıkış " + proc.ExitCode + ": " + err.Trim(); return null; }
                    var lines = new List<string>();
                    foreach (var raw in output.Split('\n'))
                    {
                        string line = raw.TrimEnd('\r');
                        if (line.Length == 0) continue;
                        if (line.StartsWith("?? "))
                        {
                            string rel = line.Substring(3).Trim('"');
                            var fi = new FileInfo(Path.Combine(root, rel));
                            if (fi.Exists) line += " · " + fi.Length + " · " + fi.LastWriteTimeUtc.Ticks;
                        }
                        lines.Add(line);
                    }
                    foreach (var p in outside) AppendOutside(p, lines);
                    lines.Sort(StringComparer.Ordinal);
                    return lines;
                }
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; return null; }
        }

        static bool InsideProject(string path, string root) =>
            Path.GetFullPath(path).Replace('\\', '/').StartsWith(root.Replace('\\', '/').TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase);

        /// <summary>Git'in görmediği dosya ya da klasörün satırları (saf okuma). Finder'ın klasöre bakınca yazdığı <c>.DS_Store</c> kanıt sayılmaz.</summary>
        static void AppendOutside(string path, List<string> lines)
        {
            var files = File.Exists(path) ? new[] { path }
                : Directory.Exists(path) ? Directory.GetFiles(path, "*", SearchOption.AllDirectories) : Array.Empty<string>();
            foreach (var file in files)
            {
                var fi = new FileInfo(file);
                if (fi.Name == ".DS_Store") continue;
                lines.Add("?? " + file.Replace('\\', '/') + " · " + fi.Length + " · " + fi.LastWriteTimeUtc.Ticks);
            }
        }

        /// <summary>
        /// İki kanıt durumunun farkı (saf): yalnız öncekinde olan satırlar "- " ile, yalnız sonrakinde olanlar "+ " ile, sıralı. Boş liste:
        /// kanıt değişmedi. Sıra önemsiz; yinelenen satırlar sayılarıyla karşılaştırılır.
        /// </summary>
        public static List<string> EvidenceDelta(IEnumerable<string> before, IEnumerable<string> after)
        {
            var a = (before ?? Enumerable.Empty<string>()).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var b = (after ?? Enumerable.Empty<string>()).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var delta = new List<string>();
            foreach (var kv in a) for (int i = b.TryGetValue(kv.Key, out var n) ? n : 0; i < kv.Value; i++) delta.Add("- " + kv.Key);
            foreach (var kv in b) for (int i = a.TryGetValue(kv.Key, out var n) ? n : 0; i < kv.Value; i++) delta.Add("+ " + kv.Key);
            delta.Sort(StringComparer.Ordinal);
            return delta;
        }

        /// <summary>Kanıtı çekimin başındaki hâliyle karşılaştırır; fark varsa satırları durum dosyasına yazar ve true döner.</summary>
        static bool EvidenceChanged(string when)
        {
            if (state == null || state.evidenceOff || state.evidenceBefore == null) return false;
            var now = EvidenceStatus(out var error);
            if (now == null) { Line("UYARI kanıt bekçisi (" + when + "): git okunamadı: " + error); return false; }
            var delta = EvidenceDelta(state.evidenceBefore, now);
            if (delta.Count == 0) return false;
            Line("KANIT DEĞİŞTİ (" + when + ") · " + delta.Count + " satır");
            foreach (var d in delta.Take(40)) Line("     " + d);
            return true;
        }

        public static bool Running => Load() != null && state.phase != "done";

        // ---------------------------------------------------------------- başlat / durdur

        [MenuItem("Corrigible/Rev6/Kareleri çek (Ek 4)")]
        static void Menu() => Debug.Log("[Ek4] " + Start());

        [MenuItem("Corrigible/Rev6/Kareleri çekmeyi durdur (Ek 4)")]
        static void MenuStop() => Debug.Log("[Ek4] " + Stop());

        [MenuItem("Corrigible/Rev6/Kareleri çek (Ek 5)")]
        static void MenuEk5() => Debug.Log("[Ek5] " + StartEk5());

        /// <summary>
        /// Zinciri başlatır (Edit modda). <paramref name="only"/>: virgülle kart adları (boşsa hepsi). Hemen döner; ilerleme
        /// <see cref="StatusPath"/>. Kartlar Ek 4 paketinden. <paramref name="outDir"/> verilmezse her kart kendi klasörüne
        /// (<see cref="Rev6CardMap.FramesDirOf"/>; Ek5-A8b'den beri R01–R10 ve R02-EN <see cref="Rev6Paths.Ek5FramesDir"/>'e, öbürleri
        /// <see cref="Rev6Paths.Ek4FramesDir"/>'e). <paramref name="hud"/> false: HUD kapalı kare ("hud: off", <see cref="WithHud{T}"/>).
        /// </summary>
        public static string Start(string only = null, string outDir = null, bool hud = true) => StartChain(null, only, outDir, hud);

        /// <summary>
        /// Ek5-A8b · Ek 5'in çağrı yolu: kartlar Ek 5 paketinin <c>hedef/</c>'inden (R01–R10, R02-EN, K4, A…, E…, AK…, TK, EK, MDL-rev8;
        /// eşlemesizler "YOK" yazılır), çıktı varsayılanı <see cref="Rev6Paths.Ek5FramesDir"/>. Ara turlar için <paramref name="outDir"/>
        /// (<c>Temp/ek5/&lt;adım&gt;/&lt;tur&gt;/</c>). <paramref name="hud"/> false: HUD kapalı kare (Ek5-B7'nin R02'si).
        /// </summary>
        public static string StartEk5(string only = null, string outDir = null, bool hud = true) =>
            StartChain(Rev6Paths.Ek5Package, only, string.IsNullOrEmpty(outDir) ? Rev6Paths.Ek5FramesDir : outDir, hud);

        /// <summary>
        /// Kartın karesinin klasörü: zincirin çıkış klasörü ya da (verilmediyse) kartın kendi klasörü. Durum Play'e girerken JsonUtility'den
        /// geçer ve boş dizgi null'u da temsil eder (JsonUtility null dizgiyi "" yazar): ikisi de "verilmedi".
        /// </summary>
        static string OutDirFor(string card) => string.IsNullOrEmpty(state?.outDir) ? Rev6CardMap.FramesDirOf(card) : state.outDir;

        /// <summary>Kartın karesinin yolu (HUD kapalıyken ad <see cref="HudOffSuffix"/> ekli).</summary>
        static string FramePath(string card, string extension = ".png") =>
            Path.Combine(OutDirFor(card), card + (state != null && !state.hud ? HudOffSuffix : "") + extension);

        static string StartChain(string package, string only, string outDir, bool hud)
        {
            if (Running) return "koşu sürüyor · " + StatusPath;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Edit modda başlat (Play kapalı olmalı)";
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isDirty) return "başlamadı: kaydedilmemiş sahne var (" + s.name + "); zincir sahne açar";
                if (string.IsNullOrEmpty(s.path)) return "başlamadı: adsız sahne açık; zincir sahne düzenini geri yükleyemez";
            }

            var picks = string.IsNullOrWhiteSpace(only) ? null : new HashSet<string>(only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            var cards = Cards(package).Where(c => picks == null || picks.Contains(c.Card)).ToList();
            if (cards.Count == 0) return "kart yok: " + only;
            // Ek5-A8b: çıkış klasörü verilmezse kart başına klasör; hepsi Guard'dan geçer (korunan köke, Ek 5 paketi dahil, yazılmaz)
            if (string.IsNullOrEmpty(outDir)) outDir = null;
            var dirs = outDir != null ? new List<string> { outDir } : cards.Select(c => Rev6CardMap.FramesDirOf(c.Card)).Distinct().ToList();
            try { foreach (var d in dirs) Rev6Paths.Guard(d); }
            catch (InvalidOperationException e) { return e.Message; }
            string dir = string.Join(", ", dirs);

            state = new State
            {
                outDir = outDir,
                package = package,
                hud = hud,
                scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path).ToArray(),
                activeScene = SceneManager.GetActiveScene().path,
                hadStorage = !string.IsNullOrEmpty(SessionState.GetString(StorageKey, "")),
                prevStorage = SessionState.GetString(StorageKey, ""),
            };
            state.jobs = BuildJobs(cards.Where(c => c.Step != null).ToList());
            state.evidenceBefore = EvidenceStatus(out var evidenceError);
            state.evidenceOff = state.evidenceBefore == null;
            state.kitCards = cards.Where(c => c.Kit).Select(c => c.Card).ToList();
            state.missing = cards.Where(c => c.Missing).Select(c => c.Card + ": " + c.Note).ToList();
            foreach (var d in dirs) Directory.CreateDirectory(d);
            // Test deposu her koşuda boş başlar: önceki koşunun kaydı kalırsa M0a'nın "kayıt yok" durumu bozulur (Ek 4 · E1 adım 8).
            // Yalnız bu Temp klasörü silinir; oyuncunun kaydına (Application.persistentDataPath) dokunulmaz.
            if (Directory.Exists(StorageDir)) Directory.Delete(StorageDir, true);
            Directory.CreateDirectory(StorageDir);
            SessionState.SetString(StorageKey, Path.GetFullPath(StorageDir));
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Ek 4 · 1920×1080");
            Line($"# Rev6 · {(package == Rev6Paths.Ek5Package ? "Ek 5" : "Ek 4")} · kareler · {DateTime.Now:yyyy-MM-dd HH:mm} · {cards.Count} kart · {state.jobs.Count} Play işi · {state.kitCards.Count} Edit işi · çıktı {dir}{(hud ? "" : " · HUD kapalı (" + HudOffSuffix + ")")}");
            Line(state.evidenceOff ? "UYARI kanıt bekçisi kapalı: git okunamadı (" + evidenceError + ")" : "# kanıt bekçisi: " + state.evidenceBefore.Count + " satır (" + EvidencePaths.Length + " yol)");
            if (Game.VideoPrefs.RaidDoubleScale) Line("UYARI iki kat çözünürlük seçeneği açık (" + Game.VideoPrefs.RaidDoubleScaleKey + "): kareler yine bir kat çizilir, ekranda görülen tahta daha nettir; kabul kapalı hâlde (Ek5-V424)");
            foreach (var m in state.missing) Line("YOK  " + m);
            foreach (var c in cards.Where(c => c.Place)) Line("YER  " + c.Card + ": Edit modda Rev6Ek4RaidScenes.Apply, bu zincir çekmez (" + c.Note + ")");
            NextJob();
            return "başladı · " + state.jobs.Count + " iş · " + StatusPath;
        }

        /// <summary>Çalışan zinciri durdurur (Play'deyse çıkar, sahneleri ve test deposunu geri yükler).</summary>
        public static string Stop()
        {
            if (!Running) return "koşu yok";
            if (EditorApplication.isPlaying) Rev3CaptureSet.Stop();
            MarkJobFailed();
            Finish("durduruldu");
            return "durduruldu";
        }

        /// <summary>Kartları Rev3 oturumlarına göre işlere böler: (sahne, oturum, dil) başına bir Play işi.</summary>
        static List<Job> BuildJobs(List<CardSource> cards)
        {
            var sessionOf = Rev3CaptureSet.Sessions().Split('\n')
                .Select(l => l.Split(':'))
                .Where(p => p.Length == 2)
                .SelectMany(p => p[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => (id, session: p[0].Trim())))
                .GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().session);
            var jobs = new List<Job>();
            // Sıra: menü EN, menü TR (M3 sahne değiştirir, kendi işinin sonunda), oda oturumları, baskın
            var order = new[] { "menu", "k1", "k4", "k6", "k8", "raid" };
            foreach (var session in order)
                foreach (var lang in session == "menu" ? new[] { "en", "tr" } : new[] { "tr", "en" })
                {
                    var mine = cards.Where(c => c.Lang == lang && sessionOf.TryGetValue(c.Step, out var s) && s == session).ToList();
                    if (mine.Count == 0) continue;
                    jobs.Add(new Job
                    {
                        scene = session == "menu" ? GirisScene : DeskScene,
                        session = session,
                        lang = lang,
                        ids = string.Join(",", mine.Select(c => c.Step).Distinct()),
                        cards = mine.Select(c => c.Card + "=" + c.Shot).ToArray(),
                    });
                }
            var unknown = cards.Where(c => !sessionOf.ContainsKey(c.Step)).ToList();
            foreach (var c in unknown) Debug.LogWarning("[Ek4] adım oturumu bilinmiyor: " + c.Card + " ← " + c.Step);
            return jobs;
        }

        // ---------------------------------------------------------------- akış

        static void NextJob()
        {
            state.index++;
            if (state.index >= state.jobs.Count && !state.retried && state.failedCards.Count > 0)
            {
                state.retried = true;
                var again = Cards(state.package).Where(c => c.Step != null && state.failedCards.Contains(c.Card)).ToList();
                state.failedCards.Clear();
                state.jobs.AddRange(BuildJobs(again));
                Line("YENİDEN DENEME · " + string.Join(", ", again.Select(c => c.Card)));
            }
            if (state.index >= state.jobs.Count)
            {
                state.phase = "edit";
                Save();
                return;
            }
            state.phase = "open";
            Save();
        }

        static void SetPhase(string phase)
        {
            state.phase = phase;
            state.phaseStart = EditorApplication.timeSinceStartup;
            Save();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (Load() == null || state.phase == "done") return;
            if (state.phase == "finishing")
            {
                // Bitiş yalnız Play tamamen kapanınca: OnApplicationQuit (oyunun kaydı) test deposuna yazılmış olur, sonra depo geri alınır
                if (change == PlayModeStateChange.EnteredPlayMode) EditorApplication.ExitPlaymode();
                else if (change == PlayModeStateChange.EnteredEditMode) Finish(state.finishReason);
                return;
            }
            if (change == PlayModeStateChange.EnteredPlayMode && state.phase == "entering")
            {
                waitFrames = 30;
                SetPhase("wait");
            }
            else if (change == PlayModeStateChange.EnteredEditMode && state.phase == "exiting") NextJob();
            else if (change == PlayModeStateChange.EnteredEditMode && (state.phase == "run" || state.phase == "wait"))
            {
                // Play'i zincir değil kullanıcı kapattı: zincir durur (sonraki işe geçmez)
                MarkJobFailed();
                Rev3CaptureSet.Isolate(null);
                Line("UYARI Play beklenmeden kapandı (" + state.phase + "): zincir durdu");
                Finish("Play elle kapatıldı");
            }
        }

        /// <summary>Şu anki işin bu zincirde karesi alınmamış kartlarını yeniden denenecekler listesine yazar.</summary>
        static void MarkJobFailed()
        {
            if (state == null || state.index < 0 || state.index >= state.jobs.Count) return;
            foreach (var pair in state.jobs[state.index].cards)
            {
                string card = pair.Split('=')[0];
                if (!state.doneCards.Contains(card) && !state.failedCards.Contains(card)) state.failedCards.Add(card);
            }
            Save();
        }

        static void Tick()
        {
            if (Load() == null || state.phase == "done") return;
            try
            {
                switch (state.phase)
                {
                    case "open": Open(); break;
                    case "entering":
                    case "exiting":
                        if (EditorApplication.timeSinceStartup - state.phaseStart > 180) throw new TimeoutException(state.phase + " 180 s içinde bitmedi");
                        break;
                    case "finishing":
                        // Asıl yol OnPlayMode(EnteredEditMode). Burada: Play sürüyor ve çıkış istenmemişse iste; Play tamamen kapalıyken olay
                        // kaçtıysa 5 s sonra bitir.
                        if (EditorApplication.isPlaying) { if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode(); }
                        else if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.timeSinceStartup - state.phaseStart > 5) Finish(state.finishReason);
                        break;
                    case "wait":
                        if (!EditorApplication.isPlaying) break;
                        if (--waitFrames > 0 || EditorApplication.timeSinceStartup - state.phaseStart < SettleSeconds) break;
                        RunJob();
                        break;
                    case "run": Poll(); break;
                    case "edit": EditWork(); break;
                }
            }
            catch (Exception e)
            {
                if (state == null) return;
                Line("HATA " + state.phase + ": " + e.GetType().Name + ": " + e.Message);
                state.fail++;
                if (state.phase == "open" || state.phase == "entering" || state.phase == "wait" || state.phase == "run") MarkJobFailed();
                if (state.phase == "run" && EditorApplication.isPlaying) Rev3CaptureSet.Stop();
                Rev3CaptureSet.Isolate(null);
                if (state.phase == "edit" || state.phase == "finishing") Finish("hata");
                else if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) { SetPhase("exiting"); EditorApplication.ExitPlaymode(); }
                else NextJob();
            }
        }

        static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var job = state.jobs[state.index];
            var active = SceneManager.GetActiveScene();
            if (active.path != job.scene || SceneManager.sceneCount != 1)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("kaydedilmemiş sahne: " + SceneManager.GetSceneAt(i).name);
                EditorSceneManager.OpenScene(job.scene, OpenSceneMode.Single);
            }
            Line($"İŞ {state.index + 1}/{state.jobs.Count} · {job.session} {job.lang.ToUpperInvariant()} · {job.ids} · {Path.GetFileNameWithoutExtension(job.scene)}");
            state.jobStartTicks = DateTime.Now.Ticks;
            SetPhase("entering");
            EditorApplication.EnterPlaymode();
        }

        static void RunJob()
        {
            var job = state.jobs[state.index];
            // Oda işlerinde ilk adım sahneyi oyun içinde yeniden yükler (Rev3 setinin hata sonrası yolu): doğrudan açılan DeskGame'in ilk
            // poz geçişi bazen hiç başlamıyor ("K4'e varılmadı"); yeniden yüklenen sahnede tutarlı.
            if (job.scene == DeskScene)
            {
                var reload = typeof(Rev3CaptureSet).GetField("needReload", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                if (reload != null) reload.SetValue(null, true);
                else Line("     UYARI Rev3CaptureSet.needReload bulunamadı");
            }
            // Rev3 kanıtı (screens_unity_rev3, A10_dil_olcumleri.json) yazılmaz: setin bütün çıktısı RawDir'e
            Directory.CreateDirectory(RawDir);
            Rev3CaptureSet.Isolate(RawDir);
            if (Rev6Paths.IsProtected(Rev3CaptureSet.OutDir)) throw new InvalidOperationException("Rev3 setinin çıktısı yalıtılamadı: " + Rev3CaptureSet.OutDir);
            string r = Rev3CaptureSet.Start(job.session, job.lang, job.ids, hud: state.hud);
            Line("     " + r);
            if (!r.StartsWith("başladı"))
            {
                Rev3CaptureSet.Isolate(null);
                MarkJobFailed();
                SetPhase("exiting");
                EditorApplication.ExitPlaymode();
                return;
            }
            SetPhase("run");
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) return;
            string status = Rev3CaptureSet.Status();
            var last = status.Split('\n').LastOrDefault(l => l.Trim().Length > 0) ?? "";
            bool timedOut = EditorApplication.timeSinceStartup - state.phaseStart > JobTimeout;
            if (!last.StartsWith("bitti") && !timedOut) return;
            if (timedOut) { Rev3CaptureSet.Stop(); Line("     zaman aşımı (" + JobTimeout + " s)"); }
            foreach (var l in status.Split('\n').Where(l => l.StartsWith("FAIL"))) Line("     " + l.Trim());
            try { Collect(state.jobs[state.index]); }
            finally { Rev3CaptureSet.Isolate(null); }
            if (EvidenceChanged("iş " + (state.index + 1) + " sonrası")) { Finish("KANIT DEĞİŞTİ"); return; }
            SetPhase("exiting");
            EditorApplication.ExitPlaymode();
        }

        /// <summary>İşin karelerini yalıtım klasöründen (<see cref="RawDir"/>) kart adıyla kopyalar; işten önce yazılmış (eski) kareyi almaz.</summary>
        static void Collect(Job job)
        {
            var since = new DateTime(state.jobStartTicks);
            foreach (var pair in job.cards)
            {
                var parts = pair.Split('=');
                string card = parts[0], step = parts[1]; // step: karenin adı (Shot)
                string from = Path.Combine(Rev3CaptureSet.OutDir, Rev6CardMap.Rev3ShotBase(step, job.lang) + ".png");
                if (!File.Exists(from) || File.GetLastWriteTime(from) < since)
                {
                    if (!state.failedCards.Contains(card)) state.failedCards.Add(card);
                    Line($"KALDI {card,-14} ← {step} {job.lang.ToUpperInvariant()}: kare yok ya da eski ({from})");
                    continue;
                }
                string to = FramePath(card);
                try { File.Copy(from, to, true); }
                catch (Exception e)
                {
                    if (!state.failedCards.Contains(card)) state.failedCards.Add(card);
                    Line($"KALDI {card,-14} ← {step} {job.lang.ToUpperInvariant()}: kopyalanamadı ({e.Message})");
                    continue;
                }
                state.ok++;
                state.failedCards.Remove(card);
                if (!state.doneCards.Contains(card)) state.doneCards.Add(card);
                // Ek 4 · E3 adım 0a (K11): kâğıt kartlarının adımı kâğıt dikdörtgenlerini karenin yanına yazar → <kart>_kagitlar.json
                string papers = Path.Combine(Rev3CaptureSet.OutDir, Rev3CaptureSet.PapersName(step, job.lang.ToLowerInvariant() == "en" ? "EN" : "TR"));
                bool withPapers = File.Exists(papers) && File.GetLastWriteTime(papers) >= since;
                if (withPapers) File.Copy(papers, FramePath(card, "_kagitlar.json"), true);
                // Ek5-E13a: baskın kartlarının adımı HUD yazılarını da yazar → <kart>_yazi.json
                string texts = Path.Combine(Rev3CaptureSet.OutDir, Rev3CaptureSet.TextsName(step, job.lang.ToLowerInvariant() == "en" ? "EN" : "TR"));
                bool withTexts = File.Exists(texts) && File.GetLastWriteTime(texts) >= since;
                if (withTexts) File.Copy(texts, FramePath(card, "_yazi.json"), true);
                Line($"OK   {card,-14} ← {step} {job.lang.ToUpperInvariant()}{(withPapers ? " + kâğıtlar" : "")}{(withTexts ? " + yazılar" : "")}");
            }
            Save();
        }

        static void EditWork()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var card in state.kitCards.ToList())
            {
                state.kitCards.Remove(card);
                Save();
                Line(KitPage(card));
            }
            Finish("bitti");
        }

        static string KitPage(string card)
        {
            var src = Rev6CardMap.For(card);
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
            if (src == null || lib == null) { state.fail++; return "KALDI " + card + ": kit kaynağı ya da parça kütüphanesi yok"; }
            // Ek 4 · E5 B4k (Ek4-V158): Baskin-ortamlari tasarımın 3 × 3 sayfasıdır (senvros.js), kit başına sayfa değil
            if (card == Rev6Ek4KitDesignPage.Card)
            {
                string page = "Temp/ek4_kit_" + card + ".png";
                string result = Rev6Ek4KitDesignPage.Render(page);
                if (!File.Exists(page)) { state.fail++; return "KALDI " + card + ": tasarım sayfası yazılmadı"; }
                File.Copy(page, FramePath(card), true);
                state.ok++;
                return $"OK   {card,-14} ← tasarım sayfası (senvros 3 × 3, weu/sa/na, Edit) · {result.Substring(result.IndexOf(" · ", StringComparison.Ordinal) + 3)}";
            }
            // Ek5-H3c: Ek 5'in kit sayfaları (AK1, AK2, TK, EK) H3a'nın kurucusundan (tasarımın durum dosyası, kitPages.ek5); PageKits geliştirici aracı kalır
            if (Rev6Ek5KitPages.Has(card))
            {
                string page = "Temp/ek4_kit_" + card + ".png";
                if (File.Exists(page)) File.Delete(page);
                string result = Rev6Ek5KitPages.Render(card, page);
                if (!File.Exists(page)) { state.fail++; return "KALDI " + card + ": Ek 5 kit sayfası yazılmadı"; }
                File.Copy(page, FramePath(card), true);
                state.ok++;
                return $"OK   {card,-14} ← Ek 5 kit sayfası (Rev6Ek5KitPages, {string.Join(", ", src.Kits)}, Edit) · {result.Substring(result.IndexOf(" · ", StringComparison.Ordinal) + 3)}";
            }
            var ids = src.Kits.Length == 1 && src.Kits[0] == "*"
                ? new[] { "default" }.Concat((lib.kits ?? new RaidRoomKit[0]).Where(k => k != null).Select(k => k.id)).ToList()
                : src.Kits.ToList();
            var B = RaidKitPreview.RoomSample(20261102, Corrigible.Core.RaidMaps.Grid);
            string temp = "Temp/ek4_kit_" + card + ".png";
            RaidKitPreview.PageKits(B, ids.Select(lib.KitById).ToList(), temp);
            if (!File.Exists(temp)) { state.fail++; return "KALDI " + card + ": kit sayfası yazılmadı"; }
            File.Copy(temp, FramePath(card), true);
            state.ok++;
            return $"OK   {card,-14} ← kit sayfası ({string.Join(", ", ids)}, Edit)";
        }

        static void Finish(string reason)
        {
            if (state == null) return;
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // Play kapanana dek bekle: test deposu oyunun OnApplicationQuit kaydından önce geri alınmasın
                state.finishReason = reason;
                SetPhase("finishing");
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            Rev3CaptureSet.Isolate(null);
            if (reason != "KANIT DEĞİŞTİ" && EvidenceChanged("bitiş")) reason = "KANIT DEĞİŞTİ";
            string restored;
            try
            {
                if (state.scenes != null && state.scenes.Length > 0 && state.scenes.All(p => !string.IsNullOrEmpty(p)) &&
                    Enumerable.Range(0, SceneManager.sceneCount).All(i => !SceneManager.GetSceneAt(i).isDirty))
                {
                    EditorSceneManager.OpenScene(state.scenes[0], OpenSceneMode.Single);
                    for (int i = 1; i < state.scenes.Length; i++) EditorSceneManager.OpenScene(state.scenes[i], OpenSceneMode.Additive);
                    var active = SceneManager.GetSceneByPath(state.activeScene);
                    if (active.IsValid()) SceneManager.SetActiveScene(active);
                    restored = "sahneler geri yüklendi";
                }
                else restored = "sahneler geri yüklenmedi (kirli sahne)";
            }
            catch (Exception e) { restored = "sahne geri yükleme hatası: " + e.Message; }
            if (state.hadStorage) SessionState.SetString(StorageKey, state.prevStorage);
            else SessionState.EraseString(StorageKey);
            // Ek 4 · E4 adım 3 düzeltmesi: zincirin test deposu (oyunun OnApplicationQuit kaydı dahil) bitişte de silinir; eskiden yalnız anahtar
            // siliniyor, klasör kayıtlarla kalıyordu. Önceki depo bu klasörse (elle kurulmuş) dokunulmaz.
            string storage = Path.GetFullPath(StorageDir);
            if (!(state.hadStorage && Path.GetFullPath(state.prevStorage) == storage) && Directory.Exists(storage))
            {
                try { Directory.Delete(storage, true); }
                catch (Exception e) { Line("UYARI test deposu silinemedi: " + e.Message); }
            }
            Line($"{(reason == "bitti" ? "bitti" : "bitti (" + reason + ")")} · ok={state.ok} kaldı={state.failedCards.Count}{(state.failedCards.Count > 0 ? " (" + string.Join(", ", state.failedCards) + ")" : "")} · hata={state.fail} · yok={state.missing.Count} · {restored} · test deposu {(state.hadStorage ? "eski değerine döndü" : "silindi")}");
            state.phase = "done";
            Save();
            state = null;
            SessionState.EraseString(StateKey);
        }

        /// <summary>Kart → kaynak tablosu (bilgi).</summary>
        public static string Table()
        {
            var sb = new StringBuilder();
            foreach (var c in Cards())
                sb.AppendLine(c.Card + "\t" + (c.Missing ? "yok · " + c.Note : c.Kit ? "kit sayfası" : c.Place ? "yer kartı · " + c.Note : c.Step + (c.Shot != c.Step ? " › " + c.Shot : "") + " " + c.Lang.ToUpperInvariant()));
            return sb.ToString();
        }
    }
}
