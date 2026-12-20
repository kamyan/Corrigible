using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Rehberli ilk vardiyalar: yeni harekâtta (eğitim daha önce bitmediyse) analistin notunu gösterir ve
    /// <see cref="TutorialFlow"/>'u masa, baskın tahtası, raporlar ve sığınağın hâliyle ilerletir. Simülasyonu yalnız okur.
    /// Odanın kökünün dışında durur: baskın sahnesi yüklüyken de çalışır. Bitirilen ya da atlanan eğitim bir daha açılmaz
    /// (PlayerPrefs; editörde Corrigible › Eğitim › Eğitimi sıfırla). Kayıttan devam eden oyuna eğitim dayatılmaz; yalnız kartlı
    /// rehberle başlamış aynı harekât (aynı tohum, adım PlayerPrefs'te) rehberi kaldığı adımdan sürdürür (<c>Resume</c>).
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
        public const string PlanningStepIdKey="Corrigible.PlanningTutorialStepId";
        public const string FirstNotesKey="Corrigible.PlanningTutorialFirstNotes";
        /// <summary>Gösterilmekte olan "ilk kez" notu (yoksa null) ve görülenler (PlayerPrefs; kayda yazılmaz).</summary>
        PlanningTutorialStep firstNote;
        readonly System.Collections.Generic.HashSet<string> firstSeen=new System.Collections.Generic.HashSet<string>();
        /// <summary>Rehberin ilk baskını bitene dek vardiya şalteri mühürlüdür (2026-11-24: ilk baskın atlanmasın); EĞİTİMİ BİTİR açar.</summary>
        public bool SealsShift=>planningFlow!=null&&!planningFlow.Finished&&(game.Sim?.S.RaidLog.Count??1)==0&&planningFlow.Index<PlanningTutorialFlow.IndexOf("rest");
        /// <summary>Gösterilen "ilk kez" notunun kimliği (testler).</summary>
        public string FirstNoteId=>firstNote?.Id;
        public TutorialPointerView Pointer=>pointer;
        public const string PlanningDoneKey="Corrigible.PlanningTutorialDone";
        public const string PlanningSeedKey="Corrigible.PlanningTutorialSeed";
        public const string PlanningStepKey="Corrigible.PlanningTutorialStep";
        PlanningTutorialFlow planningFlow;
        PlanningTutorialContext planningContext=new PlanningTutorialContext();
        bool loaded,planningSaved;
        // Kayıt yalnız büyür (komut silinmez): yeni komutlar bir kez taranır; her karede bütün kaydı taramaz.
        GameRecord scannedRecord;int scannedCommands;bool cookAssigned,eventDecided;
        public static bool PlanningDone{get=>PlayerPrefs.GetInt(PlanningDoneKey,0)==1;set{PlayerPrefs.SetInt(PlanningDoneKey,value?1:0);PlayerPrefs.Save();}}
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
        }

        /// <summary>
        /// Baskın sahnesi açıkken onun notuna bağlanır; baskın kapanınca, rehber bitince ve bu bileşen kapanınca (null) bırakır: abonelik ve açık
        /// not kalmaz. Baskının her yayımında not yeniden yerleşir: kişi kartı açıldığı karede sağa geçer, emrin onayı açıldığı
        /// karede gizlenir.
        /// </summary>
        void Bind(RaidDataSource next)
        {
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
            if (planningFlow != null) UpdatePointer();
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
            aside = inRaid && NoteHidden(raid.Current, firstNote != null);
            if (!inRaid) { if (raidNote != null) raidNote.Hide(); note.Show(d); return; }
            note.Hide();
            if (aside) raidNote.Hide(); else raidNote.Show(d, NoteOnRight(raid.Current, firstNote != null));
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
            loaded=false;planningSaved=false;
            if(game.Sim?.Board!=null)
            {
                flow=null;planningContext=new PlanningTutorialContext();planningFlow=PlanningDone?null:new PlanningTutorialFlow();
                firstNote=null;firstSeen.Clear();if(planningFlow!=null){PlayerPrefs.DeleteKey(FirstNotesKey);PlayerPrefs.DeleteKey(PlanningStepIdKey);}
                HideNotes();HidePointer();return;
            }
            planningFlow=null;
            flow = Done ? null : new TutorialFlow();
            if (flow == null) HideNotes();
        }

        void Resume()
        {
            loaded=true;flow=null;planningFlow=null;HideNotes();
            // Eski oyuncuya eğitim dayatılmaz; yalnız bu rehberle başlayan aynı harekât devam eder.
            var sim=game.Sim;
            if(sim?.Board==null||PlanningDone||!PlayerPrefs.HasKey(PlanningStepKey)||PlayerPrefs.GetString(PlanningSeedKey)!=sim.S.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture))return;
            // Adım kimlikle saklanır (adım eklenince dizin kayar); eski kayıtta yalnız dizin vardır. Ek 5 (Ek5-S30): akıştan çıkan çok odalı
            // adımın kimliği hedef adımına düşer (PlanningTutorialFlow.ResumeIndex)
            string stepId=PlayerPrefs.HasKey(PlanningStepIdKey)?PlayerPrefs.GetString(PlanningStepIdKey):null;
            planningContext=new PlanningTutorialContext();planningFlow=new PlanningTutorialFlow(PlanningTutorialFlow.ResumeIndex(stepId,PlayerPrefs.GetInt(PlanningStepKey)));planningSaved=true;
            firstNote=null;firstSeen.Clear();
            foreach(var id in PlayerPrefs.GetString(FirstNotesKey,"").Split(','))if(id.Length>0)firstSeen.Add(id);
        }
        void SaveProgress()
        {
            if(planningFlow==null)return;
            planningSaved=true;
            PlayerPrefs.SetString(PlanningSeedKey,game.Sim.S.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.SetInt(PlanningStepKey,planningFlow.Index);
            if(planningFlow.Current!=null)PlayerPrefs.SetString(PlanningStepIdKey,planningFlow.Current.Id);
            PlayerPrefs.SetString(FirstNotesKey,string.Join(",",firstSeen));PlayerPrefs.Save();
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
            c.Blocked=sim==null||sim.S.Ending!=null||game.StoryHold||briefing.Busy||shift.Playing||
                launcher!=null&&launcher.IsTransitioning||SettingsCabinet.Instance!=null&&SettingsCabinet.Instance.IsOpen||
                FinalReportView.Instance!=null&&FinalReportView.Instance.IsOpen||!raidLoaded&&rig!=null&&rig.InTransition||shiftClose!=null&&shiftClose.Filing;
            c.BoardOpen=planningBoard!=null&&planningBoard.IsOpen;
            c.PersonSelected|=planningBoard!=null&&planningBoard.SelectedPersonId!=null;
            ScanRecord(sim);
            c.AssignedCook=cookAssigned;
            c.SlipOpen=map!=null&&map.SlipOpen;c.RaidOrdered=sim?.S.Raid!=null;c.RaidLoaded=raidLoaded&&raid?.State!=null;
            var state=c.RaidLoaded?raid.State:null;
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
                bool last=state.Phase=="player"&&state.Turn>=state.MaxTurns&&state.MaxTurns>1;
                // Ek 5: tek oda hedef odasıdır (saldırı ve savunma); giriş ve ara odanın yumuşak son turu kalktı (Ek5-B6b)
                c.RaidLastTurnHard=last&&(state.Escape||state.Room!=null);
                // Oyunda düşen (süre dolunca geride kalan ve kenardan düşen değil)
                c.RaidDown=state.Units.Any(u=>Baskin.IsSpecialist(u)&&u.Dead&&!u.Left&&!u.Overboard);
                c.RaidWake=state.Phase=="player"&&state.Spawns.Count>0;
                c.RaidHazard=state.Ev!=null;
                c.RaidCarrier=state.Carrier!=0;
            }
            else{c.RaidLastTurnHard=c.RaidDown=c.RaidWake=c.RaidHazard=c.RaidCarrier=false;if(!c.RaidOrdered)c.RaidProgress=0;}
            c.SquadOpen=map!=null&&map.SquadReportOpen;
            c.ReportOpen=operation!=null&&operation.ReportOpen;c.Printed=sim?.Board?.Printed==true;
            c.Raids=sim?.S.RaidLog.Count??0;c.Day=sim?.S.Day??0;
            // KOS aşama 8: aday grubu ve olay tutanağı (yalnız okunur; "bir kez yeter" bilgisi kayıttan türetilir, devamda da doğru)
            var adm=sim?.Admission;
            c.GroupWaiting=adm!=null&&adm.Group.Count>0;
            c.GroupDone=adm==null||adm.Passed.Count>0||adm.Files.Any(f=>!f.Founder);
            c.AtCounter=rig!=null&&(rig.Current==SiginakPose.Admission||rig.Current==SiginakPose.AdmissionRead);
            c.EventOpen=sim?.Board!=null&&sim.PendingShelterEvent!=null;
            c.EventInHand=shelterEvent!=null&&shelterEvent.View!=null&&shelterEvent.View.InHand;
            c.EventDone=sim?.ShelterEvents==null||!sim.B.shelterEventsEnabled||eventDecided;
            if(!c.Blocked&&!planningSaved)SaveProgress();
            if(!Waits(c.RaidLoaded))
            {
                if(planningFlow.Update(c))SaveProgress();
                if(planningFlow.Finished){Finish();return;}
                // Baskın bitti ya da kapandı: açık "ilk kez" notu masaya taşınmaz (görülmedi sayılır)
                if(firstNote!=null&&(!c.RaidLoaded||c.RaidOver))firstNote=null;
                // "İlk kez" notu: rehber sürerken baskında bir durum ilk kez görülünce (bir kez; ANLADIM kapatır)
                if(firstNote==null&&planningFlow.FirstNotesOpen&&!c.Blocked&&c.RaidLoaded&&!c.RaidOver&&state.Phase=="player")
                    firstNote=PlanningTutorialFlow.FirstNotes.FirstOrDefault(n=>!firstSeen.Contains(n.Id)&&n.Topic(c));
            }
            // Konu bölümünde baskın tahtasında not gizlenir (bekleme ve kapı/olay adımları masanındır).
            if(c.Blocked||planningFlow.Index>=PlanningTutorialFlow.GoalIndex&&c.RaidLoaded){HideNotes();HidePointer();}else{Show();UpdatePointer();}
            if(Keyboard.current?.spaceKey.wasPressedThisFrame==true&&!c.Blocked&&!c.RaidLoaded&&(planningFlow.Current.Info||firstNote!=null))Ok();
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
            var c=planningContext;
            // Masada köşe kollu çerçeve (Ek 4 · E2 6c), baskında tahtanın rehber sekmesinin ailesi (Ek5-E8a)
            pointer.SetRaid(c.RaidLoaded);
            // Ek5-E5b: oyunun evresi (State.Phase) canlandırma bitmeden oyuncuya döner; not yerinde kalır, işaret sıra dönünce yeniden gelir
            if(c.RaidLoaded&&raid.Executing){HidePointer();return;}
            var spec=firstNote!=null?null:TutorialTargets.For(planningFlow.Current,c,c.RaidLoaded?raid?.State:null,c.RaidLoaded?raid?.SelectedUnit:null);
            if(spec==null||!TryScreen(spec,out var rect)){HidePointer();note.SetLeft(false);return;}
            if(spec.Tile is Baskin.Pt tile)
            {
                pointer.Hide();raid.Board.SetGuideTile((tile.X,tile.Y),spec.Label);return;
            }
            // Emrin onayı açıkken çerçeve panelin EMRİ İLET'indedir; sekmesi panelin satırlarını örterdi, düğme de adını kendisi yazar (Ek5-E10)
            ClearBoardGuide();pointer.Point(rect,c.RaidLoaded&&raid.Current.EndConfirm?null:spec.Label);
            // Baskının notu alt köşelerde: ne tahtanın karelerine ne HUD'un işaretlenen parçalarına değer (yeri NoteOnRight)
            if(c.RaidLoaded)return;
            // Hedef masadaki notun altında kalmasın: çakışırsa not sol köşeye kaçar (hedef sola gelirse geri döner)
            var paper=note.ScreenRect;
            if(paper.Overlaps(rect))note.SetLeft(rect.center.x>Screen.width*.5f);
        }

        /// <summary>İşaretçiyi ve tahtanın rehber karesini (sekmesiyle) kaldırır.</summary>
        void HidePointer(){pointer?.Hide();ClearBoardGuide();}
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

        /// <summary>Kaydın yeni komutlarını tarar: aşçı ataması ve olay kararı bir kez görülünce kalır.</summary>
        void ScanRecord(Simulation sim)
        {
            var r=sim?.Record;
            if(!ReferenceEquals(r,scannedRecord)){scannedRecord=r;scannedCommands=0;cookAssigned=eventDecided=false;}
            if(r?.commands==null)return;
            for(;scannedCommands<r.commands.Count;scannedCommands++)
            {
                var x=r.commands[scannedCommands];
                if(x.kind=="board_assign"&&x.b=="cook")cookAssigned=true;
                else if(x.kind=="event_decide")eventDecided=true;
            }
        }
        void Stop()
        {
            flow = null;planningFlow=null;firstNote=null;
            note.Hide();HidePointer();Bind(null);
        }

        void Ok()
        {
            if (!Active) return;
            closed=raid!=null&&raid.Executing;
            if(planningFlow!=null)
            {
                if(firstNote!=null){firstSeen.Add(firstNote.Id);firstNote=null;SaveProgress();Show();return;}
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
            if(planningFlow!=null){planningFlow.Skip();Finish();return;}
            flow.Skip();
            Finish();
        }

        void Finish()
        {
            if(planningFlow!=null){PlanningDone=true;PlayerPrefs.DeleteKey(PlanningSeedKey);PlayerPrefs.DeleteKey(PlanningStepKey);PlayerPrefs.DeleteKey(PlanningStepIdKey);PlayerPrefs.DeleteKey(FirstNotesKey);PlayerPrefs.Save();}
            else Done = true;
            firstNote=null;
            note.Hide();HidePointer();Bind(null);
        }

        void Update()
        {
            if (!Active) return;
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
            if (!Active) return;
            if(closed){HideNotes();return;}
            if(planningFlow!=null)
            {
                var p=planningFlow.Current;bool inRaid=planningContext.RaidLoaded;
                // "İlk kez" notu yalnız baskında açılır; tek eylemi ANLADIM (Ek 5 R06)
                if(firstNote!=null)
                {
                    Write(new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.T("İLK KEZ"),Title=PlanningTutorialFlow.TitleText(firstNote),Body=Loc.T(firstNote.Body),ShowOk=true,Ok=Loc.T("ANLADIM")},inRaid);return;
                }
                // Rehber birkaç vardiya sürer: başlık hep "REHBER" (eski "İLK VARDİYA · REHBER" notta iki satıra kırılıp adım başlığına
                // değiyordu; ilk adımın başlığı zaten "İLK VARDİYAN"). Konu bölümünde sayaç adım numarası yerine "REHBER · KONU".
                Write(new TutorialNoteData{Head=Loc.T("REHBER"),Step=planningFlow.InTopics?Loc.T("REHBER · KONU"):Loc.F("ADIM {0}/{1}",planningFlow.Index+1,PlanningTutorialFlow.Steps.Length),Title=Loc.T(p.Title),Body=PlanningTutorialFlow.BodyText(p,game.Sim),ShowOk=p.Info,Ok=Loc.T("SONRAKİ"),Skip=Loc.T("EĞİTİMİ BİTİR")},inRaid);return;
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
