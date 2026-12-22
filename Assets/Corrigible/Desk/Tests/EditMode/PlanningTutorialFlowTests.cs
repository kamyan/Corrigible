using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
namespace Corrigible.Desk.Tests
{
    public sealed class PlanningTutorialFlowTests
    {
        static void At(PlanningTutorialFlow f,string id)=>Assert.AreEqual(id,f.Current?.Id);
        /// <summary>İLK KEZ notunun gövdesi (Ö7: eski konu adımlarının metinleri kataloğa geçti).</summary>
        static string Note(string id,Simulation sim)=>FirstTimeNotes.Find(id).Body(new FirstTimeContext{Sim=sim});

        [Test] public void FirstShift_RequiresRealActions_AndPhysicalFiling()
        {
            var f=new PlanningTutorialFlow();var c=new PlanningTutorialContext();
            void At(string id)=>Assert.AreEqual(id,f.Current?.Id);
            // Ö-K8: girişten sonra sığınak turu; her durak ANLADIM ile geçer, kendiliğinden geçmez
            At("intro");f.Update(c);At("intro");f.Acknowledge();f.Update(c);
            foreach(var id in PlanningTutorialFlow.TourIds){At(id);f.Update(c);At(id);f.Acknowledge();f.Update(c);}
            At("board");
            c.BoardOpen=true;f.Update(c);At("person");c.PersonSelected=true;f.Update(c);At("assign");f.Update(c);At("assign");
            c.AssignedCook=true;f.Update(c);At("gear");f.Acknowledge();f.Update(c);At("develop");f.Update(c);At("develop");
            // Öğretici (Ö-K3, §3.2 adım 5): karakter geliştirme, sonra tarif defteri, iş emri ve hammadde; hiçbiri ANLADIM ile geçmez
            c.Developed=true;f.Update(c);At("recipe");c.BookOpen=true;f.Update(c);At("queue");c.OrderQueued=true;f.Update(c);At("reserve");f.Update(c);At("reserve");
            c.OrderReady=true;f.Update(c);At("intel");f.Acknowledge();f.Update(c);At("back");
            c.BoardOpen=false;f.Update(c);At("slip");c.SlipOpen=true;f.Update(c);At("order");
            c.RaidOrdered=c.RaidLoaded=true;f.Update(c);At("raidBoard");f.Acknowledge();f.Update(c);At("raidIntent");f.Acknowledge();f.Update(c);At("raidSelect");
            c.RaidSelected=true;f.Update(c);At("raidMove");
            // Ek 5 (Ek5-S30): baskın tek oda; ileri geçit, GEÇ ve ara oda adımları akıştan çıktı, tur bitince hedef adımı gelir
            c.RaidMoved=true;f.Update(c);At("raidAbility");c.RaidActed=true;f.Update(c);At("raidTurn");c.RaidTurnEnded=true;f.Update(c);At("raidTarget");
            c.RaidProgress=1;f.Update(c);At("raidTarget");c.RaidProgress=4;f.Update(c);At("raidEscape");
            c.RaidOver=true;f.Update(c);At("result");c.RaidOrdered=c.RaidLoaded=false;c.Raids=1;f.Update(c);At("result");
            c.ReportOpen=true;f.Update(c);At("report");c.ReportOpen=false;f.Update(c);At("rest");f.Acknowledge();f.Update(c);At("print");
            c.Printed=true;f.Update(c);At("file");f.Update(c);At("file");c.Day=1;c.Printed=false;f.Update(c);At("goal");
            f.Acknowledge();f.Update(c);At("go");f.Acknowledge();Assert.IsTrue(f.Finished,"rehber kapanışla biter; kapı ve olay İLK KEZ notlarıdır (Ö7)");
        }
        /// <summary>
        /// Ö-K8 (21 Aralık 2026): sığınak turu girişin hemen ardından gelir: K1'den görünen on bölüm, yukarıdan aşağı. Her durak ANLADIM ile
        /// geçen bilgi adımıdır (kendiliğinden geçmez); hedefi masanın bir çapasıdır, işaretçinin etiketi BAK. İlk durak "counters"
        /// (kimliği ve tasarımın not boyu korunur); tur bitince pano adımı gelir; tur dışındaki adımlar karartmaz.
        /// </summary>
        [Test] public void Tour_FollowsTheIntro_WithTenDeskStops()
        {
            CollectionAssert.AreEqual(new[]{"counters","tourThreat","tourRegions","tourLast","tourMap","tourTelex","tourRadio","tourKeys","tourEvrak","tourSwitch"},PlanningTutorialFlow.TourIds);
            int first=PlanningTutorialFlow.IndexOf("counters");Assert.AreEqual(PlanningTutorialFlow.IndexOf("intro")+1,first,"tur girişten hemen sonra");
            var c=new PlanningTutorialContext();
            for(int i=0;i<PlanningTutorialFlow.TourIds.Length;i++)
            {
                var s=PlanningTutorialFlow.Steps[first+i];Assert.AreEqual(PlanningTutorialFlow.TourIds[i],s.Id,"duraklar art arda");
                Assert.IsTrue(s.Info&&s.Tour&&s.Done==null,s.Id+": ANLADIM ile geçen bilgi adımı");
                CollectionAssert.Contains(TutorialTargets.DeskAnchors,s.Anchor,s.Id+": masanın çapası");
                var spec=TutorialTargets.For(s,c,null,null);Assert.AreEqual(s.Anchor,spec.Anchor,s.Id);Assert.AreEqual(Loc.T("BAK"),spec.Label,s.Id);
                var f=new PlanningTutorialFlow(first+i);f.Update(c);Assert.AreEqual(s.Id,f.Current.Id,s.Id+": kendiliğinden geçmez");
            }
            Assert.AreEqual("board",PlanningTutorialFlow.Steps[first+PlanningTutorialFlow.TourIds.Length].Id,"tur bitince pano");
            Assert.IsFalse(PlanningTutorialFlow.Steps.Where(s=>!PlanningTutorialFlow.TourIds.Contains(s.Id)).Any(s=>s.Tour),"tur dışında karartma yok");
        }
        /// <summary>
        /// Öğretici (21 Aralık 2026, Ö-K3 ve §3.2 adım 5): eşya adımından sonra karakter geliştirme ve üretim. Dördü de eylemle geçen bekleme
        /// adımıdır; pano açıkken hedefleri HAREKET +1 yuvası, tarif defteri ve İŞ EMRİ formu, kapalıyken SIĞINAK tuşu. Gelişimin süresi ve zırh
        /// plakasının girdileri denge değerlerinden yazılır; açık bir emir varsa girdileri onunkidir. Defter açıkken iş emri açılmışsa defter adımı
        /// da geçer (sürükleme defteri kapatır).
        /// </summary>
        [Test] public void DevelopAndProduction_FollowTheGear_PointAtTheBoard_AndWriteTheBalance()
        {
            int gear=PlanningTutorialFlow.IndexOf("gear");
            CollectionAssert.AreEqual(new[]{"develop","recipe","queue","reserve","intel"},PlanningTutorialFlow.Steps.Skip(gear+1).Take(5).Select(s=>s.Id).ToArray());
            foreach(var id in new[]{"develop","recipe","queue","reserve"})Assert.IsFalse(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)].Info,id+": eylemle geçer");
            var open=new PlanningTutorialContext{BoardOpen=true};var shut=new PlanningTutorialContext();
            PlanningTutorialStep S(string id)=>PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)];
            var dev=TutorialTargets.For(S("develop"),open,null,null);Assert.AreEqual(PlanningBoardData.DevelopMove,dev.Pocket);Assert.AreEqual(Loc.T("SÜRÜKLE: HAREKET +1"),dev.Label);
            Assert.AreEqual(TutorialTargets.BoardRecipes,TutorialTargets.For(S("recipe"),open,null,null).Anchor);
            Assert.AreEqual(TutorialTargets.BoardOrder,TutorialTargets.For(S("queue"),open,null,null).Anchor);Assert.AreEqual(Loc.T("SÜRÜKLE: ZIRH PLAKASI"),TutorialTargets.For(S("queue"),open,null,null).Label);
            Assert.AreEqual(TutorialTargets.BoardOrder,TutorialTargets.For(S("reserve"),open,null,null).Anchor);
            foreach(var id in new[]{"develop","recipe","queue","reserve"})Assert.AreEqual(TutorialTargets.KeyShelter,TutorialTargets.For(S(id),shut,null,null).Anchor,id+": pano kapalı");
            var sim=Simulation.NewGame(5,new Balance{boardDevelopShifts=4});
            StringAssert.Contains("4",PlanningTutorialFlow.BodyText(S("develop"),sim),"gelişimin süresi dengeden");
            Assert.AreEqual(sim.B.boardArmorMetal+" metal, "+sim.B.boardArmorCloth+" kumaş",PlanningTutorialFlow.OrderInputs(sim),"zırh plakasının girdileri");
            StringAssert.Contains(PlanningTutorialFlow.OrderInputs(sim),PlanningTutorialFlow.BodyText(S("reserve"),sim));
            Assert.IsTrue(sim.QueueProduction("emp_cell").Ok);
            StringAssert.Contains(sim.B.boardEmpMetal+" metal",PlanningTutorialFlow.OrderInputs(sim),"açık emrin girdileri");
            var f=new PlanningTutorialFlow(PlanningTutorialFlow.IndexOf("recipe"));f.Update(new PlanningTutorialContext{BoardOpen=true,OrderQueued=true});Assert.AreEqual("reserve",f.Current.Id,"emir açıksa defter ve emir adımları geçer");
        }
        [Test] public void EarlierRaidOrEarlyLoss_DoesNotStrandTheGuideInPreparationOrActions()
        {
            var f=new PlanningTutorialFlow();var c=new PlanningTutorialContext{RaidOrdered=true};f.Update(c);Assert.AreEqual("raidBoard",f.Current.Id);
            c.RaidOver=true;f.Update(c);Assert.AreEqual("result",f.Current.Id);
        }
        [Test] public void FiledFirstShift_SkipsTheFirstShiftSteps_ButNotTheGoal()
        {
            var f=new PlanningTutorialFlow(1);var c=new PlanningTutorialContext{Day=1};f.Update(c);At(f,"goal");
            // Hedef bir bilgi adımıdır: kendiliğinden geçilmez; sonraki vardiyada sefere çıkmak geri götürmez.
            c.RaidOrdered=true;c.Day=2;f.Update(c);At(f,"goal");
        }
        [Test] public void BlockingSequence_Waits_AndResumeRestoresOnlyAValidStep()
        {
            var f=new PlanningTutorialFlow(PlanningTutorialFlow.IndexOf("board"));var c=new PlanningTutorialContext{Blocked=true,BoardOpen=true};f.Update(c);Assert.AreEqual("board",f.Current.Id);
            c.Blocked=false;f.Update(c);Assert.AreEqual("person",f.Current.Id);
            Assert.AreEqual(0,new PlanningTutorialFlow(-1).Index);Assert.AreEqual(PlanningTutorialFlow.Steps.Length-1,new PlanningTutorialFlow(999).Index);
        }
        [Test] public void RealAssignment_AlsoCountsAsHandlingAPersonCard()
        {
            var f=new PlanningTutorialFlow(PlanningTutorialFlow.IndexOf("person"));f.Update(new PlanningTutorialContext{AssignedCook=true});Assert.AreEqual("gear",f.Current.Id);
        }
        [Test] public void Steps_AreUniqueAndSkippable_WithoutGameState()
        {
            CollectionAssert.AllItemsAreUnique(PlanningTutorialFlow.Steps.Select(s=>s.Id));Assert.IsTrue(PlanningTutorialFlow.Steps.All(s=>!string.IsNullOrWhiteSpace(s.Body)&&(s.Info||s.Done!=null)));
            var f=new PlanningTutorialFlow();f.Skip();Assert.IsFalse(f.Update(new PlanningTutorialContext()));Assert.IsNull(f.Current);
        }

        // ---------------------------------------------------------------- Ö7 (21 Aralık 2026): konu bölümü İLK KEZ notları oldu

        /// <summary>Hedef adımından sonra rehber kapanışla biter; eski konu adımları akışta yoktur, kayıtlı rehber onlardan kapanıştan sürer;
        /// olay, karar, kapı, damga ve İFŞA İLK KEZ notudur (aynı metinler).</summary>
        [Test] public void AfterTheGoal_TheGuideCloses_AndTheTopicsAreFirstTimeNotes()
        {
            var c=new PlanningTutorialContext{Day=1};var f=new PlanningTutorialFlow(PlanningTutorialFlow.GoalIndex);f.Update(c);At(f,"goal");
            c.Day=12;f.Update(c);At(f,"goal");f.Acknowledge();f.Update(c);At(f,"go");f.Acknowledge();Assert.IsTrue(f.Finished);
            int go=PlanningTutorialFlow.IndexOf("go");Assert.AreEqual(PlanningTutorialFlow.GoalIndex+1,go,"hedefin ardından kapanış");
            foreach(var id in new[]{"watch","event","decide","door","stamp","exposure","switch"})
            {
                Assert.AreEqual(-1,PlanningTutorialFlow.IndexOf(id),id+": akışta yok");
                Assert.AreEqual(go,PlanningTutorialFlow.ResumeIndex(id,0),id+": kayıtlı rehber kapanıştan sürer");
            }
            // Eski dizinli kayıt (2026-11-24'ten önce): eski konu dizinleri de kapanışa düşer
            for(int i=18;i<=24;i++)Assert.AreEqual(go,PlanningTutorialFlow.FromLegacyIndex(i),"eski dizin "+i);
            Loc.SetLanguage(Loc.Turkish);
            foreach(var (id,title) in new[]{("firstEvent","OLAY TUTANAĞI"),("firstDecide","SATIR SEÇ, KARARA BAĞLA"),("firstDoor","KAPIDA ADAYLAR"),("firstStamp","KARTI OKU, DAMGALA"),("firstExposure","İFŞA VE İZLER")})
                Assert.AreEqual(title,FirstTimeNotes.Find(id).Title(new FirstTimeContext{Sim=Simulation.NewGame(79,new Balance())}),id);
        }
        [Test] public void Bodies_FillLiveValues_GoalLineReadsTheFourCounters()
        {
            var sim=Simulation.NewGame(79,new Balance());
            Loc.SetLanguage(Loc.Turkish);
            string goal=PlanningTutorialFlow.GoalLine(sim);
            int total=sim.S.Liberation.Regions.Sum(r=>r.Sectors.Count);
            StringAssert.Contains("sektör\u00a00/"+total,goal);   // etiket ve değer bölünmez boşlukla bağlı
            StringAssert.Contains("güven\u00a0"+sim.S.Trust,goal);
            StringAssert.Contains("/"+Loc.Num(sim.B.liberationAlarmThreshold,"0.#"),goal);
            StringAssert.Contains("ifşa\u00a00/"+sim.B.exposureThreshold,goal);
            foreach(var s in PlanningTutorialFlow.Steps)
            {
                string body=PlanningTutorialFlow.BodyText(s,sim);
                Assert.IsFalse(body.Contains("{0}"),s.Id+": yer tutucu dolmadı");
                if(s.Id=="goal")StringAssert.EndsWith(goal,body);
            }
            StringAssert.StartsWith("Bütün sektörleri al: son şalter açılır, finali o başlatır.",
                PlanningTutorialFlow.BodyText(PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("goal")],sim));
            // Ö7: İFŞA ve damga İLK KEZ notları (canlı değerler aynı)
            StringAssert.Contains("İfşa "+sim.B.exposureThreshold,Note("firstExposure",sim));
            StringAssert.Contains(Loc.Num(sim.DismissSuppliesPreview,"0.##")+" erzak",Note("firstStamp",sim));
        }
        /// <summary>
        /// 2026-11-24 (geliştirici: "ilk baskın bitene kadar adım adım"): ilk baskın tahtadan dönüşe adım adımdır; her adım tesisin
        /// gerçek etiketini anar (EMRİ İLET, kasa, giriş geçidi). Sahadaki sızmacı varsayılan açık: İFŞA adımı köpeği ve EMP sonrası
        /// kilitlenmeyi anar. Ek 5 (Ek5-A7a, Ek5-S30): baskın tek oda; ileri geçit, herkes kapıda GEÇ ve ikinci pafta adımları akıştan
        /// çıktı (metinleri yalnız tabloda; kimlikleri kayıtlı rehber için tanınır); tahta, hedef ve dönüş adımları tek odayı söyler.
        /// </summary>
        /// <summary>
        /// Öğretici baskın (21 Aralık 2026, Ö-K1 ve Ö-K2): rehberli harekâtın ilk baskını eğitim odasında; fiş ve tahta notu bunu söyler.
        /// Tahta ve niyet notları okunurken hiçbir girdi işlemez; senaryo adımında not, hedef ve girdi kapısı tahtanın hâlinden sıradaki
        /// hamleyi izler (yalnız o işler); baskın bitince sonuç adımı gelir. Öğretici olmayan baskında senaryo adımı hemen geçer.
        /// </summary>
        [Test] public void TutorialRaid_ScriptStep_NoteTargetAndGate_FollowTheBoard()
        {
            Loc.SetLanguage(Loc.Turkish);
            var sim=Simulation.NewGame(79,new Balance{shelterEventsEnabled=false,planningBoardEnabled=true,guidedCampaign=1,liberationAlarmPerShift=0,admissionKnockMin=100,admissionKnockMax=100});
            StringAssert.Contains("eğitim odasında",Body("slip",sim),"fiş: ilk baskın eğitim odasında");
            StringAssert.DoesNotContain("teybe",Body("slip",sim),"eğitim odası teybe kaydedilmez");
            StringAssert.DoesNotContain("tur sayacı",Body("raidAbility",sim),"kayıt 27: tur sınırı yok");
            var order=sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);Assert.IsTrue(order.Ok,order.Msg);
            Assert.IsTrue(sim.S.Raid.Params.Tutorial);
            var B=sim.OpenRaidRoom();
            StringAssert.Contains("Eğitim odası",Body("raidBoard",sim));
            Assert.AreEqual(TutorialRoom.Script.Count,PlanningTutorialFlow.ScriptNotes.Length,"her senaryo adımına bir not");
            var f=new PlanningTutorialFlow(PlanningTutorialFlow.IndexOf("order"));
            var c=new PlanningTutorialContext{RaidOrdered=true,RaidLoaded=true,TutorialRaid=true};
            f.Update(c);At(f,"raidBoard");f.Acknowledge();f.Update(c);At(f,"raidIntent");f.Acknowledge();f.Update(c);At(f,"raidScript");
            Assert.AreEqual(PlanningTutorialFlow.IndexOf("raidScript"),PlanningTutorialFlow.ScriptIndex);
            bool Allows(RaidDataSource.GuideInput k,Baskin.Unit u=null,UnityEngine.Vector2Int t=default)=>PlanningTutorialFlow.ScriptAllows(B,true,k,u,t);
            foreach(var u in B.Units.Where(v=>v.Side=='p'))
                Assert.IsFalse(PlanningTutorialFlow.ScriptAllows(B,false,RaidDataSource.GuideInput.Select,u,default),"tahta notu okunurken seçim yok");
            Assert.IsFalse(PlanningTutorialFlow.ScriptAllows(B,false,RaidDataSource.GuideInput.EndTurn,null,default),"tahta notu okunurken emir yok");
            for(int i=0;i<TutorialRoom.Script.Count;i++)
            {
                var s=TutorialRoom.Script[i];c.ScriptAt=TutorialRoom.Progress(B);Assert.AreEqual(i,c.ScriptAt);
                var note=PlanningTutorialFlow.ScriptNote(f.Current,c);Assert.IsNotNull(note,"adım "+i);
                Assert.AreEqual(PlanningTutorialFlow.ScriptNotes[i].Title,note.Value.Title);
                Assert.IsFalse(Allows(RaidDataSource.GuideInput.Other,B.Units.First(v=>v.Side=='p'&&Baskin.OnBoard(v))),"adım "+i+": geri alma, tesis hamlesi, geri çekilme yok");
                if(s.IsEnd)
                {
                    Assert.IsTrue(Allows(RaidDataSource.GuideInput.EndTurn),"adım "+i+": emri ilet");
                    foreach(var u in B.Units.Where(v=>v.Side=='p'&&Baskin.OnBoard(v)))Assert.IsFalse(Allows(RaidDataSource.GuideInput.Select,u),"adım "+i+": tur sonunda seçim yok");
                    Assert.AreEqual(TutorialTargets.RaidEnd,TutorialTargets.For(f.Current,c,B,null).Anchor);
                }
                else
                {
                    var u=TutorialRoom.UnitOf(B,s);var other=B.Units.FirstOrDefault(v=>v.Side=='p'&&Baskin.OnBoard(v)&&Baskin.IsSpecialist(v)&&v.Slot!=s.Slot);
                    var goal=new UnityEngine.Vector2Int(s.X,s.Y);var wrong=new UnityEngine.Vector2Int((s.X+1)%Baskin.N,s.Y);
                    Assert.IsTrue(Allows(RaidDataSource.GuideInput.Select,u),"adım "+i+": adımın uzmanı");
                    if(other!=null)Assert.IsFalse(Allows(RaidDataSource.GuideInput.Select,other),"adım "+i+": başka uzman");
                    Assert.IsFalse(Allows(RaidDataSource.GuideInput.EndTurn),"adım "+i+": emir erken");
                    Assert.AreEqual(new Baskin.Pt(u.X,u.Y),TutorialTargets.For(f.Current,c,B,null).Tile,"adım "+i+": önce uzmanın taşı");
                    if(other!=null)Assert.AreEqual(new Baskin.Pt(u.X,u.Y),TutorialTargets.For(f.Current,c,B,other).Tile,"adım "+i+": yanlış kişi seçiliyse de");
                    if(s.Kind==TutorialRoom.Step.Walk)
                    {
                        Assert.IsTrue(Allows(RaidDataSource.GuideInput.Move,u,goal));Assert.IsFalse(Allows(RaidDataSource.GuideInput.Move,u,wrong),"adım "+i+": başka kare");
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Arm,u),"adım "+i+": yürüyüşte yetenek yok");
                        if(other!=null)Assert.IsFalse(Allows(RaidDataSource.GuideInput.Move,other,goal));
                        Assert.AreEqual(new Baskin.Pt(s.X,s.Y),TutorialTargets.For(f.Current,c,B,u).Tile,"adım "+i+": yürünecek kare");
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Exit,u),"adım "+i+": yürüyüşte Çık yok");
                    }
                    else if(s.Kind==TutorialRoom.Step.Exit)
                    {
                        // 22 Aralık 2026: kapıya basan kapıda durur; çıkış kartın Çık satırıdır (raid.ability çapası kartın ilk satırında)
                        Assert.IsTrue(Baskin.CanEnterGate(B,u),"adım "+i+": kişi kapıda");
                        Assert.IsTrue(Allows(RaidDataSource.GuideInput.Exit,u),"adım "+i+": Çık");
                        if(other!=null)Assert.IsFalse(Allows(RaidDataSource.GuideInput.Exit,other),"adım "+i+": başkasının Çık'ı");
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Arm,u),"adım "+i+": çıkışta yetenek yok");
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Move,u,goal),"adım "+i+": çıkışta yürüyüş yok");
                        Assert.AreEqual(TutorialTargets.RaidAbility,TutorialTargets.For(f.Current,c,B,u).Anchor,"adım "+i+": kartın Çık satırı");
                    }
                    else
                    {
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Exit,u),"adım "+i+": yetenekte Çık yok");
                        Assert.IsTrue(Allows(RaidDataSource.GuideInput.Arm,u));Assert.IsTrue(Allows(RaidDataSource.GuideInput.Use,u,goal));
                        Assert.IsFalse(Allows(RaidDataSource.GuideInput.Use,u,wrong),"adım "+i+": başka hedef");Assert.IsFalse(Allows(RaidDataSource.GuideInput.Move,u,goal),"adım "+i+": yetenekte yürüyüş yok");
                        c.RaidArmed=false;Assert.AreEqual(TutorialTargets.RaidAbility,TutorialTargets.For(f.Current,c,B,u).Anchor,"adım "+i+": önce Q");
                        c.RaidArmed=true;Assert.AreEqual(new Baskin.Pt(s.X,s.Y),TutorialTargets.For(f.Current,c,B,u).Tile,"adım "+i+": hedef kare");c.RaidArmed=false;
                    }
                }
                Assert.IsTrue(TutorialRoom.Apply(B,s),"adım "+i);f.Update(c);At(f,"raidScript");
            }
            Assert.AreEqual("won",B.Phase);c.ScriptAt=TutorialRoom.Progress(B);
            Assert.IsNull(PlanningTutorialFlow.ScriptNote(f.Current,c),"senaryo bitti");Assert.IsTrue(Allows(RaidDataSource.GuideInput.Other),"senaryo bitti: serbest");
            c.RaidOver=true;f.Update(c);At(f,"result");
            // Öğretici olmayan baskın: senaryo adımı hemen geçer, notu yok
            var g=new PlanningTutorialFlow(PlanningTutorialFlow.ScriptIndex);var plain=new PlanningTutorialContext{RaidOrdered=true,RaidLoaded=true};
            Assert.IsNull(PlanningTutorialFlow.ScriptNote(g.Current,plain));g.Update(plain);At(g,"raidSelect");
            var unguided=Simulation.NewGame(79,new Balance{shelterEventsEnabled=false});
            StringAssert.Contains("teybe",Body("slip",unguided),"rehbersiz fiş metni değişmez");
        }

        /// <summary>İnceleme (21 Aralık 2026): eğitim odasına giden fiş odada olmayan bölge özelliğini, olayı ve imzayı yazmaz; paftası eğitim
        /// odasının bilinen planıdır. Rehbersiz harekâtın fişi ve paftası değişmez; emirden sonra kanadın gerçek paftası döner.</summary>
        [Test] public void TutorialSlip_ShowsNoRegionRowsAndTheTrainingRoomPlan()
        {
            Loc.SetLanguage(Loc.Turkish);
            var guided=Simulation.NewGame(79,new Balance{shelterEventsEnabled=false,planningBoardEnabled=true,guidedCampaign=1,liberationAlarmPerShift=0,admissionKnockMin=100,admissionKnockMax=100});
            var plain=Simulation.NewGame(79,new Balance{shelterEventsEnabled=false,planningBoardEnabled=true,liberationAlarmPerShift=0,admissionKnockMin=100,admissionKnockMax=100});
            string region=guided.S.Liberation.CurrentRegion;
            var labels=LiberationMapBuilder.Slip(guided,region).Fields.Select(f=>f.Label).ToList();
            foreach(var k in new[]{"BÖLGE","OLAY","İMZA"})CollectionAssert.DoesNotContain(labels,Loc.T(k),k+": eğitim odasında yok");
            CollectionAssert.Contains(labels,Loc.T("TEHDİT"));
            var plainLabels=LiberationMapBuilder.Slip(plain,region).Fields.Select(f=>f.Label).ToList();
            CollectionAssert.Contains(plainLabels,Loc.T("İMZA"),"rehbersiz fiş değişmez");
            var sheet=FacilityPlanBuilder.Build(guided,region).Sheets.Single();
            Assert.IsTrue(sheet.Known,"eğitim odasının planı bilinir");Assert.AreEqual(Loc.T("EĞİTİM ODASI"),sheet.Caption);
            for(int y=0;y<Baskin.N;y++)for(int x=0;x<Baskin.N;x++)
                Assert.AreEqual(TutorialRoom.Rows[y][x]=='#',sheet.Tiles.Single(t=>t.X==x&&t.Y==y).Ground==PlanGround.Wall,"duvar "+x+","+y);
            Assert.IsFalse(FacilityPlanBuilder.Build(plain,region).Sheets.Single().Known,"rehbersiz: PLAN YOK");
            // İnceleme (21 Aralık 2026): bina satırının notu eğitim odasında olayı anlatmaz; başka bölgenin paftası eğitim odası değil
            Assert.AreEqual(Loc.T("Bu baskın eğitim odasında: yerler sabit, bölgenin olayı ve imzası yok."),LiberationMapBuilder.Slip(guided,region).BuildingHoverLine);
            Assert.AreEqual(plain.RegionNote(region),LiberationMapBuilder.Slip(plain,region).BuildingHoverLine,"rehbersiz not değişmez");
            foreach(var other in guided.S.Liberation.Regions.Where(r=>r.Id!=region))
                if(FacilityPlanBuilder.Build(guided,other.Id) is FacilityPlanData d)
                    Assert.IsTrue(d.Sheets.All(t=>t.Caption!=Loc.T("EĞİTİM ODASI")),other.Id+": eğitim odası yalnız cephede");
            Assert.IsTrue(guided.StartLiberationRaid(guided.NextLiberationSector(region).Id).Ok);
            Assert.IsFalse(guided.NextRaidIsTutorial(guided.NextLiberationSector(region)),"emirden sonra sıradaki emir olağan");
        }

        [Test] public void RaidSteps_WalkTheWholeFirstWing()
        {
            Loc.SetLanguage(Loc.Turkish);
            var sim=Simulation.NewGame(79,new Balance{shelterEventsEnabled=false});
            string[] raid={"raidBoard","raidIntent","raidScript","raidSelect","raidMove","raidAbility","raidTurn","raidTarget","raidEscape"};
            int at=PlanningTutorialFlow.IndexOf("order");
            foreach(var id in raid){Assert.AreEqual(++at,PlanningTutorialFlow.IndexOf(id),id+" sırası");Assert.IsNotNull(PlanningTutorialFlow.Steps[at].Done,id+": baskın ilerleyince kendiliğinden geçer");}
            Assert.AreEqual("result",PlanningTutorialFlow.Steps[at+1].Id);
            foreach(var id in new[]{"raidGate","raidPass","raidMiddle"})
            {
                Assert.AreEqual(-1,PlanningTutorialFlow.IndexOf(id),id+": akışta değil (Ek5-S30)");
                Assert.AreEqual(PlanningTutorialFlow.IndexOf("raidTarget"),PlanningTutorialFlow.ResumeIndex(id,0),id+": kayıtlı rehber hedef adımından sürer");
            }
            foreach(var id in new[]{"raidBoard","raidTarget","raidEscape"})
                foreach(var k in new[]{"pafta","yeşil geçit","GEÇ."," GEÇ","İlk odanın"})StringAssert.DoesNotContain(k,Body(id,sim),id+": tek oda");
            StringAssert.Contains("tek odası",Body("raidBoard",sim));
            StringAssert.Contains("Çık satırına",Body("raidEscape",sim),"22 Aralık 2026: kapıya basan durur, Çık satırıyla çıkar");
            // Ek5-Y7a (Ek5-S197 a): dönüş yolu yok; kaçışın başlığı kapının tabelasıyla aynı söz
            Assert.AreEqual("ÇIKIŞ",PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf("raidEscape")].Title);
            StringAssert.Contains("yol çizilir",Body("raidMove",sim));
            // Ek5-E5a: ekip kartları şeridi kalktı; hiçbir adım oyuncuyu alt sıraya yollamaz (iki dilde). Kayıt 28 (21 Aralık 2026): baskındaki
            // tuş göstergeleri kalktı; seçim adımı tuş adı söylemez, taşa tıklamayı ve taşın harfini (adın baş harfi) anlatır
            foreach(var k in new[]{"Tab","1–3"})StringAssert.DoesNotContain(k,Body("raidSelect",sim));
            foreach(var k in new[]{"taşına tıklayarak","baş harfi"})StringAssert.Contains(k,Body("raidSelect",sim));
            foreach(var s in PlanningTutorialFlow.Steps)StringAssert.DoesNotContain("alt sıra",Body(s.Id,sim).ToLowerInvariant(),s.Id);
            UseEnglish();
            try
            {
                foreach(var k in new[]{"Tab","1–3"})StringAssert.DoesNotContain(k,Body("raidSelect",sim));
                foreach(var s in PlanningTutorialFlow.Steps)StringAssert.DoesNotContain("bottom row",Body(s.Id,sim).ToLowerInvariant(),s.Id);
            }
            finally{Loc.SetLanguage(Loc.Turkish);}
            StringAssert.Contains("kasa",Body("raidTarget",sim));
            StringAssert.Contains("giriş geçidi",Body("raidEscape",sim));
            StringAssert.Contains("01",Body("slip",sim));
            Assert.AreEqual(PlanningTutorialFlow.GoalIndex,PlanningTutorialFlow.IndexOf("goal"));
            Assert.IsTrue(new Balance().infiltratorFieldEnabled,"saha alt bayrağı varsayılan açık");
            StringAssert.Contains("EMP",Note("firstExposure",Simulation.NewGame(79,new Balance())));
            Assert.AreEqual("HEDEF: KASAYI AÇ",Step("raidTarget").Title);
        }
        // ---------------------------------------------------------------- tesis rehberi (aşama 17): taban dersleri, koşullu notlar, alt bayraklar

        const string TablePath="Assets/Corrigible/Resources/Localization/strings.txt";
        static PlanningTutorialStep Step(string id)=>PlanningTutorialFlow.Steps[PlanningTutorialFlow.IndexOf(id)];
        static string Body(string id,Simulation sim)=>PlanningTutorialFlow.BodyText(Step(id),sim);
        static Simulation Facility(System.Action<Balance> tune=null)
        {
            var b=new Balance{shelterEventsEnabled=false};tune?.Invoke(b);return Simulation.NewGame(79,b);
        }
        /// <summary>Aynı oyunun alt bayraksız (taban) metni: adımın tablodaki gövdesi, yer tutucuları <see cref="PlanningTutorialFlow.BodyText"/>'in
        /// varsayılan koluyla aynı değerlerle dolu (tesis notu, unvan, kuşatma ve saha şüphesi yok).</summary>
        static string BaseBody(string id,Simulation sim)
        {
            var s=Step(id);
            switch(id)
            {
                case "goal":return Loc.F(s.Body,PlanningTutorialFlow.GoalLine(sim));
                default:return Loc.T(s.Body);
            }
        }
        static void UseEnglish()
        {
            Loc.ParseTable(System.IO.File.ReadAllText(TablePath)).TryGetValue(Loc.English,out var en);Loc.SetLanguage(Loc.English,en);
        }
        /// <summary>Yürürlükte bir önlem (itme sınıfı 1. kademe): öğrenme bölge tamamlanınca olur, ilk baskında hiç yoktur.</summary>
        static void ForceCountermeasure(Simulation sim)
        {
            sim.Facility.Counter.Clear();foreach(var _ in FacilityCounters.Classes)sim.Facility.Counter.Add(0);
            sim.Facility.Counter[0]=1;
        }

        /// <summary>
        /// Tesis notları taban metnin tesiste de geçerli derslerini silmez: tur başına bir hareket ve bir yetenek,
        /// EMP kiti ve Kanca yetenekleri ve önizleme (kayıt 28: roller ve tuş adları kalktı), kalıcı ölüm, kaybetme koşulları, izler ve kurtuluş yolları; tesise özgü ders eklenir.
        /// </summary>
        [Test] public void FacilityNotes_KeepTheBaseLessons()
        {
            Loc.SetLanguage(Loc.Turkish);
            var sim=Facility(b=>b.infiltratorFieldEnabled=true);
            string move=Body("raidMove",sim);
            StringAssert.StartsWith(BaseBody("raidMove",sim),move);
            foreach(var k in new[]{"bir hareket ve bir yetenek","kapıya sürüklesin","düşeni"})StringAssert.Contains(k,move,"raidMove");
            foreach(var k in new[]{"Z son hamleyi","E ile"})StringAssert.DoesNotContain(k,move,"kayıt 28: baskının metinleri tuş adı söylemez");
            // Ek 5 (Ek5-A7a düzeltme, Ek5-S7 c): tek oda; GEÇ yok, düşeni ekip dönüşte toplamaz (kapı kaçışta açılır, kapıya varan gövde çıkar)
            StringAssert.Contains("kaçışta",move,"raidMove");
            var down=Loc.T(PlanningTutorialFlow.FirstNotes.First(n=>n.Id=="firstDown").Body);
            foreach(var k in new[]{"GEÇ","dönüşte","geçerken"}){StringAssert.DoesNotContain(k,move,"raidMove");StringAssert.DoesNotContain(k,down,"firstDown");}
            foreach(var k in new[]{"Sürükle satırıyla","kaçışta","Çık deyince","onunla çıkar","yerde kalır"})StringAssert.Contains(k,down,"firstDown");
            StringAssert.DoesNotContain("yaralı",move,"tahtanın terimi düşen");
            string ability=Body("raidAbility",sim);
            StringAssert.StartsWith(BaseBody("raidAbility",sim),ability);
            foreach(var k in new[]{"EMP kiti iter","Kanca çeker","Yetenek satırına","önizleme","Levye","sabote","vurup iter"})StringAssert.Contains(k,ability,"raidAbility");
            foreach(var k in new[]{"Q'ya","Analist","Teknisyen"})StringAssert.DoesNotContain(k,ability,"kayıt 28: roller ve tuş adları kalktı");StringAssert.DoesNotContain("tur sayacı",ability,"kayıt 27: tur sınırı yok");
            string goal=Body("goal",sim);
            foreach(var k in new[]{"son şalter açılır","GÜVEN 0","İFŞA eşikte","açlıkla","ALARM eşikte YZ bir kanadı kuşatır","SAVUN","BIRAK"})StringAssert.Contains(k,goal,"goal");
            StringAssert.DoesNotContain("bir sektörü geri alır",goal,"savunma açıkken eşik anlık karşı saldırı değil, kuşatmadır");
            StringAssert.EndsWith(PlanningTutorialFlow.GoalLine(sim),goal);
            string exposure=Note("firstExposure",sim);
            foreach(var k in new[]{"Bir iz şüphedir, iki iz güçlü kanıttır","İfşa "+sim.B.exposureThreshold+" olunca","KONUM ÇÖZÜLDÜ","sorgu ya da son baskın yetişmezse sığınak düşer.","köpeğin hırlaması"})
                StringAssert.Contains(k,exposure,"exposure");
            StringAssert.DoesNotContain("son şalter",exposure,"exposure: şalter konumdan kaçış değil");
            StringAssert.StartsWith("Bütün sektörleri al: son şalter açılır, finali o başlatır.",goal,"goal");
            string go=Body("go",sim);
            foreach(var k in new[]{"rehber mührü kalkar","tarif defterini","tesis hamleleri ve taşınan ekipman sol alttaki kartın satırlarındadır","SONRAKİ"})StringAssert.Contains(k,go,"go");
            foreach(var k in new[]{"Yeni tarifi","Sonraki baskında"})StringAssert.DoesNotContain(k,go,"go: gerçekleşmemiş olabilecek durum ya da E'nin ertelenmesi");
            // Ek 5 (Ek5-B6b düzeltme, Ek5-S95): odanın şartı ve bölge olayı KURALLAR kartında yazmaz, karenin üzerine gelme kartında yazar
            StringAssert.Contains("makine niyetlerini KURALLAR kartı, odanın şartını işaretli karenin üstüne gelince çıkan kart",go,"go");
            string hazard=PlanningTutorialFlow.FirstNotes.First(n=>n.Id=="firstHazard").Body;
            StringAssert.DoesNotContain("KURALLAR",hazard,"firstHazard");StringAssert.Contains("üstüne gel: çıkan kart",hazard,"firstHazard");
            StringAssert.Contains("unvan",Body("report",sim));
            StringAssert.Contains("kazançları",Body("report",sim),"report: tabanın kazanç dersi");
        }

        /// <summary>
        /// İlk kanadın gerçek hâli: yeni oyunda sıradaki kanadın tek odası (saldırı odası) bilinmez ve tek paftası "PLAN YOK" damgalıdır;
        /// fiş adımı bunu (tek pafta; "üç paftası" geçmez) ve panodan haritaya geçişi söyler, görünmeyen bina planını ya da donanımı
        /// incelemeyi söylemez. Ek 5 (Ek5-A3b düzeltmesi, Ek5-A7a): kanat tek paftadır (Ek5-S54 varsayılanı).
        /// </summary>
        [Test] public void FacilitySlip_MatchesTheUnknownFirstWing()
        {
            Loc.SetLanguage(Loc.Turkish);
            var sim=Facility();
            var region=sim.S.Liberation.CurrentRegion;
            var plan=FacilityPlanBuilder.Build(sim,region);
            Assert.IsNotNull(plan);Assert.AreEqual(1,plan.Wing,"ilk kanat");
            Assert.AreEqual(1,plan.Sheets.Count,"kanadın tek paftası: saldırı odası");
            Assert.AreEqual(RoomType.Target,sim.FacilityPlan.Room(plan.Sheets[0].RoomId).Type,"saldırı odasının paftası");
            string slip=Body("slip",sim);
            StringAssert.DoesNotContain("üç paftası",slip);
            StringAssert.Contains("tek paftası",slip);
            foreach(var sheet in plan.Sheets){Assert.IsFalse(sheet.Known,sheet.RoomId+" bilinmemeli");StringAssert.Contains(sheet.Stamp,slip);}
            StringAssert.Contains(Loc.T("MASAYA DÖN"),Body("back",sim),"panodan çıkış ayrı adım");
            StringAssert.Contains("01 kanadı",slip);
            foreach(var k in new[]{"donanım","karargâh","Bina planında"})StringAssert.DoesNotContain(k,slip);
        }

        /// <summary>
        /// Henüz anlamı olmayan bilgi koşula bağlı: ilk baskın ikmal kanadıdır, sunucu ödülü çıkamaz (result taban metindir); önlem notu
        /// yalnız yürürlükte önlem varken ve önlem defteri açıkken çıkar.
        /// </summary>
        [Test] public void FacilityNotes_OnlyWhenTheyMeanSomething()
        {
            Loc.SetLanguage(Loc.Turkish);
            var sim=Facility();
            var first=sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(sim.FacilityPlan.Wing(first.Id).All(r=>r.Mission=="loot"),"ilk baskın ikmal kanadına gider");
            Assert.AreEqual("",sim.Facility.PendingReward);
            Assert.AreEqual(BaseBody("result",sim),Body("result",sim),"result: ilk baskında ödül yok");
            StringAssert.Contains("ölen kişi geri gelmez",Body("result",sim));
            Assert.AreEqual(0,sim.Countermeasures.Count,"yeni oyunda önlem yok");
            Assert.AreEqual(BaseBody("raidTurn",sim),Body("raidTurn",sim),"raidTurn: önlem yokken taban metin");
            ForceCountermeasure(sim);
            Assert.AreEqual(1,sim.Countermeasures.Count);
            string turn=Body("raidTurn",sim);
            StringAssert.StartsWith(BaseBody("raidTurn",sim),turn);
            StringAssert.Contains("önlem",turn);
            var off=Facility(b=>b.facilityCountermeasures=false);ForceCountermeasure(off);
            Assert.AreEqual(BaseBody("raidTurn",off),Body("raidTurn",off),"önlem defteri kapalı: taban metin");
        }

        /// <summary>Alt bayrağı kapalı adım taban metne döner; açıkken tesis metnidir (unvan, kuşatma, saha şüphesi).</summary>
        [Test] public void FacilitySubFlagsOff_ReturnToTheBaseText()
        {
            Loc.SetLanguage(Loc.Turkish);
            var on=Facility(b=>b.infiltratorFieldEnabled=true);
            var off=Facility(b=>{b.facilityTitlesEnabled=false;b.facilityDefenseEnabled=false;b.infiltratorFieldEnabled=false;});
            foreach(var (id,key) in new[]{("report","unvan"),("goal","kuşatır")})
            {
                Assert.AreNotEqual(BaseBody(id,on),Body(id,on),id+": alt bayrak açık");StringAssert.Contains(key,Body(id,on),id);
                Assert.AreEqual(BaseBody(id,off),Body(id,off),id+": alt bayrak kapalı");StringAssert.DoesNotContain(key,Body(id,off),id);
            }
            // Ö7: İFŞA İLK KEZ notu; saha şüphesi yalnız alt bayrak açıkken
            StringAssert.Contains("köpeğin",Note("firstExposure",on));StringAssert.DoesNotContain("köpeğin",Note("firstExposure",off));
            StringAssert.Contains("tecrit her zaman bulgu vermez",Note("firstExposure",off));
        }

        /// <summary>
        /// Rehberin andığı düğme ve damgalar oyundaki etiketlerle birebir (iki dilde): etiketin kendi çevirisi metnin içinde geçer;
        /// tipografik kesme yok.
        /// </summary>
        [Test] public void FacilityTexts_NameTheRealLabels_InBothLanguages()
        {
            var sim=Facility(b=>b.infiltratorFieldEnabled=true);ForceCountermeasure(sim);
            // Ek 5 (Ek5-A7a düzeltme, Ek5-S7 c): raidMove notu GEÇ'i anmaz (saldırıda GEÇ düğmesi yok); ("raidMove","GEÇ") çıktı
            var labels=new[]{("back","MASAYA DÖN"),("slip","PLAN YOK"),("order","BASKIN EMRİ VER"),("order","BASKINA ÇIK"),
                ("raidTurn","EMRİ İLET"),("report","EVRAK"),("goal","SAVUN"),("goal","BIRAK"),("go","KURALLAR"),("go","SONRAKİ")};
            try
            {
                foreach(bool english in new[]{false,true})
                {
                    if(english)UseEnglish();else Loc.SetLanguage(Loc.Turkish);
                    foreach(var (id,label) in labels)StringAssert.Contains(Loc.T(label),Body(id,sim),(english?"EN ":"TR ")+id+" · "+label);
                    StringAssert.Contains(Loc.T("KONUM ÇÖZÜLDÜ"),Note("firstExposure",sim),(english?"EN ":"TR ")+"firstExposure");
                    foreach(var s in PlanningTutorialFlow.Steps)StringAssert.DoesNotContain("’",PlanningTutorialFlow.BodyText(s,sim),s.Id);
                }
                StringAssert.DoesNotContain("position",Note("firstExposure",sim),"oyunun terimi location");
                StringAssert.DoesNotContain("headquarters",Body("slip",sim));
            }
            finally{Loc.SetLanguage(Loc.Turkish);}
        }
        [Test] public void OldAdmissionPath_LeftNoGuideText()
        {
            foreach(var s in PlanningTutorialFlow.Steps)
                foreach(var word in new[]{"büyüteç","talimat","gözetmen","interkom","gözetleme","KISITLI","YARDIM"})
                    Assert.IsFalse(s.Body.Contains(word)||s.Title.Contains(word),s.Id+": eski kabul yolunun sözcüğü: "+word);
        }
    }
}
