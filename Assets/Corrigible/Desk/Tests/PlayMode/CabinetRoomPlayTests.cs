using System.Collections;
using System.Reflection;
using Corrigible.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
namespace Corrigible.Desk.Tests
{
    /// <summary>R3f: menü düğmesi (Rev6 K9: kapaklı mantar düğme, kapak 60°) dolabın kendisini kilit nedeni saymaz; açık emir belgesi ise gerçek kilittir.</summary>
    public sealed class CabinetRoomPlayTests
    {
        const string ScaleKey=VideoPrefs.RaidDoubleScaleKey;bool hadScale;int scaleBefore;
        [SetUp] public void KeepScale(){hadScale=PlayerPrefs.HasKey(ScaleKey);scaleBefore=PlayerPrefs.GetInt(ScaleKey);PlayerPrefs.DeleteKey(ScaleKey);}
        [UnityTearDown] public IEnumerator TearDown(){if(hadScale)PlayerPrefs.SetInt(ScaleKey,scaleBefore);else PlayerPrefs.DeleteKey(ScaleKey);PlayerPrefs.Save();yield return BoardPlayKit.TearDown();}
        static T F<T>(object on,string field)=>(T)on.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(on);
        [UnityTest] public IEnumerator OpenDocument_LocksExit_AndDeniedClickDoesNotSaveOrChangeTheGame()
        {
            yield return BoardPlayKit.LoadDesk(passBriefing:false);var c=Object.FindFirstObjectByType<SettingsCabinet>();c.RequestOpen();yield return BoardPlayKit.WaitSeconds(1.5f);var before=BoardPlayKit.Snapshot();int denied=0;c.Exit.Denied+=()=>denied++;
            Assert.AreEqual(ShiftSwitch.State.Disabled,c.Exit.Current);Assert.IsTrue(c.Exit.Target.Interactable);Assert.IsNotEmpty(c.Exit.LockLine);c.Exit.Press();yield return BoardPlayKit.WaitSeconds(.03f);Assert.AreEqual(1,denied);Assert.AreEqual(ShiftSwitch.State.Disabled,c.Exit.Current);Assert.AreEqual(before,BoardPlayKit.Snapshot());
        }
        [UnityTest] public IEnumerator IdleDesk_AllowsTheExitCover_WhenCabinetIsOpen()
        {
            yield return BoardPlayKit.LoadDesk();var c=Object.FindFirstObjectByType<SettingsCabinet>();c.RequestOpen();yield return BoardPlayKit.WaitSeconds(1.5f);Assert.AreEqual(ShiftSwitch.State.Idle,c.Exit.Current);c.Exit.Press();yield return BoardPlayKit.WaitSeconds(.3f);Assert.AreEqual(ShiftSwitch.State.CoverOpen,c.Exit.Current);Assert.Greater(c.Exit.CoverDeg,55,"Rev6 K9: kapaklı düğmenin kapağı 60°");Assert.LessOrEqual(c.Exit.CoverDeg,61);Assert.IsTrue(c.Exit.Cancel());
        }
        /// <summary>
        /// Ek5-Y8: kapağın iç yüzündeki ÇÖZÜNÜRLÜK anahtarı gerçek fare ve klavyeyle. Tıklama çevirir, düğmenin çevresinde sürükleme çevirir ve bırakış ikinci kez
        /// çevirmez, klavyenin sırasında DİL'den sonra gelir; her seferinde tercih yazılır ve kapak açık kalır. Kapalı dolapta ışın anahtara değil dolaba çarpar.
        /// Dolap yeniden açılınca anahtar tercihin hâlindedir.
        /// </summary>
        [UnityTest] public IEnumerator ResolutionSwitch_ClickDragAndKeys_WriteThePref_TheDoorStaysOpen()
        {
            yield return BoardPlayKit.LoadDesk();var c=Object.FindFirstObjectByType<SettingsCabinet>();var sw=F<CabinetToggle>(c,"resolution");var knob=F<PartDriver>(sw,"handlePart").transform;var box=sw.GetComponent<BoxCollider>();
            Physics.SyncTransforms();var from=c.CameraAnchor.position;Assert.IsTrue(Physics.Raycast(from,box.bounds.center-from,out var closed,10));Assert.AreSame(F<DeskTarget>(c,"closedTarget").gameObject,closed.collider.gameObject,"kapalı dolapta kapak tıklanır");
            c.RequestOpen();yield return BoardPlayKit.WaitFor(()=>c.Current==SettingsCabinet.State.Open&&!BoardPlayKit.Rig.InTransition,5,"dolap açılır");yield return BoardPlayKit.Frames(2);
            Vector2 At(float x,float y)=>BoardPlayKit.ScreenPoint(sw.transform.TransformPoint(box.center+new Vector3(x*box.size.x/2,y*box.size.y/2,-box.size.z/2)));
            void Is(bool on,string how){Assert.AreEqual((on,on,SettingsCabinet.State.Open),(VideoPrefs.RaidDoubleScale,sw.On,c.Current),how);}
            Is(false,"başta 1×");var at=At(0,0);Assert.AreSame(sw.gameObject,BoardPlayKit.FirstHit(at).gameObject,BoardPlayKit.DescribeHits(at));
            yield return BoardPlayKit.LeftClick(at);Is(true,"tıklama 2×");Assert.IsTrue(sw.Target.IsHovered);Assert.AreEqual(("ÇÖZÜNÜRLÜK","Tahta daha net; ekran kartını daha çok yorar."),(sw.Target.HoverTitle,sw.Target.Line));
            yield return BoardPlayKit.WaitSeconds(.2f);Assert.AreEqual(-45,Mathf.DeltaAngle(0,knob.localEulerAngles.z),1,"düğme 2×'i gösterir");Assert.Less((knob.localPosition-F<PartDriver>(sw,"handlePart").PivotLocal).magnitude,1e-5f,"imleç üstündeyken düğme kalkmaz");
            yield return BoardPlayKit.LeftDrag(At(.7f,.2f),At(-.7f,.2f));Is(false,"sola sürükleme 1×");yield return BoardPlayKit.LeftDrag(At(-.7f,.2f),At(.7f,.2f));Is(true,"sağa sürükleme 2×");
            yield return BoardPlayKit.PressKey(Key.LeftArrow);Is(false,"üzerindeyken sol ok");
            // Tab: kanallar, SES, DİL, ÇÖZÜNÜRLÜK; fare boş bir yerdeyken odak klavyede kalır
            yield return BoardPlayKit.MoveMouse(BoardPlayKit.ScreenPoint(F<Transform>(c,"leafHinge").TransformPoint(new Vector3(-.27f,-.2f,.033f))));yield return null;Assert.IsFalse(sw.Target.IsHovered);
            yield return BoardPlayKit.PressKey(Key.Tab);Assert.AreEqual(0,F<int>(c,"focus"));for(int i=0;i<6;i++)yield return BoardPlayKit.PressKey(Key.Tab);Assert.AreSame(sw.Target,F<DeskTarget[]>(c,"controls")[F<int>(c,"focus")],"DİL'den sonra");Assert.AreSame(F<CabinetSelector>(c,"language").Target,F<DeskTarget[]>(c,"controls")[F<int>(c,"focus")-1]);
            yield return BoardPlayKit.PressKey(Key.UpArrow);Is(true,"yukarı ok");yield return BoardPlayKit.PressKey(Key.DownArrow);Is(false,"aşağı ok");Assert.AreEqual(0,PlayerPrefs.GetInt(ScaleKey,5),"tercih yazıldı");
            c.Close();yield return BoardPlayKit.WaitFor(()=>c.Current==SettingsCabinet.State.Closed,5,"kapanır");VideoPrefs.RaidDoubleScale=true;c.RequestOpen();yield return BoardPlayKit.WaitFor(()=>c.Current==SettingsCabinet.State.Open,5,"yeniden açılır");Is(true,"yeniden açılınca tercihin hâli");
        }
    }
}
