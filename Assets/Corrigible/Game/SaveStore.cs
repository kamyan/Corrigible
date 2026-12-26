using System;
using System.Collections.Generic;
using System.IO;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Game
{
    /// <summary>
    /// Kayıt dosyası (<c>persistentDataPath/liberation_savegame.json</c>): yazma, okuma, silme. <see cref="GameController"/>
    /// ve menü sahnesi (vardiya kartının özeti) aynı dosyayı buradan okur. Bu sürümün biçiminde olmayan ya da hiç oynanmamış
    /// kayıt yok sayılır.
    /// </summary>
    public static class SaveStore
    {
        /// <summary>Editör doğrulaması ayrı bir klasör kullanır; oyuncunun gerçek kaydı testte değiştirilmez.</summary>
        public static string StorageDirectory
        {
            get
            {
#if UNITY_EDITOR
                string test = UnityEditor.SessionState.GetString("Corrigible.TestStorage", "");
                if (!string.IsNullOrEmpty(test)) return test;
#endif
                return Application.persistentDataPath;
            }
        }
        public static string SavePath => Path.Combine(StorageDirectory, "liberation_savegame.json");

        /// <summary>Kaydın yanındaki sunum dosyaları (masa notları ve pano yerleşimi); harekâtı tohumundan tanırlar.</summary>
        public const string DeskNotesName = "liberation_desk.json", BoardLayoutName = "planning_board_layout.json";

        /// <summary>Tohumun iki dosyadaki alan adı (kayıt ve masa notları "seed", pano yerleşimi "Seed").</summary>
        [Serializable]
        sealed class SeedOnly { public uint seed, Seed; }

        /// <summary>
        /// Diskteki kaydın ve yanındaki sunum dosyalarının tohumları. Bu dosyalar harekât bitince silinmez: aynı tohumu alan yeni harekât
        /// eskisinin teleks satırlarını, fişlerini ve pano yerleşimini devralırdı (<see cref="GameController.NewGame"/> bu tohumları atlar).
        /// </summary>
        public static HashSet<uint> SeedsOnDisk()
        {
            var seeds = new HashSet<uint>();
            foreach (string path in new[] { SavePath, Path.Combine(StorageDirectory, DeskNotesName), Path.Combine(StorageDirectory, BoardLayoutName) })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var s = JsonUtility.FromJson<SeedOnly>(File.ReadAllText(path));
                    if (s != null) seeds.Add(s.seed != 0 ? s.seed : s.Seed);
                }
                // Okunamayan dosyayı sahibi de okuyamaz: tohumu karışmaz
                catch (Exception) { }
            }
            return seeds;
        }

        /// <summary>
        /// KOS aşama 7'de silinen eski kabul komutları. Olaylar açıkken hiç kaydedilmezlerdi; olaylar kapalı oynanmış bir sürüm 17
        /// geliştirme kaydında bulunabilirler ve <see cref="Replay"/> onları artık tanımaz (kayıt başka oyuna dönerdi). Böyle kayıt
        /// yüklenmez; yeni oyun yazılırken arşivlenir. Kural değil, yükleme süzgeci (sürüm değişmez).
        /// </summary>
        static readonly string[] RetiredCommandKinds = { "inspectApplicant", "decideApplicant", "reviewResident", "restrictResident", "dismissResident" };

        /// <summary>Oyundan kalkan tarifler (EMP hücresi, 25 Aralık 2026): bunun iş emrini taşıyan kayıt yeniden oynatılınca başka oyuna dönerdi.</summary>
        static readonly string[] RetiredRecipes = { "emp_cell" };

        /// <summary>Kayıt silinen bir komut (aşama 7'nin kabul komutları) ya da kalkan bir tarifin iş emrini taşıyor mu.</summary>
        public static bool HasRetiredCommand(GameRecord rec)
        {
            if (rec?.commands == null) return false;
            foreach (var c in rec.commands)
                if (c != null && (Array.IndexOf(RetiredCommandKinds, c.kind) >= 0 || c.kind == "board_queue" && Array.IndexOf(RetiredRecipes, c.a) >= 0)) return true;
            return false;
        }

        public static void Write(GameRecord record)
        {
            try
            {
                Directory.CreateDirectory(StorageDirectory);
                if (File.Exists(SavePath))
                {
                    string json = File.ReadAllText(SavePath);
                    GameRecord previous = null;
                    // Bozuk JSON yeni oyunun kaydını engellemez; özgün dosya yine de arşivlenir.
                    try { previous = JsonUtility.FromJson<GameRecord>(json); }
                    catch (ArgumentException) { }
                    if (previous == null || previous.version <= 0)
                        ArchivePrevious(json, ".unreadable.backup");
                    else if (previous.version != record.version)
                        ArchivePrevious(json, ".v" + previous.version + ".backup");
                    else if (HasRetiredCommand(previous))
                        ArchivePrevious(json, ".retired.backup");
                    // Aynı sürümde haritanın parmak izi tutmayan kayıt (üretici ya da tabloları değişmiş) yüklenmez; üstüne yazılmadan saklanır
                    else if (!Replay.MapMatches(previous))
                        ArchivePrevious(json, ".map.backup");
                }
                string pending = SavePath + ".writing";
                File.WriteAllText(pending, JsonUtility.ToJson(record));
                if (File.Exists(SavePath)) File.Replace(pending, SavePath, null);
                else File.Move(pending, SavePath);
            }
            catch (Exception e) { Debug.LogWarning($"Oyun kaydedilemedi: {e.Message}"); }
        }

        static void ArchivePrevious(string json, string suffix)
        {
            string archive = SavePath + suffix;
            int number = 1;
            // Önceki bir arşivin üstüne yazılmaz; farklı eski kayıtlar ayrı korunur.
            while (File.Exists(archive))
            {
                if (File.ReadAllText(archive) == json) return;
                archive = SavePath + suffix + "." + number++;
            }
            File.Copy(SavePath, archive);
        }

        /// <summary>Kayıttaki oyun (geri yüklemeden), yoksa ya da okunamıyorsa null.</summary>
        public static GameRecord Load()
        {
            try
            {
                if (!File.Exists(SavePath)) return null;
                string json = File.ReadAllText(SavePath);
                var rec = JsonUtility.FromJson<GameRecord>(json);
                // Eski biçimdeki (kriz oyunu dönemi) kayıtlar yeniden oynatılamaz
                if (rec == null || rec.balance == null || rec.commands == null || rec.version != GameRecord.CurrentVersion) return null;
                // Sürüm 16'nın sığınak olaylarından önceki geliştirme kayıtları: JsonUtility eksik alanı C# varsayılanıyla (olaylar
                // açık) doldurur ve kayıt başka kuralla yeniden oynanır. Alan adı dosyada yoksa kayıt bu biçimden değildir.
                if (json.IndexOf("\"shelterEventsEnabled\"", StringComparison.Ordinal) < 0) return null;
                // Aşama 7'de silinen eski kabul komutlarını taşıyan kayıt bu komutlar olmadan başka oyuna döner
                if (HasRetiredCommand(rec)) return null;
                // Harita kayda yazılmaz, tohum ve dengeden yeniden üretilir: parmak izi tutmayan kayıt (üretici değişmiş ya da iz
                // eksik) başka haritada yeniden oynanırdı. Sürüm uyuşmazlığıyla aynı yol.
                if (!Replay.MapMatches(rec)) return null;
                // JsonUtility null listeyi boş listeye dönüştürebilir. Kartlı oyunda devirsiz geçmiş gün geçerli değildir.
                if (rec.balance.planningBoardEnabled && rec.day > 0 && rec.commands.Count == 0) return null;
                return rec.day > 0 || rec.commands.Count > 0 ? rec : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Kayıt okunamadı: {e.Message}");
                return null;
            }
        }

        public static void Delete()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); }
            catch (Exception e) { Debug.LogWarning($"Kayıt silinemedi: {e.Message}"); }
        }
    }
}
