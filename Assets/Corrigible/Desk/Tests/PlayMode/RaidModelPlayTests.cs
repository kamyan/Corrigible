using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;
namespace Corrigible.Desk.Tests
{
    /// <summary>R11: gerçek eklemeli sahne; isimli kadro, komut/geri al, menteşeler ve kalıcı kayıp onayı. Tek kip: hepsi kanadın tek
    /// odasında (Ek 5, Ek5-A7b: saldırı odası; sürüm 15'te giriş odası); kaçışın son turu saldırı odasının tesis durumudur.</summary>
    public sealed class RaidModelPlayTests
    {
        LiveRaidDataSource source;
        static T Field<T>(Object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return BoardPlayKit.LoadDesk();var next=BoardPlayKit.Sim.NextLiberationSector(BoardPlayKit.Sim.S.Liberation.CurrentRegion);
            var started=BoardPlayKit.Game.StartLiberationRaid(next.Id);Assert.IsTrue(started.Ok,started.Msg);
            yield return BoardPlayKit.WaitFor(()=>Object.FindFirstObjectByType<LiveRaidDataSource>()?.State!=null,8,"baskın sahnesi yüklenmedi");source=Object.FindFirstObjectByType<LiveRaidDataSource>();
            Assert.IsNotNull(source.State.Room,"tek kip: kanadın tek odası (saldırı odası)");Assert.AreEqual(RoomType.Target,source.State.Room.Type);Assert.IsTrue(Baskin.IsAttackRoom(source.State));
            yield return BoardPlayKit.WaitSeconds(.6f);
        }
        [UnityTearDown] public IEnumerator Teardown(){if(RaidLauncher.IsRaidLoaded){var unload=UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("Baskin");while(unload!=null&&!unload.isDone)yield return null;}yield return BoardPlayKit.TearDown();}
        static void Visible(RectTransform rect)
        {
            var points=new Vector3[4];rect.GetWorldCorners(points);foreach(var p in points){Assert.That(p.x,Is.InRange(-1f,Screen.width+1f),rect.name);Assert.That(p.y,Is.InRange(-1f,Screen.height+1f),rect.name);}
        }
        [UnityTest]
        public IEnumerator PersonCard_StaysOnScreenInBothLanguages_AndMoveUndoUsesTheSameState()
        {
            var frozen=BoardPlayKit.Snapshot();var squad=BoardPlayKit.Sim.PlanningSquad();
            foreach(var lang in new[]{DeskLang.Tr,DeskLang.En})
            {
                DeskLoc.Instance.SetLanguage(lang);Assert.AreEqual(3,source.Current.Team.Length);
                // Ek5-E5a: ekip kartlarının yerinde seçilinin kartı; üçü de sırayla seçilir
                foreach(var person in squad)
                {
                    char letter=Baskin.UnitTypes[person.Type].Short[0];source.Select(letter);yield return BoardPlayKit.Frames(2);
                    var card=Object.FindObjectsByType<RaidPersonCardView>(FindObjectsSortMode.None).Single();Visible((RectTransform)card.transform);
                    Assert.AreEqual(person.PersonName,Field<TMP_Text>(card,"person").text);Assert.AreEqual(Baskin.UnitTypes[person.Type].Name,Field<TMP_Text>(card,"role").text);
                    Assert.AreEqual(letter.ToString(),Field<TMP_Text>(card,"letter").text);Assert.IsFalse(string.IsNullOrEmpty(Field<TMP_Text>(card,"move").text));
                    StringAssert.Contains(person.PersonName,source.Current.Team.Single(t=>t.Letter==letter).Name);
                }
                source.Select('T');yield return BoardPlayKit.WaitSeconds(.4f);
                StringAssert.Contains(lang==DeskLang.Tr?"KASADA":"CRATE:",source.Current.CrateContents);
            }
            var u=source.State.Units.First(x=>x.Side=='p'&&x.Type=="tek");int x=u.X,y=u.Y;var dest=source.Current.Moves.First(p=>!source.State.Exits.Any(e=>e.X==p.x&&e.Y==p.y));source.Move(dest);
            yield return BoardPlayKit.WaitFor(()=>!source.Busy,3,"yürüyüş bitmedi");Assert.AreEqual(dest.x,u.X);Assert.AreEqual(dest.y,u.Y);source.Undo();Assert.AreEqual(x,source.State.Units.Single(p=>p.Id==u.Id).X);Assert.AreEqual(y,source.State.Units.Single(p=>p.Id==u.Id).Y);Assert.AreEqual(frozen,BoardPlayKit.Snapshot(),"tahta hamlesi kampanya kaydını değiştirmez");
        }
        [UnityTest]
        public IEnumerator PawnDoneAndFall_UseIndependentModelParts()
        {
            var lib=Field<RaidPieceLibrary>(Object.FindFirstObjectByType<RaidBoard3D>(),"lib");var piece=Object.Instantiate(lib.technician);try
            {
                var letter=Field<Transform>(piece,"letterPivot");var tilt=Field<Transform>(piece,"fallPivot");var rest=letter.localRotation;var tiltRest=tilt.localRotation;
                // Ek5-I5a (Ek5-S113 b): yaralı piyonda parça açılmaz; plaka ve hasar bandı piyonda yok, can etikette
                int parts=piece.GetComponentsInChildren<Renderer>().Length;piece.SetHp(1,2);Assert.AreEqual(parts,piece.GetComponentsInChildren<Renderer>().Length,"yaralıda açılan parça yok");
                // Ek 5 (Ek5-C3): oynamış piyon malzemeyle anlatılır (PROMPT_rev6_ek5.md §4, hedef R03): ön yüz grileşir, harf arkasını dönmez, ✓ yok
                piece.SetStateStyle(lib.pieceState);var front=piece.State.Front;var block=new MaterialPropertyBlock();
                Color Front(){front.renderer.GetPropertyBlock(block,front.index);return block.GetColor("_BaseColor");}
                // Blok rengi doğrusal tutar; sRGB'ye gidiş gelişin yuvarlaması bir bayttan küçük
                void Near(Color want,string what=null)=>Assert.Less(Vector4.Distance(want,Front()),1/255f,what);var green=Front();
                piece.SetSpent(true);yield return BoardPlayKit.WaitSeconds(.24f);Assert.AreEqual(0,Quaternion.Angle(rest,letter.localRotation),.1f);Assert.AreEqual(0,Quaternion.Angle(tiltRest,tilt.localRotation),.1f);
                Near(lib.pieceState.pawnDoneFront);Assert.IsNull(Field<GameObject>(piece,"spentMark"));
                piece.SetDown(true);Assert.AreEqual(70,Quaternion.Angle(tiltRest,tilt.localRotation),.1f);Near(green,"düşen piyon kendi renginde");
                piece.SetDown(false);piece.SetSpent(false);yield return BoardPlayKit.WaitSeconds(.24f);Assert.AreEqual(0,Quaternion.Angle(rest,letter.localRotation),.1f);Near(green);
            }finally{Object.Destroy(piece.gameObject);}
        }
        [UnityTest]
        public IEnumerator LastEscapeTurn_AlwaysRequiresNamedPermanentLossConfirmation()
        {
            var b=source.State.Clone();b.Escape=true;b.Turn=b.MaxTurns;foreach(var u in b.Units.Where(u=>u.Side=='p')){u.Moved=u.Acted=true;}
            source.OpenForValidation(b);var frozen=BoardPlayKit.Snapshot();source.EndTurn();yield return BoardPlayKit.Frames(2);
            Assert.IsTrue(source.Current.EndConfirm);Assert.AreEqual("player",source.State.Phase);foreach(var u in b.Units.Where(u=>u.Side=='p'&&Baskin.OnBoard(u)))Assert.IsTrue(source.Current.LastTurnLines.Any(l=>(l.Text+l.Strong).Contains(u.PersonName)),u.PersonName+" onayda adıyla");
            // Ek5-E10: onay sağ alttaki çelik panelde; satır başına bir yazı
            var shown=Field<RaidConfirmPanelView>(source.Hud,"endConfirm");Assert.IsTrue(shown.isActiveAndEnabled);var texts=shown.GetComponentsInChildren<TMP_Text>().Select(t=>t.text).ToArray();
            foreach(var l in source.Current.LastTurnLines)Assert.IsTrue(texts.Any(t=>t.EndsWith(l.Text??l.Strong)),l.Text??l.Strong);source.Cancel();Assert.IsFalse(shown.gameObject.activeSelf);Assert.IsFalse(source.Current.EndConfirm);Assert.AreEqual(frozen,BoardPlayKit.Snapshot());
        }
        [UnityTest]
        public IEnumerator RetreatResult_ReturnsToDesk_AndReplayPreservesNamedSurvivors()
        {
            var ids=BoardPlayKit.Sim.PlanningSquad().Select(p=>p.PersonId).ToArray();source.Retreat();Assert.IsTrue(source.Current.RetreatArmed);source.Retreat();yield return BoardPlayKit.WaitSeconds(.7f);Assert.IsTrue(source.Current.Finished);source.Continue();
            yield return BoardPlayKit.WaitFor(()=>!RaidLauncher.IsRaidLoaded,8,"baskın kapanmadı");Assert.IsNull(BoardPlayKit.Sim.S.Raid);foreach(string id in ids)Assert.IsTrue(BoardPlayKit.Sim.Board.Person(id).Alive);
            BoardPlayKit.Game.Save();var restored=Replay.Restore(BoardPlayKit.Game.SavedRecord());Assert.IsNull(restored.S.Raid);foreach(string id in ids)Assert.IsTrue(restored.Board.Person(id).Alive);
        }
    }
}
