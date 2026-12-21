using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Rehberli ilk vardiyalar: yeni harekâtta notu gösterir ve rehberi masa, baskın tahtası, raporlar ve sığınağın hâliyle ilerletir.
    /// Simülasyonu yalnız okur. Odanın kökünün dışında durur: baskın sahnesi yüklüyken de çalışır.
    /// <para>
    /// 21 Aralık 2026 (Docs/OGRETICI-TASARIMI.md Ö-K4): kartlı rehber harekâta bağlıdır. Harekât rehberliyse (<see cref="Balance.guidedCampaign"/>,
    /// kayıtta) rehber açılır; ilerlemesi, bitişi ve görülen İLK KEZ notları kaydın yanındaki dosyadadır (<see cref="GuideStore"/>), kayıttan
    /// devam eden harekât kaldığı adımdan sürer. Bilgisayar başına "bitti" anahtarı artık yalnız doğrudan açılışın varsayılanıdır
    /// (<see cref="GameLaunch.DirectUnguidedKey"/>). EĞİTİMİ BİTİR iki tıklamadır (<see cref="SkipConfirmSeconds"/>).
    /// </para>
    /// <para>
    /// KOS aşama 8: kartlı rehber ilk vardiyadan sonra da sürer (hedef satırı, ilk olay tutanağı, ilk aday grubu, İFŞA, son şalter;
    /// bkz. <see cref="PlanningTutorialFlow"/>). Grup, tutanak ve kararlar simülasyondan ve kayıttan okunur; tutanağın elde olduğu
    /// olay sunumundan (<c>shelterEvent</c>). Rehber sürerken son şalter mühürlüdür (<c>SiginakLastSwitch</c> <see cref="Active"/>'i okur).
    /// </para>
    /// <para>
    /// Ek 5 (Ek5-E8b): baskın yüklüyken notu baskının kendi HUD'u gösterir (<see cref="RaidGuideNoteView"/>; kartlı rehberde de kartsız
    /// <see cref="TutorialFlow"/>'da da), masanın notu o sırada gizlidir. Düğmeleri masanınkiyle aynı yola gider. Yeri: <see cref="NoteOnRight"/>.
    /// </para>
    /// </summary>
    public sealed class SiginakTutorial : MonoBehaviour
    {
        public const string DoneKey = "Corrigible.TutorialDone";

        [SerializeField] GameController game;
        [SerializeField] SiginakBriefing briefing;
        [SerializeField] SiginakMap map;
        [SerializeField] SiginakShift shift;
        [SerializeField] SiginakOperation operation;
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] RaidLauncher launcher;
        [SerializeField] TutorialNoteView note;

        [SerializeField] PlanningBoardPresenter planningBoard;
        [SerializeField] SiginakShiftClose shiftClose;
        [Tooltip("KOS aşama 8: olay tutanağı elde mi (rehberin \"satır seç\" adımı).")]
        [SerializeField] SiginakShelterEvent shelterEvent;
        [Tooltip("2026-11-24: adımın hedefini (sahnedeki TutorialAnchor, pano cebi) çerçeveleyen işaretçi. Baskın karesini tahta çizer (Ek5-D6).")]
        [SerializeField] TutorialPointerView pointer;
        [Tooltip("Pano ceplerini ve masadaki 3B hedefleri izdüşüren kamera (masa kamerası).")]
        [SerializeField] Camera deskCamera;
        [Tooltip("Ö-K8 (21 Aralık 2026): sığınak turunda ekranı karartıp yalnız durağın bölümünü aydınlık bırakan katman (notun ve işaretçinin altında).")]
        [SerializeField] TutorialSpotlightView spotlight;
        /// <summary>Sığınak turu ekranı karartıyor: masanın girdisi ve kamera kısayolları kapalı (<c>LiberationDeskView</c> masayı kilitler).</summary>
        public static bool TourOpen{get;private set;}
        public TutorialSpotlightView Spotlight=>spotlight;
        /// <summary>Eski (21 Aralık 2026'ya dek) bilgisayar başına ilerleme anahtarları: artık okunmaz ve yazılmaz; görüntü seti ve testler kapsamlarında geri yükler.</summary>
        public const string PlanningStepIdKey="Corrigible.PlanningTutorialStepId";
        public const string FirstNotesKey="Corrigible.PlanningTutorialFirstNotes";
        /// <summary>EĞİTİMİ BİTİR'in ikinci tıklaması için süre (saniye): ilk tıklama bağlantıyı "EMİN MİSİN? TEKRAR BAS" yapar.</summary>
        public const float SkipConfirmSeconds=4f;
        float skipArmedUntil=-1f;
        bool SkipArmed=>Time.unscaledTime<skipArmedUntil;
        /// <summary>İLK KEZ notları (Ö7): açık not, görülenler (kayda bağlı, <see cref="GuideStore"/>), tur sınırı. Rehber sürerken de bittikten
        /// sonra da (rehbersiz harekâtta da, Ö-K10) aynı not ve işaretçiyle çizilir.</summary>
        readonly FirstTimeNotes firstTime=new FirstTimeNotes();
        /// <summary>Rehber yokken (bitti ya da rehbersiz) İLK KEZ notunun baskın bayrakları ve yeri.</summary>
        readonly PlanningTutorialContext firstLegacy=new PlanningTutorialContext();
        bool firstInRaid,firstShown;
        /// <summary>Rehberin ilk baskını bitene dek vardiya şalteri mühürlüdür (2026-11-24: ilk baskın atlanmasın); EĞİTİMİ BİTİR açar.</summary>
        public bool SealsShift=>planningFlow!=null&&!planningFlow.Finished&&(game.Sim?.S.RaidLog.Count??1)==0&&planningFlow.Index<PlanningTutorialFlow.IndexOf("rest");
        /// <summary>Gösterilen "ilk kez" notunun kimliği (testler).</summary>
        public string FirstNoteId=>firstTime.Current?.Id;
        /// <summary>İLK KEZ notlarının durumu (testler).</summary>
        public FirstTimeNotes FirstTime=>firstTime;
        public TutorialPointerView Pointer=>pointer;
        /// <summary>Doğrudan açılışın varsayılanı (1: rehbersiz); <see cref="GameLaunch.DirectUnguidedKey"/>.</summary>
        public const string PlanningDoneKey=GameLaunch.DirectUnguidedKey;
        public const string PlanningSeedKey="Corrigible.PlanningTutorialSeed";
        public const string PlanningStepKey="Corrigible.PlanningTutorialStep";
        PlanningTutorialFlow planningFlow;
        PlanningTutorialContext planningContext=new PlanningTutorialContext();
        bool loaded,planningSaved;
        // Kayıt yalnız büyür (komut silinmez): yeni komutlar bir kez taranır; her karede bütün kaydı taramaz.
        GameRecord scannedRecord;int scannedCommands;bool cookAssigned,developed;
        /// <summary>Doğrudan açılan DeskGame rehbersiz mi (editör ve testler; oyuncunun seçimi kayıttadır).</summary>
        public static bool PlanningDone{get=>PlayerPrefs.GetInt(PlanningDoneKey,0)==1;set{PlayerPrefs.SetInt(PlanningDoneKey,value?1:0);PlayerPrefs.Save();}}
        /// <summary>Harekât rehberli mi (kayıttaki denge kopyası).</summary>
        public static bool Guided(Simulation sim)=>sim?.B!=null&&sim.B.guidedCampaign==1;
        /// <summary>Bu harekâtın rehberi bitti ya da geçildi mi (kayda bağlı dosya; testler).</summary>
        public bool GuideDone=>GuideStore.Load(game.Sim?.Record)?.done==true;
        public string CurrentStepId=>planningFlow!=null?planningFlow.Current?.Id:flow?.Current?.Id;
        TutorialFlow flow;
        RaidDataSource raid;
        RaidGuideNoteView raidNote;
        readonly TutorialContext context = new TutorialContext();

        public bool Active => planningFlow!=null?!planningFlow.Finished:flow!=null&&!flow.Finished;

        public static bool Done
        {
            get
            {
                try
                {
                    return PlayerPrefs.GetInt(DoneKey, 0) == 1;
                }
                catch
                {
                    return false;
                }
            }
            set
            {
                try
                {
                    PlayerPrefs.SetInt(DoneKey, value ? 1 : 0);
                    PlayerPrefs.Save();
                }
                catch
                {
                }
            }
        }

        void OnEnable()
        {
            game.NewGameStarted += Begin;
            game.GameLoaded += Resume;
            note.OkClicked += Ok;
            note.SkipClicked += Skip;
            DeskLoc.Instance.Changed += Show;
        }

        void OnDisable()
        {
            game.NewGameStarted -= Begin;
            game.GameLoaded -= Resume;
            note.OkClicked -= Ok;
            note.SkipClicked -= Skip;
            DeskLoc.Instance.Changed -= Show;
            Bind(null);
            TourOpen=false;
        }

        /// <summary>
        /// Baskın sahnesi açıkken onun notuna bağlanır; baskın kapanınca, rehber bitince ve bu bileşen kapanınca (null) bırakır: abonelik ve açık
        /// not kalmaz. Baskının her yayımında not yeniden yerleşir: kişi kartı açıldığı karede sağa geçer, emrin onayı açıldığı
        /// karede gizlenir.
        /// </summary>
        void Bind(RaidDataSource next)
        {
            // Rehberin girdi kapısı (Ö-K2) bırakılan baskında kalmaz
            if (raid != null) raid.GuideGate = null;
            // Sahnesiyle yok olan not da bırakılır (Unity'nin null'u değil, başvurunun kendisi)
            if (raidNote is not null)
            {
                raidNote.OkClicked -= Ok; raidNote.SkipClicked -= Skip; raid.Changed -= Replace;
                if (raidNote != null) raidNote.Hide();
                if (raid != null) raid.SetGuide(false);
            }
            raid = next; raidNote = next != null ? next.Hud.GuideNote : null;
            if (raidNote == null) return;
            raidNote.OkClicked += Ok; raidNote.SkipClicked += Skip; raid.Changed += Replace;
        }

        void Replace(RaidViewModel _)
        {
            if (!aside && !raidNote.gameObject.activeSelf) return;
            Show();
            // İşaretçi de aynı karede: onay açılınca EMRİ İLET'ten panelin düğmesine geçer (ikisi de raid.end çapası)
            if (Active ? planningFlow != null : firstTime.Current != null && firstShown) UpdatePointer();
        }

        /// <summary>
        /// Baskında notun yanı (Ek5-V207). Kural yalnız burada: not sol altta durur; orası doluysa (seçili kişinin kartı ya da saha günlüğü, Ek5-E9) ya da
        /// not İLK KEZ ise sağ altta, inceleme kartı o zaman notun üstündedir. Baskın bitince ikisi de kapanır, sol alt yeniden boştur. Sağ alttaki not emrin
        /// onayı ve KURALLAR kartı açıkken gizlenir (<see cref="NoteHidden"/>).
        /// </summary>
        public static bool NoteOnRight(RaidViewModel vm, bool firstTime) =>
            firstTime || vm != null && !vm.Finished && (vm.UnitCard != null || vm.FieldLog != null);

        /// <summary>Emrin onayı (Ek5-E10) sağ altta açılır, KURALLAR kartı (Ek5-E12c) oraya dek uzar: sağ alttaki not onlar kapanana dek gizlidir,
        /// sol alttaki kalır.</summary>
        public static bool NoteHidden(RaidViewModel vm, bool firstTime) => vm != null && (vm.EndConfirm || vm.RulesOpen) && NoteOnRight(vm, firstTime);

        /// <summary>Not onay ya da KURALLAR kartı yüzünden gizli; kapandığı yayımda geri gelir.</summary>
        bool aside;

        /// <summary>Notu yerinde gösterir: baskın açıksa baskının HUD'unda, değilse masada; öbürü gizlenir.</summary>
        void Write(TutorialNoteData d, bool inRaid)
        {
            aside = inRaid && NoteHidden(raid.Current, firstTime.Current != null);
            if (!inRaid) { if (raidNote != null) raidNote.Hide(); note.Show(d); return; }
            note.Hide();
            if (aside) raidNote.Hide(); else raidNote.Show(d, NoteOnRight(raid.Current, firstTime.Current != null));
        }

        void HideNotes() { aside = false; note.Hide(); if (raidNote != null) raidNote.Hide(); }

        // Oyun GameController.Awake'te kurulur; olay bu bileşen dinlemeye başlamadan geçmiş olabilir
        System.Collections.IEnumerator Start()
        {
            // Menüden devam kararı ve GameLoaded, bütün Start çağrılarında işlensin.
            yield return null;
            var sim = game.Sim;
            if (!loaded&&flow==null&&planningFlow==null&&sim!=null&&sim.S.Day==0&&(sim.Board!=null||(sim.Record?.commands.Count??0)==0)) Begin();
        }

        void Begin()
        {
            loaded=false;planningSaved=false;firstTime.Reset();firstShown=false;
            if(game.Sim?.Board!=null)
            {
                flow=null;planningContext=new PlanningTutorialContext();planningFlow=Guided(game.Sim)?new PlanningTutorialFlow():null;
                skipArmedUntil=-1f;
                HideNotes();HidePointer();return;
            }
            planningFlow=null;
            flow = Done ? null : new TutorialFlow();
            if (flow == null) HideNotes();
        }

        void Resume()
        {
            loaded=true;flow=null;planningFlow=null;HideNotes();firstTime.Reset();firstShown=false;skipArmedUntil=-1f;
            // Rehbersiz (ya da bu özellikten önceki) harekâta rehber dayatılmaz; rehberli harekât kayda bağlı dosyadan sürer. Görülen İLK KEZ
            // notları her kartlı harekâtta dosyadan (Ö-K10)
            var sim=game.Sim;
            if(sim?.Board==null)return;
            var p=GuideStore.Load(sim.Record);
            firstTime.Reset(p?.seen);
            if(!Guided(sim))return;
            if(p!=null)
            {
                if(p.done)return;
                // Adım kimlikle saklanır (adım eklenince dizin kayar). Ek 5 (Ek5-S30): akıştan çıkan adımın kimliği hedef adımına düşer (ResumeIndex)
                planningFlow=new PlanningTutorialFlow(PlanningTutorialFlow.ResumeIndex(p.step,p.index));planningSaved=true;
            }
            // Dosya yok (silindi ya da hiç yazılmadı): ilk vardiyadaysa rehber baştan, durumdan ilerler; değilse rehber geçmiş sayılır
            else if(sim.S.Day==0&&sim.S.RaidLog.Count==0){planningFlow=new PlanningTutorialFlow();planningSaved=false;}
            else return;
            planningContext=new PlanningTutorialContext();
        }
        /// <summary>Rehberin durumunu kayda bağlı dosyaya yazar (<paramref name="done"/>: rehber bitti ya da geçildi).</summary>
        void SaveProgress(bool done=false)
        {
            if(planningFlow==null)return;
            var rec=game.Sim?.Record;if(rec==null)return;
            // İnceleme (Ö7): kayıt henüz diskte değilse (açılışta vazgeçilen yeni harekât) tek dosya başka harekâtınkini ezmesin; ilk komuttan sonra yazılır
            if(!OnDisk(game.Sim))return;
            planningSaved=true;
            GuideStore.Save(rec,new GuideStore.Progress{done=done||planningFlow.Finished,step=planningFlow.Current?.Id,index=planningFlow.Index,seen=firstTime.Seen.ToList()});
            firstTime.Saved();
        }
        /// <summary>Baskın sahnesi açıldıysa veri kaynağını bulup bağlar, kapandıysa bırakır.</summary>
        void BindRaid(bool open)
        {
            if(!open){if(raid is not null)Bind(null);}
            else if(raid==null)Bind(FindFirstObjectByType<RaidDataSource>());
        }
        /// <summary>Not makineler oynarken SONRAKİ ya da ANLADIM ile kapatıldı: sıra oyuncuya dönene dek kapalı.</summary>
        bool closed;
        /// <summary>
        /// Makineler oynarken (<see cref="RaidDataSource.Executing"/>) iki rehber de bekler: adım ilerlemez, açık not yerinde kalır, yeni not (adımın ya
        /// da "ilk kez") sıra oyuncuya dönünce açılır. O sırada notun eylemine basılırsa not kapanır, sıradaki yine sıra dönünce gelir (Ek5-V212).
        /// </summary>
        bool Waits(bool inRaid)
        {
            if(inRaid&&raid.Executing)return true;
            closed=false;return false;
        }
        void UpdatePlanning()
        {
            var sim=game.Sim;var c=planningContext;
            bool raidLoaded=RaidLauncher.IsRaidLoaded;
            BindRaid(raidLoaded);
            c.Blocked=BlockedNow(sim,raidLoaded);
            c.BoardOpen=planningBoard!=null&&planningBoard.IsOpen;
            c.PersonSelected|=planningBoard!=null&&planningBoard.SelectedPersonId!=null;
            ScanRecord(sim);
            c.AssignedCook=cookAssigned;
            // Öğretici (Ö-K3, §3.2 adım 5): gelişim, tarif defteri ve iş emri (kayıttan ve panodan okunur)
            c.Developed=developed||sim?.Board!=null&&sim.Board.People.Any(p=>p.Alive&&(PlanningBoardData.IsDevelop(p.Job)));
            var book=planningBoard!=null&&planningBoard.Board3D!=null?planningBoard.Board3D.Book:null;
            c.BookOpen=c.BoardOpen&&book!=null&&book.IsOpen;
            c.OrderQueued=sim?.Board!=null&&sim.Board.Orders.Count>0;
            c.OrderReady=c.OrderQueued&&OrderReady(sim);
            c.SlipOpen=map!=null&&map.SlipOpen;c.RaidOrdered=sim?.S.Raid!=null;c.RaidLoaded=raidLoaded&&raid?.State!=null;
            var state=c.RaidLoaded?raid.State:null;
            // Öğretici baskın (Ö-K2): eğitim odası, senaryonun sıradaki adımı (tahtanın hâlinden; devamda oda baştan açılır), yetenek kipi
            c.TutorialRaid=sim?.S.Raid?.Params.Tutorial==true;
            c.ScriptAt=state!=null&&c.TutorialRaid?TutorialRoom.Progress(state):0;
            c.RaidArmed=state!=null&&raid.Armed;
            // Konu bölümünde baskında not yok (aşağıda): rehberin baskın satırı da (KURALLAR, BU ODADA; Ek5-I6a)
            if(c.RaidLoaded)raid.SetGuide(planningFlow.Index<PlanningTutorialFlow.GoalIndex);
            // Sonuç kartı (Finished) da bitiş sayılır.
            c.RaidOver=state!=null&&(state.Phase=="won"||state.Phase=="lost")||raid?.Current?.Finished==true;
            if(state!=null)
            {
                c.RaidSelected|=raid.Selected!='\0';c.RaidMoved|=state.Units.Any(u=>u.Side=='p'&&u.Moved);
                c.RaidActed|=state.Units.Any(u=>u.Side=='p'&&u.Acted);c.RaidTurnEnded|=state.Turn>1;
                // İlk baskının ilerleyişi durumdan (devamda oda baştan açılır; mandal değil): kaçış, bitiş. Ek 5 (Ek5-A7a):
                // baskın tek oda, pafta basamakları (2, 3) kalktı
                int progress=c.RaidOver?5:state.Escape?4:0;
                c.RaidProgress=Mathf.Max(c.RaidProgress,progress);
                ReadFirstFlags(c,state);
            }
            else{ReadFirstFlags(c,null);if(!c.RaidOrdered)c.RaidProgress=0;}
            c.SquadOpen=map!=null&&map.SquadReportOpen;
            c.ReportOpen=operation!=null&&operation.ReportOpen;c.Printed=sim?.Board?.Printed==true;
            c.Raids=sim?.S.RaidLog.Count??0;c.Day=sim?.S.Day??0;
            // Kapı ve olay (KOS aşama 8) Ö7'den beri İLK KEZ notlarının (ReadDoor): rehberin adımı değil
            if(!c.Blocked&&!planningSaved)SaveProgress();
            if(!Waits(c.RaidLoaded))
            {
                if(planningFlow.Update(c))SaveProgress();
                if(planningFlow.Finished){Finish();return;}
                // İLK KEZ notu (Ö7): rehber sürerken yalnız baskında. Eski dört not rehberin baskın adımlarından ilk vardiyanın sonuna dek
                // (FirstNotesOpen); öbürleri öğretici olmayan baskında, rehber hedef adımına gelince (baskın adımlarının notu kesilmez).
                // Öğretici baskının kendi notlarıyla anlattıkları görüldü sayılır.
                // Baskın bitti ya da kapandı: açık not masaya taşınmaz (görülmedi sayılır)
                // Hedef adımından sonra (goal, go: yalnız bilgi) kapı, olay ve harita notları masada da açılır (inceleme, Ö7: eski konu adımlarının
                // yerine; oyuncu SONRAKİ'ye basmadan kapıya gidebilir)
                var x=firstTime.Context;x.Sim=sim;x.Raid=c.RaidLoaded&&!c.RaidOver?state:null;x.Legacy=c;ReadDoor(x,sim);
                bool late=planningFlow.Index>=PlanningTutorialFlow.GoalIndex;
                if(firstTime.Current!=null&&firstTime.Current.Raid!=(x.Raid!=null))firstTime.Drop();
                if(c.TutorialRaid&&x.Raid!=null)firstTime.MarkTaught(FirstTimeNotes.TaughtInTutorial);
                if(!c.Blocked&&x.Raid!=null)firstTime.Pick(legacy:planningFlow.FirstNotesOpen||late&&!c.TutorialRaid,fresh:!c.TutorialRaid&&!FirstTimeNotes.Muted&&late,desk:false);
                else if(!c.Blocked&&late&&!c.RaidLoaded&&!FirstTimeNotes.Muted&&DeskFree())firstTime.Pick(legacy:false,fresh:false,desk:true);
                if(firstTime.Dirty&&!c.Blocked)SaveProgress();
            }
            // Rehberin girdi kapısı (Ö-K2): eğitim odasında tahta notundan senaryonun sonuna dek kurulu; reddedilen girdi işareti bir kez büyütür.
            // Rehber baskın adımlarına gelmemişse (açılış belgesi açıkken verilen emir gibi; baskın notu yok) kapı kurulmaz: tahta notsuz kilitlenmez
            if(c.RaidLoaded&&raid!=null)
            {
                raid.GuideGate=c.TutorialRaid&&!planningFlow.Finished&&planningFlow.Index>=PlanningTutorialFlow.RaidIndex&&planningFlow.Index<=PlanningTutorialFlow.ScriptIndex?scriptGate??=ScriptGate:null;
                if(raid.GuideRefusals!=refusalsSeen){refusalsSeen=raid.GuideRefusals;pulseAt=Time.unscaledTime;}
            }
            // Konu bölümünde baskın tahtasında not gizlenir (bekleme ve kapı/olay adımları masanındır).
            if(c.Blocked||planningFlow.Index>=PlanningTutorialFlow.GoalIndex&&c.RaidLoaded&&firstTime.Current==null){HideNotes();HidePointer();}else{Show();UpdatePointer();}
            if(Keyboard.current?.spaceKey.wasPressedThisFrame==true&&!c.Blocked&&!c.RaidLoaded&&(planningFlow.Current.Info||firstTime.Current!=null))Ok();
        }
        /// <summary>
        /// İşaretçi (2026-11-24): adımın hedefini (<see cref="TutorialTargets.For"/>) ekrana izdüşürüp çerçeveler; "ilk kez" notu açıkken,
        /// hedef yokken ya da ekranda değilken gizler. Hedef: sahnedeki <see cref="TutorialAnchor"/> ya da panonun cebi (masa kamerası).
        /// Baskın tahtasının karesini tahta kendi çizer (Ek 5 · Ek5-D6, R01): rehber karesi ve sekmesi (<see cref="RaidBoard3D.SetGuideTile"/>);
        /// masanın işaretçisi o adımlarda gizlidir. Makineler oynarken (<see cref="RaidDataSource.Executing"/>) işaret gösterilmez: o sırada
        /// ne tahtaya ne düğmeye basılır, kare de evre sonunundur. Simülasyonu yalnız okur.
        /// </summary>
        void UpdatePointer()
        {
            if(pointer==null)return;
            var c=planningContext;bool first=firstTime.Current!=null;
            // Rehber yokken (bitti, geçildi ya da rehbersiz) yalnız İLK KEZ notu işaret eder. Biten rehberin bağlamı artık okunmaz (inceleme, Ö7:
            // baskında geçilen rehberin donmuş "baskın açık" bayrağı masada tahtayı arıyordu)
            bool guided=Active&&planningFlow!=null;
            bool raidOpen=guided?c.RaidLoaded:firstInRaid;
            // Masada köşe kollu çerçeve (Ek 4 · E2 6c), baskında tahtanın rehber sekmesinin ailesi (Ek5-E8a)
            pointer.SetRaid(raidOpen);
            // Ek5-E5b: oyunun evresi (State.Phase) canlandırma bitmeden oyuncuya döner; not yerinde kalır, işaret sıra dönünce yeniden gelir
            if(raidOpen&&(raid==null||raid.Executing)){HidePointer();return;}
            // Ö-K8: tur K1'de geçer; kamera başka pozdaysa bir kez masaya döner, duraklar arasında kamera kıpırdamaz
            bool tour=!first&&guided&&!raidOpen&&planningFlow.Current?.Tour==true;
            if(tour&&rig!=null&&rig.Current!=SiginakPose.Desk){if(!rig.InTransition)rig.ResetView();HidePointer();return;}
            // İLK KEZ notu kendi yerini gösterir (makine, nesne, masanın parçası; eski dört not işaretsiz)
            var spec=first?firstTime.Current.TargetFor(firstTime.Context)
                :guided?TutorialTargets.For(planningFlow.Current,c,raidOpen?raid?.State:null,raidOpen?raid?.SelectedUnit:null):null;
            if(spec==null||!TryScreen(spec,out var rect)){HidePointer();note.SetLeft(false);return;}
            if(spec.Tile is Baskin.Pt tile)
            {
                pointer.Hide();spotlight?.Hide();raid.Board.SetGuideTile((tile.X,tile.Y),spec.Label);raid.Board.PulseGuide(PulseScale());return;
            }
            // Emrin onayı açıkken çerçeve panelin EMRİ İLET'indedir; sekmesi panelin satırlarını örterdi, düğme de adını kendisi yazar (Ek5-E10)
            ClearBoardGuide();pointer.Point(rect,raidOpen&&raid.Current.EndConfirm?null:spec.Label);pointer.Pulse(raidOpen?PulseScale():1f);
            if(spotlight!=null){if(tour)spotlight.Show(rect);else spotlight.Hide();}
            // Baskının notu alt köşelerde: ne tahtanın karelerine ne HUD'un işaretlenen parçalarına değer (yeri NoteOnRight)
            if(raidOpen)return;
            // Hedef masadaki notun altında kalmasın: çakışırsa not sol köşeye kaçar (hedef sola gelirse geri döner)
            var paper=note.ScreenRect;
            if(paper.Overlaps(rect))note.SetLeft(rect.center.x>Screen.width*.5f);
        }

        /// <summary>Öğretici baskının girdi kapısı (<see cref="PlanningTutorialFlow.ScriptAllows"/>); senaryo notu açıkken sıradaki adım, önceki
        /// notlarda hiçbir girdi.</summary>
        bool ScriptGate(RaidDataSource.GuideInput kind,Baskin.Unit u,Vector2Int tile)=>
            PlanningTutorialFlow.ScriptAllows(raid!=null?raid.State:null,planningFlow!=null&&planningFlow.Current?.Id=="raidScript",kind,u,tile);
        System.Func<RaidDataSource.GuideInput,Baskin.Unit,Vector2Int,bool> scriptGate;
        int refusalsSeen;float pulseAt=-10f;
        /// <summary>Reddedilen girdinin nabzı: işaretin sekmesi 0,36 sn içinde %25 büyüyüp küçülür; sonra 1.</summary>
        float PulseScale(){float t=(Time.unscaledTime-pulseAt)/0.36f;return t<0||t>=1?1f:1f+0.25f*Mathf.Sin(t*Mathf.PI);}

        /// <summary>İşaretçiyi ve tahtanın rehber karesini (sekmesiyle) kaldırır.</summary>
        void HidePointer(){pointer?.Hide();spotlight?.Hide();ClearBoardGuide();}
        void ClearBoardGuide(){if(raid!=null&&raid.Board!=null)raid.Board.SetGuideTile(null);}

        readonly Vector3[] pocketCorners=new Vector3[4];
        bool TryScreen(TutorialTargetSpec spec,out Rect rect)
        {
            rect=default;
            if(spec.Anchor!=null)return TutorialAnchor.TryRect(spec.Anchor,out rect);
            if(spec.Pocket!=null)
            {
                var cam=deskCamera!=null?deskCamera:Camera.main;
                var b3=planningBoard!=null?planningBoard.Board3D:null;
                return cam!=null&&b3!=null&&planningBoard.IsOpen&&b3.PocketCorners(spec.Pocket,pocketCorners)&&TutorialAnchor.Project(cam,pocketCorners,out rect);
            }
            if(spec.Tile is Baskin.Pt t&&raid!=null&&raid.Board!=null&&raid.Board.Camera!=null)
            {
                var tr=raid.Board.transform;
                var b=new Bounds(tr.TransformPoint(RaidBoard3D.W(t.X,t.Y)),Vector3.zero);
                b.Encapsulate(tr.TransformPoint(RaidBoard3D.W(t.X-.45f,t.Y-.45f)));b.Encapsulate(tr.TransformPoint(RaidBoard3D.W(t.X+.45f,t.Y+.45f)));
                return TutorialAnchor.Project(raid.Board.Camera,b,out rect);
            }
            return false;
        }

        /// <summary>Açık iş emirlerinin girdileri tam ayrılmış mı (başlamış emir sayılır; <c>Simulation.BoardPlanCheck</c>'in emir satırı).</summary>
        static bool OrderReady(Simulation sim)
        {
            var orders=sim.Board.Orders;if(orders.All(o=>o.Started))return true;
            var recipes=sim.BoardRecipes;
            foreach(var o in orders)
            {
                if(o.Started)continue;
                var r=recipes.FirstOrDefault(x=>x.Id==o.RecipeId);if(r==null)return false;
                foreach(var i in r.Inputs)if(o.Reserves.Where(x=>x.Kind==i.Kind).Sum(x=>x.Quantity)!=i.Quantity)return false;
            }
            return true;
        }

        /// <summary>Kaydın yeni komutlarını tarar: aşçı ataması ve gelişim bir kez görülünce kalır.</summary>
        void ScanRecord(Simulation sim)
        {
            var r=sim?.Record;
            if(!ReferenceEquals(r,scannedRecord)){scannedRecord=r;scannedCommands=0;cookAssigned=developed=false;}
            if(r?.commands==null)return;
            for(;scannedCommands<r.commands.Count;scannedCommands++)
            {
                var x=r.commands[scannedCommands];
                if(x.kind=="board_assign"&&x.b=="cook")cookAssigned=true;
                else if(x.kind=="board_develop")developed=true;
            }
        }
        void Stop()
        {
            flow = null;planningFlow=null;firstTime.Drop();
            note.Hide();HidePointer();Bind(null);
        }

        void Ok()
        {
            // İLK KEZ notu rehber yokken de ANLADIM ile kapanır (Ö-K10)
            if(!Active)
            {
                if(firstTime.Current==null)return;
                closed=raid!=null&&raid.Executing;firstTime.Acknowledge();SaveFirstTime(game.Sim);HideFirstTime();return;
            }
            closed=raid!=null&&raid.Executing;
            if(planningFlow!=null)
            {
                if(firstTime.Current!=null){firstTime.Acknowledge();SaveProgress();Show();return;}
                planningFlow.Acknowledge();SaveProgress();if(planningFlow.Finished)Finish();else Show();return;
            }
            flow.Acknowledge();
            if (flow.Finished) Finish();
            else Show();
        }

        /// <summary>Rehberin masadaki notu ve baskındaki notu (baskın kapalıyken null); testler ve kare zinciri.</summary>
        public TutorialNoteView Note=>note;
        public RaidGuideNoteView RaidNote=>raidNote;

        /// <summary>Esc: not açıkken notlar kapanır (eğitim biter); masada başka kâğıt açık değilse çağrılır.</summary>
        public bool HandleEscape()
        {
            if(planningFlow!=null)return false;
            if (!Active || context.Blocked) return false;
            Skip();
            return true;
        }

        void Skip()
        {
            if (!Active) return;
            // Kartlı rehberde iki tıklama: ilki bağlantıyı "EMİN MİSİN? TEKRAR BAS" yapar, süresinde ikincisi rehberi bitirir
            if(planningFlow!=null&&!SkipArmed){skipArmedUntil=Time.unscaledTime+SkipConfirmSeconds;Show();return;}
            skipArmedUntil=-1f;
            if(planningFlow!=null){planningFlow.Skip();Finish();return;}
            flow.Skip();
            Finish();
        }

        void Finish()
        {
            if(planningFlow!=null)SaveProgress(true);
            else Done = true;
            firstTime.Drop();
            note.Hide();HidePointer();Bind(null);
        }

        void Update()
        {
            TourOpen=Active&&spotlight!=null&&spotlight.Visible;
            if (!Active) { UpdateFirstTime(); return; }
            if(planningFlow!=null){UpdatePlanning();return;}
            Read();
            if (!Waits(context.RaidLoaded) && flow.Update(context) && flow.Finished)
            {
                Finish();
                return;
            }

            if (context.Blocked) HideNotes();
            else Show();
            // Boşluk: bilgi adımında sonraki (baskında Boşluk makineleri hızlandırır)
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && !context.Blocked && !context.RaidLoaded && flow.Current.Info) Ok();
        }

        void Show()
        {
            bool light=!Active;
            // Rehber yokken not yalnız UpdateFirstTime açtıysa çizilir (dil değişimi engelliyken notu yeniden açmasın; inceleme, Ö7)
            if(light&&(firstTime.Current==null||!firstShown))return;
            if(closed){HideNotes();return;}
            // İLK KEZ notu (Ö7): tek eylemi ANLADIM (Ek 5 R06); rehber sürerken yalnız baskında, rehber yokken masada da
            if(firstTime.Current!=null&&(light||planningFlow!=null))
            {
                var e=firstTime.Current;var x=firstTime.Context;
                Write(new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.T("İLK KEZ"),Title=e.Title(x),Body=e.Body(x),ShowOk=true,Ok=Loc.T("ANLADIM")},light?firstInRaid:planningContext.RaidLoaded);return;
            }
            if(light)return;
            if(planningFlow!=null)
            {
                var p=planningFlow.Current;bool inRaid=planningContext.RaidLoaded;
                // Hedef adımlarından sonra baskında rehberin notu yok (UpdatePlanning ile aynı kural; ANLADIM'dan sonra bir kare bile görünmesin)
                if(inRaid&&planningFlow.Index>=PlanningTutorialFlow.GoalIndex){HideNotes();return;}
                // Öğretici baskın (Ö-K2): senaryo adımında başlık ve metin sıradaki hamlenin
                var script=PlanningTutorialFlow.ScriptNote(p,planningContext);
                // Rehber birkaç vardiya sürer: başlık hep "REHBER" (eski "İLK VARDİYA · REHBER" notta iki satıra kırılıp adım başlığına
                // değiyordu; ilk adımın başlığı zaten "İLK VARDİYAN"). Konu bölümü İLK KEZ notlarına geçti (Ö7).
                Write(new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.F("ADIM {0}/{1}",planningFlow.Index+1,PlanningTutorialFlow.Steps.Length),Title=script!=null?Loc.T(script.Value.Title):Loc.T(p.Title),Body=script!=null?Loc.T(script.Value.Body):PlanningTutorialFlow.BodyText(p,game.Sim),ShowOk=p.Info,Ok=p.Tour?Loc.T("ANLADIM"):Loc.T("SONRAKİ"),Skip=SkipArmed?Loc.T("EMİN MİSİN? TEKRAR BAS"):Loc.T("EĞİTİMİ BİTİR")},inRaid);return;
            }
            var step = flow.Current;
            string title = Loc.T(step.Title), body = TutorialFlow.BodyText(step, game != null ? game.Sim : null), counter = Loc.F("ADIM {0}/{1}", flow.Index + 1, TutorialFlow.Count);
            // Baskının notu her rehberde tasarımın sabit yazılarını taşır (PROMPT_rev6_ek5 §3.8)
            bool raidOpen = context.RaidLoaded;
            Write(new TutorialNoteData
            {
                Head = raidOpen ? Loc.T("REHBER") : Loc.T("ANALİST · NOT"), Step = counter,
                Title = title, Body = body,
                ShowOk = step.Info, Ok = raidOpen ? Loc.T("SONRAKİ") : Loc.T("sonraki"), Skip = raidOpen ? Loc.T("EĞİTİMİ BİTİR") : Loc.T("notları kapat"),
            }, raidOpen);
        }

        /// <summary>Rehberin ve İLK KEZ notunun beklediği durumlar: açılış belgesi, vardiya, geçiş, ayarlar, son rapor, kamera, dosyalama.</summary>
        bool BlockedNow(Simulation sim,bool raidLoaded)=>sim==null||sim.S.Ending!=null||game.StoryHold||briefing.Busy||shift.Playing||
            launcher!=null&&launcher.IsTransitioning||SettingsCabinet.Instance!=null&&SettingsCabinet.Instance.IsOpen||
            FinalReportView.Instance!=null&&FinalReportView.Instance.IsOpen||!raidLoaded&&rig!=null&&rig.InTransition||shiftClose!=null&&shiftClose.Filing;

        /// <summary>Rehberin eski dört İLK KEZ notunun baskın bayrakları (tahta yoksa hepsi kapalı).</summary>
        static void ReadFirstFlags(PlanningTutorialContext c,Baskin.BState state)
        {
            if(state==null){c.RaidDown=c.RaidWake=c.RaidHazard=c.RaidCarrier=false;return;}
            // Oyunda düşen (kenardan düşen değil)
            c.RaidDown=state.Units.Any(u=>Baskin.IsSpecialist(u)&&u.Dead&&!u.Overboard);
            c.RaidWake=state.Phase=="player"&&state.Spawns.Count>0;
            c.RaidHazard=state.Ev!=null;
            c.RaidCarrier=state.Carrier!=0;
        }

        /// <summary>Kapının sunumu (İLK KEZ notları): aday grubu, tezgâh, olay tutanağı ve sunucu ödülünün kâğıdı (kapıda ya da elde).</summary>
        void ReadDoor(FirstTimeContext x,Simulation sim)
        {
            var adm=sim?.Admission;
            x.GroupWaiting=adm!=null&&adm.Group.Count>0;
            x.AtCounter=rig!=null&&(rig.Current==SiginakPose.Admission||rig.Current==SiginakPose.AdmissionRead);
            x.EventAtDoor=shelterEvent!=null&&shelterEvent.AtDoor;
            x.EventInHand=shelterEvent!=null&&shelterEvent.View!=null&&shelterEvent.View.InHand;
            var reward=operation!=null?operation.ServerReward:null;
            x.RewardAtDoor=reward!=null&&reward.AtDoor;x.RewardInHand=reward!=null&&reward.InHand;
        }

        /// <summary>Masada İLK KEZ notu açılabilir mi: rapor, ekibin raporu, görev fişi ve vardiya raporu kapalı.</summary>
        bool DeskFree()=>!(operation!=null&&operation.ReportOpen)&&!(map!=null&&(map.SquadReportOpen||map.SlipOpen))&&!shift.ReportOpen;

        /// <summary>
        /// Rehber yokken (bitti, geçildi ya da rehbersiz harekât; Ö-K10) İLK KEZ notları: baskında oyuncunun evresinde, masada baskın açık
        /// değilken; bir oyuncu evresinde en çok bir not. Not ve işaretçi rehberinkilerdir; başka bir şey çizilmez.
        /// </summary>
        void UpdateFirstTime()
        {
            var sim=game!=null?game.Sim:null;
            if(sim?.Board==null){if(firstShown)HideFirstTime();return;}
            // Açılışta (komut yokken) geçilen rehber: kayıt diske inince "bitti" yazılır, devamda yeniden başlamaz
            if(planningFlow!=null&&!planningSaved)SaveProgress();
            bool raidLoaded=RaidLauncher.IsRaidLoaded;
            BindRaid(raidLoaded);
            var state=raidLoaded&&raid!=null?raid.State:null;
            bool over=state!=null&&(state.Phase=="won"||state.Phase=="lost")||raid?.Current?.Finished==true;
            firstInRaid=state!=null;
            var x=firstTime.Context;x.Sim=sim;x.Raid=state!=null&&!over?state:null;x.Legacy=firstLegacy;ReadFirstFlags(firstLegacy,x.Raid);ReadDoor(x,sim);
            // Baskın bitti ya da kapandı, masadan baskına geçildi: açık not görülmedi sayılır
            if(firstTime.Current!=null&&firstTime.Current.Raid!=(x.Raid!=null))firstTime.Drop();
            bool blocked=BlockedNow(sim,raidLoaded);
            if(!Waits(firstInRaid)&&!blocked&&!FirstTimeNotes.Muted)firstTime.Pick(legacy:true,fresh:true,desk:!raidLoaded&&DeskFree());
            if(firstTime.Dirty)SaveFirstTime(sim);
            if(blocked||firstTime.Current==null||closed){if(firstShown)HideFirstTime();return;}
            firstShown=true;Show();UpdatePointer();
            if(Keyboard.current?.spaceKey.wasPressedThisFrame==true&&!raidLoaded)Ok();
        }

        void HideFirstTime(){firstShown=false;HideNotes();HidePointer();}

        /// <summary>Görülenleri kayda bağlı dosyaya ekler; kayıt henüz diskte değilse (açılışta vazgeçilen yeni harekât) yazmaz.</summary>
        void SaveFirstTime(Simulation sim)
        {
            var rec=sim?.Record;if(rec==null)return;
            if(!OnDisk(sim))return;
            GuideStore.MarkSeen(rec,firstTime.Seen,done:true);firstTime.Saved();
        }

        /// <summary>Kayıt diskte mi: komutsuz gün 0'daki yeni harekât yazılmaz (<c>GameController.Save</c>); rehber dosyası ondan önce yazılmaz.</summary>
        static bool OnDisk(Simulation sim)=>sim?.Record!=null&&((sim.Record.commands?.Count??0)>0||sim.S.Day>0);

        /// <summary>Notun okuduğu durum: masa, açık belgeler, baskın tahtası ve sığınak.</summary>
        void Read()
        {
            var sim = game.Sim;
            var c = context;
            bool loaded = RaidLauncher.IsRaidLoaded;
            BindRaid(loaded);
            var settings = SettingsCabinet.Instance;
            var over = FinalReportView.Instance;
            c.Blocked = briefing.Busy || shift.Playing || launcher != null && launcher.IsTransitioning || settings != null && settings.IsOpen ||
                        over != null && over.IsOpen || sim == null || sim.S.Ending != null;
            c.SlipOpen = map != null && map.SlipOpen;
            c.RaidOrdered = sim?.S.Raid != null;
            c.RaidLoaded = loaded && raid != null && raid.State != null;
            var state = c.RaidLoaded ? raid.State : null;
            // Sonuç kartı (Finished) da bitiş sayılır.
            c.RaidOver = state != null && (state.Phase == "won" || state.Phase == "lost") || raid?.Current?.Finished == true;
            c.ReportOpen = operation != null && operation.ReportOpen;
            c.ShelterPose = rig != null && rig.Current == SiginakPose.Shelf;
            c.ShiftReportOpen = shift.ReportOpen;
            var workshop = sim?.Shelter?.Room(ShelterLogic.Workshop);
            c.WorkshopLevel = workshop?.Level ?? 0;
            c.WorkshopWorkers = workshop?.Workers ?? 0;
            c.Day = sim?.S.Day ?? 0;
            c.Raids = sim?.S.RaidLog.Count ?? 0;
        }
    }
}
