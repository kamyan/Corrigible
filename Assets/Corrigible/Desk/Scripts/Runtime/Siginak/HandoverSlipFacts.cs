using System;
using System.Collections.Generic;

namespace Corrigible.Desk
{
    /// <summary>
    /// Devir fişinin dilden bağımsız verisi (Revizyon 3 · R19c, PLAN §1.2): yalnız sayılar, kimlikler ve kişi adları; görünür
    /// sözcük taşımaz, metne <c>HandoverSlipFormat</c> o anki dilde çevirir. Köprü (<c>HandoverSlipFactsBuilder</c>) simülasyonun
    /// public, salt okunur durumundan kurar: RNG çekmez, komut yazmaz, gizli geleceği (yeni gelen, robot, sabotaj) okumaz.
    /// Dosyalanan fişin kopyası EVRAK arşivine <c>JsonUtility</c> ile yazılır (son 5; oyun kaydına girmez).
    /// <para>
    /// Dikkat: <c>JsonUtility</c> null dizgiyi boş dizgi olarak geri verir; okuyan her yer boş adı <c>string.IsNullOrEmpty</c>
    /// ile sınar (boş cep, üretici yok).
    /// </para>
    /// <para>
    /// Rev6 · S35 (dört bölüm: GÖREVLER, ERZAK | İYİLEŞME, UYARILAR): ölü EĞİTİM verisi silindi (eski arşivdeki <c>training</c>
    /// anahtarını <c>JsonUtility</c> yok sayar); İYİLEŞME (<see cref="heal"/>) ve GÖZETİM ayrıntısı (<see cref="watchOpen"/> …) eklendi.
    /// Eski arşiv fişlerinde bunlar varsayılan değerdedir (<see cref="healKnown"/> false: sütunda "—").
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class HandoverSlipFacts
    {
        /// <summary>Basılan fişin kimliği (<c>Bd.ReceiptId</c>); fişle eşleşme için, fişte yazılmaz.</summary>
        public string receiptId;
        /// <summary>Kapanan vardiyanın numarası (<c>S.Day + 1</c>): “VARDİYA 001”, “No. 001/1”.</summary>
        public int shift;
        /// <summary>Basım sırası: “No. 001/1”, “plan 001/1”. Vardiyada tek basım (Core: <c>Printed</c> tek), hep 1.</summary>
        public int copy = 1;
        /// <summary>Canlı kişi sayısı ve sığınağın yer sınırı (<c>boardResidentCapacity</c>): “8/10 kişi”.</summary>
        public int alive, capacity;
        /// <summary>Erzak: kapanıştan önce, tavan ve kapanış tahmini (<c>supplies + BoardFoodPreview</c>).</summary>
        public double supplies, suppliesCapacity, suppliesAfter;
        /// <summary>Saha kadrosu: hep üç satır, cep sırasıyla tek, emp, ana.</summary>
        public List<SlipFieldRow> field = new List<SlipFieldRow>();
        /// <summary>Sığınaktaki kişiler: cep sırası (craft, cook, gelisim_har, gelisim_can; cebi açıkken watch), sonra Boşta'lar deste sırasıyla.</summary>
        public List<SlipShelterRow> shelter = new List<SlipShelterRow>();
        /// <summary>GÖREVLER · ÜRETİM satırının ayrıntısı.</summary>
        public SlipProduction production = new SlipProduction();
        /// <summary>Kapıdaki aday sayısı (0–3): grubun son vardiyası değilse UYARILAR'da KAPI satırı (biçimleyici üretir).</summary>
        public int openApplications;
        /// <summary>
        /// İYİLEŞME (S35): kapanışta can alacak kişiler (canı eksik ya da yatan), panodaki sırayla; tutar Core'un kapanış kuralıyla
        /// (<c>BoardPreviewText.CloseHeal</c>). <see cref="healKnown"/> false: eski arşiv fişi (veri yok, sütunda "—").
        /// </summary>
        public List<SlipHeal> heal = new List<SlipHeal>();
        public bool healKnown;
        /// <summary>
        /// GÖZETİM ayrıntısı (S35; <c>FacilityWatchText</c>'in saf okumaları, yalnız görevli varken): cep açık mı, açılacak paftanın
        /// sırası (0: yok), bir kapanışta açılacak pafta sayısı, dinleme puanı, bedel ve kazanç.
        /// </summary>
        public bool watchOpen;
        public int watchSheet, watchSheets, watchIntel, watchCost, watchGain;
        /// <summary>Uyarı kutuları (KARŞI SALDIRI, KAPI, İFŞA, SIĞINAK EKSİK, ERZAK); sırası kutu sırasıdır.</summary>
        public List<SlipWarning> warnings = new List<SlipWarning>();
        /// <summary>
        /// KOS aşama 4 (ERZAK kutusu; olaylar kapalıyken hep boş): üst üste aç kapanış sayısı, kalan yarım tayın kapanışı, bu kapanış
        /// karartmada mı ve açlık sürerse ayrılacak kişinin adı (yoksa boş).
        /// </summary>
        public int hungryStreak, halfRationLeft;
        public bool blackout;
        public string nextDeserter;
        /// <summary>
        /// KOS aşama 6 (İFŞA ve SIĞINAK EKSİK kutuları; olaylar kapalıyken ve eski arşiv fişlerinde 0): ifşa ve eşiği, eşikte mi
        /// (kapanışta konum çözülür), konum çözüldü mü (bu vardiya son); sığınak eksik sayacının bu kapanıştan sonraki değeri ve sınırı.
        /// </summary>
        public int exposure, exposureThreshold;
        public bool exposureWarned, exposurePending;
        /// <summary>Konum çözüldüyse kalan vardiya, bu vardiya dahil (kararla varılan eşikte 2'den başlar); eski fişlerde 0 = bu vardiya son.</summary>
        public int exposureShiftsLeft;
        public int shelterShort, shelterShortMax;
        /// <summary>Tesis aşama 11: bu vardiya karşı saldırının karar vardiyası ve kanat kendiliğinden bırakılırsa güven kaybı (uyarı kutusu).</summary>
        public int siegeTrust;
    }

    /// <summary>
    /// Saha kadrosu satırı. <see cref="role"/>: cep görevi (tek, emp, ana; disk harfi buradan). <see cref="name"/> boşsa cep boştur
    /// (“—”). <see cref="items"/>: kişinin eşya türü kimlikleri yuva sırasıyla (kit_*, armor, emp_cell, medkit …).
    /// </summary>
    [Serializable]
    public sealed class SlipFieldRow
    {
        public string role;
        public string name;
        public List<string> items = new List<string>();
    }

    /// <summary>
    /// Sığınak satırı. <see cref="job"/>: craft | cook | gelisim_har | gelisim_can | watch (yalnız GÖZETİM açıkken) | rest
    /// (<c>BoardDropRules.PlaceOf</c>); eski arşivde train ve öteki bilinmeyen işler BOŞTA'ya düşer. <see cref="subject"/> eski arşivden
    /// kalır (okunmaz). <see cref="state"/> ve <see cref="stateShifts"/>: durum eki (“yatıyor 2”, “kısıtlı 2”).
    /// </summary>
    [Serializable]
    public sealed class SlipShelterRow
    {
        public string name, job, subject;
        public SlipPersonState state;
        public int stateShifts;
    }

    /// <summary>
    /// Kişinin fişteki durum eki: yaralı (can eksik, ayakta), yatıyor n (vardiya), kısıtlı n (kalan vardiya), kısıtlı · bitti
    /// (süre bu kapanışta doldu). KOS aşama 4: tecritte n (kalan kapanış), görev yok n. Yeni değer sona eklenir (yan dosyada sayıyla).
    /// </summary>
    public enum SlipPersonState { None, Hurt, Down, Restricted, RestrictionEnded, Isolated, Idle }

    /// <summary>İYİLEŞME satırı (S35): kişinin adı ve kapanışta alacağı can (0: yarım tayında ayakta olan).</summary>
    [Serializable]
    public sealed class SlipHeal
    {
        public string name;
        public int amount;
    }

    /// <summary>
    /// Üretim tahmini. <see cref="kind"/>: <see cref="SlipProductionKind.None"/> iş emri yok · çıktı yok;
    /// <see cref="SlipProductionKind.NoOutput"/> {ürün} · çıktı yok; <see cref="SlipProductionKind.Progress"/>
    /// {ürün} done/turns → after/turns (S35: üreticinin adı GÖREVLER · ÜRETİM satırının ad sütununda). <see cref="itemType"/> ürünün eşya
    /// türü kimliği, <see cref="maker"/> üreticinin adı (eski arşiv; yeni fişte de yazılır).
    /// </summary>
    [Serializable]
    public sealed class SlipProduction
    {
        public SlipProductionKind kind;
        public string itemType, maker;
        public int done, after, turns;
    }

    /// <summary>Üretim satırının biçimi (bkz. <see cref="SlipProduction"/>).</summary>
    public enum SlipProductionKind { None, NoOutput, Progress }

    /// <summary>Uyarı kutusu: tür ve (DOSYA'da) kişi adı ya da aynı türün virgülle birleşmiş adları.</summary>
    [Serializable]
    public sealed class SlipWarning
    {
        public SlipWarningKind kind;
        public string name;
    }

    /// <summary>
    /// Uyarı türü: <see cref="DoorLastShift"/> (KOS aşama 2): aday grubunun son vardiyası, karar verilmezse bu kapanışta giderler.
    /// <see cref="Rations"/> (KOS aşama 4): aç vardiya, ayrılacak kişi, yarım tayın, karartma; metni fişin ERZAK alanlarından.
    /// Yeni tür sona eklenir (fiş verisi yan dosyada sayıyla saklanır).
    /// </summary>
    /// <remarks>
    /// KOS aşama 6: <see cref="Exposure"/> (konum çözüldü ya da eşikte) ve <see cref="ShelterShort"/> (sığınak eksik sayacı n/m).
    /// KOS aşama 7: eski kabulün uyarıları (0 açık kapı başvurusu, 1 inceleme fişi, 2 kısıt süresi, 3 iki bulgu) söküldü; sayıları
    /// boş kalır. Eski yan dosyada bu sayılarla saklanmış uyarı fişte yazılmaz (<c>HandoverSlipFormat</c> tanımsız türü atlar).
    /// </remarks>
    /// <remarks>Tesis aşama 11: <see cref="Siege"/>: karşı saldırıya karar verilmedi, kapanışta kanat kendiliğinden bırakılır.</remarks>
    /// <remarks>Rev6 · S35: <see cref="Door"/>: kapıda aday var (son vardiya değil). Biçimleyici <c>openApplications</c>'tan üretir,
    /// köprü yazmaz.</remarks>
    public enum SlipWarningKind { DoorLastShift = 4, Rations = 5, Exposure = 6, ShelterShort = 7, Siege = 8, Door = 9 }
}
