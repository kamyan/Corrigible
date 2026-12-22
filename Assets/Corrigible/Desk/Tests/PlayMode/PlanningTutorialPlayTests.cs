using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using K=Corrigible.Desk.Tests.AdmissionPlayKit;
namespace Corrigible.Desk.Tests
{
    public sealed class PlanningTutorialPlayTests
    {
        static T F<T>(Object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
        SiginakTutorial Tutor=>Object.FindFirstObjectByType<SiginakTutorial>();
        TutorialNoteView Note=>Tutor.GetComponentInChildren<TutorialNoteView>(true);
        /// <summary>Baskının notu (Ek5-E8b): düğmesi, yazısı, 1920 × 1080'deki kutusu (sol üstten, y aşağı).</summary>
        RaidGuideNoteView RaidNote=>Tutor.RaidNote;
        bool RaidNoteOpen=>RaidNote!=null&&RaidNote.gameObject.activeInHierarchy;
        IEnumerator RaidOk(){Assert.IsTrue(F<Button>(RaidNote,"ok").gameObject.activeInHierarchy,"notun eylemi açık (adım "+Tutor.CurrentStepId+")");F<Button>(RaidNote,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);}
        /// <summary>
        /// Öğretici olmayan ilk baskın (Ö-K1: eğitim odası yalnız rehberli harekâtın ilk baskınının ilk denemesinde): kanadın deneme sayısı 1'e
        /// çekilir, emir ikinci deneme olur ve kanadın üretilmiş odası açılır. Rehberin genel baskın adımları (raidSelect … raidEscape; ilk
        /// baskın ikmal görevi değilse rehberli harekâtta da çıkarlar) bunda sınanır.
        /// </summary>
        internal static LiberationSectorState PlainFirstRaid(Simulation sim)
        {
            var sector=sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);sector.Attempts=System.Math.Max(sector.Attempts,1);return sector;
        }
        /// <summary>Tahtanın karesine gerçek fare tıklaması; kare arayüzün altındaysa tahtanın kendi tıklaması (aynı işleyici).</summary>
        static IEnumerator ClickTile(LiveRaidDataSource raid,int x,int y)
        {
            var at=(Vector2)raid.Board.Camera.WorldToScreenPoint(Corrigible.Game.Raid.RaidBoard3D.W(x,y));
            if(BoardPlayKit.RaycastAll(at).Any(h=>h.module is GraphicRaycaster)){raid.Board.Click(x,y);yield return null;}
            else yield return BoardPlayKit.LeftClick(at);
        }
        static Rect OnScreen(Component c){var p=new Vector3[4];((RectTransform)c.transform).GetWorldCorners(p);return Rect.MinMaxRect(p[0].x,p[0].y,p[2].x,p[2].y);}
        /// <summary>Not kişi kartına, inceleme kartına, düğmelere, TUR paneline, işaretlenen hedefe ve tahtanın sekmesine değmez; masanın notu gizli.</summary>
        void AssertRaidNoteClear(LiveRaidDataSource raid,string at)
        {
            Assert.IsTrue(RaidNoteOpen,at+": baskının notu açık");Assert.Less(F<CanvasGroup>(Note,"group").alpha,.01f,at+": masanın notu gizli");var note=OnScreen(RaidNote);var hud=raid.Hud;
            foreach(var n in new[]{"personCard","inspectCard","command","turnPanel","topButtons"}){var other=F<Component>(hud,n);if(other.gameObject.activeInHierarchy)foreach(var g in other.GetComponentsInChildren<Graphic>(false))Assert.IsFalse(OnScreen(g).Overlaps(note),at+": "+n+" / "+g.name);}
            if(Tutor.Pointer.Visible)Assert.IsFalse(Tutor.Pointer.Target.Overlaps(note),at+": işaretlenen hedef");if(raid.Board.GuideTabBounds is Rect tab)Assert.IsFalse(tab.Overlaps(note),at+": tahtanın sekmesi");
        }
        [UnitySetUp] public IEnumerator Setup(){UnityEditor.SessionState.EraseBool(FirstTimeNotes.OnKey);yield return BoardPlayKit.LoadDesk(tutorial:true);yield return BoardPlayKit.Frames(3);}
        /// <summary>Ö-K8: sığınak turu (ilk durak "counters" açıkken) ANLADIM ile sonuna dek geçilir.</summary>
        IEnumerator PassTour()
        {
            foreach(var id in PlanningTutorialFlow.TourIds){yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId==id,3,"tur durağı "+id);F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);}
        }
        /// <summary>
        /// Ö-K8 (21 Aralık 2026): sığınak turu. Her durakta ekran kararır, yalnız durağın bölümü (işaretçinin çerçevesi) aydınlık kalır; masa ve
        /// kamera kilitlidir (kamera K1'de, duraklar arasında kıpırdamaz), karartmanın dışındaki tıklamayı rehberin tuvali yutar, notun eylemi
        /// ANLADIM'dır. Tur bitince karartma kalkar, masa açılır, pano adımı SIĞINAK tuşunu gösterir. Rehber komut yazmaz.
        /// </summary>
        [UnityTest] public IEnumerator Tour_DimsAllButTheStop_LocksTheDesk_AndKeepsTheCamera()
        {
            Assert.AreEqual("intro",Tutor.CurrentStepId);var before=BoardPlayKit.Snapshot();
            var rig=Object.FindFirstObjectByType<SiginakCameraRig>();var desk=Object.FindFirstObjectByType<CommandPostDesk>();var sp=Tutor.Spotlight;
            Assert.IsNotNull(sp,"karartma bağlı");Assert.IsFalse(sp.Visible,"girişte karartma yok");Assert.IsFalse(SiginakTutorial.TourOpen);
            Assert.AreEqual(0,sp.transform.GetSiblingIndex(),"karartma notun ve işaretçinin altında");
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);
            var camPos=rig.transform.position;var camRot=rig.transform.rotation;var hits=new System.Collections.Generic.List<RaycastResult>();
            foreach(var id in PlanningTutorialFlow.TourIds)
            {
                yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId==id&&sp.Visible&&sp.Alpha>.99f&&Tutor.Pointer.Visible,3,id+": karartma ve çerçeve");
                Assert.AreEqual(SiginakPose.Desk,rig.Current,id+": K1");
                Assert.Less(Vector3.Distance(camPos,rig.transform.position),.001f,id+": kamera kıpırdamaz");Assert.Less(Quaternion.Angle(camRot,rig.transform.rotation),.05f,id+": kamera dönmez");
                Assert.AreEqual(Tutor.Pointer.Target,sp.Hole,id+": aydınlık alan işaretçinin çerçevesi");Assert.IsTrue(TutorialAnchor.OnScreen(sp.Hole),id+": ekranda");
                Assert.IsTrue(SiginakTutorial.TourOpen&&desk.InteractionBlocked,id+": masa kilitli");
                Assert.AreEqual(Loc.T("ANLADIM"),F<TMP_Text>(Note,"okLabel").text,id);
                var outside=new Vector2(sp.Hole.xMax+40<Screen.width?sp.Hole.xMax+40:sp.Hole.xMin-40,Mathf.Clamp(sp.Hole.center.y,10,Screen.height-10));
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=outside},hits);
                Assert.IsTrue(hits.Count>0&&hits[0].gameObject.transform.IsChildOf(Tutor.transform),id+": karartmanın dışındaki tıklamayı rehber yutar ("+(hits.Count>0?hits[0].gameObject.name:"yok")+")");
                F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);
            }
            Assert.AreEqual("board",Tutor.CurrentStepId);yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(sp.Visible,"tur bitti: karartma kalkar");Assert.IsFalse(SiginakTutorial.TourOpen);Assert.IsFalse(desk.InteractionBlocked,"masa açılır");
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("BURAYA BAS"),3,"SIĞINAK tuşu işaretlenmeli");
            Assert.AreEqual(before,BoardPlayKit.Snapshot(),"rehber komut yazmaz");
        }
        [UnityTearDown] public IEnumerator Teardown(){UnityEditor.SessionState.EraseBool(FirstTimeNotes.OnKey);yield return BoardPlayKit.TearDown();}
        [UnityTest] public IEnumerator Guide_SeesARealCardDrop_AndDoesNotWriteItsOwnCommands()
        {
            Assert.IsTrue(Tutor.Active);Assert.AreEqual("intro",Tutor.CurrentStepId);var before=BoardPlayKit.Snapshot();
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("counters",Tutor.CurrentStepId);
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer!=null&&Tutor.Pointer.Visible,3,"sayaçlar adımında işaretçi görünmeli");
            yield return PassTour();Assert.AreEqual("board",Tutor.CurrentStepId);Assert.AreEqual(before,BoardPlayKit.Snapshot());
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("BURAYA BAS"),3,"SIĞINAK tuşu işaretlenmeli");
            Assert.IsTrue(Screen.safeArea.Overlaps(Tutor.Pointer.Target),"işaretçi ekranda");
            BoardPlayKit.Presenter.Show();yield return BoardPlayKit.WaitSeconds(.8f);Assert.AreEqual("person",Tutor.CurrentStepId);
            var board=BoardPlayKit.Board;var card=board.Deck.Top;Assert.IsNotNull(card);
            yield return BoardPlayKit.Drag(card.gameObject,BoardPlayKit.BoardWorld(BoardLayout.CardCentre("cook")),12);
            yield return BoardPlayKit.WaitSeconds(.5f);
            Assert.AreEqual("gear",Tutor.CurrentStepId);Assert.AreEqual("board_assign",BoardPlayKit.Sim.Record.commands.Last().kind);Assert.AreEqual("cook",BoardPlayKit.Sim.Record.commands.Last().b);
            before=BoardPlayKit.Snapshot();F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("develop",Tutor.CurrentStepId);Assert.AreEqual(before,BoardPlayKit.Snapshot());
            // Öğretici (Ö-K3): boştaki bir kişi gerçek sürüklemeyle HAREKET +1 yuvasına; rehber kaydı okur, kendisi komut yazmaz
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("SÜRÜKLE: HAREKET +1"),3,"HAREKET +1 yuvası işaretlenmeli");
            var dev=board.Deck.Top;Assert.IsNotNull(dev,"boşta destesi");
            yield return BoardPlayKit.Drag(dev.gameObject,BoardPlayKit.BoardWorld(BoardLayout.CardCentre(PlanningBoardData.DevelopMove)),12);
            yield return BoardPlayKit.WaitSeconds(.5f);
            Assert.AreEqual("board_develop",BoardPlayKit.Sim.Record.commands.Last().kind);Assert.AreEqual("recipe",Tutor.CurrentStepId);
            // Tarif defteri: kapalı deftere gerçek tık (not defterin önünü örtmez)
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("AÇ"),3,"tarif defteri işaretlenmeli");
            var book=BoardPlayKit.Board.Book;var bookCol=book.ClosedHit;var bookAt=BoardPlayKit.ScreenOfWorld(bookCol.transform.TransformPoint(bookCol.center));
            Assert.IsTrue(Tutor.Pointer.Target.Contains(bookAt),"çerçeve defterin üstünde");
            var bookHit=BoardPlayKit.FirstHit(bookAt);Assert.AreSame(bookCol.gameObject,bookHit.gameObject,"defterin önü örtülmez; ışın "+BoardPlayKit.DescribeHits(bookAt));
            Assert.IsTrue(BoardPlayKit.ClickHit(bookHit));
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId=="queue",3,"defter açılınca iş emri adımı");
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("SÜRÜKLE: ZIRH PLAKASI"),3,"İŞ EMRİ formu işaretlenmeli");
            // Emir ve girdiler panonun komut yolundan (sürükleme yolu ProductionPlayTests'te); defter emirden sonra kapanır
            var game=BoardPlayKit.Game;
            Assert.IsTrue(game.ExecuteBoardCommand(s=>s.QueueProduction("armor")).Ok);book.Close(false);yield return BoardPlayKit.Frames(2);Assert.AreEqual("reserve",Tutor.CurrentStepId);
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("BIRAK: HAMMADDE"),3,"İŞ EMRİ formu işaretlenmeli");
            StringAssert.Contains(PlanningTutorialFlow.OrderInputs(BoardPlayKit.Sim),F<TMP_Text>(Note,"body").text,"notta zırhın girdileri");
            Assert.IsTrue(game.ExecuteBoardCommand(s=>s.ReserveProductionMaterial("metal",s.B.boardArmorMetal)).Ok);yield return BoardPlayKit.Frames(2);Assert.AreEqual("reserve",Tutor.CurrentStepId,"girdi eksik");
            Assert.IsTrue(game.ExecuteBoardCommand(s=>s.ReserveProductionMaterial("kumas",s.B.boardArmorCloth)).Ok);yield return BoardPlayKit.Frames(2);
            Assert.IsNull(BoardPlayKit.Sim.BoardPlanCheck(),"plan uygun");Assert.AreEqual("intel",Tutor.CurrentStepId);
            before=BoardPlayKit.Snapshot();
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("back",Tutor.CurrentStepId);Assert.AreEqual(before,BoardPlayKit.Snapshot());
            // Panodan dönüş sürerken baskın açılırsa oda kamerası kilitlenir; rehber onu beklememeli.
            BoardPlayKit.Presenter.Close();
            var next=PlainFirstRaid(BoardPlayKit.Sim);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(next.Id).Ok);Assert.IsFalse(BoardPlayKit.Sim.S.Raid.Params.Tutorial,"ikinci deneme: kanadın odası");
            yield return BoardPlayKit.WaitFor(()=>Object.FindFirstObjectByType<LiveRaidDataSource>()?.State!=null,8,"baskın sahnesi yüklenmedi");
            yield return BoardPlayKit.WaitSeconds(.4f);Assert.AreEqual("raidBoard",Tutor.CurrentStepId);
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();Assert.AreSame(raid.Hud.GuideNote,RaidNote,"baskında notu baskının HUD'u gösterir");
            // Ek5-S85 (b): bölge olayı ve uyanma kareleri ilk turdan tahtada, ama "ilk kez" notları tahta notu onaylanana dek bekler
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible,3,"baskında tur paneli işaretlenmeli");Assert.IsNull(Tutor.FirstNoteId,"önce tahta notu");
            Assert.AreEqual(Loc.F("ADIM {0}/{1}",PlanningTutorialFlow.IndexOf("raidBoard")+1,PlanningTutorialFlow.Steps.Length),F<TMP_Text>(RaidNote,"step").text);AssertRaidNoteClear(raid,"raidBoard");
            Assert.Less(OnScreen(RaidNote).center.x,Screen.width*.5f,"sol alt boş: not solda");
            // Ek 5 (Ek5-D6, R01): niyet adımını baskın tahtası gösterir (rehber karesi ve ÜSTÜNE GEL sekmesi), masanın işaretçisi gizli;
            // HUD'u gösteren adımda işaretçi döner, sekme kalkar. Hiçbiri komut yazmaz
            var tab=raid.Board;Assert.IsNull(tab.GuideTabBounds,"raidBoard adımında sekme yok");
            var commands=BoardPlayKit.Snapshot();
            yield return RaidOk();Assert.AreEqual("raidIntent",Tutor.CurrentStepId);
            // Sıra ilk kez notlarında: sağ altta, tek eylemleri ANLADIM; adım ilerlemez, sekme görünmez
            var opened=new System.Collections.Generic.List<string>();float until;
            while(Tutor.FirstNoteId!=null&&opened.Count<PlanningTutorialFlow.FirstNotes.Length)
            {
                opened.Add(Tutor.FirstNoteId);Assert.AreEqual(Loc.T("İLK KEZ"),F<TMP_Text>(RaidNote,"step").text);Assert.AreEqual(Loc.T("ANLADIM"),F<TMP_Text>(RaidNote,"okLabel").text);Assert.IsFalse(F<Button>(RaidNote,"skip").gameObject.activeSelf,"yalnız ANLADIM");
                AssertRaidNoteClear(raid,Tutor.FirstNoteId);Assert.Greater(OnScreen(RaidNote).center.x,Screen.width*.5f,"ilk kez notu sağda");Assert.IsNull(tab.GuideTabBounds);yield return RaidOk();
            }
            Debug.Log("[PlanningTutorialPlayTests] tahta notundan sonra açılan ilk kez notları: "+string.Join(", ",opened));
            CollectionAssert.Contains(opened,"firstHazard","bölge olayı ilk turdan tahtada");Assert.AreEqual("raidIntent",Tutor.CurrentStepId,"ilk kez notları adımı ilerletmez");
            yield return BoardPlayKit.WaitFor(()=>tab.GuideTabBounds!=null&&!Tutor.Pointer.Visible,3,"niyet adımında tahtanın sekmesi görünmeli, masanın işaretçisi gizlenmeli");
            var machine=TutorialTargets.IntentTile(raid.State).Value;var shown=tab.VisibleLabels.Single(l=>l.name=="Guide tab");
            Assert.AreEqual((machine.X,machine.Y),(shown.x,shown.y),"sekme ilk oynayacak makinede");
            Assert.AreEqual(Loc.T("ÜSTÜNE GEL"),shown.label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text);
            Assert.AreEqual(1,tab.DesignLayer.Shown.Count(s=>s.kind==Corrigible.Game.Raid.RaidDesignMarkLayer.Kind.Guide&&s.x==machine.X&&s.y==machine.Y),"rehber karesi");
            yield return BoardPlayKit.WaitSeconds(.4f);
            AssertRaidNoteClear(raid,"raidIntent");
            yield return RaidOk();Assert.AreEqual("raidSelect",Tutor.CurrentStepId);
            // Ek5-E5b: kimse seçili değilken kişi kartı kapalı; SEÇ sekmesi ilk kişinin piyonunun karesinde, masanın işaretçisi gizli
            var pick=TutorialTargets.PickTile(raid.State).Value;Assert.IsNull(raid.Current.UnitCard,"kimse seçili değil");
            yield return BoardPlayKit.WaitFor(()=>!Tutor.Pointer.Visible&&tab.VisibleLabels.Any(l=>l.name=="Guide tab"&&l.x==pick.X&&l.y==pick.Y),3,"seçim adımında sekme piyonun karesinde");
            Assert.AreEqual(Loc.T("SEÇ"),tab.VisibleLabels.Single(l=>l.name=="Guide tab").label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text);
            yield return BoardPlayKit.WaitSeconds(.4f);AssertRaidNoteClear(raid,"raidSelect");Assert.Less(OnScreen(RaidNote).center.x,Screen.width*.5f);
            // Kişi seçilince yürüme adımı: aynı sekme yürünecek karede, YÜRÜ yazısıyla. Tab kimse seçili değilken ilk kişiyi seçer
            yield return FacilityPlayKit.Settle(raid,"rehber");var mover=raid.State.Units.First(u=>Baskin.IsSpecialist(u)&&Baskin.CanMove(raid.State,u));
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.Tab);Assert.AreSame(mover,raid.SelectedUnit,"Tab ilk kişiyi seçer");
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId=="raidMove"&&tab.GuideTabBounds!=null&&!Tutor.Pointer.Visible,3,"yürüme adımında tahtanın sekmesi (adım "+Tutor.CurrentStepId+")");
            var step=TutorialTargets.MoveHint(raid.State,mover).Value;shown=tab.VisibleLabels.Single(l=>l.name=="Guide tab");
            Assert.AreEqual((step.X,step.Y),(shown.x,shown.y));Assert.AreEqual(Loc.T("YÜRÜ"),shown.label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text);
            // Ek5-V207: kişi kartı sol alttayken not sağda; seçim bırakıldığı karede sola döner, kişi seçildiği karede yeniden sağa geçer
            AssertRaidNoteClear(raid,"raidMove");Assert.Greater(OnScreen(RaidNote).center.x,Screen.width*.5f,"kişi kartı açık: not sağda");
            raid.ClearSelection();Assert.Less(OnScreen(RaidNote).center.x,Screen.width*.5f,"seçim bırakıldı: not aynı karede solda");
            raid.Select('1');Assert.Greater(OnScreen(RaidNote).center.x,Screen.width*.5f,"kişi seçildi: not aynı karede sağda");
            // Seçim bırakılınca yürüme adımı yeniden SEÇ der, Tab yeniden seçer
            raid.ClearSelection();yield return BoardPlayKit.WaitFor(()=>tab.VisibleLabels.Any(l=>l.name=="Guide tab"&&l.x==pick.X&&l.y==pick.Y)&&!Tutor.Pointer.Visible,3,"kimse seçili değilken yürüme adımı piyonu gösterir");
            Assert.AreEqual("raidMove",Tutor.CurrentStepId);Assert.AreEqual(Loc.T("SEÇ"),tab.VisibleLabels.Single(l=>l.name=="Guide tab").label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text);
            Assert.AreEqual(commands,BoardPlayKit.Snapshot(),"rehber komut yazmaz");
            // Kimse yürümeden EMRİ İLET: adım raidMove'da kalır. Core'un evresi canlandırma bitmeden oyuncuya döner; makineler oynarken ne sekme
            // ne rehber karesi ne masanın işaretçisi görünür, sıra oyuncuya dönünce SEÇ sekmesi yeniden gelir. Yeni not da o sırada açılmaz (Ek5-E8b)
            raid.EndTurn();if(raid.Current.EndConfirm)raid.EndTurn();Assert.IsTrue(raid.Executing,"makine evresi başladı");
            int played=0;string early=null,body=F<TMP_Text>(RaidNote,"body").text;opened.Clear();
            for(until=Time.realtimeSinceStartup+20f;raid.Executing&&Time.realtimeSinceStartup<until;)
            {
                yield return null;if(!raid.Executing)break;
                if(Tutor.FirstNoteId!=null||F<TMP_Text>(RaidNote,"body").text!=body)opened.Add(Tutor.FirstNoteId??Tutor.CurrentStepId);
                if(raid.State.Phase=="player")played++;
                if(early==null&&(tab.GuideTabBounds!=null||Tutor.Pointer.Visible||tab.DesignLayer.Shown.Any(s=>s.kind==Corrigible.Game.Raid.RaidDesignMarkLayer.Kind.Guide)))early=raid.Current.MachineMove+"/"+raid.Current.MachineMoves;
            }
            Assert.IsFalse(raid.Executing,"makine evresi bitti");Assert.Greater(played,0,"canlandırma sürerken evre oyuncuda görünen kare yakalandı");
            Assert.IsNull(early,"makineler oynarken rehberin işareti yok (görüldüğü an: "+early+")");
            CollectionAssert.IsEmpty(opened,"makineler oynarken yeni not açılmaz");
            for(until=Time.realtimeSinceStartup+6f;Time.realtimeSinceStartup<until&&!(Tutor.FirstNoteId==null&&tab.GuideTabBounds!=null);)
            {if(Tutor.FirstNoteId!=null){opened.Add(Tutor.FirstNoteId);AssertRaidNoteClear(raid,Tutor.FirstNoteId);yield return RaidOk();}else yield return null;}
            pick=TutorialTargets.PickTile(raid.State).Value;shown=tab.VisibleLabels.Single(l=>l.name=="Guide tab");
            Assert.AreEqual("raidMove",Tutor.CurrentStepId);Assert.AreEqual((pick.X,pick.Y),(shown.x,shown.y),"sıra oyuncuda: SEÇ yeniden piyonun karesinde");
            Debug.Log("[PlanningTutorialPlayTests] makine evresinde işaretsiz geçen kare: "+played+"; sıra dönünce açılan ilk kez notları: "+string.Join(", ",opened));
            // Baskın kapanınca baskının notu ve aboneliği bırakılır, masanın notu geri gelir
            var unload=UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("Baskin");while(unload!=null&&!unload.isDone)yield return null;
            yield return BoardPlayKit.Frames(2);Assert.IsTrue(RaidNote is null,"baskının notu bırakıldı");Assert.IsNull(F<RaidDataSource>(Tutor,"raid"));Assert.IsTrue(Tutor.Active);
        }
        // ---------------------------------------------------------------- KOS aşama 8: aday grubu, olay tutanağı, son şalter

        static SiginakLastSwitch LastSwitch=>BoardPlayKit.Find<SiginakLastSwitch>();
        static SiginakShelterEvent Events=>BoardPlayKit.Find<SiginakShelterEvent>();
        static string Sealed=>Loc.T("mühürlü · rehber");
        void Log(string line)=>Debug.Log("[PlanningTutorialPlayTests] "+line);
        IEnumerator Ack(string id)
        {
            Assert.AreEqual(id,Tutor.CurrentStepId);var before=BoardPlayKit.Snapshot();
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual(before,BoardPlayKit.Snapshot(),id+": SONRAKİ komut yazmaz");
        }
        IEnumerator QuickClose()
        {
            int day=BoardPlayKit.Sim.S.Day;
            var p=BoardPlayKit.Game.PrintBoardShift();Assert.IsTrue(p!=null&&p.Ok,"board_print: "+p?.Msg);
            var f=BoardPlayKit.Game.FileBoardShift(BoardPlayKit.Sim.Board.ReceiptId);Assert.IsTrue(f!=null&&f.Ok,"board_file: "+f?.Msg);
            Assert.AreEqual(day+1,BoardPlayKit.Sim.S.Day);yield return BoardPlayKit.WaitSeconds(.6f);
        }
        IEnumerator AssertVisible(string id)
        {
            // Not yeni adımda 0,18 s'de belirir; kamera geçişinde ve dosyalamada gizlidir (Blocked)
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId==id&&F<CanvasGroup>(Note,"group").alpha>.99f,4,id+": rehber notu görünmedi (adım "+Tutor.CurrentStepId+", alfa "+F<CanvasGroup>(Note,"group").alpha+")");
            var body=F<TMP_Text>(Note,"body");body.ForceMeshUpdate();Assert.IsFalse(body.isTextOverflowing,id+": metin taşmıyor");
            Assert.AreEqual(PlanningTutorialFlow.BodyText(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)],BoardPlayKit.Sim),body.text,id+": not adımın canlı metnini yazar");
        }
        static Vector3 PaperWorld(ShelterEventPaperView v,Vector2 mm)=>v.transform.TransformPoint(new Vector3(
            (mm.x-ShelterEventPaperFace.WidthMm/2f)/1000f,(ShelterEventPaperFace.HeightMm/2f-mm.y)/1000f,0f));
        /// <summary>Kâğıdın mm noktasına gerçek ışınla sol tık (ShelterEventPlayTests ile aynı kural).</summary>
        static IEnumerator ClickPaper(ShelterEventPaperView v,Vector2 mm,string what)
        {
            var screen=BoardPlayKit.ScreenPoint(PaperWorld(v,mm));var hit=BoardPlayKit.FirstHit(screen);
            Assert.AreSame(v.HitArea.gameObject,hit.gameObject,what+": ilk ışın tutanağa düşmeli ("+BoardPlayKit.DescribeHits(screen)+")");
            K.ClickHit(hit);yield return BoardPlayKit.Frames(2);
        }
        /// <summary>Notun kâğıdının ekran köşeleri (Screen Space Overlay: dünya köşeleri piksel).</summary>
        Vector2[] NoteQuad(){var c=new Vector3[4];F<RectTransform>(Note,"card").GetWorldCorners(c);return c.Select(p=>(Vector2)p).ToArray();}
        /// <summary>
        /// Tutanağın yazı çerçevesinin ekran köşeleri (iç çerçeve kenardan 3 mm içeride; eğik görünümde de tam). Dış kenar payını
        /// örtmek okumayı engellemez.
        /// </summary>
        static Vector2[] PaperQuad(ShelterEventPaperView v,float insetMm=3f)
        {
            float w=ShelterEventPaperFace.WidthMm,h=ShelterEventPaperFace.HeightMm;
            return new[]{new Vector2(insetMm,insetMm),new Vector2(w-insetMm,insetMm),new Vector2(w-insetMm,h-insetMm),new Vector2(insetMm,h-insetMm)}
                .Select(mm=>BoardPlayKit.ScreenPoint(PaperWorld(v,mm))).ToArray();
        }
        /// <summary>Bir nesnenin çizilen parçalarının ekran dikdörtgeni (dünya sınır kutularının köşeleri; biraz geniş tutar).</summary>
        static Vector2[] RenderedQuad(Transform t)
        {
            var pts=new System.Collections.Generic.List<Vector2>();
            foreach(var r in t.GetComponentsInChildren<Renderer>()){if(!r.enabled||!r.gameObject.activeInHierarchy)continue;var b=r.bounds;
                for(int i=0;i<8;i++)pts.Add(BoardPlayKit.ScreenPoint(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));}
            if(pts.Count==0)return new Vector2[0];
            float x0=pts.Min(p=>p.x),x1=pts.Max(p=>p.x),y0=pts.Min(p=>p.y),y1=pts.Max(p=>p.y);
            return new[]{new Vector2(x0,y0),new Vector2(x1,y0),new Vector2(x1,y1),new Vector2(x0,y1)};
        }
        /// <summary>İki dışbükey çokgenin iç içe geçme derinliği (ayırıcı eksen; px). Ayrıksa 0 ya da eksi.</summary>
        static float Penetration(Vector2[] a,Vector2[] b)
        {
            float depth=float.MaxValue;
            foreach(var poly in new[]{a,b})
                for(int i=0;i<poly.Length;i++)
                {
                    var e=poly[(i+1)%poly.Length]-poly[i];if(e.sqrMagnitude<1e-6f)continue;var n=new Vector2(-e.y,e.x).normalized;
                    float a0=a.Min(p=>Vector2.Dot(p,n)),a1=a.Max(p=>Vector2.Dot(p,n)),b0=b.Min(p=>Vector2.Dot(p,n)),b1=b.Max(p=>Vector2.Dot(p,n));
                    depth=Mathf.Min(depth,Mathf.Min(a1,b1)-Mathf.Max(a0,b0));
                }
            return depth;
        }
        /// <summary>Not, okunması gereken kâğıdı ya da kartı örtmez (4 px pay: bitişik kenar örtmek sayılmaz).</summary>
        void AssertNoteClear(Vector2[] thing,string what)
        {
            if(thing.Length==0){Log("örtüşme · "+what+" · çizilen parça yok");return;}
            float d=Penetration(NoteQuad(),thing);
            Log("örtüşme · "+what+" · derinlik "+d.ToString("0.0")+" px · nesne "+string.Join(" ",thing.Select(p=>p.ToString("0"))));
            Assert.LessOrEqual(d,4f,what+": not üstüne biniyor ("+d.ToString("0.0")+" px)");
        }
        void AssertSealed(string when)
        {
            Assert.IsTrue(Tutor.Active,when+": rehber sürüyor");
            Assert.AreEqual(Sealed,LastSwitch.LockPlate,when+": son şalter rehber mührüyle kapalı");
            Assert.IsNotNull(LastSwitch.Switch.LockPlate,when+": şalterin kendisi kilitli");
        }

        /// <summary>Kapının İLK KEZ notları (Ö7: rehberin eski konu adımları); testin sürdüğü akış bunlar, ötekiler gelince ANLADIM ile geçilir.</summary>
        static readonly string[] DoorNotes={"firstEvent","firstDecide","firstDoor","firstStamp"};
        bool NoteShown=>F<CanvasGroup>(Note,"group").alpha>.99f;
        /// <summary>İLK KEZ notu masada açık: sayaç İLK KEZ, başlık ve metin kataloğun canlı metni, tek eylem ANLADIM, EĞİTİMİ BİTİR yok. Beklerken
        /// kapıyla ilgisiz bir not açılırsa (İFŞA, önlem, kademe) ANLADIM ile geçilir.</summary>
        IEnumerator AssertFirst(string id)
        {
            float until=Time.realtimeSinceStartup+8f;
            while(!(Tutor.FirstNoteId==id&&NoteShown))
            {
                var other=Tutor.FirstNoteId;
                if(other!=null&&other!=id&&System.Array.IndexOf(DoorNotes,other)<0&&NoteShown){Log("İLK KEZ · "+other+" (arada) · gün "+BoardPlayKit.Sim.S.Day);F<Button>(Note,"ok").onClick.Invoke();}
                Assert.Less(Time.realtimeSinceStartup,until,id+": İLK KEZ notu görünmedi (açık "+(other??"yok")+", alfa "+F<CanvasGroup>(Note,"group").alpha+")");
                yield return null;
            }
            var e=FirstTimeNotes.Find(id);var x=Tutor.FirstTime.Context;
            Assert.AreEqual(Loc.T("İLK KEZ"),F<TMP_Text>(Note,"step").text,id+": sayaç");
            Assert.AreEqual(e.Title(x),F<TMP_Text>(Note,"title").text,id+": başlık");
            var body=F<TMP_Text>(Note,"body");body.ForceMeshUpdate();Assert.IsFalse(body.isTextOverflowing,id+": metin taşmıyor");
            Assert.AreEqual(e.Body(x),body.text,id+": not kataloğun canlı metnini yazar");
            Assert.IsTrue(F<Button>(Note,"ok").gameObject.activeInHierarchy,id+": ANLADIM");Assert.IsFalse(F<Button>(Note,"skip").gameObject.activeInHierarchy,id+": EĞİTİMİ BİTİR yok");
            Assert.IsFalse(Tutor.Active,id+": rehber bitti");
        }
        IEnumerator AckFirst(string id)
        {
            Assert.AreEqual(id,Tutor.FirstNoteId);var before=BoardPlayKit.Snapshot();
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(before,BoardPlayKit.Snapshot(),id+": ANLADIM komut yazmaz");Assert.IsTrue(Tutor.FirstTime.HasSeen(id),id+": görüldü");
            Assert.AreNotEqual(id,Tutor.FirstNoteId,id+": kapandı");
        }
        /// <summary>İşaretçi masanın çapasını (KAPI tuşları) gösterir.</summary>
        IEnumerator AssertPointsAt(string anchor,string what)
        {
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible,3,what+": işaretçi yok");
            Assert.IsTrue(TutorialAnchor.TryRect(anchor,out var r),what+": çapa "+anchor);Assert.IsTrue(Tutor.Pointer.Target.Overlaps(r),what+": işaretçi "+anchor+" çapasında değil");
        }

        /// <summary>
        /// KOS aşama 8 ve Ö7 (21 Aralık 2026): ilk vardiyadan sonra rehber hedef satırını gösterir ve kapanışla biter; rehber sürerken son
        /// şalter "mühürlü · rehber"dir, bitince mühür kalkar. Kapı ve olay İLK KEZ notlarıdır: gerçek akışta gelen ilk olay tutanağı (kapı
        /// panosuna düşer → OLAY TUTANAĞI notu KAPI tuşlarını gösterir → panodaki kâğıda tık → elde → SATIR SEÇ notu → satır → KARAR) ve ilk aday
        /// grubu (KAPIDA ADAYLAR notu → KAPI → tezgâh → KARTI OKU notu → GERİ ÇEVİR damgası fişe), sırasıyla değil, geldikleri anda bir kez. Not
        /// okunan kâğıdı ve kartları örtmez, ANLADIM komut yazmaz; görülenler kayda bağlı dosyaya yazılır. Not açıkken masa kilitlenmez.
        /// </summary>
        [UnityTest] public IEnumerator FirstTimeNotes_ShowTheFirstGroupAndEvent_FromTheRealFlow_AfterTheGuide()
        {
            // Editörde test kayıt klasörü açıkken İLK KEZ notları kapalıdır; bu test açar (TearDown siler)
            UnityEditor.SessionState.SetBool(FirstTimeNotes.OnKey,true);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return BoardPlayKit.Frames(2);
            var sim=BoardPlayKit.Sim;
            yield return Ack("intro");AssertSealed("ilk adım");Assert.IsNull(Tutor.FirstNoteId,"rehber sürerken masada İLK KEZ notu açılmaz");
            yield return QuickClose();
            yield return AssertVisible("goal");StringAssert.EndsWith(PlanningTutorialFlow.GoalLine(sim),F<TMP_Text>(Note,"body").text,"hedef satırı canlı");
            AssertSealed("hedef");yield return Ack("goal");yield return AssertVisible("go");
            yield return Ack("go");yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(Tutor.Active,"rehber bitti");Assert.AreNotEqual(Sealed,LastSwitch.LockPlate,"rehber mührü kalktı");
            bool sawEvent=false,sawGroup=false;
            for(int guard=0;guard<10&&!(sawEvent&&sawGroup);guard++)
            {
                if(sim.PendingShelterEvent!=null&&!sawEvent)
                {
                    var view=Events.View;
                    yield return ShiftPlayKit.WaitDoor(view,"ilk tutanak",6);
                    yield return AssertFirst("firstEvent");Log("olay "+sim.PendingShelterEvent.Kind+" · gün "+sim.S.Day);
                    yield return AssertPointsAt(TutorialTargets.DeskKeys,"OLAY TUTANAĞI");
                    Assert.IsFalse(Object.FindFirstObjectByType<CommandPostDesk>().InteractionBlocked,"not açıkken masa kilitlenmez");
                    yield return AckFirst("firstEvent");
                    // Notun dediği gibi: KAPI tuşuyla kapıya dön, çekmeceyi açıp tutanağı al
                    yield return K.EnterDoor();Assert.AreNotEqual("firstEvent",Tutor.FirstNoteId,"görülen not yine açılmaz");
                    yield return ShiftPlayKit.TakeFromDoor(view,"ilk tutanak");
                    yield return AssertFirst("firstDecide");AssertNoteClear(PaperQuad(view),"elde tutanağın yazı çerçevesi");
                    yield return AckFirst("firstDecide");
                    var rows=Events.Last.Rows;int pick=rows.FindIndex(r=>r.Enabled&&r.Safe);if(pick<0)pick=rows.FindIndex(r=>r.Enabled);
                    Assert.GreaterOrEqual(pick,0,"açık satır var");
                    yield return ClickPaper(view,view.Face.RowRect(pick).center,"satır "+(pick+1));
                    Assert.AreEqual(rows[pick].Id,Events.Last.Selected?.Id,"satır işaretlendi");
                    yield return ClickPaper(view,view.Face.ConfirmRect.center,"KARAR kutusu");
                    Assert.AreEqual("event_decide",sim.Record.commands.Last().kind);
                    yield return BoardPlayKit.WaitFor(()=>!Events.Busy,6,"tutanak çekmeceye konmadı");
                    yield return ShiftPlayKit.SendFromDrawer(view,"ilk tutanak");
                    yield return BoardPlayKit.Frames(2);sawEvent=true;
                    Assert.IsFalse(Tutor.FirstNoteId=="firstEvent"||Tutor.FirstNoteId=="firstDecide","görülen olay notları yine açılmaz");
                    // Karar K8'de verildi; kamera orada kalır. Grup kolu KAPI tuşuyla masadan girer: masaya dön
                    BoardPlayKit.Rig.ResetView();yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk,3);yield return BoardPlayKit.Frames(2);
                    continue;
                }
                if(sim.Admission.Group.Count>0&&!sawGroup)
                {
                    yield return AssertFirst("firstDoor");Log("grup "+sim.Admission.Group.Count+" aday · gün "+sim.S.Day);
                    yield return AssertPointsAt(TutorialTargets.DeskKeys,"KAPIDA ADAYLAR");
                    yield return AckFirst("firstDoor");
                    yield return K.EnterDoor();Assert.AreNotEqual("firstStamp",Tutor.FirstNoteId,"kapıda KARTI OKU notu henüz yok");
                    yield return K.ToCounter();yield return AssertFirst("firstStamp");
                    StringAssert.Contains(Loc.Num(sim.DismissSuppliesPreview,"0.##")+" erzak",F<TMP_Text>(Note,"body").text,"GERİ ÇEVİR'in erzağı canlı");
                    var cards=K.Station.Candidates;
                    for(int i=0;i<cards.CardCount;i++)AssertNoteClear(RenderedQuad(cards.CardPapers[i]),"aday kartı "+(i+1));
                    AssertNoteClear(RenderedQuad(cards.SlipPaper),"grup fişi");
                    yield return AckFirst("firstStamp");
                    var up=K.Station.Top.transform.up;int before=sim.Record.commands.Count;
                    yield return K.DragStamp(StampChoice.Reject,st=>BoardPlayKit.ScreenPoint(cards.SlipPaper.position+up*st.HeldHeight));
                    yield return BoardPlayKit.WaitSeconds(.5f);
                    if(sim.Record.commands.Count==before){Log("GERİ ÇEVİR sürüklemesi fişe varmadı; damga basışı doğrudan");Assert.IsTrue(K.Admission.PressStamp(StampChoice.Reject));}
                    Assert.AreEqual("candidate_pass",sim.Record.commands.Last().kind);
                    yield return K.Settle(10);
                    Assert.IsFalse(Tutor.FirstNoteId=="firstDoor"||Tutor.FirstNoteId=="firstStamp","görülen kapı notları yine açılmaz");
                    BoardPlayKit.Rig.ResetView();yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk,3);yield return BoardPlayKit.Frames(2);
                    sawGroup=true;continue;
                }
                yield return QuickClose();
            }
            Assert.IsTrue(sawEvent,"ilk olay gelmedi (gün "+sim.S.Day+")");Assert.IsTrue(sawGroup,"ilk grup gelmedi (gün "+sim.S.Day+")");
            // Görülenler kayda bağlı dosyada (rehberin bitişiyle birlikte): devamda yine çıkmazlar
            var p=GuideStore.Load(sim.Record);Assert.IsNotNull(p,"rehber dosyası");Assert.IsTrue(p.done,"rehber bitti");
            foreach(var id in DoorNotes)CollectionAssert.Contains(p.seen,id,id+": kayıtta görüldü");
            Log("bitti · gün "+sim.S.Day+" · görülen "+string.Join(", ",p.seen));
        }

        /// <summary>
        /// Her adımın canlı metni notun kâğıdına sığar ve kâğıt ekranda kalır (TR ve EN; 1920×1080 oyun görünümü). Başlık ve sayaç oyundaki
        /// gibidir (başlık "REHBER" tek satır); ilk vardiyanın baskın adımları baskın yerleşiminde (sağ üst) de ölçülür. Ö7: masanın İLK KEZ
        /// notları da (sayaç İLK KEZ, tek eylem ANLADIM) aynı ölçüyle.
        /// </summary>
        [UnityTest] public IEnumerator EveryStep_FitsTheNote_InBothLanguages()
        {
            // EĞİTİMİ BİTİR iki tıklama (Ö1): ilki EMİN MİSİN? yapar
            F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(Tutor.Active,"rehber geçildi");var bad=new System.Collections.Generic.List<string>();
            foreach(var lang in new[]{DeskLang.Tr,DeskLang.En})
            {
                DeskLoc.Instance.SetLanguage(lang);yield return BoardPlayKit.Frames(2);
                // Asset oyunu (tesis, alt bayraklar açık) ve alt bayraksız tesis (rehberin taban metinleri)
                var plain=Simulation.NewGame(79,new Balance{facilityTitlesEnabled=false,facilityDefenseEnabled=false,infiltratorFieldEnabled=false});
                foreach(var simulation in new[]{BoardPlayKit.Sim,plain})
                foreach(var step in PlanningTutorialFlow.Steps)
                foreach(bool raidLayout in new[]{false,true})
                {
                    int index=PlanningTutorialFlow.IndexOf(step.Id);
                    bool raidStep=index>=PlanningTutorialFlow.IndexOf("raidBoard")&&index<=PlanningTutorialFlow.IndexOf("raidEscape");
                    if(raidLayout&&!raidStep)continue;
                    string expected=PlanningTutorialFlow.BodyText(step,simulation);
                    Note.SetRaid(raidLayout);
                    Note.Show(new TutorialNoteData{Head=Loc.T("REHBER"),
                        Step=Loc.F("ADIM {0}/{1}",index+1,PlanningTutorialFlow.Steps.Length),Title=Loc.T(step.Title),Body=expected,ShowOk=step.Info,Ok=Loc.T("SONRAKİ"),Skip=Loc.T("EĞİTİMİ BİTİR")});
                    yield return BoardPlayKit.WaitSeconds(.3f);
                    Assert.AreEqual(expected,F<TMP_Text>(Note,"body").text,step.Id);
                    foreach(var t in new[]{F<TMP_Text>(Note,"body"),F<TMP_Text>(Note,"title")}){t.ForceMeshUpdate();if(t.isTextOverflowing)bad.Add(lang+" · "+step.Id+": "+t.name+" taşıyor");Assert.GreaterOrEqual(t.fontSize,14);}
                    foreach(var t in new[]{F<TMP_Text>(Note,"head"),F<TMP_Text>(Note,"step")}){t.ForceMeshUpdate();if(t.isTextOverflowing)bad.Add(lang+" · "+step.Id+": "+t.name+" taşıyor");
                        if(t.textInfo.lineCount>1)bad.Add(lang+" · "+step.Id+": "+t.name+" "+t.textInfo.lineCount+" satıra kırılıyor ("+t.text+")");}
                    var corners=new Vector3[4];F<RectTransform>(Note,"card").GetWorldCorners(corners);
                    float top=corners.Max(c=>c.y),left=corners.Min(c=>c.x),right=corners.Max(c=>c.x),bottom=corners.Min(c=>c.y);
                    string at=lang+(simulation==plain?" · alt bayraksız":" · tesis")+" · "+step.Id+(raidLayout?" · baskın":"");
                    if(!raidLayout)
                    {
                        // Ek 4 · E2 6c: masa notunda başlık tek satırlık yuvada; kırılırsa metin aşağı iner (başlığın son satırı metnin ilk satırına binmez)
                        var ti=F<TMP_Text>(Note,"title");var bo=F<TMP_Text>(Note,"body");ti.ForceMeshUpdate();bo.ForceMeshUpdate();
                        float titleLow=ti.transform.TransformPoint(new Vector3(0,ti.textInfo.lineInfo[ti.textInfo.lineCount-1].descender,0)).y;
                        float bodyHigh=bo.transform.TransformPoint(new Vector3(0,bo.textInfo.lineInfo[0].ascender,0)).y;
                        if(titleLow<bodyHigh-1)bad.Add(at+": başlık ("+ti.textInfo.lineCount+" satır) metne biniyor ("+(bodyHigh-titleLow).ToString("0.0")+" px)");
                    }
                    Debug.Log("[PlanningTutorialPlayTests] not "+at+" · üst "+top.ToString("0")+" alt "+bottom.ToString("0")+" / "+Screen.height);
                    if(top>Screen.height+1||bottom< -1||left< -1||right>Screen.width+1)bad.Add(at+": kâğıt ekrandan taşıyor (üst "+top.ToString("0")+", alt "+bottom.ToString("0")+" / "+Screen.height+")");
                }
                // Ö7: masanın İLK KEZ notları (kapı, harita olayları, son aşamalar)
                foreach(var simulation in new[]{BoardPlayKit.Sim,plain})
                foreach(var e in FirstTimeCatalog.Desk)
                {
                    var x=new FirstTimeContext{Sim=simulation};string expected=e.Body(x);Note.SetRaid(false);
                    Note.Show(new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.T("İLK KEZ"),Title=e.Title(x),Body=expected,ShowOk=true,Ok=Loc.T("ANLADIM")});
                    yield return BoardPlayKit.WaitSeconds(.3f);
                    string at=lang+(simulation==plain?" · alt bayraksız":" · tesis")+" · İLK KEZ "+e.Id;
                    Assert.AreEqual(expected,F<TMP_Text>(Note,"body").text,at);
                    foreach(var t in new[]{F<TMP_Text>(Note,"body"),F<TMP_Text>(Note,"title")}){t.ForceMeshUpdate();if(t.isTextOverflowing)bad.Add(at+": "+t.name+" taşıyor");Assert.GreaterOrEqual(t.fontSize,14);}
                    foreach(var t in new[]{F<TMP_Text>(Note,"head"),F<TMP_Text>(Note,"step")}){t.ForceMeshUpdate();if(t.textInfo.lineCount>1)bad.Add(at+": "+t.name+" "+t.textInfo.lineCount+" satıra kırılıyor");}
                    var ti=F<TMP_Text>(Note,"title");var bo=F<TMP_Text>(Note,"body");ti.ForceMeshUpdate();bo.ForceMeshUpdate();
                    float titleLow=ti.transform.TransformPoint(new Vector3(0,ti.textInfo.lineInfo[ti.textInfo.lineCount-1].descender,0)).y;
                    float bodyHigh=bo.transform.TransformPoint(new Vector3(0,bo.textInfo.lineInfo[0].ascender,0)).y;
                    if(titleLow<bodyHigh-1)bad.Add(at+": başlık metne biniyor");
                    var corners=new Vector3[4];F<RectTransform>(Note,"card").GetWorldCorners(corners);
                    if(corners.Max(c=>c.y)>Screen.height+1||corners.Min(c=>c.y)< -1)bad.Add(at+": kâğıt ekrandan taşıyor");
                }
                Note.SetRaid(false);
            }
            Assert.IsEmpty(bad,string.Join("\n",bad));
        }
        static string Hex(Color c)=>ColorUtility.ToHtmlStringRGB(c);
        static Vector2 Size(Graphic g)=>g.rectTransform.sizeDelta;

        /// <summary>
        /// Ek 4 · E2 adım 6c (K42): baskın kipinde bu not Ek 4 öncesinin aynısı (baskının çelik notu RaidGuideNoteView'da, Ek5-E8): not
        /// sağ üstten (−20, −310), 338 px, −1,5° eğik, dolgu + tahıl + kenar + gölge, Kalam-Bold 17 mavi metin, CP-Bold 14/18 başlıklar,
        /// LF-Regular 15 düğmeler (EĞİTİMİ BİTİR TMP alt çizgili), bant/ok/çizgi yok; işaretçi tahtanın rehber sekmesinin ailesinde (Ek5-E8a):
        /// opak sarı 3 px çerçeve, düz sekme, kol, iğne ve nabız yok. Masa kipine dönünce masanın görünüşü: 376 px, Kalam 400 19,
        /// süsler açık; 2 px çerçeve (guide.frame.alpha), ondan 2 px aralı 25 px'lik kollar, yazıya göre geniş eğik sekme, iğne ve gölge.
        /// </summary>
        [UnityTest] public IEnumerator RaidLayout_NoteIsUnchanged_PointerIsTheBoardsTab_DeskLayoutIsNew()
        {
            // Ö1'den beri EĞİTİMİ BİTİR iki tıklamadır (ilki sorar)
            F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.IsFalse(Tutor.Active,"rehber durdu: not ve işaretçi elle sürülür");
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return BoardPlayKit.Frames(1);
            var p=Tutor.Pointer;var th=SiginakTheme.Active;
            var raidStep=PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("raidBoard")];
            var data=new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.F("ADIM {0}/{1}",PlanningTutorialFlow.IndexOf("raidBoard")+1,PlanningTutorialFlow.Steps.Length),Title=Loc.T(raidStep.Title),
                Body=PlanningTutorialFlow.BodyText(raidStep,BoardPlayKit.Sim),ShowOk=true,Ok=Loc.T("SONRAKİ"),Skip=Loc.T("EĞİTİMİ BİTİR")};
            var target=new Rect(600,380,720,200);
            var rt=(RectTransform)Note.transform;var card=F<RectTransform>(Note,"card");
            TMP_Text T(string n)=>F<TMP_Text>(Note,n);
            Graphic G(Object o,string n)=>F<Graphic>(o,n);

            // ---- baskın kipi
            Note.SetRaid(true);p.SetRaid(true);Note.Show(data);p.Point(target,Loc.T("BAK"));
            yield return BoardPlayKit.Frames(3);
            Assert.IsTrue(Note.RaidLayout&&p.RaidLayout);
            Assert.AreEqual(Vector2.one,rt.anchorMin);Assert.AreEqual(Vector2.one,rt.pivot);Assert.AreEqual(new Vector2(-20,-310),rt.anchoredPosition,"raidOffset");
            Assert.AreEqual(338,rt.sizeDelta.x,1e-3f,"338 px");
            float pref=T("body").GetPreferredValues(T("body").text,T("body").rectTransform.rect.width,0).y;
            Assert.AreEqual(Mathf.Ceil(pref+146),rt.sizeDelta.y,1e-3f,"boy = metin + 146");
            Assert.AreEqual(-1.5f,Mathf.DeltaAngle(0,card.localEulerAngles.z),1e-3f);
            Assert.AreEqual("F2E9CC",Hex(F<Image>(Note,"fill").color));Assert.AreEqual("C8B996",Hex(F<Image>(Note,"edge").color));
            Assert.IsTrue(F<Image>(Note,"grain").gameObject.activeSelf&&F<Image>(Note,"paperShadow").gameObject.activeSelf,"tahıl ve gölge");
            foreach(var n in new[]{"tape","okLine","skipLine"})Assert.IsFalse(G(Note,n).gameObject.activeSelf,n+" baskında yok");
            Assert.IsFalse(T("okArrow").gameObject.activeSelf,"ok işareti baskında yok");
            Assert.AreEqual("Kalam-Bold SDF",T("body").font.name);Assert.AreEqual(17,T("body").fontSize);Assert.AreEqual(-14,T("body").lineSpacing);Assert.AreEqual("1A2F5A",Hex(T("body").color));
            Assert.AreEqual(new Vector2(0,-96),T("body").rectTransform.anchoredPosition);Assert.AreEqual(new Vector2(-36,400),T("body").rectTransform.sizeDelta);
            Assert.AreEqual("CP-Bold SDF",T("head").font.name);Assert.AreEqual(14,T("head").fontSize);Assert.AreEqual(6,T("head").characterSpacing);
            Assert.AreEqual(new Vector2(18,-14),T("head").rectTransform.anchoredPosition);
            Assert.AreEqual(14,T("step").fontSize);Assert.AreEqual("1A4789",Hex(T("step").color));
            Assert.AreEqual(18,T("title").fontSize);Assert.AreEqual(3,T("title").characterSpacing);Assert.AreEqual(new Vector2(302,44),T("title").rectTransform.sizeDelta);
            Assert.AreEqual("LF-Regular SDF",T("okLabel").font.name);Assert.AreEqual(15,T("okLabel").fontSize);Assert.AreEqual(2,T("okLabel").characterSpacing);
            Assert.AreEqual("LF-Regular SDF",T("skipLabel").font.name);Assert.AreEqual(FontStyles.Underline,T("skipLabel").fontStyle);
            Assert.AreEqual(new Vector2(18,14),((RectTransform)F<Button>(Note,"ok").transform).anchoredPosition);Assert.AreEqual(new Vector2(110,24),((RectTransform)F<Button>(Note,"ok").transform).sizeDelta);
            Assert.AreEqual(new Vector2(140,14),((RectTransform)F<Button>(Note,"skip").transform).anchoredPosition);Assert.AreEqual(new Vector2(150,24),((RectTransform)F<Button>(Note,"skip").transform).sizeDelta);
            // Ek5-E8a: işaretçinin baskın kipi tahtanın rehber sekmesinin ailesinde (R01); boyu, yeri ve yazısı RaidGuideNoteTests'te
            var corners=p.Corners;var top=F<Image>(p,"top");var tag=F<RectTransform>(p,"tag");var rt5=RaidTheme.Active;
            Assert.AreEqual(3,Size(top).y,1e-3f,"çerçeve 3 px");Assert.AreEqual(728,Size(top).x,.1f,"hedefin 4 px dışında");Assert.AreEqual(rt5.Get("labels.ek5.guide.fill"),top.color,"çerçeve sekmenin renginde, opak");
            Assert.IsTrue(corners.All(c=>!c.enabled),"köşe kolu yok");Assert.AreEqual(32,tag.sizeDelta.y,1e-3f);Assert.AreEqual(0,Mathf.DeltaAngle(0,tag.localEulerAngles.z),1e-3f,"düz sekme");
            Assert.AreEqual(SteelPartGraphic.PartKind.GuideTab,tag.GetComponentInChildren<SteelPartGraphic>().Kind);Assert.AreEqual(16,F<TMP_Text>(p,"tagText").fontSize,1e-3f);
            Assert.IsFalse(G(p,"tagPin").gameObject.activeSelf,"iğne yok");Assert.IsFalse(F<UnityEngine.UI.Shadow>(p,"tagShadow").enabled,"kâğıdın gölgesi yok");
            yield return BoardPlayKit.WaitSeconds(.3f);foreach(var i in Enumerable.Range(0,5)){Assert.AreEqual(1,F<CanvasGroup>(p,"group").alpha,1e-3f,"baskında nabız yok");yield return BoardPlayKit.WaitSeconds(.13f);}
            Log("baskın kipi · not "+rt.anchoredPosition+" "+rt.sizeDelta+" · sekme "+tag.sizeDelta+" "+tag.anchoredPosition);

            // ---- masa kipi
            Note.SetRaid(false);p.SetRaid(false);Note.Show(data);yield return BoardPlayKit.Frames(3);
            Assert.AreEqual(th.Number("guide.note.anchorTopRight[0]"),rt.anchoredPosition.x,1e-3f);Assert.AreEqual(th.Number("guide.note.anchorTopRight[1]"),rt.anchoredPosition.y,1e-3f);
            Assert.AreEqual(th.Number("space.trainingNoteW"),rt.sizeDelta.x,1e-3f,"376 px");
            Assert.AreEqual(th.Number("guide.note.rotDeg"),Mathf.DeltaAngle(0,card.localEulerAngles.z),1e-3f);
            Assert.IsFalse(F<Image>(Note,"grain").gameObject.activeSelf||F<Image>(Note,"paperShadow").gameObject.activeSelf,"düz kâğıt");
            foreach(var n in new[]{"tape","okLine","skipLine"})Assert.IsTrue(G(Note,n).gameObject.activeSelf,n+" masada");
            Assert.AreEqual("Kalam-Regular SDF",T("body").font.name);Assert.AreEqual(19,T("body").fontSize);
            Assert.AreEqual(new Vector2(25,6),Size(corners[0]),"yatay kol 25 (köşe dahil)");Assert.AreEqual(new Vector2(6,19),Size(corners[1]),"dikey kol 25 − 6");
            Assert.AreEqual(2,Size(top).y,1e-3f,"ince çerçeve 2 px");Assert.AreEqual(th.Number("guide.frame.alpha"),top.color.a,1e-3f,"guide.frame.alpha");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(th.ColorOf("guide.frame.color")),ColorUtility.ToHtmlStringRGB(top.color),"masada çerçeve guide.frame.color (7. adım düzeltmesi)");
            Assert.AreEqual(top.rectTransform.anchoredPosition.y+2+2,corners[0].rectTransform.anchoredPosition.y,1e-3f,"kol çerçeveden 2 px aralı");
            float tw=F<TMP_Text>(p,"tagText").GetPreferredValues(Loc.T("BAK")).x;
            Assert.AreEqual(Mathf.Ceil(tw+2*th.Number("guide.tab.padX")),tag.sizeDelta.x,1e-3f,"sekme yazı + 2 × padX");Assert.AreEqual(th.Number("guide.tab.h"),tag.sizeDelta.y,1e-3f);
            Assert.AreEqual(th.Number("guide.tab.rotDeg"),Mathf.DeltaAngle(0,tag.localEulerAngles.z),1e-3f,"eğik sekme");
            Assert.AreEqual(th.Number("guide.tab.textPx"),F<TMP_Text>(p,"tagText").fontSize,1e-3f);
            Assert.IsTrue(corners.All(c=>c.enabled)&&!tag.GetComponentInChildren<SteelPartGraphic>(true).gameObject.activeSelf,"köşe kolları açık, baskın sekmesi kapalı");
            Assert.IsTrue(G(p,"tagPin").gameObject.activeSelf,"iğne");Assert.IsTrue(F<UnityEngine.UI.Shadow>(p,"tagShadow").enabled,"gölge");
            float armTop=corners[0].rectTransform.anchoredPosition.y+6;
            Assert.AreEqual(armTop+th.Number("guide.tab.gapPx")+tag.sizeDelta.y/2,tag.anchoredPosition.y,1e-3f,"sekmenin alt kenarı kol tepesinin 8 px üstünde");
            Log("masa kipi · not "+rt.anchoredPosition+" "+rt.sizeDelta+" · sekme "+tag.sizeDelta+" "+tag.anchoredPosition);
            p.Hide();Note.Hide();
        }

        /// <summary>
        /// Rehber notu hedefin üstüne binmez: işaretlenen hedef sağ üstteki notun altında kalırsa not sol üst köşeye kaçar (yer aynalanır:
        /// sol üstten 16 px) ve hedefi örtmez. Sayaçlar adımında hedef (sayaç rafı) notun altında değil: not sağda kalır.
        /// </summary>
        [UnityTest] public IEnumerator Note_EscapesLeft_WhenTheTargetIsUnderIt()
        {
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("counters",Tutor.CurrentStepId);
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible,3,"sayaçlar adımında işaretçi görünmeli");
            var rt=(RectTransform)Note.transform;
            Assert.IsFalse(F<bool>(Note,"leftSide"),"sayaç rafı notun altında değil: not sağda");Assert.AreEqual(Vector2.one,rt.pivot);
            Assert.IsFalse(Note.ScreenRect.Overlaps(Tutor.Pointer.Target),"not rafı örtmez");
            var real=Object.FindObjectsByType<TutorialAnchor>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(a=>a.Id=="desk.counters").ToList();
            foreach(var a in real)a.enabled=false;
            var go=new GameObject("Sahte hedef",typeof(RectTransform));go.transform.SetParent(Tutor.transform,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=Vector2.one;r.anchoredPosition=new Vector2(-120,-90);r.sizeDelta=new Vector2(140,90);
            go.AddComponent<TutorialAnchor>().Configure("desk.counters");
            try
            {
                yield return BoardPlayKit.WaitFor(()=>F<bool>(Note,"leftSide"),2,"hedef notun altında: not sola kaçmalı");
                yield return BoardPlayKit.Frames(2);
                Assert.AreEqual(new Vector2(0,1),rt.anchorMin);Assert.AreEqual(new Vector2(0,1),rt.pivot,"sol üst köşe");
                Assert.AreEqual(-SiginakTheme.Active.Number("guide.note.anchorTopRight[0]"),rt.anchoredPosition.x,1e-3f,"x aynalanır (16 px)");
                Assert.AreEqual(SiginakTheme.Active.Number("guide.note.anchorTopRight[1]"),rt.anchoredPosition.y,1e-3f);
                Assert.IsFalse(Note.ScreenRect.Overlaps(Tutor.Pointer.Target),"kaçan not hedefi örtmez");
                Log("sola kaçış · hedef "+Tutor.Pointer.Target+" · not "+Note.ScreenRect);
            }
            finally{Object.Destroy(go);foreach(var a in real)a.enabled=true;}
        }

        /// <summary>
        /// Öğretici Ö1 (21 Aralık 2026): rehberin adımı ve bitişi kayda bağlıdır (GuideStore). Devam aynı adımdan sürer; EĞİTİMİ BİTİR iki tıklamadır
        /// (ilki bağlantıyı "EMİN MİSİN? TEKRAR BAS" yapar), harekâtı değiştirmez; geçilen harekâtın devamında rehber yoktur, yeni rehberli harekâtta vardır.
        /// </summary>
        [UnityTest] public IEnumerator ResumeAndSkip_PreserveTheCampaign_AndTheChoiceStaysWithThatCampaign()
        {
            F<Button>(Note,"ok").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("counters",Tutor.CurrentStepId);
            yield return PassTour();Assert.AreEqual("board",Tutor.CurrentStepId);BoardPlayKit.Game.Save();
            yield return BoardPlayKit.ContinueDesk();yield return BoardPlayKit.Frames(3);Assert.IsTrue(Tutor.Active);Assert.AreEqual("board",Tutor.CurrentStepId,"adım kimlikle sürer");
            var before=BoardPlayKit.Snapshot();F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);
            Assert.IsTrue(Tutor.Active,"ilk tıklama yalnız sorar");Assert.AreEqual(Loc.T("EMİN MİSİN? TEKRAR BAS"),F<TMP_Text>(Note,"skipLabel").text);
            F<Button>(Note,"skip").onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.IsFalse(Tutor.Active);Assert.IsTrue(Tutor.GuideDone);Assert.AreEqual(before,BoardPlayKit.Snapshot());
            BoardPlayKit.Game.Save();yield return BoardPlayKit.ContinueDesk();yield return BoardPlayKit.Frames(3);Assert.IsFalse(Tutor.Active,"geçilen harekâtın devamında rehber yok");
            BoardPlayKit.Game.NewGame(81);yield return BoardPlayKit.Frames(2);Assert.IsTrue(Tutor.Active,"yeni rehberli harekâtta rehber yeniden");
        }
        /// <summary>Sonuç ekranı (Ek5-E12a), gerçek fare ve tuşla: dört düğme, tuşları ve tahta hiçbir şeyi değiştirmez (Ek5-V228); rehberin notu ve sekmesi
        /// karartmanın üstündedir, EĞİTİMİ BİTİR rehberi kapatır, sonuç kartının düğmesi rapora geçer.</summary>
        /// <summary>
        /// Öğretici baskın (21 Aralık 2026, Ö-K1 ve Ö-K2): rehberli harekâtın ilk baskını eğitim odasında. Tahta ve niyet notları okunurken tahta
        /// girdi almaz (tık, Tab, Enter, geri çekilme). Senaryo notunda rehber sıradaki hamleyi gösterir: sekme uzmanın taşında (SEÇ), sonra
        /// yürünecek ya da vurulacak karede; Q ve EMRİ İLET düğmede. Başka kişi, başka kare, erken emir ve geri alma işlemez, sekme bir kez nabız
        /// atar. Gerçek fare ve tuşla oynanan senaryo kazanılır, rehber sonuç adımına geçer ve kapıyı kaldırır. Senaryo notları iki dilde en çok
        /// dört satır.
        /// </summary>
        [UnityTest] public IEnumerator TutorialRaid_GuidesTheScript_WithRealInput_AndRefusesOtherMoves()
        {
            var sim=BoardPlayKit.Sim;Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id).Ok);
            Assert.IsTrue(sim.S.Raid.Params.Tutorial,"rehberli harekâtın ilk baskını eğitim odasında (Ö-K1)");
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId=="raidBoard"&&RaidNoteOpen,12,"baskının notu açılmadı");
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();yield return FacilityPlayKit.Settle(raid,"eğitim odası");var tab=raid.Board;
            Assert.AreEqual("weu_1.3",raid.State.Room.Id);Assert.AreEqual(Loc.T("EĞİTİM ODASI"),raid.State.Room.Name);
            string Body()=>F<TMP_Text>(RaidNote,"body").text;string Title()=>F<TMP_Text>(RaidNote,"title").text;
            StringAssert.EndsWith(">"+PlanningTutorialFlow.BodyText(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("raidBoard")],sim),Body(),"tahta notu eğitim odasını anlatır");
            // İnceleme (21 Aralık 2026): tahta notunun işareti telsiz istasyonlarında (tur takvimi olmayan odada hücreler sıfır genişlikte)
            yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("BAK"),3,"raidBoard: istasyonlar işaretli");
            Assert.IsTrue(TutorialAnchor.TryRect(TutorialTargets.RaidStations,out var stations)&&stations.width>1,"istasyon panelinin çapası ekranda");
            (string name,int unit,int x,int y,Corrigible.Game.Raid.RaidWorldLabel label)? Guide(){foreach(var l in tab.VisibleLabels)if(l.name=="Guide tab")return l;return null;}
            float Scale()=>Guide() is var g&&g.HasValue?g.Value.label.Box.transform.localScale.x:1f;
            // Notlar okunurken tahta girdi almaz
            string sig=Baskin.Signature(raid.State);int refused=raid.GuideRefusals;
            yield return ClickTile(raid,3,0);yield return BoardPlayKit.PressKey(Key.Tab);yield return BoardPlayKit.PressKey(Key.Enter);raid.Retreat();
            Assert.IsNull(raid.SelectedUnit,"tahta notu açıkken seçim yok");Assert.AreEqual(sig,Baskin.Signature(raid.State));Assert.IsFalse(raid.Current.RetreatArmed,"geri çekilme sorulmadı");
            Assert.GreaterOrEqual(raid.GuideRefusals-refused,3,"tık, Tab ve Enter reddedildi");
            yield return RaidOk();Assert.AreEqual("raidIntent",Tutor.CurrentStepId);Assert.IsNull(Tutor.FirstNoteId,"eğitim odasında başta ilk kez notu yok");
            yield return RaidOk();Assert.AreEqual("raidScript",Tutor.CurrentStepId);
            var opened=new System.Collections.Generic.List<string>();var steps=TutorialRoom.Script;bool undoTried=false;
            for(int i=0;i<steps.Count;i++)
            {
                var s=steps[i];yield return FacilityPlayKit.Settle(raid,"adım "+i);
                while(Tutor.FirstNoteId!=null){opened.Add(Tutor.FirstNoteId);yield return RaidOk();}
                Assert.AreEqual(i,TutorialRoom.Progress(raid.State),"adım "+i);
                yield return BoardPlayKit.WaitFor(()=>Title()==Loc.T(PlanningTutorialFlow.ScriptNotes[i].Title),3,"adım "+i+": notun başlığı ("+Title()+")");
                StringAssert.EndsWith(">"+Loc.T(PlanningTutorialFlow.ScriptNotes[i].Body),Body(),"adım "+i);
                if(s.IsEnd)
                {
                    yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("EMRİ İLET"),3,"adım "+i+": EMRİ İLET işaretli");
                    var anyone=raid.State.Units.First(u=>Baskin.IsSpecialist(u)&&Baskin.OnBoard(u));refused=raid.GuideRefusals;
                    yield return ClickTile(raid,anyone.X,anyone.Y);Assert.AreEqual(refused+1,raid.GuideRefusals,"adım "+i+": tur sonunda seçim reddedilir");
                    yield return BoardPlayKit.PressKey(Key.Enter);Assert.IsFalse(raid.Current.EndConfirm,"hakkı duran kimse yok: onay sorulmaz");
                    yield return BoardPlayKit.WaitFor(()=>!raid.Executing&&!raid.Busy,20,"adım "+i+": makine evresi bitmedi");
                    continue;
                }
                var unit=TutorialRoom.UnitOf(raid.State,s);var other=raid.State.Units.Where(v=>Baskin.IsSpecialist(v)&&Baskin.OnBoard(v)&&v!=unit).OrderBy(v=>v==raid.SelectedUnit?1:0).FirstOrDefault();
                if(raid.SelectedUnit!=unit)
                {
                    yield return BoardPlayKit.WaitFor(()=>Guide() is var g&&g.HasValue&&(g.Value.x,g.Value.y)==(unit.X,unit.Y),3,"adım "+i+": SEÇ sekmesi uzmanın taşında");
                    Assert.AreEqual(Loc.T("SEÇ"),Guide().Value.label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text);
                    if(other!=null)
                    {
                        refused=raid.GuideRefusals;var held=raid.SelectedUnit;yield return ClickTile(raid,other.X,other.Y);
                        Assert.AreEqual(refused+1,raid.GuideRefusals,"adım "+i+": başka uzman");Assert.AreSame(held,raid.SelectedUnit,"adım "+i+": seçim değişmez");
                        float peak=1f;for(float until=Time.realtimeSinceStartup+.5f;Time.realtimeSinceStartup<until;){yield return null;peak=Mathf.Max(peak,Scale());}
                        Assert.Greater(peak,1.1f,"adım "+i+": sekme nabız attı");Assert.AreEqual(1f,Scale(),.001f,"nabız bitti");
                    }
                    // İnceleme (21 Aralık 2026): Tab kilidin kabul ettiği uzmana gider, yoklama ret sayılmaz (adımların yarısında Tab, yarısında tık)
                    if(i%2==0){refused=raid.GuideRefusals;yield return BoardPlayKit.PressKey(Key.Tab);Assert.AreEqual(refused,raid.GuideRefusals,"adım "+i+": Tab ret sayılmaz");}
                    else yield return ClickTile(raid,unit.X,unit.Y);
                    Assert.AreSame(unit,raid.SelectedUnit,"adım "+i+": uzman seçildi");
                }
                if(!undoTried&&raid.State.Units.Any(v=>v.Side=='p'&&v.Moved)){undoTried=true;refused=raid.GuideRefusals;sig=Baskin.Signature(raid.State);
                    yield return BoardPlayKit.PressKey(Key.Z);Assert.AreEqual(refused+1,raid.GuideRefusals,"geri alma reddedilir");Assert.AreEqual(sig,Baskin.Signature(raid.State));}
                refused=raid.GuideRefusals;yield return BoardPlayKit.PressKey(Key.Enter);Assert.AreEqual(refused+1,raid.GuideRefusals,"adım "+i+": erken emir");Assert.IsFalse(raid.Executing);
                if(s.Kind==TutorialRoom.Step.Exit)
                {
                    // 22 Aralık 2026: kapıya basan kapıda durur; rehber kartın ilk satırındaki Çık'ı gösterir, satıra tık kişiyi çıkarır
                    yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("ÇIKIŞ"),3,"adım "+i+": Çık işaretli");
                    Assert.IsTrue(Baskin.CanEnterGate(raid.State,unit),"adım "+i+": kişi kapıda");Assert.IsFalse(unit.Out,"adım "+i+": kendiliğinden çıkmadı");
                    Assert.AreEqual(Loc.T("Çık"),raid.Current.ExitRow?.Text,"adım "+i+": kartta Çık satırı");
                    var card=Object.FindFirstObjectByType<RaidPersonCardView>();
                    var rows=(RaidPersonRowView[])typeof(RaidPersonCardView).GetField("rows",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(card);
                    Assert.IsTrue(rows[0].gameObject.activeInHierarchy&&rows[0].Button.interactable,"adım "+i+": Çık satırı tıklanır");
                    rows[0].Button.onClick.Invoke();yield return FacilityPlayKit.Settle(raid,"adım "+i+" sonrası");
                    Assert.IsTrue(unit.Out,"adım "+i+": Çık ile çıktı");Assert.AreEqual(i+1,TutorialRoom.Progress(raid.State),"adım "+i+" oynandı");
                    continue;
                }
                if(s.Kind==TutorialRoom.Step.Ability)
                {
                    // Kayıt 28: baskında tuş göstergesi yok; işaret yalnız YETENEK (Q tuşu yine çalışır)
                    yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible&&Tutor.Pointer.Label==Loc.T("YETENEK"),3,"adım "+i+": yetenek işaretli");
                    yield return BoardPlayKit.PressKey(Key.Q);Assert.IsTrue(raid.Armed,"adım "+i+": yetenek kipi");
                }
                yield return BoardPlayKit.WaitFor(()=>Guide() is var g&&g.HasValue&&(g.Value.x,g.Value.y)==(s.X,s.Y),3,"adım "+i+": sekme hedef karede");
                int wx=(s.X+1)%Baskin.N;if((wx,s.Y)==(unit.X,unit.Y))wx=(wx+1)%Baskin.N;
                sig=Baskin.Signature(raid.State);refused=raid.GuideRefusals;yield return ClickTile(raid,wx,s.Y);
                Assert.AreEqual(sig,Baskin.Signature(raid.State),"adım "+i+": başka kare işlemez");Assert.GreaterOrEqual(raid.GuideRefusals,refused+1,"adım "+i+": başka kare reddedildi");
                if(s.Kind==TutorialRoom.Step.Ability&&!raid.Armed){yield return BoardPlayKit.PressKey(Key.Q);Assert.IsTrue(raid.Armed);}
                yield return ClickTile(raid,s.X,s.Y);yield return FacilityPlayKit.Settle(raid,"adım "+i+" sonrası");
                Assert.AreEqual(i+1,TutorialRoom.Progress(raid.State),"adım "+i+" oynandı");
            }
            Assert.AreEqual("won",raid.State.Phase,"senaryo kazanılır");
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId=="result",8,"sonuç adımı (adım "+Tutor.CurrentStepId+")");Assert.IsNull(raid.GuideGate,"senaryo bitti: kapı kalktı");
            Debug.Log("[PlanningTutorialPlayTests] eğitim odasında açılan ilk kez notları: "+string.Join(", ",opened));
            // Senaryo notları iki dilde baskının notunda en çok dört satır
            var bad=new System.Collections.Generic.List<string>();
            foreach(var lang in new[]{DeskLang.Tr,DeskLang.En})
            {
                DeskLoc.Instance.SetLanguage(lang);yield return BoardPlayKit.Frames(2);var body=F<TMP_Text>(RaidNote,"body");
                foreach(var (title,text) in PlanningTutorialFlow.ScriptNotes)
                {
                    RaidNote.Show(new TutorialNoteData{Head=Loc.T("REHBER"),Step=Loc.F("ADIM {0}/{1}",PlanningTutorialFlow.ScriptIndex+1,PlanningTutorialFlow.Steps.Length),Title=Loc.T(title),Body=Loc.T(text),ShowOk=false,Skip=Loc.T("EĞİTİMİ BİTİR")},false);
                    body.ForceMeshUpdate();if(body.textInfo.lineCount>4)bad.Add(lang+" · "+title+": "+body.textInfo.lineCount+" satır");
                    var t=F<TMP_Text>(RaidNote,"title");t.ForceMeshUpdate();if(t.textInfo.lineCount>1)bad.Add(lang+" · "+title+": başlık "+t.textInfo.lineCount+" satır");
                    Rect box=OnScreen(RaidNote);if(box.yMin< -1||box.yMax>Screen.height+1)bad.Add(lang+" · "+title+": not ekrandan taşıyor");
                }
            }
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            Assert.IsEmpty(bad,string.Join("\n",bad));
        }

        [UnityTest] public IEnumerator Result_WithARealMouse_ButtonsAndBoardDoNothing_TheGuideClosesAndTheCardOpensTheReport()
        {
            var sim=BoardPlayKit.Sim;Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(PlainFirstRaid(sim).Id).Ok);
            yield return BoardPlayKit.WaitFor(()=>Tutor.CurrentStepId=="raidBoard"&&RaidNoteOpen,12,"baskının notu açılmadı");
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();yield return FacilityPlayKit.Settle(raid,"sonuç");var dim=Object.FindFirstObjectByType<RaidOutcomeDim>();var canvas=dim.GetComponent<Canvas>();Assert.IsFalse(canvas.enabled,"baskın sürerken karartma yok");
            raid.Retreat();raid.Retreat();yield return BoardPlayKit.WaitFor(()=>raid.Current.Finished&&Tutor.CurrentStepId=="result"&&RaidNoteOpen&&Tutor.Pointer.Visible,8,"geri çekilmenin sonucu (adım "+Tutor.CurrentStepId+")");
            yield return BoardPlayKit.WaitSeconds(1f);var shade=F<RaidOutcomeShade>(dim,"shade");Assert.IsTrue(canvas.enabled);Assert.AreEqual((1f,1f),(shade.Dark,shade.Opening),"kararma ve açılış bitti");
            foreach(var over in new Component[]{RaidNote,Tutor.Pointer})Assert.Greater(over.GetComponentInParent<Canvas>().rootCanvas.sortingOrder,canvas.sortingOrder,over.name+" karartmanın üstünde");

            // Ek5-E12b: çerçeve ve BURAYA BAS kartın düğmesinde, ekranın içinde; sekme kartın yazılarını örtmez
            var card=raid.Hud.ResultCard;var go=F<Button>(card,"go");Rect box=OnScreen(go),mark=Tutor.Pointer.Target,tab=OnScreen(F<RectTransform>(Tutor.Pointer,"tag")),screen=new Rect(0,0,Screen.width,Screen.height);
            Assert.Less(Vector2.Distance(box.min,mark.min)+Vector2.Distance(box.max,mark.max),1,"işaretlenen düğme "+mark+" / "+box);Assert.AreEqual(Loc.T("BURAYA BAS"),Tutor.Pointer.Label);foreach(var r in new[]{mark,tab})Assert.IsTrue(screen.Contains(r.min)&&screen.Contains(r.max),"ekranda "+r);
            foreach(var text in card.GetComponentsInChildren<TMP_Text>(false)){Vector2 lo=text.transform.TransformPoint(text.textBounds.min),hi=text.transform.TransformPoint(text.textBounds.max);Assert.IsFalse(tab.Overlaps(Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y)),"sekme örtüyor: "+text.text);}

            string Look(){var vm=raid.Current;return string.Join(" ",vm.OpenPanel??"-",vm.Paused,vm.RetreatArmed,vm.EndConfirm,vm.FieldLog!=null,raid.Selected,raid.State.Phase,raid.State.Log.Count,raid.LabelFocus.ShowAllOrders,raid.LabelFocus.HoverTile,Tutor.CurrentStepId,raid.Board!=null);}
            string before=Look();var record=BoardPlayKit.Snapshot();var top=F<RaidTopButtonsView>(raid.Hud,"topButtons");Assert.IsTrue(top.gameObject.activeInHierarchy);
            foreach(var name in new[]{"log","rules","retreat","orders"})
            {
                var button=F<Component>(top,name);Assert.IsTrue(button.gameObject.activeInHierarchy,name+" görünür");var at=OnScreen(button).center;
                Assert.IsFalse(BoardPlayKit.RaycastAll(at).Any(h=>h.gameObject.transform.IsChildOf(top.transform)),name+": imleç almaz");
                yield return BoardPlayKit.LeftClick(at);Assert.AreEqual(before,Look(),name+" tıklandı");
            }
            foreach(var key in new[]{Key.L,Key.F1,Key.LeftAlt,Key.Tab,Key.Digit1,Key.Q,Key.Z,Key.Escape}){yield return BoardPlayKit.PressKey(key);Assert.AreEqual(before,Look(),key+" basıldı");}
            var tile=(Vector2)raid.Board.Camera.WorldToScreenPoint(Corrigible.Game.Raid.RaidBoard3D.W(4,4));Assert.IsFalse(BoardPlayKit.RaycastAll(tile).Any(h=>h.module is GraphicRaycaster),"tahtanın bu noktasında arayüz yok");yield return BoardPlayKit.LeftClick(tile);Assert.AreEqual(before,Look(),"tahta tıklandı");
            yield return BoardPlayKit.RightDrag(tile,Vector2.zero,0);Assert.AreEqual(before,Look(),"sağ tık");Assert.AreEqual(record,BoardPlayKit.Snapshot());

            var skip=F<Button>(RaidNote,"skip");yield return BoardPlayKit.LeftClick(OnScreen(skip).center);Assert.IsTrue(Tutor.Active,"ilk tıklama yalnız sorar");
            yield return BoardPlayKit.LeftClick(OnScreen(skip).center);Assert.IsFalse(Tutor.Active,"EĞİTİMİ BİTİR");Assert.IsTrue(Tutor.GuideDone);Assert.IsFalse(skip.gameObject.activeInHierarchy);
            Assert.IsTrue(raid.Current.Finished&&canvas.enabled,"sonuç ekranı sürer");
            yield return BoardPlayKit.LeftClick(OnScreen(go).center);
            yield return BoardPlayKit.WaitFor(()=>Object.FindFirstObjectByType<LiveRaidDataSource>()==null,10,"sonuç kartının düğmesi baskını kapatmadı");Assert.IsNull(Object.FindFirstObjectByType<RaidOutcomeDim>());
            // İnceleme (Ö7): rehber baskında geçildi; masada açılan İLK KEZ notu masanın işaretçisini kullanır (biten rehberin donmuş baskın
            // bayrağı okunmaz, tahta yokken hata yok)
            UnityEditor.SessionState.SetBool(FirstTimeNotes.OnKey,true);var operation=BoardPlayKit.Find<SiginakOperation>();
            yield return BoardPlayKit.WaitFor(()=>operation.ReportOpen,8,"operasyon raporu inmedi");yield return BoardPlayKit.WaitSeconds(1.2f);
            yield return BoardPlayKit.PressKey(Key.Enter);yield return BoardPlayKit.WaitFor(()=>!operation.ReportOpen,4,"rapor dosyalanmadı");
            for(int day=0;day<8&&Tutor.FirstNoteId==null;day++){yield return QuickClose();yield return BoardPlayKit.WaitSeconds(.4f);}
            var first=Tutor.FirstNoteId;Assert.IsNotNull(first,"masada İLK KEZ notu açılmadı (gün "+BoardPlayKit.Sim.S.Day+")");Log("baskında geçilen rehberden sonra · "+first);
            yield return BoardPlayKit.WaitFor(()=>NoteShown,4,first+": masanın notu görünmedi");
            Assert.AreEqual(FirstTimeNotes.Find(first).Title(Tutor.FirstTime.Context),F<TMP_Text>(Note,"title").text,first+": masanın notu İLK KEZ notunu yazar");
            if(FirstTimeNotes.Find(first).TargetFor(Tutor.FirstTime.Context)!=null)
            {
                yield return BoardPlayKit.WaitFor(()=>Tutor.Pointer.Visible,3,first+": işaretçi yok");Assert.IsFalse(Tutor.Pointer.RaidLayout,first+": işaretçi masanın ailesinde");
            }
        }
        /// <summary>
        /// Öğretici Ö1: rehbersiz (ya da bu özellikten önceki: denge kopyasında guidedCampaign yok, 0) kayda rehber dayatılmaz; yeni harekâtın açılışı
        /// (BAŞLA'dan önce) kayıtlı harekâtın rehber dosyasını ezmez.
        /// </summary>
        [UnityTest] public IEnumerator UnguidedSave_HasNoGuide_AndNewOpeningDoesNotOverwriteProgressBeforeStart()
        {
            // Rehbersiz kayıt: tesis izi dengeyle uyuşur (öğretici odadan beri rehberli izin eki "t1" var; inceleme, 21 Aralık 2026)
            BoardPlayKit.Sim.Record.balance.guidedCampaign=0;BoardPlayKit.Sim.Record.facility=FacilityMaps.FingerprintFor(BoardPlayKit.Sim.Record.balance);BoardPlayKit.Game.Save();
            yield return BoardPlayKit.ContinueDesk();yield return BoardPlayKit.Frames(3);Assert.IsFalse(Tutor.Active);Assert.AreEqual(0,BoardPlayKit.Sim.B.guidedCampaign);
            var saved=BoardPlayKit.Sim.Record;GuideStore.Save(saved,new GuideStore.Progress{step="board",index=2});
            BoardPlayKit.Game.NewGame(82);yield return BoardPlayKit.Frames(3);Assert.IsTrue(BoardPlayKit.Game.StoryHold);
            Assert.AreEqual("board",GuideStore.Load(saved)?.step,"açılışta devam seçeneği henüz kararlaştırılmadı");
        }
        [UnityTest] public IEnumerator Guide_IsReadableInBothLanguages_AndEscapeKeepsTheBoardBackAction()
        {
            foreach(var lang in new[]{DeskLang.Tr,DeskLang.En})
            {
                DeskLoc.Instance.SetLanguage(lang);yield return BoardPlayKit.WaitSeconds(.3f);var text=F<TMP_Text>(Note,"body");text.ForceMeshUpdate();Assert.IsFalse(text.isTextOverflowing);Assert.GreaterOrEqual(text.fontSize,14);
                var corners=new Vector3[4];F<RectTransform>(Note,"card").GetWorldCorners(corners);foreach(var p in corners){Assert.That(p.x,Is.InRange(-1f,Screen.width+1f));Assert.That(p.y,Is.InRange(-1f,Screen.height+1f));}
            }
            BoardPlayKit.Presenter.Show();yield return BoardPlayKit.WaitSeconds(.8f);Assert.IsFalse(Tutor.HandleEscape());Assert.IsTrue(BoardPlayKit.Presenter.HandleEscape());Assert.IsTrue(Tutor.Active);
        }
    }

    public sealed class FacilityPlanningTutorialPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown() => BoardPlayKit.TearDown();

        [UnityTest] public IEnumerator FirstWing_OpensWithTheSpecialistNote()
        {
            yield return BoardPlayKit.LoadDesk(tutorial:true);
            var sim=BoardPlayKit.Sim;
            var wing=PlanningTutorialPlayTests.PlainFirstRaid(sim);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(wing.Id).Ok);Assert.IsFalse(sim.S.Raid.Params.Tutorial,"ikinci deneme: kanadın odası");
            yield return BoardPlayKit.WaitFor(()=>Object.FindFirstObjectByType<LiveRaidDataSource>()?.State?.Room!=null,12,"ilk tesis odası yüklenmedi");
            var tutor=Object.FindFirstObjectByType<SiginakTutorial>();
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raidBoard",5,"rehber tesis tahtasına geçmedi");
            yield return BoardPlayKit.WaitFor(()=>tutor.RaidNote!=null&&tutor.RaidNote.gameObject.activeInHierarchy,5,"baskının notu açılmadı");
            T On<T>(string n)=>(T)typeof(RaidGuideNoteView).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tutor.RaidNote);
            var body=On<TMP_Text>("body");var ok=On<UnityEngine.UI.Button>("ok");
            // Gövdenin yazısı satır adımı etiketiyle başlar (RaidGuideNoteView.Show)
            void Reads(string expected,string what)=>StringAssert.EndsWith(">"+expected,body.text,what);
            string Step(string id)=>PlanningTutorialFlow.BodyText(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)],sim);
            // Ek 5 (Ek5-E8b, Ek5-S85 b): tek oda saldırı odası, bölge olayı ilk turdan tahtada; önce tahta notu, SONRAKİ'den sonra "ilk kez" notları
            // (BÖLGE OLAYI ve öbürleri, öncelik sırasıyla) açılır, her biri ANLADIM ile kapanır, adım raidIntent'te kalır; sonra onun notu.
            yield return BoardPlayKit.Frames(5);Assert.IsNull(tutor.FirstNoteId,"ilk kez notları tahta notunu bekler");Reads(Step("raidBoard"),"önce tahta notu");
            ok.onClick.Invoke();yield return BoardPlayKit.Frames(2);Assert.AreEqual("raidIntent",tutor.CurrentStepId);
            var opened=new System.Collections.Generic.List<string>();float until=Time.realtimeSinceStartup+6f;
            yield return BoardPlayKit.WaitFor(()=>tutor.FirstNoteId!=null,3,"saldırı odasında ilk kez notu açılmadı");
            while(Time.realtimeSinceStartup<until&&tutor.FirstNoteId!=null)
            {
                var first=PlanningTutorialFlow.FirstNotes.First(n=>n.Id==tutor.FirstNoteId);
                Reads(Loc.T(first.Body),first.Id+": ilk kez notunun metni");Assert.AreEqual(Loc.T("ANLADIM"),On<TMP_Text>("okLabel").text);
                opened.Add(first.Id);ok.onClick.Invoke();yield return BoardPlayKit.Frames(2);
            }
            Debug.Log("[FacilityPlanningTutorialPlayTests] tahta notundan sonra açılan ilk kez notları: "+string.Join(", ",opened));
            CollectionAssert.Contains(opened,"firstHazard","saldırı odasında bölge olayı ilk turdan");
            Assert.AreEqual("raidIntent",tutor.CurrentStepId,"ilk kez notları adımı ilerletmez");
            Reads(Step("raidIntent"),"sonra niyet notu");

            // EMRİ İLET adımına dek oyna: emir verilince, makineler oynarken not EMRİ İLET'te kalır ve düğmenin işareti gizlenir; hedef adımı ve
            // yeni ilk kez notu ancak sıra dönünce gelir
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();ok.onClick.Invoke();yield return FacilityPlayKit.Settle(raid,"rehber");
            var mover=raid.State.Units.First(u=>Baskin.IsSpecialist(u)&&Baskin.CanMove(raid.State,u));raid.Select(FacilityPlayKit.Letter(mover));
            var tile=TutorialTargets.MoveHint(raid.State,mover).Value;raid.Move(new Vector2Int(tile.X,tile.Y));yield return FacilityPlayKit.Settle(raid,"yürüyüş");
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raidAbility"&&tutor.FirstNoteId==null,3,"yetenek adımı (adım "+tutor.CurrentStepId+", ilk kez "+tutor.FirstNoteId+")");
            ok.onClick.Invoke();yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raidTurn"&&tutor.Pointer.Visible,3,"EMRİ İLET işaretli");
            raid.Select(FacilityPlayKit.Letter(mover));ConfirmTakesTheCorner(tutor,raid);
            raid.EndTurn();if(raid.Current.EndConfirm)raid.EndTurn();Assert.IsTrue(raid.Executing,"makine evresi başladı");int frames=0;string early=null;
            for(until=Time.realtimeSinceStartup+20f;raid.Executing&&Time.realtimeSinceStartup<until;)
            {
                yield return null;if(!raid.Executing)break;
                frames++;if(tutor.CurrentStepId!="raidTurn"||tutor.FirstNoteId!=null||tutor.Pointer.Visible||!body.text.EndsWith(">"+Step("raidTurn")))early??=tutor.CurrentStepId+" "+tutor.FirstNoteId+" işaret "+tutor.Pointer.Visible;
            }
            Assert.IsFalse(raid.Executing,"makine evresi bitti");Assert.Greater(frames,0);Assert.IsNull(early,"makineler oynarken rehber bekler (görülen: "+early+")");
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raidTarget",3,"sıra dönünce hedef adımı");
        }

        static T On<T>(object view,string field)=>(T)view.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);

        /// <summary>Emrin onayı (Ek5-E10) açıldığı karede sağ alttaki notun yerini alır; rehberin çerçevesi onun EMRİ İLET'ine geçer, sekmesi (panelin satırlarını örterdi)
        /// kapanır. Vazgeçince not, çerçeve ve sekme aynı karede döner.</summary>
        static void ConfirmTakesTheCorner(SiginakTutorial tutor,LiveRaidDataSource raid)
        {
            Rect Frame()=>On<Rect>(tutor.Pointer,"target");bool Tab()=>On<RectTransform>(tutor.Pointer,"tag").gameObject.activeSelf;bool Note()=>tutor.RaidNote.gameObject.activeSelf;
            Assert.IsTrue(SiginakTutorial.NoteOnRight(raid.Current,false),"kişi seçili: not sağ altta");var button=Frame();Assert.IsTrue(Note()&&Tab());
            raid.EndTurn();Assert.IsTrue(raid.Current.EndConfirm);Assert.IsFalse(Note(),"not onayın altında kalmaz");
            On<UnityEngine.UI.Button>(On<RaidConfirmPanelView>(raid.Hud,"endConfirm"),"ok").GetComponent<TutorialAnchor>().ScreenRect(out var ok);Assert.AreNotEqual(button,ok);Assert.AreEqual(ok,Frame(),"çerçeve panelin düğmesinde");Assert.IsFalse(Tab());
            raid.Cancel();Assert.IsTrue(Note(),"vazgeçince not döner");Assert.AreEqual(button,Frame());Assert.IsTrue(Tab());
        }

        /// <summary>Makineler oynarken SONRAKİ ya da ANLADIM: not kapanır; sıradaki not (adımın ya da "ilk kez") ancak sıra dönünce açılır (Ek5-V212).</summary>
        [UnityTest] public IEnumerator NextPressedWhileMachinesPlay_ClosesTheNote_AndTheNextOneWaits()
        {
            yield return BoardPlayKit.LoadDesk(tutorial:true);var sim=BoardPlayKit.Sim;
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(PlanningTutorialPlayTests.PlainFirstRaid(sim).Id).Ok);
            var tutor=Object.FindFirstObjectByType<SiginakTutorial>();
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raidBoard"&&tutor.RaidNote!=null&&tutor.RaidNote.gameObject.activeInHierarchy,12,"baskının tahta notu açılmadı");
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();var note=tutor.RaidNote;var ok=On<UnityEngine.UI.Button>(note,"ok");
            IEnumerator PressDuringMachines(string what)
            {
                yield return FacilityPlayKit.Settle(raid,what);raid.EndTurn();if(raid.Current.EndConfirm)raid.EndTurn();
                yield return BoardPlayKit.Frames(3);Assert.IsTrue(raid.Executing,what+": makine evresi başladı");Assert.IsTrue(ok.gameObject.activeInHierarchy,what+": not evre boyunca açık");
                ok.onClick.Invoke();Assert.IsFalse(note.gameObject.activeSelf,what+": basınca not kapanır");int frames=0;string early=null;
                for(float until=Time.realtimeSinceStartup+20f;raid.Executing&&Time.realtimeSinceStartup<until;)
                {
                    yield return null;if(!raid.Executing)break;
                    frames++;if(note.gameObject.activeSelf||tutor.FirstNoteId!=null||tutor.Pointer.Visible||raid.Board.GuideTabBounds!=null)early??=tutor.CurrentStepId+" "+tutor.FirstNoteId;
                }
                Assert.IsFalse(raid.Executing,what+": makine evresi bitti");Assert.Greater(frames,0);Assert.IsNull(early,what+": makineler oynarken yeni not açılmaz (görülen: "+early+")");
                yield return BoardPlayKit.WaitFor(()=>note.gameObject.activeInHierarchy,3,what+": sıra dönünce sıradaki not");
            }
            yield return PressDuringMachines("SONRAKİ");Assert.AreEqual("raidIntent",tutor.CurrentStepId,"basış sayıldı");string first=tutor.FirstNoteId;Assert.IsNotNull(first,"tahta notu onaylandı: sıra ilk kez notunda");
            yield return PressDuringMachines("ANLADIM");Assert.AreEqual("raidIntent",tutor.CurrentStepId,"ilk kez notu adımı ilerletmez");Assert.AreNotEqual(first,tutor.FirstNoteId,"görülen not geri gelmez");
            Debug.Log("[FacilityPlanningTutorialPlayTests] makine evresinde kapatılan ilk kez notu: "+first+"; ardından: "+(tutor.FirstNoteId??tutor.CurrentStepId));
        }

        /// <summary>Kartsız rehber (<see cref="TutorialFlow"/>) de baskında baskının notunu kullanır; baskın makine evresinde kaybedilirken "raid"de kalır, sonuç notu evre
        /// bitince gelir (Core sonucu canlandırmadan önce yazar). EĞİTİMİ BİTİR rehberi kapatır ve notu bırakır.</summary>
        [UnityTest] public IEnumerator CardlessGuide_WritesOnTheRaidNote_AndWaitsForTheMachines()
        {
            yield return BoardPlayKit.LoadDesk(tutorial:true);
            // Kartsız harekât yalnız denge kopyasında (asset değişmez); rehberin tercihi sökümde geri yazılır
            PlayerPrefs.SetInt(SiginakTutorial.DoneKey,0);BoardPlayKit.OverrideBalance(b=>b.planningBoardEnabled=false);
            BoardPlayKit.Game.NewGame(BoardPlayKit.DefaultSeed);yield return BoardPlayKit.PassBriefing();
            var sim=BoardPlayKit.Sim;Assert.IsNull(sim.Board,"kartsız harekât");var tutor=Object.FindFirstObjectByType<SiginakTutorial>();Assert.AreEqual("intro",tutor.CurrentStepId);
            yield return BoardPlayKit.WaitFor(()=>On<CanvasGroup>(tutor.Note,"group").alpha>.99f,4,"masada masanın notu");On<UnityEngine.UI.Button>(tutor.Note,"ok").onClick.Invoke();
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id).Ok);
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="raid"&&tutor.RaidNote!=null&&tutor.RaidNote.gameObject.activeInHierarchy,12,"baskının notu açılmadı (adım "+tutor.CurrentStepId+")");
            var raid=Object.FindFirstObjectByType<LiveRaidDataSource>();var note=tutor.RaidNote;Assert.AreSame(raid.Hud.GuideNote,note);yield return FacilityPlayKit.Settle(raid,"kartsız rehber");yield return BoardPlayKit.WaitSeconds(.4f);
            TutorialStep Step(string id)=>TutorialFlow.Steps.First(x=>x.Id==id);string Title()=>On<TMP_Text>(note,"title").text;
            Assert.AreEqual(Loc.T("REHBER"),On<TMP_Text>(note,"head").text);Assert.AreEqual(Loc.F("ADIM {0}/{1}",System.Array.IndexOf(TutorialFlow.Steps,Step("raid"))+1,TutorialFlow.Count),On<TMP_Text>(note,"step").text);
            Assert.AreEqual(Loc.T(Step("raid").Title),Title());StringAssert.EndsWith(">"+TutorialFlow.BodyText(Step("raid"),sim),On<TMP_Text>(note,"body").text);
            Assert.Less(On<CanvasGroup>(tutor.Note,"group").alpha,.01f,"masanın notu gizli");Assert.IsFalse(On<UnityEngine.UI.Button>(note,"ok").gameObject.activeSelf,"bekleme adımı: yalnız EĞİTİMİ BİTİR");
            // Son telsiz istasyonu yıkılır: Core sonucu evrenin başında yazar, not canlandırma bitene dek yerinde kalır
            FacilityPlayKit.Calm(raid);var stations=Baskin.Stations(raid.State);foreach(var st in stations.Skip(1))Baskin.CellAt(raid.State,st.X,st.Y).O=null;stations[0].O.Hp=1;
            var spot=FacilityPlayKit.FreeNeighbor(raid.State,new Baskin.Pt(stations[0].X,stations[0].Y),true);var bot=FacilityPlayKit.AddMachine(raid,"bakim",spot.X,spot.Y);bot.Order=1;
            bot.Intent=new Baskin.Intent{Kind="melee",Dir=System.Array.FindIndex(Baskin.Dirs,d=>spot.X+d[0]==stations[0].X&&spot.Y+d[1]==stations[0].Y)};
            raid.EndTurn();if(raid.Current.EndConfirm)raid.EndTurn();Assert.IsTrue(raid.Executing,"makine evresi başladı");int decided=0;string early=null;
            for(float until=Time.realtimeSinceStartup+20f;raid.Executing&&Time.realtimeSinceStartup<until;)
            {
                yield return null;if(!raid.Executing)break;
                if(raid.State.Phase=="lost")decided++;if(tutor.CurrentStepId!="raid"||Title()!=Loc.T(Step("raid").Title))early??=tutor.CurrentStepId+" "+Title();
            }
            Assert.IsFalse(raid.Executing,"makine evresi bitti");Assert.Greater(decided,0,"sonuç canlandırma sürerken yazılı");Assert.IsNull(early,"makineler oynarken rehber bekler (görülen: "+early+")");
            yield return BoardPlayKit.WaitFor(()=>tutor.CurrentStepId=="result"&&note.gameObject.activeInHierarchy&&Title()==Loc.T(Step("result").Title),5,"evre bitince sonuç notu (adım "+tutor.CurrentStepId+")");
            On<UnityEngine.UI.Button>(note,"skip").onClick.Invoke();Assert.IsFalse(tutor.Active,"EĞİTİMİ BİTİR");Assert.IsTrue(SiginakTutorial.Done);Assert.IsFalse(note.gameObject.activeSelf);Assert.IsTrue(tutor.RaidNote is null,"not bırakıldı");
            Debug.Log("[FacilityPlanningTutorialPlayTests] kartsız rehber: sonucu yazılmış evrede notun beklediği kare: "+decided);
        }
    }
}
