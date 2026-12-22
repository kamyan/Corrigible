using System;
using System.Linq;
using Corrigible.Core;
namespace Corrigible.Desk.Bridge
{
    /// <summary>Kartlı başlangıcın okuduğu durum; kuralları ve oyun kaydını değiştirmez.</summary>
    public sealed class PlanningTutorialContext
    {
        public bool Blocked, BoardOpen, PersonSelected, AssignedCook, SlipOpen, RaidOrdered, RaidLoaded, RaidOver;
        public bool RaidSelected, RaidMoved, RaidActed, RaidTurnEnded, ReportOpen, Printed;
        /// <summary>
        /// 2026-11-24 (ilk baskın adım adım): kadro raporu açık; baskının ilerleyişi (0 başladı, 1 kapıya giren var, 4 kaçış, 5 bitti;
        /// Ek 5'te baskın tek oda, pafta basamakları 2 ve 3 kalktı: <c>SiginakTutorial</c> onları üretmez) ve "ilk kez" notlarının
        /// koşulları (düşen uzman, uyanan makine, bölge olayı, yük).
        /// </summary>
        public bool SquadOpen, RaidDown, RaidWake, RaidHazard, RaidCarrier;
        public int RaidProgress;
        /// <summary>Öğretici (21 Aralık 2026, Ö-K3 ve §3.2 adım 5): biri gelişim yuvasına alındı (kayıtta <c>board_develop</c>); tarif defteri açık;
        /// iş emri açıldı; açık emrin girdileri tam ayrıldı (ya da emir başladı).</summary>
        public bool Developed, BookOpen, OrderQueued, OrderReady;
        /// <summary>Öğretici baskın (Ö-K1, Ö-K2): emir eğitim odasında (<see cref="RaidParams.Tutorial"/>); seçili uzmanın yetenek kipi açık;
        /// senaryonun oynanan adım sayısı (<see cref="TutorialRoom.Progress"/>, tahtanın hâlinden).</summary>
        public bool TutorialRaid, RaidArmed;
        public int ScriptAt;
        public int Raids, Day;
    }
    public sealed class PlanningTutorialStep
    {
        public string Id, Title, Body;
        /// <summary>Bilgi adımı: SONRAKİ ile geçer; <see cref="Done"/> da verilmişse koşul doğru olunca kendiliğinden de geçer (oyuncu
        /// işi rehberden önce yaptıysa ya da baskın ilerlediyse).</summary>
        public bool Info;
        public Func<PlanningTutorialContext,bool> Done;
        /// <summary>Konu adımı (KOS aşama 8): yalnız bu koşul doğruyken gösterilir; sırası değil oyunun hâli seçer.</summary>
        public Func<PlanningTutorialContext,bool> Topic;
        /// <summary>Sığınak turunun durağı (Ö-K8, 21 Aralık 2026): kamera K1'de durur, ekran kararır, yalnız bu hedef
        /// (<see cref="TutorialTargets"/> kimliği) aydınlık kalır; ANLADIM sonrakine geçer.</summary>
        public string Anchor;
        public bool Tour=>Anchor!=null;
    }
    /// <summary>
    /// İlk pano, gerçek baskın ve fiziksel vardiya kapanışı; sonra hedef satırı ve kapanış. Eylemden sonra ilerler; sunum dışında etkisi yoktur.
    /// <para>
    /// KOS aşama 8: ilk vardiya dosyalanınca (<c>Day &gt; 0</c>) hedef adımına geçilir. Rehber sürerken son şalter mühürlüdür
    /// (<c>LastSwitchViewBuilder.Lock</c>). Ö7 (21 Aralık 2026): eski konu bölümü (vardiyayı sürdür, olay tutanağı, karar, kapıda adaylar,
    /// damga, İFŞA, son şalter) İLK KEZ notlarına geçti (<see cref="FirstTimeCatalog"/>): o şey ilk kez görülünce, rehber bittikten sonra da
    /// çıkar. Kayıtlı rehber o adımlardan birindeyse kapanıştan sürer (<see cref="ResumeIndex"/>).
    /// </para>
    /// </summary>
    public sealed class PlanningTutorialFlow
    {
        static bool PastRaid(PlanningTutorialContext c)=>c.RaidOver||c.Raids>0&&!c.RaidOrdered;
        public static readonly PlanningTutorialStep[] Steps={
            // Öğretici (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md §3.2): giriş notu turu anlatır (eski metin tabloda kalır)
            Info("intro",Loc.N("İLK VARDİYAN"),Loc.N("Önce masayı tanıyalım: ekran kararır, yalnız anlatılan bölüm aydınlık kalır; ANLADIM ile sonrakine geçersin. Sonra ekibe görev verip ilk baskına çıkacağız. Zaman kendiliğinden akmaz; vardiya, basılı devir fişini EVRAK kutusuna koyduğunda ilerler. Hazır olduğunda SONRAKİ'ye bas.")),
            // Sığınak turu (Ö-K8): K1'den görünen on bölüm, yukarıdan aşağı. "counters" ilk duraktır; metni tasarımın not boyunu belirler (6 satır)
            Tour("counters",Loc.N("SAYAÇLAR"),Loc.N("Masadaki sayaçlar sığınağın hâlidir: fon, erzak, malzeme, özgür bölgeler ve GÜVEN. Erzak her vardiya tükenir; GÜVEN sıfıra inerse direniş dağılır. Sağdaki ALARM ve İFŞA YZ'nin seni ne kadar aradığını sayar."),TutorialTargets.DeskCounters),
            Tour("tourThreat",Loc.N("YZ ALARMI VE İFŞA"),Loc.N("YZ ALARMI her vardiya biraz yükselir; eşiğe varınca YZ son alınan kanada saldırır. İFŞA YZ'nin sığınağı ne kadar bildiğini sayar: eşikte konum çözülür."),TutorialTargets.DeskThreat),
            Tour("tourRegions",Loc.N("KURTARILAN BÖLGELER"),Loc.N("On iki bölgenin kartı. Bir bölgenin bütün sektörleri alınınca kartı damgalanır; hepsi özgür olunca harekâtın sonu açılır."),TutorialTargets.DeskRegions),
            Tour("tourLast",Loc.N("SON ŞALTER"),Loc.N("Arka duvardaki şalter mühürlüdür. On iki bölge özgür olunca mührü kırılır ve harekâtın son baskınlarını başlatır."),TutorialTargets.DeskLast),
            Tour("tourMap",Loc.N("HARİTA"),Loc.N("Bölgeler, sektörler ve sığınak. Haritaya tıklayınca görev fişi açılır: hedef, bedel ve kazanılacak kaynaklar orada yazar."),TutorialTargets.DeskMap),
            Tour("tourTelex",Loc.N("TELEKS"),Loc.N("Olanları teleks basar: kapıya gelenler, olaylar, baskın sonuçları. Vardiyanın devir fişi de bu daktilodan çıkar."),TutorialTargets.DeskTelex),
            Tour("tourRadio",Loc.N("TELSİZ HATTI"),Loc.N("Saha ekibiyle telsiz hattı. Hat yalnız baskın emriyle açılır; ekran ekibin hâlini ve hedefi yazar."),TutorialTargets.DeskRadio),
            Tour("tourKeys",Loc.N("ANAHTARLAR"),Loc.N("SIĞINAK vardiya panosunu açar: kişiler, görevler, üretim. KAPI kapıya ve kabul tezgâhına götürür, MASA buraya döndürür."),TutorialTargets.DeskKeys),
            Tour("tourEvrak",Loc.N("EVRAK"),Loc.N("Raporlar ve fişler EVRAK tepsisine dosyalanır. Basılı devir fişini buraya bıraktığında yeni vardiya başlar."),TutorialTargets.DeskEvrak),
            Tour("tourSwitch",Loc.N("VARDİYAYI BİTİR"),Loc.N("Vardiyayı bu şalter kapatır: önce kapağını aç, sonra koluna bas. Plan uygunsa devir fişi basılır."),TutorialTargets.ShiftSwitch),
            Wait("board",Loc.N("KİŞİ PANOSUNU AÇ"),Loc.N("Masadaki SIĞINAK tuşuna tıkla: vardiya panosu sol duvarda. Sekiz kişinin kartları burada; aynı kişiler sığınakta çalışır ve baskına çıkar."),c=>c.BoardOpen),
            Wait("person",Loc.N("BİR KİŞİYİ TANI"),Loc.N("Panodaki bir kişi kartına tıkla. CAN, hareket ve güç kişiye aittir. Boşta destesine tek tık kartları açar; sürüklemek üstteki kartı alır."),c=>c.PersonSelected||c.AssignedCook),
            Wait("assign",Loc.N("İLK GÖREVİNİ VER"),Loc.N("Boşta'dan bir kişi kartını MUTFAK alanına sürükleyip bırak. Dolu alana bırakırsan iki kişi yer değiştirir. Mutfak, vardiya sonunda erzak tüketimini azaltır."),c=>c.AssignedCook),
            Info("gear",Loc.N("SAHA KADROSU VE EŞYALAR"),Loc.N("BASKIN KADROSU'ndaki üç kişi baskına çıkar. Her kişi en çok üç eşya taşır; baskın yeteneğini taşıdığı kit verir. Depodaki eşya kartını kişinin kartının üstüne bırakarak verirsin.")),
            // Öğretici (21 Aralık 2026, Ö-K3): karakter geliştirme. {0} gelişimin oturduğu kapanış sayısı (boardDevelopShifts)
            Wait("develop",Loc.N("KARAKTER GELİŞTİR"),Loc.N("Boştaki bir kişiyi KARAKTER GELİŞTİRME'nin HAREKET +1 yuvasına sürükle. Gelişim {0} vardiya kapanışında oturur; o sürede kişi başka işe çıkmaz."),c=>c.Developed),
            // Üretim (§3.2 adım 5): tarif defteri, zırh plakası iş emri, hammaddenin ayrılması. {0} açık emrin girdileri (yoksa zırh plakasınınki)
            Wait("recipe",Loc.N("TARİF DEFTERİNİ AÇ"),Loc.N("Panodaki tarif defterine tıkla. Her sayfa bir eşyanın hangi hammaddeyle kaç vardiyada yapıldığını yazar."),c=>c.BookOpen||c.OrderQueued),
            Wait("queue",Loc.N("İŞ EMRİ VER"),Loc.N("Zırh plakası tarifini defterden İŞ EMRİ formuna sürükle. Bir seferde tek iş emri açılır; formun boş yuvaları girdileri gösterir."),c=>c.OrderQueued),
            Wait("reserve",Loc.N("HAMMADDEYİ AYIR"),Loc.N("Formun boş yuvalarına depodan hammadde bırak: {0}. Bedel vardiya kapanışında ödenir; girdiler tamamlanmadan baskın emri ve devir fişi verilmez."),c=>c.OrderReady),
            Info("intel",Loc.N("GÖZETİM VE PAFTALAR"),Loc.N("GÖZETİM cebine koyduğun kişi her vardiya kapanışında sıradaki kanadın planını çıkarır. Bilinen paftada odanın duvarlarını ve nesnelerini baskından önce görürsün; bilinmeyen pafta PLAN YOK damgalıdır.")),
            Wait("back",Loc.N("MASAYA DÖN"),Loc.N("Panodan çıkmak için MASAYA DÖN levhasına bas (ya da sağ tık / Esc)."),c=>!c.BoardOpen||c.SlipOpen||c.RaidOrdered),
            // İlk kanadın (yeni oyunda sıradaki kanat) tek odası (saldırı odası) bilinmez: tek paftası "PLAN YOK" damgalıdır
            // (FacilityPlanBuilder). Ek 5 (Ek5-A7a): metin tek paftayı söyler; üç paftalı eski metin tabloda kalır.
            Wait("slip",Loc.N("GÖREVİ SEÇ"),Loc.N("Masadaki haritaya tıkla. Görev fişi hedefi, bedeli ve kazanılacak kaynakları gösterir. 01 kanadının tek paftası, saldırı odası, henüz PLAN YOK: odayı bilmiyorsun. Ekibin girdiği oda teybe kaydedilir; öbür kaynaklar paftanın üstüne gelince yazar."),c=>c.SlipOpen||c.RaidOrdered),
            Wait("order",Loc.N("KADROYU KONTROL ET"),Loc.N("BASKIN EMRİ VER ile kadroyu aç. İsimleri, kitleri ve canları kontrol et. Ekipman eksikse panoya dön. Hazırsan BASKINA ÇIK."),c=>c.RaidOrdered),
            // Ek 5 (Ek5-A7a, Ek5-S30): baskın tek oda; raidBoard, raidTarget ve raidEscape tek odanın metnini söyler (eski metinleri tabloda),
            // çok odalı adımlar (raidGate, raidPass, raidMiddle) akıştan çıktı (RetiredIds).
            // Ek5-Y7a (Ek5-S197 a): kaçış adımının başlığı "DÖNÜŞ" idi; tek odada dönüş yolu yok, kapının tabelası gibi ÇIKIŞ der (eski satır tabloda)
            // Ek 5 (Ek5-E8b, Ek5-S118 a): baskında görünen gövdeler en çok üç kısa cümle ve dört satır (RaidGuideNoteView); eski uzun metinler tabloda
            Info("raidBoard",Loc.N("BASKIN TAHTASI"),Loc.N("Bu tahta kanadın tek odası. Sol üstteki üç telsiz istasyonunu koru: üçü de yıkılırsa kaybedersin. Hedefi aç ve ekibi girişten çıkar."),c=>c.RaidProgress>=2||PastRaid(c)),
            Info("raidIntent",Loc.N("MAKİNELERİN NİYETİ"),Loc.N("Makinenin üstüne gel: canı ve sırası açılır. Kırmızı ok vuracağı kareyi gösterir. Bütün sıra için SIRA'yı basılı tut."),c=>c.RaidProgress>=2||PastRaid(c)),
            // Öğretici baskın (21 Aralık 2026, Ö-K1 ve Ö-K2; Docs/OGRETICI-TASARIMI.md §4): eğitim odasında senaryonun adımları tek tek. Başlık ve
            // metin sıradaki senaryo adımından (ScriptNotes); rehberin girdi kapısı yalnız o hamleye izin verir. Öğretici olmayan baskında hemen geçer,
            // eğitim odasında baskın bitince (ardındaki genel baskın adımları da)
            Wait("raidScript",Loc.N("EĞİTİM BASKINI"),Loc.N("Rehber her hamleyi tek tek gösterir; yalnız işaretli hamle işler."),c=>!c.TutorialRaid||PastRaid(c)),
            Wait("raidSelect",Loc.N("SAHADA BİR KİŞİ SEÇ"),Loc.N("Tahtadaki taşına tıklayarak bir kişi seç; taşın üstünde adının baş harfi yazar. Mavi kareler yürüyebileceği yerlerdir."),c=>c.RaidSelected||c.RaidProgress>=1||PastRaid(c)),
            Wait("raidMove",Loc.N("İLK HAMLE"),Loc.N("Mavi karede yol çizilir; işaretli kareye tıkla. Her kişiye turda bir hareket ve bir yetenek."),c=>c.RaidMoved||c.RaidProgress>=1||PastRaid(c)),
            Info("raidAbility",Loc.N("YETENEK"),Loc.N("Yetenek satırına, sonra hedefe tıkla; önizleme sonucu gösterir. EMP kiti iter, Kanca çeker, herkes bitişik kasayı açar."),c=>c.RaidActed||c.RaidProgress>=2||PastRaid(c)),
            Wait("raidTurn",Loc.N("EMRİ İLET"),Loc.N("Öbür kişileri de oynat, sonra EMRİ İLET'e bas. Makineler sırayla oynar."),c=>c.RaidTurnEnded||c.RaidProgress>=1||PastRaid(c)),
            Wait("raidTarget",Loc.N("HEDEF: KASAYI AÇ"),Loc.N("Bir kişiyi işaretli kasanın yanına getir, kartta İkmal alma satırına, sonra kasaya tıkla. Kasayı açan yükü taşır ve kaçış başlar."),c=>c.RaidProgress>=4||PastRaid(c)),
            Wait("raidEscape",Loc.N("ÇIKIŞ"),Loc.N("İşaretli giriş geçidine yürü, sonra kartta Çık satırına tıkla. Herkes çıkınca baskın biter. Yerde yatanı sürüklemezsen kaybedersin."),PastRaid),
            Wait("result",Loc.N("SONUCU MASAYA GETİR"),Loc.N("Sonucu oku, işaretli düğmeyle operasyon raporuna geç. Yaralar ve eldeki ekipman sığınağa döner; ölen kişi geri gelmez."),c=>c.ReportOpen),
            Wait("report",Loc.N("RAPORU DOSYALA"),Loc.N("Operasyon raporunda kişi sonuçlarını ve kazançları oku; raporu EVRAK'a kaldırıp masaya dön."),c=>!c.ReportOpen),
            Info("rest",Loc.N("YARALILAR VE YATIŞ"),Loc.N("Yaralı her vardiya kapanışında iyileşir: Boşta'da {0} can, görevdeyken {1} can (yarım tayında iyileşme yok). Yatan yaralı, canı dolsa bile yatış süresi bitene kadar çalışamaz. Gerekiyorsa sağlıklı birini baskın kadrosuna geçir ve kitini de ona ver.")),
            Wait("print",Loc.N("KAPAĞI AÇ, FİŞİ BAS"),Loc.N("MASA'ya dön. VARDİYAYI BİTİR şalterinin önce kapağını aç, sonra koluna bas. Plan uygunsa devir fişi teleks daktilosundan basılır; eksik varsa düzeltmen gereken bilgi yazılır. Fişi basmak henüz zamanı ilerletmez."),c=>c.Printed||c.Day>0),
            Wait("file",Loc.N("YENİ VARDİYAYI BAŞLAT"),Loc.N("Daktilodaki basılı fişi alıp EVRAK kutusuna sürükle ve bırak. Yeni vardiya ancak bu dosyalama ile başlar; üretim, dinlenme ve erzak hesabı o anda işlenir."),c=>c.Day>0),
            // KOS aşama 8: hedef satırı (ONERILER Ö4). {0} canlı satırdır (GoalLine).
            Info("goal",Loc.N("HEDEF VE SAYAÇLAR"),Loc.N("Bütün sektörleri al: son şalter açılır, finali o başlatır. Kaybettirenler: GÜVEN 0'da direniş dağılır, İFŞA eşikte konum çözülür, açlıkla sığınak eksik kalırsa terk edilir. ALARM eşikte YZ bir sektörü geri alır, güven düşer.\n{0}")),
            Info("go",Loc.N("ARTIK KOMUTA SENDE"),Loc.N("Rehber bitince son şalterin rehber mührü kalkar. Sektörleri al; güveni, alarmı ve ifşayı izle. Üretim için panodaki tarif defterini kullan. Baskında tesis hamleleri ve taşınan ekipman sol alttaki kartın satırlarındadır; makine niyetlerini KURALLAR kartı, odanın şartını işaretli karenin üstüne gelince çıkan kart anlatır. Bitirmek için SONRAKİ'ye bas."))
        };
        static PlanningTutorialStep Info(string id,string title,string body,Func<PlanningTutorialContext,bool> done=null)=>new PlanningTutorialStep{Id=id,Title=title,Body=body,Info=true,Done=done};
        static PlanningTutorialStep Tour(string id,string title,string body,string anchor)=>new PlanningTutorialStep{Id=id,Title=title,Body=body,Info=true,Anchor=anchor};
        /// <summary>Sığınak turunun durakları, sırayla (Ö-K8).</summary>
        public static readonly string[] TourIds=Steps.Where(s=>s.Tour).Select(s=>s.Id).ToArray();

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S30): akıştan çıkan çok odalı ilk baskın adımlarının kimlikleri (ileri geçit, GEÇ, ikinci pafta). Kayıtlı
        /// rehber adımı bunlardan biriyse devam hedef adımından sürer (<see cref="ResumeIndex"/>); metinleri yalnız çeviri tablosunda.</summary>
        static readonly string[] RetiredIds={"raidGate","raidPass","raidMiddle"};
        /// <summary>Ö7 (21 Aralık 2026): akıştan çıkan konu adımları; İLK KEZ notları oldular (<see cref="FirstTimeCatalog"/>). Kayıtlı rehber
        /// bunlardan birindeyse kapanış adımından ("go") sürer.</summary>
        static readonly string[] TopicIds={"watch","event","decide","door","stamp","exposure","switch"};

        /// <summary>
        /// "İlk kez" notları (geliştirici, 2026-11-24: "ilk defa olan her şeyi tanıtsın"): rehber sürerken baskın tahtasında bir durum ilk
        /// kez görülünce sıradaki adımın notunun yerine bir kez çıkar, ANLADIM ile kapanır (adım beklemeye devam eder). Hangilerinin
        /// görüldüğünü <c>SiginakTutorial</c> tutar (PlayerPrefs; kayda yazılmaz). Sıra öncelik sırasıdır. Ne zaman açılabilecekleri:
        /// <see cref="FirstNotesOpen"/>.
        /// </summary>
        public static readonly PlanningTutorialStep[] FirstNotes={
            // Ek 5 (Ek5-A7a düzeltme, Ek5-S7 c): tek oda; GEÇ ve odadan odaya dönüş yok. Gövde kaçışta kapıya sürüklenince sürükleyenle
            // çıkar (Baskin.ApplyDrag: body.Out); baskın bitince tahtada yatan kalır. Eski metin tabloda kalır.
            Topical("firstDown",Loc.N("UZMAN DÜŞTÜ"),Loc.N("Canı biten uzman düşer. Yanındaki onu kartın Sürükle satırıyla taşır: kaçışta kapıya sürükleyen Çık deyince gövde onunla çıkar. Tahtada yatan yerde kalır."),c=>c.RaidDown,null),
            Topical("firstWake",Loc.N("MAKİNE UYANIYOR"),Loc.N("Kırmızı halkalı karelerde tur sonunda yeni makine uyanır. Halkanın üstünde duran uzman bunu engeller ama hasar alır."),c=>c.RaidWake,null),
            // Ek 5 (Ek5-B6b düzeltme, Ek5-S95): olayın kuralı KURALLAR kartında değil, karenin ve nesnenin üzerine gelme kartında yazar
            // (RaidDataSource.HazardRow). Eski metin tabloda kalır.
            Topical("firstHazard",Loc.N("BÖLGE OLAYI"),Loc.N("Bu odada bölgenin olayı işliyor. İşaretli karenin ya da nesnenin üstüne gel: çıkan kart ne yaptığını yazar. Yürümeden önce bak."),c=>c.RaidHazard,null),
            // Başlık tasarımın R06'sından (Ek5-S118 a; EN "THE LOAD", TitleText). Gövde oyunun kuralı: yük yürüyüşü kısaltmaz, yalnız basan çıkar
            Topical("firstCarrier",Loc.N("YÜK"),Loc.N("Kasadaki yükü bir uzman taşıyor. Yük çıkmadan baskın kazanılmaz. Taşıyan düşerse yük yerde kalır: üstüne yürüyen uzman alır."),c=>c.RaidCarrier,null),
        };
        static PlanningTutorialStep Wait(string id,string title,string body,Func<PlanningTutorialContext,bool> done)=>new PlanningTutorialStep{Id=id,Title=title,Body=body,Done=done};
        static PlanningTutorialStep Topical(string id,string title,string body,Func<PlanningTutorialContext,bool> topic,Func<PlanningTutorialContext,bool> done)=>new PlanningTutorialStep{Id=id,Title=title,Body=body,Done=done,Topic=topic};
        public static int IndexOf(string id)=>Array.FindIndex(Steps,s=>s.Id==id);

        /// <summary>2026-11-24'ten önceki adım dizisi (kayıtlı rehber yalnız dizin taşıyordu): eski dizin bu tablodan kimliğe çevrilir; eski
        /// tek "raid" adımı ilk baskın adımlarının başına düşer (ilerleyiş durumdan geçer).</summary>
        static readonly string[] LegacyIds={"intro","board","person","assign","gear","slip","order","raidSelect","raidMove","raidAbility","raidTurn","raidBoard",
            "result","report","rest","print","file","goal","watch","event","decide","door","stamp","exposure","switch","go"};
        /// <summary>
        /// Kayıtlı rehberin devam adımı (<c>SiginakTutorial.Resume</c>): kimlik akıştaysa onun dizini; akıştan çıkan çok odalı bir adımsa
        /// (<see cref="RetiredIds"/>, Ek5-S30) hedef adımı (raidTarget; eski dizin başka bir adıma düşerdi); kimlik yoksa ya da tanınmıyorsa
        /// eski dizinin karşılığı (<see cref="FromLegacyIndex"/>).
        /// </summary>
        public static int ResumeIndex(string id,int legacyIndex)
        {
            if(id!=null&&KnownIndex(id) is int at)return at;
            return FromLegacyIndex(legacyIndex);
        }
        /// <summary>Kimliğin bugünkü dizini: akıştaysa kendisi, çok odalı eski adımsa hedef adımı, eski konu adımıysa kapanış; tanınmıyorsa null.</summary>
        static int? KnownIndex(string id)
        {
            int at=IndexOf(id);if(at>=0)return at;
            if(Array.IndexOf(RetiredIds,id)>=0)return IndexOf("raidTarget");
            if(Array.IndexOf(TopicIds,id)>=0)return IndexOf("go");
            return null;
        }
        /// <summary>Eski dizinin bugünkü karşılığı (bilinmiyorsa 0).</summary>
        public static int FromLegacyIndex(int i)=>i>=0&&i<LegacyIds.Length?KnownIndex(LegacyIds[i])??0:0;
        public static readonly int RaidIndex=IndexOf("raidBoard");
        /// <summary>Öğretici baskının senaryo adımı (Ö-K2); rehberin girdi kapısı buraya dek kurulu.</summary>
        public static readonly int ScriptIndex=IndexOf("raidScript");
        /// <summary>İlk vardiyadan sonraki ilk adım (hedef satırı).</summary>
        public static readonly int GoalIndex=IndexOf("goal");
        public int Index{get;private set;}
        public bool Finished{get;private set;}
        public PlanningTutorialStep Current=>Finished?null:Steps[Index];
        /// <summary>"İlk kez" notu açılabilir mi: önce tahta notu (raidBoard) onaylanır (Ek5-S85 b), ilk vardiya bitince hiç açılmaz.</summary>
        public bool FirstNotesOpen=>!Finished&&Index>RaidIndex&&Index<GoalIndex;
        public PlanningTutorialFlow(int index=0){Index=Math.Max(0,Math.Min(Steps.Length-1,index));}
        public bool Update(PlanningTutorialContext c)
        {
            if(Finished||c.Blocked)return false;int before=Index;
            // Oyuncu rehberden önce sefere çıktıysa pano bilgisi savaşın üstünde beklemez.
            if(c.RaidOrdered&&Index<RaidIndex)Index=RaidIndex;
            // İlk vardiya dosyalandıysa ilk vardiyanın adımları geçmiştir (rapor görülmeden kapanan vardiya da).
            if(c.Day>0&&Index<GoalIndex)Index=GoalIndex;
            while(!Finished)
            {
                if(Current.Info){if(Current.Done!=null&&Current.Done(c)){Next();continue;}break;}
                if(!Current.Done(c))break;
                Next();
            }
            return before!=Index||Finished;
        }
        public void Acknowledge(){if(!Finished&&Current.Info)Next();}
        public void Skip()=>Finished=true;
        void Next(){if(Index+1>=Steps.Length)Finished=true;else Index++;}

        // ---------------------------------------------------------------- gösterim (yalnız okur)

        /// <summary>
        /// Adımın gösterilecek metni (o dilde): yer tutucular canlı değerlerle doldurulur (hedef satırı, yolluk, ifşa eşiği, son
        /// şalterin en erken vardiyası). Simülasyonu yalnız okur.
        /// <para>
        /// Tesis aşama 17 ve tek kip: tablodaki slip, order, raidSelect, raid ve go gövdeleri tesis metnidir (eski tek tahtanın
        /// metinleri kalktı). Öbür adımların tablodaki gövdesi "alt bayraksız metin"dir; tesisin hâline göre konuşan adımlar onun
        /// tesiste de geçerli dersini silmez: raidMove ve raidAbility alt bayraksız metnin sonuna kısa bir tesis notu ekler
        /// (<see cref="WithNote"/>); goal, exposure ve report geçerli dersleri koruyan tek metindir, artık doğru olmayan cümleyi (eşikte
        /// anlık karşı saldırı) taşımaz. Henüz anlamı olmayan bilgi koşula bağlıdır: önlem notu yalnız yürürlükte önlem varken
        /// (<see cref="Simulation.Countermeasures"/>) çıkar; ilk baskının sonucunda sunucu ödülü olamayacağı için (ilk kanat ikmal
        /// kanadıdır) result adımı tablodaki metindir. Alt bayrağı (<c>facilityTitlesEnabled</c>, <c>facilityDefenseEnabled</c>,
        /// <c>infiltratorFieldEnabled</c>, <c>facilityCountermeasures</c>) kapalı adım alt bayraksız metne döner; adım dizisi değişmez.
        /// </para>
        /// </summary>
        public static string BodyText(PlanningTutorialStep s,Simulation sim)
        {
            if(s==null)return "";
            var b=sim?.B;
            // Bazı adımlar tesisin hâline göre konuşur; alt bayrağı kapalı adım (ya da simülasyonsuz çağrı) tablodaki alt bayraksız metne döner
            if(b!=null)
            {
                switch(s.Id)
                {
                    // Baskın adımlarının eki tek cümledir: gövdenin iki cümlesiyle üç cümle ve dört satır sınırında kalır (Ek5-S118 a).
                    // Sürükleme bir tesis hamlesidir (E): uzman düşerse yanındaki onu kapıya taşır. Ek 5 (Ek5-A7a düzeltme, Ek5-S7 c): tek oda,
                    // GEÇ ve dönüşte toplama yok; kapı kaçışta açılır, kapıya varan gövde sürükleyenle çıkar (eski metin tabloda)
                    case "raidMove": return WithNote(s,Loc.T("Yanındaki biri düşeni kapıya sürüklesin: kaçışta ikisi de çıkar."));
                    // Kayıt 27'den beri tur sınırı yok: eski ek ("tur sayacını kolla") tabloda kalır
                    case "raidAbility": return WithNote(s,Loc.T("Levye donanımı sabote eder; makineyi de vurup iter."));
                    // Öğretici baskın (Ö-K1): rehberli harekâtın ilk baskını eğitim odasında; oda teybe kaydedilmez (fiş metni ona göre)
                    case "slip" when b.guidedCampaign==1&&sim.S.Raids==0: return Loc.T("Masadaki haritaya tıkla. Görev fişi hedefi, bedeli ve kazanılacak kaynakları gösterir. Rehberli harekâtın ilk baskını eğitim odasında geçer: rehber her hamleyi tek tek gösterir.");
                    case "raidBoard" when sim.S.Raid?.Params.Tutorial==true: return TutorialBoardBody;
                    case "raidTurn" when sim.Countermeasures.Count>0: return WithNote(s,Loc.T("YZ taktiklerine önlem öğrendi; plandaki kırmızı işaretlere bak."));
                    case "report" when b.facilityTitlesEnabled: return Loc.T("Operasyon raporunda kişi sonuçlarını ve kazançları oku; sağ dönenler yaptıkları işlerle unvan kazanabilir. Raporu EVRAK'a kaldırıp masaya dön.");
                    case "goal" when b.facilityDefenseEnabled: return Loc.F("Bütün sektörleri al: son şalter açılır, finali o başlatır. Kaybettirenler: GÜVEN 0'da direniş dağılır, İFŞA eşikte konum çözülür, açlıkla sığınak eksik kalırsa terk edilir. ALARM eşikte YZ bir kanadı kuşatır: SAVUN ya da BIRAK; bırakılan kanat düşer, güven azalır.\n{0}",GoalLine(sim));
                }
            }
            switch(s.Id)
            {
                case "goal":return Loc.F(s.Body,GoalLine(sim));
                // Kayıt 22: iyileşme denge değerlerinden (Boşta boardRestHeal, görev boardDutyHeal)
                case "rest":return Loc.F(s.Body,b?.boardRestHeal??1,b?.boardDutyHeal??1);
                case "develop":return Loc.F(s.Body,b?.boardDevelopShifts??3);
                case "reserve":return Loc.F(s.Body,OrderInputs(sim));
                default:return Loc.T(s.Body);
            }
        }

        /// <summary>
        /// Öğretici baskının notları (Ö-K2), senaryonun adımlarıyla aynı sırada (<see cref="TutorialRoom.Script"/>): başlık ve en çok üç kısa
        /// cümle (Ek5-S118 a). Kurallar Core'unkiler: sabotaj vurup iter, duvara çarpan da hasar alır; kanca 1 hasar verir ve bir kare çeker;
        /// EMP düz hatta 2–5 kare ötesini vurur, dört yanındakileri iter; kasayı açan yükü taşır ve kaçış başlar.
        /// </summary>
        /// <summary>Öğretici baskında tahta adımının metni (eğitim odası; <see cref="BodyText"/>, notun sığma testi de okur).</summary>
        public static string TutorialBoardBody=>Loc.T("Eğitim odası: yerler sabit. Üç telsiz istasyonunu koru, kasayı aç ve yükle kapıdan çık. Rehber her hamleyi gösterir; yalnız işaretli hamle işler.");
        public static readonly (string Title,string Body)[] ScriptNotes={
            // Kayıt 28 (21 Aralık 2026): roller ve tuş adları kalktı; notlar kişiyi senaryodaki işiyle (eğitim odası yeteneği cep sırasıyla verir:
            // Sabotaj, EMP atışı, Kanca; oyuncu kitleri yer değiştirmiş olabilir, kit adı söylenmez) ve işaretli taşla anlatır, yetenek kartın satırından kurulur. Sabotaj ikmal görevinde de kendi adını taşır; kasa satırı herkesin İkmal alma'sıdır
            (Loc.N("SABOTAJ: YAKLAŞ"),Loc.N("İşaretli taşa tıkla: sabotaj yapacak kişi. Mavi kareler yürüyebileceği yerlerdir. İşaretli kareye tıkla: dronun yanı.")),
            (Loc.N("SABOTAJ"),Loc.N("Kartta Sabotaj satırına, sonra drona tıkla. Sabotaj vurur ve iter; duvara çarpan bir hasar daha alır. Dron düşer.")),
            (Loc.N("KANCA: HİZAYA GİR"),Loc.N("İşaretli taşa tıkla: kanca atacak kişi. İşaretli kareye yürü: robotla aynı sıraya gelir.")),
            (Loc.N("KANCA"),Loc.N("Kartta Kanca satırına, sonra robota tıkla. Kanca 1 hasar verir ve robotu yanına kadar çeker: istasyondan uzaklaşır.")),
            (Loc.N("EMP: HATTA GİR"),Loc.N("İşaretli taşa tıkla: EMP atacak kişi. İşaretli kareye yürü. EMP düz hatta 2–5 kare ötesini vurur; aradaki engel sorun değil.")),
            (Loc.N("EMP ATIŞI"),Loc.N("Kartta EMP atışı satırına, sonra robota tıkla. Atış ortadakini vurur, dört yanındakileri iter. Robot düşer.")),
            (Loc.N("EMRİ İLET"),Loc.N("Bu turun hamleleri bitti. EMRİ İLET'e bas: sıra makinelere geçer, sonra yeni tur başlar.")),
            (Loc.N("KASAYA YÜRÜ"),Loc.N("Sabotaj yapan kişiyi seç ve kasanın yanındaki işaretli kareye yürü.")),
            (Loc.N("KASAYI AÇ"),Loc.N("Kartta İkmal alma satırına, sonra kasaya tıkla. Açan kişi yükü taşır ve kaçış başlar: kapı açılır.")),
            (Loc.N("EMP: KAPIYA YÜRÜ"),Loc.N("EMP atan kişiyi seç ve kapı karesine yürü. Kapıya basan kişi kapıda durur.")),
            (Loc.N("EMP: ÇIK"),Loc.N("Kartın en üstündeki Çık satırına tıkla: kişi tesisten çıkar. Çıkan kişi makinelere hedef olmaz.")),
            (Loc.N("KANCA: KAPIYA YÜRÜ"),Loc.N("Kanca atan kişiyi seç ve öbür kapı karesine yürü.")),
            (Loc.N("KANCA: ÇIK"),Loc.N("Kartta Çık satırına tıkla.")),
            (Loc.N("EMRİ İLET"),Loc.N("Kasayı açan kişinin bu turdaki hakkı bitti. Emri ilet; sonraki turda yükle çıkacak.")),
            (Loc.N("YÜKLE KAPIYA YÜRÜ"),Loc.N("Yükü taşıyan kişiyi seç ve kapı karesine yürü.")),
            (Loc.N("YÜKLE ÇIK"),Loc.N("Kartta Çık satırına tıkla. Yük onunla çıkar, baskın kazanılır.")),
        };

        /// <summary>Öğretici baskının sıradaki notu (eğitim odasında, raidScript adımında); yoksa null.</summary>
        public static (string Title,string Body)? ScriptNote(PlanningTutorialStep s,PlanningTutorialContext c)=>
            s?.Id=="raidScript"&&c!=null&&c.TutorialRaid&&c.ScriptAt>=0&&c.ScriptAt<ScriptNotes.Length?ScriptNotes[c.ScriptAt]:((string,string)?)null;

        /// <summary>
        /// Rehberin girdi kapısı öğretici baskında (Ö-K2, <see cref="RaidDataSource.GuideGate"/>): <paramref name="scriptOpen"/> değilse (tahta ve
        /// niyet notları okunurken) hiçbir girdi işlemez; açıksa yalnız senaryonun sıradaki adımı (<see cref="TutorialRoom.Progress"/>): adımın
        /// uzmanını seçmek, yürüyüşte işaretli kareye yürümek, yetenekte Q ve işaretli hedef, çıkışta kartın Çık satırı, tur sonunda emri iletmek. Senaryo bittiyse ya da
        /// tahta yoksa serbest. Yalnız okur.
        /// </summary>
        public static bool ScriptAllows(Baskin.BState B,bool scriptOpen,RaidDataSource.GuideInput kind,Baskin.Unit u,UnityEngine.Vector2Int tile)
        {
            if(B==null)return true;
            if(!scriptOpen)return false;
            int at=TutorialRoom.Progress(B);if(at>=TutorialRoom.Script.Count)return true;
            var s=TutorialRoom.Script[at];
            bool mine=u!=null&&u.Side=='p'&&!s.IsEnd&&u.Slot==s.Slot&&Baskin.IsSpecialist(u);
            switch(kind)
            {
                case RaidDataSource.GuideInput.Select:return mine;
                case RaidDataSource.GuideInput.Move:return mine&&s.Kind==TutorialRoom.Step.Walk&&tile.x==s.X&&tile.y==s.Y;
                case RaidDataSource.GuideInput.Arm:return mine&&s.Kind==TutorialRoom.Step.Ability;
                case RaidDataSource.GuideInput.Use:return mine&&s.Kind==TutorialRoom.Step.Ability&&tile.x==s.X&&tile.y==s.Y;
                case RaidDataSource.GuideInput.EndTurn:return s.IsEnd;
                // 22 Aralık 2026: kapıdan çıkış kartın Çık satırıyla (kapıya basan kendiliğinden çıkmaz)
                case RaidDataSource.GuideInput.Exit:return mine&&s.Kind==TutorialRoom.Step.Exit;
                default:return false;
            }
        }

        /// <summary>Açık iş emrinin (yoksa zırh plakasının) girdileri, o dilde: "2 metal, 1 kumaş". Simülasyonu yalnız okur.</summary>
        public static string OrderInputs(Simulation sim)
        {
            if(sim?.Board==null)return "";
            var recipes=sim.BoardRecipes;var order=sim.Board.Orders.FirstOrDefault();
            var recipe=recipes.FirstOrDefault(r=>r.Id==(order?.RecipeId??"armor"));
            if(recipe==null)return "";
            return string.Join(", ",recipe.Inputs.Select(i=>i.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+PlanningBoardData.MaterialName(i.Kind).ToLowerInvariant()));
        }

        /// <summary>Adımın ya da "ilk kez" notunun başlığı (o dilde). YÜK'ün İngilizcesi notta THE LOAD, öbür yerlerde CARGO.</summary>
        public static string TitleText(PlanningTutorialStep s)=>s.Id=="firstCarrier"?DeskLoc.Instance.Ctx("guide","YÜK"):Loc.T(s.Title);

        /// <summary>Alt bayraksız metin ve arkasından tesis notu (aynı paragraf): metnin tesiste de geçerli dersleri korunur.</summary>
        static string WithNote(PlanningTutorialStep s,string note)=>Loc.F("{0} {1}",Loc.T(s.Body),note);

        /// <summary>
        /// Hedef satırı (ONERILER Ö4): kazanmanın sayacı (alınan sektör / bütün sektörler) ve kaybettiren üç sayaç (güven, alarm/eşik,
        /// ifşa/eşik). Sayaçlar odadaki göstergelerin okuduğu değerlerdir.
        /// </summary>
        public static string GoalLine(Simulation sim)
        {
            if(sim?.S?.Liberation==null)return "";
            var regions=sim.S.Liberation.Regions;
            int total=regions.Sum(r=>r.Sectors.Count),taken=regions.Sum(r=>r.CapturedCount);
            int exposure=sim.Shelter?.Exposure??0;
            return Loc.F("HEDEF · sektör {0}/{1} · güven {2} · alarm {3}/{4} · ifşa {5}/{6}",taken,total,sim.S.Trust,
                Loc.Num(sim.S.Alarm,"0.#"),Loc.Num(sim.B.liberationAlarmThreshold,"0.#"),exposure,sim.B.exposureThreshold);
        }
    }
}
