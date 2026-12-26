using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    public interface IRaidDataSource { RaidViewModel Current { get; } event Action<RaidViewModel> Changed; }
    public interface IRaidCommands
    {
        void SelectUnit(char letter); void ClearSelection();
        void HoverTile(Vector2Int tile); void ClearHover();
        void MoveSelectedTo(Vector2Int tile); void ArmAbility(); void UseAbilityOn(Vector2Int tile);
        void Undo(); void EndTurn(); void CancelPending(); void SpeedUpMachines(bool on);
        void RequestRetreat(); void ToggleLog(); void ToggleRules(); void ContinueToReport();
        /// <summary>Tesis hamlesi (aşama 7): E sıradaki kullanılabilir hamleyi kurar, sonuncudan sonra kip kapanır; kart satırına tık
        /// o hamleyi kurar (kurulu satıra yeniden tık kapatır). Örnek tahtada etkisiz.</summary>
        void ArmAction(); void ChooseAction(int index);
        /// <summary>Tesis aşama 9: kartsız ya da dördüncü karttaki uzman olmayan birimi (köpek, tutsak) birim kimliğiyle seçer; aynı
        /// köpek seçiliyken çağrılırsa tahtadaki sıradaki köpeğe geçer. Örnek tahtada etkisiz. Varsayılan gövde: eski uygulayıcılar
        /// (test sahteleri) değişmeden derlenir.</summary>
        void SelectUnitId(int id) { }
        /// <summary>Tab (Ek5-E5b): kadroda sıradaki kişiyi seçer, köpekten sonra başa döner; kimse seçili değilken ilkini. Varsayılan gövde
        /// yukarıdaki gibi.</summary>
        void SelectNextUnit() { }
        /// <summary>Tesis aşama 9: R seçili uzmanın ekipman eylemini kurar, kullanılabilir eylemler arasında döner (örme seti: tel →
        /// kalas → kapalı); kart satırına tık aynısını yapar. E ve altı hamle değişmez. Örnek tahtada etkisiz.</summary>
        void ArmGear() { }
        void ChooseGear(int index) { }
        /// <summary>Kayıt 28: kartın yetenek satırına tık (kişinin kitlerinin yetenekleri, bitişik kasada İkmal alma); kurulu satıra yeniden tık
        /// kapatır. Varsayılan gövde: eski uygulayıcılar Q gibi davranır.</summary>
        void ChooseAbility(int index) => ArmAbility();
        /// <summary>22 Aralık 2026: kartın Çık satırına tık (<see cref="RaidViewModel.ExitRow"/>): kapıda duran seçili kişi çıkar. Varsayılan
        /// gövde: eski uygulayıcılarda etkisiz.</summary>
        void EnterGate() { }
        /// <summary>Ek5-I6a: KURALLAR kartının sayfası; room ikincisi (BU ODADA). Kart kapalıyken etkisiz.</summary>
        void TurnRules(bool room) { }
        /// <summary>Baskına giriş geçişi oynuyor (SonSalter_BaskinGecisi §7): HUD tuş okumaz, haber şeridi beklemede kalır. Varsayılan gövde:
        /// eski uygulayıcılarda geçiş yok.</summary>
        bool IntroPlaying => false;
    }
    [Serializable] public sealed class RaidTeamModel
    {
        /// <summary>Letter: seçim anahtarı (kayıt 28'de kadro sırası '1'–'3', eski türde rolün harfi); Initial: kartta ve taşta görünen harf
        /// (kişinin adının baş harfi; null ise Letter); PortraitKey: kartın diskindeki portrenin adı (kişisizde null).</summary>
        public char Letter; public string Initial, PortraitKey; public string Name; public int Hp, Max, MoveRange, Power; public string Equipment;
        /// <summary>Seçili kişi kartının iki satırı (Ek5-E5a): ad tek başına (kişisizde rol, köpekte “Köpek”, tutsakta makinenin adı) ve altındaki
        /// rol (yedekte “· YEDEK”, köpekte sahibi, tutsakta kalan turu; yoksa boş).</summary>
        public string Person, Role;
        /// <summary>İkmal yükünü taşıyor (kartta sandık ve YÜK).</summary>
        public bool Carrying;
        /// <summary>Seçili kişi kartının damgası (Ek5-E5b; gösterilen dilde): KİLİTLİ; yoksa null.</summary>
        public string Stamp;
        /// <summary>Tesis aşama 9: uzman olmayan birimin kimliği (dördüncü kart: köpek; 0 ise harfle seçilen uzman) ve köpek kartı mı
        /// (istatistik satırında GÜÇ yok, hak satırı HAREKET + KOMUT). Örnek tahtada 0 / false.</summary>
        public int UnitId; public bool Dog;
        /// <summary>Out: kaçışta çıkıştan tahliye edildi.</summary>
        public bool Selected, Move, Ability, Armed, Down, Warn, Out;
        /// <summary>Zırh plakası (ilk hasarı karşılar); yedek uzman (acemi); baskına çıkmadı (sığınakta yaralı).</summary>
        public int Armor; public bool Rookie, Absent;
        /// <summary>Kilit niyetinin hedefindeyse “KİLİT TEHDİDİ · #n”; kartın hak satırı yerine kırmızı (Revizyon 2 · S6c).</summary>
        public string Threat;
        /// <summary>Önceki bir tesis odasında düştüyse “DÜŞTÜ · PAFTA n” (Down ile); null ise kart bugünkü “DÜŞTÜ”yü yazar. Örnek
        /// tahtada hep null.</summary>
        public string DownText;
    }
    [Serializable] public sealed class RaidTargetModel
    {
        public string Name, Thumb; public int Hp, Max; public bool Armor, Broken;
        /// <summary>Paftadaki kare adı (“F4”).</summary>
        public string Cell;
        /// <summary>Kırık satırın damgası (tesis donanımı: KIRILDI, vana KAPANDI); null ise damga Broken'dan okunur. Max 0 olan satır
        /// (tesis odasının geçidi) can taşımaz. Örnek tahtada Stamp hep null, Max hep &gt; 0.</summary>
        public string Stamp;
    }
    [Serializable] public sealed class RaidCardRow
    {
        public string Icon, Text, Detail; public bool Good, Used, Armed;
        /// <summary>Seçili kişi kartının sağındaki kısa değer (Ek5-E5a; “4 kare”, “menzil 2–5”); boşsa yok. Uzun açıklama
        /// <see cref="Detail"/>'de kalır, kart onu yazmaz.</summary>
        public string Value;
        /// <summary>Hamle kutusunun köşesindeki sayı (<see cref="RaidPersonRowView"/>): menzil “2–5”, bitişik kare “1”, ekipmanda “×2”; boşsa yok.</summary>
        public string Reach;
        /// <summary>Kartta <see cref="Text"/>'in yerine yazılan ad: ekipman kuruluyken eylemi (“Kalas kur”); boşsa Text.</summary>
        public string Label;
        /// <summary>Used satırının hakkı bu tur kullanıldı (kartta üstü çizili); değilse satır şimdi kullanılamıyor (kartta kesik çerçeve).</summary>
        public bool Spent;
        /// <summary>Hamle penceresi (<see cref="RaidMovePopupView"/>): hamlenin kimliği (boşsa pencere açılmaz), adı ve en çok iki kısa etkisi.</summary>
        public string Move, MoveTitle; public string[] MoveLines = Array.Empty<string>();
        /// <summary>Pencerenin canlandırması <see cref="Move"/>'dan başkaysa kimliği (pusuda kişinin kitininki); boşsa Move.</summary>
        public string MoveClip;
    }
    /// <summary>BU ODADA satırının simgesi: bölgenin özelliği, tehdidi, makine, akılda tutulacak.</summary>
    public enum RaidRoomRuleIcon { Region, Threat, Machine, Lesson }
    [Serializable] public sealed class RaidRoomRule { public RaidRoomRuleIcon Icon; public string Text; }
    /// <summary>BU ODADA'nın bir bölümü (<see cref="RaidRoomRulesView"/>; Ek5-I6a): başlığı ve satırları.</summary>
    [Serializable] public sealed class RaidRoomRuleGroup { public string Head; public RaidRoomRule[] Rows = Array.Empty<RaidRoomRule>(); }
    /// <summary>İnceleme kartındaki şeyin türü: başlığın ve can karelerinin rengi. Plain nötr (kare, engel, donanım, kasa), Ai makine ve YZ dolabı,
    /// Own ekip, Station telsiz istasyonu (ekibin renginde, simgesiyle).</summary>
    public enum RaidInspectTone { Plain, Ai, Own, Station }
    /// <summary>Üstüne gelinen karenin kartı (<see cref="RaidInspectCardView"/>).</summary>
    [Serializable] public sealed class RaidInspectorModel
    {
        public string Title; public int Hp, Max;
        /// <summary>Vuruş önizlemesinde can karelerinin okla yazılan yeni sayısı (“CAN 2 → 1”); -1: önizleme yok.</summary>
        public int HpAfter = -1;
        public RaidInspectTone Tone;
        /// <summary>Kuralın karesi: kartın sol şeridinin rengi (tasarımın A kareleri; kuralın <c>mark</c>'ı); null: şerit yok. Rengi kural verir (Ek5-G7).</summary>
        public Color? Rule;
        /// <summary>Ek5-G7: kuralın kartında başlığın rengi (kuralın <c>uiText</c>'i, sa8.js:85 <c>titleC</c>); null: başlık tonundan (<see cref="Tone"/>).</summary>
        public Color? RuleTitle;
        /// <summary>Wrench: bakım robotu (başlıkta anahtar). Armored: darbe ona işlemez ya da ilkini zırhı karşılar (can karelerinin yanında kalkan).</summary>
        public bool Wrench, Armored;
        /// <summary>Küçük resmin adı (<see cref="RaidThumbLibrary"/>): makinede ve nesnede <c>thumb_*</c>, kişide ve köpekte <c>figur_*</c>.</summary>
        public string Thumb;
        /// <summary>Win: hamle baskını kazandırır (son uzman çıkar). Ek 5 (Ek5-E6a): damgası kalktı, veri durur.</summary>
        public bool Win, IsLootMission; public RaidCardRow[] Rows = Array.Empty<RaidCardRow>();
    }
    /// <summary>Telsiz kaydının satırı. Turn: yazıldığı tur (0: açılıştan önce, ilk tur sayılır).</summary>
    [Serializable] public sealed class RaidLogModel { public string Text,Kind; public int Turn; }
    /// <summary>Saha günlüğündeki satırın hâli: makine evresinde şimdi oynayan, biten (üstü çizili), sıradaki; bütün kayıtta bu turun satırı, önceki
    /// turların satırı, YZ'nin ele geçirdiği satır.</summary>
    public enum RaidFieldLogTone { Now, Done, Next, Turn, Old, Ai }
    [Serializable] public sealed class RaidFieldLogLine { public string Text; public RaidFieldLogTone Tone; }
    /// <summary>Saha günlüğünün içeriği (<see cref="RaidFieldLogView"/>; Ek5-E9). Record: oyuncunun açtığı bütün kayıt (sarar, kayar); değilse makine
    /// evresinin en çok üç kısa satırı.</summary>
    [Serializable] public sealed class RaidFieldLogModel { public bool Record; public RaidFieldLogLine[] Lines=Array.Empty<RaidFieldLogLine>(); }
    /// <summary>Sonuç kartının satırı (<see cref="RaidResultCardView"/>): ad solda, değer sağında.</summary>
    [Serializable] public sealed class RaidResultRow { public string Label,Value; }
    /// <summary>Onay panelinin satırı (Ek5-E10): Text, ardından Strong kalın; biri boş olabilir.</summary>
    [Serializable] public sealed class RaidConfirmLine { public string Text,Strong; }
    /// <summary>Olay şeridinin haberleri (Ek5-V227): uyanan ya da kurulan makineler, savunmada dalga ve barikat turu, reddedilen oda raporu.</summary>
    public enum RaidEventKind { Wake, Wave, Barricade, Rejected }
    /// <summary>Olay şeridinin haberi (<see cref="RaidEventStripView"/>; Ek5-E11). Count makine sayısı, Wave dalganın numarası, Reason raporun ret nedeni; Text her
    /// yayımda gösterilen dilde yazılır.</summary>
    [Serializable] public sealed class RaidEventModel { public RaidEventKind Kind; public int Count,Wave; public string Reason,Text;
        /// <summary>Tehdit değil: kırmızı yazılmaz.</summary>
        public bool Calm=>Kind==RaidEventKind.Barricade; }
    /// <summary>Telsiz istasyonu: canı ve karesi (“C3”). Canı bitince yıkılmıştır; üçü de yıkılırsa baskın kaybedilir.</summary>
    [Serializable] public sealed class RaidStationModel { public int Hp,Max; public string Cell; public bool Broken=>Hp<=0; }
    /// <summary>Emrin onayında hakkı duran birim. Gate (22 Aralık 2026): kapıda duruyor, çıkmadı.</summary>
    [Serializable] public sealed class RaidUnusedModel { public char Letter; public string Name; public bool Move,Ability,Gate; public int ThreatOrder; }
    [Serializable] public sealed class RaidViewModel
    {
        public bool Finished,Success,IsLootMission;
        /// <summary>Baskının odası, büyük harfle (“UPS ODASI”); harekât dışında boş. Ek 5 (Ek5-B6b): görev formu kalktı, veri durur.</summary>
        public string Place;
        /// <summary>Konum verisi (Ek 5, Ek5-B6b: konum kartı kalktı, veri durur): gerçek bina ve kampanyanın sektör/vardiya numarası.</summary>
        public int BlueprintSheet, BlueprintShift;
        /// <summary>Tesis baskınında kanadın numarası. Örnek tahtada 0.</summary>
        public int BlueprintWing;
        /// <summary>Ekipte Sedye var (saldırıda; Ek5-S76 a): kurallar kartının düşen satırı onu anlatır. Savunmada ve örnek tahtada false.</summary>
        public bool Stretcher;
        /// <summary>Tesis aşama 11: savunma baskını (konum verisinde ve oyun kipinde). Saldırıda ve örnek tahtada false.</summary>
        public bool BlueprintDefense, Defense;
        /// <summary>Tesis aşama 11 (savunma): geri çekilme onayının metni ve kurallar kartının kazanma satırının yerine savunma bölümü. Boşsa
        /// bugünkü metinler.</summary>
        public string RetreatBody, RulesDefense;
        public string BlueprintBuilding, CrateContents;
        /// <summary>Kaçış sürüyor (kasa alındı ya da hedef kırıldı): bütün ekip girişten çıkmalı, geri çekilme yok. CargoLost:
        /// malzemeyi taşıyan Teknisyen düştü.</summary>
        public bool Escaping, CargoLost, CanRetreat;
        /// <summary>Sonuç kartı (Ek5-E12b): üst yazı (“BASKIN · V.014”), damga (“SEKTÖR GERİ ALINDI”), üç satır.</summary>
        public string ResultHead,ResultTitle;
        public RaidResultRow[] ResultRows=Array.Empty<RaidResultRow>();
        public RaidLogModel[] Log=Array.Empty<RaidLogModel>();
        /// <summary>Sol alttaki saha günlüğü; kapalıyken null. Açıkken seçili kişinin kartı gizlidir (Ek5-V215: sol altta tek panel).</summary>
        public RaidFieldLogModel FieldLog;
        /// <summary>Bu tahtanın olay şeridi haberleri, oluş sırasıyla; yalnız sona eklenir, yeni tahtada yeni listedir (şerit nerede kaldığını buradan bilir).</summary>
        public List<RaidEventModel> Events;
        /// <summary>Kalkana dek duran haber (reddedilen oda raporu); yoksa null.</summary>
        public RaidEventModel EventHeld;
        /// <summary>Emrin onayında, hakkı duran uzmanlar.</summary>
        public RaidUnusedModel[] Unused=Array.Empty<RaidUnusedModel>();
        /// <summary>Yürüyebilen, yeteneği duran ya da kapıda bekleyen kişilerin sayısı (EMRİ İLET'in altındaki “2 kişi daha oynayabilir”); yalnız oyuncunun evresinde.</summary>
        public int CanStillPlay;
        /// <summary>Oynanan tur. Baskının tur sınırı yoktur (20 Aralık 2026).</summary>
        public int Turn;
        /// <summary>Korunan telsiz istasyonları (<see cref="RaidStationPanelView"/>), tahtanın açılışındaki sırayla; yıkılan da listede kalır.</summary>
        public RaidStationModel[] Stations=Array.Empty<RaidStationModel>();
        /// <summary>Bölge olayının tur şeridi: [tur] o turun sonunda işleyen olay (yoksa null; olaysız baskında null dizi). Ek5-G7: geçmiş turlar da
        /// (o turda şeridin gösterdiği; tasarımda soluk çubuk); savunmada dalganın geliş turları. Dizi bu turun ötesindeki
        /// <see cref="Corrigible.Core.Baskin.TurnsAhead"/> turu da kapsar.</summary>
        public string[] TurnEvents;
        /// <summary>Ek5-G7 (ui7.js:33 <c>m.evC</c>): şeridin çubuğunun rengi, kuralın <c>uiMark</c>'ı; kural stili yoksa (savunma, eski olay)
        /// tasarımın varsayılanı (<c>rules.family.move.uiMark</c>, #9B6BE6). Olay yoksa null.</summary>
        public Color? TurnEventColor;
        /// <summary>O turların kutusundaki simge (<see cref="RaidThumbLibrary"/> adı, <c>dalga</c>); <see cref="TurnEventColor"/> ile dolar.</summary>
        public string TurnEventIcon;
        /// <summary>Ek5-G7: kural her turun sonunda işler (Robot kol; <c>rules.kaynak.everyTurn</c>): şeridin her turunda çubuk (tasarımın A12'si,
        /// "her tur çentikli"). Hep açık alan kuralları (oluk, su, soğuk, bant) değil: onlarda çubuk yok.</summary>
        public bool RuleAlwaysOn;
        /// <summary>Sivil güven: bu baskında kırılanlar düşülmüş hâli ve tavanı (tavan 0: harekâtsız önizleme, etiket SİVİL kalır).</summary>
        public int Trust, TrustMax;
        public bool Locked, AbilityArmed, CanUndo, EndConfirm, RetreatArmed, FastMachines, Paused, LogUnread;
        /// <summary><see cref="EndConfirm"/> emri değil, son kişinin Çık'ını onaylatıyor; <see cref="LeftBehind"/>: yerde kalacaklar.</summary>
        public bool LeaveConfirm; public string[] LeftBehind = Array.Empty<string>();
        /// <summary>Yayında (tesis aşama 5, belge §7.3): emir telsizle gitti (EMRİ İLET), gözcünün ilk rapor satırı henüz gelmedi. Ek 5
        /// (Ek5-B6b): telsiz masasının lambası kalktı, veri durur; kaynak bekletmez.</summary>
        public bool OnAir;
        /// <summary>Telsiz kutusunun satırları (RadioCaptionView; SonSalter_TelsizKonusmalari), oluş sırasıyla; yalnız sona eklenir, yeni tahtada yeni listedir.</summary>
        public List<RadioLine> Radio;
        /// <summary>Makine evresi oynuyor: kırmızı satır kapanmaz, yerine sıradaki gelir.</summary>
        public bool RadioHold;
        /// <summary>Kayda geçen paftalar: bu baskında girilip raporu dosyalanan ve planı bilinen (Core <c>FacilityKnown</c>) odalar, kayda
        /// geçiş sırasıyla. Ek 5 (Ek5-B6b): makaralı teyp kalktı, veri durur. Örnek tahtada boş.</summary>
        public int[] TapeSheets = Array.Empty<int>();
        public string Phase, OpenPanel, AbilityTip, Status;
        /// <summary>KURALLAR kartı ekranda. Sağ alta dek uzar: inceleme kartı o sırada gizlidir (Ek5-V233).</summary>
        public bool RulesOpen => OpenPanel == "rules" && !Finished;
        /// <summary>Kartın açık sayfası BU ODADA mı (Ek5-I6a); bölümleri <see cref="RoomRules"/>'ta, yalnız kart açıkken dolu.</summary>
        public bool RulesRoom;
        public RaidRoomRuleGroup[] RoomRules = Array.Empty<RaidRoomRuleGroup>();
        /// <summary>Bölge özelliğinin işareti (sprite adı; yoksa null) ve amaç satırı. Ek 5 (Ek5-B6b): görev formu kalktı, veri durur.</summary>
        public string TraitGlyph, Goal;
        /// <summary>Kablo kanalının bu binadaki adı (bina kiti, BASKIN-MEKANLARI Katman 6; çevrilmiş): kurallar kartının lejantında
        /// "Elektrikli kanal · bara kanalı". Varsayılan kitte (eğitim, örnek baskın) null: yalnız "Elektrikli kanal".</summary>
        public string CableName;
        /// <summary>Okunmamış telsiz satırı sayısı (TELSİZ düğmesindeki kırmızı yuvarlak).</summary>
        public int LogUnreadCount;
        /// <summary>Makine evresi: oynanan hamle ve toplam (Ek 5, Ek5-B6b: kilitli kâğıt kalktı, veri durur).</summary>
        public int MachineMove, MachineMoves;
        public RaidTeamModel[] Team = Array.Empty<RaidTeamModel>();
        public RaidTargetModel[] Targets = Array.Empty<RaidTargetModel>();
        public RaidTeamModel UnitCard; public RaidInspectorModel HoverCard;
        /// <summary>Ek5-G7: inceleme kartının şeridi (kuralın karesindeyse kuralın <c>mark</c>'ı) ve başlığının rengi (<c>uiText</c>); kart
        /// <see cref="RaidInspectorModel.Rule"/> ve <see cref="RaidInspectorModel.RuleTitle"/>'dan çizer (E6'nın kancası), bunlar onları okur.</summary>
        public Color? InspectStrip => HoverCard?.Rule;
        public Color? InspectTitleColor => HoverCard?.RuleTitle;
        public RaidCardRow[] UnitRows = Array.Empty<RaidCardRow>();
        /// <summary>22 Aralık 2026: seçili kişi kaçışta kapı karesinde duruyor ve çıkabiliyor: kartın en üstündeki Çık satırı (tık
        /// <see cref="IRaidCommands.EnterGate"/>); yoksa null. Kapıya basan kendiliğinden çıkmaz.</summary>
        public RaidCardRow ExitRow;
        /// <summary>Tesis odası (aşama 7): seçili uzmanın bu odada anlamlı hamleleri (kartta Hareket / yetenek / plaka satırlarının
        /// altında; kullanılamayan soluk, ayrıntısı nedeni), E fişinin satırı (kip kapalıyken E'nin kuracağı, açıkken kurulu satır; −1
        /// yok) ve hamle kipi açık mı. Örnek tahtada boş, −1, false.</summary>
        public RaidCardRow[] ActionRows = Array.Empty<RaidCardRow>();
        public int ActionKey = -1;
        public bool ActionArmed;
        /// <summary>Tesis aşama 9: seçili uzmanın ekipman satırı (0 ya da 1 satır; kartta plakadan sonra, hamlelerden önce), R fişinin
        /// satırı (0 kullanılabilir ya da kip açıkken; −1 yok) ve ekipman kipi açık mı. Örnek tahtada ve ekipmansız uzmanda boş, −1, false.</summary>
        public RaidCardRow[] GearRows = Array.Empty<RaidCardRow>();
        public int GearKey = -1;
        public bool GearArmed;
        /// <summary>Tesis odası: yük yerde (taşıyıcı düştü; kareye giren ilk ekip üyesi alır). Örnek tahtada false.</summary>
        public bool CargoOnFloor;
        public string[] Effects = Array.Empty<string>();
        public Vector2Int[] CollisionTiles = Array.Empty<Vector2Int>();
        public Vector2Int[] Moves = Array.Empty<Vector2Int>(), AbilityTargets = Array.Empty<Vector2Int>();
        /// <summary>Fare yürüyüş karesindeyken seçili birimin oraya yolu (başlangıç ve varış dahil; Core'un <c>Baskin.MovePath</c>'i);
        /// yoksa boş. Tahta bu yolu çizer, parça bu yoldan yürür.</summary>
        public Vector2Int[] MovePath = Array.Empty<Vector2Int>();
    }
}
