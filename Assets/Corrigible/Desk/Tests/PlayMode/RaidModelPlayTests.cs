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
            yield return BoardPlayKit.WaitFor(()=>Object.FindFirstObjectByType<LiveRaidDataSource>()?.State!=null,8,"baskın sahnesi yüklenmedi");
            yield return BoardPlayKit.WaitFor(()=>!RaidIntro.Playing,40,"baskına giriş geçişi bitmedi");source=Object.FindFirstObjectByType<LiveRaidDataSource>();
            Assert.IsNotNull(source.State.Room,"tek kip: kanadın tek odası (saldırı odası)");Assert.AreEqual(RoomType.Target,source.State.Room.Type);Assert.IsTrue(Baskin.IsAttackRoom(source.State));
            yield return BoardPlayKit.WaitSeconds(.6f);
        }
        [UnityTearDown] public IEnumerator Teardown(){if(RaidLauncher.IsRaidLoaded){var unload=UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("Baskin");while(unload!=null&&!unload.isDone)yield return null;}yield return BoardPlayKit.TearDown();}
        /// <summary>Kayıt 28: kişi kartında adın altındaki satır, kişinin kitleri (eşya sırasıyla, " · " ile; kitsizde "Kitsiz"). Roller kalktı.</summary>
        static string KitLine(SquadSlot s)=>s.Abilities==null||s.Abilities.Count==0?Loc.T("Kitsiz"):string.Join(Loc.T(" · "),s.Abilities.Select(a=>PlanningBoardData.EquipmentName(PlanningBoardData.KitKinds.First(k=>PlanningBoardData.KitAbility(k)==a))));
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
                    var unit=source.State.Units.First(v=>Baskin.IsSpecialist(v)&&v.PersonId==person.PersonId);char letter=Baskin.UnitKey(source.State,unit);source.Select(letter);yield return BoardPlayKit.Frames(2);
                    var card=Object.FindObjectsByType<RaidPersonCardView>(FindObjectsSortMode.None).Single();Visible((RectTransform)card.transform);
                    Assert.AreEqual(person.PersonName,Field<TMP_Text>(card,"person").text);Assert.AreEqual(KitLine(person),Field<TMP_Text>(card,"role").text,"kayıt 28: adın altında rol değil, kişinin kitleri");
                    Assert.AreEqual(Baskin.UnitInitial(unit),Field<TMP_Text>(card,"letter").text,"kayıt 28: diskte adın baş harfi (portre yoksa), seçim tuşu değil");Assert.IsFalse(string.IsNullOrEmpty(Field<TMP_Text>(card,"move").text));
                    StringAssert.Contains(person.PersonName,source.Current.Team.Single(t=>t.Letter==letter).Name);
                }
                source.Select('1');yield return BoardPlayKit.WaitSeconds(.4f);
                StringAssert.Contains(lang==DeskLang.Tr?"KASADA":"CRATE:",source.Current.CrateContents);
            }
            var u=source.State.Units.First(v=>Baskin.IsSpecialist(v)&&Baskin.UnitKey(source.State,v)==source.Selected);int x=u.X,y=u.Y;var dest=source.Current.Moves.First(p=>!source.State.Exits.Any(e=>e.X==p.x&&e.Y==p.y));source.Move(dest);
            yield return BoardPlayKit.WaitFor(()=>!source.Busy,3,"yürüyüş bitmedi");Assert.AreEqual(dest.x,u.X);Assert.AreEqual(dest.y,u.Y);source.Undo();Assert.AreEqual(x,source.State.Units.Single(p=>p.Id==u.Id).X);Assert.AreEqual(y,source.State.Units.Single(p=>p.Id==u.Id).Y);Assert.AreEqual(frozen,BoardPlayKit.Snapshot(),"tahta hamlesi kampanya kaydını değiştirmez");
        }
        /// <summary>İnsan figürü (25 Aralık 2026, SonSalter_InsanFigurleri): oynayan sakin duruşa geçer, ceketi söner; düşerken devrilir, yatan duruşa
        /// geçerken elindeki kasa kalkar, eğim sıfırlanır; geri alınınca hazır duruşuna ve rengine döner. Kırmızı çarpı ve ✓ yok.</summary>
        [UnityTest]
        public IEnumerator PawnDoneAndFall_UseIndependentModelParts()
        {
            var lib=Field<RaidPieceLibrary>(Object.FindFirstObjectByType<RaidBoard3D>(),"lib");var piece=Object.Instantiate(lib.person);try
            {
                var figure=piece.Figure;figure.Dress(new Baskin.Unit{Id=901,Type=Baskin.FieldType,Side='p',Slot=0,PersonName="Agnes",Hp=4,Max=4,Abilities=new System.Collections.Generic.List<string>{"sabotaj"}});
                piece.Rebind();piece.SetStateStyle(lib.pieceState);var tilt=piece.FallBody;var rest=tilt.localRotation;var front=piece.State.Front;var block=new MaterialPropertyBlock();
                Color Front(){front.renderer.GetPropertyBlock(block,front.index);return block.GetColor("_BaseColor");}
                // Blok rengi doğrusal tutar; sRGB'ye gidiş gelişin yuvarlaması bir bayttan küçük
                void Near(Color want,string what=null)=>Assert.Less(Vector4.Distance(want,Front()),1/255f,what);var green=Front();Assert.AreEqual("K_levye_hazir",figure.PoseId);
                piece.SetSpent(true);yield return BoardPlayKit.WaitSeconds(.24f);Assert.AreEqual("K_levye_sakin",figure.PoseId);Assert.AreEqual(0,Quaternion.Angle(rest,tilt.localRotation),.1f);
                Near(lib.pieceState.pawnDoneFront);Assert.IsNull(Field<GameObject>(piece,"spentMark"));piece.SetSpent(false);Near(green);
                string atLanding=null;float leaned=0;var fall=figure.Fall(piece,()=>true,()=>atLanding=figure.PoseId);
                while(fall.MoveNext()){leaned=Mathf.Max(leaned,Quaternion.Angle(rest,tilt.localRotation));yield return fall.Current;}
                Assert.AreEqual("K_levye_hazir",atLanding,"kasa yatan duruştan hemen önce kalkar");Assert.Greater(leaned,5,"devrildi");
                Assert.AreEqual("K_dustu",figure.PoseId);Assert.AreEqual(0,Quaternion.Angle(rest,tilt.localRotation),.1f);Assert.IsTrue(figure.Hurt);Near(lib.pieceState.pawnDoneFront,"düşenin ceketi söner");
                piece.SetDown(false);figure.SetHurt(false);Assert.AreEqual("K_levye_hazir",figure.PoseId);Near(green);
            }finally{Object.Destroy(piece.gameObject);}
        }
        /// <summary>Tur sınırı yok (kayıt 27): kaçışta herkes oynadıysa EMRİ İLET sormaz; oynamamış uzman varsa adıyla sorar, Vazgeç durumu bozmaz.
        /// 22 Aralık 2026: kapıda çıkmayan kişi de sorulur; burada ekip kapıdan uzağa alınır (yalnız oynamamış uzman sorulsun).</summary>
        [UnityTest]
        public IEnumerator EscapeTurn_AsksOnlyForUnusedPeople()
        {
            var b=source.State.Clone();b.Escape=true;b.Turn=20;foreach(var u in b.Units.Where(u=>u.Side=='p')){u.Moved=u.Acted=true;}
            foreach(var u in b.Units.Where(v=>v.Side=='p'&&Baskin.OnBoard(v)&&Baskin.IsGateTile(b,v.X,v.Y)).ToList())
            {
                var t=Enumerable.Range(0,Baskin.N*Baskin.N).Select(k=>new Baskin.Pt(k%Baskin.N,k/Baskin.N)).First(p=>Baskin.CellAt(b,p.X,p.Y).T=="floor"&&Baskin.CellAt(b,p.X,p.Y).O==null&&!Baskin.IsGateTile(b,p.X,p.Y)&&Baskin.UnitAt(b,p.X,p.Y)==null);
                u.X=t.X;u.Y=t.Y;
            }
            var idle=b.Units.First(u=>u.Side=='p'&&Baskin.OnBoard(u));idle.Moved=idle.Acted=false;
            source.OpenForValidation(b);var frozen=BoardPlayKit.Snapshot();source.EndTurn();yield return BoardPlayKit.Frames(2);
            Assert.IsTrue(source.Current.EndConfirm,"oynamamış uzman sorulur");Assert.AreEqual("player",source.State.Phase);Assert.AreEqual(1,source.Current.Unused.Length);
            // Ek5-E10: onay sağ alttaki çelik panelde
            var shown=Field<RaidConfirmPanelView>(source.Hud,"endConfirm");Assert.IsTrue(shown.isActiveAndEnabled);
            source.Cancel();Assert.IsFalse(shown.gameObject.activeSelf);Assert.IsFalse(source.Current.EndConfirm);Assert.AreEqual(frozen,BoardPlayKit.Snapshot());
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
