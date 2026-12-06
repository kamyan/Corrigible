using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Son raporun göstergesi: etiket, değer (CP 700 46), açıklama; değer rengi.</summary>
    [Serializable]
    public sealed class FinalIndicator
    {
        public string Label, Value, Sub;
        /// <summary>Değerin rengi: düz mürekkep, mavi (bütün bölgeler özgür) ya da kırmızı (kaybedilen harekâtta kalan nüfus).</summary>
        public OperationTone Tone;
    }

    /// <summary>Kırılma anı: grafikte numaralı yuvarlak (vardiyada), altta aynı numarayla satır (V.### + olay).</summary>
    [Serializable]
    public sealed class FinalMoment
    {
        public int Number, Shift;
        public string Code, Text;
        /// <summary>Kaybedilen harekâtın son anı: yuvarlak kırmızı dolu.</summary>
        public bool Alert;
    }

    /// <summary>
    /// Raporun sonucu: kazanıldı (KAZANILDI, mavi çift <c>stamp.won</c>) ya da kaybedildi (KAYBEDİLDİ, kırmızı çift <c>stamp.lost</c>).
    /// ÇEKİLME/TAHLİYE sonları Ek 3 ile kalktı.
    /// </summary>
    public enum FinalOutcome { Won, Lost }

    /// <summary>
    /// Ölçüt kutusunun satırı (KOS aşama 6): etiket, değer, sınır ve hüküm. <see cref="Met"/> true “TUTTU” (yeşil), false
    /// “TUTMADI” (kırmızı), null nötr (hüküm sütunu düz mürekkep ya da boş). <see cref="Alert"/>: satır kırmızı (tahliye nedeni).
    /// </summary>
    [Serializable]
    public sealed class FinalCriterionRow
    {
        public string Label, Value, Limit, Verdict;
        public bool? Met;
        public bool Alert;
    }

    /// <summary>SİCİL sekmesinin bir sütunu (KOS aşama 6): başlık ve çok satırlı gövde; <see cref="Alert"/> başlık kırmızı.</summary>
    [Serializable]
    public sealed class FinalSection
    {
        public string Title, Body;
        public bool Alert;
    }

    /// <summary>
    /// İşgal ızgarasının bir satırı (Ek 4 · E3 adım 6): bölgenin adı ve vardiya başına özgür mü (<see cref="Free"/>[k − 1] = k. vardiyanın
    /// sonunda bölgenin bütün sektörleri alınmış). <see cref="FirstFree"/>: ilk özgür sütun (1 tabanlı; hiç özgür olmadıysa 0).
    /// </summary>
    [Serializable]
    public sealed class FinalGridRow
    {
        public string Id, Name;
        public bool[] Free = Array.Empty<bool>();
        public int FirstFree;
    }

    /// <summary>Izgaranın olay notu: bir kez özgür olan bölgenin yeniden işgal aralığı (sütunlar <see cref="From"/>–<see cref="To"/>).</summary>
    [Serializable]
    public sealed class FinalGridEvent
    {
        public string Region, Span;
        public int From, To;
    }

    /// <summary>FİNAL · MARS kutusunun kanat satırı: alındıysa mavi kare ve "KANAT n · V.0xx ✓", alınmadıysa boş çerçeve ve "KANAT n".</summary>
    [Serializable]
    public sealed class FinalWing
    {
        public int Index, Shift;
        public bool Done;
        public string Text;
    }

    /// <summary>HAREKÂT ve SİCİL sütunlarının satırı: etiket (LF 400 18) ve sağa dayalı değer (CP 700 16).</summary>
    [Serializable]
    public sealed class FinalStat
    {
        public string Label, Value;
    }

    /// <summary>
    /// Harekât sonu raporu (Revizyon 2 · S8a/S8b): başlık satırı, sonuç damgası (KAZANILDI mavi çift / KAYBEDİLDİ kırmızı çift; Rev6 S22) ve
    /// kayıpta neden damgası (DAĞILMA, VURULDU, SIZMA), sonucu söyleyen cümle ve altında ikinci satır, dört gösterge, işgal
    /// şeridi (x = vardiya 1…N, tam genişlik) ve kırılma anları (en çok altı), MENÜYE DÖN · YENİDEN BAŞLA.
    /// </summary>
    [Serializable]
    public sealed class FinalReportData
    {
        public string Head, Number;
        /// <summary>Sonuç (KOS aşama 6); <see cref="Won"/> geriye dönük olarak <c>Outcome == Won</c>.</summary>
        public FinalOutcome Outcome = FinalOutcome.Lost;
        public bool Won
        {
            get => Outcome == FinalOutcome.Won;
            set => Outcome = value ? FinalOutcome.Won : Outcome == FinalOutcome.Won ? FinalOutcome.Lost : Outcome;
        }
        public string Stamp, Reason;
        public string Headline, Sub;
        /// <summary>İkinci satır parola gibi (CP 700 16, kazanınca “AĞA BAĞLANMA · ANALOG KAL”); değilse düz metin (LF 19).</summary>
        public bool SubIsMotto;
        /// <summary>Ton satırı (KOS aşama 6): başlığın altında üçüncü satır, tonun gerekçesi; boşsa gizli.</summary>
        public string ToneLine;
        /// <summary>Ölçüt kutusu (KOS aşama 6): başlık, en çok beş satır ve kural satırı; satır yoksa kutu gizli.</summary>
        public string CriteriaTitle, CriteriaRule;
        public List<FinalCriterionRow> Criteria = new List<FinalCriterionRow>();
        /// <summary>Alt yarının sekmeleri (HAREKÂT / SİCİL) ve SİCİL'in üç sütunu (gizli bilgi yalnız burada; yalnız son varken).</summary>
        public string MainTab, RecordTab;
        public List<FinalSection> Record = new List<FinalSection>();
        public List<FinalIndicator> Indicators = new List<FinalIndicator>();
        public string ChartTitle, ChartRange, OccupiedLabel, RetakenLabel;
        /// <summary>Harekâtın uzunluğu (vardiya); grafiğin x ekseni 1…<see cref="Shifts"/>.</summary>
        public int Shifts;
        /// <summary>İşgal serisi: x vardiya (1…N), y işgal yüzdesi (0–100).</summary>
        public List<Vector2> Points = new List<Vector2>();
        public string MomentsTitle;
        public List<FinalMoment> Moments = new List<FinalMoment>();
        public string Action;
        /// <summary>Rev6 S34: YENİDEN BAŞLA'nın solundaki açık düğme (MENÜYE DÖN); boşsa gizli.</summary>
        public string MenuAction;

        // ---- Ek 4 · E3 adım 6 (tasarım FIN; cevap Q9): ana sayfanın ızgarası, sağ sütunu ve HAREKÂT / SİCİL sütunları. Göstergeler,
        // grafik serisi (Points) ve ölçüt kutusu görünümde kullanılmaz; testler ve bot için kurulmaya devam eder.

        /// <summary>Tonun kimliği ("temiz", "bedelli", "golgeli"; yalnız zaferde); gölgeli ton satırı koyu kırmızı ve italik.</summary>
        public string ToneKey;
        /// <summary>İşgal ızgarasının başlığı ve sütun sayısı (n; <c>OccupationGridBuilder</c>), satırlar ilk özgür kalış sırasıyla.</summary>
        public string GridTitle;
        public int GridShifts;
        public List<FinalGridRow> Grid = new List<FinalGridRow>();
        /// <summary>Izgara <c>S.Hist</c> ile her sütunda ve son sütunda bugünkü durumla tuttu (öz denetim; testler için).</summary>
        public bool GridVerified;
        /// <summary>Lejant: taramalı kare "işgal", mavi kare "özgür".</summary>
        public string OccupiedLegend, FreeLegend;
        /// <summary>Olay notları (yeniden işgal aralıkları): Mars kutusu varken en son biri, yoksa en çok üçü.</summary>
        public List<FinalGridEvent> Events = new List<FinalGridEvent>();
        /// <summary>FİNAL · MARS kutusu (yalnız son şalter çekildiyse; başlık boşsa kutu gizli) ve üç kanat.</summary>
        public string MarsTitle;
        public List<FinalWing> Wings = new List<FinalWing>();
        /// <summary>Alt sütunlar: HAREKÂT (vardiya, baskın, geri alınan sektör, kırılan sivil) ve SİCİL (kabul, kayıp, ifşa, en düşük güven).</summary>
        public string CampaignTitle, Record2Title;
        public List<FinalStat> Campaign = new List<FinalStat>();
        public List<FinalStat> Record2 = new List<FinalStat>();
    }
}
