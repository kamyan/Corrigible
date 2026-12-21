using System;
using System.Collections.Generic;
using System.IO;
using Corrigible.Core;
using Corrigible.Game;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Rehberin kayda bağlı durumu (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md Ö-K4): <c>liberation_guide.json</c>, kaydın yanında. Adım
    /// kimliği ve dizini, rehberin bitip bitmediği, görülen İLK KEZ notları. Kayıt biçimi değişmez; dosya kayıttaki tohumla eşleşmezse yok
    /// sayılır. Harekâtın rehberli olup olmadığı kayıttadır (<see cref="Balance.guidedCampaign"/>), burada değil.
    /// <para>Yalnız rehber yazar ve yalnız açılış belgesi kapandıktan sonra (yeni harekâtın ilk komutu kaydı zaten yazmıştır): açılışta
    /// vazgeçilen yeni harekât eski harekâtın rehber dosyasını ezmez.</para>
    /// </summary>
    public static class GuideStore
    {
        [Serializable]
        public sealed class Progress
        {
            public uint seed;
            /// <summary>Baştaki adım adım rehber bitti ya da geçildi (İLK KEZ notları sürer).</summary>
            public bool done;
            /// <summary>Gösterilen adımın kimliği ve dizini (kimlik yoksa ya da tanınmıyorsa dizin; <c>PlanningTutorialFlow.ResumeIndex</c>).</summary>
            public string step;
            public int index;
            /// <summary>Görülen (ANLADIM ile kapatılan) İLK KEZ notlarının kimlikleri.</summary>
            public List<string> seen = new List<string>();
        }

        public const string FileName = "liberation_guide.json";
        static string FilePath => Path.Combine(SaveStore.StorageDirectory, FileName);

        /// <summary>Kayda ait rehber durumu; dosya yoksa, okunamıyorsa ya da başka bir harekâta aitse null.</summary>
        public static Progress Load(GameRecord record)
        {
            if (record == null) return null;
            try
            {
                if (!File.Exists(FilePath)) return null;
                var p = JsonUtility.FromJson<Progress>(File.ReadAllText(FilePath));
                if (p == null || p.seed != record.seed) return null;
                p.seen ??= new List<string>();
                p.seen.RemoveAll(string.IsNullOrEmpty);
                return p;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Rehber durumu okunamadı: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Görülen İLK KEZ notlarını dosyadakilerle birleştirip yazar (rehber bittikten sonra ve rehbersiz harekâtta; Ö-K10). Dosya yoksa
        /// ya da başka harekâtınsa yeni durum <paramref name="done"/> ile başlar.
        /// </summary>
        public static void MarkSeen(GameRecord record, IEnumerable<string> seen, bool done)
        {
            if (record == null || seen == null) return;
            var p = Load(record) ?? new Progress { done = done };
            var all = new List<string>(p.seen);
            foreach (var id in seen) if (!string.IsNullOrEmpty(id) && !all.Contains(id)) all.Add(id);
            p.seen = all;
            Save(record, p);
        }

        /// <summary>Durumu kaydın tohumuyla yazar (tek dosya: yeni harekâtın durumu eskisinin yerine geçer).</summary>
        public static void Save(GameRecord record, Progress progress)
        {
            if (record == null || progress == null) return;
            progress.seed = record.seed;
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(progress)); }
            catch (Exception e) { Debug.LogWarning("Rehber durumu yazılamadı: " + e.Message); }
        }
    }
}
