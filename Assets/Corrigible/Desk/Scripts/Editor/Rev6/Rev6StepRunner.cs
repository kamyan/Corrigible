using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 araçlarının adım koşucusu: uzun işi <c>EditorApplication.update</c> üstünde adım adım yürütür (eval'in ana iş parçacığı sınırı
    /// 5 sn; bkz. Docs/GELISTIRME.md). <see cref="Start"/> hemen döner; her güncellemede bir adım çalışır, durum dosyası her adımda yazılır,
    /// son satır <c>bitti</c> ile başlar. Atılan istisna adımı <c>FAIL</c> yapar, koşu sürer. <see cref="RunAll"/> aynı adımları tek seferde
    /// koşar (menüden ya da uzun zaman aşımlı eval'den). MonoBehaviour değildir (AGENTS 6).
    /// </summary>
    public sealed class Rev6StepRunner
    {
        public readonly string Name, StatusPath;
        readonly List<(string label, Func<string> body)> steps = new List<(string, Func<string>)>();
        readonly List<string> log = new List<string>();
        Func<string> finish;
        int index;
        bool running;

        public Rev6StepRunner(string name, string statusPath) { Name = name; StatusPath = statusPath; }

        public int Count => steps.Count;
        public int Done => index;
        public bool Running => running;

        /// <summary>Adım ekler; gövde kısa bir sonuç satırı döndürür.</summary>
        public Rev6StepRunner Add(string label, Func<string> body) { steps.Add((label, body)); return this; }

        /// <summary>Son adımdan sonra (başarısızlıkta da) çalışan iş; sonucu durum dosyasının son satırına yazılır.</summary>
        public Rev6StepRunner OnFinish(Func<string> body) { finish = body; return this; }

        /// <summary>Adım adım koşuyu başlatır ve hemen döner.</summary>
        public string Start()
        {
            if (running) return Name + ": koşu sürüyor";
            running = true;
            index = 0;
            Stopped = false;
            log.Clear();
            Write("başladı · " + steps.Count + " adım");
            EditorApplication.update += Tick;
            return Name + " başladı · " + steps.Count + " adım · durum: " + StatusPath;
        }

        /// <summary>Bütün adımları şimdi koşar (ana iş parçacığını adım sayısı kadar tutar).</summary>
        public string RunAll()
        {
            running = true;
            index = 0;
            Stopped = false;
            log.Clear();
            while (index < steps.Count) StepOnce();
            return Complete();
        }

        /// <summary>Koşu durduruldu mu (bitiş işi kısmi sonucu yazmamalı).</summary>
        public bool Stopped { get; private set; }

        /// <summary>Koşuyu durdurur; kalan adımlar atlanır, bitiş işi yine çalışır (Stopped true).</summary>
        public string Stop()
        {
            if (!running) return Name + ": koşu yok";
            Stopped = true;
            log.Add("durduruldu (" + index + "/" + steps.Count + ")");
            index = steps.Count;
            EditorApplication.update -= Tick;
            return Complete();
        }

        void Tick()
        {
            if (!running) { EditorApplication.update -= Tick; return; }
            if (index < steps.Count) { StepOnce(); return; }
            EditorApplication.update -= Tick;
            Complete();
        }

        void StepOnce()
        {
            var (label, body) = steps[index];
            string line;
            try { line = label + ": " + (body() ?? "tamam"); }
            catch (Exception e) { line = "FAIL " + label + ": " + e.GetType().Name + ": " + e.Message; }
            index++;
            log.Add(line);
            Write(index + "/" + steps.Count);
        }

        string Complete()
        {
            string result;
            try { result = finish != null ? finish() : "tamam"; }
            catch (Exception e) { result = "FAIL bitiş: " + e.GetType().Name + ": " + e.Message; }
            running = false;
            log.Add("bitti · " + result);
            Write(null);
            return result;
        }

        void Write(string head)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StatusPath) ?? ".");
                var lines = new List<string> { Name + (head != null ? " · " + head : "") };
                lines.AddRange(log);
                File.WriteAllLines(StatusPath, lines);
            }
            catch (IOException) { }
        }

        /// <summary>Durum dosyasının içeriği.</summary>
        public static string ReadStatus(string path) => File.Exists(path) ? File.ReadAllText(path) : "henüz koşu yok · " + path;
    }
}
