using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Corrigible.Desk.Tests
{
    /// <summary>R1–R4 gerçek sahne: kayıtlar test klasöründe; ses kontrolleri bellek içi ayarlarla sınanır.</summary>
    public sealed class EntrancePlayTests
    {
        const string Menu="Assets/Corrigible/Desk/Scenes/Giris.unity";
        TutorialPreferenceScope tutorialPrefs;
        string storage,previousStorage;DeskLang previousLang;EntranceController ctrl;TimeClock clock;SettingsCabinet cabinet;
        static T F<T>(Object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
        static void Click(DeskTarget t)=>t.OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
        static IEnumerator Wait(Func<bool> done,float seconds=12){float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)yield return null;Assert.IsTrue(done(),"beklenen durum oluşmadı");}
        [UnitySetUp] public IEnumerator SetUp()
        {
            tutorialPrefs=new TutorialPreferenceScope();
            previousStorage=UnityEditor.SessionState.GetString(BoardPlayKit.StorageKey,"");storage=Path.Combine(Path.GetTempPath(),"Corrigible-Entrance-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(storage);UnityEditor.SessionState.SetString(BoardPlayKit.StorageKey,storage);previousLang=DeskLoc.Instance.Lang;DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return Load();
        }
        IEnumerator Load(){var a=SceneManager.LoadSceneAsync(Menu,LoadSceneMode.Single);while(!a.isDone)yield return null;yield return null;ctrl=Object.FindFirstObjectByType<EntranceController>();clock=F<TimeClock>(ctrl,"clock");cabinet=F<SettingsCabinet>(ctrl,"cabinet");yield return Wait(()=>ctrl.Ready);yield return null;}
        [UnityTearDown] public IEnumerator TearDown()
        {
            BoardPlayKit.RestoreInput();tutorialPrefs?.Dispose();
            var empty=SceneManager.CreateScene("Entrance-empty-"+Guid.NewGuid().ToString("N"));SceneManager.SetActiveScene(empty);
            foreach(string p in new[]{Menu,BoardPlayKit.DeskScenePath}){var s=SceneManager.GetSceneByPath(p);if(s.IsValid()&&s.isLoaded){var a=SceneManager.UnloadSceneAsync(s);while(a!=null&&!a.isDone)yield return null;}}
            EntranceVeil.Release();yield return null;GameLaunch.Pending=GameLaunch.Mode.None;Cursor.visible=true;DeskLoc.Instance.SetLanguage(previousLang);
            // Önceki değer yoksa anahtar silinir (boş dizgi bırakılmaz; Rev3*FlowTests ve BoardPlayKit gibi; Ek 4 · E2 8bc)
            if(string.IsNullOrEmpty(previousStorage))UnityEditor.SessionState.EraseString(BoardPlayKit.StorageKey);else UnityEditor.SessionState.SetString(BoardPlayKit.StorageKey,previousStorage);
            if(Directory.Exists(storage))Directory.Delete(storage,true);
        }
        /// <summary>
        /// Ek 4 · E1 (K9, K10): damga satırları bitmiş vardiyaların son sekizi (eskiden yeniye, yukarıdan aşağı; az vardiyada alt satırlar boş),
        /// dil değişince satırlar da çevrilir (V. → S.); saatin üç penceresi vardiya numarasının basamakları.
        /// </summary>
        /// <summary>Dolabın SES ve DİL döner düğmelerinin açısı (Ek 4 · K47; E1 8a tokenı).</summary>
        static float Knob=>SiginakTheme.Active.NumberOf("menu.rev6.cabinet.knobDeg",-1);
        [UnityTest] public IEnumerator Card_StampRows_LastEight()
        {
            var rows=F<TMP_Text[]>(clock,"stampRows");var windows=F<TMP_Text[]>(clock,"windows");Assert.AreEqual(8,rows.Length);Assert.AreEqual(3,windows.Length);
            foreach(var lang in new[]{DeskLang.Tr,DeskLang.En})
            {
                DeskLoc.Instance.SetLanguage(lang);clock.ShowCard(93,3,12);yield return null;
                CollectionAssert.AreEqual(Enumerable.Range(86,8).Select(n=>Loc.F("V.{0:000}",n)),rows.Select(r=>r.text),"son sekiz bitmiş vardiya");
                CollectionAssert.AreEqual(new[]{"0","9","4"},windows.Select(w=>w.text),"pencere başına bir basamak (V.094)");
                Assert.AreEqual(Loc.F("V.{0:000}",94),F<TMP_Text>(clock,"cardSummary").text);Assert.AreEqual(Loc.F("özgür {0}/{1}",3,12),F<TMP_Text>(clock,"cardFree").text);
                clock.ShowCard(13,3,12);CollectionAssert.AreEqual(Enumerable.Range(6,8).Select(n=>Loc.F("V.{0:000}",n)),rows.Select(r=>r.text));Assert.IsFalse(F<TMP_Text>(clock,"cardFree").isTextOverflowing);
                clock.ShowCard(5,3,12);CollectionAssert.AreEqual(Enumerable.Range(1,5).Select(n=>Loc.F("V.{0:000}",n)).Concat(new[]{"","",""}),rows.Select(r=>r.text),"az vardiyada alt satırlar boş");
                CollectionAssert.AreEqual(new[]{"0","0","6"},windows.Select(w=>w.text));
            }
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);clock.ShowCard(13,3,12);DeskLoc.Instance.SetLanguage(DeskLang.En);yield return null;Assert.AreEqual("S.013",rows[7].text,"dil değişince satırlar çevrilir");
        }
        [UnityTest] public IEnumerator NewCampaign_RequiresTwoClicksWithSave_AndExpiresWithoutDeletingIt()
        {
            clock.ShowCard(13,3,12);int chosen=0;clock.NewChosen+=()=>chosen++;
            Click(F<DeskTarget>(clock,"stackTarget"));Assert.IsTrue(clock.Armed);Assert.AreEqual(0,chosen);yield return new WaitForSecondsRealtime(.25f);Assert.Less(F<PartDriver>(clock,"clipPart").Value,-69);Assert.IsTrue(F<GameObject>(clock,"voidTag").activeSelf);
            yield return new WaitForSecondsRealtime(4.1f);Assert.IsFalse(clock.Armed);Assert.IsFalse(ctrl.Entering);Assert.AreEqual(0,chosen);
        }
        /// <summary>
        /// Ö-K4 (21 Aralık 2026): kayıt varken iptal onayından sonra boş kartın önüne REHBERLİ / REHBERSİZ fişleri iner; seçilmeden harekât
        /// başlamaz. Deste kutusu fişleri içine aldığından seçim boyunca kapanır; iki fiş gerçek ekran noktasından vurulur; M0'dan açılan
        /// seçim kamerayı saate getirir; geri (Esc / sağ tık) seçimi kapatır, kayıt yerinde kalır, deste yeniden tıklanır.
        /// </summary>
        [UnityTest] public IEnumerator GuideChoice_OpensAfterTheVoidConfirm_AndBackCancelsIt()
        {
            clock.ShowCard(13,3,12);int chosen=0;clock.NewChosen+=()=>chosen++;
            var stack=F<DeskTarget>(clock,"stackTarget");var choice=F<GameObject>(clock,"guideChoice");var deckCol=stack.GetComponent<Collider>();
            Assert.IsFalse(choice.activeSelf,"seçim kapalı başlar");
            Click(stack);Assert.IsTrue(clock.Armed);Assert.IsFalse(clock.Choosing);
            Click(stack);Assert.IsFalse(clock.Armed);Assert.IsTrue(clock.Choosing);Assert.AreEqual(0,chosen,"seçilmeden harekât başlamaz");Assert.IsFalse(ctrl.Entering);
            Assert.IsTrue(choice.activeSelf);Assert.IsFalse(deckCol.enabled,"deste kutusu seçim boyunca kapalı");
            Assert.AreEqual("Clock",F<object>(ctrl,"where").ToString(),"M0'dan açılan seçim kamerayı saate getirir");
            yield return new WaitForSecondsRealtime(1.2f);Physics.SyncTransforms();var view=Camera.main;
            foreach(var n in new[]{"guidedTarget","unguidedTarget"})
            {
                var t=F<DeskTarget>(clock,n);var sp=view.WorldToScreenPoint(t.GetComponent<Collider>().bounds.center);
                Assert.IsTrue(sp.x>0&&sp.x<Screen.width&&sp.y>0&&sp.y<Screen.height,n+" ekranda");
                Assert.IsTrue(Physics.Raycast(view.ScreenPointToRay(sp),out var hit,50f),n+" vurulmadı");Assert.AreSame(t.gameObject,hit.collider.gameObject,n+" kendi noktasından vurulur");
            }
            var g=F<DeskTarget>(clock,"guidedTarget");var u=F<DeskTarget>(clock,"unguidedTarget");
            Assert.AreEqual(Loc.T("REHBERLİ"),g.HoverTitle);Assert.AreEqual(Loc.T("REHBERSİZ"),u.HoverTitle);Assert.IsNotEmpty(g.Line2);Assert.IsNotEmpty(u.Line2);
            Assert.AreEqual(Loc.T("REHBERLİ\nADIM ADIM"),F<TMP_Text>(clock,"guidedText").text);Assert.IsFalse(F<TMP_Text>(clock,"unguidedText").isTextOverflowing);
            ctrl.GetType().GetMethod("Back",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ctrl,null);
            Assert.IsFalse(clock.Choosing);Assert.IsFalse(choice.activeSelf);Assert.IsTrue(deckCol.enabled,"deste yeniden tıklanır");Assert.AreEqual(0,chosen);Assert.IsFalse(ctrl.Entering);Assert.IsTrue(clock.HasCard,"geri almak kaydı silmez");
        }
        /// <summary>Ö-K4, Ö-K5: REHBERSİZ fişi harekâtı rehbersiz başlatır; seçim kaydın dengesine yazılır, menünün niyeti yüklemeden sonra sıfırlanır.</summary>
        [UnityTest] public IEnumerator UnguidedSlip_StartsAnUnguidedCampaign()
        {
            Assert.IsFalse(clock.HasCard);Click(F<DeskTarget>(clock,"stackTarget"));Assert.IsTrue(clock.Choosing);
            Click(F<DeskTarget>(clock,"unguidedTarget"));Assert.IsTrue(ctrl.Entering);Assert.IsFalse(GameLaunch.Guided);Assert.IsFalse(clock.ChosenGuided);
            yield return Wait(()=>!ctrl,15);var game=Object.FindFirstObjectByType<GameController>();Assert.IsNotNull(game);
            Assert.IsFalse(game.Guided);Assert.AreEqual(0,game.Sim.B.guidedCampaign,"REHBERSİZ: kayda rehbersiz yazılır");
            yield return Wait(()=>GameLaunch.Pending==GameLaunch.Mode.None,5);Assert.IsTrue(GameLaunch.Guided,"Take niyeti sıfırlar");
            Assert.AreEqual(0,game.Sim.B.guidedCampaign,"açılıştan sonra da rehbersiz");
        }
        [UnityTest] public IEnumerator Mute_DropsNeedlesAndLamps_ButPreservesSliders()
        {
            var mock=new MemorySettings();cabinet.Init(mock);cabinet.RequestOpen();yield return new WaitForSecondsRealtime(1.5f);var f=F<CabinetFader[]>(cabinet,"channels")[0];f.Nudge(-3);yield return new WaitForSecondsRealtime(.15f);Assert.IsEmpty(F<CounterWheel[]>(f,"digits"),"Rev6 S7: kanal sayaçları kalktı");var handle=F<PartDriver>(f,"handlePart").Value;
            var sound=F<CabinetToggle>(cabinet,"sound");Assert.IsTrue(F<bool>(sound,"rotary"),"SES döner düğme");
            sound.Flip();yield return new WaitForSecondsRealtime(.8f);Assert.IsTrue(mock.Muted);Assert.AreEqual(0,F<PartDriver>(f,"lampPart").SwapState);Assert.AreEqual(50,F<PartDriver>(f,"needlePart").Value,1);Assert.AreEqual(handle,F<PartDriver>(f,"handlePart").Value,.001f);Assert.AreEqual(Knob,F<PartDriver>(sound,"handlePart").Value,1,"KAPALI solda (Ek 4 · K47: ±menu.rev6.cabinet.knobDeg)");
            sound.Flip();yield return new WaitForSecondsRealtime(.8f);Assert.AreEqual(1,F<PartDriver>(f,"lampPart").SwapState);Assert.AreEqual(-5,F<PartDriver>(f,"needlePart").Value,1);Assert.AreEqual(-Knob,F<PartDriver>(sound,"handlePart").Value,1,"AÇIK sağda");
            Assert.AreEqual("KAPALI",F<TMP_Text>(sound,"offLabel").text);Assert.AreEqual("AÇIK",F<TMP_Text>(sound,"onLabel").text);
            DeskLoc.Instance.SetLanguage(DeskLang.En);yield return null;Assert.AreEqual("OFF",F<TMP_Text>(sound,"offLabel").text);Assert.AreEqual("ON",F<TMP_Text>(sound,"onLabel").text);
        }
        [UnityTest] public IEnumerator Fader_RaycastAndPointerProjection_UpdatesTheChosenChannel()
        {
            var mock=new MemorySettings();cabinet.Init(mock);cabinet.RequestOpen();yield return new WaitForSecondsRealtime(1.5f);var view=F<EntranceCamera>(ctrl,"cam").View;var f=F<CabinetFader[]>(cabinet,"channels")[1];Physics.SyncTransforms();var point=view.WorldToScreenPoint(f.transform.TransformPoint(new Vector3(0,-.0325f,-.02f)));var e=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};var ray=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(e,ray);var hit=ray.FirstOrDefault(x=>x.gameObject&&x.gameObject.GetComponentInParent<CabinetFader>()==f);Assert.IsNotNull(hit.gameObject,"sürgü gerçek ışınla erişilebilir");e.pointerPressRaycast=hit;f.OnPointerDown(e);f.OnPointerUp(e);Assert.AreEqual(.25f,f.Value,.051f);Assert.AreEqual(f.Value,mock.Values[1]);Assert.Greater(mock.Saves,0);
        }
        /// <summary>Ek5-Y8: menünün dolabında ÇÖZÜNÜRLÜK anahtarı kapaktaki siyah kutuda; gerçek ışınla tıklanır, gerçek fareyle sürüklenir, ok tuşlarıyla çevrilir; ayara yazar ve kaydeder, kapak açık kalır. Düğme başta ayarın hâlindedir.</summary>
        [UnityTest] public IEnumerator ResolutionSwitch_ClickDragAndKeys_WriteTheSetting_TheDoorStaysOpen()
        {
            var mock=new MemorySettings{RaidDoubleScale=true};cabinet.Init(mock);cabinet.RequestOpen();yield return Wait(()=>cabinet.Current==SettingsCabinet.State.Open);yield return new WaitForSecondsRealtime(.5f);Physics.SyncTransforms();
            var sw=F<CabinetToggle>(cabinet,"resolution");var knob=F<PartDriver>(sw,"handlePart");Assert.IsTrue(sw.On);Assert.AreEqual(-Knob,knob.Value,1,"2× sağda");
            var box=sw.GetComponent<BoxCollider>();var view=F<EntranceCamera>(ctrl,"cam").View;Vector2 point=view.WorldToScreenPoint(sw.transform.TransformPoint(box.center+Vector3.back*box.size.z/2));
            var ray=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},ray);Assert.AreSame(sw.gameObject,ray[0].gameObject,"önde anahtar");
            Click(ray[0].gameObject.GetComponentInParent<DeskTarget>());yield return new WaitForSecondsRealtime(.3f);Assert.IsFalse(mock.RaidDoubleScale);Assert.AreEqual(1,mock.Saves);Assert.AreEqual(Knob,knob.Value,1,"1× solda");Assert.AreEqual(SettingsCabinet.State.Open,cabinet.Current,"kapak açık kalır");
            Vector2 At(float x)=>view.WorldToScreenPoint(sw.transform.TransformPoint(box.center+new Vector3(x*box.size.x/2,.1f*box.size.y,-box.size.z/2)));
            void Is(bool on,int saves,string how)=>Assert.AreEqual((on,on,saves,SettingsCabinet.State.Open),(mock.RaidDoubleScale,sw.On,mock.Saves,cabinet.Current),how);
            yield return BoardPlayKit.LeftDrag(At(-.7f),At(.7f));Is(true,2,"sağa sürükleme 2×");yield return BoardPlayKit.LeftDrag(At(.7f),At(-.7f));Is(false,3,"sola sürükleme 1×");
            yield return new WaitForSecondsRealtime(.2f);Assert.IsTrue(sw.Target.IsHovered);Assert.Less((knob.transform.localPosition-knob.PivotLocal).magnitude,1e-5f,"imleç üstündeyken düğme kalkmaz: 2× yazısı açık kalır");yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.RightArrow);Is(true,4,"üzerindeyken sağ ok");yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.DownArrow);Is(false,5,"aşağı ok");
            DeskLoc.Instance.SetLanguage(DeskLang.En);yield return null;Assert.AreEqual(("RESOLUTION","A sharper board; works the graphics card harder."),(sw.Target.HoverTitle,sw.Target.Line));
            var hinge=F<Transform>(cabinet,"leafHinge");Assert.AreEqual("RESOLUTION",hinge.Find("Çözünürlük levhası/TXT_ÇÖZÜNÜRLÜK").GetComponent<TMP_Text>().text);Assert.AreEqual("RESOLUTION: raid board 1× / 2×",hinge.Find("TXT_Satır4").GetComponent<TMP_Text>().text);
        }
        /// <summary>
        /// Ek 4 · E1 (3c): dolap açılınca iç kök kamera hareketinin ilk karesinde açılır ve kapalı GLB gizlenir (V6); kapak sola +118° açılır, kabin
        /// lambası menünün kendi tokenıyla (K24) yanar ve şerit yanık malzemeye geçer; DİL düğmesi çevrilince dil değişir, düğme +45°'den (TÜRKÇE)
        /// −45°'ye (ENGLISH) döner; kapanınca kapak 0°'ye iner, iç kök kapanır, kapalı model geri gelir.
        /// </summary>
        [UnityTest] public IEnumerator Cabinet_OpensLeft_SwapsTheClosedModel_AndTurnsTheLanguage()
        {
            var mock=new MemorySettings();cabinet.Init(mock);DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return null;
            var interior=F<GameObject>(cabinet,"interior");var closed=interior.GetComponent<CabinetClosedModel>().ClosedModel;var hinge=F<Transform>(cabinet,"leafHinge");
            Assert.IsTrue(closed.activeSelf,"kapalı model görünür");Assert.IsFalse(interior.activeSelf);
            cabinet.RequestOpen();Assert.IsTrue(interior.activeSelf,"iç kök hemen açılır");Assert.IsFalse(closed.activeSelf,"kapalı model gizlenir");
            yield return Wait(()=>cabinet.Current==SettingsCabinet.State.Open);
            Assert.AreEqual(SiginakTheme.Active.NumberOf("menu.rev6.cabinet.leafDeg",-1),hinge.localEulerAngles.y,.5f,"kapak sola açılır (sol menteşe, menu.rev6.cabinet.leafDeg)");
            var bulb=F<Light>(cabinet,"bulb");Assert.IsTrue(bulb.enabled);Assert.AreEqual(SiginakTheme.Active.NumberOf("menu.rev6.lights.cabinetLamp",-1),bulb.intensity,1e-4f,"K24: menünün kabin lambası");
            // Ek 4 · E1 5b (K23): kabin lambası gölgeli; dolap açıkken shadowOffInCabinet'in gölgesi kapalı, gölgeli ışık en çok 4
            var shadowOff=F<Light[]>(ctrl,"shadowOffInCabinet");Assert.AreEqual(1,shadowOff.Length);Assert.AreEqual(LightShadows.None,shadowOff[0].shadows,"K23: "+shadowOff[0].name+" gölgesiz");Assert.AreEqual(LightShadows.Soft,bulb.shadows,"kabin lambası gölgeli");
            Assert.LessOrEqual(Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l=>l.isActiveAndEnabled&&l.shadows!=LightShadows.None&&l.intensity>0),4,"M1 gölge bütçesi (PROMPT §2.4)");
            Assert.AreEqual(1,F<PartDriver>(cabinet,"bulbPart").SwapState,"şerit yanık");
            var lang=F<CabinetSelector>(cabinet,"language");var knob=F<PartDriver>(lang,"knobPart");Assert.AreEqual(Knob,knob.Value,1,"TÜRKÇE solda");
            lang.Nudge(1);yield return new WaitForSecondsRealtime(.3f);Assert.AreEqual(DeskLang.En,DeskLoc.Instance.Lang,"dil değişti");Assert.AreEqual(-Knob,knob.Value,1,"ENGLISH sağda");
            // Ek 4 · E1 adım 4 (K16): dil değişince LocVariant yüzeyleri genişletir (punto küçülmez), yazılar çevrilir
            var wall=cabinet.transform.parent;var ambience=interior.transform.Find("GLB_kok_govde/ayarlar_dolabi_govde/Node-76");
            Assert.AreEqual("AMBIENCE",interior.transform.Find("Etiketler/TXT_ORTAM").GetComponent<TMP_Text>().text);Assert.AreEqual(SiginakTheme.Active.NumberOf("menu.rev6.en.ambience.x",-1),ambience.localScale.x,1e-4f,"AMBIENCE etiketi genişler");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("menu.rev6.en.timeClock.plateX",-1),wall.Find("GLB_kok/puantaj_saati/Node-19").localScale.x,1e-4f,"TIME CLOCK plakası genişler");Assert.IsTrue(wall.Find("ÇIKIŞ yazıları/CAUTION kutusu").gameObject.activeSelf,"CAUTION kutusu");
            Assert.AreEqual("TIME CLOCK",wall.Find("Saat yazıları/TXT_Plate").GetComponent<TMP_Text>().text);Assert.IsTrue(wall.Find("Title root/Damlalar · EN").gameObject.activeSelf);Assert.IsFalse(wall.Find("Title root/Damlalar · TR").gameObject.activeSelf);
            cabinet.Close();yield return Wait(()=>cabinet.Current==SettingsCabinet.State.Closed);
            Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,hinge.localRotation),.5f,"kapak kapandı");Assert.IsFalse(interior.activeSelf);Assert.IsTrue(closed.activeSelf,"kapalı model geri geldi");Assert.IsFalse(bulb.enabled);
            Assert.AreEqual(LightShadows.Soft,shadowOff[0].shadows,"K23: kapak kapanınca gölge geri gelir");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("menu.rev6.en.soundLanguage.faceX",-1),closed.transform.Find("GLB_kok_kapali/ayarlar_dolabi/Node-24").localScale.x,1e-4f,"kapalı dolabın SOUND · LANGUAGE etiketi");
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return null;
            Assert.AreEqual(1,ambience.localScale.x,1e-4f,"TR'de dar");Assert.IsFalse(wall.Find("ÇIKIŞ yazıları/CAUTION kutusu").gameObject.activeSelf);Assert.AreEqual("PUANTAJ",wall.Find("Saat yazıları/TXT_Plate").GetComponent<TMP_Text>().text);
        }
        /// <summary>
        /// M3 (Ek 4 E1 adım 7; isik_post §3.3, K36–K38) M0'dan basış: saate tık kayıttan devam, kamera kıpırdamaz; yükleme tıkla başlar.
        /// Damgadan: zil 0,05; sağ, sol lamba ve uzak dolgu sırayla (0,10 / 0,30 / 0,40, her biri lampOffS'de) söner; 0,6 s'de ortam sondası
        /// ve yansıma ambientFloor × başlık seviyesi, başlık lekesi titleHalfLevel, lamba camları yarı yanık (sağdaki soldakinden sönük;
        /// Ek 4 · E1 8d tur 18–22), ÇIKIŞ'ın ve dolabın gösterge lambaları sönük (tur 26); örtü #050505 0,95'te tam, hayalet başlık ghostAlpha; örtü ve hayalet DeskGame'e taşınır, masa lambası
        /// yanınca (damgadan deskLampAtS; etkinleşme daha geç biterse ilk karelerinde) kalkar (8d tur 25); DeskGame niyetle açılır, damga
        /// anı tüketilir, menünün ortamı DeskGame'e sızmaz.
        /// </summary>
        [UnityTest] public IEnumerator ClockFace_ContinuesTheSavedCampaign_M3FromM0_CameraStays()=>M3Sequence(false);
        /// <summary>Ek5-I7a (Ek5-S96 b): kamera geçişi istenen süreden kısa sürmez. <c>Go</c>'dan önceki kare uzunsa (burada 120 ms) o kare süreye sayılmaz: kamera
        /// başladığı karede kıpırdamaz, varış en çok bir kare geç. 0 saniyelik geçiş hemen.</summary>
        [UnityTest] public IEnumerator CameraMove_LongFrameBeforeGo_NeverArrivesEarly()
        {
            var cam=F<EntranceCamera>(ctrl,"cam");var overview=F<MenuPose>(ctrl,"overview");var clockPose=F<MenuPose>(ctrl,"clockPose");const float seconds=.3f;
            yield return Wait(()=>!cam.Moving,3);cam.Go(overview,0);Assert.IsFalse(cam.Moving,"0 saniye hemen");Assert.Less(Vector3.Distance(cam.transform.position,overview.anchor.position),1e-5f);
            for(int i=0;i<3;i++)
            {
                yield return null;System.Threading.Thread.Sleep(120);yield return null;
                var pose=i%2==0?clockPose:overview;float before=Time.unscaledDeltaTime,start=Time.unscaledTime;var from=cam.transform.position;cam.Go(pose,seconds);
                yield return null;float moved=Vector3.Distance(from,cam.transform.position);
                // Varış karesinin başı: hareketi biten LateUpdate bir önceki karededir
                float last=0;while(cam.Moving){last=Time.unscaledTime-Time.unscaledDeltaTime-start;yield return null;}float arrived=Time.unscaledTime-Time.unscaledDeltaTime-start;
                TestContext.WriteLine($"önceki kare {before:0.000} · varış {arrived:0.000} · bir önceki kare {last:0.000} · başladığı karede {moved:0.0000} m");
                Assert.GreaterOrEqual(before,.12f,"Go'dan önceki kare uzun");
                Assert.GreaterOrEqual(arrived,seconds-1e-3f,"istenen süreden kısa sürmez");Assert.Less(moved,1e-5f,"başladığı karede kıpırdamaz");Assert.Less(last,seconds,"en çok bir kare geç");
                Assert.Less(Vector3.Distance(cam.transform.position,pose.anchor.position),1e-4f,"pozda");
            }
        }
        /// <summary>M3 M2'den basış (K36): kart DEVAM pozunda basılır; damgaya dek kamera M2'de, damgada cameraS (0,4 s) içinde M0'a döner, Rev6Son M0'a geçer.</summary>
        [UnityTest] public IEnumerator Card_ContinuesTheSavedCampaign_M3FromM2_CameraReturnsToM0()=>M3Sequence(true);
        IEnumerator M3Sequence(bool fromM2)
        {
            var sim=Simulation.NewGame(79,new Balance { shelterEventsEnabled = false });Assert.IsTrue(sim.PrintShift().Ok);SaveStore.Write(sim.Record);yield return Load();yield return Wait(()=>clock.HasCard);
            var T=SiginakTheme.Active;float M(string k)=>T.NumberOf("motion.entrance.m3."+k,float.NaN);
            var cam=F<EntranceCamera>(ctrl,"cam");var overview=F<MenuPose>(ctrl,"overview");var clockPose=F<MenuPose>(ctrl,"clockPose");var son=F<Rev6SonDriver>(cam,"son");
            if(fromM2){Click(F<DeskTarget>(ctrl,"plateContinue"));yield return Wait(()=>!cam.Moving,3);Assert.Less(Vector3.Distance(cam.transform.position,clockPose.anchor.position),.001f,"M2 pozu");}
            var pos=cam.transform.position;var fov=cam.FieldOfView;
            Light L(string f)=>F<Light[]>(ctrl,f).Single();var right=F<Light[]>(ctrl,"rightLamp")[0];var left=F<Light[]>(ctrl,"leftLamp")[0];var fill=L("fillLights");var title=L("titleLights");float titleBase=title.intensity;
            var fade=F<Image>(ctrl,"fade");var ghost=F<TMP_Text>(ctrl,"ghostTitle");Assert.IsNotNull(ghost,"hayalet başlık");Assert.AreEqual(0,ghost.alpha,"hayalet M0'da görünmez");
            float Probe(){var p=RenderSettings.ambientProbe;float s=0;for(int c=0;c<3;c++)for(int i=0;i<9;i++)s+=Mathf.Abs(p[c,i]);return s;}
            float probe0=Probe(),refl0=RenderSettings.reflectionIntensity;Assert.Greater(probe0,.01f,"menünün ortam sondası");Assert.Greater(refl0,0);
            var instruments=F<EntranceInstruments>(ctrl,"instruments");var mpb=new MaterialPropertyBlock();
            float Glow(string glass){var r=F<Renderer>(instruments,glass);r.GetPropertyBlock(mpb);return mpb.GetColor("_EmissionColor").maxColorComponent;}
            float glass0=Glow("leftGlass");Assert.Greater(glass0,0,"M0'da cam yanık");
            var bellClip=Object.FindFirstObjectByType<Corrigible.Game.Audio.AudioDirector>().Bank.Cue(Corrigible.Game.Audio.Cue.ClockBell).clip;Assert.IsNotNull(bellClip,"zil sesi");
            float stamp=-1,bell=-1,rightOff=-1,leftOff=-1,fillOff=-1,black=-1,atM0=-1,ghostMax=0,start=Time.unscaledTime,heldAt=-1;bool sampled=false;
            // 8d tur 25: DeskGame etkin sahne olduğu anda örtü ve hayalet sahneler arası örtünün içinde, en üstte, tam
            string atSwitch=null;UnityEngine.Events.UnityAction<Scene,Scene> onSwitch=(a,b)=>{if(atSwitch!=null||b.path!=BoardPlayKit.DeskScenePath)return;
                var veil=ghost?ghost.canvas.rootCanvas:null;atSwitch=$"held={EntranceVeil.Held} root={(veil?veil.name:"-")} parent={(veil&&fade&&fade.transform.parent==veil.transform)} sort={(veil?veil.sortingOrder:0)}/{(fade?fade.canvas.sortingOrder:0)} fade={(fade?fade.color.a:0):0.000} ghost={(ghost?ghost.alpha:0):0.000} ref={(veil?veil.GetComponent<CanvasScaler>().referenceResolution:Vector2.zero)}";};
            SceneManager.activeSceneChanged+=onSwitch;clock.Stamped+=()=>stamp=Time.unscaledTime;
            // Ek 4 · E1: kart raftan yarığın üstüne taşınırken saat gövdesine (GLB'nin en büyük parçası) girmez; kartın dört köşesi ve merkezi
            var card=F<Transform>(clock,"card");var above=F<Transform>(clock,"slotAbove");
            var body=clock.transform.parent.Find("Menu wall/GLB_kok/puantaj_saati").GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds).OrderByDescending(b=>b.size.x*b.size.y*b.size.z).First();
            var cardPoints=new[]{Vector3.zero,new Vector3(-.0825f,-.145f,0),new Vector3(.0825f,-.145f,0),new Vector3(-.0825f,.145f,0),new Vector3(.0825f,.145f,0)};
            bool carried=false;int carrySamples=0;
            Click(F<DeskTarget>(clock,fromM2?"cardTarget":"clockTarget"));Assert.IsTrue(ctrl.Entering);Assert.IsFalse(Cursor.visible);Assert.IsTrue(DeskTarget.Blocked());Assert.IsNotNull(F<AsyncOperation>(ctrl,"loading"),"yükleme tıkla başlar");
            while(ctrl&&Time.unscaledTime-start<15)
            {
                if(clock&&card&&clock.Punching&&!carried)
                {
                    if(Vector3.Distance(card.position,above.position)<.001f)carried=true;
                    else{carrySamples++;foreach(var p in cardPoints)Assert.IsFalse(body.Contains(card.TransformPoint(p)),"kart saat gövdesinin içinden geçmez: "+card.position.ToString("F3"));}
                }
                float t=stamp<0?-1:Time.unscaledTime-stamp;
                if(!fromM2||t<0){Assert.Less(Vector3.Distance(cam.transform.position,pos),.001f,fromM2?"damgaya dek kamera M2'de":"M0'dan basışta kamera kıpırdamaz");Assert.AreEqual(fov,cam.FieldOfView,.01f);}
                else if(atM0<0&&Vector3.Distance(cam.transform.position,overview.anchor.position)<.001f&&Mathf.Abs(cam.FieldOfView-overview.fieldOfView)<.01f)atM0=t;
                if(t>=0)
                {
                    if(bell<0&&Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying&&s.clip==bellClip))bell=t;
                    if(rightOff<0&&!right.enabled)rightOff=t;
                    if(leftOff<0&&!left.enabled)leftOff=t;
                    if(fillOff<0&&!fill.enabled)fillOff=t;
                    if(black<0&&fade.color.a>=.999f)black=t;
                    ghostMax=Mathf.Max(ghostMax,ghost.alpha);
                    if(heldAt<0&&EntranceVeil.Held)heldAt=t;
                    if(!sampled&&t>=M("titleHalfAtS")&&t<M("titleAtS"))
                    {
                        sampled=true;
                        float amb=M("ambientFloor")*M("titleHalfLevel");Assert.AreEqual(amb,Probe()/probe0,.01f,"0,6 s: ortam sondası tabanda (ambientFloor × başlık)");Assert.AreEqual(refl0*amb,RenderSettings.reflectionIntensity,.01f,"0,6 s: yansıma tabanda");
                        Assert.AreEqual(M("titleHalfLevel"),title.intensity/titleBase,.01f,"0,6 s: başlık lekesi titleHalfLevel");Assert.IsTrue(title.enabled);
                        float gR=Glow("rightGlass"),gL=Glow("leftGlass");Assert.Greater(gR,0,"0,6 s: sağ cam yarı yanık");Assert.Less(gR,gL,"0,6 s: önce sönen sağ cam soldakinden sönük");Assert.Less(gL,glass0*.5f,"0,6 s: sol cam da sönüyor");
                        foreach(var r in F<Renderer[]>(instruments,"exitLamps")){r.GetPropertyBlock(mpb);Assert.AreEqual(0,mpb.GetColor("_EmissionColor").maxColorComponent,1e-4f,"0,6 s: ÇIKIŞ'ın gösterge lambaları lambalarla söndü (8d tur 26): "+r.name);}
                        foreach(var r in F<Renderer[]>(instruments,"cabinetLamps")){r.GetPropertyBlock(mpb);var full=r.sharedMaterial.GetColor("_EmissionColor");Assert.AreEqual(M("cabinetIndicatorFloor"),mpb.GetColor("_EmissionColor").maxColorComponent/full.maxColorComponent,.01f,"0,6 s: dolabın gösterge lambaları cabinetIndicatorFloor'a kısıldı, sönmedi (8d tur 29): "+r.name);}
                        Assert.IsFalse(right.enabled||left.enabled||fill.enabled,"0,6 s: lambalar ve uzak dolgu sönük");
                        Assert.AreEqual("050505",ColorUtility.ToHtmlStringRGB(fade.color),"örtü #050505");Assert.Less(ghost.alpha,.01f,"hayalet kararmayla birlikte başlar");
                        Assert.Less(Vector3.Distance(cam.transform.position,overview.anchor.position),.001f,"0,6 s: M0 kadrajı");
                        if(fromM2)Assert.AreEqual("M0",son.Pose,"Rev6Son M0'a geçti");
                    }
                }
                yield return null;
            }
            TestContext.WriteLine($"M3 {(fromM2?"M2":"M0")}: zil {bell:0.000} · sağ {rightOff:0.000} · sol {leftOff:0.000} · dolgu {fillOff:0.000} · M0 {atM0:0.000} · siyah {black:0.000} · hayalet {ghostMax:0.0000}");
            Assert.IsTrue(carried,"kart yarığın üstüne vardı");Assert.Greater(carrySamples,2,"taşıma örneklendi");
            Assert.IsFalse(ctrl,"menü sahnesi boşaltılmalı");Assert.Greater(stamp,0);Assert.IsTrue(sampled,"0,6 s örneği alındı");
            Assert.That(bell,Is.InRange(M("bellAtS"),M("bellAtS")+.1f),"zil 0,05'te");
            float off=M("lampOffS");
            Assert.That(rightOff,Is.InRange(M("rightLampAtS")+off-1e-3f,M("rightLampAtS")+off+.12f),"sağ lamba");
            Assert.That(leftOff,Is.InRange(M("leftLampAtS")+off-1e-3f,M("leftLampAtS")+off+.12f),"sol lamba");
            Assert.That(fillOff,Is.InRange(M("fillAtS")+off-1e-3f,M("fillAtS")+off+.12f),"uzak dolgu");
            Assert.Less(rightOff,leftOff,"önce sağ, sonra sol");Assert.Less(leftOff,fillOff,"sonra uzak dolgu");
            Assert.That(black,Is.InRange(M("fadeAtS")+M("blackS")-1e-3f,M("fadeAtS")+M("blackS")+.12f),"kararma 0,6 + 0,35");
            Assert.AreEqual(M("ghostAlpha"),ghostMax,1e-3f,"hayalet başlık ghostAlpha");
            // 8d tur 25: örtü ve hayalet sahne geçişinde kalır, DeskGame masa lambasını yakınca (damgadan deskLampAtS) kalkar
            // Etkinleşme takılması bir karenin içinde geçer (o karenin zamanı eski kalır): DeskGame'in ilk gerçek karesi bir sonraki kare
            yield return null;float activated=Time.unscaledTime-stamp;SceneManager.activeSceneChanged-=onSwitch;TestContext.WriteLine("M3 geçişte örtü: "+atSwitch);
            Assert.AreEqual($"held=True root=Örtü (menüden masaya) parent=True sort={short.MaxValue}/{short.MaxValue} fade={1f:0.000} ghost={M("ghostAlpha"):0.000} ref=(1920.00, 1080.00)",atSwitch,"DeskGame etkinleşirken örtü ve hayalet taşınan örtüde, en üstte");
            // Ek 4 · E2 8a (K5, K6): kısa dönüşün zaman çizelgesi kare kare, açılışın saatiyle (t = unscaledTime − startedAt). Masa lambası
            // deskAt'ten 0,1 s'de tam (oda ışığı TelexStrip.RoomLight = max(ampul, masa); siyah 1 − bu), ampul deskAt'ten returnS'de düz
            // çizgiyle 1; radyal örtü odanın K1'e vardığı ilk kareye (deskAt + returnS) dek tam, o kareden radialFadeS içinde düz çizgiyle 0;
            // açılış bitince de söner, tıklama kilidi (Briefing.Busy, DeskTarget.Blocked) örtüyle uzamaz, örtü ışın almaz. Kare örneklemesi
            // örtünün beklemesini de sayar (eski Wait(!EntranceVeil.Held, 4)). DeskGame'in ilk karesi uzun (0,7–0,8 s): masa lambası ve ampul
            // rampasının ortası burada çoğunlukla örneklenmez (8a doğrulayıcı bulgusu 2); rampayı belirlenimci saatle
            // Rev6Ek4RoomTests.M3_Timeline_DeterministicClock sınar, burada rampada örneklenen kare sayısı yazılır.
            var seq=Object.FindFirstObjectByType<OpeningSequence>();Assert.IsNotNull(seq,"DeskGame'in açılışı");
            var radial=F<Image>(seq,"radialShade");Assert.IsNotNull(radial,"8a: OpeningSequence.radialShade bağlı");Assert.IsFalse(radial.raycastTarget,"örtü ışın almaz");
            Assert.IsTrue(F<bool>(seq,"brief"),"menüden kısa dönüş");float deskAt=F<float>(seq,"deskAt"),startedAt=F<float>(seq,"startedAt");Assert.Greater(deskAt,0,"menüden: deskAt > 0");
            float returnS=T.NumberOf("motion.opening.returnS",float.NaN),fadeS=M("radialFadeS");Assert.AreEqual(.6f,returnS,1e-5f,"E1 K37");Assert.Greater(fadeS,0);
            var bulb8=F<BulbFlicker>(seq,"bulb");var lamp8=F<Light>(seq,"deskLamp");float lampFull=lamp8?F<float>(seq,"deskIntensity"):0;var briefing8=Object.FindFirstObjectByType<SiginakBriefing>();
            var rows=new System.Collections.Generic.List<(float t,float room,float bulb,float lamp,float radial,bool playing,bool busy,bool blocked,bool hit)>();
            float released=-1,radialFrom=-1,until=Time.realtimeSinceStartup+8;bool raycastProbed=false;
            while(Time.realtimeSinceStartup<until)
            {
                if(released<0&&!EntranceVeil.Held)released=Time.unscaledTime-stamp;
                float fromT=F<float>(seq,"radialFrom");if(radialFrom<0&&fromT>=0&&!float.IsInfinity(fromT))radialFrom=fromT-startedAt;
                float ra=radial.gameObject.activeInHierarchy?radial.color.a:0;bool hit=false;
                // Sönerken bir kez: ekranın ortasına (ve köşesine) gerçek UI ışını; örtü sonuçlarda yok
                if(!raycastProbed&&!seq.Playing&&ra>0&&EventSystem.current!=null)
                {
                    raycastProbed=true;var res=new System.Collections.Generic.List<RaycastResult>();
                    foreach(var at in new[]{new Vector2(Screen.width*.5f,Screen.height*.5f),new Vector2(4,4)}){res.Clear();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=at},res);hit|=res.Any(x=>x.gameObject==radial.gameObject);}
                }
                rows.Add((Time.unscaledTime-startedAt,TelexStrip.RoomLight,bulb8?bulb8.Scale:-1,lamp8&&lampFull>0?lamp8.intensity/lampFull:-1,ra,seq.Playing,briefing8&&briefing8.Busy,DeskTarget.Blocked!=null&&DeskTarget.Blocked(),hit));
                if(released>=0&&!seq.Playing&&ra<=0&&rows.Count>2)break;
                yield return null;
            }
            Assert.GreaterOrEqual(released,0,"örtü kalktı");Assert.IsTrue(raycastProbed,"örtü sönerken ışın denendi");
            TestContext.WriteLine($"M3 8a: deskAt {deskAt:0.000} · K1 karesi {radialFrom:0.000} (hedef ≥ {deskAt+returnS:0.000}) · kareler (t/oda/ampul/örtü/açılış/kilit): "+string.Join(" ",rows.Select(r=>$"{r.t:0.000}/{r.room:0.00}/{r.bulb:0.00}/{r.radial:0.000}/{(r.playing?"A":"-")}{(r.busy?"B":"-")}{(r.blocked?"K":"-")}")));
            TestContext.WriteLine($"M3 8a: rampada örneklenen kare: masa lambası {rows.Count(r=>r.playing&&r.t>deskAt&&r.t<deskAt+.1f)}, ampul {rows.Count(r=>r.playing&&r.t>deskAt&&r.t<deskAt+returnS)} (rampa belirlenimci saatle Rev6Ek4RoomTests.M3_Timeline_DeterministicClock'ta)");
            Assert.GreaterOrEqual(radialFrom,deskAt+returnS-1e-4f,"sönüş oda K1'e varmadan başlamaz");
            int fadeRows=0;
            foreach(var r in rows)
            {
                string at=$" (t {r.t:0.000})";
                if(r.playing)
                {
                    float desk=Mathf.Clamp01((r.t-deskAt)/.1f),lit=Mathf.Clamp01((r.t-deskAt)/returnS);
                    Assert.AreEqual(lit,r.bulb,.01f,"ampul deskAt'ten returnS'de düz çizgiyle 1"+at);
                    Assert.AreEqual(Mathf.Max(desk,lit),r.room,.01f,"masa lambası deskAt'ten 0,1 s'de tam (oda ışığı)"+at);
                    if(r.lamp>=0)Assert.AreEqual(desk,r.lamp,.01f,"masa lambasının ışığı"+at);
                }
                else{Assert.AreEqual(1,r.bulb,1e-4f,"açılış bitince ampul K1'de"+at);Assert.AreEqual(1,r.room,1e-4f,at);Assert.IsFalse(r.busy,"açılış bitince Briefing.Busy kalkar (örtü uzatmaz)"+at);}
                if(r.t<radialFrom-1e-5f)Assert.AreEqual(1,r.radial,1e-4f,"örtü oda K1'e varana dek tam"+at);
                else
                {
                    float e=1-(r.t-radialFrom)/fadeS;
                    if(e<=1e-3f)Assert.AreEqual(0,r.radial,1e-4f,"örtü radialFadeS içinde söndü"+at);
                    else{Assert.AreEqual(e,r.radial,.01f,"örtü K1 karesinden radialFadeS içinde düz çizgiyle"+at);fadeRows++;}
                }
                Assert.IsFalse(r.hit,"örtü ekranın ışınlarını tutmaz");
            }
            Assert.GreaterOrEqual(fadeRows,3,"sönüş kare kare örneklendi");Assert.AreEqual(0,rows[rows.Count-1].radial,"örtü söndü");
            // Ek 4 · E3 3a (Q6): masa lambası bağlı (yukarıdaki satırlar onu deskAt'ten 0,1 s'de sınadı); açılış bitince bırakılır, K1 tarifinde
            Assert.IsNotNull(lamp8,"3a: OpeningSequence.deskLamp bağlı");Assert.Greater(lampFull,0,"taban açılış başında okundu");
            Assert.IsFalse(seq.DrivesDeskLamp,"açılış bitince lamba bırakıldı");Assert.AreEqual(lampFull,lamp8.intensity,1e-3f,"lamba K1 tabanında");
            Assert.IsFalse(Object.FindFirstObjectByType<ShiftSequence>(FindObjectsInactive.Include).Playing,"dönüş açılışında vardiya dizisi yok");
            var afterEnd=rows.Where(r=>!r.playing).ToList();Assert.IsTrue(afterEnd.Any(r=>r.radial>0),"sönüş açılış bittikten sonra da sürer (EndAt)");
            Assert.IsTrue(afterEnd.All(r=>r.blocked==afterEnd[afterEnd.Count-1].blocked),"tıklama kilidi örtü sönerken ve söndükten sonra aynı (örtü kilit eklemez)");
            TestContext.WriteLine($"M3 örtü: taşındı ≤ {heldAt:0.000} · DeskGame {activated:0.000} · kalktı {released:0.000}");
            Assert.GreaterOrEqual(released,M("deskLampAtS")-.02f,"örtü masa lambasından önce kalkmaz");Assert.LessOrEqual(released,Mathf.Max(M("deskLampAtS"),activated)+.15f,"örtü masa lambasıyla (etkinleşme geç biterse ilk karede) kalkar");
            yield return null;Assert.IsFalse(ghost,"hayalet örtüyle gitti");
            // Süre damga karesinden sonra sayılır (EntranceCamera, Ek5-S96 b). atM0 poza 1 mm kala yazılır; eğrinin sonu yavaş olduğu için bu, sürenin sonundan biraz öncedir
            if(fromM2)Assert.That(atM0,Is.InRange(M("cameraS")-.05f,M("cameraS")+.12f),"K36: kamera 0,4 s'de M0'da");else Assert.AreEqual(-1,atM0);
            Assert.AreEqual(GameLaunch.Mode.None,GameLaunch.Pending,"niyet yalnız bir kez tüketilir");var game=Object.FindFirstObjectByType<GameController>();yield return Wait(()=>game.Sim!=null);Assert.AreEqual((uint)79,game.Sim.Record.seed);Assert.IsNull(GameLaunch.StampedAt,"damga anı açılışta tüketilir");
            // Menünün ortam yazıları DeskGame'e sızmaz: DeskGame kendi ortamıyla (Trilight, yansıma 0,15) açılır
            Assert.AreEqual(BoardPlayKit.DeskScenePath,SceneManager.GetActiveScene().path);Assert.Greater(Probe(),.01f,"DeskGame'in ortam sondası sönük değil");Assert.AreEqual(.15f,RenderSettings.reflectionIntensity,1e-4f,"DeskGame'in yansıma çarpanı");
        }
        /// <summary>
        /// MS: ilk tık kilit dilini kaldırır (1,2 rad), kamera kutuya yaklaşır, etiket üç satır; geri (Esc/sağ tık) dili indirir ve M0'a döner.
        /// Ek 4 · E1 3d: gövde GLB (<c>cikis_govde</c>, gösterge lambaları onun düğümleri); dil GLB kopyasıyla kutudan uzağa kalkar.
        /// </summary>
        [UnityTest] public IEnumerator Exit_FirstClickLiftsTheLatch_BackCancels()
        {
            var sw=F<ShiftSwitch>(ctrl,"mainSwitch");var target=sw.Target;var lamps=F<Renderer[]>(F<EntranceInstruments>(ctrl,"instruments"),"exitLamps");Assert.AreEqual(3,lamps.Length);var govde=lamps[0].transform.parent;Assert.AreEqual("cikis_govde",govde.name,"Ek 4 · E1 3d: ÇIKIŞ gövdesi GLB");Assert.IsTrue(govde.gameObject.activeInHierarchy);Assert.IsTrue(lamps.All(l=>l.transform.parent==govde&&l.enabled&&l.gameObject.activeInHierarchy));
            var hinge=F<Transform>(sw,"coverHinge");var dil=hinge.Find("cikis_dil/Node-0");var dilRest=dil.position;
            Click(F<DeskTarget>(ctrl,"plateExit"));yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual(ShiftSwitch.State.CoverOpen,sw.Current);Assert.AreEqual(1.2f*Mathf.Rad2Deg,sw.CoverDeg,1);Assert.Greater(dil.position.z-dilRest.z,.04f,"sarı dil kutudan uzağa (dünya +z) kalkar");Assert.AreEqual(Loc.T("kol serbest: aşağı çek"),target.Line);Assert.AreEqual(Loc.T("vazgeç: başka yere bas"),target.Line2);
            var cam=F<EntranceCamera>(ctrl,"cam");Assert.Less(Vector3.Distance(cam.transform.position,F<MenuPose>(ctrl,"switchPose").anchor.position),.01f,"MS yakın pozu");
            ctrl.GetType().GetMethod("Back",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ctrl,null);yield return new WaitForSecondsRealtime(.8f);
            Assert.AreEqual(ShiftSwitch.State.Idle,sw.Current);Assert.AreEqual(0,sw.CoverDeg,.5f);Assert.Less(Vector3.Distance(dilRest,dil.position),.0005f,"dil yerine iner");Assert.Less(Vector3.Distance(cam.transform.position,F<MenuPose>(ctrl,"overview").anchor.position),.01f,"M0'a döner");Assert.IsNull(target.Line2);
            // K43: gösterge lambaları ve lamba camları renderer başına söner (MaterialPropertyBlock); paylaşılan malzemeler (dolapla ortak MAT16…18) değişmez
            var ins=F<EntranceInstruments>(ctrl,"instruments");var glass=new[]{F<Renderer>(ins,"rightGlass"),F<Renderer>(ins,"leftGlass")};Assert.IsTrue(glass.All(g=>g&&g.name=="Node-1"&&g.gameObject.activeInHierarchy),"lamba camları GLB'nin Node-1'i");
            var all=lamps.Concat(glass).ToArray();var shared=all.Select(l=>l.sharedMaterial.GetColor("_EmissionColor")).ToArray();var mpb=new MaterialPropertyBlock();
            ins.SetPower(0);foreach(var l in all){l.GetPropertyBlock(mpb);Assert.AreEqual(0,mpb.GetColor("_EmissionColor").maxColorComponent,1e-4f,l.name+" söner");}
            ins.SetPower(1);for(int i=0;i<all.Length;i++){all[i].GetPropertyBlock(mpb);var c=mpb.GetColor("_EmissionColor");Assert.Less(Mathf.Max(Mathf.Abs(c.r-shared[i].r),Mathf.Abs(c.g-shared[i].g),Mathf.Abs(c.b-shared[i].b)),1e-3f,all[i].name+" yanar");}
            CollectionAssert.AreEqual(shared,all.Select(l=>l.sharedMaterial.GetColor("_EmissionColor")).ToArray(),"paylaşılan malzemeler değişmez");
        }
        /// <summary>
        /// Ek 4 · E1 adım 6 (E1_plan §6, rmenu2.js:362–371): Giris'in etiketi Rev6Menu düzeninde. M2'de kartın, MS'te (dil kalkık) ÇIKIŞ'ın
        /// üzerine gelinir. Kutu w = en geniş satır + 36 (alt satırlar 19 px'te ölçülür), h = 30 + 28 × satır; çapanın 26 px yanında, üst
        /// kenarı çapanın 18 px üstünde; yazılar x0 + 18'de, tabanlar 36 · 64 · 90 (TMP'nin çizdiği taban); üçgenin tabanı kutunun çapaya
        /// bakan kenarında üstten 16 … 38, ucu çapanın 6 px berisinde (kenardan 20 px dışarı); gölge kutudan 32 px taşar, 6 px aşağı.
        /// Genişlikler tasarımın ölçüsü: M2 TR 233,2 · EN 266,4; MS EN 241,9. MS TR 238,68 değil 241,25: kare ş ve ğ'yi yedek fontla dar
        /// çiziyor (Chrome'da latin-ext alt kümesi yok), LF'nin kendi glifleri 2,6 px geniş (adim_6.md). Ekran 1920 × 1080 ise kutunun yeri
        /// de tasarımınki (±2 px): M2 (245,45; 394,15), MS (1339,36; 163,52).
        /// </summary>
        [UnityTest] public IEnumerator HoverTag_Rev6Menu_BoxTextsAndPointer()
        {
            var tag=Object.FindObjectsByType<HoverTag>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single();Assert.AreEqual(HoverTag.Layout.Rev6Menu,tag.TagLayout,"Giris Rev6Menu");
            var cam=F<EntranceCamera>(ctrl,"cam");var ray=cam.View.GetComponent<PhysicsRaycaster>();if(ray)ray.enabled=false; // gerçek imleç etiketi başka hedefe vermesin
            clock.ShowCard(13,3,12);cam.Go(F<MenuPose>(ctrl,"clockPose"),0);yield return null;
            var card=F<DeskTarget>(clock,"cardTarget");card.OnPointerEnter(new PointerEventData(EventSystem.current));
            yield return Wait(()=>tag.Visible&&tag.Owner==(IHoverSource)card,3);yield return null;yield return null;
            CheckMenuTag(tag,card,cam.View,2,233.2f,.1f,"M2 TR",new Vector2(245.45f,394.15f));
            DeskLoc.Instance.SetLanguage(DeskLang.En);yield return null;yield return null;yield return null;
            Assert.AreEqual("CONTINUE · S.014",F<TMP_Text>(tag,"title").text);CheckMenuTag(tag,card,cam.View,2,266.4f,.5f,"M2 EN",null);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);yield return null;card.OnPointerExit(new PointerEventData(EventSystem.current));yield return null;Assert.IsFalse(tag.Visible);
            var sw=F<ShiftSwitch>(ctrl,"mainSwitch");sw.Press();yield return Wait(()=>!sw.Moving,3);yield return new WaitForSecondsRealtime(.6f);Assert.IsFalse(cam.Moving,"MS pozu");
            var exit=sw.Target;exit.OnPointerEnter(new PointerEventData(EventSystem.current));
            yield return Wait(()=>tag.Visible&&tag.Owner==(IHoverSource)exit,3);yield return null;yield return null;
            Assert.IsTrue(F<TMP_Text>(tag,"line2").gameObject.activeSelf,"üç satır");
            CheckMenuTag(tag,exit,cam.View,3,241.25f,.1f,"MS TR",new Vector2(1339.36f,163.52f));
            DeskLoc.Instance.SetLanguage(DeskLang.En);yield return null;yield return null;yield return null;
            Assert.AreEqual("cancel: click elsewhere",F<TMP_Text>(tag,"line2").text);CheckMenuTag(tag,exit,cam.View,3,241.9f,.1f,"MS EN",null);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);exit.OnPointerExit(new PointerEventData(EventSystem.current));sw.Cancel();yield return Wait(()=>!sw.Moving,3);
        }
        /// <summary>Rev6Menu kâğıdının ölçüsü, yeri, yazı tabanları, üçgeni ve gölgesi (tuval birimi; <paramref name="design"/> 1920 × 1080'de sol üstten px).</summary>
        static void CheckMenuTag(HoverTag tag,DeskTarget owner,Camera view,int rows,float width,float widthTol,string at,Vector2? design)
        {
            var T=SiginakTheme.Active;float N(string k)=>T.NumberOf("menu.rev6.hoverTag."+k,float.NaN);
            var paper=F<RectTransform>(tag,"paper");var canvas=F<Canvas>(tag,"canvas");var size=paper.rect.size;
            var texts=new[]{F<TMP_Text>(tag,"title"),F<TMP_Text>(tag,"line"),F<TMP_Text>(tag,"line2")}.Where(t=>t.gameObject.activeSelf).ToArray();
            Assert.AreEqual(rows,texts.Length,at+": satır sayısı");
            // Kural: w = en geniş satır + 36 (başlık kendi puntosunda, alt satırlar 19 px'te)
            float widest=texts.Select((t,i)=>t.GetPreferredValues(t.text,1e5f,1e5f).x*(i==0?1:N("measure3At")/t.fontSize)).Max();
            Assert.AreEqual(widest+N("extraW"),size.x,.01f,at+": w = en geniş satır + 36");Assert.AreEqual(width,size.x,widthTol,at+": genişlik");
            Assert.AreEqual(N("h0")+N("rowH")*rows,size.y,.01f,at+": h = 30 + 28 × satır");
            // Yer: çapanın gap px yanında, üst kenar çapanın top px üstünde
            Vector2 a=(Vector2)view.WorldToScreenPoint(owner.TagAnchor.position)/canvas.scaleFactor;var o=paper.anchoredPosition;bool left=owner.TagSide==HoverSide.Left;
            Assert.AreEqual(left?a.x-N("gap")-size.x:a.x+N("gap"),o.x,.01f,at+": x0");Assert.AreEqual(a.y+N("top"),o.y+size.y,.01f,at+": üst kenar");
            // Yazılar: TMP'nin çizdiği ilk harfin kalem noktası x0 + 18, taban kutunun üstünden 36 · 64 · 90
            for(int i=0;i<texts.Length;i++)
            {
                var t=texts[i];t.ForceMeshUpdate();var li=t.textInfo.lineInfo[0];var ci=t.textInfo.characterInfo[0];
                var pen=paper.InverseTransformPoint(t.rectTransform.TransformPoint(new Vector3(ci.origin,li.baseline,0)));
                Assert.AreEqual(N("padX"),pen.x,.05f,at+": "+t.name+" x");Assert.AreEqual(size.y-N("baselines["+i+"]"),pen.y,.05f,at+": "+t.name+" tabanı");
            }
            // Üçgen: köşeler kâğıt yerelinde (işaretçi kâğıdın sol alt köşesinde)
            var pointer=F<RectTransform>(tag,"pointer");Assert.IsTrue(pointer.gameObject.activeSelf,at+": işaretçi");
            var poly=pointer.GetComponent<UIPolygonGraphic>();var pts=(System.Collections.Generic.List<Vector2>)typeof(UIPolygonGraphic).GetField("upper",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(poly);
            float edge=left?size.x:0;var tip=a-o+new Vector2(left?-N("pointer.tipIn"):N("pointer.tipIn"),0);
            Assert.AreEqual(3,pts.Count,at+": üçgen");Assert.AreEqual(Vector2.zero,(Vector2)pointer.localPosition,at+": işaretçi kâğıdın köşesinde");
            Assert.Less(Vector2.Distance(new Vector2(edge,size.y-N("pointer.base[0]")),pts[0]),.01f,at+": taban üstü");Assert.Less(Vector2.Distance(tip,pts[1]),.01f,at+": uç");
            Assert.Less(Vector2.Distance(new Vector2(edge,size.y-N("pointer.base[1]")),pts[2]),.01f,at+": taban altı");
            Assert.AreEqual(N("pointer.out"),Mathf.Abs(pts[1].x-edge),.01f,at+": uç kenardan 20 px dışarı");Assert.AreEqual(size.y-18,pts[1].y,.01f,at+": uç y0 + 18");
            Assert.AreEqual(F<Graphic>(tag,"menuFill").color,poly.color,at+": üçgen kâğıt renginde");
            // Gölge kutudan pad taşar, dy aşağı; iç çerçeve 4 px içeride (2 px çizgi 4–6)
            var sh=F<Image>(tag,"menuShadow").rectTransform;Assert.AreEqual(new Vector2(-N("shadow.pad"),-N("shadow.pad")-N("shadow.dy")),sh.offsetMin,at+": gölge");Assert.AreEqual(new Vector2(N("shadow.pad"),N("shadow.pad")-N("shadow.dy")),sh.offsetMax);
            var fr=F<Image>(tag,"menuFrame");Assert.AreEqual(new Vector2(4,4),fr.rectTransform.offsetMin,at+": iç çerçeve");Assert.AreEqual(1,fr.color.a,at+": çerçeve opak (önceden karıştırılmış)");
            float x0=o.x*canvas.scaleFactor,y0=Screen.height-(o.y+size.y)*canvas.scaleFactor;
            TestContext.WriteLine($"{at}: kutu ({x0:0.00}; {y0:0.00}; {size.x:0.00} × {size.y:0.00}) ekran {Screen.width}×{Screen.height}, uç ({(o.x+pts[1].x)*canvas.scaleFactor:0.0}; {Screen.height-(o.y+pts[1].y)*canvas.scaleFactor:0.0})");
            if(design.HasValue&&Screen.width==1920&&Screen.height==1080){Assert.AreEqual(design.Value.x,x0,2,at+": tasarımın x0'ı");Assert.AreEqual(design.Value.y,y0,2,at+": tasarımın y0'ı");}
        }
        /// <summary>
        /// Ek 4 · E1 5f: Rev6Son kamera pozunu izler. Açılış M0 (vinyet 0,46); saate (M2) gidince 0,3 s sonra karışım (0,25 s) bitmiş, vinyet
        /// 0,50; geri (Esc) M0'a döner. Geçiş yalnız sürücülü menü kamerasında koşar.
        /// </summary>
        [UnityTest] public IEnumerator Rev6Son_FollowsTheMenuPose_M0ToM2AndBack()
        {
            var cam=F<EntranceCamera>(ctrl,"cam");var son=F<Rev6SonDriver>(cam,"son");Assert.IsNotNull(son,"EntranceCamera.son");Assert.AreSame(son,cam.GetComponent<Rev6SonDriver>());
            Assert.IsTrue(Rev6SonDriver.TryGet(cam.View,out var d)&&d==son,"geçiş menü kamerasında koşar");
            Assert.AreEqual("M0",son.Pose);Assert.AreEqual(.46f,son.Now.vig,.005f,"M0 vinyeti");
            ctrl.GetType().GetMethod("ShowClock",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ctrl,null);yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual("M2",son.Pose);Assert.AreEqual(.50f,son.Now.vig,.005f,"M2 vinyeti 0,3 s sonra");Assert.AreEqual(5f,son.Now.lift,1e-4f);Assert.AreEqual(.018f,son.Now.k,1e-5f);
            ctrl.GetType().GetMethod("Back",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ctrl,null);yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual("M0",son.Pose);Assert.AreEqual(.46f,son.Now.vig,.005f,"M0'a dönüş");
        }
        /// <summary>Kayıt yokken DEVAM rafının kepengi iner, kart ve saat tıklanmaz; kayıt varken kart üzerine gelince 45 mm kalkar.</summary>
        [UnityTest] public IEnumerator Shutter_WithoutSave_AndCardLift_WithSave()
        {
            Assert.IsFalse(clock.HasCard);yield return new WaitForSecondsRealtime(.6f);var shutter=F<Transform>(clock,"shutter");Assert.IsTrue(shutter.gameObject.activeSelf);Assert.Greater(shutter.localScale.y,.95f);
            Assert.IsFalse(F<DeskTarget>(clock,"cardTarget").Interactable);Assert.IsFalse(F<DeskTarget>(clock,"clockTarget").Interactable);Assert.IsFalse(F<DeskTarget>(ctrl,"plateContinue").Interactable);
            clock.ShowCard(13,3,12);yield return new WaitForSecondsRealtime(.6f);Assert.IsFalse(shutter.gameObject.activeSelf);
            var lift=F<Transform>(clock,"cardHover");var y0=lift.position.y;F<DeskTarget>(clock,"cardTarget").OnPointerEnter(new PointerEventData(EventSystem.current));yield return new WaitForSecondsRealtime(.4f);Assert.AreEqual(.045f,lift.position.y-y0,.004f,"kart 45 mm kalkar");
            Assert.AreEqual(Loc.F("DEVAM · V.{0:000}",14),F<DeskTarget>(clock,"cardTarget").HoverTitle);
        }
        [UnityTest] public IEnumerator BlankDeck_WithoutSave_StartsNewCampaign_WithFirstShiftCard()
        {
            // Ö-K4 (21 Aralık 2026): deste önce öğretici seçimini açar; REHBERLİ fişi harekâtı başlatır
            Assert.IsFalse(clock.HasCard);Click(F<DeskTarget>(clock,"stackTarget"));Assert.IsTrue(clock.Choosing,"önce rehber seçimi");Assert.IsFalse(ctrl.Entering);
            Click(F<DeskTarget>(clock,"guidedTarget"));Assert.IsFalse(clock.Choosing);Assert.IsTrue(ctrl.Entering);Assert.IsTrue(GameLaunch.Guided);yield return Wait(()=>clock.Punching);Assert.AreEqual(Loc.F("V.{0:000}",1),F<TMP_Text>(clock,"newCardShift").text);var freshRow=F<TMP_Text>(clock,"freshRow");Assert.AreEqual("",freshRow.text,"damgadan önce boş");bool stamped=false;clock.Stamped+=()=>stamped=true;yield return Wait(()=>stamped);Assert.AreEqual(Loc.F("V.{0:000}",1),freshRow.text,"damgada V.001 satırı basılır (K10)");yield return Wait(()=>!ctrl,15);Assert.IsNotNull(Object.FindFirstObjectByType<GameController>());Assert.AreEqual(GameLaunch.Mode.None,GameLaunch.Pending);
            Assert.AreEqual(1,Object.FindFirstObjectByType<GameController>().Sim.B.guidedCampaign,"REHBERLİ fiş: kayda rehberli yazılır");
            // Ek 4 · E2 8a: yeni harekâtın emir belgeli açılışı (brief değil) radyal örtüyü hiç göstermez; açılış bitene dek kare kare
            var seq=Object.FindFirstObjectByType<OpeningSequence>();Assert.IsNotNull(seq);var radial=F<Image>(seq,"radialShade");Assert.IsNotNull(radial,"8a: radialShade bağlı");
            yield return Wait(()=>seq.Playing,3);Assert.IsFalse(F<bool>(seq,"brief"),"yeni harekât: tam açılış");int frames=0;float maxA=0;
            // Ek 4 · E3 3a (geliştirici (b), Q6): masa lambası bağlı; ampulden deskLampDelayS (0,15) sonra 0,1 s'de yanar. Açılış sürerken kamera
            // kilitli ve harita pozunda, vardiya dizisi oynamıyor (üç yazar zaman içinde çakışmaz); bitince lamba bırakılır, poz tarifinin değerinde
            var lamp=F<Light>(seq,"deskLamp");Assert.IsNotNull(lamp,"3a: OpeningSequence.deskLamp bağlı");Assert.AreEqual("Desk lamp light",lamp.name);
            var rig=Object.FindFirstObjectByType<SiginakCameraRig>();var shift=Object.FindFirstObjectByType<ShiftSequence>(FindObjectsInactive.Include);var pl=Object.FindFirstObjectByType<PoseLighting>(FindObjectsInactive.Include);
            float lampFull=F<float>(seq,"deskIntensity"),startedAt=F<float>(seq,"startedAt"),backS=SiginakTheme.Active.Number("motion.generatorBackS",1.4f),delayS=SiginakTheme.Active.NumberOf("motion.opening.deskLampDelayS",float.NaN);
            Assert.IsTrue(pl.Recipe.TryGet(SiginakPose.Map,out var mapEntry));float mapLamp=mapEntry.lights.Single(l=>l.id=="deskLamp").intensity;
            Assert.AreEqual(mapLamp,lampFull,1e-3f,"taban açılış başında ışığın o anki değeri (harita pozunun tarifi), sahnenin K1 değeri değil");
            int ramp=0;var poseAtStart=rig.Current;
            while(seq.Playing&&frames<600)
            {
                if(radial.gameObject.activeInHierarchy)maxA=Mathf.Max(maxA,radial.color.a);
                float t=Time.unscaledTime-startedAt,want=Mathf.Clamp01((t-backS-delayS)/.1f);string at=$" (t {t:0.000})";
                Assert.AreEqual(want,lamp.intensity/lampFull,.01f,"masa lambası ampulden "+delayS+" s sonra 0,1 s'de"+at);if(want>0&&want<1)ramp++;
                Assert.IsTrue(rig.Locked,"açılışta kamera kilitli"+at);Assert.AreEqual(poseAtStart,rig.Current,"açılışta poz geçişi yok"+at);Assert.IsFalse(shift.Playing,"açılışta vardiya dizisi yok"+at);
                Assert.IsTrue(seq.DrivesDeskLamp,"açılışta lambayı açılış sürer"+at);
                frames++;yield return null;
            }
            for(int i=0;i<3;i++){if(radial.gameObject.activeInHierarchy)maxA=Mathf.Max(maxA,radial.color.a);yield return null;}
            Assert.IsFalse(seq.Playing,"açılış bitti");Assert.Greater(frames,10);Assert.AreEqual(0,maxA,"yeni harekâtın açılışında radyal örtü görünmez ("+frames+" kare)");
            Assert.IsFalse(seq.DrivesDeskLamp,"açılış bitince lamba bırakıldı");Assert.AreEqual(mapLamp,lamp.intensity,1e-3f,"açılış bitince lamba harita pozunun tarifinde");
            TestContext.WriteLine($"3a yeni harekât: {frames} kare, lamba rampasında {ramp} kare (taban {lampFull:0.00})");
        }
        sealed class MemorySettings:IDeskSettings
        {
            public readonly float[] Values={.7f,.8f,.9f,1};public int Saves;public float Get(int c)=>Values[c];public void Set(int c,float v)=>Values[c]=v;public bool Muted{get;set;}public bool RaidDoubleScale{get;set;}public DeskLang Language=>DeskLoc.Instance.Lang;public void SetLanguage(DeskLang lang)=>DeskLoc.Instance.SetLanguage(lang);public void Preview(int c){}public void Save()=>Saves++;
        }
    }
}
