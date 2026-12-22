using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.EditorTools;
using Corrigible.Game;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Revizyon 3 · Aşama 10 dil ve punto geçişi (PLAN §1.2 a, §1.3): 82 durumu tohum 79'la, 1920×1080'de, TR ve EN kurar; her durumda
    /// <see cref="SiginakTextScan.ScanLiveAll"/> ve görüntü. Eval'den sürülür (Play açık), ilerleme <see cref="StatusPath"/>'tedir.
    /// <list type="bullet">
    /// <item><b>Oturumlar:</b> <c>menu</c> (Giris açıkken), <c>k1</c>, <c>k4</c>, <c>k6</c>, <c>k8</c>, <c>hover</c>, <c>raid</c> (DeskGame açıkken).
    /// <see cref="Start"/> hemen döner; adımlar <c>EditorApplication.update</c> üstünde yürür (sahne yeniden yüklense de koşu sürer; AGENTS 6: yeni
    /// MonoBehaviour yok). <see cref="Sessions"/> adımları listeler; <c>only</c> yalnız seçilen kimlikleri koşar (kalan hataları yeniden çekmek için).</item>
    /// <item><b>Dil sırası (§0.4.3):</b> EN'de önce <c>DeskLoc.Instance.SetLanguage</c>, sonra oyun kurulur: Core'un gün 0 metinleri (YZ satırları, ekip adları) üretildikleri
    /// dilde kalır, kurulu oyunda dil değiştirmek ölçüm sayılmaz. <c>BridgeSettings.ApplyLanguage</c> kullanılmaz (PlayerPrefs yazar).</item>
    /// <item><b>Kayıt koruması (§0.4.2):</b> <c>SessionState "Corrigible.TestStorage"</c> yoksa koşu başlamaz.</item>
    /// <item><b>Hoşgörü:</b> her adım kendi denetleyicisinde sürülür; atılan istisna, zaman aşımı ya da eksik sahne adımı <c>FAIL</c> yazar, sonraki adıma geçilir, koşu
    /// hiçbir adımın başarısızlığıyla bitmez. Başarısızlıktan sonra bir sonraki adım sahneyi yeniden yükler.</item>
    /// <item><b>Çıktı:</b> <see cref="OutDir"/> altında <c>A10_&lt;ID&gt;_{TR,EN}.png</c>, TR koşusunda <c>…_gray.png</c>; ölçümler <see cref="SiginakTextScan.LiveAllPath"/>;
    /// durum dosyası her adımda yazılır, son satır <c>bitti</c> ile başlar. Tüm koşuların özeti <c>Temp/capture_set_all.txt</c>'ye eklenir.</item>
    /// </list>
    /// Kullanım: Play'den önce test deposu ve 1920×1080 çözünürlük (<c>PlayModeWindow.SetCustomRenderingResolution</c>); ilk oturumdan önce bir kez
    /// <c>SiginakTextScan.ResetLiveAll()</c>; sonra <c>Rev3CaptureSet.Start("k1", "en")</c> ve <see cref="StatusPath"/> izlenir. Kartlı oyun öncesi eski
    /// fikstürlere dayanan adımlar (K3d, FR) UNVERIFIED'dir, ilk koşuda görülür.
    /// </summary>
    public static class Rev3CaptureSet
    {
        public const string DefaultOutDir = DocsPaths.Root + "/UI_Siginak_Rev3/screens_unity_rev3";
        static string isolatedDir;

        /// <summary>Karelerin klasörü: <see cref="DefaultOutDir"/> (Rev3 kanıtı) ya da yalıtıldıysa yalıtım klasörü.</summary>
        public static string OutDir => isolatedDir ?? DefaultOutDir;

        /// <summary>Yalıtılmış mı (Ek 4 kare zinciri sürüyor).</summary>
        public static bool Isolated => isolatedDir != null;

        /// <summary>
        /// Ek 4 kare zinciri (<c>Rev6Ek4Capture</c>) için: kareler, gri kareler ve dil ölçümleri <paramref name="dir"/>'e gider; Rev3 kanıtı
        /// (screens_unity_rev3, A10_dil_olcumleri.json) yazılmaz. null ya da boş kapatır. Etki alanı yeniden yüklenince kendiliğinden kapanır.
        /// </summary>
        public static void Isolate(string dir)
        {
            isolatedDir = string.IsNullOrEmpty(dir) ? null : dir;
            SiginakTextScan.IsolatedDir = isolatedDir;
        }
        public const string StatusPath = "Temp/capture_set.txt";
        const string AllStatusPath = "Temp/capture_set_all.txt";
        const string StorageKey = "Corrigible.TestStorage";
        const uint Seed = 79;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        sealed class Step
        {
            /// <summary>
            /// Ek 4 · E3 adım 0b (§18 C12): Ek 4'ün fikstür adımları hangi oturumda olursa olsun rehbersiz (<c>Done</c>); kareleri
            /// geliştiricinin PlayerPrefs'ine bağlı kalmaz. Öbür k1 dışı (Rev3) adımlar eskisi gibi dokunmaz (<c>Keep</c>).
            /// </summary>
            public static readonly HashSet<string> Ek4Steps = new HashSet<string>
            {
                "K3t", "K4t", "S6t", "S6r", "ER2", "ER1k", "FR3", "K1i", "A1t", "O1t",
                // Ek 4 · E4 adım 0b: K9 ve KLS kartlarının adımları, son şalterin bilgi kareleri
                "K9t", "KLSt", "KLSa", "KLSp",
                // Ek 4 · E5 adım B1: baskın kartlarının senaryo adımları (rehberli S01 ve S06 TutorialSteps'te; Ek5-A8b: rehber notu R07'den R06'ya)
                "S02", "S03", "S04", "S05", "S07", "S08", "S09", "S10",
            };
            /// <summary>Taze kartlı rehberle koşan adımlar (<c>Fresh</c>): K1r, Z1r (E2 6c) ve rehber notlu baskın kartları S01 (R01) ve S06 (R06;
            /// Ek5-A8b: Ek 5'te YÜK ilk kez notu R06'da, R07'de rehber yok; Ek 4 · E5 B1'de S07 idi).</summary>
            public static readonly HashSet<string> TutorialSteps = new HashSet<string> { "K1r", "Z1r", "S01", "S06" };
            /// <summary>Ek 4 · E4 adım 0b (plan §0.1): ses ve dil tercihleri adım süresince E1 değerlerine sabitlenen adımlar (<see cref="AudioPrefsScope"/>).</summary>
            public static readonly HashSet<string> AudioPinned = new HashSet<string> { "K9t" };
            public readonly string Session, Id;
            public readonly Func<IEnumerator> Body;
            public readonly string OnlyLang;
            public readonly float Timeout;
            /// <summary>Adım süresince rehber tercihleri (<see cref="TutorialPrefsScope"/>): k1 oturumu ve Ek 4 adımları rehbersiz (<c>Done</c>), K1r taze rehberle (<c>Fresh</c>).</summary>
            public readonly TutorialPrefsScope.Mode Prefs;
            /// <summary>Ses ve dil tercihleri adım süresince sabit (<see cref="AudioPinned"/>).</summary>
            public bool PinAudio => AudioPinned.Contains(Id);
            public Step(string session, string id, Func<IEnumerator> body, string onlyLang = null, float timeout = 75f)
            {
                Session = session; Id = id; Body = body; OnlyLang = onlyLang; Timeout = timeout;
                // Ek 4 · E2 adım 0b (K52): k1 karesi oyuncunun PlayerPrefs'ine bağlı kalmasın; rehber yalnız K1r'de (ve 6c'nin Z1r'sinde) açılır
                Prefs = TutorialSteps.Contains(id) ? TutorialPrefsScope.Mode.Fresh
                    : session == "k1" || Ek4Steps.Contains(id) ? TutorialPrefsScope.Mode.Done : TutorialPrefsScope.Mode.Keep;
            }
        }

        /// <summary>Adımın rehber kipi (test ve günlük için); adım yoksa null.</summary>
        public static TutorialPrefsScope.Mode? PrefsOf(string id) => Steps.FirstOrDefault(s => s.Id == id)?.Prefs;

        /// <summary>Adım ses ve dil tercihlerini sabitler mi (test ve günlük için); adım yoksa null.</summary>
        public static bool? PinsAudio(string id) => Steps.FirstOrDefault(s => s.Id == id)?.PinAudio;

        /// <summary>
        /// Rehber tercihlerinin editör kapsamı (Ek 4 · E2 adım 0b, K4, K52): altı PlayerPrefs anahtarının (<see cref="SiginakTutorial.DoneKey"/>,
        /// <see cref="SiginakTutorial.PlanningDoneKey"/>, <c>PlanningSeedKey</c>, <c>PlanningStepKey</c>, <c>PlanningStepIdKey</c>,
        /// <c>FirstNotesKey</c>) koşu başındaki hâlini (var mı, tür ve değer) tutar; adım için <see cref="Apply"/> ile kurar, adım biter bitmez
        /// (başarılı, düşen ya da zaman aşan) ve koşu biterken <see cref="Restore"/> ile geri yükler. PlayMode testlerinin
        /// <c>TutorialPreferenceScope</c>'u kullanılamaz: test derlemesinde (aynı altı anahtarı o da geri yükler; E2 adım 6 düzeltmesinden
        /// önce yalnız üçünü). Adımın kendisi iterator olduğu için
        /// geri yükleme koşucudadır (iterator'ın finally'si yarıda bırakılan yığında çalışmaz): <c>Runner.Complete</c> ve
        /// <c>Runner.Finish</c>; böylece düşen bir adım rehberi sonraki adımlara (K2a, K3*, k4'ün taze panosu) açık bırakmaz.
        /// </summary>
        public sealed class TutorialPrefsScope
        {
            /// <summary>Keep: dokunma · Done: kartlı rehber bitmiş (PlanningDone 1) · Fresh: kartlı rehber baştan (PlanningDone 0, ilerleme yok).</summary>
            public enum Mode { Keep, Done, Fresh }

            public static readonly string[] Keys =
            {
                SiginakTutorial.DoneKey, SiginakTutorial.PlanningDoneKey, SiginakTutorial.PlanningSeedKey, SiginakTutorial.PlanningStepKey,
                SiginakTutorial.PlanningStepIdKey, SiginakTutorial.FirstNotesKey,
            };

            internal sealed class Entry
            {
                public string Key;
                public bool Has;
                /// <summary>'i' int, 'f' float, 's' dizgi.</summary>
                public char Kind;
                public int Int;
                public float Float;
                public string Text;
                public override string ToString() => !Has ? "yok" : Kind == 'i' ? Int.ToString() : Kind == 'f' ? Float.ToString("R") : "\"" + Text + "\"";
            }

            readonly List<Entry> saved;
            /// <summary>Koşu başındaki değerler (günlük için).</summary>
            public readonly string Before;

            public TutorialPrefsScope()
            {
                saved = Keys.Select(Read).ToList();
                Before = Describe();
            }

            const string NoText = "\u0001yok";

            /// <summary>Anahtarı türüyle okur: PlayerPrefs türü saklar, yanlış türle okuma varsayılanı döndürür.</summary>
            internal static Entry Read(string key)
            {
                var e = new Entry { Key = key, Has = PlayerPrefs.HasKey(key) };
                if (!e.Has) return e;
                string text = PlayerPrefs.GetString(key, NoText);
                if (text != NoText) { e.Kind = 's'; e.Text = text; return e; }
                int lo = PlayerPrefs.GetInt(key, int.MinValue), hi = PlayerPrefs.GetInt(key, int.MaxValue);
                if (lo == hi) { e.Kind = 'i'; e.Int = lo; return e; }
                e.Kind = 'f'; e.Float = PlayerPrefs.GetFloat(key);
                return e;
            }

            /// <summary>Altı anahtarın şimdiki değerleri (kısa adlarla).</summary>
            public static string Describe() => string.Join(" · ", Keys.Select(k => k.Replace("Corrigible.", "") + "=" + Read(k)));

            public void Apply(Mode mode)
            {
                if (mode == Mode.Keep) return;
                if (mode == Mode.Done) PlayerPrefs.SetInt(SiginakTutorial.PlanningDoneKey, 1);
                else
                {
                    PlayerPrefs.SetInt(SiginakTutorial.PlanningDoneKey, 0);
                    foreach (var k in new[] { SiginakTutorial.PlanningSeedKey, SiginakTutorial.PlanningStepKey, SiginakTutorial.PlanningStepIdKey, SiginakTutorial.FirstNotesKey })
                        PlayerPrefs.DeleteKey(k);
                }
                PlayerPrefs.Save();
            }

            /// <summary>Koşu başındaki hâle döner (anahtar yoksa silinir).</summary>
            public void Restore()
            {
                foreach (var e in saved) Write(e);
                PlayerPrefs.Save();
            }

            /// <summary>Anahtarı kayıtlı hâline yazar: türüyle ve değeriyle; yoktuysa siler (kaydetmez).</summary>
            internal static void Write(Entry e)
            {
                if (!e.Has) PlayerPrefs.DeleteKey(e.Key);
                else if (e.Kind == 'i') PlayerPrefs.SetInt(e.Key, e.Int);
                else if (e.Kind == 'f') PlayerPrefs.SetFloat(e.Key, e.Float);
                else PlayerPrefs.SetString(e.Key, e.Text);
            }
        }

        /// <summary>
        /// Ses ve dil tercihlerinin editör kapsamı (Ek 4 · E4 adım 0b, plan §0.1): K9t karesi geliştiricinin tercihine bağlı kalmasın diye
        /// dolabın okuduğu altı anahtar (<c>corrigible.audio.Master/Music/Ambience/Effects/muted</c>, <c>corrigible.language</c>) koşu başında
        /// türüyle saklanır; adım için ses E1 değerlerine (0,8 / 1 / 1 / 1, muted 0) <see cref="Corrigible.Game.Audio.AudioPrefs"/> üzerinden
        /// kurulur (değerleri statik önbellekte de tutar; yalnız PlayerPrefs'e yazmak yetmez). Dil anahtarı yazılmaz: dolabın DİL'i
        /// <c>DeskLoc</c>'tan okur, koşu onu işin diline zaten kurdu (<c>BridgeSettings.ApplyLanguage</c> kullanılmaz); yalnız saklanır ve
        /// geri yazılır. Adım biter bitmez (<c>Runner.Complete</c>) ve koşu biterken (<c>Runner.Finish</c>) önbellek ve anahtarlar eski hâline
        /// döner; olmayan anahtar silinir.
        /// </summary>
        public sealed class AudioPrefsScope
        {
            public const string LanguageKey = "corrigible.language";
            static readonly Corrigible.Game.Audio.AudioPrefs.Channel[] Channels =
            {
                Corrigible.Game.Audio.AudioPrefs.Channel.Master, Corrigible.Game.Audio.AudioPrefs.Channel.Music,
                Corrigible.Game.Audio.AudioPrefs.Channel.Ambience, Corrigible.Game.Audio.AudioPrefs.Channel.Effects,
            };
            /// <summary>E1'in değerleri (kanal sırasıyla) ve sessiz mod.</summary>
            public static readonly float[] Pinned = { 0.8f, 1f, 1f, 1f };
            public const bool PinnedMuted = false;
            public static readonly string[] Keys =
            {
                "corrigible.audio.Master", "corrigible.audio.Music", "corrigible.audio.Ambience", "corrigible.audio.Effects", "corrigible.audio.muted",
                LanguageKey,
            };

            readonly List<TutorialPrefsScope.Entry> saved;
            /// <summary>Koşu başındaki değerler (günlük için).</summary>
            public readonly string Before;
            /// <summary>Bu koşuda en az bir kez kuruldu.</summary>
            public bool Applied { get; private set; }

            public AudioPrefsScope()
            {
                saved = Keys.Select(TutorialPrefsScope.Read).ToList();
                Before = Describe();
            }

            /// <summary>Altı anahtarın şimdiki değerleri (kısa adlarla).</summary>
            public static string Describe() => string.Join(" · ", Keys.Select(k => k.Replace("corrigible.", "") + "=" + TutorialPrefsScope.Read(k)));

            public void Apply()
            {
                Applied = true;
                for (int i = 0; i < Channels.Length; i++) Corrigible.Game.Audio.AudioPrefs.Set(Channels[i], Pinned[i]);
                if (Corrigible.Game.Audio.AudioPrefs.Muted != PinnedMuted) Corrigible.Game.Audio.AudioPrefs.Muted = PinnedMuted;
                PlayerPrefs.Save();
            }

            /// <summary>Koşu başındaki hâle döner: önce önbellek (<c>AudioPrefs</c>, kayıtlı değer ya da yoksa varsayılanı), sonra altı anahtar
            /// türüyle ve değeriyle (yoktuysa silinir).</summary>
            public void Restore()
            {
                for (int i = 0; i < Channels.Length; i++)
                {
                    var e = saved[i];
                    float v = e.Has ? (e.Kind == 'f' ? e.Float : e.Kind == 'i' ? e.Int : Corrigible.Game.Audio.AudioPrefs.Get(Channels[i]))
                        : Channels[i] == Corrigible.Game.Audio.AudioPrefs.Channel.Master ? 0.8f : 1f;
                    Corrigible.Game.Audio.AudioPrefs.Set(Channels[i], v);
                }
                var m = saved[4];
                bool muted = m.Has && (m.Kind == 'i' ? m.Int == 1 : m.Kind == 'f' && m.Float == 1f);
                if (Corrigible.Game.Audio.AudioPrefs.Muted != muted) Corrigible.Game.Audio.AudioPrefs.Muted = muted;
                foreach (var e in saved) TutorialPrefsScope.Write(e);
                PlayerPrefs.Save();
            }
        }

        // ---------------------------------------------------------------- oturum tablosu (PLAN §1.3)

        static readonly Step[] Steps =
        {
            new Step("menu", "B1", B1, "en"),
            new Step("menu", "M0a", M0a),
            new Step("menu", "M0b", M0b),
            new Step("menu", "H1_M0", () => MenuSweep("M0")),
            new Step("menu", "M1", M1),
            new Step("menu", "M2", M2),
            new Step("menu", "M2c", M2c),
            new Step("menu", "H1_M2", () => MenuSweep("M2")),
            new Step("menu", "MS", Ms),
            new Step("menu", "H1_MS", () => MenuSweep("MS")),
            new Step("menu", "M3", M3),

            new Step("k1", "K1a", K1a),
            new Step("k1", "K1b", K1b),
            new Step("k1", "K1c", K1c),
            new Step("k1", "K1d", K1d),
            new Step("k1", "K1e", K1e),
            new Step("k1", "BR", Br),
            new Step("k1", "K2a", K2a),
            new Step("k1", "K3a", K3a),
            new Step("k1", "K3b", K3b),
            new Step("k1", "K3c", K3c),
            new Step("k1", "K3d", K3d),
            new Step("k1", "C1", C1),
            new Step("k1", "C2", C2),
            new Step("k1", "C4", C4),
            // Ek 4 · E3 adım 0b: K23 (K3t, tasarımın 13. günü, kendi fikstürü) ve İFŞA'nın ölçüm karesi (K1i); K1r'den önce
            new Step("k1", "K3t", K3t),
            new Step("k1", "K1i", K1i),
            // Rehber açık kalır (kare sonrası durdurulur): k1 oturumunun en sonunda (Ek 4 · E2 adım 0b, K4)
            new Step("k1", "K1r", K1r),

            new Step("k4", "K4a", K4a),
            new Step("k4", "K4b", K4b),
            new Step("k4", "K4c", K4c),
            new Step("k4", "K4d", K4d),
            new Step("k4", "K4f", () => Order("K4f", "durdu_aclik")),
            new Step("k4", "K4g", () => Order("K4g", "durdu_depo")),
            new Step("k4", "K4h", () => Order("K4h", "eksik")),
            new Step("k4", "K4i", () => Order("K4i", "fis8")),
            new Step("k4", "K4j", () => Order("K4j", "en_uzun")),
            new Step("k4", "K4k", () => Order("K4k", "ilerleme")),
            new Step("k4", "K4l", () => Order("K4l", "yeni")),
            new Step("k4", "K4m", K4m),
            new Step("k4", "K4n", K4n),
            new Step("k4", "F1", F1),
            new Step("k4", "F2", F2),
            new Step("k4", "BK1", () => Book("BK1", 0)),
            new Step("k4", "BK2", () => Book("BK2", 1)),
            new Step("k4", "BK3", () => Book("BK3", 2)),
            // Ek 4 · E3 adım 0b: K4 (tasarımın 13. günü; kayıplar gerçek baskında)
            new Step("k4", "K4t", K4t),

            new Step("k6", "S1", S1),
            new Step("k6", "S2", S2),
            new Step("k6", "S3", S3),
            new Step("k6", "S4", S4),
            new Step("k6", "S5", () => Slip("S5", "V001")),
            new Step("k6", "S6", () => Slip("S6", "V031")),
            new Step("k6", "S7", () => Slip("S7", "worst")),
            new Step("k6", "S8", S8),
            new Step("k6", "K9a", K9a),
            new Step("k6", "K9b", K9b),
            new Step("k6", "KLS1", KLS1),
            new Step("k6", "FR1", () => FinalReport("FR1", "silme")),
            new Step("k6", "FR2", () => FinalReport("FR2", "dagilma")),
            // Ek 4 · E3 adım 0b: K6 (V.014 fişi, yalnız sunum), gerçek fişin bilgi karesi (S6r), FIN (uzun harekât; FR3s SİCİL sayfası)
            new Step("k6", "S6t", S6t),
            new Step("k6", "S6r", S6r),
            new Step("k6", "FR3", FR3, timeout: 240f),
            // Ek 4 · E4 adım 0b: K9 (13. gün, dolap açık, MENÜYE DÖN kapağı kalkık; ses tercihleri sabit), KLS (FR3'ün komutlarıyla 7/12, mühürlü
            // tık, teleks, etiket) ve son şalterin bilgi kareleri (KLSa 12/12 çekilebilir, KLSp ödül bekliyor)
            new Step("k6", "K9t", K9t),
            new Step("k6", "KLSt", KLSt, timeout: 120f),
            new Step("k6", "KLSa", KLSa, timeout: 150f),
            new Step("k6", "KLSp", KLSp, timeout: 150f),

            new Step("k8", "D1", D1),
            new Step("k8", "D2", D2),
            new Step("k8", "D3", D3),
            new Step("k8", "D4", D4),
            new Step("k8", "A1", () => Admission("A1", "group")),
            new Step("k8", "A2", () => Admission("A2", "group_full")),
            new Step("k8", "A3", () => Admission("A3", "group_stamped")),
            new Step("k8", "A7", A7),
            new Step("k8", "AR1", () => ReadPaper("AR1", "group", AdmissionPaper.Candidate, 0)),
            new Step("k8", "AR2", () => ReadPaper("AR2", "group_full", AdmissionPaper.GroupSlip, 0)),
            new Step("k8", "AR3", () => ReadCard("AR3", 0)),
            new Step("k8", "ER1", () => ER1("ER1")),
            // Ek 4 · E3 adım 0b: K8A (canlı ilk grup), K8R (13. gün, kabul satırı seçili) ve ER1'in kopyası (kapalı satırın stili)
            new Step("k8", "A1t", A1t),
            new Step("k8", "ER2", ER2),
            new Step("k8", "ER1k", () => ER1("ER1k")),

            new Step("hover", "H1", H1, timeout: 420f),

            new Step("raid", "C3", C3),
            new Step("raid", "Z1", Z1),
            new Step("raid", "Z5", () => RaidPanel("Z5", "rules")),
            new Step("raid", "Z6", () => RaidPanel("Z6", "log")),
            new Step("raid", "Z7", Z7),
            new Step("raid", "Z9", Z9),
            new Step("raid", "Z2", Z2),
            new Step("raid", "Z3", Z3),
            new Step("raid", "Z4", Z4),
            new Step("raid", "Z8", Z8),
            new Step("raid", "Z10", Z10),
            new Step("raid", "O1", O1),
            new Step("raid", "Z11", Z11),
            new Step("raid", "O2", O2),
            // Ek 4 · E3 adım 0b: OP'nin verisi (iki baskın arası kapanış, ikincide yaralı)
            new Step("raid", "O1t", O1t),
            // Ek 4 · E5 adım B1: baskın kartları R01–R10 (sstates.js) senaryo yükleyicisiyle (Rev6Ek4RaidScenes); her adım kendi
            // harekâtını kurar ve sahneyi yeniden yükletir. S01 ve S06 taze rehberle (Ek5-A8b: tek oda, Ek 5 states7.js; kimlikler aynı)
            new Step("raid", "S01", () => Scenario("S01", "R01"), timeout: 120f),
            new Step("raid", "S02", () => Scenario("S02", "R02"), timeout: 120f),
            new Step("raid", "S03", () => Scenario("S03", "R03"), timeout: 120f),
            new Step("raid", "S04", () => Scenario("S04", "R04"), timeout: 120f),
            new Step("raid", "S05", () => Scenario("S05", "R05"), timeout: 120f),
            new Step("raid", "S06", () => Scenario("S06", "R06"), timeout: 120f),
            new Step("raid", "S07", () => Scenario("S07", "R07"), timeout: 120f),
            new Step("raid", "S08", () => Scenario("S08", "R08"), timeout: 120f),
            new Step("raid", "S09", () => Scenario("S09", "R09"), timeout: 120f),
            new Step("raid", "S10", () => Scenario("S10", "R10"), timeout: 120f),
            // Ek 4 · E2 adım 6c: rehber açıkken ilk baskın odası (baskın kipindeki not ve işaretçi; yalnız yan etki denetimi, kartı yok).
            // Rehber açık kalır (kare sonrası durdurulur): raid oturumunun en sonunda
            new Step("raid", "Z1r", Z1r),
        };

        /// <summary>Oturumlar ve adımları.</summary>
        public static string Sessions() =>
            string.Join("\n", Steps.GroupBy(s => s.Session).Select(g => g.Key + ": " + string.Join(" ", g.Select(s => s.Id))));

        // ---------------------------------------------------------------- koşu altyapısı

        static Runner current;

        /// <summary>Bu koşu kanıt köküne yazabilir mi (<see cref="Start"/>'ın <c>allowEvidence</c>'ı; koşu bitince ve etki alanı yeniden yüklenince false).</summary>
        static bool allowEvidenceRun;

        /// <summary>
        /// Yazma anı koruması (Ek 4 · E3 adım 0a): yol bir kanıt kökündeyse (<see cref="Rev6Paths.IsEvidence"/>) ve koşu buna açıkça izin
        /// almadıysa true; yazılmaz, adım düşer.
        /// </summary>
        static bool EvidenceBlocked(string path) => !allowEvidenceRun && Rev6Paths.IsEvidence(path);

        /// <summary>
        /// Koşuyu başlatır ve hemen döner: <paramref name="session"/> (<see cref="Sessions"/>), <paramref name="lang"/> <c>tr</c> ya da <c>en</c>,
        /// <paramref name="only"/> virgülle ayrılmış kimlikler (boşsa oturumun hepsi). Çalışan koşu varsa reddeder.
        /// <para>
        /// Sert koruma (Ek 4 · E3 adım 0a; E2 §10'un kazası): çıktı klasörü (<see cref="OutDir"/>) bir kanıt kökündeyse
        /// (<see cref="Rev6Paths.IsEvidence"/>: Revizyon 3 kökleri, <c>Docs/UI_Rev6/uygulama_kareleri</c>, <c>Docs/UI_Rev5</c>) koşu
        /// <paramref name="allowEvidence"/> açıkça verilmeden başlamaz. Yalıtımsız çağrının çıktısı Rev3 kanıtıdır; denetim Play
        /// denetiminden önce koşar. Aynı denetim yazma anında da yapılır (<see cref="Capture"/>, gri kareler, dil ölçümleri, kâğıt dikdörtgenleri).
        /// </para>
        /// <para>Ek5-A8b: <paramref name="hud"/> false ise koşunun kareleri HUD kapalı çekilir ("hud: off"; ekran üstü tuvaller yalnız çekim
        /// anında kapalı, sonra ve hata olsa da geri açılır: <see cref="Rev6Ek4Capture.WithHud{T}"/>). Tarama ve kare adı değişmez.</para>
        /// </summary>
        public static string Start(string session, string lang, string only = null, bool allowEvidence = false, bool hud = true)
        {
            if (Rev6Paths.IsEvidence(OutDir) && !allowEvidence)
                return "reddedildi: çıktı kanıt kökünde (" + OutDir + "); yalıtım (Isolate) ya da açık allowEvidence gerekir";
            if (!EditorApplication.isPlaying) return "Play gerekli";
            if (current != null) return "koşu sürüyor: " + current.Label;
            if (string.IsNullOrEmpty(SessionState.GetString(StorageKey, ""))) return "TestStorage ayarlı değil (SessionState \"" + StorageKey + "\"): oyuncunun kaydı korunamaz, koşu başlamadı";
            bool english = (lang ?? "").Trim().ToLowerInvariant() == "en";
            string code = english ? "en" : "tr";
            var ids = string.IsNullOrWhiteSpace(only) ? null : new HashSet<string>(only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            var steps = Steps.Where(s => s.Session == session && (s.OnlyLang == null || s.OnlyLang == code) && (ids == null || ids.Contains(s.Id))).ToList();
            if (steps.Count == 0) return "adım yok: " + session + " · " + (only ?? "") + "\n" + Sessions();
            string needed = session == "menu" ? "Giris" : "DeskGame";
            var active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != needed) return "sahne: " + needed + " gerekli, açık: " + active.name;
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(Path.GetDirectoryName(StatusPath));
            allowEvidenceRun = allowEvidence;
            current = new Runner(session, english, steps, hud);
            EditorApplication.update += Tick;
            return "başladı · " + current.Label + " · " + steps.Count + " adım · " + StatusPath;
        }

        /// <summary>Çalışan koşuyu durdurur (dili geri alır, ölçümleri birleştirir).</summary>
        public static string Stop()
        {
            if (current == null) return "koşu yok";
            current.Finish("durduruldu");
            return "durduruldu";
        }

        /// <summary>Durum dosyasının içeriği.</summary>
        public static string Status() => File.Exists(StatusPath) ? File.ReadAllText(StatusPath) : "henüz koşu yok";

        static void Tick()
        {
            if (current == null) { EditorApplication.update -= Tick; return; }
            if (!EditorApplication.isPlaying) { current.Finish("Play kapandı"); return; }
            current.Advance();
        }

        /// <summary>Bir eşyordam yığını: iç içe <c>IEnumerator</c>'ları yürütür, her istisnayı yakalar (sarmalayan eşyordam içindeki istisna dışarı sızmaz).</summary>
        sealed class Pump
        {
            readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            public Exception Failure { get; private set; }
            public Pump(IEnumerator body) { if (body != null) stack.Push(body); }

            public bool MoveNext()
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    bool moved;
                    object yielded;
                    try { moved = top.MoveNext(); yielded = moved ? top.Current : null; }
                    catch (Exception e) { Failure = e; stack.Clear(); return false; }
                    if (!moved) { stack.Pop(); continue; }
                    if (yielded is IEnumerator inner) { stack.Push(inner); continue; }
                    return true;
                }
                return false;
            }
        }

        sealed class Runner
        {
            public readonly string Label;
            readonly string session;
            readonly bool english;
            readonly List<Step> steps;
            readonly StringBuilder log = new StringBuilder();
            readonly DeskLang startLang;
            int index = -1, ok, fail;
            Pump pump;
            float stepStart;
            readonly float runStart;
            readonly List<string> shots = new List<string>();
            readonly List<string> notes = new List<string>();
            readonly DeskLang bootLang;
            /// <summary>Rehber tercihlerinin koşu başındaki hâli; her adımdan sonra ve koşu sonunda geri yüklenir.</summary>
            readonly TutorialPrefsScope prefs = new TutorialPrefsScope();
            /// <summary>Ses ve dil tercihlerinin koşu başındaki hâli; sabitleyen adımdan sonra ve koşu sonunda geri yüklenir.</summary>
            readonly AudioPrefsScope audio = new AudioPrefsScope();
            bool finished;
            string finishReason;

            public string Suffix => english ? "EN" : "TR";
            public bool English => english;
            /// <summary>Ek5-A8b: false ise kareler HUD kapalı ("hud: off", <see cref="Rev6Ek4Capture.WithHud{T}"/>).</summary>
            public readonly bool Hud;
            public DeskLang BootLang => bootLang;
            public string Session => session;

            public Runner(string session, bool english, List<Step> steps, bool hud = true)
            {
                this.session = session; this.english = english; this.steps = steps; Hud = hud;
                Label = session + " " + Suffix + (hud ? "" : " · HUD kapalı");
                bootLang = DeskLoc.Instance.Lang;
                startLang = bootLang;
                DeskLoc.Instance.SetLanguage(english ? DeskLang.En : DeskLang.Tr);
                runStart = Time.realtimeSinceStartup;
                SiginakTextScan.BeginLiveAll();
                Line($"# Rev3CaptureSet · {Label} · {DateTime.Now:yyyy-MM-dd HH:mm} · {steps.Count} adım · tohum {Seed} · depo {SaveStore.StorageDirectory}");
                Line("# rehber tercihleri (önce): " + prefs.Before);
                if (steps.Any(s => s.PinAudio)) Line("# ses ve dil tercihleri (önce): " + audio.Before);
            }

            public void Line(string s)
            {
                log.AppendLine(s);
                try
                {
                    File.WriteAllText(StatusPath, log.ToString());
                    File.AppendAllText(AllStatusPath, s + "\n");
                }
                catch (Exception e) { Debug.LogWarning("Rev3CaptureSet durum dosyası: " + e.Message); }
            }

            public void Note(string s) => notes.Add(s);
            public void Shot(string path) => shots.Add(path);

            public void Advance()
            {
                if (finished) return;
                try
                {
                    if (pump == null) { Next(); if (finished) return; }
                    if (!pump.MoveNext()) { Complete(pump.Failure); return; }
                    float limit = steps[index].Timeout;
                    if (Time.realtimeSinceStartup - stepStart > limit) Complete(new TimeoutException($"adım {limit:0} s içinde bitmedi"));
                }
                catch (Exception e) { Complete(e); }
            }

            void Next()
            {
                index++;
                if (index >= steps.Count) { Finish("bitti"); return; }
                notes.Clear();
                try { ClearTelexStrip(); } catch (Exception e) { Note("teleks şeridi: " + e.Message); }
                try { prefs.Apply(steps[index].Prefs); } catch (Exception e) { Note("rehber tercihleri: " + e.Message); }
                if (steps[index].PinAudio)
                    try { audio.Apply(); Note(steps[index].Id + " ses: " + AudioPrefsScope.Describe()); } catch (Exception e) { Note("ses tercihleri: " + e.Message); }
                stepStart = Time.realtimeSinceStartup;
                pump = new Pump(steps[index].Body());
            }

            void Complete(Exception failure)
            {
                var step = steps[index];
                // Adımın finally'si: tercihler adım nasıl biterse bitsin geri döner
                if (step.Prefs != TutorialPrefsScope.Mode.Keep)
                    try { prefs.Restore(); } catch (Exception e) { Note("rehber tercihleri geri yüklenemedi: " + e.Message); }
                if (step.PinAudio)
                    try { audio.Restore(); } catch (Exception e) { Note("ses tercihleri geri yüklenemedi: " + e.Message); }
                float took = Time.realtimeSinceStartup - stepStart;
                string detail = notes.Count > 0 ? string.Join(" ; ", notes) : "";
                if (failure == null) { ok++; Line($"OK   {step.Id,-6} {Suffix} {took,6:0.0}s {detail}"); }
                else
                {
                    fail++;
                    Line($"FAIL {step.Id,-6} {Suffix} {took,6:0.0}s {failure.GetType().Name}: {failure.Message} {(detail.Length > 0 ? "· " + detail : "")}");
                    needReload = true;
                    try { HideAllHover(); } catch (Exception) { }
                }
                pump = null;
            }

            public void Finish(string reason)
            {
                if (finished) return;
                finished = true;
                finishReason = reason;
                EditorApplication.update -= Tick;
                string gray = "", merged = "", restored = "";
                try { SiginakTextScan.EndLiveAll(); } catch (Exception e) { Debug.LogWarning(e); }
                try { if (!english) gray = WriteGray(shots) + " gri · "; } catch (Exception e) { gray = "gri hatası: " + e.Message + " · "; }
                try { merged = SiginakTextScan.WriteLiveAll(allowEvidenceRun); } catch (Exception e) { merged = "ölçüm birleştirme hatası: " + e.Message; }
                try { RestoreEnvironment(startLang); restored = "dil " + startLang; } catch (Exception e) { restored = "geri yükleme hatası: " + e.Message; }
                try
                {
                    prefs.Restore();
                    string after = TutorialPrefsScope.Describe();
                    Line("# rehber tercihleri (sonra): " + after + " · " + (after == prefs.Before ? "aynı" : "FARKLI"));
                }
                catch (Exception e) { Line("# rehber tercihleri geri yüklenemedi: " + e.Message); }
                if (audio.Applied)
                    try
                    {
                        audio.Restore();
                        string after = AudioPrefsScope.Describe();
                        Line("# ses ve dil tercihleri (sonra): " + after + " · " + (after == audio.Before ? "aynı" : "FARKLI"));
                    }
                    catch (Exception e) { Line("# ses ve dil tercihleri geri yüklenemedi: " + e.Message); }
                Line($"{(reason == "bitti" ? "bitti" : "bitti (" + reason + ")")} · ok={ok} fail={fail} · {Time.realtimeSinceStartup - runStart:0}s · {gray}{merged} · {restored}");
                if (current == this) { current = null; allowEvidenceRun = false; }
            }
        }

        static Runner Cur => current;

        // ---------------------------------------------------------------- bekleme, yansıma, sanal işaretçi

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static IEnumerator Frames(int count)
        {
            int until = Time.frameCount + count;
            float guard = Time.realtimeSinceStartup + 4;
            while (Time.frameCount < until && Time.realtimeSinceStartup < guard) yield return null;
        }

        static IEnumerator WaitFor(Func<bool> done, float seconds, string what)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until) throw new TimeoutException(what);
                yield return null;
            }
        }

        /// <summary><see cref="WaitFor"/> gibi; süre dolarsa adım düşmez, not düşülür ve görüntü yine alınır (görüntü, atılan istisnadan daha çok şey söyler).</summary>
        static IEnumerator WaitOrNote(Func<bool> done, float seconds, string what)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until) { Cur.Note("zaman aşımı: " + what); yield break; }
                yield return null;
            }
        }

        static T Any<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

        /// <summary>Tam yol (kök dahil): üzerine gelme etiketlerinin dilden bağımsız kimliği.</summary>
        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>Teleks şeridini durultur (Rev6 Aşama 3: şerit kalıcı, son satırı gösterir; silinmez): bekleyen satır hemen,
        /// kayma animasyonu bitmiş hâliyle görünür.</summary>
        static void ClearTelexStrip()
        {
            var strip = Get<TelexStrip>(Any<TelexFeed>(), "strip");
            if (strip != null) strip.Settle();
        }

        /// <summary>Teleks yazıcısı en yeni satırı basıp bitirene dek bekler (harf harf basım, <c>Teleprinter.TypedChars</c>); yarım satır görüntüye düşmesin.</summary>
        static IEnumerator PrinterDone()
        {
            var printer = Get<Teleprinter>(Any<TelexFeed>(), "printer");
            if (printer == null) yield break;
            yield return WaitOrNote(() => !Get<bool>(printer, "typing"), 4, "teleks yazıcısı bitmedi");
            // Tek kâğıt akışı: son satırdan sonra kâğıt dinlenme pozuna kayar (motion.telexFeed.slideS)
            yield return WaitOrNote(() => Get<bool>(printer, "Settled"), 1, "teleks kâğıdı dinlenme pozuna varmadı");
        }

        static T Get<T>(object owner, string name)
        {
            if (owner == null || owner is Object o && o == null) return default;
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var f = type.GetField(name, Members);
                if (f != null) return f.GetValue(owner) is T value ? value : default;
                var p = type.GetProperty(name, Members);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(owner) is T pv ? pv : default;
            }
            return default;
        }

        /// <summary>Özel alanı yazar (yalnız kare anını tutmak için; Ek 4 · E2 8a, <see cref="M3dShot"/>).</summary>
        static void Set(object owner, string name, object value)
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var f = type.GetField(name, Members);
                if (f != null) { f.SetValue(owner, value); return; }
            }
            throw new MissingFieldException(owner.GetType().Name, name);
        }

        static object Call(object owner, string method, params object[] args)
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var m = type.GetMethods(Members).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
                if (m != null) return m.Invoke(owner, args);
            }
            throw new MissingMethodException(owner.GetType().Name, method);
        }

        static void RaiseChanged()
        {
            var f = typeof(GameController).GetField("Changed", Members);
            (f?.GetValue(Game) as Action)?.Invoke();
        }

        static PointerEventData Ped(GameObject target, Vector2 screen) => new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left, position = screen, pressPosition = screen, pointerPress = target, rawPointerPress = target,
            pointerEnter = target, eligibleForClick = true, useDragThreshold = true, clickCount = 1,
        };

        static void Click(GameObject target)
        {
            var cam = CurrentCamera();
            var ped = Ped(target, cam != null ? (Vector2)cam.WorldToScreenPoint(target.transform.position) : Vector2.zero);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerExitHandler);
        }

        // ---------------------------------------------------------------- odanın tutamakları

        static GameController Game => Any<GameController>();
        static Simulation Sim => Game != null ? Game.Sim : null;
        static SiginakCameraRig Rig => Object.FindFirstObjectByType<SiginakCameraRig>(FindObjectsInactive.Include);
        static PlanningBoardPresenter Presenter => Any<PlanningBoardPresenter>();
        static BoardView3D Board => Any<BoardView3D>();
        static SiginakBriefing Briefing => Any<SiginakBriefing>();
        static SiginakMap MapView => Any<SiginakMap>();
        static SiginakAdmission AdmissionFlow => Any<SiginakAdmission>();
        static SiginakShiftClose Close => Any<SiginakShiftClose>();
        static LiveRaidDataSource Src => Any<LiveRaidDataSource>();

        /// <summary>
        /// Tasarımın harfiyle (T, E, A) kişi seçer. Kayıt 28: kampanya kadrosu tek türdür, harf cep sırasıdır (<see cref="Rev6Ek4RaidScenes.Is"/>);
        /// seçim tuşu <see cref="Baskin.UnitKey"/> ('1'–'3'). Örnek tahtada eski türlerin harfi.
        /// </summary>
        static void Pick(LiveRaidDataSource src, char letter)
        {
            var u = src.State?.Units.FirstOrDefault(x => Baskin.IsSpecialist(x) && Baskin.OnBoard(x) && Rev6Ek4RaidScenes.Is(x, letter));
            src.Select(u != null ? Baskin.UnitKey(src.State, u) : letter);
        }
        static bool RaidOpen => RaidLauncher.IsRaidLoaded;

        static ShiftSwitch ShiftLever => Get<ShiftSwitch>(Close, "shiftSwitch");
        static ShiftReceiptPaper Paper => Get<ShiftReceiptMachine>(Close, "machine")?.Paper;

        static Camera RaidCamera()
        {
            var scene = SceneManager.GetSceneByName(RaidLauncher.SceneName);
            if (!scene.IsValid() || !scene.isLoaded) return null;
            return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(false)).FirstOrDefault(c => c.enabled);
        }

        static Camera CurrentCamera()
        {
            if (RaidOpen) { var raid = RaidCamera(); if (raid != null) return raid; }
            var rig = Rig;
            if (rig != null) return rig.View;
            var entrance = Object.FindFirstObjectByType<EntranceCamera>(FindObjectsInactive.Include);
            return entrance != null ? entrance.View : Camera.main;
        }

        static bool needReload;
        static PhysicsRaycaster disabledRaycaster;

        /// <summary>Editördeki gerçek imleç görüntüye üzerine gelme etiketi düşürmesin (<c>SiginakCaptureSet</c> ile aynı): odanın fizik ışını kapalı.</summary>
        static void PhysicsOff()
        {
            var cam = Rig != null ? Rig.View : null;
            var ray = cam != null ? cam.GetComponent<PhysicsRaycaster>() : null;
            if (ray != null && ray.enabled) { ray.enabled = false; disabledRaycaster = ray; }
        }

        static void RestoreEnvironment(DeskLang lang)
        {
            if (disabledRaycaster != null) disabledRaycaster.enabled = true;
            disabledRaycaster = null;
            if (DeskLoc.Instance.Lang != lang) DeskLoc.Instance.SetLanguage(lang);
        }

        static void HideAllHover()
        {
            foreach (var tag in Object.FindObjectsByType<HoverTag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tag != null && tag.Owner != null) tag.Hide(tag.Owner);
        }

        /// <summary>
        /// Ek 4 · E4 adım 0a (test_arac §2.1): imlecin park yeri, ekranın dışı. GraphicRaycaster ve PhysicsRaycaster ekran dikdörtgeni dışını
        /// atar: hiçbir yüzey üzerine gelme almaz, <c>HoverTag</c>'ın imleç izleyen yerleşimi (HoverTag.cs Place) da bayat fareyi okumaz.
        /// </summary>
        public static readonly Vector2 ParkedMouse = new Vector2(-4000f, -4000f);

        /// <summary>Fareyi ekran dışına koyar (yalnız Play'de; Edit'te ve fare yokken hiçbir şey yapmaz). Bayat editör imleci E3 12c'de K23'te
        /// etiket açmıştı; PROMPT §3.1: "imleç gizli, hover etiketleri yalnız hover gösteren kartlarda".</summary>
        static void ParkMouse()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null || !Application.isPlaying) return;
            UnityEngine.InputSystem.LowLevel.InputState.Change(m.position, ParkedMouse);
        }

        /// <summary>Görünür kalan etiket (gizlenemeyen, sahibi olmayan kâğıt): yolu ve sahibi; yoksa null.</summary>
        static string VisibleHoverOwner()
        {
            foreach (var tag in Object.FindObjectsByType<HoverTag>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (tag != null && tag.Visible) return PathOf(tag.transform) + (tag.Owner is Object o && o != null ? " (" + o.name + ")" : "");
            return null;
        }

        // ---------------------------------------------------------------- ölçüm ve görüntü

        static string ShotName(string id) => "A10_" + id + "_" + Cur.Suffix + ".png";

        /// <summary>
        /// Bir durumun taraması ve görüntüsü. Biri atarsa öteki yine çalışır; hatalar adımı FAIL yapar.
        /// <para>Ek 4 · E4 adım 0a: <paramref name="keepHover"/> false ise (varsayılan) önce imleç ekran dışına (<see cref="ParkMouse"/>) ve
        /// bütün etiketler kapanır (<see cref="HideAllHover"/>); yine görünen etiket nota UYARI olarak düşer. Etiketi bilerek açan adımlar
        /// (M2, MS, K3a, K4m, K4n, A7, H1, Z9, KLSt; ForceTag ve Sweep yalnız tarar) <c>keepHover</c>'ı true verir. Kimlik listesi yerine
        /// parametre: adım adı değişince koruma sessizce kaybolmaz (<c>Rev6Ek4BaseTests.Capture_ParksMouse_UnlessKeepHover</c> kaynağı tarar).</para>
        /// </summary>
        static void Capture(string id, bool shot = true, Func<TMPro.TMP_Text, bool> only = null, Camera camera = null, bool keepHover = false)
        {
            if (!keepHover)
            {
                ParkMouse();
                HideAllHover();
                string stray = VisibleHoverOwner();
                if (stray != null) Cur.Note(id + ": UYARI görünür etiket " + stray);
            }
            string scan = null, file = null;
            Exception first = null;
            try { scan = SiginakTextScan.ScanLiveAll(camera != null ? camera : CurrentCamera(), id, only); }
            catch (Exception e) { first = e; scan = "tarama hatası: " + e.Message; }
            if (shot)
            {
                try
                {
                    string path = Path.Combine(OutDir, ShotName(id));
                    if (EvidenceBlocked(path)) throw new InvalidOperationException("kanıt koruması: " + path + " yazılmadı");
                    // Ek5-A8b: "hud: off" koşusunda ekran üstü tuvaller yalnız çekim boyunca kapalı (hata olsa da geri açılır)
                    file = Rev6Ek4Capture.WithHud(Cur == null || Cur.Hud, () => CorrigibleDebug.Capture(path));
                    Cur.Shot(path);
                }
                catch (Exception e) { first = first ?? e; file = "görüntü hatası: " + e.Message; }
            }
            Cur.Note(id + ": " + (scan ?? "-") + (file != null ? " · " + Path.GetFileName(file) : ""));
            if (first != null) throw first;
        }

        /// <summary>Oda kamerasıyla (Overlay'siz) görüntü: raf ve K5a gibi Overlay dışı kareler için (<see cref="SiginakCapture.Render"/>; rig'in pozu geri alınır).</summary>
        static void RenderRoom(string id, string pose)
        {
            if (EvidenceBlocked(SiginakCapture.OutDir)) throw new InvalidOperationException("kanıt koruması: " + SiginakCapture.OutDir + " yazılmadı");
            string path = SiginakCapture.Render(pose, ShotName(id));
            Cur.Shot(Path.Combine(OutDir, ShotName(id)));
            Cur.Note(id + " oda görüntüsü: " + path);
        }

        // ---------------------------------------------------------------- kâğıt dikdörtgenleri (Ek 4 · E3 adım 0a, K11)

        /// <summary>Kâğıt dikdörtgenleri dosyasının adı (karenin yanında): <c>A10_&lt;adım&gt;_&lt;TR|EN&gt;_kagitlar.json</c>.</summary>
        public static string PapersName(string id, string suffix) => "A10_" + id + "_" + suffix + "_kagitlar.json";

        /// <summary>Görüntü alanı noktası (0–1, sol alt köken) → kare pikseli (1920 × 1080, sol üst köken, y aşağı). Kare
        /// (<see cref="CorrigibleDebug.Capture"/>) 1920 × 1080 çizilir; editörün <c>Screen.width</c>'i Game görünümünün penceresidir, kullanılmaz.</summary>
        static Vector2 ToFrame(Vector2 viewport) => new Vector2(viewport.x * 1920f, (1f - viewport.y) * 1080f);

        /// <summary>RectTransform'un kare pikselindeki köşeleri (<c>GetWorldCorners</c> sırası: sol alt, sol üst, sağ üst, sağ alt).
        /// Overlay tuvalde dünya köşeleri tuvalin piksel alanındadır (<c>pixelRect</c>); kameralı ya da dünya tuvalinde kamerayla izdüşürülür.</summary>
        static Vector2[] ScreenCorners(RectTransform rt)
        {
            var world = new Vector3[4];
            rt.GetWorldCorners(world);
            var canvas = rt.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                var area = canvas != null ? canvas.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
                return world.Select(p => ToFrame(new Vector2((p.x - area.x) / Mathf.Max(1, area.width), (p.y - area.y) / Mathf.Max(1, area.height)))).ToArray();
            }
            var cam = canvas.worldCamera != null ? canvas.worldCamera : CurrentCamera();
            return world.Select(p => ToFrame(cam.WorldToViewportPoint(p))).ToArray();
        }

        /// <summary>Dünyadaki dikdörtgen kâğıdın (merkezi kökte, x sağa, y yukarı; metre) kare pikselindeki köşeleri, aynı sırayla.</summary>
        static Vector2[] QuadCorners(Transform t, float widthM, float heightM)
        {
            var cam = CurrentCamera();
            float x = widthM / 2, y = heightM / 2;
            return new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) }
                .Select(p => ToFrame(cam.WorldToViewportPoint(t.TransformPoint(p)))).ToArray();
        }

        /// <summary>yazi_olc'un <c>--kagitlar</c> biçimi: merkez, boyut (üst ve sol kenarın boyu), <c>aciDerece</c> tuval yönünde (y aşağı,
        /// + saat yönü; Unity'nin +z dönüşü eksi). Köşeler <see cref="ScreenCorners"/> sırasıyla.</summary>
        static string PaperJson(string name, Vector2[] c)
        {
            var centre = (c[0] + c[1] + c[2] + c[3]) / 4f;
            var top = c[2] - c[1];
            float w = top.magnitude, h = (c[0] - c[1]).magnitude;
            float angle = Mathf.Atan2(top.y, top.x) * Mathf.Rad2Deg;
            string F(float v, string f) => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);
            return "{\"ad\":\"" + name + "\",\"merkez\":[" + F(centre.x, "0.0") + "," + F(centre.y, "0.0") + "],\"boyut\":[" + F(w, "0.0") + "," + F(h, "0.0") +
                   "],\"aciDerece\":" + F(angle, "0.00") + "}";
        }

        /// <summary>Adımın kâğıt dikdörtgenlerini karenin yanına yazar (kare zinciri <c>&lt;kart&gt;_kagitlar.json</c> olarak kopyalar).</summary>
        static void WritePapers(string id, params (string name, Vector2[] corners)[] papers)
        {
            string path = Path.Combine(OutDir, PapersName(id, Cur.Suffix));
            if (EvidenceBlocked(path)) throw new InvalidOperationException("kanıt koruması: " + path + " yazılmadı");
            var rows = papers.Where(p => p.corners != null && p.corners.Length == 4).Select(p => PaperJson(p.name, p.corners)).ToList();
            if (rows.Count == 0) throw new InvalidOperationException(id + ": kâğıt dikdörtgeni yok");
            File.WriteAllText(path, "[" + string.Join(",\n ", rows) + "]\n");
            Cur.Note(id + " kâğıtlar: " + string.Join(" ; ", rows));
        }

        /// <summary>HUD yazı dökümünün adı (karenin yanında): <c>A10_&lt;adım&gt;_&lt;TR|EN&gt;_yazi.json</c> (Ek5-E13a).</summary>
        public static string TextsName(string id, string suffix) => "A10_" + id + "_" + suffix + "_yazi.json";

        /// <summary>Kare anındaki ekran üstü yazıları karenin yanına yazar (<see cref="Rev6HudTextDump"/>; zincir <c>&lt;kart&gt;_yazi.json</c>
        /// olarak kopyalar). HUD kapalı koşuda (<c>hud: off</c>) yazılmaz.</summary>
        static void WriteTexts(string id)
        {
            if (Cur != null && !Cur.Hud) return;
            string path = Path.Combine(OutDir, TextsName(id, Cur.Suffix));
            if (EvidenceBlocked(path)) throw new InvalidOperationException("kanıt koruması: " + path + " yazılmadı");
            var runs = Rev6HudTextDump.Scan();
            File.WriteAllText(path, Rev6HudTextDump.Json(ShotName(id), runs));
            Cur.Note(id + " yazı dökümü: " + runs.Count + " parça");
        }

        static string WriteGray(List<string> shots)
        {
            int n = 0;
            foreach (var path in shots.Where(File.Exists).Distinct())
            {
                if (EvidenceBlocked(path)) continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try
                {
                    tex.LoadImage(File.ReadAllBytes(path));
                    var px = tex.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        byte g = (byte)Mathf.RoundToInt(((Color)px[i]).grayscale * 255);
                        px[i] = new Color32(g, g, g, 255);
                    }
                    tex.SetPixels32(px);
                    File.WriteAllBytes(Path.ChangeExtension(path, null) + "_gray.png", tex.EncodeToPNG());
                    n++;
                }
                finally { Object.DestroyImmediate(tex); }
            }
            return n.ToString();
        }

        // ---------------------------------------------------------------- oyunu kurmak (dil önce değişti, §0.4.3)

        static string BriefingState() => typeof(SiginakBriefing).GetField("state", Members)?.GetValue(Briefing)?.ToString() ?? (Briefing.Busy ? "Ready" : "Idle");

        static IEnumerator SkipToDocument()
        {
            float until = Time.realtimeSinceStartup + 10;
            while (BriefingState() != "Ready")
            {
                Briefing.Skip();
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("emir belgesi hazır olmadı (" + BriefingState() + ")");
                yield return null;
            }
        }

        static IEnumerator PressStart()
        {
            for (int press = 0; press < 3 && BriefingState() == "Ready"; press++)
            {
                yield return WaitFor(() => !(Get<object>(Briefing, "view") is BriefingView v && v != null && v.Animating), 5, "emir belgesi canlanması bitmedi");
                Call(Briefing, "Action");
                yield return null;
            }
            yield return WaitFor(() => !Briefing.Busy, 10, "emir belgesi kapanmadı (BAŞLA)");
            yield return WaitFor(() => !Game.StoryHold, 3, "hikâye kilidi kalkmadı");
        }

        /// <summary>
        /// Yeni harekât (tohum 79). <paramref name="passBriefing"/> false ise belge hazır beklerken durur (BR). Hata sonrası sahne yeniden yüklenir.
        /// </summary>
        static IEnumerator Fresh(bool passBriefing = true)
        {
            if (needReload) yield return LoadDesk(GameLaunch.Mode.None);
            if (Game == null) throw new InvalidOperationException("GameController yok (DeskGame açık değil)");
            Game.NewGame(Seed);
            // Menüden gelen oyuncuda kayıt özeti yoktur (SiginakBriefing.OpenOpening(entrance: true)); doğrudan DeskGame açılışının "KAYIT VAR" uyarısı
            // (geliştirici yolu, PLAN:140) durumlara düşmesin. Kayıt sekmesini BR bir kez gösterir: passBriefing false iken dokunulmaz.
            if (passBriefing) typeof(SiginakBriefing).GetField("save", Members)?.SetValue(Briefing, null);
            yield return SkipToDocument();
            if (passBriefing)
            {
                yield return PressStart();
                Rig.Snap(SiginakPose.Desk);
            }
            ClearTelexStrip();
            yield return PrinterDone();
            yield return Frames(3);
            PhysicsOff();
            ParkMouse();
        }

        static IEnumerator LoadDesk(GameLaunch.Mode mode)
        {
            GameLaunch.Pending = mode;
            var op = SceneUtility.GetBuildIndexByScenePath(SiginakTextScan.DeskScene) >= 0
                ? SceneManager.LoadSceneAsync(SiginakTextScan.DeskScene, LoadSceneMode.Single)
                : EditorSceneManager.LoadSceneAsyncInPlayMode(SiginakTextScan.DeskScene, new LoadSceneParameters(LoadSceneMode.Single));
            if (op == null) throw new InvalidOperationException("DeskGame yüklenemedi");
            while (!op.isDone) yield return null;
            yield return Frames(2);
            needReload = false;
            if (mode == GameLaunch.Mode.None) yield return WaitFor(() => Briefing != null && Briefing.Busy, 6, "açılış başlamadı");
            else yield return WaitFor(() => GameLaunch.Pending == GameLaunch.Mode.None, 3, "kayıttan devam alınmadı");
            PhysicsOff();
            ParkMouse();
        }

        /// <summary>V.(n+1) kapıda/masada: <c>AdmissionFixtures</c> tarifi (panonun açılış komutları + kapanışlar).</summary>
        static Simulation FixtureAt(int day, bool exact = true)
        {
            var sim = AdmissionFixtures.NewSimulation(Seed);
            AdmissionFixtures.CloseTo(sim, day);
            if (exact && sim.S.Day != day) throw new InvalidOperationException($"fikstür {day}. güne varmadı (gün {sim.S.Day}: kapanış reddedildi)");
            return sim;
        }

        /// <summary>
        /// K1 fikstürü (Ek 4 · E2 adım 0b): <see cref="FixtureAt"/> gibi gerçek kapanışlar, ama karar bekleyen olay kapanışı durdurursa
        /// (<see cref="Simulation.PrintShift"/> reddeder; tohum 79'da 7. günde) olay tutanağı güvenli seçenekle (yoksa ilk açık seçenekle)
        /// karara bağlanır (<c>event_decide</c>; kayda girer). Hedef günde de bekleyen olay kalmaz: tasarımın K1'inde şalter hazırda.
        /// Hedef günde kapıda bekleyen aday grubu gerçek komutla geri çevrilir (<see cref="Simulation.PassCandidates"/>,
        /// <c>candidate_pass</c>; ceza yok): tasarımın K1'inde kapıda dikkat yok (üç mücevher sönük), bekleyen aday ise kapı lambasını
        /// (<c>DoorProp.lampLight</c>, amber nokta ışık, menzil 3,5 m) yakar ve dolap kapağıyla tavanı ısıtırdı (Ek 4 · E2 adım 0, düzeltme 1).
        /// Varamazsa vardığı gün döner (veri). Kararlar nota yazılır.
        /// </summary>
        static Simulation FixtureDecided(int day, string id)
        {
            var sim = AdmissionFixtures.NewSimulation(Seed);
            var decided = new List<string>();
            for (int guard = 0; guard < 64; guard++)
            {
                if (sim.PendingShelterEvent != null)
                {
                    var options = sim.ShelterEventOptions();
                    var pick = options.FirstOrDefault(o => o.Safe && o.Open) ?? options.FirstOrDefault(o => o.Open);
                    string kind = sim.PendingShelterEvent.Kind;
                    if (pick == null || !sim.DecideShelterEvent(pick.Id).Ok) break;
                    decided.Add("g" + sim.S.Day + " " + kind + "→" + pick.Id);
                }
                if (sim.S.Day >= day || !sim.PrintShift().Ok || !sim.FileShift(sim.Board.ReceiptId).Ok) break;
            }
            int waiting = sim.Admission?.Group.Count ?? 0;
            bool passed = waiting > 0 && sim.PassCandidates().Ok;
            Cur?.Note(id + " fikstürü: gün " + sim.S.Day + " (V." + (sim.S.Day + 1).ToString("000") + ")" +
                      (decided.Count > 0 ? " · olay kararları " + string.Join(", ", decided) : "") +
                      (sim.PendingShelterEvent != null ? " · BEKLEYEN OLAY" : "") +
                      (waiting == 0 ? " · kapı boş" : passed ? " · kapıdaki " + waiting + " aday geri çevrildi" : " · kapıda " + waiting + " aday (geri çevrilemedi)"));
            return sim;
        }

        /// <summary>Fikstürü kayıt dosyasına yazar, KAYITTAN DEVAM eder ve dönüş açılışını atlatır (K1'de durur; AdmissionPlayKit.ContinueFrom ile aynı).</summary>
        static IEnumerator ContinueFrom(Simulation sim)
        {
            sim.Record.day = sim.S.Day;
            string desk = Path.Combine(SaveStore.StorageDirectory, SiginakDeskStore.FileName);
            if (File.Exists(desk)) File.Delete(desk);
            SaveStore.Write(sim.Record);
            if (SaveStore.Load() == null) throw new InvalidOperationException("fikstür kaydı okunamadı");
            yield return LoadDesk(GameLaunch.Mode.Continue);
            float until = Time.realtimeSinceStartup + 10;
            while (Briefing.Busy)
            {
                Briefing.Skip();
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("dönüş açılışı bitmedi");
                yield return null;
            }
            yield return WaitFor(() => !Game.StoryHold, 3, "kayıttan devamda hikâye kilidi kalkmadı");
            yield return PrinterDone();
            yield return Frames(3);
            PhysicsOff();
            ParkMouse();
        }

        static IEnumerator ToPose(SiginakPose pose, float settle = 0.5f)
        {
            Rig.Focus(pose);
            yield return WaitFor(() => !Rig.InTransition && Rig.Current == pose, 5, "poz: " + pose);
            yield return Wait(settle);
        }

        // ---------------------------------------------------------------- Giris (M0–MS)

        static EntranceController Entrance => Object.FindFirstObjectByType<EntranceController>(FindObjectsInactive.Include);
        static TimeClock Clock => Get<TimeClock>(Entrance, "clock");
        static IEnumerator MenuReady()
        {
            if (needReload)
            {
                var load = SceneManager.LoadSceneAsync(GameLaunch.EntranceScene, LoadSceneMode.Single);
                if (load == null) throw new InvalidOperationException("Giris yüklenemedi");
                while (!load.isDone) yield return null;
                yield return Frames(2);
                needReload = false;
            }
            var ctrl = Entrance;
            if (ctrl == null) throw new InvalidOperationException("EntranceController yok (Giris açık değil)");
            yield return WaitFor(() => ctrl.Ready, 6, "menü hazır olmadı");
            PhysicsOffEntrance();
        }

        static void PhysicsOffEntrance()
        {
            var view = Get<EntranceCamera>(Entrance, "cam")?.View;
            var ray = view != null ? view.GetComponent<PhysicsRaycaster>() : null;
            if (ray != null && ray.enabled) { ray.enabled = false; disabledRaycaster = ray; }
        }

        /// <summary>Menü kamerasını bir poza oturtur (Rev6: çapa, dikey FOV ve lens kaydırması EntranceController'ın MenuPose alanında).</summary>
        static IEnumerator CamMenu(string poseField)
        {
            var ctrl = Entrance;
            var cam = Get<EntranceCamera>(ctrl, "cam");
            var pose = Get<MenuPose>(ctrl, poseField);
            if (cam == null || pose.anchor == null) throw new InvalidOperationException("çapa yok: " + poseField);
            cam.Go(pose, 0);
            yield return Frames(2);
        }

        static IEnumerator B1()
        {
            if (Cur.BootLang != DeskLang.En)
                throw new InvalidOperationException("Temiz EN açılış için Play'den önce PlayerPrefs corrigible.language=en olmalı (şimdi " + Cur.BootLang + ")");
            yield return MenuReady();
            yield return CamMenu("overview");
            Capture("B1");
        }

        static IEnumerator M0a()
        {
            yield return MenuReady();
            Clock.HideCard();
            yield return CamMenu("overview");
            yield return Wait(0.3f);
            yield return MenuSettled("M0a");
            Capture("M0a");
        }

        static IEnumerator M0b()
        {
            yield return MenuReady();
            Clock.ShowCard(13, 3, 12);
            yield return CamMenu("overview");
            // Eskiden yalnız 0,3 s beklenirdi: kepenk 0,35 s'de kalkar (menu.rev6.shutterS), kare onu yarıda ve her koşuda başka
            // yerde yakalıyordu (E1 adım 6: iki çekim arasında kart rafında 2149 piksel)
            yield return Wait(0.3f);
            yield return MenuSettled("M0b");
            Capture("M0b");
        }

        static IEnumerator M1()
        {
            yield return MenuReady();
            var cabinet = SettingsCabinet.Instance;
            if (cabinet == null) throw new InvalidOperationException("dolap yok");
            cabinet.RequestOpen();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Open, 4, "dolap açılmadı");
            yield return Wait(0.4f);
            Capture("M1");
            yield return Sweep("M1");
            cabinet.Close();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Closed, 4, "dolap kapanmadı");
        }

        static IEnumerator M2()
        {
            yield return MenuReady();
            Clock.ShowCard(13, 3, 12);
            yield return CamMenu("clockPose");
            // Rev6 M2: kartın üzerine gelinir: kart 45 mm kalkar, kâğıt etiket kartın solunda
            var card = Get<DeskTarget>(Clock, "cardTarget");
            card.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return Wait(0.6f);
            var cardTag = TagOf(card);
            yield return WaitFor(() => cardTag != null && cardTag.Visible && cardTag.Owner == (IHoverSource)card, 2, "DEVAM etiketi açılmadı");
            yield return MenuSettled("M2");
            Capture("M2", keepHover: true);
            card.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
        }

        static IEnumerator M2c()
        {
            yield return MenuReady();
            var clock = Clock;
            clock.ShowCard(13, 3, 12);
            yield return CamMenu("clockPose");
            if (!clock.Armed) Call(clock, "Stack");
            if (!clock.Armed) throw new InvalidOperationException("yeni harekât kurulmadı");
            yield return Wait(0.3f);
            Capture("M2c");
            yield return Sweep("M2c");
            clock.Disarm();
        }

        static IEnumerator Ms()
        {
            yield return MenuReady();
            var sw = Get<ShiftSwitch>(Entrance, "mainSwitch");
            if (sw == null) throw new InvalidOperationException("ÇIKIŞ yok");
            sw.Press();   // 1. adım: sarı dil kalkar, kamera MS pozuna gider (EntranceController.SwitchArmed)
            yield return WaitFor(() => !sw.Moving, 3, "dil kalkmadı");
            yield return Wait(0.6f);
            // Rev6 MS: ÇIKIŞ'ın üzerine gelinir (M2'deki kart gibi), üç satırlı etiket kolun sağında. Eskiden burada ForceTag vardı: etiketi
            // açıp yazılarını ölçüyor, ama finally'de kare çekilmeden kapatıyordu; MS karesinde etiket hiç yoktu (Ek 4 · E1 adım 6)
            var exit = sw.Target;
            var exitTag = TagOf(exit);
            exit.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return WaitFor(() => exitTag != null && exitTag.Visible && exitTag.Owner == (IHoverSource)exit, 2, "ÇIKIŞ etiketi açılmadı");
            yield return Frames(2);
            yield return MenuSettled("MS");
            Capture("MS", keepHover: true);
            exit.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return Sweep("MS_dil");
            sw.Cancel();
            yield return WaitFor(() => !sw.Moving, 3, "kapak kapanmadı");
            yield return CamMenu("overview");
        }

        /// <summary>
        /// Menüde hareket eden her şey durana dek bekler; aynı adım her koşuda bayt bayt aynı kareyi versin (Ek 4 · E1 adım 8): kamera
        /// geçişi ve Rev6Son karışımı, puantaj saatinin DEVAM kepengi, kartın kalkışı, kıskaç, kart eğimi, damga ve yeni damga satırı,
        /// ÇIKIŞ'ın dili ve kolu. Parçalar MoveTowards ile hedefe tam varır; bekleme bu eşitliği arar (süreyle değil).
        /// </summary>
        static IEnumerator MenuSettled(string what)
        {
            var ctrl = Entrance;
            var cam = Get<EntranceCamera>(ctrl, "cam");
            var son = Get<Rev6SonDriver>(cam, "son");
            var clock = Clock;
            var sw = Get<ShiftSwitch>(ctrl, "mainSwitch");
            yield return WaitFor(() => (cam == null || !cam.Moving) && (son == null || !Get<bool>(son, "blending")) && ClockSettled(clock) &&
                                       (sw == null || !sw.Moving), 3, what + ": menü durulmadı");
        }

        /// <summary>Puantaj saatinin bütün animasyonları hedefinde mi (TimeClock.Update'in MoveTowards'ları ve damga).</summary>
        static bool ClockSettled(TimeClock clock)
        {
            if (clock == null) return true;
            if (clock.Punching || Get<TMPro.TMP_Text>(clock, "newRow") != null) return false;
            bool armed = clock.Armed;
            bool lifted = Get<bool>(clock, "cardHovered") && clock.HasCard;
            return Get<float>(clock, "shutterK") == Get<float>(clock, "shutterGoal") &&
                   Get<float>(clock, "hoverK") == (lifted ? 1f : 0f) &&
                   Get<float>(clock, "tilt") == (armed ? 1f : 0f) &&
                   Get<float>(clock, "clipAngle") == (armed ? Get<float>(clock, "clipOpenDeg") : 0f);
        }

        /// <summary>
        /// M3 (Rev6; Ek 4 E1 adım 7, K36): menü DEVAM pozuna denetleyicinin kendi yolundan gider (ShowClock; kamera çekicinin doğrudan
        /// geçişi denetleyiciye "M2'de" dedirtmez), kart orada saate basılır; kamera damgada cameraS'de (0,4 s) M0'a döner. Üç kare: tıktan
        /// hemen önceki an (M3-1: M2 kadrajı, kart rafta; tasarımın 1. paneli "0,0 s" kartı rafta ve kesik okla gösterir, 8d tur 17),
        /// lambalar sönmüş ve başlık lekesi yarıda (M3b = M3-2, damgadan 0,6 s: M0 kadrajı), kararmanın sonu ve hayalet başlık
        /// (M3c = M3-3: örtü tam kapandığı ilk kare, damgadan fadeAtS + blackS = 0,95 s). Dördüncü kare (M3d = M3-4, Ek 4 · E2 adım 0b)
        /// DeskGame'in kısa dönüşünde (<see cref="M3dShot"/>): bunun için damgadan önce fikstür kaydı yazılır (kayıtsız KAYITTAN DEVAM
        /// "Kayıt açılamadı" der ve tam açılışı oynatır; menü kaydı yalnız açılışta okur, menü hazır olduktan sonra yazılan kayıt M3-1…3'ü
        /// değiştirmez). Kayıttan sonraki dört kare <see cref="Guarded"/> içinde koşar; hangisi düşerse düşsün menü yeniden yüklenir ve kayıt
        /// silinir (<see cref="DropFixtureSave"/>).
        /// </summary>
        static IEnumerator M3()
        {
            yield return MenuReady();
            // M3d'nin kaydı: menü kaydı yalnız Start'ta okur (EntranceController.Start), M3-1…3'ün ekranı değişmez. Fikstür (13 kapanış)
            // damgadan hemen önce hesaplanınca çöp toplayıcı damgadan sonraki bir kareyi uzatıyor, M3b 0,6 s yerine ≈ 1 s'de çekiliyordu
            // (Ek 4 · E2 adım 0): kayıt bu yüzden kareden önce yazılır, çöp toplanır ve menü birkaç kare dinlenir.
            WriteFixtureSave(FixtureDecided(13, "M3d"));
            // Kayıttan sonraki her şey kendi pompasında koşar: M3, M3b, M3c ya da M3d hangisi düşerse düşsün menü yeniden yüklenir ve kayıt
            // silinir (iterator'ın finally'si yield edemez; Ek 4 · E2 adım 0, düzeltme 4). Hata temizlikten sonra atılır.
            Exception failure = null;
            yield return Guarded(M3Shots(), e => failure = e);
            yield return DropFixtureSave();
            if (failure != null) throw failure;
        }

        /// <summary><see cref="M3"/>'ün kareleri (kayıt yazıldıktan sonra): M3, M3b, M3c ve M3d.</summary>
        static IEnumerator M3Shots()
        {
            GC.Collect();
            yield return Frames(3);
            var clock = Clock;
            var ctrl = Entrance;
            clock.ShowCard(13, 3, 12);
            var cam = Get<EntranceCamera>(ctrl, "cam");
            Call(ctrl, "ShowClock");
            yield return WaitFor(() => !cam.Moving, 2, "M2'ye varılmadı");
            yield return Frames(2);
            yield return MenuSettled("M3");
            Capture("M3");
            float stamped = -1;
            System.Action onStamp = () => stamped = Time.unscaledTime;
            clock.Stamped += onStamp;
            Call(ctrl, "Enter", GameLaunch.Mode.Continue);
            yield return WaitFor(() => stamped >= 0, 4, "damga yok");
            clock.Stamped -= onStamp;
            yield return WaitFor(() => Time.unscaledTime - stamped >= 0.6f, 2, "zaman");
            Capture("M3b");
            var fade = Get<UnityEngine.UI.Image>(ctrl, "fade");
            yield return WaitFor(() => fade != null && fade.color.a >= 0.999f, 2, "kararma bitmedi");
            Capture("M3c");
            yield return M3dShot(stamped);
        }

        /// <summary>Fikstürü test deposuna kayıt olarak yazar (<see cref="ContinueFrom"/>'un ilk yarısı; sahne yüklemez).</summary>
        static void WriteFixtureSave(Simulation sim)
        {
            sim.Record.day = sim.S.Day;
            DeleteSaves();
            SaveStore.Write(sim.Record);
            if (SaveStore.Load() == null) throw new InvalidOperationException("fikstür kaydı okunamadı");
            Cur.Note("M3d kaydı: gün " + sim.S.Day + " · " + SaveStore.StorageDirectory);
        }

        /// <summary>Test deposundaki kaydı ve masanın yan dosyasını siler.</summary>
        static void DeleteSaves()
        {
            SaveStore.Delete();
            string desk = Path.Combine(SaveStore.StorageDirectory, SiginakDeskStore.FileName);
            if (File.Exists(desk)) File.Delete(desk);
        }

        /// <summary>
        /// M3'ün temizliği (kare alınsa da düşse de): menü yeniden yüklenir (DeskGame'in GameController'ı Play kapanırken OnApplicationQuit ile
        /// kaydı yeniden yazardı; teleks satırları da yan dosyayı yazar; sahne damgadan sonra yükleniyor olabilir), sonra kayıt ve masa yan
        /// dosyası silinir: M0a'nın yeniden denemesi ve sonraki işler boş depo görür.
        /// </summary>
        static IEnumerator DropFixtureSave()
        {
            needReload = true;
            var load = SceneManager.LoadSceneAsync(GameLaunch.EntranceScene, LoadSceneMode.Single);
            if (load == null) { DeleteSaves(); throw new InvalidOperationException("Giris yüklenemedi (kayıt yine de silindi)"); }
            while (!load.isDone) yield return null;
            yield return Frames(2);
            DeleteSaves();
            Cur.Note("M3: menü yeniden yüklendi, kayıt silindi (" + (File.Exists(SaveStore.SavePath) ? "KAYIT DURUYOR" : "depo boş") + ")");
        }

        /// <summary><paramref name="body"/>'yi kendi pompasında yürütür; istisnayı yutup <paramref name="failed"/>'e verir.</summary>
        static IEnumerator Guarded(IEnumerator body, Action<Exception> failed)
        {
            var pump = new Pump(body);
            while (pump.MoveNext()) yield return null;
            if (pump.Failure != null) failed(pump.Failure);
        }

        /// <summary>
        /// M3d (M3-4; Ek 4 · E2 adım 0b, K5, K6): damgadan sonra DeskGame yüklenir, <see cref="SiginakBriefing.OpenReturn"/> kısa dönüşü oynar
        /// (<c>brief</c>, <c>deskAt</c> &gt; 0): masa lambası damgadan <c>motion.entrance.m3.deskLampAtS</c> sonra 0,1 s'de, ampul ondan
        /// <c>motion.opening.returnS</c> sonra düz çizgiyle K1'e. Kare ampul 1'e varıp açılış bittikten (End ipucu, +0,05 s) iki kare sonra
        /// (damgadan ≈ 1,9 s; oda K1 tarifinde, bütün dinleyiciler güncel).
        /// Editörde DeskGame'in ilk karesi (kayıttan devamın yeniden oynatması ve ilk çizim) ≈ 1,4 s sürüyor ve açılışın saati o karenin
        /// başında başladığı için rampa tek karede atlanır; kare o zaman damgadan ≈ 2,4 s'de gelir (ışık yine K1; ipuçları aynı karede).
        /// Gerçek <c>deskAt</c>, zaman damgası ve kare süreleri nota yazılır. Zaman Time.captureDeltaTime ile sabitlenemez: açılış
        /// unscaledTime ile yürür, o da gerçek zamandır (denendi, Ek 4 · E2 adım 0). Sonra <see cref="M3"/> <see cref="DropFixtureSave"/> ile
        /// temizler.
        /// Radyal örtü (Ek 4 · E2 8a, K5, K6): <c>OpeningSequence.radialShade</c> oda K1'e vardığı ilk kareye dek tam, o kareden
        /// <c>motion.entrance.m3.radialFadeS</c> içinde söner. Tasarımın 4. paneli o anı gösterir ("1,8 s": ışık K1, örtü tam); oyunda bu an tek
        /// karedir ve o karede öbür dinleyiciler bir kare geride kalabilir. Kare bu yüzden dinleyiciler oturduktan sonra (yukarıdaki iki kare)
        /// alınır ve sönüşün saati ampulün 1'e vardığı karede kare için tutulur (<c>radialFrom</c> sonsuz: örtü tam kalır); kareden sonra
        /// bırakılır. Örtünün K1 karesindeki ve karedeki alfası nota yazılır.
        /// </summary>
        static IEnumerator M3dShot(float stamped)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == GameLaunch.DeskScene && Any<OpeningSequence>() != null && Rig != null, 10,
                "DeskGame yüklenmedi");
            var seq = Any<OpeningSequence>();
            yield return WaitFor(() => seq.Playing, 3, "dönüş açılışı başlamadı");
            PhysicsOff();
            ParkMouse();
            bool brief = Get<bool>(seq, "brief");
            float deskAt = Get<float>(seq, "deskAt"), started = Get<float>(seq, "startedAt");
            if (!brief || deskAt <= 0)
                throw new InvalidOperationException($"kısa dönüş oynamadı (brief {brief}, deskAt {deskAt:0.000}); kayıt açılamadı mı?");
            var theme = SiginakTheme.Active;
            float lampAtS = theme.NumberOf("motion.entrance.m3.deskLampAtS", 1.2f), returnS = theme.NumberOf("motion.opening.returnS", 0.6f);
            var bulb = Get<BulbFlicker>(seq, "bulb");
            var radial = Get<UnityEngine.UI.Image>(seq, "radialShade");
            if (radial == null) throw new InvalidOperationException("radyal örtü bağlı değil (OpeningSequence.radialShade; Ek 4 · E2 8a)");
            float RadialA() => radial.gameObject.activeInHierarchy ? radial.color.a : 0;
            var ticks = new List<string>();
            int lastFrame = -1;
            yield return WaitFor(() =>
            {
                if (Time.frameCount != lastFrame)
                {
                    lastFrame = Time.frameCount;
                    ticks.Add($"{Time.frameCount}:{Time.unscaledTime - stamped:0.000}/{Time.unscaledDeltaTime:0.000}/{(bulb != null ? bulb.Scale : -1):0.00}/{RadialA():0.00}");
                }
                return bulb != null ? bulb.Scale >= 0.9999f : Time.unscaledTime - started >= deskAt + returnS;
            }, 6, "ampul K1'e çıkmadı");
            // Açılışın saati yükleme karesinin başında başlar (startedAt); o kare (Replay.Restore + ilk çizim) uzun sürerse lamba ve ampul
            // rampası tek karede atlanır, kare damgadan 1,8 s'den geç gelir. Kareler nota yazılır (Ek 4 · E2 adım 0, 8a'ya bulgu).
            float lit = Time.unscaledTime, radialAtK1 = RadialA();
            // 8a: sönüşün saati kare için tutulur (örtü tam kalır; yukarıdaki özet)
            Set(seq, "radialFrom", float.PositiveInfinity);
            // Ampulün 1'e vardığı karede öbür dinleyiciler (teleks şeridinin oda ışığı, ATLA plakası, poz ışığı) kendi Update'lerinde bir
            // önceki seviyeyi gösterebilir: açılış bitene (End ipucu) ve iki kare daha beklenir; oda o zaman K1'de
            yield return WaitFor(() => !seq.Playing, 2, "dönüş açılışı bitmedi");
            yield return Frames(2);
            Cur.Note("M3d kareleri (kare:damgadan s/unscaledΔ/ampul/örtü): " + string.Join(" ", ticks.Take(24)) + (ticks.Count > 24 ? " …" : "") +
                     $" · ampul 1'de damgadan {lit - stamped:0.000} s, örtü {radialAtK1:0.000}");
            float at = Time.unscaledTime, radialAtShot = RadialA();
            bool dimmed = bulb != null && Get<bool>(bulb, "dimmed");
            if (radialAtShot < 0.999f) throw new InvalidOperationException($"M3d: radyal örtü tam değil ({radialAtShot:0.000})");
            Capture("M3d");
            Set(seq, "radialFrom", Time.unscaledTime);
            Cur.Note($"M3d: açılış damgadan {started - stamped:0.000} s sonra, deskAt {deskAt:0.000} s, kare damgadan {at - stamped:0.000} s " +
                     $"(hedef {lampAtS + returnS:0.00}), ampul {(bulb != null ? bulb.Scale : -1):0.000}{(dimmed ? " KISIK" : "")}, " +
                     $"radyal örtü {radialAtShot:0.000} (K1 karesinde {radialAtK1:0.000}; sönüş kare için tutuldu), kare {Time.frameCount}");
        }

        static IEnumerator MenuSweep(string label)
        {
            yield return MenuReady();
            if (label == "M0") { Clock.ShowCard(13, 3, 12); yield return CamMenu("overview"); }
            else if (label == "M2") yield return CamMenu("clockPose");
            else yield return CamMenu("switchPose");
            yield return Sweep(label);
            if (label == "M0") yield return M0Targets();
        }

        /// <summary>
        /// H1 · M0'ın zorunlu hedefleri (PLAN §1.3 H1, DEFECTS §5.13): puantaj saati, kart, kart destesi (kurulu ve kurulmamış satır), son şalter ve kapı, kadraj
        /// süzgecine bakılmadan tek tek ölçülür (önceki koşuda M0 süpürmesi yalnız dolap hedeflerini verdi).
        /// </summary>
        static IEnumerator M0Targets()
        {
            var clock = Clock;
            var stack = Get<DeskTarget>(clock, "stackTarget");
            yield return ForceTag(Get<DeskTarget>(clock, "clockTarget"));
            yield return ForceTag(Get<DeskTarget>(clock, "cardTarget"));
            yield return ForceTag(stack);
            var sw = Get<ShiftSwitch>(Entrance, "mainSwitch");
            yield return ForceTag(sw != null ? sw.Target : null);
            foreach (var plate in new[] { "plateContinue", "plateNew", "plateSettings", "plateExit" }) yield return ForceTag(Get<DeskTarget>(Entrance, plate));
            if (stack == null || clock.Armed) yield break;
            Call(clock, "Stack");
            if (!clock.Armed) yield break;
            yield return ForceTag(stack, "~kurulu");
            clock.Disarm();
        }

        /// <summary>Tek hedefin etiketini açar ve yalnız etiketin yazılarını ölçer; ekran noktası kadraja sıkıştırılır (etiket kâğıdı ekranda kalsın).</summary>
        static IEnumerator ForceTag(DeskTarget target, string suffix = "")
        {
            if (target == null) { Cur.Note("H1 M0: hedef bağı yok"); yield break; }
            string label = "H1/M0/" + PathOf(target.transform) + suffix;
            var cam = CurrentCamera();
            var tag = TagOf(target);
            var p = cam.WorldToScreenPoint(target.transform.position);
            tag.ShowAt(target, new Vector2(Mathf.Clamp(p.x, 60, Screen.width - 60), Mathf.Clamp(p.y, 60, Screen.height - 60)), true);
            yield return Frames(2);
            try { Cur.Note(label + ": " + SiginakTextScan.ScanLiveAll(cam, label, OnlyPaper(tag))); }
            finally { tag.Hide(target); }
        }

        // ---------------------------------------------------------------- K1, harita, CRT

        static IEnumerator K1a() { yield return Fresh(); yield return Wait(0.8f); Capture("K1a"); }

        static IEnumerator K1b()
        {
            yield return ContinueFrom(FixtureAt(4));
            yield return Wait(0.8f);
            Capture("K1b");
        }

        static IEnumerator K1c()
        {
            yield return Fresh();
            HandoverSlipFixtures.Present("V031");
            var board = Any<FreedRegionsBoard>();
            if (board == null) throw new InvalidOperationException("FreedRegionsBoard yok");
            // Adlar açık harekâtın haritasından (tohum 79; üretilmiş haritada da aynı paketler, ad haritanınki). Ek 4 · E2 2c (K25): on iki
            // yuvada harekâtın bölge sırasıyla bütün bölgeler; beşi özgür (damgalı kart)
            var sim = Sim;
            var shifts = new Dictionary<string, int> { ["weu"] = 6, ["eeu"] = 12, ["me"] = 19, ["af"] = 24, ["ru"] = 30 };
            var ids = sim.S.Liberation.Regions.Count > 0 ? sim.S.Liberation.Regions.Select(r => r.Id) : GameData.Regions.Select(r => r.Id);
            var regions = ids.Select(id => new FreedRegionsBoard.RegionCardData(DeskText.Upper(SampleMap.RegionName(sim, id)), shifts.ContainsKey(id),
                shifts.TryGetValue(id, out var shift) ? shift : 0)).ToList();
            board.Show(regions, false);
            yield return Wait(0.6f);
            Capture("K1c");
        }

        static IEnumerator K1d()
        {
            yield return ContinueFrom(FixtureAt(1, false));
            yield return Wait(0.8f);
            Capture("K1d");
        }

        /// <summary>
        /// K1e (Ek 4 · E2 adım 0b, K2): tasarımın K1 durumu. Fikstür 13. gün (<see cref="FixtureDecided"/>; masada V.014, tasarımdaki gibi;
        /// kapıdaki adaylar geri çevrilmiş, kapı lambası sönük), kayıttan devam, daktiloda devir fişi (<see cref="SlipOnTypewriter"/>; yalnız
        /// sunum, komut yok), 0,8 s, kırpışmasız ampul. K1 ve K1-EN kartları.
        /// </summary>
        static IEnumerator K1e()
        {
            yield return ContinueFrom(FixtureDecided(13, "K1e"));
            // Kapıda aday kalırsa kapı lambası (amber nokta ışık) dolabı ve tavanı ısıtır, KAPI mücevheri 1 Hz yanıp söner: kare çekilmez
            if (AdmissionSnapshotBuilder.GroupWaiting(Sim)) throw new InvalidOperationException("K1e: kapıda aday var (kapı lambası yanar; tasarımda kapı boş)");
            yield return SlipOnTypewriter("K1e", true);
            yield return Wait(0.8f);
            // Kırpışmasız ampul. Dikkat kırpışması kalmamalı (tasarımda üç mücevher sönük, K34); kalırsa sönük evresi beklenir ve nota yazılır
            var bulb = Get<BulbFlicker>(Any<OpeningSequence>(), "bulb");
            yield return WaitOrNote(() => BulbIsSteady(bulb) && KeysResting(), 10, "K1e: ampul kırpışıyor ya da dikkat mücevheri yanık");
            int attention = Object.FindObjectsByType<StationKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(k => k.Attention);
            if (attention > 0) Cur.Note("K1e: dikkat kırpışan anahtar " + attention + " (tasarımda 0)");
            CheckSlip("K1e", true);
            Capture("K1e");
        }

        /// <summary>
        /// K1r (Ek 4 · E2 adım 0b, K4): K1-rehber kartı. Taze kartlı rehberle yeni harekât (tercihler adım süresince <see cref="TutorialPrefsScope"/>
        /// ile, sonra geri), notun SONRAKİ düğmesiyle "counters" adımına (2/N; hedef <c>desk.counters</c>, etiket BAK), fiş K1e'deki gibi
        /// yalnız sunumla. Fişin silindirden düşürdüğü teleks kâğıdı kaybolunca, notun kayması ve işaretçinin girişi bitince, nabız
        /// tepedeyken (CanvasGroup α ≥ 0,995) çekilir (adım 3B düzeltmesi: deterministik kare). Kareden sonra rehber durdurulur (tercih
        /// yazmaz) ve sahne yeniden yüklenir.
        /// </summary>
        static IEnumerator K1r()
        {
            yield return Fresh();
            var tutor = Any<SiginakTutorial>();
            if (tutor == null) throw new InvalidOperationException("SiginakTutorial yok");
            var note = Get<TutorialNoteView>(tutor, "note");
            var pointer = tutor.Pointer;
            if (note == null || pointer == null) throw new InvalidOperationException("rehber notu ya da işaretçi bağlı değil");
            try
            {
                yield return WaitFor(() => tutor.CurrentStepId == "intro", 5, "rehber açılmadı (adım " + tutor.CurrentStepId + ")");
                yield return Frames(2);
                // Oyuncunun yolu: notun SONRAKİ düğmesi (PlanningTutorialPlayTests ile aynı)
                Get<UnityEngine.UI.Button>(note, "ok").onClick.Invoke();
                yield return WaitFor(() => tutor.CurrentStepId == "counters", 3, "rehber counters adımına geçmedi (" + tutor.CurrentStepId + ")");
                // Rehber ilk baskına dek vardiya şalterini mühürler (SiginakTutorial.SealsShift): şalter Locked, veri
                yield return SlipOnTypewriter("K1r", false);
                // Fiş silindiri tutunca o anki teleks kâğıdının kopyası düşer (Teleprinter.Eject → Drop, 0,4 s: yukarı çekilir, daktilonun
                // arkasına düşer). K1e 0,8 s bekler; K1r nabız tepesinde hemen çekildiğinden kâğıt fişin arkasında koşuya bağlı bir
                // yükseklikte görünebiliyordu (Ek 4 · E2 adım 3B düzeltmesi D3). Düşüş bitmeden kare çekilmez; tasarımda kâğıt yok
                float slipAt = Time.realtimeSinceStartup;
                bool dropping = TelexDropping();
                yield return WaitFor(() => !TelexDropping(), 2, "düşen teleks kâğıdı kaybolmadı");
                if (dropping) Cur.Note($"K1r: düşen teleks kâğıdı beklendi ({Time.realtimeSinceStartup - slipAt:0.00} s)");
                var noteGroup = Get<CanvasGroup>(note, "group");
                var pointerGroup = Get<CanvasGroup>(pointer, "group");
                yield return WaitFor(() => noteGroup.alpha >= 1f && Time.unscaledTime - Get<float>(note, "shownAt") >= 0.25f && pointer.Visible, 4,
                    "not ya da işaretçi gelmedi");
                // Nabız tepesi ve kırpışmasız ampul aynı karede (1 Hz nabızda tepe penceresi ≈ 0,08 s); düşen teleks kâğıdı yok
                var bulb = Get<BulbFlicker>(Any<OpeningSequence>(), "bulb");
                yield return WaitFor(() => pointerGroup.alpha >= 0.995f && BulbIsSteady(bulb) && !TelexDropping(), 6,
                    "işaretçinin nabzı tepeye varmadı (ya da ampul kırpışıyor, teleks kâğıdı düşüyor)");
                CheckSlip("K1r", false);
                Cur.Note($"K1r: adım {tutor.CurrentStepId} ({PlanningTutorialFlow.IndexOf(tutor.CurrentStepId) + 1}/{PlanningTutorialFlow.Steps.Length}), işaretçi α {pointerGroup.alpha:0.000}, etiket {pointer.Label}, dikkat kırpışan anahtar {Object.FindObjectsByType<StationKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(k => k.Attention)}");
                Capture("K1r");
            }
            finally
            {
                // Rehber durur (Stop tercih yazmaz); bir sonraki adım taze sahne yükler
                try { Call(tutor, "Stop"); } catch (Exception) { }
                needReload = true;
            }
        }

        // ---------------------------------------------------------------- Ek 4 · E3 adım 0b: fikstür adımları

        /// <summary>Adımın notuna rehber tercihlerinin o anki hâli (E3 §0b: her Ek 4 adımında).</summary>
        static void NotePrefs(string id) => Cur.Note(id + " rehber: " + TutorialPrefsScope.Describe());

        /// <summary>
        /// Seçilecek cephenin etiketi sağ yarıda mı (fiş solda; <see cref="SiginakMap.SlipOnRight"/>): sahnedeki harita katmanına
        /// <paramref name="seed"/>'in üretilmiş haritası konur (yalnız Play'deki sahne nesnesi; <c>GeneratedMapLayoutTests</c> kalıbı), etiket
        /// noktaları onun yerleşiminden. Sonraki KAYITTAN DEVAM sahneyi yeniden yükler.
        /// </summary>
        static Func<string, bool> LabelRight(uint seed)
        {
            var map = MapView;
            var layer = Get<LiberationMapLayer>(map, "layer");
            if (map == null || layer == null) throw new InvalidOperationException("SiginakMap ya da harita katmanı yok");
            var probe = AdmissionFixtures.NewSimulation(seed);
            if (probe.Map == null) throw new InvalidOperationException("üretilmiş harita yok (liberationMapGen 0?)");
            layer.SetMap(probe.Map);
            return id => !map.SlipOnRight(id);
        }

        /// <summary>
        /// K23Seed taraması (Ek 4 · E3 adım 0b; Play, DeskGame): <paramref name="from"/>'dan başlayarak <paramref name="count"/> tohumda K3t tarifi
        /// (<see cref="Ek4Fixtures.K3t"/>) o tohumun haritasıyla denenir; tutan ilk <paramref name="want"/> tohum ve her tohumun nedeni döner.
        /// Simülasyonlar ayrıdır, kayıt yazılmaz; harita katmanı sonda oyunun haritasına döner.
        /// </summary>
        public static string ScanK23Seed(int from = 79, int count = 20, int want = 3)
        {
            if (!EditorApplication.isPlaying) return "Play gerekli";
            var map = MapView;
            var layer = Get<LiberationMapLayer>(map, "layer");
            if (map == null || layer == null) return "SiginakMap ya da harita katmanı yok";
            var sb = new StringBuilder();
            int found = 0;
            try
            {
                for (uint s = (uint)from; s < from + count && found < want; s++)
                {
                    try
                    {
                        var fx = Ek4Fixtures.K3t(LabelRight(s), s);
                        found++;
                        sb.AppendLine("tohum " + s + ": TUTTU · cephe " + fx.Region + " · " + fx.Note);
                    }
                    catch (Exception e) { sb.AppendLine("tohum " + s + ": " + e.Message); }
                }
            }
            finally { if (Sim?.Map != null) layer.SetMap(Sim.Map); }
            return sb.ToString();
        }

        /// <summary>Harita pozundaki kâğıtlar: görev fişi (<c>fis</c>) ve açık paftalar (<c>pafta1..3</c>, odaların sırasıyla).</summary>
        static (string, Vector2[])[] MapPapers()
        {
            var list = new List<(string, Vector2[])>();
            var slip = Get<OperationSlip>(MapView, "slip");
            if (slip != null && slip.Paper != null && slip.Paper.gameObject.activeInHierarchy) list.Add(("fis", ScreenCorners(slip.Paper)));
            var plans = Get<FacilityPlanSheets>(MapView, "plans");
            for (int i = 0; i < 3; i++)
            {
                var sheet = plans != null ? plans.Sheet(i) : null;
                if (sheet != null && sheet.gameObject.activeInHierarchy) list.Add(("pafta" + (i + 1), ScreenCorners(sheet.Rect)));
            }
            return list.ToArray();
        }

        /// <summary>
        /// K3t (Ek 4 · E3 adım 0b, K4; K23 ve K23-EN): tasarımın K23 durumu, kendi açık tarifiyle (<see cref="Ek4Fixtures.K3t"/>; K1e'den
        /// türemez). Önce tohum 79'la yeni harekât (haritanın etiket noktaları), sonra fikstür ayrı simülasyonda gerçek komutlarla kurulur ve
        /// KAYITTAN DEVAM ile açılır; harita pozunda görev fişi açılır. Denetim: 13. gün (fişte V.014), fiş solda
        /// (<c>SlipOnRight == false</c>), en az bir pafta çizili, kadroda yaralı. Kâğıt dikdörtgenleri karenin yanına.
        /// </summary>
        static IEnumerator K3t()
        {
            NotePrefs("K3t");
            if (needReload || MapView == null) yield return Fresh();
            var fx = Ek4Fixtures.K3t(LabelRight(Ek4Fixtures.K23Seed));
            Cur.Note("K3t fikstürü: " + fx.Note);
            yield return ContinueFrom(fx.Sim);
            if (Sim.S.Day != Ek4Fixtures.DesignDay) throw new InvalidOperationException("K3t: gün " + Sim.S.Day + " (13 bekleniyordu)");
            string region = Sim.S.Liberation.CurrentRegion;
            if (MapView.SlipOnRight(region)) throw new InvalidOperationException("K3t: fiş sağda (" + region + ")");
            yield return ToPose(SiginakPose.Map);
            MapView.ShowMissions();
            yield return WaitFor(() => MapView.SlipOpen, 3, "görev fişi açılmadı");
            yield return Wait(1.0f);
            var plan = FacilityPlanBuilder.Build(Sim, region);
            int known = plan?.Sheets.Count(s => s.Known) ?? 0;
            if (known == 0) throw new InvalidOperationException("K3t: çizili pafta yok");
            Cur.Note($"K3t: cephe {region} · {plan.SectorId} · bilinen pafta {known}/{plan.Sheets.Count} · fiş solda");
            yield return RoomSteady("K3t");
            Capture("K3t");
            WritePapers("K3t", MapPapers());
            needReload = true;
        }

        /// <summary>
        /// K1i (Ek 4 · E3 adım 0b, 3b'nin ölçüm karesi): K1e'nin durumu ve İFŞA 2/6. İfşa hata ayıklama kurulumuyla yazılır
        /// (<c>KosEndingsPlayTests</c> kalıbı; komut değil, kayda girmez, günlükte); iki hücre yandıktan ve dikkat flaşı bittikten sonra çekilir.
        /// </summary>
        static IEnumerator K1i()
        {
            NotePrefs("K1i");
            yield return ContinueFrom(FixtureDecided(Ek4Fixtures.DesignDay, "K1i"));
            if (AdmissionSnapshotBuilder.GroupWaiting(Sim)) throw new InvalidOperationException("K1i: kapıda aday var");
            var panel = Any<ExposurePanel>();
            if (panel == null) throw new InvalidOperationException("ExposurePanel yok");
            // Önce ifşa (game.Changed sunulan fişi gerçek fişe döndürür), sonra K1e'nin fişi
            Sim.Shelter.Exposure = 2;   // hata ayıklama kurulumu (komut değil, kayda girmez)
            RaiseChanged();
            needReload = true;
            Cur.Note("K1i: hata ayıklama kurulumu Shelter.Exposure = 2 (komut değil)");
            yield return WaitFor(() => panel.LitCount == 2, 3, "iki İFŞA hücresi yanmadı");
            // Ek 4 · E3 3b düzeltmesi: dikkat flaşı hücreler yandıktan sonra (Animating bitince) bekleyen bayraktan başlar; eskiden flaş henüz
            // başlamamışken "bitti" sayılıyordu ve kare flaşın sönük anına (≈ 0,83 s) düşüyordu (kapaklar görünür, hücreler sönük)
            var desk = Any<SiginakDesk>();
            bool FlashDone() => !panel.Flashing && (desk == null || !Get<bool>(desk, "flashPending"));
            yield return WaitFor(FlashDone, 4, "İFŞA dikkat flaşı bitmedi");
            yield return SlipOnTypewriter("K1i", true);
            yield return Wait(0.8f);
            var bulb = Get<BulbFlicker>(Any<OpeningSequence>(), "bulb");
            yield return WaitOrNote(() => BulbIsSteady(bulb) && KeysResting(), 10, "K1i: ampul kırpışıyor ya da dikkat mücevheri yanık");
            yield return WaitFor(FlashDone, 4, "İFŞA dikkat flaşı bitmedi (kareden önce)");
            if (panel.LitCount != 2 || panel.Cap(0).enabled || panel.Cap(1).enabled)
                throw new InvalidOperationException("K1i: iki hücre yanık değil (LitCount " + panel.LitCount + ")");
            CheckSlip("K1i", true);
            Capture("K1i");
        }

        /// <summary>
        /// K1e ve K1r: daktilodaki devir fişi (tasarımda V.014'ün fişi silindirde). Oyunun kendi basılı fişi daktilodaysa o kalır. Değilse
        /// yalnız sunumla: <see cref="HandoverSlipFixtures.Present"/>("V031", wear: false) yüzleri bağlar (masanın geç yıpranması açılmaz),
        /// <see cref="ShiftReceiptPaper.Present(string, HandoverSlipFacts, ShiftReceiptPaper.Entry)"/> Instant fişi dil pozuna koyar. Komut
        /// yazılmaz, simülasyon değişmez; gerçek baskı (board_print) şalteri Waiting'e geçirirdi (K33 ile çelişki). Şalter fişten sonra da
        /// aynı durumda kalmalı (<paramref name="ready"/> ise Ready); kalmazsa kare çekilmez (S-E2-16).
        /// </summary>
        static IEnumerator SlipOnTypewriter(string id, bool ready)
        {
            var paper = Paper;
            if (paper == null) throw new InvalidOperationException(id + ": fiş yok (SiginakShiftClose.machine.Paper)");
            var sw = ShiftLever;
            var before = sw != null ? sw.Phase : ShiftPhase.Ready;
            if (ready && before != ShiftPhase.Ready)
                throw new InvalidOperationException(id + ": şalter fişten önce " + before + " (Ready bekleniyordu; plaka \"" + (sw.LockPlate ?? "").Replace("\n", " / ") + "\")");
            var board = Sim?.Board;
            if (board != null && board.Printed && !paper.ReadOnly && paper.State == ShiftReceiptPaper.Where.Tongue)
            {
                Cur.Note(id + ": daktiloda oyunun fişi (" + paper.ReceiptId + ")");
                yield break;
            }
            Cur.Note(id + ": " + HandoverSlipFixtures.Present("V031", wear: false));
            var facts = HandoverSlipFixtures.V031();
            paper.Present(facts.receiptId, facts, ShiftReceiptPaper.Entry.Instant);
            yield return Frames(2);
            if (sw != null && sw.Phase != before)
                throw new InvalidOperationException(id + ": şalter " + before + " → " + sw.Phase + " (S-E2-16: yalnız sunumlu fiş şalteri değiştirdi)");
            Cur.Note(id + ": fiş " + paper.State + " · şalter " + (sw != null ? sw.Phase + " · plaka \"" + (sw.LockPlate ?? "").Replace("\n", " / ") + "\"" : "yok"));
        }

        /// <summary>Kareden hemen önce: sunulan fiş hâlâ dilde mi (bir game.Changed gizlemiş olabilir) ve şalter Ready mi.</summary>
        static void CheckSlip(string id, bool ready)
        {
            var paper = Paper;
            if (paper == null || paper.State != ShiftReceiptPaper.Where.Tongue) throw new InvalidOperationException(id + ": fiş dilde değil (" + paper?.State + ")");
            var sw = ShiftLever;
            if (ready && sw != null && sw.Phase != ShiftPhase.Ready) throw new InvalidOperationException(id + ": şalter " + sw.Phase + " (S-E2-16)");
        }

        /// <summary>Teleks yazıcısının düşen kâğıdı (fiş silindiri tutunca o anki kâğıdın kopyası, <see cref="Teleprinter.Dropping"/>) hâlâ görünür.</summary>
        static bool TelexDropping()
        {
            var printer = Get<Teleprinter>(Any<TelexFeed>(), "printer");
            return printer != null && printer.Dropping;
        }

        /// <summary>
        /// Ek 4 · E3 adım 0d.3 (belirlenimcilik): odanın ışığı oturdu: tavan ampulü kırpışmıyor ve poz ışığının geçişi bitti
        /// (<c>PoseLighting.blending</c>; yansımayla okunur). Ampulün rastgele kırpışması bütün kareyi ≈ 4 düzey karartıyordu (K4t'nin iki
        /// koşusu); Ek 4 adımlarında kareden hemen önce beklenir, süre dolarsa not düşülür.
        /// </summary>
        static IEnumerator RoomSteady(string id)
        {
            var bulb = Get<BulbFlicker>(Any<OpeningSequence>(), "bulb");
            var lighting = Any<PoseLighting>();
            yield return WaitOrNote(() => BulbIsSteady(bulb) && (lighting == null || !Get<bool>(lighting, "blending")), 10, id + ": ampul kırpışıyor ya da poz ışığı geçişte");
        }

        /// <summary><see cref="RoomSteady"/>'nin anlık sınaması: başka bir koşulla aynı karede beklenmesi gereken yerler için (D3, D4: çekmece
        /// lambasının açık evresi ve oturmuş oda ışığı birlikte; Ek 4 · E4 adım 0 düzeltmesi, denetimin 2. bulgusu).</summary>
        static bool RoomSteadyNow()
        {
            var lighting = Any<PoseLighting>();
            return BulbIsSteady(Get<BulbFlicker>(Any<OpeningSequence>(), "bulb")) && (lighting == null || !Get<bool>(lighting, "blending"));
        }

        /// <summary>
        /// Ek 4 · E3 adım 0 düzeltmesi (denetimin 3. bulgusu): kâğıdın kare pikselindeki köşeleri art arda <paramref name="frames"/> karede
        /// <paramref name="eps"/> px'ten az değişene dek bekler (yalnız kare zamanlaması; oyuna yazmaz). Süre dolarsa adım düşmez, not
        /// düşülür. Oturma süresi, son kare farkı ve köşeler (0,001 px) nota yazılır: iki zincirin aynı konumu verdiği notlardan sınanır.
        /// </summary>
        static IEnumerator PaperStill(string id, Func<Vector2[]> corners, float eps = 0.01f, int frames = 2, float seconds = 3f)
        {
            float from = Time.realtimeSinceStartup, until = from + seconds, delta = float.MaxValue;
            var last = corners();
            int still = 0, count = 0;
            while (still < frames)
            {
                if (Time.realtimeSinceStartup > until) { Cur.Note("zaman aşımı: " + id + ": kâğıt oturmadı"); break; }
                yield return null;
                var now = corners();
                delta = 0;
                for (int i = 0; i < 4; i++) delta = Mathf.Max(delta, Vector2.Distance(now[i], last[i]));
                still = delta < eps ? still + 1 : 0;
                last = now;
                count++;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Cur.Note(id + ": kâğıt durgun (" + count + " kare, " + (Time.realtimeSinceStartup - from).ToString("0.00", inv) + " s, son fark " +
                     delta.ToString("0.0000", inv) + " px) köşeler " + string.Join(" ", last.Select(p => p.x.ToString("0.000", inv) + "," + p.y.ToString("0.000", inv))));
        }

        /// <summary>Tavan ampulü kırpışmıyor (BulbFlicker'ın kısık hâli ve süren dizisi yansımayla okunur, oyuna yazılmaz).</summary>
        static bool BulbIsSteady(BulbFlicker bulb) => bulb == null || !Get<bool>(bulb, "dimmed") && Get<int>(bulb, "blinksLeft") == 0;

        /// <summary>Dikkat kırpışması olan anahtarların mücevheri sönük evrede (StationKey: unscaledTime % 1 ≥ 0,5; yansımayla okunur).</summary>
        static bool KeysResting() => Object.FindObjectsByType<StationKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(k => k.Attention).All(k => Get<Renderer>(k, "jewel") == null || Get<Renderer>(k, "jewel").sharedMaterial != Get<Material>(k, "jewelAttention"));

        static IEnumerator Br()
        {
            yield return Fresh(false);
            yield return WaitFor(() => !(Get<object>(Briefing, "view") is BriefingView v && v != null && v.Animating), 5, "belge canlanması bitmedi");
            yield return Wait(0.4f);
            Capture("BR");
            needReload = true;
        }

        static IEnumerator K2a()
        {
            yield return Fresh();
            yield return ToPose(SiginakPose.Map);
            Capture("K2a");
        }

        static IEnumerator Prep() { if (needReload || Game == null) yield return Fresh(); }

        /// <summary>
        /// K3a (bilgi kartı): harita pozunda cephe bölgesinin üzerine gelme vurgusu (sarı ad etiketi, açık dolgu).
        /// <para>Ek 4 · E4 adım 0 düzeltmesi (denetimin 1. bulgusu): (1) kendi fikstürü: K2a gibi taze 1. gün (Rev3 A10 başvurusunun
        /// durumu); eskiden <see cref="Prep"/> önceki adımın oyununu devralıyordu (32 kartlık zincirde K1e'nin 13. günü, tek başına 1. gün).
        /// (2) Sanal giriş bölgenin <b>abone olunan</b> yüzeyine (<c>LiberationRegionMarks.Hit</c>) gider: her bölgenin dört
        /// <see cref="RegionMeshGraphic"/>'i aynı kimliği taşır (tarama, çapraz tarama, renk, dolgu), katman yalnız <c>Hit</c>'in
        /// <c>Hovered</c>'ına abonedir; sırasız <c>FindObjectsByType</c> taramayı seçerse vurgu sessizce açılmıyordu. (3) Önce imleç park edilir
        /// ve iki kare beklenir (modül park edilmiş imleci işler; bayat girişin <c>pointerExit</c>'i vurgudan önce düşer), sonra giriş; kareden
        /// hemen önce katmanın ve işaretin vurgusu sınanır, kaybolduysa giriş yinelenir, üç denemede tutmazsa adım düşer.</para>
        /// </summary>
        static IEnumerator K3a()
        {
            yield return Fresh();
            yield return ToPose(SiginakPose.Map);
            var layer = Any<LiberationMapLayer>();
            if (layer == null) throw new InvalidOperationException("LiberationMapLayer yok");
            var marks = layer.Regions.Where(r => r != null && r.isActiveAndEnabled && r.Hit != null).ToList();
            var mark = marks.FirstOrDefault(r => r.RegionId == Sim.S.Liberation.CurrentRegion) ?? marks.FirstOrDefault();
            if (mark == null) throw new InvalidOperationException("harita bölgesi yok");
            var region = mark.Hit;
            // Ek 4 · E4 adım 0a: bölgenin üzerine gelmesi HoverTag değil, bölge vurgusu (LiberationMapLayer.SetHovered): imleci izlemez. Gerçek
            // imleç ekran dışında kalır (ekranın ortasına konsaydı EventSystem altındaki başka bölgeye gerçek giriş gönderir, vurguyu o bölgeye
            // taşırdı); vurgu yalnız bu bölgenin sanal girişiyle
            bool Lit() => Get<string>(layer, "hovered") == mark.RegionId && Get<bool>(mark, "hovered");
            for (int attempt = 1; ; attempt++)
            {
                ParkMouse();
                yield return Frames(2);
                ExecuteEvents.Execute(region.gameObject, Ped(region.gameObject, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)), ExecuteEvents.pointerEnterHandler);
                yield return Wait(0.7f);
                yield return RoomSteady("K3a");
                if (Lit()) break;
                string seen = Get<string>(layer, "hovered") ?? "yok";
                if (attempt == 3) throw new InvalidOperationException("K3a: bölge vurgusu tutmadı (" + mark.RegionId + "; katmanın vurgusu " + seen + ")");
                Cur.Note("K3a: vurgu tutmadı (katmanın vurgusu " + seen + "), giriş yineleniyor");
            }
            Cur.Note("K3a: vurgu " + mark.RegionId + " (" + region.name + ")");
            Capture("K3a", keepHover: true);
            ExecuteEvents.Execute(region.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
        }

        /// <summary>
        /// K3b (Ek 4 K23 kartı): görev fişi açık harita pozu. Kendi fikstürünü kurar: sahne yeniden yüklenir, yeni harekât (tohum 79,
        /// V.001; E2'nin yan etki tabanıyla aynı durum). Eskiden yalnız <see cref="Prep"/> çağırıyordu: aynı Play işinde önce K1e koştuysa
        /// onun 13. gün oyununu ve sahnesini devralıyor, K23 karesi kart setine bağlı oluyordu (Ek 4 · E2 adım 8d; adim_1 açık iş 3,
        /// adim_7 B2). Tasarımın K23'ündeki günün (görev fişinde V.013) hangisi olacağı E3'ün kararı.
        /// </summary>
        static IEnumerator K3b()
        {
            needReload = true;
            yield return Fresh();
            yield return ToPose(SiginakPose.Map);
            MapView.ShowMissions();
            yield return WaitFor(() => MapView.SlipOpen, 3, "görev fişi açılmadı");
            yield return Wait(1.0f);
            Capture("K3b");
        }

        static IEnumerator K3c()
        {
            yield return Prep();
            if (!MapView.SlipOpen) { MapView.ShowMissions(); yield return Wait(1.2f); }
            MapView.HandleEnter();
            yield return WaitFor(() => MapView.SquadReportOpen, 3, "kadro raporu açılmadı");
            yield return Wait(0.8f);
            Capture("K3c");
            MapView.HandleEscape();
            MapView.HandleEscape();
            yield return Wait(0.6f);
        }

        /// <summary>Kurtuluş dizisi ve karşı saldırı fikstürleri (kartlı oyunda UNVERIFIED): ikisi ayrı görüntü (K3d1, K3d2).</summary>
        static IEnumerator K3d()
        {
            yield return Fresh();
            Cur.Note(SiginakFixtures.Load("V014"));
            yield return Wait(1.2f);
            Cur.Note(SiginakFixtures.Load("V015ca"));
            yield return Wait(5f);
            Capture("K3d1");
            yield return Fresh();
            Cur.Note(SiginakFixtures.Load("V014"));
            yield return Wait(1.2f);
            Cur.Note(SiginakFixtures.Load("V019"));
            yield return Wait(5f);
            Capture("K3d2");
            needReload = true;
        }

        static IEnumerator C1() { yield return Fresh(); yield return ToPose(SiginakPose.Crt); yield return Wait(0.6f); Capture("C1"); }

        static IEnumerator C2()
        {
            yield return Fresh();
            InvalidatePlan();
            yield return ToPose(SiginakPose.Crt);
            yield return Wait(0.6f);
            Capture("C2");
        }

        /// <summary>Telsiz defteri dolu (DEFECTS §5.10): V.014'ün üç baskını ve karşı saldırı satırı (K3d1 ile aynı fikstür; gün 4'te defter iki satırdı).</summary>
        static IEnumerator C4()
        {
            yield return Fresh();
            Cur.Note(SiginakFixtures.Load("V014"));
            yield return Wait(1.2f);
            Cur.Note(SiginakFixtures.Load("V015ca"));
            yield return Wait(1.2f);
            yield return ToPose(SiginakPose.Crt);
            yield return Wait(0.6f);
            Capture("C4");
            needReload = true;
        }

        /// <summary>Teknisyeni Boşta'ya alır: plan geçersiz olur (C2 devre dışı, S4 kilitli; gerçek komut, bir sonraki Fresh sıfırlar).</summary>
        static void InvalidatePlan()
        {
            var tek = Sim.Board.People.FirstOrDefault(p => p.Alive && p.Job == "tek");
            if (tek == null) throw new InvalidOperationException("Teknisyen yok");
            Sim.AssignResident(tek.Id, "rest");
            Sim.DrainEvents();
            RaiseChanged();
        }

        // ---------------------------------------------------------------- K4

        static IEnumerator AtBoard(bool fresh = false)
        {
            if (fresh || needReload) yield return Fresh();
            if (Rig.Current != SiginakPose.Shelf)
            {
                Presenter.Show();
                yield return WaitFor(() => !Rig.InTransition && Rig.Current == SiginakPose.Shelf, 5, "K4'e varılmadı");
            }
            yield return Wait(0.7f);
        }

        static IEnumerator K4a() { yield return AtBoard(true); Capture("K4a"); }

        static IEnumerator K4b()
        {
            yield return AtBoard();
            RenderMax();
            yield return Wait(1.0f);
            Capture("K4b");
            Presenter.Refresh();
            yield return Wait(0.4f);
        }

        /// <summary>Baskın sonrası operasyon raporu inip dosyalanana kadar bekler: rapor okunmadan masa kilitli (LiberationDeskView.InputBlocked).</summary>
        static IEnumerator FileOperationReport()
        {
            var op = Any<SiginakOperation>();
            if (op == null) throw new InvalidOperationException("SiginakOperation yok");
            yield return WaitFor(() => op.ReportOpen, 6, "operasyon raporu açılmadı");
            var report = Get<OperationReportView>(op, "report");
            yield return WaitFor(() => !report.Animating, 4, "operasyon raporu inmedi");
            Call(op, "File");
            yield return WaitFor(() => !op.Busy, 4, "operasyon raporu dosyalanmadı");
        }

        static IEnumerator K4c()
        {
            yield return Fresh();
            var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
            var r = Sim.StartLiberationRaid(next.Id);
            if (!r.Ok) throw new InvalidOperationException("baskın: " + r.Msg);
            // Tek kip: sonuç oda zincirinden (baskın sahnesi yüklenmez; komutlar doğrudan simülasyona)
            RaidChainFixture.Win(Sim);
            Sim.DrainEvents();
            RaiseChanged();
            yield return FileOperationReport();
            yield return AtBoard();
            Capture("K4c");
            needReload = true;
        }

        static IEnumerator K4d()
        {
            yield return AtBoard(true);
            Board.Deck.Open(false);
            yield return Wait(0.6f);
            Capture("K4d");
            Board.Deck.Close(false);
        }

        static IEnumerator Order(string id, string name)
        {
            yield return AtBoard();
            Cur.Note(ProductionFixtures.Present(name));
            yield return Wait(0.5f);
            Capture(id);
            ProductionFixtures.Restore();
            yield return Wait(0.3f);
        }

        static HoverTag TagOf(object source)
        {
            var tag = Get<HoverTag>(source, "Tag") ?? Get<HoverTag>(source, "hoverTag");
            return tag != null ? tag : Any<HoverTag>();
        }

        static Vector2 BoardScreen(Vector2 mm)
        {
            var board = Board.transform;
            var world = board.TransformPoint(BoardLayout.MmToLocal(mm, BoardLayout.CardZ(BoardLayout.PocketLevel)));
            return Rig.View.WorldToScreenPoint(world);
        }

        /// <summary>K4m: sürükleme önizlemesi (geçerli hedef, kart elde). Olay zinciri BoardPlayKit.Drag ile aynı; önizleme etiketi çıkmazsa aynı metin doğrudan basılır.</summary>
        static IEnumerator K4m()
        {
            yield return AtBoard(true);
            var idle = Sim.Board.People.FirstOrDefault(p => p.Alive && p.Job == "rest");
            if (idle == null) throw new InvalidOperationException("Boşta kişi yok");
            string job = new[] { "craft", "cook", "tek", "emp", "ana" }.First(j => BoardPreviewText.For(BoardCardKind.Person, idle.Id, BoardTarget.Pocket(j), Sim, Presenter.Ui).Valid);
            var preview = BoardPreviewText.For(BoardCardKind.Person, idle.Id, BoardTarget.Pocket(job), Sim, Presenter.Ui);
            var card = Board.CardFor(idle.Id);
            if (card == null) throw new InvalidOperationException("kartı yok: " + idle.Id);
            Vector2 from = Rig.View.WorldToScreenPoint(card.transform.position), to = BoardScreen(BoardLayout.CardCentre(job));
            var go = card.gameObject;
            var ped = Ped(go, from);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.initializePotentialDrag);
            yield return Frames(1);
            const int Moves = 12;
            for (int i = 1; i <= Moves; i++)
            {
                var p = Vector2.Lerp(from, to, i / (float)Moves);
                ped.delta = p - ped.position;
                ped.position = p;
                if (i == 1) { ped.dragging = true; ped.pointerDrag = go; ped.eligibleForClick = false; ExecuteEvents.Execute(go, ped, ExecuteEvents.beginDragHandler); }
                ExecuteEvents.Execute(go, ped, ExecuteEvents.dragHandler);
                yield return Frames(1);
            }
            yield return Wait(0.5f);
            var drag = Board.Drag;
            var tag = Any<HoverTag>();
            if (tag.Owner == null) Call(drag, "ShowPreview", preview, to, true);
            yield return Frames(3);
            // Ek 4 · E4 adım 0 düzeltmesi (denetimin 2. bulgusu): oturmuş oda ışığı (önizleme sürükleme boyunca açık kalır)
            yield return RoomSteady("K4m");
            Capture("K4m", keepHover: true);
            drag.Cancel();
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerExitHandler);
            yield return Wait(0.6f);
        }

        /// <summary>K4n: ret nedeni. Geçersiz bir hedef için BoardPreviewText'in ürettiği metin, kontrolörün ret etiketiyle gösterilir (ShowReason).</summary>
        static IEnumerator K4n()
        {
            yield return AtBoard();
            // Sağlıklı boştaki kişinin her cebi geçerlidir. Gerçek ret: taslak iş yokken hammadde kartı iş emrine (BoardDropRules.ReserveCheck);
            // yedek: zaten uzman olunan eğitim konusu (TrainCheck)
            var tries = new List<(BoardCardKind kind, string id, BoardTarget target)>();
            foreach (var material in PlanningBoardData.MaterialKinds) tries.Add((BoardCardKind.Material, material, BoardTarget.Order()));
            foreach (var resident in Sim.Board.People.Where(p => p.Alive))
                for (int row = 0; row < PlanningBoardData.Subjects.Length; row++) tries.Add((BoardCardKind.Person, resident.Id, BoardTarget.Topic(row)));
            DropPreview? invalid = null;
            foreach (var (kind, id, target) in tries)
            {
                var p = BoardPreviewText.For(kind, id, target, Sim, Presenter.Ui);
                if (!p.Valid && !string.IsNullOrEmpty(p.Title) && !string.IsNullOrEmpty(p.Body)) { invalid = p; break; }
            }
            if (invalid == null) throw new InvalidOperationException("geçersiz bırakma hedefi bulunamadı");
            // Ek 4 · E4 adım 0 düzeltmesi (denetimin 2. bulgusu): oturmuş oda ışığı; ret etiketi motion.board.reasonLabelS (2 s) sonra
            // kapandığı için önce beklenir, etiketten sonra yalnız süren bir kırpışmanın bitişi (en çok 3 × 2 × 0,12 s)
            yield return RoomSteady("K4n");
            Call(Board.Drag, "ShowReason", invalid.Value, BoardScreen(BoardLayout.Order.center));
            yield return Frames(3);
            yield return WaitFor(RoomSteadyNow, 1.2f, "K4n: oda ışığı oturmadı");
            Capture("K4n", keepHover: true);
            Board.Drag.Cancel();
            HideAllHover();
            yield return Wait(0.3f);
        }

        static IEnumerator F1()
        {
            yield return AtBoard();
            var presenter = Presenter;
            presenter.ShowPerson(Sim.Board.People[0].Id);   // yalnız seçer (IM:1307)
            // Kayıt 28: kişi dosyası oyunda tıkla açılmaz; kare için seçili kişinin verisiyle kodla açılır (F2 gibi)
            var folder = Board.Folder;
            folder.Open(PlanningBoardSnapshotBuilder.Build(Sim, presenter.Ui, DeskLoc.Instance.Lang == DeskLang.En, false, false).Folder);
            yield return WaitFor(() => folder.IsOpen && !folder.Moving, 4, "dosya açılmadı");
            yield return Wait(0.3f);
            Capture("F1");
            folder.Close();
            yield return WaitFor(() => !folder.Moving, 4, "dosya kapanmadı");
            presenter.Ui.SelectedId = null;
            presenter.Refresh();
        }

        static IEnumerator F2()
        {
            yield return AtBoard();
            var presenter = Presenter;
            var person = Sim.Board.People[0];
            presenter.ShowPerson(person.Id);   // yalnız seçer; 40 satırlı veriyle dosyayı aşağıda bu adım açar (MapPaperPlayTests deseni)
            var folder = Board.Folder;
            bool english = DeskLoc.Instance.Lang == DeskLang.En;
            var data = PlanningBoardSnapshotBuilder.Build(Sim, presenter.Ui, english, false, false).Folder;
            for (int i = 0; i < 40; i++) data.DossierRight.Add(new FolderLine("V.031", Loc.F("İZ {0}", 1)));
            folder.Open(data);
            yield return WaitFor(() => folder.IsOpen && !folder.Moving, 4, "dosya okuma pozuna varmadı");
            var dossier = Get<PersonDossierFace>(folder, "dossier");
            if (dossier == null || dossier.PageCount < 2) throw new InvalidOperationException("ek yaprak oluşmadı");
            dossier.Turn(1);
            yield return Wait(0.3f);
            Capture("F2");
            dossier.Turn(-dossier.Page);
            folder.Close();
            yield return WaitFor(() => !folder.Moving, 4, "dosya kapanmadı");
            presenter.Ui.SelectedId = null;
            presenter.Refresh();
        }

        static IEnumerator Book(string id, int spread)
        {
            yield return AtBoard();
            var book = Board.Book;
            if (book == null) throw new InvalidOperationException("tarif defteri yok");
            if (book.State != BookState.Open) book.Open();
            yield return WaitFor(() => book.State == BookState.Open && !book.Moving, 4, "defter açılmadı");
            book.SetSpread(spread);
            yield return WaitFor(() => !book.Moving, 3, "sayfa dönmedi");
            yield return Wait(0.3f);
            Capture(id);
            if (id == "BK3") { book.Close(false); yield return Wait(0.5f); }
        }

        /// <summary>
        /// K4t (K4 kartı; Ek 4 · E3 adım 0b, Ek 5 · F0): tasarımın 13. günü gerçek komutlarla (<see cref="Ek4Fixtures.K4t"/>: tasarımın
        /// cepleri, yaralı Analist, gelişimde bir kişi, destede bir kişi, girdisi eksik zırh emri, depoda bir kit ve bir zırh), KAYITTAN
        /// DEVAM, K4. Sunum kopyası yalnız seçili kişi, onun kefilli dosya satırları, YENİ etiketi ve dokunulmuş yeni ürün için
        /// (<see cref="ProductionFixtures"/> "tasarim"). Denetim: kayıp yok, <c>Development[0]</c> dolu, seçili kişi GÖZETİM'de.
        /// </summary>
        static IEnumerator K4t()
        {
            NotePrefs("K4t");
            var fx = Ek4Fixtures.K4t();
            Cur.Note("K4t fikstürü: " + fx.Note);
            yield return ContinueFrom(fx.Sim);
            if (Sim.S.Day != Ek4Fixtures.DesignDay) throw new InvalidOperationException("K4t: gün " + Sim.S.Day);
            yield return AtBoard();
            // Son kapanışın zırh plakası K4'e varınca kayışla yığına kayar (BoardView3D): önce kayış biter, sonra sunum kopyası çizilir
            float from = Time.realtimeSinceStartup;
            yield return Frames(2);
            yield return WaitOrNote(() => !Board.NewItemWaiting && !Board.NewItemSliding, 6, "K4t: yeni ürünün kayışı bitmedi");
            Cur.Note($"K4t: kayış {Time.realtimeSinceStartup - from:0.00} s");
            Cur.Note(ProductionFixtures.Present("tasarim"));
            var shown = Board.Last;
            if (shown == null) throw new InvalidOperationException("K4t: pano anlık görüntüsü yok");
            int lost = shown.Lost?.Count ?? 0;
            bool develop = shown.Development.Length > 0 && shown.Development[0] != null && !string.IsNullOrEmpty(shown.Development[0].PersonId);
            string place = shown.Person(shown.SelectedId)?.JobId;
            if (lost != 0 || !develop || place != BoardLayout.WatchJob)
                throw new InvalidOperationException($"K4t: kayıp {lost}, gelişim {(develop ? "dolu" : "boş")}, seçili {place ?? "yok"} (tasarımda 0, dolu ve {BoardLayout.WatchJob})");
            yield return Wait(1.5f);   // kayıştan sonra kart yerine oturur (0,6 s ile iki koşuda kart bölgesinde ≤ 13 düzey fark)
            yield return RoomSteady("K4t");
            Capture("K4t");
            needReload = true;
        }

        // ---------------------------------------------------------------- K6, K9, son rapor

        static IEnumerator S1()
        {
            yield return Fresh();
            yield return ToPose(SiginakPose.ShiftClose);
            yield return Frames(3);
            Capture("S1");
        }

        static IEnumerator EnsureShiftPose()
        {
            if (needReload || Rig.Current != SiginakPose.ShiftClose)
            {
                yield return Fresh();
                yield return ToPose(SiginakPose.ShiftClose);
            }
        }

        static IEnumerator S2()
        {
            yield return EnsureShiftPose();
            var sw = ShiftLever;
            if (sw == null) throw new InvalidOperationException("şalter yok");
            sw.Press();
            yield return WaitFor(() => !sw.Moving, 3, "kapak açılmadı");
            yield return Wait(0.3f);
            Capture("S2");
        }

        static IEnumerator S3()
        {
            yield return EnsureShiftPose();
            var sw = ShiftLever;
            if (sw.Current == ShiftSwitch.State.Idle)
            {
                sw.Press();
                yield return WaitFor(() => !sw.Moving, 3, "kapak açılmadı");
            }
            sw.Press();
            var paper = Paper;
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Tongue && !paper.FeedPending, 4, "fiş dile çıkmadı (" + paper.State + ")");
            yield return WaitFor(() => !Rig.InTransition && !sw.Moving, 3, "şalter durmadı");
            yield return Wait(0.3f);
            // Fiş dilde duruyor (okuma pozu S5-S7): yazıları kuşbakışı küçük kalır, ölçüme girmez (DEFECTS §5.12); görüntü bütün kalır
            Capture("S3", true, t => !t.transform.IsChildOf(paper.transform));
            needReload = true;
        }

        static IEnumerator S4()
        {
            yield return Fresh();
            // Şalter BoardPlanCheck'e kilitlenir (SiginakShiftClose); girdisi ayrılmamış iş emri planı bozar. InvalidatePlan yalnız baskın denetimini bozar (C2)
            var queued = Game.ExecuteBoardCommand(sim => sim.QueueProduction("emp_cell"));
            if (!queued.Ok) throw new InvalidOperationException("iş emri: " + queued.Msg);
            Close.UpdateLock();
            yield return ToPose(SiginakPose.ShiftClose);
            Close.UpdateLock();
            yield return Frames(3);
            Capture("S4");
        }

        static IEnumerator Slip(string id, string fixture)
        {
            yield return Fresh();
            yield return ToPose(SiginakPose.ShiftClose);
            var sw = ShiftLever;
            sw.Press();
            yield return WaitFor(() => !sw.Moving, 3, "kapak açılmadı");
            sw.Press();
            var paper = Paper;
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Tongue && !paper.FeedPending, 4, "fiş dile çıkmadı");
            Click(paper.gameObject);
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Hand, 3, "fiş ele gelmedi (" + paper.State + ")");
            yield return Wait(0.5f);
            Cur.Note(HandoverSlipFixtures.Present(fixture));
            var dropFrame = UnityEngine.Object.FindFirstObjectByType<EvrakDropFrame>(FindObjectsInactive.Include);   // Rev6 K6 kare çifti
            if (dropFrame != null) dropFrame.Preview = id == "S6";
            yield return Frames(2);
            Capture(id);
            if (dropFrame != null) dropFrame.Preview = false;
            needReload = true;
        }

        /// <summary>EVRAK: dosyalanmış fişin salt okunur görünümü (arşive fikstür fişi eklenir; yalnız sunum).</summary>
        static IEnumerator S8()
        {
            yield return Fresh();
            var close = Close;
            var archive = Get<List<HandoverSlipFacts>>(close, "archive");
            if (archive == null) throw new InvalidOperationException("arşiv listesi yok");
            archive.Add(HandoverSlipFixtures.V001());
            if (!close.OpenTray()) throw new InvalidOperationException("OpenTray reddedildi");
            var paper = Paper;
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Reading, 4, "fiş okumaya gelmedi (" + paper.State + ")");
            yield return Wait(0.5f);
            Capture("S8");
            needReload = true;
        }

        static IEnumerator K9a()
        {
            yield return Fresh();
            var cabinet = SettingsCabinet.Instance;
            cabinet.RequestOpen();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Open, 5, "dolap açılmadı");
            yield return Wait(0.4f);
            Capture("K9a");
            cabinet.Close();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Closed, 4, "dolap kapanmadı");
        }

        static IEnumerator K9b()
        {
            yield return Fresh(false);
            var cabinet = SettingsCabinet.Instance;
            cabinet.RequestOpen();
            yield return Wait(2.0f);
            Capture("K9b");
            needReload = true;
        }

        /// <summary>Rev6 Aşama 3 · 3.20: son şalter yakın pozu (KLS); plaka mühürlü ("mühürlü · n/12 bölge"), SON ŞALTER 52 px.</summary>
        static IEnumerator KLS1()
        {
            yield return Fresh();
            yield return ToPose(SiginakPose.LastSwitch, 0.4f);
            Capture("KLS1");
        }

        // ---------------------------------------------------------------- Ek 4 · E4 adım 0b: K9t, KLSt, KLSa, KLSp

        /// <summary>
        /// K9t (K9 kartı): K1e'nin günü (13. gün, V.014; <see cref="FixtureDecided"/>), dolap açık (<c>RequestOpen</c>, <c>Open</c> ≤ 5 s), oda
        /// durulunca MENÜYE DÖN kapağına gerçek 1. tık (<see cref="Click"/>: kapak kalkar, ses; 2. tık yok, komut ve <c>Rec</c> yok: K9-S2
        /// varsayılanı, tasarımda kapak açık). Kapak açısı hedefine varınca <c>post.rev6Son.blendSec</c> + 0,15 s beklenir (Rev6Son yalnız
        /// K9'da açık). Kapak <c>motion.coverAutoCloseS</c> (4 s) sonra kendiliğinden iner: kare ondan önce, kapak kare anında kapalıysa nota.
        /// Ses tercihleri adım süresince E1 değerlerinde (<see cref="AudioPrefsScope"/>), dil işin dili.
        /// </summary>
        static IEnumerator K9t()
        {
            NotePrefs("K9t");
            yield return ContinueFrom(FixtureDecided(13, "K9t"));
            var cabinet = SettingsCabinet.Instance;
            if (cabinet == null) throw new InvalidOperationException("K9t: ayarlar dolabı yok");
            cabinet.RequestOpen();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Open, 5, "K9t: dolap açılmadı");
            yield return RoomSteady("K9t");
            var exit = cabinet.Exit;
            if (exit == null || exit.Target == null) throw new InvalidOperationException("K9t: MENÜYE DÖN şalteri yok");
            if (exit.Current != ShiftSwitch.State.Idle)
                throw new InvalidOperationException("K9t: MENÜYE DÖN " + exit.Current + " (\"" + (exit.LockLine ?? "") + "\")");
            Click(exit.Target.gameObject);
            yield return WaitFor(() => exit.Current == ShiftSwitch.State.CoverOpen && !Mathf.Approximately(exit.CoverGoalDeg, 0f) &&
                                       Mathf.Approximately(exit.CoverDeg, exit.CoverGoalDeg), 2, "K9t: MENÜYE DÖN kapağı kalkmadı (" + exit.Current + ")");
            float raised = Time.realtimeSinceStartup;
            yield return Wait(Rev6Son.BlendSeconds(SiginakTheme.Active) + 0.15f);
            Cur.Note($"K9t: kapak {exit.CoverDeg:0.0}° (hedef {exit.CoverGoalDeg:0.0}°, {Time.realtimeSinceStartup - raised:0.00} s önce kalktı) · {exit.Current}");
            if (exit.Current != ShiftSwitch.State.CoverOpen) Cur.Note("K9t: UYARI kapak kare anında kalkık değil");
            Capture("K9t");
            exit.Cancel();
            cabinet.Close();
            yield return WaitFor(() => cabinet.Current == SettingsCabinet.State.Closed, 4, "K9t: dolap kapanmadı");
            needReload = true;
        }

        /// <summary>Tasarımın KLS imleç noktası (kls.js cursorAt; 1920 × 1080 kare pikseli, sol üst köken): etiketin çapası.</summary>
        public static readonly Vector2 KlsDesignCursor = new Vector2(930f, 590f);

        /// <summary>
        /// Kare pikseli (1920 × 1080, sol üst köken) → etiketin tuvalindeki ekran noktası (sol alt köken; <c>HoverTag.Place</c>'in uzayı:
        /// nokta / <c>scaleFactor</c> tuvalin dikdörtgeninde). <paramref name="size"/>: tuvalin piksel boyutu.
        /// <para>Ek 4 · E4 adım 0 düzeltmesi: eskiden <c>Screen.width/height</c> okunuyordu; <c>EditorApplication.update</c> içinde Screen son
        /// çizilen editör görünümünün boyutunu verebilir (yeniden çekimde 2560 × 20: çapa (1240,0; 9,1), etiket karenin altına düştü;
        /// <see cref="ToFrame"/>'in notu). Tuvalin dikdörtgenini ve ölçeğini oyun döngüsü yazar.</para>
        /// </summary>
        static Vector2 FrameToScreen(Vector2 frame, HoverTag tag, out Vector2 size)
        {
            var canvas = Get<Canvas>(tag, "canvas");
            if (canvas == null) throw new InvalidOperationException("etiketin tuvali yok");
            size = ((RectTransform)canvas.transform).rect.size * canvas.scaleFactor;
            return new Vector2(frame.x / 1920f * size.x, (1f - frame.y / 1080f) * size.y);
        }

        /// <summary>
        /// KLSt (KLS kartı, KLSM): FR3'ün gerçek komutlarıyla 7/12 (<see cref="Ek4Fixtures.KLSt"/>; E3 notlarına göre g22, V.023; tasarım V.026:
        /// veri), kayıttan devam; sav: gün fikstürünki, özgür 7, levha "mühürlü · 7/12 bölge". Son şalter pozu (<see cref="ToPose"/>) bir sunum
        /// kurulumudur: oyuncu mühürlüyken bu poza bugün gelemez (§15 cevap 4 (c): "oyuncunun ulaşamadığı kurulum"). Şaltere bir gerçek tık
        /// (mühürlü: kapak titrer, <c>Denied</c> teleks satırını basar; komut ve <c>Rec</c> yok), teleks satırı biter, titreme durur; sonra şalterin
        /// etiketi tasarımın imleç noktasında (<see cref="KlsDesignCursor"/>) çapalı açılır ve kare etiketle alınır (<c>keepHover</c>).
        /// </summary>
        static IEnumerator KLSt()
        {
            NotePrefs("KLSt");
            float started = Time.realtimeSinceStartup;
            var fx = Ek4Fixtures.KLSt();
            Cur.Note($"KLSt fikstürü ({Time.realtimeSinceStartup - started:0.0} s, dur {fx.StoppedAfter}): " + fx.Note);
            int day = fx.Sim.S.Day;
            yield return ContinueFrom(fx.Sim);
            int free = Sim.S.Liberation.Regions.Count(r => r.Completed), total = Sim.S.Liberation.Regions.Count;
            if (Sim.S.Day != day || free != Ek4Fixtures.KlsRegions)
                throw new InvalidOperationException($"KLSt: gün {Sim.S.Day} (fikstür {day}), özgür {free} (beklenen {Ek4Fixtures.KlsRegions})");
            var link = Any<SiginakLastSwitch>();
            if (link == null || link.Switch == null || link.Switch.Target == null) throw new InvalidOperationException("KLSt: son şalter yok");
            string plate = LastSwitchViewBuilder.Lock(Sim, default).plate;
            if (plate == null || !plate.Contains(Ek4Fixtures.KlsRegions + "/" + total)) throw new InvalidOperationException("KLSt: beklenen levha yok (\"" + plate + "\")");
            yield return WaitFor(() => link.LockPlate == plate, 3, "KLSt: levha \"" + plate + "\" değil (\"" + link.LockPlate + "\")");
            yield return ToPose(SiginakPose.LastSwitch, 0.4f);
            Cur.Note("KLSt: levha \"" + link.LockPlate + "\" · son şalter pozu sunum kurulumu (oyuncunun ulaşamadığı kurulum; §15 cevap 4 (c))");
            var sw = link.Switch;
            var target = sw.Target;
            bool denied = false;
            Action onDenied = () => denied = true;
            sw.Denied += onDenied;
            try { Click(target.gameObject); }
            finally { sw.Denied -= onDenied; }
            if (!denied)
            {
                Cur.Note("KLSt: UYARI tık Denied vermedi (" + sw.Current + "), Press() ile yinelendi");
                sw.Press();
            }
            yield return PrinterDone();
            ClearTelexStrip();
            yield return WaitFor(() => !Get<bool>(sw, "jiggling"), 2, "KLSt: titreme bitmedi");
            var feed = Any<TelexFeed>();
            var last = feed != null && feed.Lines.Count > 0 ? feed.Lines[feed.Lines.Count - 1] : default;
            Cur.Note("KLSt teleks: " + last.code + " · " + last.status + " · " + last.message);
            var tag = TagOf(target);
            target.OnPointerEnter(new PointerEventData(EventSystem.current));
            if (tag == null) throw new InvalidOperationException("KLSt: şalterin etiketi yok");
            var point = FrameToScreen(KlsDesignCursor, tag, out var area);
            tag.SetAnchor(target, point);
            yield return WaitFor(() => tag != null && tag.Visible && tag.Owner == (IHoverSource)target, 2, "KLSt: şalter etiketi açılmadı");
            yield return Frames(2);
            yield return RoomSteady("KLSt");
            Cur.Note($"KLSt etiket: \"{target.HoverTitle}\" / \"{target.Line}\" · çapa ({point.x:0.0}, {point.y:0.0}) tuval {area.x:0}×{area.y:0}");
            // Ek 4 · E4 5d: tıkın titreme yayları 0,6 s sürer (teleks ve titreme beklenirken biter); karede tasarımın KLSM'si gibi görünsün
            var shake = Any<LastSwitchShake>();
            if (shake != null) { shake.Preview = true; shake.Refresh(); }
            yield return Frames(2);
            Cur.Note("KLSt yaylar: " + (shake == null ? "yok" : (shake.Visible ? "açık" : "kapalı") + $" · merkezler ({shake.LeftPx.x:0}, {shake.LeftPx.y:0}) ({shake.RightPx.x:0}, {shake.RightPx.y:0}) · ölçek {shake.Scale:0.000}"));
            try { Capture("KLSt", keepHover: true); }
            finally { if (shake != null) { shake.Preview = false; shake.Refresh(); } }
            target.OnPointerExit(new PointerEventData(EventSystem.current));
            needReload = true;
        }

        /// <summary>KLSa (bilgi; göz ve EN taşma): 12/12, ödül seçilmiş, son şalter çekilebilir (<see cref="Ek4Fixtures.KLSa"/>; g45). Poz sunum
        /// kurulumudur (oyuncu poza ilk tıkla gelir, kapak kalkar); şalter dokunulmaz.</summary>
        static IEnumerator KLSa()
        {
            NotePrefs("KLSa");
            float started = Time.realtimeSinceStartup;
            var fx = Ek4Fixtures.KLSa();
            Cur.Note($"KLSa fikstürü ({Time.realtimeSinceStartup - started:0.0} s, dur {fx.StoppedAfter}): " + fx.Note);
            yield return ContinueFrom(fx.Sim);
            string why = Sim.LastSwitchCheck();
            if (!Sim.AllRegionsFree || why != null) throw new InvalidOperationException("KLSa: şalter çekilebilir değil (" + (why ?? "12/12 değil") + ")");
            yield return ToPose(SiginakPose.LastSwitch, 0.4f);
            yield return RoomSteady("KLSa");
            var link = Any<SiginakLastSwitch>();
            Cur.Note("KLSa: gün " + Sim.S.Day + " · şalter " + (link != null && link.Switch != null ? link.Switch.Phase + " " + link.Switch.Current : "-") +
                     " · kilit \"" + (link != null ? link.LockPlate ?? "yok" : "-") + "\" · poz sunum kurulumu");
            Capture("KLSa");
            needReload = true;
        }

        /// <summary>KLSp (bilgi; 4b'nin "bekleyen karar" satırı): 12/12'nin baskını kazanıldı, sunucu ödülü bekliyor (<see cref="Ek4Fixtures.KLSp"/>).
        /// Poz sunum kurulumudur.</summary>
        static IEnumerator KLSp()
        {
            NotePrefs("KLSp");
            float started = Time.realtimeSinceStartup;
            var fx = Ek4Fixtures.KLSp();
            Cur.Note($"KLSp fikstürü ({Time.realtimeSinceStartup - started:0.0} s, dur {fx.StoppedAfter}): " + fx.Note);
            yield return ContinueFrom(fx.Sim);
            if (string.IsNullOrEmpty(Sim.Facility?.PendingReward)) throw new InvalidOperationException("KLSp: bekleyen ödül yok");
            yield return ToPose(SiginakPose.LastSwitch, 0.4f);
            yield return RoomSteady("KLSp");
            var link = Any<SiginakLastSwitch>();
            Cur.Note("KLSp: gün " + Sim.S.Day + " · ödül " + Sim.Facility.PendingReward + " · kilit \"" + (link != null ? link.LockPlate ?? "yok" : "-") +
                     "\" · \"" + (Sim.LastSwitchCheck() ?? "-") + "\" · poz sunum kurulumu");
            Capture("KLSp");
            needReload = true;
        }

        /// <summary>Son rapor (Fix; kartlı oyunun canlı son yolu UNVERIFIED): ayrı fikstürde sonuç işaretlenir, rapor o fikstürden kurulur.</summary>
        static IEnumerator FinalReport(string id, string ending)
        {
            yield return Fresh();
            var sim = FixtureAt(2, false);
            sim.S.Ending = ending;
            var data = FinalReportBuilder.Build(sim);
            if (data == null) throw new InvalidOperationException("rapor verisi yok");
            var view = FinalReportView.Instance != null ? FinalReportView.Instance : Any<FinalReportView>();
            if (view == null) throw new InvalidOperationException("FinalReportView yok");
            view.Bind(data);
            // Ek 4 · E3 adım 6: ızgaranın açılışı ve anlar bitince (FinalReportView.Settled) + 0,8 s (eski grafik görünümden kalktı)
            yield return WaitFor(() => view.Settled, 8, "son raporun açılışı bitmedi");
            yield return Wait(0.8f);
            Capture(id);
            needReload = true;
        }

        /// <summary>Elde (Rev6 K6 ekran kâğıdı) duran devir fişinin dikdörtgeni (<c>devir_fisi</c>).</summary>
        static (string, Vector2[]) HeldSlipPaper()
        {
            var held = Paper != null ? Paper.Held : null;
            if (held == null || held.Root == null) throw new InvalidOperationException("elde fiş yok (HeldSlipOverlay)");
            return ("devir_fisi", ScreenCorners(held.Root));
        }

        /// <summary>
        /// S6t (Ek 4 · E3 adım 0b, K6; K6 kartı): S6'nın akışı (taze oyun, şalter iki tık, fiş ele), yüz tasarımın V.014 satır yapısıyla
        /// yalnız sunum (<see cref="HandoverSlipFixtures.V014"/>, masanın geç görünüşü kapalı). Denetim: şalter <c>Waiting</c>.
        /// </summary>
        static IEnumerator S6t()
        {
            NotePrefs("S6t");
            needReload = true;
            yield return Fresh();
            yield return ToPose(SiginakPose.ShiftClose);
            var sw = ShiftLever;
            sw.Press();
            yield return WaitFor(() => !sw.Moving, 3, "kapak açılmadı");
            sw.Press();
            var paper = Paper;
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Tongue && !paper.FeedPending, 4, "fiş dile çıkmadı");
            Click(paper.gameObject);
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Hand, 3, "fiş ele gelmedi (" + paper.State + ")");
            yield return Wait(0.5f);
            Cur.Note(HandoverSlipFixtures.Present("V014", wear: false));
            var dropFrame = Object.FindFirstObjectByType<EvrakDropFrame>(FindObjectsInactive.Include);   // Rev6 K6 kare çifti (S6 ile aynı)
            if (dropFrame != null) dropFrame.Preview = true;
            yield return Frames(2);
            if (sw.Phase != ShiftPhase.Waiting) throw new InvalidOperationException("S6t: şalter " + sw.Phase + " (Waiting bekleniyordu)");
            Cur.Note(SlipRowsCheck(paper.Held != null ? paper.Held.Face : null));
            yield return RoomSteady("S6t");
            Capture("S6t");
            WritePapers("S6t", HeldSlipPaper());
            if (dropFrame != null) dropFrame.Preview = false;
            needReload = true;
        }

        /// <summary>
        /// Ek 4 · E3 adım 0 düzeltmesi (plan 0b, S6t'nin "satır yapısı tasarımınki" denetimi): tasarımın K6 devir fişinin satır yapısı.
        /// GÖREVLER SAHA, ÜRETİM, MUTFAK, GÖZETİM, BOŞTA sırasıyla, SAHA'nın ayrıntısı dolu ve tek satır; İYİLEŞME iki satır; UYARILAR
        /// KAPI, ERZAK, İFŞA. Tutuyorsa null, tutmuyorsa nedeni (EditMode testi fikstürün biçimini de bununla sınar).
        /// </summary>
        public static string SlipRowsProblem(HandoverSlipLines l)
        {
            if (l == null) return "fiş satırı yok";
            var p = new List<string>();
            string duties = string.Join(",", l.Duties.Select(d => d.Kind));
            if (duties != "Field,Craft,Cook,Watch,Idle") p.Add("görevler " + duties);
            var field = l.Duties.FirstOrDefault(d => d.Kind == HandoverSlipLines.DutyKind.Field);
            if (field == null || string.IsNullOrEmpty(field.Detail) || field.Detail.Contains("\n")) p.Add("SAHA ayrıntısı tek satır değil");
            if (l.Healing.Count != 2) p.Add("İYİLEŞME " + l.Healing.Count + " satır");
            string warnings = string.Join(",", l.Warnings.Select(b => b.Kind));
            if (warnings != "Door,Rations,Exposure") p.Add("uyarılar " + warnings);
            return p.Count == 0 ? null : string.Join("; ", p);
        }

        /// <summary>S6t'nin elde fiş yüzü: <see cref="SlipRowsProblem"/> ve yüzün kendisi (beş görev satırı, SAHA ayrıntısı TMP'de tek satır,
        /// üç uyarı kutusu, taşma yok). Tutmazsa adım düşer.</summary>
        static string SlipRowsCheck(HandoverSlipFace face)
        {
            if (face == null || face.Lines == null) throw new InvalidOperationException("S6t: elde fiş yüzü yok");
            var p = new List<string>();
            string model = SlipRowsProblem(face.Lines);
            if (model != null) p.Add(model);
            var detail = face.DutyRows.Count > 0 ? face.DutyRows[0].DetailText : null;
            int detailLines = -1;
            if (detail != null) { detail.ForceMeshUpdate(); detailLines = detail.textInfo.lineCount; }
            if (face.DutyRows.Count != 5) p.Add("yüzde " + face.DutyRows.Count + " görev satırı");
            if (detailLines != 1) p.Add("SAHA ayrıntısı yüzde " + detailLines + " satır");
            if (face.Warnings.Count != 3) p.Add("yüzde " + face.Warnings.Count + " uyarı kutusu");
            if (face.Overflowing) p.Add("fiş taşıyor");
            if (p.Count > 0) throw new InvalidOperationException("S6t: satır yapısı tasarımınki değil: " + string.Join("; ", p));
            return "S6t: satır yapısı tasarımınki (görevler 5, SAHA ayrıntısı 1 satır, İYİLEŞME " + face.Lines.Healing.Count + ", uyarılar " +
                   string.Join(" · ", face.Lines.Warnings.Select(b => b.Kind)) + ")";
        }

        /// <summary>
        /// S6r (Ek 4 · E3 adım 0b; bilgi karesi, kabul kartı değil): K3t'nin simülasyonundan (13. gün, GÖZETİM'li) gerçek fiş: kayıttan devam,
        /// şalter iki tık (gerçek <c>board_print</c>), fiş ele; yüz <c>HandoverSlipFactsBuilder</c>'ın gerçek verisi. K1e'nin dünya fişiyle
        /// tutarlılık ve taşma denetimi (dünya yüzünün ve ekran kâğıdının <c>Overflowing</c>'i nota).
        /// </summary>
        static IEnumerator S6r()
        {
            NotePrefs("S6r");
            if (needReload || MapView == null) yield return Fresh();
            var fx = Ek4Fixtures.K3t(LabelRight(Ek4Fixtures.K23Seed));
            Cur.Note("S6r fikstürü: " + fx.Note);
            yield return ContinueFrom(fx.Sim);
            yield return ToPose(SiginakPose.ShiftClose);
            var sw = ShiftLever;
            if (sw.Phase != ShiftPhase.Ready) throw new InvalidOperationException("S6r: şalter " + sw.Phase + " (plaka \"" + (sw.LockPlate ?? "").Replace("\n", " / ") + "\")");
            sw.Press();
            yield return WaitFor(() => !sw.Moving, 3, "kapak açılmadı");
            sw.Press();
            var paper = Paper;
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Tongue && !paper.FeedPending, 4, "fiş dile çıkmadı");
            Click(paper.gameObject);
            yield return WaitFor(() => paper.State == ShiftReceiptPaper.Where.Hand, 3, "fiş ele gelmedi (" + paper.State + ")");
            yield return Wait(0.5f);
            var facts = HandoverSlipFactsBuilder.Build(Sim);
            var world = Get<HandoverSlipFace>(paper, "face");
            var held = paper.Held != null ? paper.Held.Face : null;
            Cur.Note($"S6r: fiş V.{facts.shift:000} · saha {facts.field.Count} · sığınak {facts.shelter.Count} · gözetim {(facts.watchOpen ? "açık" : "kapalı")} · uyarı {facts.warnings.Count}" +
                     $" · dünya yüzü taşma {(world != null && world.Overflowing ? "VAR" : "yok")} · ekran kâğıdı taşma {(held != null && held.Overflowing ? "VAR" : "yok")}");
            yield return RoomSteady("S6r");
            Capture("S6r");
            WritePapers("S6r", HeldSlipPaper());
            needReload = true;
        }

        /// <summary>
        /// FR3 (Ek 4 · E3 adım 0b, K10; FIN ve S6-son-rapor): uzun harekâtın son raporu (<see cref="Ek4Fixtures.FR3"/>: gerçek komutlar, Mars
        /// 3/3, n = 46, bir yeniden işgal). Görünüm FR1 kalıbıyla: taze oyunun odasında <c>FinalReportBuilder.Build</c> + <c>Bind</c> (biten
        /// oyun kaydedilmez, <c>ContinueFrom</c> olmaz). Açılış bitince (<c>FinalReportView.Settled</c>: ızgara ve anlar; 6b) + 0,8 s.
        /// Ardından SİCİL sayfası (<c>ShowPage(1)</c>) <c>FR3s</c> karesi (FIN-sicil, bilgi).
        /// </summary>
        static IEnumerator FR3()
        {
            NotePrefs("FR3");
            needReload = true;
            yield return Fresh();
            float started = Time.realtimeSinceStartup;
            var fx = Ek4Fixtures.FR3();
            Cur.Note($"FR3 fikstürü ({Time.realtimeSinceStartup - started:0.0} s): " + fx.Note);
            var data = FinalReportBuilder.Build(fx.Sim);
            if (data == null) throw new InvalidOperationException("rapor verisi yok");
            var view = FinalReportView.Instance != null ? FinalReportView.Instance : Any<FinalReportView>();
            if (view == null) throw new InvalidOperationException("FinalReportView yok");
            view.Bind(data);
            yield return WaitFor(() => view.Settled, 8, "son raporun açılışı bitmedi");
            yield return Wait(0.8f);
            yield return RoomSteady("FR3");
            Capture("FR3");
            var sheet = Get<RectTransform>(view, "sheet");
            if (sheet != null) WritePapers("FR3", ("son_rapor", ScreenCorners(sheet)));
            if (view.HasRecord)
            {
                view.ShowPage(1);
                yield return Wait(0.6f);
                Capture("FR3s");
            }
            else Cur.Note("FR3s: SİCİL sayfası yok (HasRecord false)");
            needReload = true;
        }

        // ---------------------------------------------------------------- K8 ailesi

        static IEnumerator D1() { yield return Fresh(); yield return ToPose(SiginakPose.Door); yield return Wait(0.3f); Capture("D1"); }

        /// <summary>Sürücü bileşimi (DEFECTS §5.9): vuruş durumu üstünde kanat zorla açılır, tezgâh inik kalır; oyuncu bunu görmez (D10: kanattan önce tezgâh katlanır). Yalnız yazı ölçümü, açık kapının görsel kanıtı değil.</summary>
        static IEnumerator D2()
        {
            yield return ContinueFrom(FixtureAt(4));
            yield return ToPose(SiginakPose.Door);
            var door = Get<DoorProp>(AdmissionFlow, "door");
            if (door == null) throw new InvalidOperationException("DoorProp yok");
            door.SetOpen(true);
            yield return WaitFor(() => !door.Moving, 5, "kapı açılmadı");
            yield return Wait(0.3f);
            Cur.Note("D2 sürücü bileşimi: kanat zorla açık, tezgâh inik (oyuncu durumu değil)");
            Capture("D2");
            door.SetOpen(false);
            yield return WaitFor(() => !door.Moving, 5, "kapı kapanmadı");
        }

        /// <summary>Konvoy tutanağı çekmecede (hata ayıklama kurulumu: komut değil, RNG çekmez); kamera K8, çekmece kapalı.</summary>
        static IEnumerator ConvoyAtDoor()
        {
            yield return Fresh();
            var flow = Any<SiginakShelterEvent>();
            if (flow == null || flow.View == null) throw new InvalidOperationException("SiginakShelterEvent/olay tutanağı yok");
            var sim = Game.Sim;
            sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "konvoy", OpenedShift = sim.S.Day, Amount = 3, Resource = "erzak", Area = "uretim" };
            flow.RefreshNow();
            needReload = true;   // simülasyona kurulum yazıldı: sonraki adım taze oyunla başlar
            yield return WaitFor(() => flow.View.State == ShelterEventPaperView.Where.Door && !flow.View.Moving, 4, "tutanak çekmeceye inmedi (" + flow.View.State + ")");
            yield return ToPose(SiginakPose.Door);
        }

        /// <summary>K8-amber (Rev6 3.15): tutanak çekmecede, çekmece kapalı, lamba amber; yanıp sönmenin açık yarısında çekilir.</summary>
        static IEnumerator D3()
        {
            yield return ConvoyAtDoor();
            var drawer = Any<PassDrawer>();
            if (drawer == null) throw new InvalidOperationException("PassDrawer yok");
            // Ek 4 · E4 adım 0 düzeltmesi (denetimin 2. bulgusu): lambanın açık evresi ve oturmuş oda ışığı (ampul kırpışmıyor, poz ışığı
            // geçişte değil) aynı karede; ampulün rastgele kırpışması K8 karelerini koşudan koşuya karartıyordu
            yield return RoomSteady("D3");
            yield return WaitFor(() => drawer.State == DocDrawerState.DocWaiting && drawer.LampPart != null && drawer.LampPart.SwapState == 1 && RoomSteadyNow(), 3,
                "lamba amber yanmadı ya da oda ışığı oturmadı");
            Cur.Note("D3: belge var (amber yanıp söner), çekmece kapalı");
            Capture("D3");
        }

        /// <summary>K8-yeşil (Rev6 3.15): çekmece açılır, tutanak alınır (K8D), "reddet" seçilip karar verilir (komut); kâğıt tablaya iner,
        /// kamera K8'e döner, lamba yeşil yanıp söner. Ek 4 · E4 7b: kare, kâğıdın tabladaki çapraz geçişi bittikten sonra (ışıklı Quad).</summary>
        static IEnumerator D4()
        {
            yield return ConvoyAtDoor();
            var flow = Any<SiginakShelterEvent>();
            var drawer = Any<PassDrawer>();
            drawer.ClickDrawer();
            yield return WaitFor(() => drawer.FullyOpen && flow.View.HitArea.enabled, 3, "çekmece açılmadı");
            yield return Frames(2);
            // Kâğıdın tık işleyicisi görünümde (ER1 ile aynı yol: kâğıdın ortasına tık)
            flow.View.ClickAt(new Vector2(ShelterEventPaperFace.WidthMm / 2f, ShelterEventPaperFace.HeightMm / 2f));
            yield return WaitFor(() => flow.View.State == ShelterEventPaperView.Where.Hand && !flow.View.Moving && !Rig.InTransition, 4,
                "tutanak ele gelmedi (" + flow.View.State + ")");
            int row = flow.Last.Rows.FindIndex(r => r.Id == "reddet");
            if (row < 0 || !flow.Select(row)) throw new InvalidOperationException("reddet satırı işaretlenmedi");
            yield return Frames(1);
            if (!flow.Confirm()) throw new InvalidOperationException("karar verilmedi");
            needReload = true;   // event_decide komutu
            yield return WaitFor(() => flow.View.State == ShelterEventPaperView.Where.Outbox && !flow.Busy, 5, "karar çekmeceye konmadı (" + flow.View.State + ")");
            yield return WaitFor(() => !Rig.InTransition, 3, "kamera durmadı");
            if (Rig.Current != SiginakPose.Door) yield return ToPose(SiginakPose.Door);
            // Ek 4 · E4 adım 0 düzeltmesi (denetimin 2. bulgusu): D3 gibi lambanın açık evresi ve oturmuş oda ışığı aynı karede
            yield return RoomSteady("D4");
            // Ek 4 · E4 7b: tablaya oturan kâğıdın PostWorld → ışıklı Quad geçişi (shelterEvent.motion.crossfadeS) bitmiş olmalı
            yield return WaitFor(() => drawer.State == DocDrawerState.DecisionReady && drawer.LampPart.SwapState == 2 && RoomSteadyNow() && !flow.View.Settling, 3,
                "lamba yeşil yanmadı, oda ışığı oturmadı ya da kâğıdın geçişi sürüyor");
            Cur.Note("D4: karar hazır (yeşil yanıp söner), kâğıt tablada");
            Capture("D4");
        }

        /// <summary>Üzerine gelme kâğıdının yazıları (kâğıt bağı yoksa etiketin altı).</summary>
        static Func<TMPro.TMP_Text, bool> OnlyPaper(HoverTag tag)
        {
            var paper = Get<RectTransform>(tag, "paper");
            Transform root = paper != null ? paper : tag.transform;
            return t => t.transform.IsChildOf(root);
        }

        static IEnumerator EnsureRoom()
        {
            if (needReload || Game == null || Rig == null) yield return Fresh();
        }

        static IEnumerator Admission(string id, string fixture)
        {
            yield return EnsureRoom();
            Cur.Note(AdmissionFixtures.Present(fixture));
            var station = Get<AdmissionStation>(AdmissionFlow, "station");
            yield return Wait(0.5f);
            yield return WaitOrNote(() => station == null || !station.Moving, 3, "istasyon durmadı (kartlar)");
            Capture(id);
            AdmissionFixtures.Restore();
            yield return Wait(0.2f);
        }

        static IEnumerator A7()
        {
            yield return EnsureRoom();
            Cur.Note(AdmissionFixtures.Present("group"));
            yield return Wait(0.5f);
            var stamps = Get<StampDecision[]>(AdmissionFlow, "stamps") ?? new StampDecision[0];
            if (stamps.Length == 0) throw new InvalidOperationException("damga yok");
            foreach (var stamp in stamps.Where(s => s != null))
            {
                var tag = TagOf(stamp);
                var screen = CurrentCamera().WorldToScreenPoint(stamp.transform.position);
                tag.ShowAt(stamp, screen, true);
                yield return Frames(2);
                Capture("A7_" + stamp.Choice, true, OnlyPaper(tag), keepHover: true);
                tag.Hide(stamp);
            }
            // Raf plakaları ve sap yazıları EN'de ayrıca ölçülür (A7 satırının bütünü)
            Capture("A7_rack", false);
            AdmissionFixtures.Restore();
        }

        /// <summary>
        /// Rev6 S28 (K8A-oku): aday kartının ekran kartı. Gerçek grup kapıda (ilk grup fikstürü, KAYITTAN DEVAM), K8A'da
        /// <c>SiginakAdmission.OpenReadCard</c> (karta tıkın yolu; komut yazmaz), açılıştan sonra görüntü. Kamera K8A'da kalır.
        /// </summary>
        static IEnumerator ReadCard(string id, int index)
        {
            yield return ContinueFrom(AdmissionFixtures.FirstGroup(Seed));
            yield return ToPose(SiginakPose.Admission);
            var admission = AdmissionFlow;
            var station = Get<AdmissionStation>(admission, "station");
            yield return WaitOrNote(() => station == null || !station.Moving, 3, "istasyon durmadı (kartlar)");
            if (!admission.OpenReadCard(index)) throw new InvalidOperationException("ekran kartı açılmadı (kapıda grup yok ya da etkileşim kapalı)");
            yield return Wait(0.4f);
            Cur.Note("ekran kartı: " + admission.ReadingCandidateId + " · poz " + Rig.Current + (admission.ReadCard != null && admission.ReadCard.Degraded ? " · ayrıntısız" : ""));
            // Ek 4 · E3 adım 0 düzeltmesi: kart iki karede kıpırdamayana dek (yalnız kare zamanlaması; AR3'ün durumu değişmez)
            if (admission.ReadCard != null && admission.ReadCard.Card != null) yield return PaperStill(id, () => ScreenCorners(admission.ReadCard.Card));
            Capture(id);
            // Ek 4 · E3 adım 0a: K8A-oku'nun kâğıdı (ekran kartı)
            if (admission.ReadCard != null && admission.ReadCard.Card != null) WritePapers(id, ("aday_karti", ScreenCorners(admission.ReadCard.Card)));
            admission.HandleBack();
            yield return Wait(0.3f);
            needReload = true;
        }

        /// <summary>
        /// Rev6 3.18 (K8R → K8D): olay tutanağı K8D'de okunurken. Hata ayıklama kurulumu (komut değildir, kayda girmez;
        /// <c>Rev3ShelterEventSnapshotTests</c> kalıbı): açık konvoy, alarm eşiğe yakın → "kabul" YZ nedenli KAPALI (kırmızı kesik iz). Kâğıt
        /// çekmeceye iner, çekmece açılır, kâğıda tık onu ele getirir (kamera K8D'ye, kâğıt solda), sonra görüntü; kâğıt çekmeceye geri konur.
        /// </summary>
        static IEnumerator ER1(string id)
        {
            if (id != "ER1") NotePrefs(id);
            yield return ContinueFrom(FixtureAt(4));
            var flow = Any<SiginakShelterEvent>();
            var passDrawer = Any<SiginakPassDrawer>();
            if (flow == null || flow.View == null) throw new InvalidOperationException("SiginakShelterEvent ya da kâğıdı yok");
            Sim.S.Alarm = Sim.B.liberationAlarmThreshold - 1;
            Sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "konvoy", OpenedShift = Sim.S.Day };
            flow.RefreshNow();
            yield return WaitFor(() => flow.AtDoor && !flow.View.Moving, 6, "tutanak çekmeceye inmedi");
            yield return ToPose(SiginakPose.Door);
            if (passDrawer != null && passDrawer.Drawer != null && !passDrawer.Drawer.FullyOpen)
            {
                passDrawer.ClickDrawer();
                yield return WaitFor(() => passDrawer.Drawer.FullyOpen, 3, "çekmece açılmadı");
            }
            yield return Frames(2);
            flow.View.ClickAt(new Vector2(ShelterEventPaperFace.WidthMm / 2f, ShelterEventPaperFace.HeightMm / 2f));
            yield return WaitFor(() => flow.View.State == ShelterEventPaperView.Where.Hand && !flow.View.Moving && !Rig.InTransition, 4,
                "tutanak ele gelmedi (" + flow.View.State + ")");
            if (Rig.Current != SiginakPose.DocRead) Cur.Note("K8D yuvası yok: kâğıt " + Rig.Current + " pozunda okundu (Rev6A3K8OkumaOnce koşmadı mı?)");
            yield return Wait(0.3f);
            if (id != "ER1")   // Rev3'ün ER1'i olduğu gibi; Ek 4 kopyası (ER1k) ışık ve kâğıt oturunca
            {
                yield return RoomSteady(id);
                yield return PaperStill(id, () => HeldEventPaper(flow).Item2);
            }
            Capture(id);
            WritePapers(id, HeldEventPaper(flow));
            flow.PutBack();
            yield return Wait(0.5f);
            needReload = true;
        }

        /// <summary>Eldeki olay tutanağının (dünya kâğıdı, merkezi kökte) dikdörtgeni (<c>tutanak</c>); boyu tokenlardan. Ek 4 · E3 9c: elde
        /// kâğıt yüz tuvalinin PostWorld kâğıdıdır (Quad kapalı, tuval kâğıdın 0,4 mm önünde): dikdörtgen tuvalin köşelerinden (adım 0'ın
        /// bulgu 5'i: görünen kenar Quad'ın izdüşümünden ≈ 1 px taşıyordu).</summary>
        static (string, Vector2[]) HeldEventPaper(SiginakShelterEvent flow)
        {
            var face = flow.View != null ? flow.View.Face : null;
            if (face != null && face.PostWorld && face.FaceRect != null) return ("tutanak", ScreenCorners(face.FaceRect));
            var theme = SiginakTheme.Active;
            float w = (theme != null ? theme.NumberOf("shelterEvent.paper.widthMm", ShelterEventPaperFace.WidthMm) : ShelterEventPaperFace.WidthMm) * 0.001f;
            float h = (theme != null ? theme.NumberOf("shelterEvent.paper.heightMm", ShelterEventPaperFace.HeightMm) : ShelterEventPaperFace.HeightMm) * 0.001f;
            return ("tutanak", QuadCorners(flow.View.transform, w, h));
        }

        /// <summary>
        /// A1t (Ek 4 · E3 adım 0b, isteğe bağlı; K8A kartı): canlı oyun ilk grupla (<c>ContinueFrom(AdmissionFixtures.FirstGroup(79))</c>;
        /// sayaçlar ve teleks istasyonla tutarlı), K8A. A1 olduğu gibi kalır. Denetim: iki kart ve grup fişi.
        /// </summary>
        static IEnumerator A1t()
        {
            NotePrefs("A1t");
            yield return ContinueFrom(AdmissionFixtures.FirstGroup(Seed));
            yield return ToPose(SiginakPose.Admission);
            var station = Get<AdmissionStation>(AdmissionFlow, "station");
            yield return WaitOrNote(() => station == null || !station.Moving, 3, "istasyon durmadı (kartlar)");
            yield return Wait(0.5f);
            int cards = Sim.Admission?.Group.Count ?? 0;
            if (cards != 2) throw new InvalidOperationException("A1t: kapıda " + cards + " aday (2 bekleniyordu)");
            // Ek 4 · E3 adım 0 düzeltmesi (plan 0b'nin denetimi): tezgâhta iki kart ve grup fişi görünüyor
            var group = station != null ? station.Candidates : null;
            var slip = group != null ? group.PaperOf(AdmissionPaper.GroupSlip, 0) : null;
            int shownCards = group != null ? Enumerable.Range(0, group.CardCount).Count(i => group.PaperOf(AdmissionPaper.Candidate, i) is Transform t && t.gameObject.activeInHierarchy) : 0;
            if (group == null || !group.Shown || shownCards != 2 || slip == null || !slip.gameObject.activeInHierarchy)
                throw new InvalidOperationException("A1t: tezgâhta " + shownCards + " kart, grup fişi " + (slip != null && slip.gameObject.activeInHierarchy ? "görünür" : "yok") + " (2 kart + grup fişi bekleniyordu)");
            Cur.Note("A1t: V." + (Sim.S.Day + 1).ToString("000") + " · " + cards + " aday · tezgâhta 2 kart + grup fişi");
            yield return RoomSteady("A1t");
            Capture("A1t");
            needReload = true;
        }

        /// <summary>
        /// ER2 (Ek 4 · E3 adım 0b, K8; K8R kartı): 13. gün (<c>FixtureDecided(13)</c>, V.014; olay kararları kayda girer), kurulumdan önce
        /// bekleyen olay yok; sonra ER1'in hata ayıklama kalıbıyla açık konvoy ve eşikten uzak alarm (kabul açık; komut değil, kayda girmez,
        /// günlükte). Çekmece → ele al → K8D; kabul satırı seçilir (<c>flow.Select</c>; sunum durumu, <c>Confirm</c> yok, komut yazılmaz).
        /// </summary>
        static IEnumerator ER2()
        {
            NotePrefs("ER2");
            var sim = FixtureDecided(Ek4Fixtures.DesignDay, "ER2");
            if (sim.S.Day != Ek4Fixtures.DesignDay || sim.PendingShelterEvent != null)
                throw new InvalidOperationException("ER2: gün " + sim.S.Day + (sim.PendingShelterEvent != null ? ", bekleyen olay " + sim.PendingShelterEvent.Kind : ""));
            yield return ContinueFrom(sim);
            var flow = Any<SiginakShelterEvent>();
            var passDrawer = Any<SiginakPassDrawer>();
            if (flow == null || flow.View == null) throw new InvalidOperationException("SiginakShelterEvent ya da kâğıdı yok");
            double alarm = Sim.S.Alarm;
            Sim.S.Alarm = Math.Min(Sim.S.Alarm, 4);
            Sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "konvoy", OpenedShift = Sim.S.Day };
            needReload = true;
            Cur.Note($"ER2: hata ayıklama kurulumu: konvoy açık, alarm {alarm:0.#} → {Sim.S.Alarm:0.#} (komut değil)");
            flow.RefreshNow();
            yield return WaitFor(() => flow.AtDoor && !flow.View.Moving, 6, "tutanak çekmeceye inmedi");
            yield return ToPose(SiginakPose.Door);
            if (passDrawer != null && passDrawer.Drawer != null && !passDrawer.Drawer.FullyOpen)
            {
                passDrawer.ClickDrawer();
                yield return WaitFor(() => passDrawer.Drawer.FullyOpen, 3, "çekmece açılmadı");
            }
            yield return Frames(2);
            flow.View.ClickAt(new Vector2(ShelterEventPaperFace.WidthMm / 2f, ShelterEventPaperFace.HeightMm / 2f));
            yield return WaitFor(() => flow.View.State == ShelterEventPaperView.Where.Hand && !flow.View.Moving && !Rig.InTransition, 4,
                "tutanak ele gelmedi (" + flow.View.State + ")");
            if (Rig.Current != SiginakPose.DocRead) Cur.Note("K8D yuvası yok: kâğıt " + Rig.Current + " pozunda okundu");
            int row = flow.Last.Rows.FindIndex(r => r.Id == "kabul");
            if (row < 0 || !flow.Select(row)) throw new InvalidOperationException("ER2: kabul satırı seçilemedi (kapalı mı?)");
            yield return Frames(2);
            yield return Wait(0.3f);
            yield return RoomSteady("ER2");
            yield return PaperStill("ER2", () => HeldEventPaper(flow).Item2);
            Capture("ER2");
            WritePapers("ER2", HeldEventPaper(flow));
            flow.PutBack();
            yield return Wait(0.5f);
        }

        static IEnumerator ReadPaper(string id, string fixture, AdmissionPaper kind, int index)
        {
            yield return EnsureRoom();
            Cur.Note(AdmissionFixtures.Present(fixture));
            var admission = AdmissionFlow;
            var station = Get<AdmissionStation>(admission, "station");
            yield return Wait(0.5f);
            yield return WaitOrNote(() => station == null || !station.Moving, 3, "istasyon durmadı (kartlar)");
            var anchor = Get<Transform>(admission, "readAnchor");
            var theme = SiginakTheme.Active;
            float distance = theme != null ? theme.NumberOf("admission.readDistanceM", 0.318f) : 0.318f;
            var pose = station.ReadPose(kind, index, distance);
            anchor.SetPositionAndRotation(pose.position, pose.rotation);
            Rig.Snap(SiginakPose.AdmissionRead);
            yield return Wait(0.4f);
            Capture(id);
            AdmissionFixtures.Restore();
            yield return Wait(0.2f);
        }

        // ---------------------------------------------------------------- üzerine gelme süpürmesi (H1)

        static IEnumerator H1()
        {
            yield return ContinueFrom(FixtureAt(4));
            foreach (SiginakPose pose in Enum.GetValues(typeof(SiginakPose)))
            {
                if (!Rig.TryGetPose(pose, out _)) continue;
                try { Rig.Snap(pose); }
                catch (Exception e) { Cur.Note("poz " + pose + ": " + e.Message); continue; }
                yield return Wait(0.4f);
                yield return Sweep(pose.ToString());
            }
            if (longestSource != null && longestTag != null)
            {
                Rig.Snap(longestPose);
                yield return Wait(0.4f);
                var src = (IHoverSource)longestSource;
                longestTag.ShowAt(src, longestScreen, true);
                yield return Frames(3);
                Capture("H1_longest", true, OnlyPaper(longestTag), keepHover: true);
                longestTag.Hide(src);
                Cur.Note("en uzun: " + longestPose + " · " + longestSource.name + " · " + longestLen + " harf");
            }
        }

        static MonoBehaviour longestSource;
        static HoverTag longestTag;
        static SiginakPose longestPose;
        static Vector2 longestScreen;
        static int longestLen;

        /// <summary>Bir pozda görünen her IHoverSource için etiketi anında açar ve yalnız etiketin yazılarını ölçer (H1). Tek hedefin hatası süpürmeyi durdurmaz.</summary>
        static IEnumerator Sweep(string pose)
        {
            var cam = CurrentCamera();
            // Dilden bağımsız sıra ve etiket: tam yola göre sıralanır, aynı yolda tekrar eden nesne ~2 ile ayrılır (TR ve EN satırları birleşebilsin; DEFECTS §5.13)
            var sources = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(m => m is IHoverSource)
                .OrderBy(m => PathOf(m.transform), StringComparer.Ordinal).ThenBy(m => m.GetType().FullName, StringComparer.Ordinal).ToList();
            var usedLabels = new Dictionary<string, int>();
            int done = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                var behaviour = sources[i];
                if (behaviour == null) continue;
                var source = (IHoverSource)behaviour;
                string title = null, line = null;
                Vector3 screen = Vector3.zero;
                HoverTag tag = null;
                bool ok = false;
                try
                {
                    title = source.HoverTitle;
                    line = source.Line;
                    if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(line)) continue;
                    var root = behaviour.GetComponentInParent<Canvas>()?.rootCanvas;
                    screen = root != null && root.renderMode == RenderMode.ScreenSpaceOverlay
                        ? (Vector3)RectTransformUtility.WorldToScreenPoint(null, behaviour.transform.position)
                        : cam.WorldToScreenPoint(behaviour.transform.position);
                    bool visible = screen.z >= 0 && screen.x >= 0 && screen.y >= 0 && screen.x <= Screen.width && screen.y <= Screen.height;
                    if (!visible) continue;
                    tag = TagOf(behaviour);
                    if (tag != null) { tag.ShowAt(source, screen, true); ok = true; }
                }
                catch (Exception e) { Cur.Note("hover " + behaviour.name + ": " + e.Message); }
                if (!ok) continue;
                yield return Frames(2);
                try
                {
                    string path = PathOf(behaviour.transform);
                    usedLabels.TryGetValue(path, out int seen);
                    usedLabels[path] = seen + 1;
                    string label = "H1/" + pose + "/" + path + (seen > 0 ? "~" + (seen + 1) : "");
                    SiginakTextScan.ScanLiveAll(cam, label, OnlyPaper(tag));
                    int len = (title ?? "").Length + (line ?? "").Length;
                    if (len > longestLen)
                    {
                        longestLen = len; longestSource = behaviour; longestTag = tag; longestScreen = screen;
                        if (Rig != null) longestPose = Rig.Current;
                    }
                    done++;
                }
                catch (Exception e) { Cur.Note("hover ölçüm " + behaviour.name + ": " + e.Message); }
                finally { tag.Hide(source); }
            }
            Cur.Note("H1 " + pose + ": " + done + " hedef");
        }

        // ---------------------------------------------------------------- baskın

        static IEnumerator OpenRaid()
        {
            yield return Fresh();
            var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
            var r = Game.StartLiberationRaid(next.Id);
            if (!r.Ok) throw new InvalidOperationException("baskın emri: " + r.Msg);
            yield return WaitFor(() => Src != null && Src.State != null, 12, "baskın sahnesi yüklenmedi");
            yield return Wait(1.2f);
        }

        static IEnumerator EnsureRaid()
        {
            if (needReload || !RaidOpen || Src?.State == null) yield return OpenRaid();
        }

        static IEnumerator Z1()
        {
            yield return OpenRaid();
            Pick(Src, 'T');
            yield return Wait(0.6f);
            Capture("Z1");
        }

        /// <summary>
        /// Z1r (Ek 4 · E2 adım 6c): rehber açıkken ilk baskın odası. Taze kartlı rehberle yeni harekât (tercihler adım süresince
        /// <see cref="TutorialPrefsScope"/> ile, sonra geri), ilk baskın emri; rehber "raidBoard" adımına geçer; baskının kendi notu
        /// (<see cref="RaidGuideNoteView"/>, Ek5-E8b) ve TUR panelini gösteren işaretçi açıkken çekilir. Kartı yoktur. Kareden sonra rehber durdurulur (tercih yazmaz) ve sahne yeniden yüklenir.
        /// <para>
        /// Karşılaştırma yalnız arayüz kırpımlarıyla yapılır (not kâğıdının içi, sekme, çerçeve ve kollar): bütün kare koşudan koşuya
        /// deterministik DEĞİLDİR. Baskın kamerası TAA'lıdır (<c>Baskin.unity</c>, <c>m_Antialiasing</c> 3); jitter ve geçmiş her koşuda
        /// ayrı birikir, tahtanın bütün kenarları (ızgara, duvarlar, kayıt makarası) birkaç düzey oynar (E2 adım 6: aynı kodla üç koşuda
        /// tahta 228 601–414 183 piksel farklı, not içi, sekme ve çerçeve 0 piksel; DeskGame'in K1 kameradaki aynı olgu: adım 0d).
        /// Baskin sahnesi E2'de değişmez, kamera ayarına dokunulmaz. (Ek 4 · E5 adım B2'den beri baskın kamerası TAA'sız: allowMSAA açık,
        /// AA yok; tahtanın durağan kısmı iki koşuda 0 piksel farklı, yalnız canlandırmalı öğeler — makaralar, süzülen dronlar — oynar.)
        /// </para>
        /// </summary>
        static IEnumerator Z1r()
        {
            yield return Fresh();
            var tutor = Any<SiginakTutorial>();
            if (tutor == null) throw new InvalidOperationException("SiginakTutorial yok");
            var pointer = tutor.Pointer;
            if (pointer == null) throw new InvalidOperationException("rehberin işaretçisi bağlı değil");
            try
            {
                yield return WaitFor(() => tutor.CurrentStepId == "intro", 5, "rehber açılmadı (adım " + tutor.CurrentStepId + ")");
                var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
                var r = Game.StartLiberationRaid(next.Id);
                if (!r.Ok) throw new InvalidOperationException("baskın emri: " + r.Msg);
                yield return WaitFor(() => Src != null && Src.State != null, 12, "baskın sahnesi yüklenmedi");
                yield return WaitFor(() => tutor.CurrentStepId == "raidBoard", 5, "rehber raidBoard adımına geçmedi (" + tutor.CurrentStepId + ")");
                var pointerGroup = Get<CanvasGroup>(pointer, "group");
                yield return Wait(1.2f);
                yield return WaitFor(() => tutor.RaidNote != null && tutor.RaidNote.gameObject.activeInHierarchy && pointer.Visible, 4,
                    "not ya da işaretçi gelmedi");
                yield return WaitFor(() => pointerGroup.alpha >= 0.995f, 6, "işaretçinin nabzı tepeye varmadı");
                Cur.Note($"Z1r: adım {tutor.CurrentStepId} ({PlanningTutorialFlow.IndexOf(tutor.CurrentStepId) + 1}/{PlanningTutorialFlow.Steps.Length}), işaretçi α {pointerGroup.alpha:0.000}, etiket {pointer.Label}, hedef {pointer.Target}");
                Capture("Z1r");
            }
            finally
            {
                // Rehber durur (Stop tercih yazmaz); bir sonraki adım taze sahne yükler
                try { Call(tutor, "Stop"); } catch (Exception) { }
                needReload = true;
            }
        }

        /// <summary>
        /// Rehberi oyuncunun yolundan ilerletir: baskın notunun düğmesine basar (adımda SONRAKİ, ilk kez notunda ANLADIM), istenen not açılana dek.
        /// </summary>
        /// <param name="step">İstenen adım; null: hangi adımda olduğu önemsiz.</param>
        /// <param name="first">İstenen "ilk kez" notu; null: adımın kendi notu açık olmalı.</param>
        static IEnumerator AckRaidNotes(SiginakTutorial tutor, string step, string first)
        {
            var closed = new List<string>();
            bool There() => (step == null || tutor.CurrentStepId == step) && tutor.FirstNoteId == first && tutor.RaidNote != null && tutor.RaidNote.gameObject.activeInHierarchy;
            for (int i = 0; i < 12; i++)
            {
                yield return Frames(3);
                if (There()) break;
                closed.Add(tutor.FirstNoteId ?? tutor.CurrentStepId);
                Get<UnityEngine.UI.Button>(tutor.RaidNote, "ok").onClick.Invoke();
            }
            if (!There()) throw new InvalidOperationException($"rehber istenen nota gelmedi (adım {tutor.CurrentStepId}, ilk kez {tutor.FirstNoteId ?? "yok"}; kapatılanlar {string.Join(", ", closed)})");
            Cur.Note("rehber notu " + (first ?? step) + "; önce kapatılanlar: " + (closed.Count == 0 ? "yok" : string.Join(", ", closed)));
        }

        /// <summary>
        /// Ek 4 · E5 adım B1 (raporlar/E5/plan/senaryo.md): baskın kartının (R01–R10) durumu, <see cref="Rev6Ek4RaidScenes"/> ile. Yeni harekât
        /// ve gerçek baskın emri (Baskin sahnesi Z1'in yolundan açılır); sonra oturum kartın fikstürüyle değişir
        /// (<c>OpenFacilityForValidation</c>) ve tahta tasarımın yerleşimine yazılır, tahta oturunca kartın sunumu (açık kasa, UYANDI / GELDİ).
        /// <para>Ek5-A8b: tek oda (Ek 5 states7.js :63–118, PROMPT_rev6_ek5 §3.9); oda geçişi ve R05 kayması yok. Kartın etkileşimi köprünün
        /// public yöntemleriyle: R01 robotun (F4) üstünde, R02 Agnes seçili ve F5 üzerinde, R03 Walter'ın EMP'si kurulu ve robotun (F4) üstünde,
        /// robotun niyeti iptal, R04 günlük açık ve makine evresi (EMRİ İLET; kare dron #2'nin Walter'ı vurduğu an, hasar −1; ikisinin anını
        /// <see cref="Rev6Ek4RaidScenes.Moment"/> kurar, Ek5-D7a), R05 telsiz istasyonu G7'nin üstünde
        /// ve Alt basılı (bütün sıra kutuları; Ek5-D1a, <c>RaidHudView.HoldOrders</c>), R06 Walter seçili (yüklü) ve olay şeridi, R07 Walter seçili ve E6 üzerinde, R08 Quinn
        /// seçili ve emrin onayı, R09 kapıdaki ekip çıkar ve sonuç kartı gelir (RAPORA GEÇ tıklanmaz), R10 gelen robotun (H4) üstünde.
        /// R01 ve R06 taze rehberle (<c>Fresh</c>, tercihler adım sonunda geri döner): R01 "raidIntent" (MAKİNELERİN NİYETİ), R06 "firstCarrier"
        /// ilk kez notu (YÜK). İkisine de oyuncunun yolundan gelinir (Ek5-E8b, <see cref="AckRaidNotes"/>): notlar kendi düğmeleriyle kapatılır. Adım sonunda rehber durur, sahne yeniden yüklenir. Yükleyicinin denetimi nota.</para>
        /// </summary>
        static IEnumerator Scenario(string id, string card)
        {
            bool guided = card == "R01" || card == "R06";
            SiginakTutorial tutor = null;
            // R04: zamanın karedeki durması (kareden sonra ve finally'de geri döner)
            float scale0 = -1f;
            // R05: bütün sıra kutularını basılı tutan HUD (kareden sonra ve finally'de bırakılır)
            RaidHudView orders = null;
            try
            {
                yield return Fresh();
                if (guided)
                {
                    tutor = Any<SiginakTutorial>();
                    if (tutor == null) throw new InvalidOperationException("SiginakTutorial yok");
                    yield return WaitFor(() => tutor.CurrentStepId == "intro", 5, "rehber açılmadı (adım " + tutor.CurrentStepId + ")");
                }
                var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
                var order = Game.StartLiberationRaid(next.Id);
                if (!order.Ok) throw new InvalidOperationException("baskın emri: " + order.Msg);
                yield return WaitFor(() => Src != null && Src.State != null, 12, "baskın sahnesi yüklenmedi");
                if (guided) yield return WaitFor(() => tutor.CurrentStepId == "raidBoard", 5, "rehber raidBoard adımına geçmedi (" + tutor.CurrentStepId + ")");
                yield return Wait(1.2f);
                var src = Src;
                yield return WaitFor(() => !src.Busy, 10, "ilk oda oturmadı");
                // Ek5-A8a/A8b: tek oda; her kart kendi tahtasıyla açılır (oda geçişi ve R05 kayması yok)
                var report = Rev6Ek4RaidScenes.Apply(src, card, present: false);
                Cur.Note(id + " " + report.Summary + (report.Hard.Count > 0 ? " · " + string.Join(" ; ", report.Hard) : ""));
                Debug.Log("[Ek4 E5 B1] " + id + " " + report.Summary + "\n" + report.Text);
                yield return WaitFor(() => !src.Busy, 10, "tahta oturmadı");
                Rev6Ek4RaidScenes.Present(src, card);
                yield return Frames(3);
                bool hover = false;
                switch (card)
                {
                    case "R01":
                    {
                        // Tahta notu SONRAKİ ile, ardından açılan ilk kez notları (BÖLGE OLAYI, MAKİNE UYANIYOR) ANLADIM ile kapanır
                        yield return AckRaidNotes(tutor, "raidIntent", null);
                        // Ek5-D6: niyet adımının karesini ve ÜSTÜNE GEL sekmesini tahta çizer; masanın işaretçisi gizli
                        yield return WaitOrNote(() => src.Board.GuideTabBounds != null && !tutor.Pointer.Visible, 4, "tahtanın rehber sekmesi gelmedi ya da masanın işaretçisi açık kaldı");
                        // Ek5-A8b (§3.9): robotun üstüne gelinmiş (sağ altta robot incelemesi); rehber karesi F4 aynı kare
                        src.Hover(new Vector2Int(5, 4));
                        hover = true;
                        yield return Wait(0.6f);
                        Cur.Note($"{id}: adım {tutor.CurrentStepId} ({PlanningTutorialFlow.IndexOf(tutor.CurrentStepId) + 1}/{PlanningTutorialFlow.Steps.Length}), rehber sekmesi {src.Board.GuideTabBounds?.ToString() ?? "yok"}, işaretçi {(tutor.Pointer.Visible ? "açık" : "gizli")}, üstüne gelme F4");
                        break;
                    }
                    case "R02":
                        // Ek5-A8b (§3.9): Agnes E7 seçili, F5'in üstünde (yol E7 → E6 → E5 → F5)
                        Pick(src, 'T');
                        src.Hover(new Vector2Int(5, 3));
                        hover = true;
                        yield return Wait(0.6f);
                        break;
                    case "R03":
                        // Ek5-A8b (§3.9): Walter E5 seçili, EMP kurulu, robotun (F4) üstünde
                        Pick(src, 'E');
                        src.Arm();
                        src.Hover(new Vector2Int(5, 4));
                        hover = true;
                        yield return Wait(0.6f);
                        // Ek5-D7a, D7b: fikstürün verisinden sıcak parantez F4, köşe parantezi G6 (oyunun EMP'si düz hatta atar, ikisi de hedefi
                        // değil) ve robotun iptal görünen niyeti (okunda çarpı, E4'te targetX)
                        yield return Rev6Ek4RaidScenes.Moment(src, card);
                        yield return Frames(2);
                        break;
                    case "R04":
                        // Ek5-D7a: kare dron #2'nin Walter'ı vurduğu an; yükleyici evreyi oynatır ve o anda zamanı durdurur (kareden sonra ve
                        // finally'de geri döner). Saha günlüğü evrede kendiliğinden açıktır (Ek5-E9)
                        scale0 = Time.timeScale;
                        yield return Rev6Ek4RaidScenes.Moment(src, card);
                        yield return Wait(0.9f);
                        Cur.Note(id + ": kare dron #2'nin darbesinde, günlük " + (src.Current?.FieldLog is RaidFieldLogModel log ? string.Join(" / ", log.Lines.Select(l => l.Text)) : "kapalı") + ", etiketler " + string.Join(" ", src.Board.VisibleLabels.Select(l => l.name + "#" + l.unit)));
                        break;
                    case "R05":
                        // Ek5-A8b (§3.9): tur 3, telsiz istasyonu G7'nin üstünde (hoverObj). Ek5-D1a: Alt basılı, bütün sıra kutuları (states7.js
                        // orderBtn 'held'). Tuş yerine SIRA'nın basılı tutuşu (aynı kural, aynı yol); kare çekilene dek sürer
                        src.Hover(new Vector2Int(6, 1));
                        hover = true;
                        orders = Any<RaidHudView>() ?? throw new InvalidOperationException("baskın HUD'u yok");
                        orders.HoldOrders(true);
                        yield return WaitFor(() => src.LabelFocus.ShowAllOrders && src.Board != null && src.Board.LabelFocus.ShowAllOrders, 2,
                            "Alt (bütün sıra kutuları) tahtaya ulaşmadı");
                        yield return Wait(0.6f);
                        Cur.Note(id + ": G7 üstünde, Alt basılı (bütün sıra kutuları)");
                        break;
                    case "R06":
                    {
                        // Ek5-A8b (§3.9): Walter D3 seçili ve yüklü; sağ altta rehberin YÜK ilk kez notu (firstCarrier); ondan öncelikli
                        // notlar ANLADIM ile kapanır
                        Pick(src, 'E');
                        yield return AckRaidNotes(tutor, null, "firstCarrier");
                        // Ek5-E11: olay şeridi ("4 MAKİNE UYANDI")
                        yield return Rev6Ek4RaidScenes.Moment(src, card);
                        yield return Wait(0.4f);
                        break;
                    }
                    case "R07":
                        // Ek5-A8b (§3.9): Walter E5 seçili ve yüklü, E6'nın üstünde (yol E5 → E6); rehber notu yok (Ek 4'ün R07 notu R06'ya geçti)
                        Pick(src, 'E');
                        src.Hover(new Vector2Int(4, 2));
                        hover = true;
                        yield return Wait(0.6f);
                        break;
                    case "R08":
                        // Ek5-A8b (§3.9): Quinn B5 seçili, emrin onayı açık (EMRİ İLET onayın içinde)
                        Pick(src, 'A');
                        src.EndTurn();
                        yield return Rev6Ek4RaidScenes.Moment(src, card);
                        yield return Wait(0.5f);
                        break;
                    case "R09":
                        yield return Rev6Ek4RaidScenes.ExitAtTheDoor(src);
                        yield return Wait(1.3f);
                        break;
                    case "R10":
                        // Ek5-A8b (§3.9): yeni gelen robotun (H4) üstünde: "yeni geldi · G4'e vurur"
                        src.Hover(new Vector2Int(7, 4));
                        hover = true;
                        yield return Wait(0.6f);
                        break;
                    default:
                        yield return Wait(0.8f);
                        break;
                }
                WriteTexts(id);
                if (hover) Capture(id, keepHover: true);
                else Capture(id);
                if (scale0 >= 0f) { Time.timeScale = scale0; scale0 = -1f; }
                if (orders != null) { orders.HoldOrders(false); orders = null; }
                if (card == "R04") yield return WaitOrNote(() => !src.Busy && !src.Executing, 25, "makine evresi bitmedi");
                if (card == "R08") src.Cancel();
            }
            finally
            {
                // Rehber durur (Stop tercih yazmaz); sıradaki adım taze sahne yükler
                if (tutor != null) try { Call(tutor, "Stop"); } catch (Exception) { }
                if (scale0 >= 0f) Time.timeScale = scale0;
                if (orders != null) orders.HoldOrders(false);
                needReload = true;
            }
        }

        /// <summary>
        /// K5a'da baskın (DEFECTS §5.2): oyuncunun gördüğü kare dalışın sonudur (HAT AÇILIYOR, <c>CrtState.Establishing</c>); baskın sahnesi açıkken oda kökü gizlidir.
        /// Simülasyon baskını kurar, sahne yüklenmez (K4c deseni). <c>C3_canli</c>: Live durumunun yazıları aynı ekrana bağlanır (yalnız ekran yazıları ölçülür; sunum, kayda girmez).
        /// </summary>
        static IEnumerator C3()
        {
            yield return Fresh();
            var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
            var r = Sim.StartLiberationRaid(next.Id);
            if (!r.Ok) throw new InvalidOperationException("baskın: " + r.Msg);
            Sim.DrainEvents();
            yield return ToPose(SiginakPose.Crt);
            yield return Wait(0.6f);
            Capture("C3");
            var screen = Get<CrtScreen>(Any<SiginakCrt>(), "screen");
            if (screen == null) throw new InvalidOperationException("CrtScreen yok");
            screen.Bind(CrtViewBuilder.Screen(Sim, true));
            yield return Frames(3);
            Capture("C3_canli", true, t => t.transform.IsChildOf(screen.transform));
            needReload = true;
        }

        static IEnumerator RaidPanel(string id, string panel)
        {
            yield return EnsureRaid();
            Src.Panel(panel);
            yield return Wait(0.6f);
            Capture(id);
            Src.Panel(panel);
            yield return Wait(0.3f);
        }

        static IEnumerator Z7()
        {
            yield return EnsureRaid();
            Src.Retreat();
            yield return Wait(0.4f);
            Capture("Z7");
            Src.Cancel();
            yield return Wait(0.3f);
        }

        static IEnumerator Z9()
        {
            yield return EnsureRaid();
            var src = Src;
            var enemy = src.State.Units.FirstOrDefault(u => u.Side != 'p' && Baskin.OnBoard(u));
            var hover = enemy != null ? new Vector2Int(enemy.X, enemy.Y) : Vector2Int.zero;
            src.Hover(hover);
            yield return Wait(0.5f);
            Capture("Z9", keepHover: true);
            src.ClearHover();
            yield return Wait(0.2f);
        }

        static IEnumerator Z2()
        {
            yield return EnsureRaid();
            var src = Src;
            src.EndTurn();
            yield return Wait(0.3f);
            src.EndTurn();
            yield return Wait(1.1f);
            Capture("Z2");
            yield return WaitFor(() => !src.Busy && !src.Executing, 25, "makine evresi bitmedi");
            yield return Wait(0.4f);
        }

        /// <summary>Olay (A9 tohum 731 deseni; olay kimliği Baskin.RegionEvents'in ilki).</summary>
        static IEnumerator Z3()
        {
            yield return EnsureRaid();
            var p = new RaidParams
            {
                Seed = 731, Region = "eeu", RegionName = SampleMap.RegionName(Sim, "eeu"), MissionKind = "loot", Tier = 2, Compute = 3, RaidNumber = 2,
                Traits = new List<string> { "dar" }, Signature = "kilit", Event = Baskin.RegionEvents.Keys.First(),
                // Örnek tahta (Baskin.Create: elle çizilmiş haritalar; MapSeed haritayı seçmez). MapSeed yalnız bina kitini seçer: 0'da kit
                // varsayılana düşer (RaidKitText.KitFor). Z4 ve Z8 bu tahtayı sürdürür
                MapSeed = Rev3CaptureSet.Seed,
            };
            var src = Src;
            src.OpenForValidation(Baskin.Create(p));
            yield return Wait(0.8f);
            Pick(src, 'T');
            yield return Wait(0.5f);
            Capture("Z3");
        }

        static IEnumerator Z4()
        {
            yield return EnsureRaid();
            var src = Src;
            src.State.Turn = 8;
            Pick(src, 'T');
            yield return Wait(0.3f);
            src.Arm();
            yield return Wait(0.6f);
            Capture("Z4");
        }

        static IEnumerator Z8()
        {
            yield return EnsureRaid();
            var src = Src;
            var b = src.State.Clone();
            b.Escape = true;
            b.Turn = 8;
            foreach (var u in b.Units.Where(u => u.Side == 'p')) { u.Moved = true; u.Acted = true; }
            src.OpenForValidation(b);
            yield return Frames(2);
            src.EndTurn();
            yield return Wait(0.5f);
            Capture("Z8");
            src.Cancel();
            yield return Wait(0.3f);
        }

        /// <summary>
        /// Tesis baskınını sahnede kazanır (tek kip: sonuç kartı ancak son oda köprünün kendi oturumunda dosyalanınca gelir; evreyi "won"
        /// yazmak yetmez). Her odada makineler ve kopya dolapları kalkar; hedef odasında hedef kaldırılır, kaçış başlar (ikmalde yükü
        /// Teknisyen taşır); ayaktaki uzmanlar sırayla kapıya girer (köprünün EnterGate'i); tesisin girişinde son çıkan
        /// zinciri kapatır. Tahta yerel kopyadır; simülasyona yalnız oturumun raid_room'u yazar.
        /// </summary>
        static IEnumerator WinChain(LiveRaidDataSource src)
        {
            for (int guard = 0; guard < 8 && !(src.Current?.Finished ?? false); guard++)
            {
                yield return WaitFor(() => !src.Busy && !src.Executing, 10, "baskın boşalmadı");
                var B = src.State;
                if (B?.Room == null) throw new InvalidOperationException("tesis odası yok");
                foreach (var e in B.Units.Where(u => u.Side == 'e' && !u.Dead)) { e.Dead = true; e.Intent = null; }
                B.Spawns.Clear();
                B.SpawnPerTurn = 0;
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                        if (Baskin.CellAt(B, x, y).O?.K == "spawner") Baskin.CellAt(B, x, y).O = null;
                var standing = B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)).OrderBy(u => u.Slot).ToList();
                if (standing.Count == 0) throw new InvalidOperationException("tahtada ayakta uzman yok: " + B.Room.Id);
                if (!B.Escape)
                {
                    foreach (var t in Baskin.TargetsLeft(B)) Baskin.CellAt(B, t.X, t.Y).O = null;
                    if (Baskin.IsLoot(B)) B.Carrier = (standing.FirstOrDefault(u => u.Type == "tek") ?? standing[0]).Id;
                    B.Escape = true;
                }
                foreach (var u in standing)
                {
                    var gate = Baskin.GateTiles(B).Where(g => { var o = Baskin.UnitAt(B, g.X, g.Y); return o == null || o == u; }).ToList();
                    if (gate.Count == 0) throw new InvalidOperationException("boş kapı karesi yok: " + B.Room.Id);
                    u.X = gate[0].X;
                    u.Y = gate[0].Y;
                    src.ClearHover();
                    src.Select(Baskin.UnitKey(src.State, u));
                    src.EnterGate();
                    if (!u.Out) throw new InvalidOperationException("kapıya girilemedi: " + u.Type + " · " + B.Room.Id);
                    yield return WaitFor(() => !src.Busy && !src.Executing, 10, "kapıya giriş bitmedi");
                }
            }
            if (!(src.Current?.Finished ?? false)) throw new InvalidOperationException("sonuç kartı gelmedi");
        }

        static IEnumerator ReturnFromRaid(RaidDataSource src)
        {
            src.Continue();
            yield return WaitFor(() => !RaidOpen, 10, "baskın kapanmadı");
            yield return Wait(2.6f);
        }

        static IEnumerator Z10()
        {
            yield return OpenRaid();
            var src = Src;
            yield return WinChain(src);
            yield return Wait(1.3f);
            Capture("Z10");
            yield return ReturnFromRaid(src);
        }

        /// <summary>
        /// O1 (OP'nin Rev3 karesi): Z10'un kazanç dönüşünün operasyon raporu. Ek 4 · E3 adım 0a (K1): kendine yeter; rapor açık değilse Z10'un
        /// gövdesi kare almadan koşar (aynı işte Z10 koştuysa rapor zaten açıktır, ikinci baskın yapılmaz). Rapor oturunca çekilir (K2):
        /// bloklar sırayla belirir (0,35 + 3 × 0,12 s), eski 0,5 s'lik bekleme BÖLGE'yi yarım, YZ'yi hiç çizmiyordu.
        /// </summary>
        static IEnumerator O1()
        {
            var op = Any<SiginakOperation>();
            if (needReload || op == null || !op.ReportOpen)
            {
                Cur.Note("O1: rapor açık değil, Z10'un gövdesi kare almadan koşar");
                yield return OpenRaid();
                var src = Src;
                yield return WinChain(src);
                yield return Wait(1.3f);   // Z10'un kareden önceki beklemesi: sonuç kartı oturmadan DEVAM baskını kapatmıyor
                yield return ReturnFromRaid(src);
                op = Any<SiginakOperation>();
            }
            yield return ReportSettled(op, "O1");
            Capture("O1");
            WritePapers("O1", ReportPaper(op));
            needReload = true;
        }

        /// <summary>Operasyon raporu açık ve oturmuş (<see cref="OperationReportView.Settled"/>) + 0,1 s.</summary>
        static IEnumerator ReportSettled(SiginakOperation op, string id)
        {
            if (op == null) throw new InvalidOperationException("SiginakOperation yok");
            yield return WaitFor(() => op.ReportOpen, 6, "operasyon raporu açılmadı");
            var report = Get<OperationReportView>(op, "report");
            if (report == null) throw new InvalidOperationException("OperationReportView yok");
            float from = Time.realtimeSinceStartup;
            yield return WaitFor(() => report.Settled, 4, "operasyon raporu oturmadı");
            yield return Wait(0.1f);
            Cur.Note($"{id}: rapor {Time.realtimeSinceStartup - from + 0.1f:0.00} s'de oturdu");
        }

        /// <summary>Operasyon raporunun kâğıdı (<c>op_rapor</c>: <c>Sheet</c>).</summary>
        static (string, Vector2[]) ReportPaper(SiginakOperation op)
        {
            var report = Get<OperationReportView>(op, "report");
            if (report == null || report.Sheet == null) throw new InvalidOperationException("operasyon raporunun kâğıdı yok");
            return ("op_rapor", ScreenCorners(report.Sheet));
        }

        /// <summary>
        /// O1t (Ek 4 · E3 adım 0b, K9; OP kartı): OP'nin verisi gerçek komutlarla. Birinci baskın kazanılır (kayıtla), vardiya kapanır
        /// (ekip <c>Busy</c> biter); ayrı simülasyonda kurulup KAYITTAN DEVAM ile açılır. İkinci sektöre baskın canlı oyunda simülasyona
        /// doğrudan (K4c kalıbı; baskın sahnesi yüklenmez) <c>RaidChainFixture.Resolve(Win, Returns, Returns, Rescued)</c>; olaylar boşaltılır,
        /// rapor açılır ve oturunca çekilir. O1 olduğu gibi kalır. Denetim: üç kişi satırı, biri yaralı.
        /// </summary>
        static IEnumerator O1t()
        {
            NotePrefs("O1t");
            var sim = AdmissionFixtures.NewSimulation(Seed);
            var first = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            var r = sim.StartLiberationRaid(first.Id);
            if (!r.Ok) throw new InvalidOperationException("O1t baskın 1: " + r.Msg);
            RaidChainFixture.Win(sim);
            if (!sim.PrintShift().Ok || !sim.FileShift(sim.Board.ReceiptId).Ok) throw new InvalidOperationException("O1t: vardiya kapanmadı");
            Cur.Note("O1t: " + first.Id + " kazanıldı, vardiya kapandı (gün " + sim.S.Day + ")");
            yield return ContinueFrom(sim);
            var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
            var started = Sim.StartLiberationRaid(next.Id);
            if (!started.Ok) throw new InvalidOperationException("O1t baskın 2: " + started.Msg);
            RaidChainFixture.Resolve(Sim, RaidChainFixture.End.Win, RaidChainFixture.Returns, RaidChainFixture.Returns, RaidChainFixture.Rescued);
            Sim.DrainEvents();
            RaiseChanged();
            needReload = true;
            var op = Any<SiginakOperation>();
            yield return ReportSettled(op, "O1t");
            var log = Sim.S.RaidLog[Sim.S.RaidLog.Count - 1];
            var outcomes = log.LiberationReward?.Squad ?? new List<SquadOutcome>();
            int squad = outcomes.Count, rescued = outcomes.Count(o => o.Down && !o.Dead);
            // Ek 4 · E3 adım 0 düzeltmesi (plan 0b'nin denetimi): üç kişi satırı, biri yaralı ve onun satırı iki satır (sonuç + CAN satırı)
            var people = Get<OperationReportView.PersonSlot[]>(Get<OperationReportView>(op, "report"), "people") ?? new OperationReportView.PersonSlot[0];
            int shown = people.Count(s => s != null && s.root != null && s.root.gameObject.activeSelf);
            int hurtAt = outcomes.FindIndex(o => o.Down && !o.Dead);
            var hurtSlot = hurtAt >= 0 && hurtAt < people.Length ? people[hurtAt] : null;
            bool twoLines = hurtSlot != null && hurtSlot.injury != null && hurtSlot.injury.gameObject.activeSelf && !string.IsNullOrEmpty(hurtSlot.injury.text);
            if (squad != 3 || shown != 3 || rescued != 1 || !twoLines)
                throw new InvalidOperationException($"O1t: kadro {squad}, satır {shown}, yaralı {rescued}, yaralının ikinci satırı {(twoLines ? "var" : "yok")} (3 · 3 · 1 · var bekleniyordu)");
            Cur.Note($"O1t: {next.Id} · kadro satırı {shown} · yaralı {hurtSlot.name.text} iki satır ({hurtSlot.outcome.text} / {hurtSlot.injury.text})");
            yield return RoomSteady("O1t");
            Capture("O1t");
            WritePapers("O1t", ReportPaper(op));
        }

        static IEnumerator Z11()
        {
            yield return OpenRaid();
            var src = Src;
            src.EndTurn();
            yield return Wait(0.3f);
            src.EndTurn();
            yield return Wait(0.5f);
            yield return WaitFor(() => !src.Busy && !src.Executing, 25, "makine evresi bitmedi");
            src.Retreat();
            yield return Wait(0.2f);
            src.Retreat();
            yield return Wait(1.3f);
            Capture("Z11");
            yield return ReturnFromRaid(src);
        }

        /// <summary>O2: Z11'in geri çekilme dönüşünün raporu; O1 gibi kendine yeter (Z11'in gövdesi kare almadan) ve oturunca çekilir (E3 0a).</summary>
        static IEnumerator O2()
        {
            var op = Any<SiginakOperation>();
            if (needReload || op == null || !op.ReportOpen)
            {
                Cur.Note("O2: rapor açık değil, Z11'in gövdesi kare almadan koşar");
                yield return OpenRaid();
                var src = Src;
                src.EndTurn();
                yield return Wait(0.3f);
                src.EndTurn();
                yield return Wait(0.5f);
                yield return WaitFor(() => !src.Busy && !src.Executing, 25, "makine evresi bitmedi");
                src.Retreat();
                yield return Wait(0.2f);
                src.Retreat();
                yield return Wait(1.3f);
                yield return ReturnFromRaid(src);
                op = Any<SiginakOperation>();
            }
            yield return ReportSettled(op, "O2");
            Capture("O2");
            needReload = true;
        }

        // ---------------------------------------------------------------- K4b: dolu pano (10 kişi + 32 eşya + 4 fiş; Aşama 3'ün sunum fikstürü)

        static void RenderMax()
        {
            var src = Board.Last;
            if (src == null) throw new InvalidOperationException("pano anlık görüntüsü yok");
            var s = new BoardSnapshot
            {
                English = src.English, Header = src.Header, Editable = true, EntryLine = src.EntryLine, HurdaLine = src.HurdaLine,
                HurdaPlateLine = src.HurdaPlateLine, Folder = src.Folder, FolderCoverLine = src.FolderCoverLine,
                SelectedId = src.SelectedId, Words = src.Words,
            };
            foreach (var p in src.People) s.People.Add(p);
            foreach (var kv in src.PocketOccupant) s.PocketOccupant[kv.Key] = kv.Value;
            // KARAKTER GELİŞTİRME kâğıtları kaynağın verisiyle
            for (int i = 0; i < s.Development.Length && i < src.Development.Length; i++) s.Development[i] = src.Development[i];
            foreach (var id in src.DeckOrder) s.DeckOrder.Add(id);
            var template = src.People.First();
            string[] names = { "Rauf", "Melek", "Tarık", "Ebru" };
            for (int i = 0, extra = 10 - s.People.Count; i < extra; i++)
            {
                var p = new PersonCardData
                {
                    Id = "fx" + i, Name = names[i % names.Length], Job = template.Job, PortraitKey = src.People[(i + 3) % src.People.Count].PortraitKey, JobId = "rest",
                    Strip = template.Strip, StripTone = template.StripTone, HoverTitle = names[i % names.Length], HoverLine = template.HoverLine,
                };
                Array.Copy(template.MasteryLetters, p.MasteryLetters, 7);
                Array.Copy(template.MasteryTiers, p.MasteryTiers, 7);
                Array.Copy(template.StatLabels, p.StatLabels, 3);
                Array.Copy(template.StatValues, p.StatValues, 3);
                p.IsNew = i == 0;   // Rev6 3.23: destenin ilk ek kartı YENİ etiketiyle (kabul edildiği vardiya)
                s.People.Add(p);
                s.DeckOrder.Add(p.Id);
            }
            var pocketed = s.PocketOccupant.Values.ToList();
            if (pocketed.Count >= 4)
            {
                // Rev6 3.23 (C-kisi): yaralı amber bant "kapanışta +n can"; tecrit ve kısıt koyu bant + damga; yatış kahve bant (S22: kırmızı yok)
                s.Person(pocketed[0]).Injured = true; s.Person(pocketed[0]).Hurt = true;
                s.Person(pocketed[0]).StripTone = StripTone.Hurt; s.Person(pocketed[0]).Strip = Loc.F("kapanışta +{0} can", 1);
                s.Person(pocketed[1]).Isolated = true; s.Person(pocketed[1]).StripTone = StripTone.Ink;
                s.Person(pocketed[2]).Restricted = true; s.Person(pocketed[2]).StripTone = StripTone.Ink;
                s.Person(pocketed[3]).Bedridden = true; s.Person(pocketed[3]).StripTone = StripTone.Bed;
            }
            var proto = src.Items.GroupBy(i => i.Kind).ToDictionary(g => g.Key, g => g.First());
            string[] kinds = { "kit_tek", "armor", "emp_cell" };
            ItemSlotKind[] slots = { ItemSlotKind.Kit, ItemSlotKind.Armor, ItemSlotKind.Aid };
            int n = 0;
            foreach (var p in s.People)
                for (int k = 0; k < 3 && n < 30; k++, n++)
                {
                    string kind = kinds[k];
                    s.Items.Add(new ItemCardData
                    {
                        Id = "fxi" + n, Kind = kind, Name = PlanningBoardData.EquipmentName(kind),
                        Slot = slots[k], OwnerId = p.Id,
                        UseLine = proto.TryGetValue(kind, out var pr) ? pr.UseLine : "", HoverTitle = PlanningBoardData.EquipmentName(kind), HoverLine = "",
                    });
                }
            for (int k = 0; k < BoardLayout.KitKinds.Length; k++)
            {
                var kit = new KitStackData { Kind = BoardLayout.KitKinds[k] };
                if (k < 2)
                {
                    string id = "fxs" + k, kind = BoardLayout.KitKinds[k];
                    s.Items.Add(new ItemCardData { Id = id, Kind = kind, Name = PlanningBoardData.EquipmentName(kind), Slot = ItemSlotKind.Kit, UseLine = "", HoverTitle = PlanningBoardData.EquipmentName(kind), HoverLine = "" });
                    kit.Count = 1; kit.TopIds.Add(id); kit.CountText = "×1";
                }
                else { kit.Count = 0; kit.CountText = "×0"; }
                s.Kits[k] = kit;
            }
            for (int m = 0; m < 4; m++) s.Materials[m] = src.Materials[m];
            for (int i = 0; i < 4; i++)
            {
                string kind = BoardLayout.MaterialKinds[i];
                s.Chips.Add(new ChipData { Id = "chip:" + kind + ":0", Kind = kind, Name = src.Materials[i].Name, Index = 0 });
            }
            Board.Render(s, false);
        }
    }
}
