using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>Baskın sunumu ve geçici taktik durum. Canlı sonuç yalnız GameController üzerinden raporlanır.</summary>
    public abstract class RaidDataSource : MonoBehaviour, IRaidDataSource
    {
        [SerializeField] protected RaidBoard3D board;
        /// <summary>Tahta (yalnız okur).</summary>
        public RaidBoard3D Board => board;
        [SerializeField] protected RaidHudView hud;
        /// <summary>Baskının HUD'u.</summary>
        public RaidHudView Hud => hud;
        [SerializeField] protected SadeTheme theme;
        [SerializeField] protected RaidPreviewOverlay previewOverlay;
        [SerializeField] protected bool animateActions = true;
        [SerializeField] protected bool confirmUnusedActions = true;
        [Tooltip("Yalnız editörde: baskını bu bina kitiyle çiz (weu, eeu… ya da default); MapSeed 0'da da geçerli. Boşsa kit baskının " +
                 "bölgesinden (harekât baskını) ya da varsayılan (MapSeed 0).")]
        [SerializeField] protected string kitOverride;
        [Tooltip("Ek5-H2 (Ek5-S40 a): baskın kamerasının kadrajı; Yalpa'nın yatış turunda yuvarlanır (rules.yalpa.rollDeg). Boşsa kamera hep düz.")]
        [SerializeField] protected SadeRaidCameraFraming cameraFraming;
        /// <summary>Baskın kamerasının kadrajı (giriş geçişi kamerayı dokuya bağlar ve tahtayı ondan izdüşürür).</summary>
        public SadeRaidCameraFraming CameraFraming => cameraFraming;
        [Tooltip("Ek5-I7b (Ek5-S106 b): iki kat çözünürlük seçeneğini bu kameraya uygular (VideoPrefs.RaidDoubleScale). Boşsa seçenek etkisiz.")]
        [SerializeField] protected RaidShadowQuality renderQuality;
        public RaidViewModel Current { get; private set; }
        /// <summary>Baskının bina kiti (kit adları için, <see cref="RaidKitText"/>): tahta varsa tahtanın kiti, yoksa aynı kuralla
        /// (<see cref="RaidKitText.KitFor"/>); varsayılan kitte "default".</summary>
        public string KitId { get; private set; } = RaidKitText.Default;
        public event Action<RaidViewModel> Changed;
        public Baskin.BState State { get; protected set; }
        public char Selected { get; protected set; }
        public bool Armed { get; protected set; }
        /// <summary>Kayıt 28: kurulu yetenek (kişinin kitlerinden biri ya da <see cref="Baskin.CrateAbility"/>); kip kapalıyken null.</summary>
        public string ArmedAbility=>Armed?armedAbility:null;
        string armedAbility;
        /// <summary>
        /// Tesis hamlesi kipi (aşama 7): E ya da kart satırı seçili uzmanın bir hamlesini kurar; tahtadaki hedefe tık
        /// <see cref="Baskin.DoAction"/>'ı verir. Q, Esc, sağ tık, başka seçim, Z ve başarılı hamle kipi kapatır. Yetenek kipiyle
        /// (<see cref="Armed"/>) aynı anda açık olmaz. Örnek tahtada (Room null) hiç açılmaz.
        /// </summary>
        public bool ActionArmed { get; protected set; }
        string actionKind;int actionOther;
        /// <summary>Kurulu hamlenin türü (<see cref="Baskin.ActionKinds"/>) ve taşınacak gövde; kip kapalıyken null / 0.</summary>
        public string ActionKind=>ActionArmed?actionKind:null;
        public int ActionOther=>ActionArmed?actionOther:0;
        /// <summary>
        /// Tesis aşama 9: seçili uzman olmayan birim (köpek ya da tutsak; birim kimliği, 0 yok). Uzmanlar harfle (<see cref="Selected"/>)
        /// seçilir; ikisi aynı anda dolu olmaz. Aygıt seçilmez. Örnek tahtada hep 0.
        /// </summary>
        public int SelectedOther { get; protected set; }
        /// <summary>
        /// Tesis aşama 9: ekipman kipi (R ya da kartın ekipman satırı): seçili uzmanın ekipman eylemi kurulu; tahtadaki hedefe tık
        /// <see cref="Baskin.DoAction"/>'ı verir. Hamle kipiyle (<see cref="ActionArmed"/>) ve yetenek kipiyle aynı anda açık olmaz;
        /// onları kapatan her yer bunu da kapatır. Örnek tahtada (Room null) hiç açılmaz.
        /// </summary>
        public bool GearArmed { get; protected set; }
        string gearKind;
        /// <summary>Kurulu ekipman eylemi (<see cref="Baskin.GearActionKinds"/>); kip kapalıyken null.</summary>
        public string GearKind=>GearArmed?gearKind:null;
        /// <summary>Hamle ya da ekipman kipi açık (tahtaya tık eylemi verir); türü ve taşınacak gövde.</summary>
        bool Kip=>ActionArmed||GearArmed;
        /// <summary>Yetenek kartının en çok satırı (aşama 9, §3.1: 1080'de kartın tepesi durum panelinin altında kalır).</summary>
        public const int MaxCardRows=10;
        /// <summary>Kart katlandıysa (aşama 9) hamle satırının seçenek dizini (−1: "Diğer"); katlanmamışsa null (satır = seçenek).</summary>
        int[] actionRowMap;
        string KipKind=>GearArmed?gearKind:ActionArmed?actionKind:null;
        int KipOther=>GearArmed?0:ActionArmed?actionOther:0;
        /// <summary>Seçimi kaldırır (uzman ve uzman olmayan birim).</summary>
        void Deselect(){Selected='\0';SelectedOther=0;}
        protected bool confirm,retreat,fast,paused,unread=true;protected string panel;
        /// <summary>Açık onay (<see cref="confirm"/>) emrin değil, bu son kişinin Çık'ının (0: emrin); onay kapanınca anlamsızdır. firstPick: tahta
        /// açıldı, ilk kişi daha seçilmedi.</summary>
        int leaver;bool firstPick;
        /// <summary>KURALLAR kartının sayfası (Ek5-I6a): BU ODADA mı. Tahta boyunca hatırlanır, yeni tahtada ilk sayfa (Ek5-V417); kayda yazılmaz.</summary>
        bool rulesRoom;
        /// <summary>Telsiz kaydı en son açıldığında kayıtta kaç satır vardı (okunmamış sayısı).</summary>
        int seenLogs;
        protected bool resolving,executing;
        protected readonly List<(int x,int y,string kind,int max)> targetForms=new List<(int,int,string,int)>();
        /// <summary>Tahtanın açılışındaki telsiz istasyonları (kare ve dolu can): yıkılanın karesi boşalır, paneldeki yeri kalır.</summary>
        protected readonly List<(int x,int y,int max)> stationForms=new List<(int,int,int)>();
        Baskin.BState machineBefore;
        List<Baskin.IntentView> roster=new List<Baskin.IntentView>();
        readonly Dictionary<int,string> queue=new Dictionary<int,string>();
        /// <summary>Makine evresinde saha günlüğünün makineleri (Ek5-E9); evre dışında boş. phaseLogHidden: oyuncu çekmeceyi bu evre için kapattı.</summary>
        List<RaidFieldLogText.Machine> fieldLog=new List<RaidFieldLogText.Machine>();bool phaseLogHidden;
        int visibleLogs=int.MaxValue;
        /// <summary>Olay şeridinin haberleri (Ek5-E11, Ek5-V227), bu tahtanın; rejected: reddedilen oda raporu, yeniden denenene dek durur. Yalnız sunum.</summary>
        List<RaidEventModel> events=new List<RaidEventModel>();RaidEventModel rejected;
        /// <summary>“YAYINDA” (§7.3): emir telsizle gitti, gözcünün ilk raporu (<see cref="Reports"/> ya da makinelerin yer değiştirmesi) gelmedi. Yalnız sunum.</summary>
        bool onAir;
        /// <summary>Telsiz kutusunun satırları (SonSalter_TelsizKonusmalari; <see cref="RaidViewModel.Radio"/>): yalnız sona eklenir, yeni tahtada yeni
        /// listedir. opening: baskının ilk ekip satırı, geçiş bitince; machineLine: sırası gelen makinenin satırı (vuruş sağına yazılır); turnOver: EMRİ
        /// İLET'in satırı (sesi tam); newsFrom: hamleden ya da evreden önceki tahta, ekibin haberi için; exits: tahtadan çıkan uzmanlar, sırayla (geri
        /// alınan çıkış dönüşte sayılmaz). Kayda girmez.</summary>
        List<RadioLine> radio=new List<RadioLine>();RadioLine opening,machineLine,turnOver;int machineSpoken,newsActor;Baskin.BState newsFrom;readonly List<int> exits=new List<int>();
        void Say(RadioLine line){if(line!=null)radio.Add(line);}
        /// <summary>Hamlenin ya da evrenin canlandırması bitti: ekibin haberi (yoksa susar).</summary>
        void News(IReadOnlyList<Baskin.Fx> fx){if(newsFrom!=null)Say(RaidRadioNews.Of(fx,newsFrom,State,newsActor));newsFrom=null;}
        /// <summary>Satır ekrana yazıldı (ekibin satırı sırada bekleyebilir): emrin, ekibin ve makinenin her satırında telsiz konuşmalarından rastgele biri
        /// çalar (25 Aralık 2026; <see cref="SoundBank.raidVoices"/>); emirde mandalın sesi de.</summary>
        void RadioSpoken(RadioLine line){if(line.Silent)return;if(line.Voice==RadioVoice.Order)Sfx.Play(Cue.RadioSend,line==turnOver?1:.45f);Sfx.RadioVoice();}
        /// <summary>Kadronun adı (tesis baskınında; yoksa boş): ekibin açılış satırının ve cevapsız dönüşün başlığı.</summary>
        string SquadName=>Session?.Sim==null?string.Empty:LiberationMapBuilder.TeamName(Session.Sim.Team(Session.Sim.S.Raid?.Team)??Session.Sim.S.Teams.FirstOrDefault());
        /// <summary>Gözcünün telsizle bildirdiği efektler.</summary>
        static readonly HashSet<string> Reports=new HashSet<string>{"attack","flooded","dmg","spawn","wave","ev","ambush-hit","cargo-drop","evac","fall"};
        protected Vector2Int? hover;protected float hoverAt;protected bool hoverVisible;
        protected Baskin.PreviewResult preview;
        /// <summary>Ek5-G8b: üstüne gelinen kare seçili kişinin yürüme önizlemesi (yayında hesaplanır; <see cref="Inspector"/> okur).</summary>
        bool walking;
        /// <summary>Bölge olayının katmanı ve birim uyarıları (yetenek önizlemesinde hamleden sonrası, yürüyüş karesinin üstündeyken
        /// birim oraya yürürse olacak); olay yoksa null.</summary>
        protected Baskin.HazardView hazards;
        // ---------- Tesis baskını: oda zinciri (aşama 3). Örnek tahtada Session null: aşağıdaki her dal kapalıdır. ----------
        /// <summary>Tesis baskınının oturumu (oda açma, rapor, sonuç); örnek tahtada null.</summary>
        protected FacilityRaidSession Session { get; private set; }
        /// <summary>Önceki odaların telsiz satırları ve gözcü raporları (bu odanın Core satırlarından önce).</summary>
        readonly List<RaidLogModel> chainLog=new List<RaidLogModel>();
        /// <summary>Son odanın kapanış satırları (bu odanın Core satırlarından sonra; sonuç kartında).</summary>
        readonly List<RaidLogModel> endLog=new List<RaidLogModel>();
        bool chainClosed;string chainError;
        /// <summary>Açık odadan önce dosyalanmış raporların kırdığı sivil (güven: açık odanınki tahtadan eklenir).</summary>
        int collateralBefore;
        /// <summary>Baskın bitti (sonuç kartı): tesiste odanın raporu dosyalandı, örnek tahtada evre won/lost.</summary>
        protected bool Over=>Session!=null?chainClosed:State!=null&&(State.Phase=="won"||State.Phase=="lost");
        /// <summary>Tesis aşama 11: kanadın düşüşünün bedeli (Core okuyucusu). Ek 5 (Ek5-A7a, Ek5-S8 a): savunma tek oda, oda terk bedeli yok.</summary>
        int FallTrust=>Session?.Sim?.B!=null?System.Math.Max(0,Session.Sim.B.liberationCounterattackTrust):0;
        /// <summary>Paftadaki kare adı (Ek 5, Ek5-A7a: saldırı odasında ve savunmada öneksiz, <see cref="FacilityRaidText.Cell"/>).</summary>
        string Cell(int x,int y)=>FacilityRaidText.Cell(State?.Room?.Index??0,x,y);
        /// <summary>Tesis baskınında dengenin değerleri (donanımın etkisi); örnek tahtada null.</summary>
        protected Balance Rules=>Session?.Sim?.B;
        protected virtual void OnEnable(){DeskLoc.Instance.Changed+=Publish;VideoPrefs.Changed+=ApplyVideo;ApplyVideo();if(board!=null){board.TileClicked+=Click;board.HoverChanged+=BoardHover;}if(hud!=null){hud.OrdersHeldChanged+=ShowOrders;ShowOrders(hud.OrdersHeld);}if(board!=null)board.EffectPlaying+=OnEffect;if(hud!=null&&hud.ResultCard!=null)hud.ResultCard.Stamped+=ResultStamped;if(hud!=null&&hud.Radio!=null)hud.Radio.Spoken+=RadioSpoken;}
        protected virtual void OnDisable(){DeskLoc.Instance.Changed-=Publish;VideoPrefs.Changed-=ApplyVideo;if(board!=null){board.TileClicked-=Click;board.HoverChanged-=BoardHover;}if(hud!=null){hud.OrdersHeldChanged-=ShowOrders;ShowOrders(false);}if(board!=null)board.EffectPlaying-=OnEffect;if(hud!=null&&hud.ResultCard!=null)hud.ResultCard.Stamped-=ResultStamped;if(hud!=null&&hud.Radio!=null)hud.Radio.Spoken-=RadioSpoken;}
        // Sonuç damgası (S7): başarıda kısa zil, değilse boğuk “tak”
        static void ResultStamped(bool success)=>Sfx.Play(success?Cue.ResultBell:Cue.StampHeavy,.9f);
        protected abstract void Start();
        protected virtual void Update()
        {
            if(hover.HasValue&&!hoverVisible&&Time.unscaledTime-hoverAt>=theme.Number("raid.hoverCard.delayMs",150)/1000f){hoverVisible=true;Publish(false);}
            // Ekibin açılış satırı geçiş bitip HUD görününce (SonSalter_BaskinGecisi: RaidIntro sahne etkinleşmeden açılır, geçişin sonunda kapanır)
            if(opening!=null&&!RaidIntro.Playing){Say(opening);opening=null;Publish(false);}
            if(firstPick&&CanInput){firstPick=false;PickFirst();}
        }
        /// <summary>İlk kişi seçili gelir, yürüyebildiği kareler açık (ilk saatler planı, aşama 2): sıradaki işi olan, yoksa kadronun ilki. Oyuncu önce
        /// seçtiyse dokunmaz; makine evresinden sonra yinelenmez.</summary>
        void PickFirst()
        {
            if(SelectedUnit!=null)return;
            int id=RaidJobFinder.Find(State,null).Unit;
            var u=State.Units.FirstOrDefault(v=>v.Id==id&&Baskin.IsSpecialist(v))??State.Units.FirstOrDefault(v=>Baskin.IsSpecialist(v)&&Baskin.OnBoard(v));
            if(u!=null)Select(Baskin.UnitKey(State,u));
        }
        // ---------- İşaretin (RaidCue) okudukları ----------
        /// <summary>Oyuncu şimdi hamle yapabilir ve önünde pencere, onay ya da bekleyen oda raporu yok: işaret yanabilir.</summary>
        public bool Ready=>CanInput&&!Over&&!confirm&&!retreat&&panel==null&&opening==null&&chainError==null;
        /// <summary>Şimdiye dek biten baskın sayısı (savunmalar da); harekât dışında 0.</summary>
        public int RaidsDone=>Session?.Sim?.S.RaidLog.Count??0;
        /// <summary>İlk baskının tanıtımı gösterilir: oyunun ilk baskını (harekât dışındaki örnek tahtada yok).</summary>
        public bool Touring=>Session?.Sim!=null&&RaidsDone==0;
        /// <summary>İşaretin telsiz satırı (uzun duruşta); öbür satırların yolundan geçer.</summary>
        public void SayWaiting(RadioLine line){if(line==null||!CanInput)return;Say(line);Publish(false);}
        protected void OpenState(Baskin.BState value){StopAllCoroutines();ResetBoard(value);}
        /// <summary>Tahtayı açar (baskının tek tahtası; Ek 5: oda geçişi yok).</summary>
        void ResetBoard(Baskin.BState value)
        {
            State=value;turnsSeen=null;finishedAt=-1;Deselect();ActionArmed=GearArmed=false;Armed=confirm=retreat=fast=paused=resolving=executing=onAir=false;panel=null;rulesRoom=false;hover=null;hoverVisible=false;preview=null;unread=true;seenLogs=0;visibleLogs=int.MaxValue;events=new List<RaidEventModel>();rejected=null;
            fieldLog.Clear();phaseLogHidden=false;chainError=null;radio=new List<RadioLine>();opening=machineLine=turnOver=null;newsFrom=null;exits.Clear();RaidRadioText.Reset();RadioHandoff.Line=null;leaver=0;firstPick=Session!=null;collateralBefore=Session!=null?Session.CollateralBefore:0;
            targetForms.Clear();stationForms.Clear();
            foreach(var t in Baskin.TargetsLeft(State))targetForms.Add((t.X,t.Y,t.O.K,t.O.Max));
            foreach(var s in Baskin.Stations(State))stationForms.Add((s.X,s.Y,s.O.Max));
            CaptureRoster();
            // Bina kiti tahtaya tek noktadan: harekât baskını bölgenin kitini alır, MapSeed 0 varsayılanı; editörde kitOverride zorlar.
            // Kit adları tahtanın kitinden (tahtasızken aynı kural)
            bool forced=Application.isEditor&&!string.IsNullOrEmpty(kitOverride);
            KitId=RaidKitText.KitFor(forced?kitOverride:State.Params?.Region,State.Params?.MapSeed??0,forced);
            if(board!=null)
            {
                board.SetDress(forced?kitOverride:State.Params?.Region,State.Params?.MapSeed??0,forced);
                // Rev6 Aşama 1: şart renkleri RaidTheme'in rules.* dalından (tahta temayı göremez; stil yoksa eski renkler)
                board.RuleStyles=RaidRuleStyles.Live;
                if(board.Kit!=null)KitId=board.Kit.id;
                board.FastMachines=false;board.MachineDelay=MachineGap;board.Build(State);
            }
            bool defense=FacilityDefenseRaidText.On(State);
            // Tesis odası açılınca gözcünün raporu telsiz kaydında (figürleri ve girdiyi geciktirmez); tesis aşama 11: savunmanın ve izlerin
            // satırları da (barikat turu ve ilk dalga, saha rölesi, önceki baskının izleri). Barikat turunu olay şeridi de yazar
            if(Session!=null){opening=RaidRadioText.Ready(SquadName,defense);chainLog.AddRange(FacilityRaidText.Spotter(State));chainLog.AddRange(FacilityDefenseRaidText.Spotter(State));if(!RaidIntro.Playing)Sfx.Play(Cue.RadioTune,.6f);if(defense&&Baskin.BarricadeTurn(State))Announce(RaidEventKind.Barricade);}
            Publish();
        }
        /// <summary>Tesis baskınını açar: baskının odası (kayıttan devamda baştan). Ek 5 (Ek5-A7a, Ek5-S84 a): tek oda; raporlu baskın
        /// kapanmıştır (LiveRaidDataSource sonucu yazar), önceki odaların telsiz satırları ve "Kayıttan devam" satırı yok.</summary>
        protected void OpenFacility(FacilityRaidSession session)
        {
            Session=session;chainLog.Clear();endLog.Clear();chainClosed=false;
            OpenState(session.Open());
        }
        /// <summary>Oturumu kapatır (örnek tahta açılmadan önce: tesis kalıntısı görünmesin).</summary>
        protected void CloseFacility(){Session=null;chainLog.Clear();endLog.Clear();chainClosed=false;}
        void CaptureRoster(){roster=Baskin.Intents(State);queue.Clear();foreach(var i in roster)queue[i.Unit]="pending";}
        public bool Busy=>resolving||(board!=null&&board.Busy);
        /// <summary>Makineler oynuyor (tur bitirildi, düşman hamleleri canlandırılıyor).</summary>
        public bool Executing=>executing;
        public void Select(char letter)
        {
            if(!CanInput)return;var u=Unit(letter);
            if(u==null||!Baskin.OnBoard(u))return;
            Selected=letter;SelectedOther=0;Armed=ActionArmed=GearArmed=false;confirm=retreat=false;CloseLog();RestHover();
            Publish();
        }
        // Giriş geçişi sürerken baskın girdi almaz (SonSalter_BaskinGecisi §7)
        bool CanInput=>State!=null&&State.Phase=="player"&&!paused&&!Busy&&!RaidIntro.Playing;
        // Anahtar yalnız uzmanı bulur (aşama 9: tutsak dronun "D"si ve köpeğin "Ö"sü karışmaz); uzman olmayan seçili birim kimliğiyle.
        // Kayıt 28: panodan gelen kadroda anahtar cep sırasıdır ('1'–'3', Baskin.UnitKey), görünen harf değil
        Baskin.Unit Unit(char letter)=>State?.Units.FirstOrDefault(u=>Baskin.IsSpecialist(u)&&Baskin.UnitKey(State,u)==letter);
        Baskin.Unit Unit()=>SelectedOther>0?State?.Units.FirstOrDefault(u=>u.Id==SelectedOther&&u.Side=='p'):Unit(Selected);
        /// <summary>Seçili birim (uzman, köpek ya da tutsak; yoksa null).</summary>
        public Baskin.Unit SelectedUnit=>Unit();
        public void ClearSelection(){if(Busy)return;Deselect();Armed=ActionArmed=GearArmed=false;confirm=retreat=false;RestHover();Publish();}
        /// <summary>Tahtada seçilebilen uzman olmayan birim (aşama 9): ayaktaki köpek ve tutsak (yürür, komut verir). Aygıt seçilmez.</summary>
        static bool Selectable(Baskin.Unit u)=>u!=null&&u.Side=='p'&&(Baskin.IsDog(u)||Baskin.IsCaptive(u))&&Baskin.OnBoard(u);
        /// <summary>
        /// Uzman olmayan birimi kimliğiyle seçer (aşama 9: dördüncü kart, 4 tuşu, tahtaya tık). <paramref name="cycle"/>: aynı köpek
        /// seçiliyken tahtadaki sıradaki köpeğe geçer (sahibin kadro sırası). Kipleri kapatır. Örnek tahtada etkisiz.
        /// </summary>
        public void SelectId(int id,bool cycle=false)
        {
            if(!CanInput||State.Room==null)return;
            var u=State.Units.FirstOrDefault(v=>v.Id==id);if(!Selectable(u))return;
            if(cycle&&SelectedOther==id&&Baskin.IsDog(u))
            {
                var dogs=State.Units.Where(v=>Baskin.IsDog(v)&&Baskin.OnBoard(v)).OrderBy(v=>v.Owner).ThenBy(v=>v.Id).ToList();
                u=dogs[(dogs.FindIndex(v=>v.Id==id)+1)%dogs.Count];
            }
            Selected='\0';SelectedOther=u.Id;Armed=ActionArmed=GearArmed=false;confirm=retreat=false;CloseLog();RestHover();Publish();
        }
        /// <summary>
        /// Tab (Ek5-E5b): tahtadaki kişilerde kadro sırasıyla sonrakini, sonra köpeği seçer, sonra başa döner; kimse (ya da tutsak) seçiliyken
        /// ilk kişiden başlar. Tahtada olmayan (düşen, çıkan, kabindeki) atlanır; seçilecek başka kişi yoksa seçim değişmez. Sonuç 1–4 tuşlarının
        /// seçimiyle aynıdır: kipler kapanır, kayda komut yazılmaz.
        /// </summary>
        public void SelectNext()
        {
            if(!CanInput)return;
            var order=Roster().Select(letter=>Unit(letter)).Where(u=>u!=null&&Baskin.OnBoard(u)).ToList();
            if(State.Room!=null)
            {
                var dogs=State.Units.Where(u=>Baskin.IsDog(u)&&Selectable(u)).OrderBy(u=>u.Owner).ThenBy(u=>u.Id).ToList();
                if((dogs.FirstOrDefault(u=>u.Id==SelectedOther)??dogs.FirstOrDefault()) is Baskin.Unit dog)order.Add(dog);
            }
            if(order.Count==0)return;
            var current=Unit();var next=order[(order.IndexOf(current)+1)%order.Count];
            if(next!=current)SelectMate(next);
            // Tek kişi kaldıysa seçim değişmez ama kartı gelir (Ek5-V215)
            else if(CloseLog())Publish(false);
        }
        /// <summary>Kipte ya da seçimde tıklanan ekip birimini seçer: uzman harfle, köpek ve tutsak kimlikle; aygıt seçilmez.</summary>
        void SelectMate(Baskin.Unit mate){if(Baskin.IsSpecialist(mate))Select(Baskin.UnitKey(State,mate));else if(Selectable(mate))SelectId(mate.Id);}
        /// <summary>Tahtada üstüne gelinen kare. Duraklatmada ve geri çekilme onayında yazılmaz; pencere açılırken de boşalır (<see cref="Cancel"/>,
        /// <see cref="Retreat"/>): etiketlerin odağında (<see cref="LabelFocus"/>) eski kare kalmaz.</summary>
        public void Hover(Vector2Int tile)
        {
            if(Busy||retreat||paused)return;
            if(tile.x<0||tile.y<0||tile.x>=8||tile.y>=8){ClearHover();return;}
            if(hover==tile)return;hover=tile;hoverAt=Time.unscaledTime;hoverVisible=false;Publish();
        }
        public void ClearHover()=>ClearHover(true);
        void ClearHover(bool publish){if(board!=null)board.SetExternalHover(null);hover=null;hoverVisible=false;preview=null;if(publish)Publish();}
        /// <summary>Seçim ya da kip değişti, imleç yerinde (Ek5-D1b): tahta aynı kareyi yeniden bildirmez, bu yüzden imlecin altındaki kare
        /// burada korunur; üstüne gelinen makinenin etiketi ve inceleme kartı açık kalır, önizleme yeni seçime göre yeniden hesaplanır. İmleç
        /// tahtada değilse (kişi kartı, panel, kilit) kare boşalır.</summary>
        void RestHover()
        {
            if(board==null||!(board.PointerTile is (int x,int y))){ClearHover(false);return;}
            board.SetExternalHover(null);preview=null;var tile=new Vector2Int(x,y);
            if(hover!=tile){hover=tile;hoverAt=Time.unscaledTime;hoverVisible=false;}
        }
        void BoardHover((int x,int y)? tile){if(tile.HasValue)Hover(new Vector2Int(tile.Value.x,tile.Value.y));else ClearHover();}
        // ---------- Ek 5 (Ek5-D1a): tahta etiketlerinin odağı ----------
        /// <summary>Etiketlerin odağı (<see cref="RaidLabelFocus"/>; PROMPT_rev6_ek5.md §3.6): seçili birim, üstüne gelinen kare, Alt / SIRA
        /// (<see cref="RaidHudView.OrdersHeld"/>), makine evresinde sırası gelen makine, bu hamlede vurulanlar ve evre. Yalnız sunum; değişince
        /// tahtaya verilir; etiketleri tahta bu kuralla açar.</summary>
        public RaidLabelFocus LabelFocus { get; private set; }
        void Focus(RaidLabelFocus next){if(next.Equals(LabelFocus))return;LabelFocus=next;if(board!=null)board.SetLabelFocus(next);}
        void ShowOrders(bool held){var f=LabelFocus;f.ShowAllOrders=held;Focus(f);}
        /// <summary>Yayımlanan görünümün odağı. Canlandırma sürmüyorsa hamle bitmiştir (etkin makine ve vurulanlar kalmaz).</summary>
        void FocusOn(RaidViewModel vm)
        {
            var f=Busy||executing?LabelFocus:LabelFocus.MoveOver();
            f.SelectedUnit=Unit()?.Id??0;f.HoverTile=hover.HasValue?(hover.Value.x,hover.Value.y):((int,int)?)null;
            f.Phase=vm.Finished?RaidLabelFocus.Stage.Over:vm.Phase=="enemy"?RaidLabelFocus.Stage.Machines:RaidLabelFocus.Stage.Player;
            Focus(f);
        }
        void Click(int x,int y)
        {
            if(!CanInput)return;var tile=new Vector2Int(x,y);
            // Tesis hamlesi kurulu (aşama 7): hedefe tık hamleyi verir; taşımada yanındaki başka bir gövdeye tık onu sırtlar;
            // ayaktaki ekip üyesine tık onu seçer (kip kapanır); hedef dışı tık yok sayılır
            // Aşama 9: ekipman kipi aynı yoldan (taşınacak gövde yalnız hamle kipinde)
            if(Kip)
            {
                var a=Unit();if(a==null){ActionArmed=GearArmed=false;Publish();return;}
                if(Baskin.ActionTargets(State,a,KipKind,KipOther).Any(p=>p.X==x&&p.Y==y)){UseAction(tile);return;}
                var body=ActionArmed&&actionKind==Baskin.ActCarry?FacilityMoveText.BodyAt(State,x,y):null;
                if(body!=null&&body.Id!=actionOther&&Baskin.ActionTargets(State,a,actionKind,body.Id).Count>0){actionOther=body.Id;UseAction(tile);return;}
                var mate=Baskin.UnitAt(State,x,y);
                if(mate!=null&&mate.Side=='p')SelectMate(mate);
                return;
            }
            if(Armed){Use(tile);return;}
            var u=Baskin.UnitAt(State,x,y);
            if(u!=null&&u.Side=='p')
            {
                // Aşama 9: köpek ve tutsak kimlikle seçilir; aygıt seçilmez (tık hover kartını gösterir, yürüyüşe düşmez)
                if(!Baskin.IsSpecialist(u)){if(Selectable(u))SelectId(u.Id);return;}
                // Tesis odası: kapı karesinde duran seçili uzmana yeniden tıklamak onu adım harcamadan kapıya sokar (örnek tahtada kapı yok)
                if(u==Unit()&&Baskin.IsGateTile(State,x,y)){EnterGate();return;}
                Select(Baskin.UnitKey(State,u));return;
            }
            Move(tile);
        }
        public void Move(Vector2Int tile)
        {
            var u=Unit();if(!CanInput||u==null)return;
            // Yürüyüşte yerdeki yükün alımı Carrier farkından okunur (DoMove FxList'i temizlemez: bayat efekt okunmaz)
            int carrierBefore=State.Carrier;
            // Yol DoMove'dan önce (varıştan sonra doluluk değişir): parça çizilen yoldan yürür (2026-11-24; duvarın içinden kaymaz)
            var path=Baskin.MovePath(State,u,tile.x,tile.y);
            // Telsizin emri (SonSalter_TelsizKonusmalari §3): değerler Core'dan önce (hamle tahtayı değiştirir). Durduğu kareye nişan alınmış, gittiğine
            // alınmamışsa "çık oradan"
            var intents=Baskin.Intents(State).ToList();
            bool aimed=intents.Any(i=>RaidInspectText.Threatens(i,u.X,u.Y))&&!intents.Any(i=>RaidInspectText.Threatens(i,tile.x,tile.y));
            string who=RaidRadioNews.Called(u),at=Cell(tile.x,tile.y);bool escape=State.Escape;
            newsFrom=State.Clone();newsActor=u.Id;
            if(!Baskin.DoMove(State,u.Id,tile.x,tile.y)){newsFrom=null;return;}
            // Satır hamle kabul edilince kurulur: söyleyiş sırası (RaidRadioText.Pick) reddedilen tıkta ilerlemez
            Say(RaidRadioText.Move(who,at,aimed,escape));
            confirm=retreat=ActionArmed=GearArmed=false;ClearHover(false);
            bool picked=State.Room!=null&&State.Carrier==u.Id&&carrierBefore!=u.Id;
            // Çıkışa varan uzman tahtadan kalkar: seçim de kalkar
            if(u.Out){Deselect();Armed=false;}
            if(animateActions&&Application.isPlaying&&board!=null)StartCoroutine(MoveRoutine(u.Id,tile,picked,path));else{News(System.Array.Empty<Baskin.Fx>());Publish();CheckRoomEnd();}
        }
        IEnumerator MoveRoutine(int id,Vector2Int tile,bool picked=false,List<Baskin.Pt> path=null)
        {
            resolving=true;board.InputEnabled=false;board.ClearPreview();Publish(false);
            if(path!=null&&path.Count>1)yield return board.AnimateWalk(id,path.Skip(1).Select(p=>(p.X,p.Y)).ToList());else yield return board.AnimateMove(id,tile.x,tile.y);
            // Tesis odası (aşama 7): yürüyüşle yerdeki yük alındıysa parça kalkar (Carrier farkından; DoMove FxList'i temizlemez)
            if(picked)yield return board.PickCargo(tile.x,tile.y);
            // Kaçışta çıkışa varan uzman tahtadan ayrılır
            var mover=State.Units.FirstOrDefault(u=>u.Id==id);
            if(mover?.Out==true)yield return board.AnimateLeave(id);
            yield return BodiesLeave();
            // Yürüyüşte efekt listesi boş (DoMove FxList'i temizlemez); yerdeki yükün alımı tahtaların farkından
            resolving=false;News(System.Array.Empty<Baskin.Fx>());Publish();CheckRoomEnd();
        }
        /// <summary>Kartın Çık satırı (22 Aralık 2026; <see cref="RaidViewModel.ExitRow"/>): seçili kişi kapı karesinde duruyorsa (yürüyen,
        /// itilen, çekilen ya da kayan; tesisin girişinde köpek de) adım harcamadan çıkar, sırtındaki düşen onunla (tesis
        /// odası, kaçışta; belge §3.3). Kapıya basan artık kendiliğinden çıkmaz. Örnek tahtada kapı karesi yok.</summary>
        public void EnterGate()
        {
            var u=Unit();if(!CanInput||u==null||State.Room==null||!Baskin.CanEnterGate(State,u))return;
            // Çıkanla giden gövde (sırtındaki) ve son uzmanla kapıdaki köpek de kalkar: canlandırma hepsine
            var before=State.Units.Where(x=>Baskin.OnBoard(x)||x.Dead&&!x.Out&&!x.Overboard).Select(x=>x.Id).ToList();
            // Son kişi çıkarken yerde yatan varsa bir kez sorulur (ilk saatler planı, aşama 2); ikinci basış ya da onayın düğmesi çıkarır
            if(!(confirm&&leaver==u.Id)&&RaidJobFinder.LeftBehind(State,u).Count>0){Armed=ActionArmed=GearArmed=false;Ask(ref confirm);leaver=u.Id;Publish();return;}
            if(!Baskin.EnterGate(State,u.Id))return;
            if(Baskin.IsSpecialist(u))exits.Add(u.Id);
            Say(RaidRadioText.Gate(RaidRadioNews.Called(u)));
            var leaving=before.Where(id=>State.Units.FirstOrDefault(x=>x.Id==id)?.Out==true).OrderBy(id=>id==u.Id?0:1).ToList();
            confirm=retreat=false;Deselect();Armed=ActionArmed=GearArmed=false;ClearHover(false);
            if(animateActions&&Application.isPlaying&&board!=null)StartCoroutine(GateRoutine(leaving));else{Publish();CheckRoomEnd();}
        }
        IEnumerator GateRoutine(List<int> leaving)
        {
            resolving=true;board.InputEnabled=false;board.ClearPreview();Publish(false);
            foreach(int id in leaving)yield return board.AnimateLeave(id);
            yield return BodiesLeave();
            resolving=false;Publish();CheckRoomEnd();
        }
        /// <summary>
        /// Baskın bittiyse ekiple giden gövdeler tahtadan kalkar; sırası ayakta çıkanlardan sonra, sonuç kartından önce. Son nefes
        /// (<see cref="FacilityMoveText.GoesWithTeam"/>) ve sedyenin çıkardığı (<see cref="FacilityMoveText.OnStretcher"/>; Ek5-Y7a, Ek5-S183 b)
        /// aynı canlandırmayı kullanır; eşitleme ikisini de bir daha çizmez. Baskın sürerken, geri çekilmede ve kimse çıkmadığında kimse kalkmaz.
        /// </summary>
        IEnumerator BodiesLeave(){foreach(var gone in State.Units.Where(u=>FacilityMoveText.GoesWithTeam(u)||FacilityMoveText.OnStretcher(State,u)).ToList())yield return board.AnimateLeave(gone.Id);}
        public void Arm()
        {
            var u=Unit();if(!CanInput)return;
            if(u==null)return;
            // Q hamle ve ekipman kipini kapatır, sonra yeteneği bugünkü gibi çevirir (yetenek kullanılamıyorsa yalnız kapatır). Aşama 9:
            // köpek ve tutsakta yetenek yok (Q yalnız kipi kapatır)
            bool closed=Kip;
            if(Kip){ActionArmed=GearArmed=false;if(!Baskin.CanAct(State,u)||!Baskin.IsSpecialist(u)){Publish();return;}}
            if(!Baskin.IsSpecialist(u))return;
            if(!Baskin.CanAct(State,u))return;
            // Kayıt 28: Q kartın yetenek satırlarını sırayla kurar (kitlerin yetenekleri, bitişik kasada İkmal alma); sonuncudan sonra kapanır
            // Yetenek satırı yoksa (kitsiz, bitişikte kasa yok) Q yalnız kapatır; kapattığı kip de ekrandan iner
            var choices=AbilityChoices(u);if(choices.Count==0){if(Armed||closed){Armed=false;confirm=retreat=false;Publish();}return;}
            int i=Armed?choices.IndexOf(armedAbility):-1;
            if(i+1>=choices.Count)Armed=false;else{Armed=true;armedAbility=choices[i+1];}
            confirm=retreat=false;if(Armed)CloseLog();Publish();
        }
        /// <summary>Kartın yetenek satırına tık (<see cref="AbilityChoices"/> sırası): o yeteneği kurar; kurulu satıra yeniden tık kapatır.</summary>
        public void ChooseAbility(int index)
        {
            var u=Unit();if(!CanInput||u==null||!Baskin.IsSpecialist(u))return;
            var choices=AbilityChoices(u);if(index<0||index>=choices.Count||!Baskin.CanAct(State,u))return;
            if(Kip)ActionArmed=GearArmed=false;
            if(Armed&&armedAbility==choices[index])Armed=false;else{Armed=true;armedAbility=choices[index];CloseLog();}
            confirm=retreat=false;RestHover();Publish();
        }
        /// <summary>Kişinin kartındaki yetenekler (kayıt 28): kitlerinin yetenekleri, ikmal görevinde bitişik kasa varken İkmal alma.</summary>
        List<string> AbilityChoices(Baskin.Unit u)
        {
            var list=Baskin.AbilitiesOf(u).ToList();
            if(Baskin.IsLoot(State)&&Baskin.CrateNear(State,u))list.Add(Baskin.CrateAbility);
            return list;
        }
        public void Use(Vector2Int tile)
        {
            var u=Unit();if(!CanInput||u==null||!Armed)return;
            // Telsizin emri: yetenek Core'dan önce. İkmal görevinde bitişik kasaya kullanılan her yetenek kasayı açar (Core: CabinetAt)
            string ability=armedAbility??Baskin.FirstAbility(u);
            if(Baskin.IsLoot(State)&&Mathf.Abs(tile.x-u.X)+Mathf.Abs(tile.y-u.Y)==1&&Baskin.UnitAt(State,tile.x,tile.y)==null
               &&Baskin.CellAt(State,tile.x,tile.y).O is Baskin.Obj crateObj&&Baskin.IsTarget(crateObj.K))ability=Baskin.CrateAbility;
            var order=RaidRadioText.Ability(RaidRadioNews.Called(u),ability,Cell(tile.x,tile.y));
            newsFrom=State.Clone();newsActor=u.Id;
            if(!Baskin.DoAct(State,u.Id,tile.x,tile.y,armedAbility)){newsFrom=null;return;}
            Say(order);
            Armed=false;confirm=retreat=false;ClearHover(false);
            if(!Baskin.OnBoard(u))Deselect();
            foreach(var fx in State.FxList.Where(f=>f.K=="die"||f.K=="fall"))if(queue.ContainsKey(fx.Unit))queue[fx.Unit]="cancel";
            ReportFall();
            if(animateActions&&Application.isPlaying&&board!=null)StartCoroutine(ActRoutine(u.Id,ability,tile));else{News(State.FxList);Publish();CheckRoomEnd();}
        }
        // ---------- Tesis hamleleri (aşama 7): kip, kart satırı, tahtaya tık. Örnek tahtada (Room null) hiçbiri açılmaz. ----------
        /// <summary>E: seçili uzmanın kullanılabilir hamlelerinde sıradakini kurar (<see cref="Baskin.ActionKinds"/> sırası; taşımada
        /// her gövde ayrı); sonuncudan sonra kip kapanır. Yetenek kipini kapatır. Örnek tahtada etkisiz.</summary>
        public void ArmAction()
        {
            var u=Unit();if(!CanInput||u==null||State.Room==null)return;
            var usable=FacilityMoveText.Options(State,u).Where(o=>o.Usable).ToList();
            int i=ActionArmed?usable.FindIndex(o=>o.Kind==actionKind&&o.Other==actionOther):-1;
            // Tek kip açık (aşama 9 §2.3): döngü kapanırken ekipman kipi de kapanır (kullanılabilir hamle yokken E onu da kapatır)
            if(usable.Count==0||i+1>=usable.Count)ActionArmed=GearArmed=false;
            else{ActionArmed=true;Armed=GearArmed=false;actionKind=usable[i+1].Kind;actionOther=usable[i+1].Other;CloseLog();}
            confirm=retreat=false;RestHover();Publish();
        }
        /// <summary>Kart satırına tık (<see cref="RaidViewModel.ActionRows"/> sırası): o hamleyi kurar; kurulu satıra yeniden tık kipi
        /// kapatır. Tek hedefli taşıma, yere bırakma ve pusu hemen verilir (25 Aralık 2026). Kullanılamayan satır bir şey yapmaz.</summary>
        public void ChooseAction(int index)
        {
            var u=Unit();if(!CanInput||u==null||State.Room==null)return;
            // Katlanmış kartta satır dizini seçeneğe çevrilir ("Diğer" satırı bir şey yapmaz; aşama 9)
            if(actionRowMap!=null){if(index<0||index>=actionRowMap.Length)return;index=actionRowMap[index];}
            var options=FacilityMoveText.Options(State,u);if(index<0||index>=options.Count||!options[index].Usable)return;
            var o=options[index];
            if(o.Kind==Baskin.ActCarry||o.Kind==Baskin.ActDrop||o.Kind==Baskin.ActAmbush)
            {
                var at=Baskin.ActionTargets(State,u,o.Kind,o.Other)[0];
                ActionArmed=true;Armed=GearArmed=false;actionKind=o.Kind;actionOther=o.Other;CloseLog();UseAction(new Vector2Int(at.X,at.Y));return;
            }
            if(ActionArmed&&actionKind==o.Kind&&actionOther==o.Other)ActionArmed=false;
            else{ActionArmed=true;Armed=GearArmed=false;actionKind=o.Kind;actionOther=o.Other;CloseLog();}
            confirm=retreat=false;RestHover();Publish();
        }
        /// <summary>
        /// R (aşama 9): seçili uzmanın kullanılabilir ekipman eylemlerinde sıradakini kurar (<see cref="FacilityGearText.GearOptions"/>:
        /// örme setinde tel → kalas, öbürlerinde tek eylem); sonuncudan sonra kip kapanır. Hamle ve yetenek kipini kapatır; kullanılabilir
        /// eylem yoksa (hak bitti) yalnız açık kipi kapatır. Örnek tahtada, köpek ve tutsakta ve ekipmansız uzmanda etkisiz.
        /// </summary>
        public void ArmGear()
        {
            var u=Unit();if(!CanInput||u==null||State.Room==null||!Baskin.IsSpecialist(u))return;
            var options=FacilityGearText.GearOptions(State,u);if(options.Count==0)return;
            var usable=options.Where(o=>o.Usable).ToList();
            int i=GearArmed?usable.FindIndex(o=>o.Kind==gearKind):-1;
            // Tek kip açık: ekipmanlı uzmanda döngü kapanırken hamle kipi de kapanır (kullanılabilir eylem yokken R onu da kapatır)
            if(usable.Count==0||i+1>=usable.Count)GearArmed=ActionArmed=false;
            else{GearArmed=true;Armed=ActionArmed=false;gearKind=usable[i+1].Kind;CloseLog();}
            confirm=retreat=false;RestHover();Publish();
        }
        /// <summary>Kartın ekipman satırına tık (tek satır): R ile aynı döngü. Kullanılamaz satır bir şey yapmaz.</summary>
        public void ChooseGear(int index){if(index!=0)return;ArmGear();}
        /// <summary>
        /// Kurulu hamleyi hedef karede verir (<see cref="Baskin.DoAction"/>; geri alma görüntüsü Core'da). Yürüyüş yolu hamleden önce
        /// alınır (menfezin yakın ucu). Başarıda kip kapanır; tahtadan kalkan (kapı, çıkış) uzmanın
        /// seçimi kalkar; düşen makinenin niyeti iptal olur.
        /// </summary>
        public void UseAction(Vector2Int tile)
        {
            var u=Unit();if(!CanInput||u==null||!Kip)return;
            string kind=KipKind;int other=KipOther;
            List<Baskin.Pt> path=null;
            if(kind==Baskin.ActVent)
            {
                var vent=Baskin.PreviewAction(State,u.Id,kind,tile.x,tile.y,other)?.Fx.FirstOrDefault(f=>f.K=="vent");
                if(vent!=null&&(vent.X!=u.X||vent.Y!=u.Y))path=Baskin.WalkPath(State,u,FacilityMoveText.Range(u),vent.X,vent.Y);
            }
            // Telsizin emri: adlar Core'dan önce. Taşımada ve bırakmada düşen kişi, fırlatmada hedef karedeki alıcı; etiket kendi cümlesi olmayan eylemde
            var mate=kind==Baskin.ActCarry||kind==Baskin.ActDrop?State.Units.FirstOrDefault(v=>v.Id==(kind==Baskin.ActDrop?u.Carry:other)):kind==Baskin.ActThrow?Baskin.UnitAt(State,tile.x,tile.y):null;
            string label=GearArmed?FacilityGearText.Name(kind):FacilityMoveText.Name(State,u,kind,other);
            var order=RaidRadioText.Action(RaidRadioNews.Called(u),kind,Cell(tile.x,tile.y),mate==null?string.Empty:RaidRadioNews.Called(mate),label);
            newsFrom=State.Clone();newsActor=u.Id;
            if(!Baskin.DoAction(State,u.Id,kind,tile.x,tile.y,other)){newsFrom=null;return;}
            Say(order);
            ActionArmed=GearArmed=false;confirm=retreat=false;ClearHover(false);
            if(!Baskin.OnBoard(u))Deselect();
            foreach(var fx in State.FxList.Where(f=>f.K=="die"||f.K=="fall"))if(queue.ContainsKey(fx.Unit))queue[fx.Unit]="cancel";
            ReportFall();
            if(animateActions&&Application.isPlaying&&board!=null)StartCoroutine(ActionRoutine(u.Id,path));else{News(State.FxList);Publish();CheckRoomEnd();}
        }
        /// <summary>Tesis aşama 12 (Katar): oyuncunun hamlesi birini kenardan düşürdüyse telsizin sesi (satırını Core yazar).</summary>
        void ReportFall(){if(State.FxList.Any(f=>f.K=="fall"))Sfx.Play(Cue.RadioReport,.6f);}
        /// <summary>
        /// Hamlenin canlandırması (aşama 7; belge §6.2). Menfezde kişi önce yakın uca yürür (yol hamleden önce alındı). Ardından
        /// Core'un efektleri (koşu, itme, sırtlama, fırlatma, tutuş, açılış, menfez, yük alımı…); çıkışa giren uzman tahtadan kalkar. Yalnız sunum; sonra Sync.
        /// </summary>
        IEnumerator ActionRoutine(int id,List<Baskin.Pt> path)
        {
            resolving=true;board.InputEnabled=false;board.ClearPreview();Publish(false);
            var fx=new List<Baskin.Fx>(State.FxList);
            // Yol başlangıç karesini de içerir (WalkPath); yürüyüş ondan sonraki karelerden
            var steps=path!=null&&path.Count>1?path.Skip(1).Select(p=>(p.X,p.Y)).ToList():null;
            if(steps!=null)yield return board.AnimateWalk(id,steps);
            yield return board.Animate(State,fx,false);
            var actor=State.Units.FirstOrDefault(v=>v.Id==id);
            // Tesisin girişinde Core çıkışı "evac" efektiyle bildirir (Animate tahtadan kaldırdı): ikinci kez kaldırılmaz
            bool evacuated=fx.Any(f=>f.K=="evac"&&f.Unit==id);
            if(actor?.Out==true&&!evacuated)yield return board.AnimateLeave(id);
            yield return BodiesLeave();
            resolving=false;News(fx);Publish();CheckRoomEnd();
        }
        /// <summary>Yeteneğin canlandırması: kit elden çıkar (levye, EMP kapsülü, kancanın halatı…), sonra Core'un efektleri, kancayla çekilen kişi.</summary>
        IEnumerator ActRoutine(int id,string ability,Vector2Int tile){resolving=true;board.InputEnabled=false;board.ClearPreview();Publish(false);var fx=new List<Baskin.Fx>(State.FxList);yield return board.AnimateUse(State,id,ability,tile.x,tile.y);yield return board.Animate(State,fx,false);yield return board.AnimateUseEnd(State,id);yield return BodiesLeave();resolving=false;News(fx);Publish();CheckRoomEnd();}
        public void Undo(){if(!CanInput)return;if(Baskin.Undo(State)){if(board!=null)board.ForgetWrecks();Say(RaidRadioText.Undo());Armed=ActionArmed=GearArmed=false;
                // Geri alma birim listesini yeniler: seçili uzman olmayan birim (yeni kurulan tutsak) artık yoksa seçim kalkar
                if(SelectedOther>0&&!Selectable(State.Units.FirstOrDefault(v=>v.Id==SelectedOther)))SelectedOther=0;confirm=retreat=false;CaptureRoster();RestHover();Publish();}}
        /// <summary>Yapacak işi duran uzmanlar ve kasayı taşıyan köpek (ilk saatler planı, aşama 2; <see cref="RaidJobFinder.HasWork"/>): hakkı olup işe yarar hamlesi kalmayan sayılmaz.</summary>
        IEnumerable<Baskin.Unit> Idle=>State.Units.Where(u=>(Baskin.IsSpecialist(u)||State.Room!=null&&Baskin.IsDog(u))&&RaidJobFinder.HasWork(State,u));
        /// <summary>Yürüyebilen, yeteneği duran ya da kapıda çıkmayan kişi (Tur sonu'nun altındaki sayı). Yapacak yakın işi olmayan da sayılır: "Herkes oynadı"
        /// yalnız hakkı kalan yokken yazar; onay penceresi <see cref="Idle"/>'a bakar.</summary>
        bool CanStillPlay(Baskin.Unit u)=>Baskin.OnBoard(u)&&(Baskin.IsSpecialist(u)||State.Room!=null&&Baskin.IsDog(u))&&(Baskin.CanMove(State,u)||Baskin.CanAct(State,u))||AtGate.Contains(u);
        /// <summary>Kapıda duran ama çıkmayanlar (22 Aralık 2026): Çık satırı açık uzman ve köpek; emir onaylanır.</summary>
        IEnumerable<Baskin.Unit> AtGate=>State.Units.Where(u=>Baskin.CanEnterGate(State,u)&&!RaidJobFinder.Waits(State,u));
        public void EndTurn()
        {
            if(State!=null&&Over){Continue();return;}
            // Tesis odası: reddedilen oda raporu (olmamalı) Enter ile yeniden denenir
            if(Session!=null&&chainError!=null&&!Busy){RetryRoom();return;}
            if(!CanInput)return;
            // Açık onay son kişinin Çık'ının: onaylanan odur
            if(confirm&&leaver!=0){EnterGate();return;}
            // İşi duran uzman (Idle) ya da kapıda çıkmayan kişi (AtGate) varsa emir onaylanır
            if(!confirm&&confirmUnusedActions&&(Idle.Any()||AtGate.Any())){Ask(ref confirm);Publish(false);return;}
            if(!Application.isPlaying||board==null){confirm=false;Deselect();Armed=ActionArmed=GearArmed=false;State.Phase="enemy";OpenPhaseLog();ClearHover(false);Publish();return;}
            StartCoroutine(Machines());
        }
        IEnumerator Machines()
        {
            confirm=retreat=false;Deselect();Armed=ActionArmed=GearArmed=false;CloseLog();ClearHover(false);Publish();
            // Görünür telsiz satırları: evrenin tur başlığı (+1); tesiste bu tur ikinci uzmanı gelmeyen tutuş başlıktan önce "boşa gitti"
            // yazar (+1; örnek tahtada HoldId hep 0)
            machineBefore=State.Clone();executing=resolving=true;OpenPhaseLog();visibleLogs=State.Log.Count+1+(machineBefore.HoldId!=0?1:0);
            // Emir telsizle sahaya gider; makinelerin hamlesini gözcü tek tek bildirir (OnEffect)
            board.InputEnabled=false;unread=true;onAir=true;
            // Telsiz (SonSalter_TelsizKonusmalari §4): EMRİ İLET'in satırı (sesi satır ekrana gelince, RadioSpoken) ve evrenin haberi için önceki tahta
            newsFrom=State.Clone();newsActor=0;machineLine=null;machineSpoken=0;bool escape=State.Escape;
            if(!Baskin.EndTurn(State)){executing=resolving=onAir=false;newsFrom=null;turnOver=null;yield break;}
            turnOver=RaidRadioText.TurnOver(escape);
            Say(turnOver);Publish(false);
            // Satır bir kare ekranda: kutu onu yazar ve sesini çalar (RadioSend 1). Hızlı kipte bekleme yok, ilk makinenin satırı aynı karede gelip onu ezmesin
            yield return null;
            // İlk makineden önce kısa nefes (hud.ek5.radio.time.leadS); hızlı kipte yok, beklerken Boşluk'a basılırsa da biter
            float lead=fast||RaidTheme.Active==null?0:RaidTheme.Active.Number("hud.ek5.radio.time.leadS",.8f);
            for(float waited=0;waited<lead&&!fast;waited+=Time.unscaledDeltaTime)yield return null;
            var fx=new List<Baskin.Fx>(State.FxList);
            // Tesis odası (aşama 7): pusu makineler yeni yerlerine geçtikten sonra ateşlenir (Core sırası). Evre ilk pusu vuruşunda bölünür:
            // önce saldırılar ve düşüşler, sonra makine yürüyüşü (pusunun vuracağı kareye dek), sonra her pusu kendi kitiyle. Pusu yoksa (ve eski
            // tahtada) akış bugünkü
            int cut=fx.FindIndex(f=>f.K=="ambush-hit");
            yield return board.Animate(State,cut<0?fx:fx.GetRange(0,cut),true,0,fx.Count);
            foreach(var key in queue.Keys.ToArray())if(queue[key]!="cancel")queue[key]="done";
            RaidFieldLogText.Close(fieldLog);
            // Ek5-D1a: son hamle de bitti; yer değiştirme ve pusu kimsenin sırası değil
            Focus(LabelFocus.MoveOver());
            var stops=cut<0?null:AmbushStops(fx.Skip(cut));
            // Core robotları yeni plana doğrudan taşır; tahtada yeni yerlerine kare kare, tek tek yürürler
            if(board.MachinesWillMove(State,stops)){onAir=false;SayMoves(stops);Publish(false);yield return board.AnimateMachineMoves(State,stops);}
            while(cut>=0)
            {
                var shot=fx[cut];int next=fx.FindIndex(cut+1,f=>f.K=="ambush-hit"),end=next<0?fx.Count:next;
                yield return board.AnimateUse(State,shot.N,shot.Obj,shot.X,shot.Y);
                yield return board.Animate(State,fx.GetRange(cut,end-cut),true,cut,fx.Count);
                yield return board.AnimateUseEnd(State,shot.N);
                cut=next;
            }
            // Son nefes (Core: Unit.Breath; oda bu evrede bitti, bu evrede düşen gövde ekiple gider): parça ekiple tahtadan kalkar
            // (tesisin girişinde tahliye; Sync onu artık çizmez). Core'un telsiz satırı kayıtta. Örnek tahtada Breath hep false. Ek5-Y7a: sedyenin
            // çıkardığı gövde de aynı yoldan
            yield return BodiesLeave();
            // Rapor satırı gelmeden biten evre (efektsiz tur): lamba evre sonunda söner
            executing=resolving=onAir=false;machineBefore=null;fieldLog.Clear();visibleLogs=int.MaxValue;
            if(State.Phase=="player")CaptureRoster();
            News(fx);
            Publish();
            // Tesis odası: makine evresi odayı bitirdiyse (istasyonlar yıkıldı, ekip düştü) rapor dosyalanır
            CheckRoomEnd();
        }
        /// <summary>Pusunun dokunduğu birimlerin pusudan önceki kareleri: efektlerinde ilk göründükleri yer (vuruş, itme, hasar).</summary>
        static Dictionary<int,(int x,int y)> AmbushStops(IEnumerable<Baskin.Fx> fx)
        {
            var at=new Dictionary<int,(int x,int y)>();
            foreach(var f in fx)if(f.Unit!=0&&f.K is "ambush-hit" or "push" or "fall" or "dmg" or "plate" or "ice" or "die"&&!at.ContainsKey(f.Unit))at[f.Unit]=(f.X,f.Y);
            return at;
        }
        /// <summary>Makinelerin yer değiştirmesinin telsiz satırı (yürümeden önce): oynama sırasıyla, evreden önceki yerinden ayrılanlar.
        /// <paramref name="stops"/>: pusunun dokunacağı makinenin yürüdüğü kare (son yeri değil; düşecek olan da yürür).</summary>
        void SayMoves(IReadOnlyDictionary<int,(int x,int y)> stops)
        {
            bool Hit(Baskin.Unit u)=>stops!=null&&stops.ContainsKey(u.Id);
            (int x,int y) At(Baskin.Unit u)=>Hit(u)?stops[u.Id]:(u.X,u.Y);
            var moved=State.Units.Where(u=>u.Side=='e'&&(Baskin.OnBoard(u)||Hit(u))&&machineBefore.Units.Any(b=>b.Id==u.Id&&(b.X,b.Y)!=At(u)))
                .OrderBy(u=>fieldLog.FirstOrDefault(m=>m.Unit==u.Id)?.Order??99).ThenBy(u=>u.Id).Select(u=>(RaidRadioText.Upper(u),Cell(At(u).x,At(u).y))).ToList();
            if(moved.Count>0)Say(RaidRadioText.Moves(moved));
        }
        /// <summary>Tahtanın göstereceği niyetler (24 Aralık 2026: hedefi hattan çekilen makine önündekine vurur, duvar da olsa): hamleden
        /// sonra aynı karesinden başka yere nişanlanan makinenin (hedefi kaçtı, hattına biri girdi, ateşini tuttu) hamle sonrası niyeti, öbürleri
        /// bugünkü. Önizlemede olmayan (düşen, EMP'lenen) makine bugünkü niyetiyle kalır: iptal çarpısı onun okuna çizilir.</summary>
        public static List<Baskin.IntentView> ShownIntents(List<Baskin.IntentView> live,List<Baskin.IntentView> after)
        {
            if(after==null)return live;
            return live.Select(l=>after.FirstOrDefault(p=>p.Unit==l.Unit) is Baskin.IntentView p&&p.FromX==l.FromX&&p.FromY==l.FromY
                &&(p.TargetX!=l.TargetX||p.TargetY!=l.TargetY||p.HasTarget!=l.HasTarget||p.TargetNone!=l.TargetNone||p.Held!=l.Held||p.Ahead!=l.Ahead)?p:l).ToList();
        }
        /// <summary>§B.9: hamleden sonra suda kalıp niyeti sönecek makineler (önceden sönmemiş olanlar).</summary>
        IEnumerable<Baskin.IntentView> DrownedIntents(Baskin.PreviewResult preview)=>preview?.Intents==null?Enumerable.Empty<Baskin.IntentView>()
            :preview.Intents.Where(i=>i.Flood&&!Baskin.Intents(State).Any(j=>j.Unit==i.Unit&&j.Flood));

        void OnEffect(Baskin.Fx fx,int index,int count)
        {
            // Ek5-D1a: vurulan ve sırası gelen (iki evrede de; oyuncunun hamlesinde yalnız vurulan)
            Focus(LabelFocus.After(fx));
            if(!executing)return;
            if(Reports.Contains(fx.K))onAir=false;
            if(fx.K=="attack"||fx.K=="spawn"||fx.K=="flooded")Sfx.Play(Cue.RadioReport,.7f);
            // Makinenin sırası (sudakinin niyeti söner, sırası yine geçer). Ne yaptığını saha günlüğü yazar (Ek5-E9)
            if(fx.K=="attack"||fx.K=="flooded")
            {
                foreach(var id in queue.Keys.ToArray())if(queue[id]=="now")queue[id]="done";
                if(queue.ContainsKey(fx.Unit))queue[fx.Unit]="now";
            }
            RaidFieldLogText.Play(fieldLog,State.FxList,index,machineBefore,Cell);
            // Telsiz (§5): sırası gelen makinenin satırı, kesilen atış "BOŞA GİTTİ"; vuruşun hasarı darbe tahtada oynayınca sağına
            var now=fieldLog.FirstOrDefault(m=>m.Step==RaidFieldLogText.Step.Now);
            if(now!=null&&now.Unit!=machineSpoken)
            {
                machineSpoken=now.Unit;var mu=machineBefore.Units.FirstOrDefault(x=>x.Id==now.Unit);
                machineLine=RaidRadioText.Machine(now.Order,mu!=null?RaidRadioText.Upper(mu):now.Name,now.Cut?null:RaidInspectText.IntentName(now.Kind),now.Aimed,now.Cut);Say(machineLine);
            }
            if(now!=null&&now.Struck&&now.Damage>0&&machineLine!=null&&machineLine.Hit==null)machineLine.Hit=RaidRadioText.Hit(now.Damage);
            // Canlandırılan anın sunum kopyası ilerler; strateji ve taktik sonuç durumu değiştirilmez.
            if(fx.K=="dmg")
            {
                var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);
                if(u!=null)u.Hp=Math.Max(0,u.Hp-fx.N);else if(machineBefore.Cells[fx.Y,fx.X].O is Baskin.Obj o)o.Hp=Math.Max(0,o.Hp-fx.N);
            }
            // Ek5-E5a: kırılan plaka, kalkanın zırhı ve verilen plaka da (kart ve tahtadaki etiket aynı karede aynı zırhı gösterir)
            if(fx.K=="plate"||fx.K=="shield"||fx.K=="plate-give"){var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null)u.Armor=fx.K!="plate"||RaidBoard3D.PlateLeft(State,State.FxList,fx)?1:0;}
            if(fx.K=="die"){var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null)u.Dead=true;if(queue.ContainsKey(fx.Unit))queue[fx.Unit]="cancel";}
            // Aşama 9: düşen köpek ve çöken aygıt sunum kopyasında da düşer (köpeğin kartı TAHTADAN ÇEKİLDİ olur)
            if(fx.K=="dog-down"||fx.K=="scrap"||fx.K=="device-break"){var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null){u.Dead=true;u.Hp=0;}}
            if(fx.K=="evac"){var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null)u.Out=true;}
            // Tesis aşama 12 (Katar): kenardan düşen sunum kopyasında da düşer (makine yok olur, ekip üyesi kenardan düşmüş: kart VAGONDAN DÜŞTÜ)
            if(fx.K=="fall")
            {
                var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null){u.Dead=true;u.Hp=0;if(Baskin.IsSpecialist(u))u.Overboard=true;}
                if(queue.ContainsKey(fx.Unit))queue[fx.Unit]="cancel";
                Sfx.Play(Cue.RadioReport,.6f);
            }
            // Yalpa'nın kayması: sunum kopyası Fx'in varış karesine geçer (birim ve gövde, yerdeki yük, hurda); çarpan yerinde kalır
            if(fx.K=="slide"&&fx.N==1)
            {
                int nx=fx.X+fx.Dx,ny=fx.Y+fx.Dy;
                if(fx.Obj=="cargo"){machineBefore.CargoX=nx;machineBefore.CargoY=ny;}
                else if(fx.Obj=="hurda"){var from=machineBefore.Cells[fx.Y,fx.X];if(from.O!=null&&nx>=0&&nx<Baskin.N){machineBefore.Cells[ny,nx].O=from.O;from.O=null;}}
                else{var u=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(u!=null){u.X=nx;u.Y=ny;}}
            }
            if(fx.K=="break"){if(machineBefore.Cells[fx.Y,fx.X].O?.K==Baskin.StationKind)machineBefore.Collateral++;machineBefore.Cells[fx.Y,fx.X].O=null;}
            if(fx.K=="heal"&&machineBefore.Cells[fx.Y,fx.X].O is Baskin.Obj healed)healed.Hp=Math.Min(healed.Max,healed.Hp+1);
            // Olay şeridi: evrede uyanan ve kurulan makineler sonuncusu belirirken, tek haberde. Savunmada makine uyanmaz, dalgayla gelir ("wave")
            bool defenseFx=FacilityDefenseRaidText.On(State);
            if(fx.K=="spawn"&&!defenseFx&&index==State.FxList.FindLastIndex(f=>f.K=="spawn"))Announce(RaidEventKind.Wake,State.FxList.Count(f=>f.K=="spawn"));
            if(fx.K=="wave"){Announce(RaidEventKind.Wave,fx.Unit,fx.N);Sfx.Play(Cue.RadioReport,.7f);}
            // Bölge olayının adımı (adını tahta yazar, kaydı Core): kabin yolcusu sunum kopyasında da tahtadan iner, çıkar
            if(fx.K=="ev")
            {
                var rider=fx.Unit!=0?machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit):null;
                if(rider!=null&&fx.Obj=="kabin_kalk")rider.Cab=true;
                if(rider!=null&&fx.Obj=="kabin_in"){rider.Cab=false;rider.X=fx.X;rider.Y=fx.Y;}
                Sfx.Play(Cue.RadioReport,.5f);
            }
            // Tesis odası (aşama 7): pusu vuruşu makinenin yeni karesinde (sunum kopyası da oraya geçer); taşıyıcı düşünce yük yere düşer.
            // İkisi de Core'un kendi telsiz satırını yazar (örnek tahtada bu efektler gelmez)
            if(fx.K=="ambush-hit")
            {
                var m=machineBefore.Units.FirstOrDefault(x=>x.Id==fx.Unit);if(m!=null){m.X=fx.X;m.Y=fx.Y;}
                Sfx.Play(Cue.RadioReport,.6f);
            }
            if(fx.K=="cargo-drop"){machineBefore.Carrier=0;machineBefore.CargoX=fx.X;machineBefore.CargoY=fx.Y;}
            if(fx.K=="die"||fx.K=="break"||fx.K=="heal"||fx.K=="spawn"&&!defenseFx||fx.K=="wave"||fx.K=="evac"||fx.K=="ev"||fx.K=="ambush-hit"||fx.K=="cargo-drop"||fx.K=="fall")visibleLogs=Math.Min(State.Log.Count,visibleLogs+1);
            Publish(false);
        }
        public void Cancel()
        {
            if(RaidIntro.Playing)return;
            if(Busy){if(panel!=null){panel=null;Publish(false);}else if(Current?.FieldLog!=null){phaseLogHidden=true;Publish(false);}return;}
            // Baskın bitti: sonuç ekranında Esc ve sağ tık bir şey değiştirmez (duraklatmaz)
            if(Over)return;
            if(confirm||retreat){confirm=retreat=false;Publish(false);return;}
            // Tesis hamlesi kipi önce kapanır (aşama 7; örnek tahtada hiç açılmaz)
            if(Kip){ActionArmed=GearArmed=false;Publish();return;}
            if(Armed){Armed=false;Publish();return;}
            if((Selected!='\0'||SelectedOther>0)){ClearSelection();return;}
            if(panel!=null){panel=null;Publish(false);return;}
            paused=!paused;ClearHover(false);Publish(false);
        }
        /// <summary>Ek5-I7b: iki kat çözünürlük tercihini tahtanın kamerasına uygular. Anahtarı ayarlar dolabında (Ek5-Y8).</summary>
        void ApplyVideo(){if(renderQuality!=null&&cameraFraming!=null)renderQuality.SetDoubleScale(cameraFraming.Camera,VideoPrefs.RaidDoubleScale);}
        /// <summary>İki makinenin hamlesi arasındaki bekleme (saniye; 25 Aralık 2026: 0,25'ten 0,5'e).</summary>
        const float MachineGap=.5f;
        public void Speed(bool on){if(RaidIntro.Playing||!executing&&State?.Phase!="enemy")return;fast=on;if(board!=null){board.FastMachines=on;board.MachineDelay=on ? .08f : MachineGap;}Publish(false);}
        public void Retreat()
        {if(!CanInput||State.Escape)return;panel=null;if(!retreat){Ask(ref retreat);ClearHover(false);if(Kip){ActionArmed=GearArmed=false;Publish();return;}Publish(false);return;}if(Baskin.Retreat(State))Say(RaidRadioText.Retreat());retreat=false;Publish();CheckRoomEnd();}
        /// <summary>Onayı açar. Aynı anda tek onay açıktır; KURALLAR kartı ikisinin de yerine bindiğinden kapanır (Ek5-E10).</summary>
        void Ask(ref bool which){confirm=retreat=false;leaver=0;if(panel=="rules")panel=null;which=true;}
        /// <summary>Panelleri açar ve kapatır. "log" oyuncunun sırasında bütün kaydı açar ve okundu sayar; makine evresinde günlüğün satırlarını yalnız o evre
        /// için gizler ya da geri getirir, okundu saymaz (Ek5-V215).</summary>
        public void Panel(string id)
        {
            // Duraklatmada düğmeler perdenin altındadır; ? ve L de onlar gibi işlemez
            if(State==null||Over||paused)return;
            // Düğmeler geri çekilmenin onayı açıkken de görünür ve basılır: başka bir iş istemek o onayı kapatır (kişi seçmek gibi)
            retreat=false;if(id=="rules")confirm=false;
            if(id=="log"&&MachinePhase)phaseLogHidden=!phaseLogHidden;
            else{panel=panel==id?null:id;if(id=="log"){unread=false;seenLogs=LogCount;}}
            Publish(false);
        }
        /// <summary>KURALLAR kartının sayfasını çevirir (room: BU ODADA); kart kapalıyken ve duraklatmada etkisiz.</summary>
        public void TurnRules(bool room)
        {
            if(State==null||Over||paused||panel!="rules"||rulesRoom==room)return;
            rulesRoom=room;Publish(false);
        }
        bool MachinePhase=>executing||State.Phase=="enemy";
        /// <summary>Oyuncunun açtığı kaydı kapatır (sol altta tek panel, son istenen görünür; Ek5-V215): kişi seçilince, hamlesi kurulunca, emir iletilince.</summary>
        bool CloseLog(){if(panel!="log")return false;panel=null;return true;}
        void OpenPhaseLog(){CloseLog();phaseLogHidden=!PhaseLogShown;fieldLog=RaidFieldLogText.Open(State,roster);}
        /// <summary>Makine evresinde saha günlüğü kendiliğinden açılır mı (SonSalter_TelsizKonusmalari: hayır, evreyi telsiz kutusu anlatır; L yine açar).</summary>
        static bool PhaseLogShown=>RaidTheme.Active==null||RaidTheme.Active.Bool("hud.ek5.radio.phaseLog",true);
        /// <summary>Saha günlüğü: makine evresinde kendiliğinden, oyuncunun sırasında kayıt açıkken; yoksa null (Ek5-E9).</summary>
        RaidFieldLogModel FieldLog(RaidViewModel vm)
        {
            if(vm.Finished)return null;
            if(!MachinePhase)return panel=="log"?RaidFieldLogText.Record(vm.Log,vm.Turn):null;
            var phase=phaseLogHidden?null:RaidFieldLogText.Phase(fieldLog);return phase?.Lines.Length>0?phase:null;
        }
        /// <summary>Telsiz kaydının satır sayısı (tesiste önceki odaların ve kapanışın satırları dahil).</summary>
        int LogCount=>chainLog.Count+State.Log.Count+endLog.Count;
        // Sonuç kartı gelene kadar (S7: kararma 0,4 s + kayma 0,25 s) girdi kilitli
        public void Continue(){if(Busy||State==null||!Over||finishedAt<0||Time.unscaledTime-finishedAt<ResultLockSeconds)return;Finish();}
        // ---------- Tesis odasının sonu: rapor, sonuç (Session null iken hiçbiri çalışmaz) ----------
        /// <summary>
        /// Oda bittiyse (evre pass, won ya da lost) raporu dosyalar (raid_room); tek odanın raporu baskını kapatır (Ek 5), sonuç kartı gelir.
        /// Odanın bittiği her yerden açıkça çağrılır; birden çok çağrı zararsız.
        /// </summary>
        void CheckRoomEnd()
        {
            if(Session==null||State?.Room==null||chainClosed)return;
            if(State.Phase!="won"&&State.Phase!="lost")return;
            if(executing||resolving||(board!=null&&board.Busy))return;
            RoomReport report;
            try{report=Session.Preview(State);}catch(InvalidOperationException e){FailRoom(e.Message);return;}
            var before=Session.Filed.Count>0?Session.Filed[Session.Filed.Count-1]:null;
            var filed=Session.File(report);
            if(!filed.Ok){FailRoom(filed.Msg);return;}
            // Gözcünün kapanış satırı aşağıda yazılır: emrin yayını biter
            chainClosed=true;chainError=null;onAir=false;
            // Komuta odasına dönüşün satırı (§7; SiginakCrt.Depart okur). Kayda girmez
            RadioHandoff.Line=ReturnLine();
            endLog.AddRange(FacilityRaidText.Closed(State.Params,report,before,Rules));
            endLog.AddRange(FacilityDefenseRaidText.Closed(State.Params,report));
            Publish();
        }
        /// <summary>Dönüşün telsiz satırı: son çıkan uzman konuşur, yoksa ayaktaki ilk kişi. Ayakta dönen <c>!Dead</c>; taşınan: düşmüş ama çıkarılmış
        /// (çıktı, son nefes ya da sedye); dönmeyen: öteki düşenler. Köpek ve tutsak sayılmaz.</summary>
        RadioLine ReturnLine()
        {
            var team=State.Units.Where(Baskin.IsSpecialist).ToList();
            // Savunmada kapı yok: kanat tutulduysa düşen herkes ekiple döner (RaidChain.IsExtracted), tutulmadıysa hiçbiri
            bool defense=FacilityDefenseRaidText.On(State);
            bool Carried(Baskin.Unit u)=>defense?State.Phase=="won":u.Out||FacilityMoveText.GoesWithTeam(u)||FacilityMoveText.OnStretcher(State,u)||Baskin.CarrierOf(State,u)!=null;
            var home=team.Where(u=>!u.Dead).ToList();
            var carried=team.Where(u=>u.Dead&&Carried(u)).Select(RaidRadioNews.Called).ToList();
            var lost=team.Where(u=>u.Dead&&!Carried(u)).Select(RaidRadioNews.Called).ToList();
            var last=exits.Select(id=>home.FirstOrDefault(u=>u.Id==id&&u.Out)).LastOrDefault(u=>u!=null)??home.FirstOrDefault();
            return RaidRadioText.Return(SquadName,last==null?SquadName:RaidRadioText.Speaker(last),home.Count,carried,lost,State.Phase=="won",defense);
        }
        /// <summary>
        /// Kayda geçen paftalar (§7.2–7.3; <see cref="RaidViewModel.TapeSheets"/>): bu baskında raporu dosyalanan odalardan planı Core'da bilinenler (<see cref="Simulation.FacilityKnown"/>;
        /// oda dosyalanınca <c>AdvanceRaidRoom</c> öğrenir), ilk dosyalanış sırasıyla, pafta numarası. Raporlar simülasyondan okunduğu için
        /// kayıttan devamda da aynı; evrakla ya da dinlemeyle önceden bilinen ama girilmemiş oda burada yoktur. Örnek tahtada boş.
        /// </summary>
        int[] TapeSheets()
        {
            // Ek 5 (Ek5-A7a, Ek5-S54): emrin tek odası tek paftadır (PAFTA 1); raporun odası kimliğe RaidChain.RoomIdAt ile çevrilir (dizin 3)
            var p=Session?.Params;if(p?.Rooms==null)return Array.Empty<int>();
            return Session.Filed.Any(r=>r!=null&&RaidChain.RoomIdAt(p,r.Room) is string id&&Session.Sim.FacilityKnown(id))?new[]{1}:Array.Empty<int>();
        }
        /// <summary>Oda raporu reddedildi (olmamalı): baskın durur, Enter yeniden dener.</summary>
        void FailRoom(string why)
        {
            chainError=why;onAir=false;Debug.LogError("Tesis baskını: "+why);
            rejected=new RaidEventModel{Kind=RaidEventKind.Rejected,Reason=why};Publish(false);
        }
        void RetryRoom(){chainError=null;rejected=null;CheckRoomEnd();}
        /// <summary>Olay şeridine haber ekler (Ek5-V227); şerit sırayla gösterir. <paramref name="count"/>: makine, <paramref name="wave"/>: dalganın numarası.</summary>
        void Announce(RaidEventKind kind,int count=0,int wave=0)=>events.Add(new RaidEventModel{Kind=kind,Count=count,Wave=wave});
        const float ResultLockSeconds=.6f;
        float finishedAt=-1;
        protected virtual int BlueprintSheet=>Math.Max(1,Math.Min(3,State.Params.RaidNumber));
        protected virtual int BlueprintShift=>0;
        protected virtual string CrateContents=>string.Empty;
        protected abstract void Finish();
        /// <summary>Harekâtın sivil güveni (baskından önceki değer, tavan, istasyon başına bedel); harekât yoksa tavan 0.</summary>
        protected virtual (int Trust,int Max,int PerStation) TrustStake=>(0,0,0);
        protected void Publish()=>Publish(true);
        protected void Publish(bool redraw)
        {
            if(State==null)return;
            var display=executing?machineBefore:State;
            var unit=Unit();var moves=unit!=null&&!Armed&&!Kip&&Baskin.CanMove(State,unit)?Baskin.Reachable(State,unit):new List<Baskin.Pt>();
            // Tesis hamlesi ya da ekipman eylemi kuruluyken (aşama 7, 9) hedefler ve önizleme eylemin; yürüyüş boyası kapalı
            var targets=unit==null?new List<Baskin.Pt>():Kip?Baskin.ActionTargets(State,unit,KipKind,KipOther):Armed&&Baskin.CanAct(State,unit)?Baskin.Targets(State,unit,armedAbility):new List<Baskin.Pt>();
            bool onTarget=hover.HasValue&&targets.Any(p=>p.X==hover.Value.x&&p.Y==hover.Value.y);
            preview=!onTarget?null:Kip?Baskin.PreviewAction(State,unit.Id,KipKind,hover.Value.x,hover.Value.y,KipOther):Baskin.Preview(State,unit.Id,hover.Value.x,hover.Value.y,armedAbility);
            var walk=preview==null&&hover.HasValue&&moves.Any(p=>p.X==hover.Value.x&&p.Y==hover.Value.y)?hover:null;
            walking=walk.HasValue;
            // Olaysız odada yalnız kırağının buzu (Core işareti olaydan bağımsız verir)
            hazards=State.Ev==null?Baskin.Hazards(State) is Baskin.HazardView frost&&frost.Marks.Count>0?frost:null:preview!=null?preview.Hazards:walk.HasValue?Baskin.PreviewMove(State,unit.Id,walk.Value.x,walk.Value.y):Baskin.Hazards(State);
            bool loot=Baskin.IsLoot(State);
            // Taşıyıcı ve kaçış sunum kopyasından: makine evresinde düşüş ya da tahliye efekti oynayınca görünür
            var carrier=display.Carrier!=0?display.Units.FirstOrDefault(u=>u.Id==display.Carrier):null;
            var vm=new RaidViewModel{IsLootMission=loot,Escaping=display.Escape&&State.Phase!="won"&&State.Phase!="lost",CargoLost=carrier!=null&&carrier.Dead,CanRetreat=!State.Escape,Turn=display.Turn,Phase=executing?"enemy":State.Phase,Locked=State.Phase!="player"||Busy,AbilityArmed=Armed,CanUndo=State.Hist.Count>0,
                EndConfirm=confirm,LeaveConfirm=confirm&&leaver!=0,RetreatArmed=retreat,FastMachines=fast,Paused=paused,OpenPanel=panel,LogUnread=unread,ActionArmed=ActionArmed,GearArmed=GearArmed,CargoOnFloor=Session!=null&&display.CargoX>=0,
                Stations=stationForms.Select(s=>new RaidStationModel{Hp=display.Cells[s.y,s.x].O is Baskin.Obj o&&o.K==Baskin.StationKind?o.Hp:0,Max=s.max,Cell=Cell(s.x,s.y)}).ToArray(),AbilityTip=RegionTip(loot),
                Moves=moves.Select(p=>new Vector2Int(p.X,p.Y)).ToArray(),AbilityTargets=targets.Select(p=>new Vector2Int(p.X,p.Y)).ToArray()};
            // Fare yürüyüş karesinde: seçili birimin oraya yolu (Core'un yürüyüş kuralı; 2026-11-24, tahta çizer, parça bu yoldan yürür)
            if(walk.HasValue&&Baskin.MovePath(State,unit,walk.Value.x,walk.Value.y) is List<Baskin.Pt> walkPath)vm.MovePath=walkPath.Select(p=>new Vector2Int(p.X,p.Y)).ToArray();
            // Tesiste önceki odaların kırdıkları açılışta donar (collateralBefore; örnek tahtada 0): son oda dosyalanınca çift sayılmaz
            var stake=TrustStake;vm.TrustMax=stake.Max;vm.Trust=Math.Max(0,stake.Trust-(collateralBefore+display.Collateral)*stake.PerStation);
            var region=GameData.Find(State.Params.Region);
            vm.CrateContents=loot?CrateContents:string.Empty;vm.BlueprintSheet=State.Room!=null?1:BlueprintSheet;/* Ek 5 (Ek5-A7a, Ek5-S54): emrin tek odası tek pafta, pafta 1'in yerinde */vm.BlueprintShift=BlueprintShift;
            // Tesis odası: kanadın numarası ve dönüş (konum verisi); örnek tahtada 0 / false
            vm.BlueprintWing=State.Room?.Wing??0;vm.Stretcher=FacilityMoveText.Stretcher(State);
            // Tesis aşama 11: savunma (konum verisi, geri çekilme metni, kurallar kartı); saldırıda false. Ek 5 (Ek5-A7a, Ek5-S8 a):
            // savunma tek oda, İÇERİ ÇEKİL ve oda terk bedeli yok. Katar'ın takibi kalktı (Ek5-S5): AYIR ve takip notu yazılmaz
            bool defense=FacilityDefenseRaidText.On(State);vm.BlueprintDefense=vm.Defense=defense;
            if(defense){vm.RetreatBody=FacilityDefenseRaidText.RetreatBody(FallTrust);vm.RulesDefense=FacilityDefenseRaidText.Rules();}
            vm.BlueprintBuilding=region==null?Loc.T("Saha"):region.Building;
            // Kilit niyetinin hedef karesindeki uzman: kartında “KİLİT TEHDİDİ · #n” (S6c)
            var locks=State.Phase=="player"?Baskin.Intents(State).Where(i=>i.Kind=="lock"&&i.HasTarget&&!i.TargetNone).ToList():new List<Baskin.IntentView>();
            // Bölge olayının uyarısı (“KAYNAK: 1 hasar”): kilit tehdidinden sonra; asansör kabinindeki ve donmuş uzman da kartında
            string Threat(Baskin.Unit u){if(u.Cab&&!u.Dead)return Loc.T("KABİNDE · bir evre tahtada yok");var i=!Baskin.OnBoard(u)?null:locks.FirstOrDefault(x=>x.TargetX==u.X&&x.TargetY==u.Y);
                if(i!=null)return Loc.F("KİLİT TEHDİDİ · #{0}",i.Order);var w=Baskin.OnBoard(u)?hazards?.Warnings.FirstOrDefault(x=>x.Unit==u.Id):null;return w!=null?w.Text:u.Frozen&&Baskin.OnBoard(u)?Loc.T("DONMUŞ · bu tur yürüyemez"):null;}
            vm.Team=Roster().Select(letter=>
            // Kadroda olmayan uzman sığınakta yaralı (yedek de yok): kart kapalı, YARALI damgalı
            {var u=display.Units.FirstOrDefault(x=>Baskin.IsSpecialist(x)&&Baskin.UnitKey(display,x)==letter);if(u==null)return FallenCard(letter)??new RaidTeamModel{Letter=letter,Name=PersonalName(letter),Down=true,Absent=true};
            return new RaidTeamModel{Letter=letter,Initial=Baskin.UnitInitial(u),PortraitKey=u.PersonName,Name=PersonalName(letter),Hp=u.Hp,Max=u.Max,MoveRange=FacilityMoveText.RangeNow(display,u),Power=Math.Max(1,u.Power),Equipment=EquipmentLabels(u),Selected=Selected==letter,Move=!Busy&&Baskin.CanMove(State,u),Ability=!Busy&&Baskin.CanAct(State,u),Armed=Selected==letter&&(Armed||Kip),Down=u.Dead,DownText=BodyText(display,u),Out=u.Out,Armor=u.Armor,Rookie=Rookie(u),Threat=Threat(u),Person=FacilityMoveText.Who(u),Role=RoleLine(u),Carrying=display.Carrier==u.Id};}).ToArray();
            // Tesis aşama 9: köpeğin dördüncü kartı (örnek tahtada ve köpeksiz kadroda yok)
            if(DogCard(display,Threat) is RaidTeamModel dogCard)vm.Team=vm.Team.Append(dogCard).ToArray();
            vm.Targets=targetForms.Select(t=>{var o=display.Cells[t.y,t.x].O;
                return new RaidTargetModel{Name=loot?Loc.T("İkmal kasası"):t.kind=="node"?Loc.T("Düğüm"):Loc.T("Çekirdek"),
                Thumb=loot?"thumb_crate":"thumb_cabinet_"+t.kind,Hp=o?.Hp??0,Max=t.max,Armor=true,Broken=o==null,Cell=Cell(t.x,t.y)};}).ToArray();
            // Kapı satırı (can taşımaz) hedeflerin başında: kaçışta "Tesisin girişi"
            var gate=FacilityRaidText.GateRow(State);if(gate!=null)vm.Targets=new[]{gate}.Concat(vm.Targets).ToArray();
            // Tesis aşama 11: savunmada bu odaya gelecek ilk dalga (“DALGA 2/3 · 3 makine · 5. tur”; can taşımaz)
            if(defense&&FacilityDefenseRaidText.WaveRow(State,Rules) is RaidTargetModel wave)vm.Targets=vm.Targets.Append(wave).ToArray();
            // Bölge özelliğinin işareti, amaç satırı; telsizin okunmamış satırları; makine hamlesi
            var trait=State.Params?.Traits?.FirstOrDefault(t=>Baskin.RegionTraits.ContainsKey(t));
            vm.TraitGlyph=trait!=null?SiginakGlyphs.Trait(trait,true):null;
            vm.Place=State.Room!=null?DeskText.Upper(State.Room.Name):Room!=null?DeskText.Upper(Room):null;
            // Tesis aşama 11: savunmada şerit dalga turlarını taşır (Core DefenseWaves, terk gecikmesi dahil; bölge olayı yok)
            // Ek5-G7: geçmiş turlar şeridin o turda gösterdiğinden (tasarımda soluk çubuk); çubuğun rengi ve "her tur" kuralın stilinden
            vm.TurnEvents=defense?FacilityDefenseRaidText.TurnEvents(State):TurnStrip(hazards?.Turns,preview==null&&!walk.HasValue);
            var turnRule=defense?null:EventRuleStyle();
            vm.RuleAlwaysOn=turnRule!=null&&turnRule.EveryTurn;
            vm.TurnEventColor=vm.TurnEvents==null&&!vm.RuleAlwaysOn?null:turnRule!=null?turnRule.UiMark:DefaultTurnMark();
            vm.TurnEventIcon=vm.TurnEventColor==null?null:turnRule==null?"dalga":TurnIcon(turnRule);
            // Kurallar kartının lejantında kanalın binadaki adı (varsayılan kitte yok)
            vm.CableName=RaidKitText.Cable(KitId);
            // Ek5-I6a: kartın BU ODADA sayfası (makineler ekrandaki tahtadan)
            if(panel=="rules"){vm.RulesRoom=rulesRoom;vm.RoomRules=RaidRoomRulesText.Groups(State,display);}
            // Kaçışta amaç ekibi girişten çıkarmak (taşıyıcı tahtadaysa malzemeyle). Sunum kopyasından: makine evresinde yükün düşüşü
            // cargo-drop oynayınca görünür (taşıyıcı gibi). Ek 5 (Ek5-A7b düzeltme): tesiste taşıyıcının düşüşünü hep
            // cargo-drop izler (Core DropCargo); evrede "die" ile cargo-drop arasında yük sunum kopyasında hâlâ taşıyıcıda sayılır, amaç satırı
            // evreden önceki gibi kalır (tek odada taşıyıcı yalnız son çıkışta düşer; örnek tahtada yük düşmez, kaybolur)
            bool carrying=carrier!=null&&(Baskin.OnBoard(carrier)||executing&&carrier.Dead&&display.Room!=null);
            vm.Goal=defense?FacilityDefenseRaidText.Goal(State):FacilityRaidText.Goal(display)??(vm.Escaping?(carrying?Loc.T("Amaç: malzemeyle girişten çık"):Loc.T("Amaç: ekibi girişten çıkar")):loot?Loc.T("Amaç: kasadan ikmal al"):targetForms.Count>1?Loc.T("Amaç: ikisini de kır"):Loc.T("Amaç: kır"));
            vm.LogUnreadCount=unread?Math.Max(1,LogCount-seenLogs):0;
            // Yayın bilgisi ve kayda geçen paftalar (§7.3; örnek tahtada boş)
            vm.OnAir=onAir;vm.Radio=radio;vm.RadioHold=executing;vm.TapeSheets=TapeSheets();
            vm.MachineMoves=roster.Count;vm.MachineMove=Math.Min(roster.Count,queue.Values.Count(q=>q=="done"||q=="cancel")+(queue.Values.Any(q=>q=="now")?1:0));
            if(unit!=null)
            {
                // Aşama 9: köpek ve tutsak kendi kartıyla (başlık, disk harfi; yalnız Hareket satırı, Q ve yetenek yok)
                bool specialist=Baskin.IsSpecialist(unit);
                vm.UnitCard=specialist?vm.Team.First(u=>u.Selected&&u.UnitId==0):OtherCard(unit,vm.Team);
                // Kayıt 28 (21 Aralık 2026): Hareket ve Zırh plakası satırları kalktı; yetenek satırları kişinin kitlerinden (her kite bir satır),
                // ikmal görevinde bitişik kasa varken İkmal alma. Haklar canlandırma sürerken de okunur (satırlar sönüp yanmaz)
                bool canAct=Baskin.CanAct(State,unit);
                var choices=specialist?AbilityChoices(unit):new List<string>();
                string ability=ArmedAbility??choices.FirstOrDefault();
                // Suda ve düşen birini taşırken eylem yok: satırlar nedeniyle
                string blocked=unit.Carry!=0?FacilityGearText.CarryReason:FacilityConditionText.InFlood(State,unit)?FacilityConditionText.FloodReason:unit.Fired?FacilityMoveText.SpentReason(unit):null;
                vm.UnitRows=choices.Select(ab=>ab==Baskin.CrateAbility
                    ?new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("İkmal alma"),Detail=blocked??Loc.T("bitişik kasa"),Value=Loc.T("bitişik kare"),Reach="1",Armed=Armed&&armedAbility==ab,Used=!canAct,Spent=unit.Acted}
                    :new RaidCardRow{Icon="ic_bolt_s",Text=AbilityName(ab,false),Detail=blocked??AbilityRange(ab,unit.Charges),Value=AbilityValue(ab,unit.Charges),Reach=AbilityReach(ab),Armed=Armed&&armedAbility==ab,Used=!canAct,Spent=unit.Acted}).Select((row,i)=>RaidMoveInfoText.TagAbility(row,unit,choices[i],loot)).ToArray();
                // 22 Aralık 2026: kapıda duran kişinin Çık satırı (kartın en üstünde; kapıya basan kendiliğinden çıkmaz)
                vm.ExitRow=RaidMoveInfoText.TagExit(FacilityRaidText.ExitCardRow(State,unit));
                // Ek5-E5b: damga (KİLİTLİ)
                vm.UnitCard.Stamp=PersonStamp(State,unit);
                // Revizyon 2 · S6 (Soru 7'nin ara cevabı): yalnız adlar
                vm.Effects=RaidMoveInfoText.AbilityEffects(unit,ability);
                if(!specialist)vm.Effects=Array.Empty<string>();
                // §B.9 su basmış bölme: suda yalnız yürür
                if(specialist&&!Kip&&FacilityConditionText.InFlood(State,unit))vm.Effects=new[]{Loc.T("Suda eylem yok"),Loc.T("yalnız yürür")};
                if(specialist&&!Kip&&unit.Carry!=0)vm.Effects=new[]{Loc.T("Taşırken eylem yok"),Loc.T("yalnız yürür")};
                // Tesis aşama 9: uzmanın ekipman satırı (tek satır; R fişi kullanılabilirken ya da kip açıkken). Örnek tahtada ve ekipmansızda yok
                if(FacilityGearText.GearRow(State,unit,GearArmed?gearKind:null) is RaidCardRow gearRow){vm.GearRows=new[]{RaidMoveInfoText.TagGear(gearRow,State,unit,GearArmed?gearKind:null)};vm.GearKey=GearArmed||!gearRow.Used?0:-1;}
                // Tesis odası (aşama 7): bu odada anlamlı hamleler; kullanılamayan soluk ve nedeniyle. E fişi kip kapalıyken E'nin kuracağı
                // satırda, açıkken kurulu satırda. Kurulu hamlenin iki etkisi alt düğmelerde (örnek tahtada seçenek yok: hepsi bugünkü)
                var options=FacilityMoveText.Options(State,unit);
                actionRowMap=null;
                // Ek5-E5b (Ek5-S5): Katar'da Levye'linin (eski Teknisyen) AYIR satırı, hamlelerin altında. Hedefi olmadığından kullanılamaz: tık ve
                // Q açmaz (dizini seçeneklerin dışında, ChooseAction bir şey yapmaz)
                bool detachRow=specialist&&Baskin.HasAbility(unit,"sabotaj")&&FacilityConditionText.IsKatar(State);
                // Kayıt 28 (21 Aralık 2026): şarta bağlı hamleler yalnız şart sağlanınca (kullanılabilir ya da kurulu); kartta en çok MaxCardRows
                // satır, aşarsa taşımanın sonraki gövde satırları gizlenir (E döngüsünde ve tahta tıkıyla yine seçilir)
                var shown=Enumerable.Range(0,options.Count).Where(i=>options[i].Usable||ActionArmed&&options[i].Kind==actionKind&&options[i].Other==actionOther).ToList();
                if(shown.Count>0)
                {
                    int room=MaxCardRows-(vm.ExitRow!=null?1:0)-vm.UnitRows.Length-vm.GearRows.Length-(detachRow?1:0);
                    var drags=shown.Where(i=>options[i].Kind==Baskin.ActCarry).Skip(1).ToList();
                    for(int k=drags.Count-1;k>=0&&shown.Count>room;k--)shown.Remove(drags[k]);
                    vm.ActionRows=shown.Select(i=>options[i]).Select(o=>RaidMoveInfoText.TagMove(new RaidCardRow{Icon=FacilityMoveText.Icon(o.Kind),Text=o.Name,Detail=o.Shown,Value=o.Value,Reach=o.Reach,Armed=ActionArmed&&o.Kind==actionKind&&o.Other==actionOther,Used=!o.Usable,Spent=o.Spent},State,unit,o.Kind)).ToArray();
                    int key=ActionArmed?options.FindIndex(o=>o.Kind==actionKind&&o.Other==actionOther):options.FindIndex(o=>o.Usable);
                    vm.ActionKey=shown.IndexOf(key);
                }
                if(shown.Count<options.Count)actionRowMap=shown.ToArray();
                if(detachRow)vm.ActionRows=vm.ActionRows.Append(RaidMoveInfoText.TagDetach(new RaidCardRow{Icon="ic_bolt_s",Text=FacilityConditionText.DetachLabel,Detail=string.Empty,Used=true})).ToArray();
                if(Kip)vm.Effects=FacilityMoveText.Effects(State,unit,KipKind).Texts;
            }
            if(preview!=null)vm.CollisionTiles=preview.Fx.Where(f=>f.K=="push"&&!preview.Moves.Any(m=>m.Unit==f.Unit)).Select(f=>new Vector2Int(f.X+f.Dx,f.Y+f.Dy)).ToArray();
            if(hoverVisible&&hover.HasValue)vm.HoverCard=Inspector(hover.Value);
            // 21 Aralık 2026: baskında tuş kısaltmaları yazılmaz (tuşlar çalışır)
            vm.Status=confirm&&leaver!=0?Loc.T("Yerde yatan var. Yine de çık ya da vazgeç."):confirm?(AtGate.Any()?Loc.T("Kapıda çıkmayan kişi var. Emri yine de ilet ya da vazgeç."):Loc.T("Kullanılmamış haklar var. Emri yine de ilet ya da vazgeç.")):retreat?Loc.T("Geri çekilmek için tekrar bas."):paused?Loc.T("DURAKLATILDI"):panel=="log"?(Room!=null?Loc.F("TELSİZ KAYDI · Ekip {0} girişinde.",Room):Loc.T("TELSİZ KAYDI · Ekip harekete hazır.")):null;
            Enrich(vm,display);ApplyFixture(vm);Current=vm;if(board!=null)board.LabelsHidden=vm.Finished;FocusOn(vm);
            // Ek5-D1a: girdinin kilidi her yayımda yazılır (yalnız yeniden çizimde değil): duraklatma ve geri çekilme onayı Publish(false) ile
            // açılıp kapanır; kapanınca tahta imlecin altındaki kareyi yeniden bildirir ve tık alır
            if(board!=null&&!Busy){if(redraw)Draw(vm);board.InputEnabled=State.Phase=="player"&&!paused&&!Busy&&!retreat;}
            Changed?.Invoke(vm);
        }
        protected virtual void ApplyFixture(RaidViewModel vm){}
        /// <summary>
        /// Köpeğin dördüncü ekip kartı (aşama 9, K2): seçili köpek, yoksa ayaktaki ilk, yoksa ilk köpek (sahibin kadro sırası). Ad KÖPEK,
        /// eşya satırı sahibi (birden çok köpekte "+n köpek"), düşünce TAHTADAN ÇEKİLDİ. Örnek tahtada ve köpeksiz kadroda null.
        /// </summary>
        RaidTeamModel DogCard(Baskin.BState display,System.Func<Baskin.Unit,string> threat)
        {
            if(State.Room==null)return null;
            var dogs=display.Units.Where(Baskin.IsDog).OrderBy(d=>d.Owner).ThenBy(d=>d.Id).ToList();if(dogs.Count==0)return null;
            var u=dogs.FirstOrDefault(d=>d.Id==SelectedOther)??dogs.FirstOrDefault(Baskin.OnBoard)??dogs[0];
            var live=State.Units.FirstOrDefault(d=>d.Id==u.Id)??u;
            string owner=FacilityGearText.OwnerName(State,u);
            string equipment=string.IsNullOrEmpty(owner)?null:dogs.Count>1?Loc.F("Sahibi: {0} · +{1} köpek",owner,dogs.Count-1):Loc.F("Sahibi: {0}",owner);
            int commands=Baskin.DogCommandsFor(State,u);
            if(commands>1) equipment=Loc.F("{0} · {1}/{2} komut",equipment,commands-u.DogCommands,commands);
            bool selected=SelectedOther==u.Id;
            return new RaidTeamModel{Letter=Loc.T("Ö")[0],UnitId=u.Id,Dog=true,Name=Loc.T("KÖPEK"),Hp=u.Hp,Max=u.Max,MoveRange=FacilityMoveText.Range(u),
                Equipment=equipment,Person=Loc.T("Köpek"),Role=equipment,Carrying=display.Carrier==u.Id,Selected=selected,Move=!Busy&&Baskin.CanMove(State,live),Ability=!Busy&&Baskin.CanAct(State,live),Armed=selected&&Kip,Down=u.Dead,DownText=u.Dead?Loc.T("TAHTADAN ÇEKİLDİ"):null,Out=u.Out,Threat=u.Dead?null:threat(u)};
        }
        /// <summary>Seçili uzman olmayan birimin yetenek kartı başlığı (aşama 9): köpekte "KÖPEK · sahibi" (dördüncü kartın modeli),
        /// tutsakta "MAKİNE · TUTSAK · {k} TUR" / "… · SON TUR" ve makinenin kısa harfi.</summary>
        RaidTeamModel OtherCard(Baskin.Unit u,RaidTeamModel[] team)
        {
            var card=team.FirstOrDefault(t=>t.UnitId==u.Id);
            string name=Baskin.IsDog(u)?FacilityGearText.DogName(State,u):Loc.F("{0} · {1}",DeskText.Upper(Baskin.UnitTypes[u.Type].Name),FacilityGearText.CaptiveText(State,u));
            return new RaidTeamModel{Letter=card?.Letter??Baskin.UnitTypes[u.Type].Short[0],UnitId=u.Id,Dog=Baskin.IsDog(u),Name=name,Hp=u.Hp,Max=u.Max,MoveRange=FacilityMoveText.Range(u),Selected=true,
                Person=card?.Person??Baskin.UnitTypes[u.Type].Name,Role=card!=null?card.Role:FacilityGearText.CaptiveText(State,u),Carrying=State.Carrier==u.Id,
                Move=!Busy&&Baskin.CanMove(State,u),Ability=!Busy&&Baskin.CanAct(State,u),Armed=Kip,Armor=u.Armor,Down=u.Dead};
        }
        /// <summary>Kadro sığınaktan gelir: yedek uzman (acemi) ve takılı zırh plakası.</summary>
        protected virtual string EquipmentLabels(Baskin.Unit u)
        {
            var items=new List<string>();
            // Kayıt 28: panodan gelen kadroda kişinin kitleri (yeteneklerinden), eski türlerde rolün kiti
            if(u.Type==Baskin.FieldType)items.AddRange(Baskin.AbilitiesOf(u).Select(KitName));
            else if(!string.IsNullOrEmpty(u.PersonId))items.Add(PlanningBoardData.EquipmentName("kit_"+u.Type));
            if(u.Armor>0)items.Add(PlanningBoardData.EquipmentName("armor"));
            // Tesis aşama 9: ekipman ve kalan hakkı (örnek tahtada Gear null)
            if(!string.IsNullOrEmpty(u.Gear))items.Add(GearLabel(u,u.Gear));
            return string.Join(Loc.T(" · "),items);
        }
        /// <summary>Ekip kartının ekipman yazısı (aşama 9): "{ad} · {n} hak", hak bitince üstü çizili; köpek (sürekli) yalnız adı; uzmanın
        /// baskına götürmediği eşya (dinlenen köpek) adı.</summary>
        protected static string GearLabel(Baskin.Unit u,string kind)
        {
            string name=PlanningBoardData.EquipmentName(kind);
            if(u.Gear!=kind||kind==FacilityGear.Dog||u.GearLeft<0)return name;
            return u.GearLeft<=0?Loc.F("<s>{0}</s>",Loc.F("{0} · {1} hak",name,0)):Loc.F("{0} · {1} hak",name,u.GearLeft);
        }
        /// <summary>Tesis odasında düşenin ekip kartı durumu (aşama 7): tesisten çıkarıldı ya da yerde (karesiyle). Son nefes (Core:
        /// <see cref="Baskin.Unit.Breath"/>, baskın biterken bu evrede düşüp ekiple giden) yerde değil: Core'un oda raporundaki gibi çıkarıldı
        /// (Body 2; Ek 5: tek odada geçiş yok, gövde kapıda beklemez). Örnek tahtada ve ayaktakinde null (kart bugünkü DÜŞTÜ'yü yazar).
        /// Baskın bitince sedyeyle çıkarılan da (<see cref="FacilityMoveText.OnStretcher"/>; Ek5-S76 a).</summary>
        /// <para>Tesis aşama 12 (Katar): kenardan düşen (<see cref="Baskin.Unit.Overboard"/>) "VAGONDAN DÜŞTÜ" (gövde değil).</para>
        string BodyText(Baskin.BState shown,Baskin.Unit u)=>State?.Room==null?null:u.Overboard?FacilityConditionText.CardOverboard():!Baskin.IsBody(u)?null:u.Out||u.Breath||FacilityMoveText.OnStretcher(shown,u)?Loc.T("ÇIKARILDI"):Baskin.CarrierOf(shown,u) is Baskin.Unit by?Loc.F("SIRTTA · {0}",FacilityMoveText.Who(by)):Loc.F("YERDE · {0}",Cell(u.X,u.Y));
        bool Rookie(Baskin.Unit u)
        {
            var squad=State?.Params?.Squad;if(squad==null)return false;
            // Kayıt 28: panodan gelen kadroda cep sırasıyla (hepsi aynı türde)
            var slot=u.Type==Baskin.FieldType&&u.Slot>=0&&u.Slot<squad.Count?squad[u.Slot]:squad.FirstOrDefault(s=>s.Type==u.Type);
            return slot?.Rookie==true;
        }
        /// <summary>Yeteneği veren kitin adı (kayıt 28: sabotaj Levye, emp EMP kiti, kanca Kanca).</summary>
        static string KitName(string ability)=>PlanningBoardData.EquipmentName(PlanningBoardData.KitKinds.FirstOrDefault(k=>PlanningBoardData.KitAbility(k)==ability)??PlanningBoardData.KitKinds[0]);
        /// <summary>Kişi kartının adın altındaki satırı (Ek5-E5a): kayıt 28'de kişinin kitleri ("Levye · Kanca", kitsizde "Kitsiz"), eski
        /// türlerde rolü; yedekte "… · YEDEK". Kişisiz kadroda ad zaten roldür: boş ya da "YEDEK".</summary>
        string RoleLine(Baskin.Unit u)
        {
            var kits=Baskin.AbilitiesOf(u);
            string role=string.IsNullOrEmpty(u.PersonName)?null:u.Type!=Baskin.FieldType?Baskin.UnitTypes[u.Type].Name:kits.Count==0?Loc.T("Kitsiz"):string.Join(Loc.T(" · "),kits.Select(KitName));
            return !Rookie(u)?role:role==null?Loc.T("YEDEK"):Loc.F("{0} · YEDEK",role);
        }
        /// <summary>
        /// Seçili kişinin damgası (Ek5-E5b): KİLİTLİ, makinenin kilidi (<c>Unit.Locked</c>; bu tur yürüyemez, kuru karede yeteneği serbest). Donmuş kişi damga almaz.
        /// </summary>
        static string PersonStamp(Baskin.BState B,Baskin.Unit u)
        {
            return B.Phase=="player"&&u.Locked?Loc.T("KİLİTLİ"):null;
        }
        IEnumerable<RaidCardRow> KitRows(Baskin.Unit u,bool rookie)
        {
            if(u.Armor>0)yield return new RaidCardRow{Icon="mk_armor_13",Text=Loc.T("Zırh plakası"),Detail=Loc.T("ilk hasarı karşılar"),Good=true};
            if(rookie&&Rookie(u))yield return new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Yedek uzman"),Detail=Loc.T("bir eksik canla")};
        }
        /// <summary>İnceleme kartında türün rengi (PROMPT_rev6_ek5.md §3.7): makine, hedef ve kopya dolabı YZ'nin, telsiz istasyonu ekibin; ikmal kasası,
        /// engel ve yatan gövde nötr.</summary>
        static RaidInspectTone InspectTone(Baskin.Unit u,Baskin.Obj o,bool loot)
            =>u!=null?(u.Side=='e'?RaidInspectTone.Ai:RaidInspectTone.Own):o==null?RaidInspectTone.Plain:o.K==Baskin.StationKind?RaidInspectTone.Station:
                o.K=="spawner"||Baskin.IsTarget(o.K)&&!loot?RaidInspectTone.Ai:RaidInspectTone.Plain;
        /// <summary>Bu tur uyanan ya da dalgayla gelen makine (tahtanın UYANDI / GELDİ etiketiyle aynı veri); tahta yoksa false.</summary>
        bool Arrived(Baskin.Unit u)=>board!=null&&board.JustWoke(u.Id);
        /// <summary>Üstüne gelinen karenin kartı; satırları kartın sınırında kesilir (<see cref="RaidInspectText.Fit"/>).</summary>
        RaidInspectorModel Inspector(Vector2Int tile)
        {
            var rule=RuleTileStyle(tile);
            // Ek5-S154 (d), Ek5-S155 (a): kuralın karesinde kuralın kartı: "<KURAL> · <kare>", CAN yok, iki kısa satır (RaidRuleCardText). Karede
            // birim ya da makine duruyorsa kart yalnız kural bu tur o karede işliyorsa kuralındır (RaidRuleCardText.Acts: kalıp var; tasarımın A1,
            // A3, A7, A8, A10'u); işlemiyorsa birimin ya da makinenin kartı (tasarımın E2'si: bant karesinde ÇOĞALTICI; makine kartı Ek5-S117).
            // Boş kural karesi kuralın kartı. Karar anının önizlemesi (yetenek ya da hamle hedefi, yürüyüş) kartı bugünkü gibi taşır; yalnız Açık
            // kenar'ın düşme önizlemesi kuralın kalıbıdır (tasarımın A10'u). Ek5-V386 (Ek5-V374'ün yerine)
            bool occupied=rule!=null&&Baskin.UnitAt(State,tile.x,tile.y)!=null;
            // Ek5-S156 (a): yürüme önizlemesinin yolu bandı geçiyorsa varış karesinin kartı bandın şeridi ve başlık rengiyle (tasarımın E1, E3'ü)
            if(walking&&preview==null&&BeltWalkCard(tile) is RaidInspectorModel beltCard)return beltCard;
            if(rule!=null&&(preview!=null?RaidRuleCardText.Falls(preview,tile.x,tile.y)
                   :!walking&&(!occupied||RaidRuleCardText.Acts(State,hazards,preview,rule.Key,tile.x,tile.y,Cell,Rules))))
            {
                var ruleCard=RaidRuleCardText.Card(State,hazards,preview,rule.Key,tile.x,tile.y,Cell,Rules,RuleNowRow(rule.Key,tile));
                ruleCard.IsLootMission=Baskin.IsLoot(State);ruleCard.Rule=rule.Mark;ruleCard.RuleTitle=rule.Ui;
                return ruleCard;
            }
            var (card,now,facts)=InspectRows(tile);card.Rows=RaidInspectText.Fit(now,facts);
            // Ek5-G7 (sa8.js:85; tasarımın {rule: true} kartları): önizlemeli kuralın karesinde (birimsiz) sol şerit kuralın mark'ı, başlık uiText'i.
            // Birimin ya da makinenin kartında şerit yok (Ek5-S154 d; tasarımın E2'si)
            if(rule!=null&&!occupied){card.Rule=rule.Mark;card.RuleTitle=rule.Ui;}
            return card;
        }
        /// <summary>
        /// Ek5-S156 (a): seçili kişinin yürüme önizlemesinin yolu bantta bedava adım atıyorsa (<see cref="RaidInspectText.FreeSteps"/>) varış
        /// karesinin kartı: başlık kare (tesisin girişinde "&lt;kare&gt; · ÇIKIŞ"), CAN yok, satırlar <see cref="RaidInspectText.BeltWalkRows"/>
        /// (çıkışta ikinci satır <see cref="RaidInspectText.ExitRow"/>, Ek5-S168 VARSAYIMI), sol şerit kuralın mark'ı, başlık uiText'i (sa8.js:85).
        /// Savunmada ve bandı geçmeyen yolda null (bugünkü yürüyüş kartı). Çıkışın Win bayrağı bugünkü çıkış kartının kuralıyla (veri).
        /// </summary>
        RaidInspectorModel BeltWalkCard(Vector2Int tile)
        {
            var style=EventRuleStyle();var u=Unit();
            if(style==null||u==null||FacilityDefenseRaidText.On(State))return null;
            bool exit=(State.Room==null||Baskin.IsFinalExit(State))&&State.Escape&&State.Exits.Any(p=>p.X==tile.x&&p.Y==tile.y);
            // Ek5-H1b düzeltmesi: çıkışta bugünkü çıkış kartının uyarısı (yerde kalanlar, Ek5-S82 b; köpek yükle kalırsa yük kaybı) çıkış satırının yerine
            var second=exit?RaidInspectText.ExitWarnings(State,u).FirstOrDefault()??RaidInspectText.ExitRow(State,u):null;
            var rows=RaidInspectText.BeltWalkRows(State,u,tile.x,tile.y,second).ToList();
            if(rows.Count==0)return null;
            bool loot=Baskin.IsLoot(State);
            var card=new RaidInspectorModel{IsLootMission=loot,Title=exit?Loc.F("{0} · {1}",Cell(tile.x,tile.y),Loc.T("ÇIKIŞ")):Cell(tile.x,tile.y),Tone=RaidInspectTone.Plain,
                Rule=style.Mark,RuleTitle=style.Ui,Rows=rows.ToArray()};
            if(exit)
            {
                var carrier=State.Carrier!=0?State.Units.FirstOrDefault(v=>v.Id==State.Carrier):null;
                bool last=!State.Units.Any(v=>v!=u&&Baskin.IsSpecialist(v)&&!v.Dead&&(Baskin.OnBoard(v)||v.Cab));
                card.Win=last&&(!loot||carrier!=null&&(carrier.Out||carrier==u));
            }
            return card;
        }
        /// <summary>Durumun kendi kayma hatları (Ek5-Y3): yayımın hesapladığı <see cref="hazards"/> bugünkü durumunsa onun hatları (ikinci öngörü
        /// oynamaz); yetenek ya da yürüyüş önizlemesindeyse null (kart satırı durumdan hesaplar).</summary>
        List<Baskin.HazardLine> StateLines=>preview==null&&!walking?hazards?.Lines:null;
        /// <summary>
        /// Ek5-S155 (a): kural kartının birinci satırı, kural bu tur işlemiyorken: Core'un bugünkü metni. Yalpa'da karedekinin kayma satırı,
        /// Katar'da açık kenarın satırı, vinçte konteynerin kendi satırı; öbürlerinde karedeki kural işaretinin satırı (Core'un etiketiyle),
        /// yoksa kuralın nesnesinin satırı. Yoksa null (kartta lejant kalır).
        /// </summary>
        RaidCardRow RuleNowRow(string key,Vector2Int tile)
        {
            int x=tile.x,y=tile.y;var o=State.Cells[y,x].O;
            if(key=="yalpa"&&FacilityConditionText.TiltRows(State,x,y,StateLines).FirstOrDefault() is RaidCardRow tilt)return tilt;
            if(key=="katar"&&FacilityConditionText.OpenEdgeRow(State,x,y,Rules) is RaidCardRow edge)return edge;
            if(key=="vinc"&&o==null&&Baskin.IsContainer(State,x,y))return ContainerRow;
            if(hazards!=null)foreach(var hm in hazards.Marks.Where(m=>m.X==x&&m.Y==y&&m.Kind!="ghost"&&RaidRuleStyle.RuleKeyForKind(m.Kind)==key))
                if(MarkRow(hm) is RaidCardRow row)return row;
            return o!=null&&RuleObjectKey(o.K)==key?ObjectRuleRow(o.K):null;
        }
        /// <summary>Bölge olayının karedeki işaretinin satırı (Core'un etiketi ayrıntıda); satırı olmayan işarette null.</summary>
        RaidCardRow MarkRow(Baskin.HazardMark hm)
        {
            var row=FacilityConditionText.IsCabin(State)&&hm.Kind=="stop"?(Text:Loc.T("İniş durağı: burada biri durursa kabin kalkmaz, bekler"),Bad:false):FacilityConditionText.IsCabin(State)&&hm.Kind=="stop_cab"?(Text:Loc.T("Kabin bu durakta: kalkınca üstündekini öbür durağa taşır"),Bad:false):HazardRow(hm.Kind);
            return row.Text==null?null:new RaidCardRow{Icon=row.Bad?"ic_bolt_s":"ic_eye_s",Text=row.Text,Detail=hm.Label};
        }
        /// <summary>Kuralın nesnesinin satırı (robot kolun kaidesi, varil, kereste); öbür nesnelerde null.</summary>
        RaidCardRow ObjectRuleRow(string kind)=>kind switch
        {
            // §B.9: robot kolda darbe dönüşü değiştirmez (kaynak kolunda bir adım fazla döndürür)
            "kol"=>new RaidCardRow{Icon="ic_eye_s",Text=FacilityConditionText.IsRobotArm(State)?Loc.T("Kaide hasar almaz; darbe kolu döndürmez"):Loc.T("Kaide hasar almaz; her darbe kolu bir adım fazla döndürür")},
            // §B.9 varil
            "varil" when FacilityConditionText.IsBarrel(State)=>new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Vurulursa bir tur sonra patlar: dört yanına 1 hasar")},
            // §B.9 kereste
            "kereste" when FacilityConditionText.IsLumber(State)=>new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Atış, alev ya da patlama değerse bir tur sonra yanar; başka darbe işlemez")},
            _=>null,
        };
        /// <summary>§B.9 istif: konteynerin satırı (geçilmez ve dinamitle yıkılmaz; Core: IsContainer).</summary>
        static RaidCardRow ContainerRow=>new RaidCardRow{Icon="ic_eye_s",Text=Loc.T("Geçilmez; atışı durdurur; dinamit işlemez")};
        /// <summary>Odanın kuralının stili (bölge olayı yoksa, örnek tahtanın eski olayında ya da stil yokken null).</summary>
        RaidRuleStyle EventRuleStyle()=>State?.Ev!=null&&RaidRuleStyle.RuleKeyForEvent(State.Ev.Id) is string key?RaidRuleStyles.Live.For(key):null;
        /// <summary>Tasarımın varsayılan çubuk rengi (ui7.js:33 <c>m.evC || '#9B6BE6'</c> = rules.family.move.uiMark): kural stili olmayan olayda
        /// ve savunmanın dalga turlarında (Ek5-G7; VARSAYIM).</summary>
        static Color? DefaultTurnMark()=>RaidTheme.Active!=null&&RaidTheme.Active.TryGet("rules.family.move.uiMark",out var c)?c:(Color?)null;
        /// <summary>Tur kutusunun simgesi (baskın simgeleri; <see cref="RaidThumbLibrary"/>): kuralın kendi işareti, işareti olmayan kuralda ailesinin
        /// resmi (oluk, su, soğuk, bant, katar).</summary>
        static string TurnIcon(RaidRuleStyle rule)=>rule.Glyph switch{"hook"=>"vinc","cloud"=>"duman",null or ""=>rule.Key switch{"su"=>"dalga","bant"=>"kosu","katar"=>"ayir","dokum"=>"kural_flame","soguk"=>"kural_snow",_=>"dalga"},_=>"kural_"+rule.Glyph};
        /// <summary>Şeridin o tur için gösterdiği (Core'un uyarısı yalnız bu ve sonraki turları verir): oyuncunun evresinde önizlemesiz yayımda
        /// yazılır, oda açılınca silinir. Kayıttan devamda açılıştan önceki turlar boş kalır.</summary>
        string[] turnsSeen;
        /// <summary>Ek5-G7: tur şeridi; Core'un bu ve sonraki turları, geçmiş turlarda o turda gösterilen (tasarımın soluk çubuğu).</summary>
        string[] TurnStrip(string[] turns,bool plain)
        {
            if(turns==null||turns.Length==0)return null;
            int t=State.Turn;
            // Takvim her tur ileri uzar: eski turların gösterdiği kalır
            if(turnsSeen==null)turnsSeen=new string[turns.Length];else if(turnsSeen.Length<turns.Length)Array.Resize(ref turnsSeen,turns.Length);
            if(plain&&State.Phase=="player"&&!executing&&t>=0&&t<turns.Length)turnsSeen[t]=turns[t];
            var strip=(string[])turns.Clone();
            for(int i=1;i<Math.Min(t,strip.Length);i++)if(strip[i]==null)strip[i]=turnsSeen[i];
            return strip;
        }
        /// <summary>
        /// Ek5-G7: üstüne gelinen kare kuralın mı (tasarımın {rule: true} inceleme kartları: VİNÇ · F3, KERESTE · E5, DÖKÜM OLUĞU · D5, VARİL · G4,
        /// SU · D5, SOĞUK KORİDOR · D4, AÇIK KENAR · F1, ROBOT KOL · D5, bant kareleri): nesne kuralın nesnesiyse (kereste, varil, robot kolun
        /// kaidesi), nesne yoksa vinçteki konteyner ya da Core'un uyarısında kuralın türünde bir işaret / kenar; karede birim ya da makine dursa da.
        /// Kartın kimin olduğunu <see cref="Inspector"/> seçer (Ek5-S154 d: birimli karede kural bu tur işliyorsa kuralın). Savunmada yok.
        /// </summary>
        RaidRuleStyle RuleTileStyle(Vector2Int tile)
        {
            var rule=EventRuleStyle();
            if(rule==null||FacilityDefenseRaidText.On(State))return null;
            var o=State.Cells[tile.y,tile.x].O;
            string key=rule.Key;
            bool mine=o!=null?RuleObjectKey(o.K)==key
                :key=="vinc"&&Baskin.IsContainer(State,tile.x,tile.y)
                 ||hazards!=null&&(hazards.Marks.Any(m=>m.X==tile.x&&m.Y==tile.y&&RaidRuleStyle.RuleKeyForKind(m.Kind)==key)
                                   ||hazards.Edges.Any(e=>e.X==tile.x&&e.Y==tile.y&&RaidRuleStyle.RuleKeyForKind(e.Kind)==key));
            return mine?rule:null;
        }
        /// <summary>Kuralın kendi nesnesi: kereste yığını (yangın), varil, robot kolun kaidesi (kaynak).</summary>
        static string RuleObjectKey(string kind)=>kind switch{"kereste"=>"yangin","varil"=>"varil","kol"=>"kaynak",_=>null};
        /// <summary>Kartın başlığı, canı ve bütün satırları. now: karar anının satırları (önizleme, niyet, yürüyüş, çıkış, bölge olayının karesi); facts: kuralın
        /// ve nesnenin açıklamaları (yer kalırsa, sırayla).</summary>
        (RaidInspectorModel Card,List<RaidCardRow> Now,List<RaidCardRow> Facts) InspectRows(Vector2Int tile)
        {
            var u=Baskin.UnitAt(State,tile.x,tile.y);var o=State.Cells[tile.y,tile.x].O;
            bool loot=Baskin.IsLoot(State);
            // Tesis odası (aşama 7): ayakta birimin olmadığı karede yatan gövde kişinin kartıyla (örnek tahtada null)
            var body=u==null&&o==null?FacilityMoveText.BodyAt(State,tile.x,tile.y):null;
            // Aşama 9: aygıt, köpek ve tutsak kendi başlığı ve küçük resmiyle (uzman harfle, makine türüyle)
            var card=new RaidInspectorModel{IsLootMission=loot,Title=u!=null?(Baskin.IsTurncoat(u)?Loc.F("Sızmacı · {0}",u.PersonName):Baskin.IsSpecialist(u)?PersonalName(Baskin.UnitKey(State,u)):FacilityGearText.UnitTitle(u)??Baskin.UnitTypes[u.Type].Name):o!=null?(loot&&Baskin.IsTarget(o.K)?Loc.T("İkmal kasası"):Loc.T(Baskin.ObjNames[o.K])):body!=null?PersonalName(Baskin.UnitKey(State,body)):Cell(tile.x,tile.y),
                Thumb=u!=null?(Baskin.IsSpecialist(u)||Baskin.IsTurncoat(u)?FigureThumb(u):FacilityGearText.UnitThumb(u)??EnemyThumb(u.Type)):o!=null?(loot&&Baskin.IsTarget(o.K)?"thumb_crate":ObjectThumb(o.K)):body!=null?FigureThumb(body):null,Hp=u?.Hp??o?.Hp??0,Max=u?.Max??o?.Max??body?.Max??0,
                Tone=InspectTone(u,o,loot),Wrench=u?.Type=="bakim",Armored=u!=null?u.Armor>0:o!=null&&Baskin.IsTarget(o.K)};
            // §B.9: robot kol odasında kaidenin adı kuralın adıyla (ortak nesne "kol" = Kaynak kolu)
            if(u==null&&o!=null&&o.K=="kol"&&FacilityConditionText.IsRobotArm(State))card.Title=Loc.T("Robot kol");
            // Vuruş önizlemesi: karedekinin yeni canı (Ek5-E6b)
            card.HpAfter=RaidInspectText.HpAfter(preview,u,o,tile.x,tile.y);
            // now: karar anının satırları (hamle, niyet, yürüyüş, çıkış), ardından place: karenin bu turki hâli (sis, bölge olayı, niyetsiz makine); rows:
            // açıklamalar. Kartta en çok RaidInspectText.MaxLines satır
            List<RaidCardRow> now=new List<RaidCardRow>(),place=new List<RaidCardRow>(),rows=new List<RaidCardRow>();
            // Tesis hamlesinin önizleme satırları önce (karar anında en önemlisi)
            var actor=Unit();
            if(preview!=null&&Kip&&actor!=null)now.AddRange(FacilityMoveView.Preview(State,actor,KipKind,KipOther,tile.x,tile.y,preview).Rows);
            int lead=now.Count;
            var cell=State.Cells[tile.y,tile.x];
            // Seçili kişinin yürüyebildiği kare: adım ve orada beklerse ne olacağı (karede biri, gövde ya da nesne yokken; yetenek ve hamle kurulu değilken)
            if(u==null&&o==null&&body==null&&preview==null&&!Armed&&!Kip)now.AddRange(RaidInspectText.WalkRows(State,actor,tile.x,tile.y,hazards));
            if(u==null&&o?.K==Baskin.StationKind)rows.AddRange(RaidInspectText.StationRows(State,Rules));
            if(u==null&&o==null&&cell.T=="wall")card.Title=Loc.T("Duvar");
            // 21 Aralık 2026: itilen makinenin vuruşuyla çatlayan duvar (can çubuğu yok; kalan vuruş yazıyla)
            int wallLeft=u==null&&o==null?Baskin.WallHitsLeft(State,tile.x,tile.y):0;
            if(wallLeft>0){card.Title=Loc.T("Çatlak duvar");place.Add(new RaidCardRow{Icon="ic_x_s",Text=wallLeft==1?Loc.T("Çatladı: bir vuruş daha yıkar"):Loc.F("Çatladı: {0} vuruş daha yıkar",wallLeft)});}
            // Aşama 10: çift cidarlı duvar (başlık ve lokum bedeli)
            if(u==null&&o==null&&FacilityCounterText.WallTitle(State,tile.x,tile.y) is string wallTitle){card.Title=wallTitle;rows.AddRange(FacilityCounterText.WallRows(State,tile.x,tile.y));}
            if(u==null&&o==null&&cell.T=="cable")card.Title=Loc.T("Elektrikli kanal");
            // §B.9 istif: konteyner (Shelf bayraklı duvar)
            if(u==null&&o==null&&Baskin.IsContainer(State,tile.x,tile.y))card.Title=FacilityConditionText.ContainerTitle;
            // Tesis odası (örnek tahtada Shutter false, Vent 0): ağır kepenk duvardır (duvarın satırı kalır); menfez ve öbür ucu
            if(u==null&&o==null&&cell.Shutter&&cell.T=="wall")card.Title=Loc.T("Ağır kepenk");
            if(u==null&&o==null&&cell.Vent>0&&cell.T!="wall")
            {
                card.Title=Loc.T("Menfez");var other=FacilityRaidText.VentOther(State,tile.x,tile.y);
                if(other!=null)rows.Add(new RaidCardRow{Icon="ic_eye_s",Text=Loc.F("Havalandırma ızgarası · öbür ucu {0}",other)});
            }
            // Tesis odası (aşama 7): sandık nişi ve kalkık kepenk başlığı; gövde, yük, iş, tutuş ve pusu hattı satırları (örnek tahtada yok)
            if(u==null&&o==null&&body==null&&FacilityMoveText.TileTitle(State,tile.x,tile.y) is string workTitle)card.Title=workTitle;
            rows.AddRange(FacilityMoveText.TileRows(State,tile.x,tile.y,Rules,StateLines));
            // Tesis aşama 11: savunmada batı girişi (dalganın geliş turu); önceki baskının izi en sonda
            if(u==null&&o==null&&FacilityDefenseRaidText.WestEntry(State,tile.x,tile.y) is var west&&west.HasValue){card.Title=west.Value.Title;rows.Add(west.Value.Row);}
            // Aşama 9: aygıt, köpek, tutsak, niyetsiz makine ve engel satırları (örnek tahtada boş)
            if(u!=null)(u.Side=='e'?place:rows).AddRange(FacilityGearText.UnitRows(State,u));
            if(o!=null)rows.AddRange(FacilityGearText.ObjectRows(State,o));
            // Aşama 10: makinenin önlemi (cıvatalı ya da sökük) ve nesnenin önlemi (kesici kol, koku yayıcı)
            if(u!=null)rows.AddRange(FacilityCounterText.UnitRows(State,u));
            // Ek 5 (Ek5-A7a, Ek5-S5): Katar'ın takibi kalktı; takipçi satırı yok
            if(o!=null)rows.AddRange(FacilityCounterText.ObjectRows(State,o));
            if(Baskin.IsSpecialist(u))rows.AddRange(KitRows(u,true));
            // Sis bu turun makine evresinde nişanlı ateşi keser
            if(cell.Smoke)place.Add(new RaidCardRow{Icon="ic_eye_s",Text=Loc.T("Sisli kare: nişanlı ateş kesilir"),Detail=Loc.T("bu tur"),Good=true});
            // Bölge olayının karesi (bulut, kaynak, çatlak…): ne olduğu ve bu tur sonu ne olacağı
            if(hazards!=null)foreach(var hm in hazards.Marks.Where(m=>m.X==tile.x&&m.Y==tile.y&&m.Kind!="ghost").Take(2))
            {if(MarkRow(hm) is RaidCardRow row)place.Add(row);}
            // §B.9: robot kolun kaidesi; tüp
            if(o!=null&&o.K=="kol")rows.Add(ObjectRuleRow("kol"));
            if(o!=null&&o.K=="tup")rows.Add(new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Vurulursa bir tur sonra çizili hattında uçar")});
            // §B.9 varil ve kereste
            if(o!=null&&(o.K=="varil"||o.K=="kereste")&&ObjectRuleRow(o.K) is RaidCardRow ruleRow)rows.Add(ruleRow);
            if(preview!=null)
            {
                // Tesis aşama 12 (Katar): kenardan düşme önizlemesi (Core'un fall efektleri) karar anında üstte
                now.InsertRange(lead,FacilityConditionText.FallRows(State,preview.Fx,Rules));
                if(preview.Fx.Any(f=>f.K=="armor"))now.Add(new RaidCardRow{Icon="mk_armor_13",Text=Loc.T("Zırh: hasar işlemez")});
                var push=preview.Fx.FirstOrDefault(f=>f.K=="push");
                if(push!=null)now.Add(preview.Moves.Any(m=>m.Unit==push.Unit)?new RaidCardRow{Icon="ic_push_s",Text=Loc.T("itme")}:new RaidCardRow{Icon="ic_push_s",Text=Loc.T("İtilir, üniteye çarpar"),Detail=Loc.T("−1")});
                // 23 Aralık 2026: duvara çarpan robot düz duvarı çatlatır, ikinci çarpma yıkar (Core'un önizleme efekti; hamlenin kendisinde başka kaynağı yok).
                // EMP birden çok robotu iter: yıkılan duvar varsa satır onu söyler
                if(preview.Fx.Any(f=>f.K=="wall-break"))now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Duvara çarpar: duvar yıkılır"),Good=true});
                else if(preview.Fx.Any(f=>f.K=="wall-crack"))now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Duvara çarpar: duvar çatlar"),Good=true});
                if(preview.Fx.Any(f=>f.K=="break"&&f.Obj=="cool"))now.Add(new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Ünite patlar"),Detail=Loc.T("−1")});
                // Lokum (aşama 8 ekipmanı) kalan hakkı yazar; çift cidarda bedel Core'dan (aşama 10: Baskin.DoubleWallCost)
                bool charge=Kip&&KipKind==Baskin.ActCharge;int cost=charge&&Baskin.IsDoubleWall(State,tile.x,tile.y)?Baskin.DoubleWallCost(State):1;
                if(preview.Fx.Any(f=>f.K=="breach"))now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Duvar yıkılır"),Detail=Loc.F("kalan {0}",Math.Max(0,(charge?Unit()?.GearLeft??cost:Unit()?.Charges??1)-cost)),Good=true});
                foreach(var fx in preview.Fx.Where(f=>f.K=="debris"))if(preview.Fx.Any(f=>f.K=="dmg"&&f.X==fx.X&&f.Y==fx.Y))now.Add(new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Moloz"),Detail=Loc.T("−1")});
                // Sise kesilecek saldırılar: hamleden önce kesik olmayan niyetler
                if(preview.Intents!=null)foreach(var cut in preview.Intents.Where(i=>i.Smoked&&!Baskin.Intents(State).Any(j=>j.Unit==i.Unit&&(j.Smoked||j.Cloud))).Take(2))
                    now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Sise kesilir"),Detail=Loc.F("<s>{0}</s>",cut.Order),Good=true});
                // §B.9 su basmış bölme: suya itilen makinenin niyeti söner
                if(preview.Intents!=null)foreach(var cut in DrownedIntents(preview).Take(2))
                    now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Suya itilir: niyet söner"),Detail=Loc.F("<s>{0}</s>",cut.Order),Good=true});
                foreach(var dead in preview.Fx.Where(f=>f.K=="die"||f.K=="fall"&&State.Units.Any(v=>v.Id==f.Unit&&v.Side=='e')).Take(1))
                {
                    var intent=Baskin.Intents(State).FirstOrDefault(i=>i.Unit==dead.Unit);
                    now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Ateşi iptal"),Detail=intent!=null?Loc.F("<s>{0}</s>",intent.Order):null,Good=true});
                }
                // Karedekinin hasarını CAN satırı söyler; hasar başka yerdeyse satırı
                if(now.Count==lead&&card.HpAfter<0)foreach(var fx in preview.Fx.Where(f=>f.K=="dmg").Take(2))now.Add(new RaidCardRow{Icon="ic_bolt_s",Text=Loc.T("Öngörülen hasar"),Detail=Loc.F("−{0}",fx.N)});
                if(preview.Won)card.Win=true;
                if(preview.Fx.Any(f=>f.K=="loot"))now.Add(new RaidCardRow{Icon="ic_eye_s",Text=Loc.T("Malzemeler alınır"),Good=true});
                if(preview.Escape)now.Add(new RaidCardRow{Icon="ic_eye_s",Text=Loc.T("Kaçış başlar: bütün ekip girişten çıkmalı"),Good=true});
                if(loot&&preview.Fx.Any(f=>f.K=="break"&&Baskin.IsTarget(f.Obj)))now.Add(new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Kasa imha olur; görev kaybedilir")});
            }
            else if(u!=null&&u.Side=='e')
            {
                var intent=Baskin.Intents(State).FirstOrDefault(i=>i.Unit==u.Id);
                // Niyet ilk satır, makinenin kısa tanımı son (SonSalter_BaskinYenileme hedef/ekran_1): iki satıra sığarsa görünür. Zırhı kalkan simgesi söyler
                if(RaidInspectText.IntentRow(State,intent,Arrived(u)) is RaidCardRow aim)now.Add(aim);
                rows.Add(new RaidCardRow{Icon="ic_eye_s",Text=Baskin.IsTurncoat(u)?AbilityName(Baskin.FirstAbility(u),false):RaidInspectText.Brief(u.Type)});
            }
            else if(o!=null&&Baskin.IsTarget(o.K))rows.Add(new RaidCardRow{Icon="mk_armor_13",Text=loot?Loc.T("Herhangi bir uzmanla bitişik kareden aç; sonra bütün ekip girişten çıkar"):Loc.T("Hedef dolabı: kırılınca bütün ekip girişten çıkar")});
            // §B.9 istif: konteyner geçilmez ve dinamitle yıkılmaz (Core: IsContainer)
            else if(u==null&&o==null&&Baskin.IsContainer(State,tile.x,tile.y))rows.Add(ContainerRow);
            // Dinamit kepengi hedef almaz (Core): satırı TileRows'ta
            else if(u==null&&o==null&&cell.T=="wall"&&!cell.Shutter)rows.Add(new RaidCardRow{Icon="ic_eye_s",Text=State.Units.Any(v=>v.Side=='p'&&Baskin.OnBoard(v)&&v.Type=="maden")?Loc.T("Madenci dinamitle yıkabilir"):Loc.T("Geçilmez; atışı durdurur")});
            // Kanalın kuralı (Baskin.CableHurt): üstüne yürümek güvenli, itilen ya da çekilen 1 hasar alır; şebeke olayında yalnız canlı
            // fazın kanalı yakar (sönük kanal sıradan zemin; evreyi canlı kanalda bitirenin hasarı olay satırında)
            else if(u==null&&o==null&&cell.T=="cable")rows.Add(new RaidCardRow{Icon="ic_bolt_s",Text=State.Ev?.Id=="faz"?Loc.T("Yalnız canlı fazda üstüne itilen ya da çekilen birim 1 hasar alır."):Loc.T("Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.")});
            // Kaçış: çıkış karesi; seçili uzman oraya yürürse tahtadan çıkar. Son uzmanın çıkışı baskını bitirir (ikmalde malzeme
            // dışarıdaysa kazanır)
            // Örnek tahtada ve tesisin girişinde (Ek 5: saldırı odasının kaçışı) çıkış kartı; kaçıştan önce kapı karesi yoktur
            if((State.Room==null||Baskin.IsFinalExit(State))&&State.Escape&&State.Exits.Any(p=>p.X==tile.x&&p.Y==tile.y))
            {
                if(u==null&&o==null)card.Title=Loc.T("Çıkış");
                var carrier=State.Carrier!=0?State.Units.FirstOrDefault(v=>v.Id==State.Carrier):null;
                bool cargoInside=carrier!=null&&Baskin.OnBoard(carrier);
                // Kart iki satır gösterir: uyarı ve tahtada kalanların sayısı tahliyenin genel sözünden, iki uyarı yürüyüş satırından da önce
                var warnings=new List<RaidCardRow>();
                // Tesiste yük fırlatılabilir: malzemeyi taşıyanın adı (örnek tahtada Teknisyen)
                var leaves=new RaidCardRow{Icon="ic_eye_s",Text=!cargoInside?Loc.T("Buradan çıkan uzman tahliye edilir"):State.Room!=null?Loc.F("Buradan çıkan uzman tahliye edilir; malzeme {0} ile çıkar",FacilityMoveText.Who(carrier)):Loc.T("Buradan çıkan uzman tahliye edilir; malzeme Teknisyen'le çıkar"),Good=true};
                // Ek 5 (Ek5-S82 b): tahtada yatan düşen ya da yere düşmüş yük varken çıkan ekip onları bırakır (örnek tahtada yok)
                if(FacilityRaidText.LeftBehindRow(State) is RaidCardRow left)warnings.Add(left);
                RaidCardRow others=null;var sel=Unit();
                if(sel!=null&&Baskin.CanMove(State,sel)&&Baskin.Reachable(State,sel).Any(p=>p.X==tile.x&&p.Y==tile.y))
                {
                    // Aşama 9: sayılan uzmanlar (köpek, aygıt ve tutsak çıkışa sayılmaz; örnek tahtada aynı)
                    int alive=Baskin.Alive(State,'p').Count(Baskin.IsSpecialist);
                    bool last=alive==1;
                    if(last&&(!loot||carrier!=null&&(carrier.Out||carrier==sel)))card.Win=true;
                    // Aşama 9: yükü taşıyan köpek tahtadayken son uzman çıkarsa baskın biter, yük kaybedilir (Core FinishEscape)
                    else if(last&&cargoInside&&Baskin.IsDog(carrier))warnings.Insert(0,new RaidCardRow{Icon="ic_x_s",Text=Loc.T("Köpek yükle kalırsa yük kaybedilir")});
                    else if(!last)others=new RaidCardRow{Icon="ic_boots_s",Text=Loc.F("Tahtada kalan: {0}",alive-1)};
                }
                if(warnings.Count>1)now.InsertRange(0,warnings);else now.AddRange(warnings);
                if(others!=null)now.Add(others);
                if(warnings.Count==0)now.Add(leaves);
            }
            rows.AddRange(FacilityDefenseRaidText.TraceRows(State,tile.x,tile.y));
            now.AddRange(place);return (card,now,rows);
        }
        void Draw(RaidViewModel vm)
        {
            FrameRoll();
            board.Sync(State,MarksFor(vm));
            DrawPreview(vm);
        }
        /// <summary>
        /// Ek5-H2 (Ek5-S40 a): Yalpa'nın yatış turunda (Core <see cref="Baskin.TiltAt"/>, yönü <see cref="Baskin.TiltDir"/>) kamera
        /// <c>rules.yalpa.rollDeg</c> kadar yuvarlanır (tasarımın A11'i), öbür turlarda düz. Tahtadan önce: ekran izdüşümleri yuvarlanmış kameradan.
        /// </summary>
        void FrameRoll()
        {
            if(cameraFraming==null)return;
            cameraFraming.RollDeg=State!=null&&Baskin.TiltAt(State,State.Turn)?SadeRaidCameraFraming.TiltRoll(cameraFraming.Theme,Baskin.TiltDir(State.Turn)):0;
        }
        /// <summary>
        /// Tahtanın işaretleri (seçim, kapı, kâğıt notları, yürüyüş ve hedef boyası, harcanan, uyanma, sis, niyet okları, tehlike) görünüm
        /// modelinden ve canlı durumdan. Tahtasız da çağrılabilir (EditMode testleri; aşama 7). Durum yazmaz.
        /// </summary>
        public RaidBoard3D.Marks MarksFor(RaidViewModel vm)
        {
            var marks=new RaidBoard3D.Marks{Selected=Unit()?.Id??-1,Carrier=State.Carrier!=0?State.Carrier:-1};
            // Ek 4 · E5 B3b: üzerine gelinen kare (tasarımın işaretlerinde yürüyüş yerine "üzerine gelinen", hedefte sıcak parantez)
            if(hover.HasValue)marks.Hover=hover.Value.y*8+hover.Value.x;
            // Kaçışta çıkışlar (giriş kareleri) yeşil kesik çerçeveyle
            // Tesis odasında kaçışta kapı kareleri: aynı çerçeve. Kâğıt etiketleri (GİRİŞ / ÇIKIŞ, MENFEZ, KEPENK)
            if(State.Phase=="player"){var exits=State.Room!=null?Baskin.GateTiles(State):State.Escape?(IReadOnlyList<Baskin.Pt>)State.Exits:Array.Empty<Baskin.Pt>();foreach(var p in exits)marks.Exits.Add(p.Y*8+p.X);}
            if(State.Room!=null)marks.Notes.AddRange(FacilityRaidText.BoardNotes(State));
            foreach(var p in vm.Moves)marks.Moves.Add(p.y*8+p.x);foreach(var p in vm.AbilityTargets)marks.Targets.Add(p.y*8+p.x);
            // Sırtlayan yeteneğini kullanmıştır ama yürüyebilir: bitmiş görünmez
            foreach(var u in State.Units)if(u.Acted&&!Baskin.IsGadget(u)&&!Baskin.CanMove(State,u))marks.Spent.Add(u.Id);
            // Ek5-Y7a (Ek5-S183 b): baskın biterken sedyenin çıkardığı gövde tahtada çizilmez (sonuç kartı ÇIKARILDI der)
            foreach(var u in State.Units)if(FacilityMoveText.OnStretcher(State,u))marks.Gone.Add(u.Id);
            // Kum fırtınası: uyanacak makinelerin yeri görünmez (çoğaltıcının niyeti yine görünür)
            if(!State.Fog)foreach(var p in State.Spawns)marks.Spawns.Add(p.Y*8+p.X);
            // Tesis aşama 11: savunmada gelecek tur gelecek makinelerin tahmini kareleri (Core DefenseIncoming) aynı işaretle
            if(State.Phase=="player")foreach(var p in FacilityDefenseRaidText.IncomingTiles(State))marks.Spawns.Add(p.Y*8+p.X);
            // Sis: canlı durumdaki sisli kareler; önizlemede atılacak sis ve hamleden sonraki niyetler (sise kesilen, dinamitin açtığı hat)
            for(int y=0;y<8;y++)for(int x=0;x<8;x++)if(State.Cells[y,x].Smoke)marks.Smoke.Add(y*8+x);
            if(preview!=null)foreach(var fx in preview.Fx.Where(f=>f.K=="smoke"))marks.SmokePreview.Add(fx.Y*8+fx.X);
            // 21 Aralık 2026: itilen makine yeni yerinden önündekine vurur (duvar da olsa); oku hamleden sonraki hedefine. 23 Aralık 2026: duvara
            // çarpan robotun yıktığı duvar da hattı açar. 24 Aralık 2026: hamle hedefi hattan çektiyse (ya da hatta engel koyduysa) makine
            // önündekine vurur; ok da hamleden sonraki hedefine
            var live=Baskin.Intents(State);
            var shown=preview?.Intents!=null&&(preview.Fx.Any(f=>f.K=="smoke"||f.K=="breach"||f.K=="wall-break")||DrownedIntents(preview).Any()||preview.Intents.Any(i=>i.Pushed))?preview.Intents:ShownIntents(live,preview?.Intents);
            foreach(var i in shown)if(i.Smoked||i.Cloud)marks.SmokedArrows.Add((i.FromX,i.FromY,i.TargetX,i.TargetY,i.Kind,i.Cloud));
            foreach(var i in shown)if(i.HasTarget&&!i.TargetNone)
            {
                int key=i.TargetY*8+i.TargetX;
                marks.Danger.UnionWith(RaidBoard3D.DangerTiles(i));
                if(i.Kind=="blast")continue;
                if(i.Kind=="repair"||i.Kind=="shield")marks.Heal.Add(key);else if(i.Kind=="clone"||i.Kind=="build"||i.Kind=="seal"){marks.Clones.Add(key);marks.CloneKinds[key]=i.Kind;}
                marks.Arrows.Add((i.FromX,i.FromY,i.TargetX,i.TargetY));
                marks.ArrowKinds[(i.FromX,i.FromY,i.TargetX,i.TargetY)]=i.Kind;
            }
            // İtilecek makinenin bugünkü oku soluk kalır (düşen ya da yok olanınki iptal çarpısı alır; tehlikeli karesi sayılmaz)
            if(preview!=null)foreach(var i in live)
            {
                var a=(i.FromX,i.FromY,i.TargetX,i.TargetY);
                if(!i.HasTarget||i.TargetNone||i.Kind=="blast"||!preview.Moves.Any(m=>m.Unit==i.Unit)||!preview.Fx.Any(f=>f.K=="push"&&f.Unit==i.Unit)||preview.Fx.Any(f=>(f.K=="die"||f.K=="fall")&&f.Unit==i.Unit))continue;
                marks.FadedUnits.Add(i.Unit);
                if(!marks.Arrows.Contains(a)){marks.Arrows.Add(a);marks.ArrowKinds[a]=i.Kind;}
            }
            // Önündekine giden saldırının (itilen ya da hedefi kaçan makine) vardığı duvarlar (patlamanın çevresi de) tehlikede: vuruş onları
            // çatlatır ya da yıkar
            foreach(var i in shown)foreach(var w in i.Walls)marks.Danger.Add(w.Y*8+w.X);
            // Önizlemenin vuracağı öteki kareler (patlama, EMP'nin çevresi). Üzerine gelinen yetenek hedefinde yalnız sıcak parantez: kırmızı
            // hedef makinenin niyetinden gelir (Ek5-B5; PROMPT_rev6_ek5.md §3.5, R03)
            if(preview!=null)foreach(var fx in preview.Fx.Where(f=>f.K=="dmg"))if(fx.Y*8+fx.X!=marks.Hover||!marks.Targets.Contains(marks.Hover))marks.Danger.Add(fx.Y*8+fx.X);
            // EMP'nin ve patlamanın alanı: vuran kare ve dört komşusu
            if(preview!=null)foreach(var fx in preview.Fx.Where(f=>f.K=="emp"||f.K=="blast")){marks.Area.Add(fx.Y*8+fx.X);foreach(var p in Baskin.BlastArea(fx.X,fx.Y))marks.Area.Add(p.Y*8+p.X);}
            marks.Hazards=hazards;
            // Tesis odası (aşama 7): kurulu pusuların kareleri, yerdeki yük, hamle kipinin odağı. Örnek tahtada üçü de boş
            if(State.Room!=null)
            {
                foreach(var u in State.Units.Where(u=>u.Side=='p'&&u.Ambush&&Baskin.OnBoard(u)))
                {
                    // Arkadaşını taşıyan, suda ya da bulutta duran kişinin pususu ateşlenmez: işareti de yok
                    var tiles=Baskin.AmbushTiles(State,u);
                    if(tiles.Count==0)continue;
                    marks.Ambush.UnionWith(tiles.Select(p=>p.Y*8+p.X));
                    marks.Notes.Add((u.Y*8+u.X,Loc.T("PUSU")));
                }
                if(State.CargoX>=0&&State.CargoY>=0)marks.Cargo=State.CargoY*8+State.CargoX;
                marks.Focus=FocusKey();
                GearMarks(marks);
                // Ek 5 (Ek5-A7a, Ek5-S5): Katar'ın takibi kalktı; "TAKİP EDER" etiketi yazılmaz
            }
            return marks;
        }
        /// <summary>
        /// Tesis ekipmanının tahta işaretleri (aşama 9; tasarım §5.2): ayaktaki taret ve vincin hattı (FacilityGearView; Core'un kuralının
        /// kopyası), yemin bir sonraki evredeki yolu, havlayan köpeğin erimi; uzman olmayan birimlerin etiket adı (aygıtın kalan çalışması,
        /// KÖPEK, tutsağın kalan turu; son tur kırmızı); oyuncu turunda kilitlenen makinenin notu.
        /// Yalnız tesis odasında çağrılır; ekipmansız odada hepsi boş.
        /// </summary>
        void GearMarks(RaidBoard3D.Marks marks)
        {
            static int K(Baskin.Pt p)=>p.Y*8+p.X;
            foreach(var g in State.Units.Where(v=>Baskin.IsGadget(v)&&Baskin.OnBoard(v)))
            {
                marks.Tags[g.Id]=(FacilityGearText.DeviceTurnsText(g),false);
                if(g.Dir<0)continue;
                // §B.9: suda aygıt çalışmaz; hattı çizilmez
                if(FacilityConditionText.InFlood(State,g)){marks.Tags[g.Id]=(Loc.F("{0} · SUDA",FacilityGearText.DeviceTurnsText(g)),true);continue;}
                if(g.Type=="taret"){var (line,hit)=FacilityGearView.TurretLine(State,g.X,g.Y,g.Dir);if(line.Count>0)marks.Devices.Add((g.X,g.Y,line[line.Count-1].X,line[line.Count-1].Y,"taret",hit>=0?K(line[hit]):-1));}
                else if(g.Type=="vinc"){var (line,hit,_)=FacilityGearView.WinchLine(State,g.X,g.Y,g.Dir);if(line.Count>0)marks.Devices.Add((g.X,g.Y,line[line.Count-1].X,line[line.Count-1].Y,"vinc",hit>=0?K(line[hit]):-1));}
                else if(g.Type=="yem"){var path=FacilityGearView.DecoyPath(State,g.X,g.Y,g.Dir,1,g);if(path.Count>1)marks.DecoyPaths.Add(path.Select(K).ToArray());}
            }
            foreach(var d in State.Units.Where(v=>Baskin.IsDog(v)&&Baskin.OnBoard(v)))
            {
                marks.Tags[d.Id]=(Loc.T("KÖPEK"),false);
                if(d.Bark)marks.Bark.UnionWith(FacilityGearView.BarkArea(State,d.X,d.Y));
            }
            // Aşama 10 (K42): cıvatalı makinenin etiketi "CIVATALI" (kırmızı); sökülünce kalkar. Öbür önlemler bütün makinelere işler: etiket yok
            foreach(var e in State.Units.Where(v=>v.Side=='e'&&Baskin.OnBoard(v)))
            {var bolt=FacilityCounterText.BoltTag(State,e);if(bolt!=null)marks.Tags[e.Id]=(bolt,true);}
            foreach(var c in State.Units.Where(v=>Baskin.IsCaptive(v)&&Baskin.OnBoard(v)))
            {
                int left=FacilityGearText.CaptiveLeft(State,c);
                marks.Tags[c.Id]=(left<=1?Loc.T("SON TUR"):Loc.F("TUTSAK · {0}",left),left<=1);
            }
            // Kilitlenen makine (Idle) bu turun niyetini yine uygular, sonraki planı atlar: KİLİTLİ. Niyetsiz makinenin notu yok
            // (Ek5-D4): oku ve sıra kutusu olmaz, inceleme kartı "Bu planı niyetsiz geçiriyor" der (FacilityGearText.UnitRows)
            if(State.Phase=="player")foreach(var e in State.Units.Where(v=>v.Side=='e'&&Baskin.OnBoard(v)&&v.Idle))marks.Notes.Add((e.Y*8+e.X,Loc.T("KİLİTLİ")));
            // §B.9 su basmış bölme: suda duran makinenin niyeti söner
            if(State.Phase=="player")foreach(var i in Baskin.Intents(State).Where(i=>i.Flood))marks.Notes.Add((i.FromY*8+i.FromX,Loc.T("SUDA")));
        }
        /// <summary>Hamle kipinin odak karesi: taşımada sırtlanacak gövde, iki kişilik işte üzerine gelinen iş karesi; yoksa −1.</summary>
        int FocusKey()
        {
            if(!ActionArmed)return -1;
            if(actionKind==Baskin.ActCarry){var b=State.Units.FirstOrDefault(v=>v.Id==actionOther);return b!=null&&Baskin.LyingBody(b)?b.Y*8+b.X:-1;}
            if(actionKind==Baskin.ActJoint&&preview!=null&&hover.HasValue)return hover.Value.y*8+hover.Value.x;
            return -1;
        }
        static readonly (int,int,int,int)[] NoMoves=new (int,int,int,int)[0];
        static readonly (float,float,string,Color)[] NoTexts=new (float,float,string,Color)[0];
        /// <summary>Açık kenardan düşeceklerin DÜŞER'i (Ek5-I4b): son kare ve itişin yönü; oyuncunun önizlemesinde ve makinenin itişinde aynı.</summary>
        static List<(int,int,int,int,string,Color)> FallTags(IEnumerable<Baskin.Fx> falls)=>
            falls.Select(fx=>(fx.X,fx.Y,fx.Dx,fx.Dy,FacilityConditionText.FallsTag,DeskTheme.Active.Get("sade.status.threat"))).ToList();
        void DrawPreview(RaidViewModel vm)
        {
            if(previewOverlay!=null)previewOverlay.Render(vm.CollisionTiles);
            board.ClearPreview();if(preview!=null)
            {
                var labels=preview.Fx.Where(f=>f.K=="dmg").GroupBy(f=>(f.X,f.Y)).Select(g=>((float)g.Key.X,(float)g.Key.Y,Loc.F("−{0}",g.Sum(f=>f.N)),DeskTheme.Active.Get("sade.status.threat"))).ToList();
                foreach(var fx in preview.Fx.Where(f=>f.K=="armor"||f.K=="break"&&f.Obj=="cool"))labels.Add((fx.X,fx.Y,fx.K=="armor"?Loc.T("ZIRH"):Loc.T("PATLAR"),DeskTheme.Active.Get("sade.status.threat")));
                // İtilen başına bir ok, durduğu kareye kadar (Mars'ta ve yağda birden çok adım); duvara çarpanınki bir kare
                var pushes=preview.Fx.Where(f=>f.K=="push").GroupBy(f=>f.Unit).Select(g=>g.First()).ToArray();
                var arrows=pushes.Select(f=>{foreach(var m in preview.Moves)if(m.Unit==f.Unit)return (f.X,f.Y,m.To.X,m.To.Y);return (f.X,f.Y,f.X+f.Dx,f.Y+f.Dy);}).ToList();
                var blocked=new HashSet<int>(Enumerable.Range(0,pushes.Length).Where(i=>!preview.Moves.Any(m=>m.Unit==pushes[i].Unit)));
                foreach(var fx in preview.Fx.Where(f=>f.K=="die"||f.K=="fall"))board.SetIntentPresentation(fx.Unit,"cancel");
                foreach(var i in DrownedIntents(preview))board.SetIntentPresentation(i.Unit,"cancel");
                // Tesis aşama 12 (Katar): kenardan düşecek birimin hayaleti kenarın dışında. Ek5-G6 (astates8.js A10): DÜŞER kural etiketi
                // (Katar'ın şeridi; çelik değilse kırmızı kâğıt), düşüşün kural oku tahtada. Etiketin yeri tahtanın kuralı (Ek5-I4b)
                var falls=preview.Fx.Where(f=>f.K=="fall").ToList();
                // Tesis hamlesi (aşama 7): hamleye özgü çizgiler, hayaletler ve kâğıt etiketleri (FacilityMoveView; itme okları ve hasar
                // etiketleri bugünkü dalda)
                var actor=Unit();
                var move=Kip&&actor!=null&&hover.HasValue?FacilityMoveView.Preview(State,actor,KipKind,KipOther,hover.Value.x,hover.Value.y,preview):null;
                if(move!=null)foreach(var l in move.Labels)labels.Add(((float)l.X,(float)l.Y,l.Text,DeskTheme.Active.Get(l.Color)));
                board.SetPreview(labels,arrows,blocked,FallTags(falls));
                foreach(var fx in falls){board.AddPreviewGhostAt(fx.Unit,fx.X+fx.Dx*RaidBoard3D.FallGhostOut,fx.Y+fx.Dy*RaidBoard3D.FallGhostOut);board.AddPreviewFall(fx.X,fx.Y,fx.Dx,fx.Dy);}
                if(move!=null)
                {
                    foreach(var st in move.Strokes)board.AddPreviewStroke(st.Points.Select(p=>(p.X,p.Y)).ToList(),st.Color,st.Dashed,st.Arc,st.Tip);
                    foreach(var g in move.Ghosts)board.AddPreviewGhost(g.Unit,g.X,g.Y);
                    // Aşama 9: alan boyası (havlamanın erimi)
                    if(move.Area.Count>0)board.AddPreviewArea(move.Area);
                }
            }
            // Kaçışta çıkışa yürüyüşün önizlemesi: tesis odasında kâğıtta KAPIYA (22 Aralık 2026: basan çıkmaz, kartın Çık satırıyla çıkar; eskiden ÇIKAR),
            // örnek tahtada ÇIKAR (orada basan hâlâ çıkar), ok seçili uzmandan. Ek5-H1b düzeltmesi (Ek5-V388): yol bandı geçiyorsa yazı yok
            // (tasarımın E3'ü; çıkışı bandın kartı söyler, "D8 · ÇIKIŞ")
            else if(hover.HasValue&&(State.Room==null||Baskin.IsFinalExit(State))&&State.Escape&&vm.Moves.Contains(hover.Value)&&State.Exits.Any(p=>p.X==hover.Value.x&&p.Y==hover.Value.y)&&Unit() is Baskin.Unit mover&&(Baskin.IsSpecialist(mover)||Baskin.IsDog(mover)&&Baskin.IsFinalExit(State)))
            {
                if(RaidInspectText.FreeSteps(State,vm.MovePath)?.Any(f=>f)!=true)
                    board.SetPreview(new[]{((float)hover.Value.x,(float)hover.Value.y,State.Room==null?Loc.T("ÇIKAR"):Loc.T("KAPIYA"),DeskTheme.Active.Get("ink.green"))},NoMoves);
            }
            // Yürüyüş karesinde bölge olayının bu tur sonu ona yapacağı (kaynak, çökecek tavan, canlı kanal…)
            else if(hover.HasValue&&vm.Moves.Contains(hover.Value)&&Unit() is Baskin.Unit walker&&hazards?.Warnings.FirstOrDefault(w=>w.Unit==walker.Id) is Baskin.HazardWarn hw)
                board.SetPreview(new[]{((float)hover.Value.x,(float)hover.Value.y,hw.Damage>0?Loc.F("−{0}",hw.Damage):Loc.T("OLAY"),DeskTheme.Active.Get(hw.Damage>0?"sade.status.threat":"ink.ink2"))},NoMoves);
            // Ek5-H2 (Ek5-S169 a; astates8.js A10B): makinenin niyeti birimi açık kenardan düşürecekse oyuncunun önizlemesindeki DÜŞER kural etiketi,
            // aynı yerde ve biçimde. Bilgi Core'un tur sonundan (RaidInspectText.MachineFalls; kopyada)
            else if(!Busy&&RaidInspectText.MachineFalls(State) is var mf&&mf.Count>0)
                board.SetPreview(NoTexts,NoMoves,null,FallTags(mf));
            // Yürüyüşün yolu (etiketli dallarda da düz ok yerine): SetPreview'den sonra, çünkü o önizlemeyi temizler
            // Ek5-S156 (a): bantta bedava adımlar tasarımın ince açık mavi parçası (pathFree)
            // Yolun ucunda yürüyecek kişinin soluk kopyası (SonSalter_BaskinYenileme hedef/ekran_2)
            if(preview==null&&vm.MovePath.Length>1)
            {
                board.SetMovePath(vm.MovePath.Select(p=>(p.x,p.y)).ToList(),RaidInspectText.FreeSteps(State,vm.MovePath));
                if(Unit() is Baskin.Unit going)board.AddPreviewGhost(going.Id,vm.MovePath[^1].x,vm.MovePath[^1].y);
            }
        }
        void Enrich(RaidViewModel vm,Baskin.BState display)
        {
            vm.Finished=!Busy&&Over;
            foreach(var e in events)e.Text=RaidEventText.Of(e);if(rejected!=null)rejected.Text=RaidEventText.Of(rejected);vm.Events=events;vm.EventHeld=rejected;
            // Tesiste önceki odaların satırları önce, son odanın kapanışı sonra (örnek tahtada ikisi de boş)
            vm.Log=chainLog.Concat(State.Log.Take(Math.Min(visibleLogs,State.Log.Count)).Select(l=>new RaidLogModel{Text=l.Text,Kind=l.Kind,Turn=l.Turn})).Concat(endLog).ToArray();
            vm.FieldLog=FieldLog(vm);
            if(State.Phase=="player"&&!vm.Finished&&!executing)vm.CanStillPlay=State.Units.Count(CanStillPlay);
            if(confirm&&leaver!=0)vm.LeftBehind=RaidJobFinder.LeftBehind(State,Unit()).Select(ConfirmName).ToArray();
            else if(confirm)
            {
                vm.Unused=Idle.Union(AtGate).Select(u=>new RaidUnusedModel{Letter=Baskin.UnitKey(State,u),Name=Baskin.IsDog(u)?Loc.T("Köpek"):ConfirmName(u),Move=Baskin.CanMove(State,u),Ability=Baskin.CanAct(State,u),
                    Gate=Baskin.CanEnterGate(State,u),ThreatOrder=Baskin.Intents(State).FirstOrDefault(i=>RaidInspectText.Threatens(i,u.X,u.Y))?.Order??0}).ToArray();
                foreach(var t in vm.Team)t.Warn=!t.Dog&&vm.Unused.Any(u=>u.Letter==t.Letter);
            }
            if(vm.Finished)
            {
                if(finishedAt<0)finishedAt=Time.unscaledTime;
                vm.ResultHead=RaidResultText.Head(vm.BlueprintShift);
                if(Session!=null){if(vm.Defense)DefenseCard(vm);else ChainCard(vm);return;}
                var r=Baskin.Result(State);bool loot=Baskin.IsLoot(State);vm.Success=r.Success;
                vm.ResultTitle=r.Success?Loc.T("SEKTÖR GERİ ALINDI"):r.Retreat?Loc.T("GERİ ÇEKİLDİ"):State.Units.Where(Baskin.IsSpecialist).All(u=>u.Dead)?Loc.T("EKİP DÜŞTÜ"):Baskin.Stations(State).Count==0?Loc.T("İSTASYONLAR YIKILDI"):Loc.T("İKMAL KAYBEDİLDİ");
                // Aşama 9: sayılar uzmanlardan (Core sonucu uzmanla sayar; örnek tahtada her Side 'p' uzman)
                int standing=State.Units.Count(u=>Baskin.IsSpecialist(u)&&!u.Dead),gone=State.Units.Count(u=>Baskin.IsSpecialist(u)&&u.Out&&!u.Dead),team=State.Units.Count(Baskin.IsSpecialist);
                vm.ResultRows=RaidResultText.Rows(RaidResultText.Target(ResultTargets(),loot,r.Success,vm.CargoLost),Standing,stationForms.Count,
                    RaidResultText.Team(State.Escape,State.Escape?gone:standing,team,wounded:RaidResultText.Wounded(null,State.Params,r)));
            }
        }
        /// <summary>Önceki bir tesis odasında düşen ya da çıkamayan uzmanın kartı (tahtada yok); örnek tahtada ve ayaktakinde null.</summary>
        RaidTeamModel FallenCard(char letter)
        {
            var squad=Session!=null?State.Params?.Squad:null;if(squad==null)return null;
            // Kayıt 28: panodan gelen kadroda anahtar cep sırasıdır ('1'–'3')
            int slot=squad.Any(s=>s.Type==Baskin.FieldType)?letter-'1':squad.FindIndex(s=>s.Type!=null&&Baskin.UnitTypes.TryGetValue(s.Type,out var t)&&t.Short[0]==letter);
            if(slot<0||slot>=squad.Count)return null;
            var m=Session.Member(slot);
            var traitor=State.Units.FirstOrDefault(u=>Baskin.IsTurncoat(u)&&u.Slot==slot);
            if(traitor!=null||m?.FieldTurned==true)
                return new RaidTeamModel{Letter=letter,Name=squad[slot].PersonName,Down=true,
                    DownText=Loc.T("TARAF DEĞİŞTİRDİ")};
            if(m==null||m.State=="a")return null;
            string name=string.IsNullOrEmpty(squad[slot].PersonName)?Name(letter):squad[slot].Type==Baskin.FieldType?squad[slot].PersonName:Loc.F("{0} · {1}",squad[slot].PersonName,Baskin.UnitTypes[squad[slot].Type].Name);
            return new RaidTeamModel{Letter=letter,PortraitKey=squad[slot].PersonName,Initial=string.IsNullOrEmpty(squad[slot].PersonName)?null:Baskin.UnitInitial(new Baskin.Unit{PersonName=squad[slot].PersonName,Type=squad[slot].Type}),Name=name,Down=true,DownText=m.State=="k"?FacilityConditionText.CardOverboard():m.Body==2?Loc.T("ÇIKARILDI"):m.State=="d"?Loc.T("DÜŞTÜ"):null};
        }
        /// <summary>Tahtada ayakta kalan telsiz istasyonu.</summary>
        int Standing=>Baskin.Stations(State).Count;
        /// <summary>Baskının hedefleri tahtanın son hâlinden; kırılanın canı 0.</summary>
        List<(string kind,int hp,int max)> ResultTargets()=>targetForms.Select(t=>(t.kind,State.Cells[t.y,t.x].O is Baskin.Obj o&&o.K==t.kind?o.Hp:0,t.max)).ToList();
        /// <summary>Saldırının sonuç kartı: damgası ve satırları raporlardan (Ek 5: tek oda).</summary>
        void ChainCard(RaidViewModel vm)
        {
            var r=Session.Result();var reps=Session.Filed;if(r==null||reps.Count==0)return;
            var last=reps[reps.Count-1];var hRep=reps.FirstOrDefault(x=>x.Room==3&&!x.Return);bool loot=Baskin.IsLoot(State);
            vm.Success=r.Success;
            vm.ResultTitle=r.Success?Loc.T("SEKTÖR GERİ ALINDI"):r.Retreat?Loc.T("GERİ ÇEKİLDİ"):last.Team.All(m=>m.State!="a")?Loc.T("EKİP DÜŞTÜ")
                :Standing==0?Loc.T("İSTASYONLAR YIKILDI"):Loc.T("İKMAL KAYBEDİLDİ");
            bool escaped=State.Escape,cargoLost=hRep!=null&&hRep.Cargo>=0||last.Cargo==-2;
            vm.ResultRows=RaidResultText.Rows(RaidResultText.Target(ResultTargets(),loot,r.Success,cargoLost),Standing,stationForms.Count,
                RaidResultText.Team(escaped,last.Team.Count(m=>m.State=="a"),last.Team.Count,r.Extracted.Count,RaidResultText.Wounded(Session.Sim,State.Params,r),r.Overboard.Count));
        }
        /// <summary>
        /// Tesis aşama 11: savunmanın sonuç kartı (raporlardan ve son tahtadan): KANAT TUTULDU / İSTASYONLAR YIKILDI / KANAT DÜŞTÜ,
        /// satırlar gelen dalgalar, ayaktaki istasyonlar, ekip (“3/3 ayakta · 1 çıkarıldı”). Ek 5 (Ek5-S8 a): tek oda.
        /// </summary>
        void DefenseCard(RaidViewModel vm)
        {
            var r=Session.Result();var reps=Session.Filed;if(r==null||reps.Count==0)return;
            var last=reps[reps.Count-1];var waves=Baskin.DefenseWaves(State);
            vm.Success=r.Success;
            vm.ResultTitle=FacilityDefenseRaidText.ResultTitle(r.Success,Standing==0);
            vm.ResultRows=RaidResultText.Rows(RaidResultText.Waves(waves.Count(w=>w.Arrive<=State.Turn),waves.Count),Standing,stationForms.Count,
                RaidResultText.Team(false,last.Team.Count(m=>m.State=="a"),last.Team.Count,r.Extracted.Count,overboard:r.Overboard.Count));
        }
        /// <summary>Onay panelinde kişinin adı (rolü yazılmaz: satır 360 px); adsız kadroda rolü.</summary>
        string ConfirmName(Baskin.Unit u)=>string.IsNullOrEmpty(u.PersonName)?PersonalName(Baskin.UnitKey(State,u)):u.PersonName;
        /// <summary>Kartın başlığı: kişinin adı (kayıt 28'de rolsüz; eski türlerde "ad · rol"), adsızda rolün adı.</summary>
        string PersonalName(char letter)
        {
            var person = State?.Units.FirstOrDefault(u => Baskin.IsSpecialist(u) && Baskin.UnitKey(State, u) == letter);
            if (string.IsNullOrEmpty(person?.PersonName)) return person?.Type == Baskin.FieldType ? Loc.T("EKİP ÜYESİ") : Name(letter);
            return person.Type == Baskin.FieldType ? person.PersonName : Loc.F("{0} · {1}", person.PersonName, Baskin.UnitTypes[person.Type].Name);
        }
        /// <summary>İnceleme kartındaki figürün resmi (<see cref="RaidThumbLibrary"/>): kadroda kişinin anahtarı, adsız birimde türü.</summary>
        static string FigureThumb(Baskin.Unit u)=>"figur_"+(u.Type==Baskin.FieldType?RaidFigureSet.KeyOf(u.PersonName):u.Type);
        static string PersonalAbilityRange(Baskin.Unit unit, bool loot)
        {
            string ability = Baskin.UnitTypes[unit.Type].Ability;
            string range = AbilityRange(ability, unit.Charges);
            if (string.IsNullOrEmpty(unit.PersonId) && unit.Power <= 1) return range;
            if (ability == "sabotaj") return loot ? Loc.F("{0} · kasadan ikmal alır, robota {1} hasar", range, Math.Max(1, unit.Power))
                : Loc.F("{0} · robota {1} hasar, dolaba 2", range, Math.Max(1, unit.Power));
            if (ability == "emp") return Loc.F("{0} · hedefe {1} hasar", range, 1);
            return range;
        }
        static string Name(char letter)=>letter switch{'T'=>Loc.T("TEKNİSYEN"),'E'=>Loc.T("EMP UZMANI"),'M'=>Loc.T("MADENCİ"),'S'=>Loc.T("SİS UZMANI"),_=>Loc.T("ANALİST")};
        /// <summary>Baskındaki kadronun anahtarları (giriş sırasıyla): kayıt 28'de cep sırası ('1'–'3'); eski kadroda Teknisyen ve seçilen iki
        /// uzmanın harfleri, yedeği olmadığı için çıkamayan da kart alır.</summary>
        IEnumerable<char> Roster()
        {
            var p=State.Params;
            if(p?.Squad!=null&&p.Squad.Any(s=>s.Type==Baskin.FieldType))return Enumerable.Range(0,p.Squad.Count).Select(i=>(char)('1'+i));
            var roles=p?.Roles;
            if(roles==null||roles.Count==0)
            {
                // Elle kurulan baskın: kadronun türleri; eksik üçlü varsayılan uzmanlarla (yatıyor) tamamlanır (Baskin.SquadReport da aynı)
                roles=p?.Squad!=null?p.Squad.Select(s=>s.Type).ToList():new List<string>();
                foreach(var r in new[]{"tek","emp","ana"})if(roles.Count<3&&!roles.Contains(r))roles.Add(r);
                roles=roles.OrderBy(r=>Array.IndexOf(Simulation.Roles,r)).ToList();
            }
            return roles.Where(Baskin.UnitTypes.ContainsKey).Select(r=>Baskin.UnitTypes[r].Short[0]);
        }
        internal static string AbilityName(string ability,bool loot)=>ability switch{null=>Loc.T("Kitsiz"),Baskin.CrateAbility=>Loc.T("İkmal alma"),"sabotaj"=>loot?Loc.T("İkmal alma"):Loc.T("Sabotaj"),"emp"=>Loc.T("EMP atışı"),"dinamit"=>Loc.T("Dinamit"),"duman"=>Loc.T("Sis bombası"),_=>Loc.T("Kanca")};
        /// <summary>Yetenek satırının menzili; sınırlı yetenekte kalan hak.</summary>
        static string AbilityRange(string ability,int charges)=>ability switch{"sabotaj"=>Loc.T("bitişik kare"),"emp"=>Loc.T("düz hat, 2–5 kare"),
            "dinamit"=>Loc.F("bitişik · {0} dinamit",Math.Max(0,charges)),"duman"=>Loc.F("düz hat, 1–4 · {0} bomba",Math.Max(0,charges)),_=>Loc.T("düz hat, 5 kare")};
        /// <summary>Kişi kartının yetenek satırındaki kısa değer (Ek5-E5a; metin_karari.md §4). Sınırlı yetenekte kalan hak da: uzun biçim ("menzil 1–4 ·
        /// 2 hak", "bitişik kare · 2 hak") satıra iki dilde birden sığmaz, yalnız erim yazılır.</summary>
        static string AbilityValue(string ability,int charges)=>ability switch{"sabotaj"=>Loc.T("bitişik kare"),"emp"=>Loc.F("menzil {0}","2–5"),
            "dinamit"=>Loc.F("{0} · {1} hak",RaidCellText.Tiles(1),Math.Max(0,charges)),"duman"=>Loc.F("{0} · {1} hak","1–4",Math.Max(0,charges)),_=>Loc.F("menzil {0}",5)};
        /// <summary>Hamle kutusundaki menzil: yalnız sayı; bitişik kare 1.</summary>
        static string AbilityReach(string ability)=>ability switch{"sabotaj" or "dinamit"=>"1","emp"=>"2–5","duman"=>"1–4",_=>"5"};
        /// <summary>Nesnenin küçük resmi: dolaplar, soğutma ünitesi ve olay nesneleri (tüp, robot kol, tavan enkazı; Ek5-G7: varil ve kereste
        /// yığını kendi modelinden) kendi prefab'larından çizilir (SiginakTextureBaker.PieceThumbs).</summary>
        static string ObjectThumb(string kind)=>FacilityGearText.ObjectThumb(kind)??kind switch{"cool"=>"thumb_cooling","tup"=>"thumb_tube","varil"=>"thumb_barrel","kereste"=>"thumb_logs","kol"=>"thumb_weld","enkaz"=>"thumb_debris",Baskin.StationKind=>"thumb_relay","spawner"=>"thumb_spawner","node"=>"thumb_yz_dugumu",_=>"thumb_cabinet_"+kind};
        /// <summary>Makinenin küçük resmi: her türün kendi resmi (SonSalter_BaskinYenileme kucuk/; RaidThumbLibrary).</summary>
        static string EnemyThumb(string type)=>"thumb_"+type;
        /// <summary>Bölge olayı karesinin hover satırı (<see cref="Baskin.HazardMark.Kind"/>); Bad: üstünde durana zarar verebilir.</summary>
        static (string Text,bool Bad) HazardRow(string kind)=>kind switch
        {
            "cloud"=>(Loc.T("Söndürme bulutu: buraya ve buradan nişan alınmaz"),false),"cloud_next"=>(Loc.T("Bu tur sonunda bulut dolar"),false),"nozzle"=>(Loc.T("Söndürme memesi"),false),
            "rail"=>(Loc.T("Arşiv rafı: kayar duvar"),false),"rail_gap"=>(Loc.T("Rafın geçidi"),false),"rail_close"=>(Loc.T("Bu tur sonunda raf kapanır: 1 hasar ve itme"),true),"rail_open"=>(Loc.T("Bu tur sonunda geçit açılır"),false),
            "gas"=>(Loc.T("Yanıcı gaz: ateş değerse bir tur sonra parlar"),false),"gas_next"=>(Loc.T("Bu tur sonunda gaz dolar"),false),"gas_lit"=>(Loc.T("Alev aldı: parlayınca 1 hasar"),true),"leak"=>(Loc.T("Gaz sızıntısı"),false),
            "crack"=>(Loc.T("Çatlak tavan: yanındaki darbe çökertir"),false),"crack_due"=>(Loc.T("Tavan çökecek: altındakine 1 hasar, boşsa enkaz"),true),
            "stop"=>(Loc.T("Asansör durağı: kabin kalkınca üstündeki yolculuk eder"),false),"stop_cab"=>(Loc.T("Kabin bu durakta"),false),
            "frost"=>(Loc.T("Buzlu kare: yürüyüş burada biter"),true),"freeze"=>(Loc.T("Kriyo bölgesi"),false),"freeze_next"=>(Loc.T("Bu tur sonunda donar: yürüyemez, buz 1 hasar emer"),true),"hol"=>(Loc.T("Turnike holü: kenarlar tek yöne döner"),false),
            "weld"=>(Loc.T("Bu evre kaynak: 1 hasar"),true),"weld_next"=>(Loc.T("Sıradaki kaynak karesi"),false),
            "live"=>(Loc.T("Canlı kanal: evre sonunda 1 hasar"),true),"dead"=>(Loc.T("Sönük kanal: güvenli"),false),
            "drain"=>(Loc.T("Süzgeç: 3. ve 6. tur sonunda çevresini çeker"),false),"drain_next"=>(Loc.T("Bu tur sonunda süzgeç çeker"),true),
            "tube_hot"=>(Loc.T("Tüp ıslık çalıyor: çizili hattında uçacak"),true),
            // §B.9 varil
            "barrel_hot"=>(Loc.T("Varil tutuştu: patlayınca dört yanına 1 hasar"),true),"barrel_blast"=>(Loc.T("Varil patlayınca burada 1 hasar"),true),
            // §B.9 kereste (tutuşmamış yığının kuralı nesne satırında; çift satır olmasın) ve soğuk koridor
            "lumber"=>(null,false),"lumber_lit"=>(Loc.T("Kereste tutuştu: bir tur sonra yanıp kalkar"),false),
            "cold"=>(FacilityConditionText.PlanColdAisle,true),
            // §B.9 istif: konteynerin karesinde kural satırı (kart satırı yalnız duvarlığını söyler)
            "container"=>(FacilityConditionText.PlanStack,false),
            // Mars finali: siper karesi
            "shelter"=>(Loc.T("Siper: güneş fırtınası burada durana vurmaz"),false),"crane_spot"=>(Loc.T("Vinç iniş yeri: konteyner çift turların sonunda buraya taşınır"),false),
            "crane_land"=>(Loc.T("Bu tur sonunda konteyner buraya iner: duran 1 hasar alır ve itilir"),true),"crane_wait"=>(Loc.T("Bu tur vinç bekler: iniş yeri kapalı ya da duran itilemez"),true),
            "oil"=>(Loc.T("Yağ: itilen, çekilen ya da vurulan kayar"),false),"oil_next"=>(Loc.T("2. tur sonunda yağ dökülür"),false),"hose"=>(Loc.T("Hidrolik hortum"),false),
            // Tesis aşama 12 (Yalpa): yokuş aşağı kenarın etiket karesi
            "tilt"=>(Loc.T("Bu tur sonunda zemin yatar: sabitlenmemiş her şey 1 kare kayar"),true),"tilt_next"=>(Loc.T("Sonraki tur sonunda zemin yatar"),false),
            // §B.9 (yürüyen yol): bant karesi, okun yönü işaret türünde
            "belt_n" or "belt_e" or "belt_s" or "belt_w"=>(FacilityConditionText.PlanWalkway,false),
            // §B.9 döküm oluğu ve su basmış bölme (kalıcı işaretler)
            "melt"=>(FacilityConditionText.PlanTrough,true),"flood"=>(FacilityConditionText.PlanFlood,true),
            _=>(null,false),
        };
        /// <summary>Çipin açıklaması (kart dört satır): bölge özelliği, imza makinesi ve kademe; bölgesiz baskında görev ipucu.</summary>
        /// <summary>Baskının odası (bölgenin binasında; harekât dışında ya da sektörsüz baskında null).</summary>
        string Room{get{var p=State?.Params;var region=GameData.Find(p?.Region);int i=GameData.SectorIndex(p?.SectorId);return region!=null&&i>=0?region.Sector(i):null;}}
        string RegionTip(bool loot)
        {
            var parts=new List<string>();
            var p=State.Params;
            // Yer: bina ve oda
            var region=GameData.Find(p?.Region);int sector=GameData.SectorIndex(p?.SectorId);
            if(region!=null&&sector>=0)parts.Add(Loc.F("Yer · {0} · {1:00} {2}",region.Building,sector+1,region.Sector(sector)));
            // Tesis odası: odanın adı (Ek 5: tek oda, pafta numarası yok; örnek tahtada Room null)
            if(State.Room!=null)parts.Add(Loc.F("Oda · {0}",State.Room.Name));
            var trait=p?.Traits?.FirstOrDefault(t=>Baskin.RegionTraits.ContainsKey(t));
            if(trait==null){parts.Add(loot?Loc.T("Bir kişiyi ikmal kasasının yanına getir. İkmal alma kutusunu seç, kasaya tıkla ve malzemeleri al. Kasayı imha etme."):Loc.T("Her tur yeni robotlar uyanabilir."));return string.Join("\n",parts);}
            parts.Add(Loc.F("{0}: {1}",Loc.T(Baskin.RegionTraits[trait].Name),Loc.T(Baskin.RegionTraits[trait].Desc)));
            // Bölge olayı (tur şeridinde altı çizili turlar olayın işlediği turlar)
            if(State.Ev!=null)parts.Add(Loc.F("Olay · {0}: {1}",Loc.T(Baskin.RegionEvents[State.Ev.Id].Name),Loc.T(Baskin.RegionEvents[State.Ev.Id].Desc)));
            // Makinenin ne yaptığı ipucu kartında (üstüne gel); burada yalnız adı
            if(State.Signature!=null)parts.Add(Loc.F("İmza makinesi: {0}",Baskin.UnitTypes[State.Signature].Name));
            if(p!=null)parts.Add(TierText(p.Tier));
            return string.Join("\n",parts);
        }
        /// <summary>Zorluk kademesi cümlesi (görev fişi). Payda yazılmaz: harekâtın ulaşabildiği en yüksek kademe
        /// dengeye bağlıdır (<c>Simulation.MaxTier</c>; haritadaki “TEHDİT n/m” onu okur).</summary>
        public static string TierText(int tier)=>tier switch
        {
            1=>Loc.F("Tehdit {0}: makineler alışılmış düzende.",1),
            2=>Loc.F("Tehdit {0}: başta bir makine fazla.",2),
            3=>Loc.F("Tehdit {0}: iki makine fazla, turda iki uyanma.",3),
            _=>Loc.F("Tehdit {0}: üç makine fazla, turda iki uyanma, canları +1.",4),
        };
    }
}
