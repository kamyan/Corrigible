using System;
using System.Collections.Generic;

namespace Corrigible.Desk
{
    /// <summary>Operasyon raporunun SONUÇLAR satırının değer biçimi (Revizyon 2 · S7).</summary>
    public enum OperationTone
    {
        /// <summary>Düz mürekkep.</summary>
        Plain,
        /// <summary>Artı: yeşil.</summary>
        Good,
        /// <summary>±0 / değişmedi: gri.</summary>
        Neutral,
        /// <summary>Sektör geri alındı: mavi.</summary>
        Retaken,
        /// <summary>İşgal, eşik, düşen uzman: kırmızı.</summary>
        Alert,
    }

    /// <summary>SONUÇLAR satırı; <see cref="AlarmCells"/> &gt; 0 ise değerin solunda alarm ölçeği.</summary>
    [Serializable]
    public sealed class OperationRow
    {
        public string Label, Value;
        public OperationTone Tone;
        /// <summary>Alarm ölçeği (yalnız başarısız raporda): dolu hücre, toplam hücre, kırmızı bölgenin başladığı hücre (1 tabanlı).</summary>
        public int AlarmCells, AlarmSteps, AlarmHighFrom;
    }

    /// <summary>KAZANÇ gözü: 32 px yeşil sayı ve etiket (yalnız başarılı raporda).</summary>
    [Serializable]
    public sealed class OperationGain
    {
        public string Value, Label;
        public bool Zero;
    }

    /// <summary>Rev6 OP · blok satırı (KAZANÇ, BÖLGE, YZ): metin ve tonu (<see cref="OperationTone"/> renk kuralı).</summary>
    [Serializable]
    public sealed class OperationLine
    {
        public string Text;
        public OperationTone Tone;
    }

    /// <summary>Rev6 OP: üç bloktan biri (başlık ve 1–4 satır).</summary>
    [Serializable]
    public sealed class OperationBlock
    {
        public string Title;
        public List<OperationLine> Lines = new List<OperationLine>();
    }

    /// <summary>
    /// Rev6 OP · KİŞİLER satırı: rol harfi ve rengi (tema anahtarı), ad, sonuç ve tonu, amber yara alt satırı (S16, simülasyondan),
    /// deneyim, yeni unvan damgası ve kayıp (KAYBEDİLDİ damgası; sonuç boş).
    /// </summary>
    [Serializable]
    public sealed class OperationPerson
    {
        public string PersonId, Role, RoleColorKey, Name, Outcome, Injury, Xp, Title;
        public OperationTone OutcomeTone;
        public bool Lost;
    }

    /// <summary>
    /// Operasyon raporu (Revizyon 2 · S7c/S7d; Rev6 Aşama 3 OP): başlık satırı ve numara; Rev6 kâğıdında bölge · kanat başlığı, bina ·
    /// tur alt satırı, tek damga (<see cref="Stamp"/>, <see cref="StampKey"/>), KAZANÇ / BÖLGE / YZ blokları, KİŞİLER, not ve dipnot
    /// (S17), MASAYA DÖN. Eski alanlar (künye, başlık ve cümle, KAZANÇ gözleri, SONUÇLAR) teleks, sayaç fişleri ve testler için
    /// kurulmaya devam eder; kâğıtta gösterilmez. Başarısız raporda ödül alanı hiç yoktur.
    /// </summary>
    [Serializable]
    public sealed class OperationReportData
    {
        /// <summary>Kâğıtta gösterilmeyen SONUÇLAR listesinin bütçesi (teleks ve testler; Rev6 kâğıdının yerleşimi KİŞİLER ve
        /// bloklar). Büyük sandık satırı sınırı aşarsa değişmemiş YZ alarmı satırı düşer.</summary>
        public const int MaxResults = 7;
        /// <summary>KİŞİLER yuvası (sahnede <see cref="OperationReportView"/> <c>people</c>); kadro en çok 3 + yedek.</summary>
        public const int MaxPeople = 4;

        public string Head, Number;
        public string DateLabel, Date, ResultLabel, ResultStamp, TargetLabel, Target, DurationLabel, Duration;
        public bool Success;
        /// <summary>Tesis aşama 11: savunmanın raporu (Success = kanat tutuldu; KAZANÇ yok, haritada geri alma onayı yok).</summary>
        public bool Defense;
        public string Title, Sentence;
        public string GainsTitle, ResultsTitle;
        public List<OperationGain> Gains = new List<OperationGain>();
        public List<OperationRow> Results = new List<OperationRow>();
        public string Action;
        /// <summary>Sayaç rafının ± fişleri (VARDİYA, ERZAK, HAMMADDE; CounterBank.Slot sırası, sayaç rayından beri FON yok); boş olan
        /// asılmaz. Yalnız başarılı raporda.</summary>
        public string[] Slips = new string[3];

        /// <summary>Rev6 OP başlığı: "HEADWATER · 02" (bölge büyük harf · kanat numarası).</summary>
        public string Region;
        /// <summary>Rev6 OP alt satırı: "Kereste fabrikası · 28 tur" (bina yoksa yalnız süre).</summary>
        public string Subtitle;
        /// <summary>Tek damga: metni (<see cref="Title"/>; savunmada KANAT TUTULDU / KANAT DÜŞTÜ) ve renk anahtarı
        /// (<c>stamp.sectorRetaken</c> mavi çift ya da <c>stamp.lost</c> kırmızı çift).</summary>
        public string Stamp, StampKey;
        /// <summary>Her zaman üç blok: KAZANÇ, BÖLGE, YZ.</summary>
        public List<OperationBlock> Blocks = new List<OperationBlock>();
        /// <summary>"KİŞİLER" ve kayıp damgasının metni ("KAYBEDİLDİ").</summary>
        public string PeopleTitle, LostLabel;
        /// <summary>KİŞİLER (yalnız kartlı oyunda; eski yolda boş).</summary>
        public List<OperationPerson> People = new List<OperationPerson>();
        /// <summary>Özel cümle (uyarı, savunma, başarısız, Mars, mühür, bölge özgür); olağan raporda null.</summary>
        public string Note;
        public OperationTone NoteTone;
        /// <summary>Dipnot (S17): "Kayıp yok. Deneyim yalnız saha rolünden, üretimden ve mutfaktan gelir." (+ ekipman).</summary>
        public string Footnote;
    }
}
