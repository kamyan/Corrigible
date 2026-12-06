using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Corrigible.Desk
{
    public enum TelexKind { Info, Done, Failed, Alarm }

    /// <summary>
    /// Satırın türü (Rev6 S27): alt teleks şeridinde kodun yanında kendi renginde yazılan etiket (tokens › colors.telexKind.*).
    /// Kâğıda basılmaz. None: etiketsiz (hat açılışı, dil).
    /// </summary>
    public enum TelexTag { None, Devir, Belge, Karar, Kapi, Olay, Rapor, Harekat }

    /// <summary>
    /// Teleks satırı: kod “VVV/NN” (vardiya / o vardiyanın satır sayacı), durum, ileti; tür etiketi ve YZ/tehdit bayrağı (Rev6 S27:
    /// kırmızı yalnız YZ ve tehdit). Metinler gösterime hazır.
    /// </summary>
    [Serializable]
    public struct TelexLine
    {
        public string code, status, message;
        public TelexKind kind;
        public TelexTag tag;
        public bool ai;
    }

    /// <summary>
    /// Bütün geri bildirimin tek kapısı (PROMPT §4 TelexFeed): “Emir uygulandı” / “Yapılamadı” ve dizilerin satırları
    /// buradan geçer. Satır masadaki teleks kâğıdına basılır ve ekranın altındaki kalıcı teleks şeridine (Rev6 Aşama 3; bütün
    /// pozlarda son satır) yazılır. Son 30 satır tutulur (yan kayıt dosyasına yazılır). Teleks kâğıdı ve devir fişi aynı silindirden çıkar
    /// (tek kâğıt akışı, <see cref="Teleprinter"/>): yeni satırda o anki kâğıt düşer, yenisi alttan yazılarak çıkar; devirde önce
    /// teleks satırı biter (<see cref="Typing"/>), sonra teleks kâğıdı düşer ve fiş aynı yerden basılır. Fiş silindirdeyken
    /// (<see cref="PlatenBusy"/>) satırlar kâğıda basılmaz; şeride her satır gibi düşer (Rev6 Aşama 3: alt şerit bütün satırları gösterir).
    /// </summary>
    public sealed class TelexFeed : MonoBehaviour
    {
        [SerializeField] Teleprinter printer;
        [SerializeField] TelexStrip strip;
        [SerializeField] Camera view;
        [SerializeField, Min(1)] int keep = 30;

        readonly List<TelexLine> lines = new List<TelexLine>();
        int shift = -1, counter;

        public IReadOnlyList<TelexLine> Lines => lines;
        public event Action<TelexLine> Posted;

        public void Configure(Teleprinter teleprinter, TelexStrip overlayStrip, Camera camera) { printer = teleprinter; strip = overlayStrip; view = camera; }

        /// <summary>
        /// Yeni satır; kodu vardiyaya göre sayar. <paramref name="header"/>: hat açılış satırı “VVV/00” (sayaç ilerlemez;
        /// K7 açılışı “001/00 KYGA-07 HAT AÇIK”). <paramref name="typeSeconds"/> &gt; 0: satırın tamamı o sürede basılır
        /// (Revizyon 3 · R19b2 “VARDİYA DEVREDİLDİ” 1,2 s); değilse harf başına <c>motion.telexCharS</c>.
        /// </summary>
        public TelexLine Post(int shiftNumber, string status, string message, TelexKind kind, bool header = false, float typeSeconds = -1,
            TelexTag tag = TelexTag.None, bool ai = false)
        {
            if (shiftNumber != shift || header) { shift = shiftNumber; counter = 0; }
            if (!header) counter++;
            var line = new TelexLine
            {
                code = shiftNumber.ToString("000", CultureInfo.InvariantCulture) + "/" + counter.ToString("00", CultureInfo.InvariantCulture),
                status = status, message = message ?? "", kind = kind, tag = tag, ai = ai,
            };
            lines.Add(line);
            if (lines.Count > keep) lines.RemoveRange(0, lines.Count - keep);
            if (printer != null) printer.Show(lines, true, typeSeconds);
            // Rev6: her satır kalıcı şeride de yazılır (kâğıt okunur boyda olsa da)
            if (strip != null) strip.Show(line);
            Posted?.Invoke(line);
            return line;
        }

        /// <summary>Kayıttan devam: satırları animasyonsuz geri koyar, sayacı son koddan sürdürür.</summary>
        public void Restore(IEnumerable<TelexLine> saved)
        {
            lines.Clear();
            if (saved != null) lines.AddRange(saved);
            if (lines.Count > keep) lines.RemoveRange(0, lines.Count - keep);
            shift = -1; counter = 0;
            if (strip != null)
            {
                if (lines.Count > 0) strip.Restore(lines[lines.Count - 1]);
                else strip.Clear();
            }
            if (lines.Count > 0)
            {
                var parts = lines[lines.Count - 1].code.Split('/');
                if (parts.Length == 2 && int.TryParse(parts[0], out var s) && int.TryParse(parts[1], out var n)) { shift = s; counter = n; }
            }
            if (printer != null) printer.Show(lines, false);
        }

        public void Clear() => Restore(null);

        /// <summary>
        /// Silindir devir fişinde mi (köprü yazar; <see cref="Teleprinter.PlatenBusy"/>): doluyken satırlar kâğıda basılmaz, o anki
        /// teleks kâğıdı düşer.
        /// </summary>
        public Func<bool> PlatenBusy
        {
            get => printer != null ? printer.PlatenBusy : null;
            set { if (printer != null) printer.PlatenBusy = value; }
        }

        /// <summary>Devir fişi beslenirken rulo da döner (yalnız sunum; <see cref="Teleprinter.RollBy"/>).</summary>
        public void RollPlaten(float degrees) { if (printer != null) printer.RollBy(degrees); }

        /// <summary>Daktilo yeni satırı basıyor (<see cref="Teleprinter.Typing"/>).</summary>
        public bool Typing => printer != null && printer.Typing;

        /// <summary>
        /// Fişin silindir durumunu hemen uygular (<see cref="Teleprinter.SyncPlaten"/>; köprü fişi geri yükledikten sonra çağırır).
        /// </summary>
        public void SyncPlaten(bool instant) { if (printer != null) printer.SyncPlaten(instant); }

        /// <summary>Teleks kâğıdı kadrajın içinde mi.</summary>
        public bool PrinterVisible => printer != null && view != null && printer.IsVisibleFrom(view);

        /// <summary>Kâğıttaki satırlar okunur boyda (≥ 14 px) mı; değilse satır şerit olarak da gösterilir.</summary>
        public bool PrinterReadable => printer != null && view != null && printer.IsReadableFrom(view, 14);
    }
}
