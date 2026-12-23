using System;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Corrigible.Desk.Tests
{
    /// <summary>R1–R4: model bağlantıları, zımba sırası ve baskı dokularının gerçekten kullanılan UV'leri.</summary>
    public sealed class Rev3Stage8EntranceTests
    {
        static SerializedProperty P(Object o,string f)=>new SerializedObject(o).FindProperty(f);
        static T R<T>(Object o,string f)where T:Object=>(T)P(o,f).objectReferenceValue;
        const string DeskScene="Assets/Corrigible/Desk/Scenes/DeskGame.unity",EntranceScene="Assets/Corrigible/Desk/Scenes/Giris.unity";
        static T[] All<T>(UnityEngine.SceneManagement.Scene s)where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
        static void Same(Vector3 a,Vector3 b,string m)=>Assert.Less(Vector3.Distance(a,b),1e-5f,m);
        static void Same(Quaternion a,Quaternion b,string m)=>Assert.Less(Quaternion.Angle(a,b),.01f,m);
        /// <summary>
        /// Sahnedeki gerçek dolaplar (model entegrasyonu: oda ve menü aynı SM_PowerBox1 kutusu, kapak −160°). Plaka yazıları gerilmesiz ve kenar
        /// vidalarının arasında (DİL · LANGUAGE plakası 1,4 × 1,4 ölçeklenmişti, yazı yatayda 1,4× gerilip vidaların üstüne biniyordu). Punto iki
        /// sınırla: tasarım biriminde büyük harf ≥ 6,7 mm (yuva) ve dünya ölçeğiyle, dolabın kamera çapasından (K9 / M1, dikey FOV, 1080 satır)
        /// ekranda em ≥ <c>cabinet.plates.minPxAtK9</c> (punto taramasının ölçüsü, <c>SiginakTextScan.MeasureWorld</c>). İç düzen 0,70 ölçekli:
        /// yalnız ilk sınır buna bakmaz, ikincisi küçülen yazıyı ve yaklaşan çapayı birlikte ölçer.
        /// <para>Ek 4 · E1 (3c): menüde dolap GLB'lerle kuruldu. Kapak sol menteşeli, +118° (K3, K51); panel dolgu ışığı yok; sürgüler ±0,065 m
        /// (K48), SES ve DİL ±45° (K47); kapalı ↔ açık model takası iç kökte. Menüdeki eski CabPlate'ler kapalı; 4. adımdan beri etiketler
        /// GLB etiket yüzlerinin üstünde ayrı TMP'ler (<c>Interior/Etiketler</c>): aynı iki sınır ve vida sınırının yerine glifler GLB yüzünün
        /// içinde (<see cref="Ek4MenuLabels"/>; oda dalı aynı).</para>
        /// </summary>
        [TestCase(DeskScene,-118)] [TestCase(EntranceScene,118)]
        public void Cabinet_UsesTheModelPivotsAndReadablePlates(string path,float angle)
        {
            var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);Camera k9=null;
            try
            {
                var c=All<SettingsCabinet>(scene).Single();var root=c.gameObject;
                var theme=SiginakTheme.Active;Assert.IsNotNull(theme,"SiginakTheme");float minPx=theme.NumberOf("menu.rev6.cabinet.labelMinPx",-1);Assert.AreEqual(16,minPx,"Rev6 M1: etiketler en az 16 px");
                k9=new GameObject("K9 ölçü"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Camera>();k9.enabled=false;k9.targetTexture=new RenderTexture(1920,1080,0){hideFlags=HideFlags.HideAndDontSave};
                // Menüde dolap M1 pozundan (EntranceController.cabinetPose), odada K9 çapasından okunur
                var ctrl=All<EntranceController>(scene).SingleOrDefault();var pose=ctrl!=null?P(ctrl,"cabinetPose"):null;
                Transform anchor=pose!=null?(Transform)pose.FindPropertyRelative("anchor").objectReferenceValue:c.CameraAnchor;
                k9.fieldOfView=pose!=null?pose.FindPropertyRelative("fieldOfView").floatValue:c.CameraFieldOfView;k9.nearClipPlane=.03f;k9.transform.SetPositionAndRotation(anchor.position,anchor.rotation);
                Assert.AreEqual(angle,P(c,"leafOpenDeg").floatValue);Assert.IsNotNull(R<PartDriver>(c,"bulbPart"));
                // E1 8a: menünün kapak açısı tokenda (menu.rev6.cabinet.leafDeg; cabinet.menu.leafOpenDeg belge tokenı, K51)
                if(path==EntranceScene){Assert.AreEqual(theme.NumberOf("menu.rev6.cabinet.leafDeg",-1),angle,"menu.rev6.cabinet.leafDeg");Assert.AreEqual(theme.NumberOf("cabinet.menu.leafOpenDeg",-1),angle,"cabinet.menu.leafOpenDeg (K51)");}
                // Panel dolgusu iki dolapta da yok (tasarımda yok; alanı Ek 4 · E6'da silindi). K9 kapağının mandalı açıkken de tasarımdaki duruşunda:
                // çeyrek tur 0° (rk9 K9 karesi; menüde mandal bağı yok)
                if(path==DeskScene)Assert.AreEqual(0f,P(c,"latchOpenDeg").floatValue,"Ek 4 · E4: K9'da mandal dönmez (tasarımın açık kapak karesi)");
                foreach(var f in root.GetComponentsInChildren<CabinetFader>(true))foreach(string key in new[]{"handlePart","needlePart","lampPart"})Assert.IsNotNull(R<PartDriver>(f,key),f.name+key);
                var interior=R<GameObject>(c,"interior");
                if(path==EntranceScene)Ek4MenuCabinet(c,interior);
                interior.SetActive(true);
                foreach(var model in root.GetComponentsInChildren<Rev3Model>(true).Where(m=>m.ModelName=="CabPlate"&&m.gameObject.activeInHierarchy))foreach(var slot in model.Slots)
                {
                    Assert.IsFalse(slot.Text.enableAutoSizing);Assert.GreaterOrEqual(slot.Text.fontSize*0.1f*slot.Text.font.faceInfo.capLine/slot.Text.font.faceInfo.pointSize,.0067f);
                    var t=slot.Text.transform;Assert.AreEqual(1,t.lossyScale.x/t.lossyScale.y,.01f,slot.Text.text+" yatayda gerilmiş");
                    var (px,_)=SiginakTextScan.MeasureWorld(slot.Text,new[]{("K9",k9)},false,false);Assert.GreaterOrEqual(px,minPx,slot.Text.text+" çapadan ekranda (px)");
                    // Glif sınırı ile kenar vidalarının iç kenarı (CabPlate'in 2. alt mesh'i vidalar: genişlikten iki vida çapı düşülür), Body yerelinde
                    var body=model.transform.Find("Body");var mesh=body.GetComponent<MeshFilter>().sharedMesh;var screws=mesh.GetTriangles(1).Select(i=>mesh.vertices[i]).ToArray();
                    float d=screws.Max(v=>v.y)-screws.Min(v=>v.y),inner0=screws.Min(v=>v.x)+d,inner1=screws.Max(v=>v.x)-d;
                    slot.Text.ForceMeshUpdate(true,true);var info=slot.Text.textInfo;Assert.Greater(info.characterCount,0,slot.Text.text);
                    for(int i=0;i<info.characterCount;i++){var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                        float x0=body.InverseTransformPoint(t.TransformPoint(ch.bottomLeft)).x,x1=body.InverseTransformPoint(t.TransformPoint(ch.topRight)).x;
                        Assert.GreaterOrEqual(Mathf.Min(x0,x1),inner0,slot.Text.text+" sol vidanın üstünde");Assert.LessOrEqual(Mathf.Max(x0,x1),inner1,slot.Text.text+" sağ vidanın üstünde");}
                }
                if(path==EntranceScene)Ek4MenuLabels(interior,k9,minPx);
                Assert.AreEqual(path==EntranceScene,R<ShiftSwitch>(c,"exit")==null);
                if(path==EntranceScene)Assert.IsFalse(root.GetComponentsInChildren<Rev3Model>(true).Any(m=>m.gameObject.activeInHierarchy&&m.transform.parent!=null&&m.transform.parent.name!="Exit lever"),"Ek 4: menü dolabında eski Rev3 modelleri kapalı");
            }
            finally
            {
                if(k9!=null){var rt=k9.targetTexture;k9.targetTexture=null;if(rt!=null){rt.Release();Object.DestroyImmediate(rt);}Object.DestroyImmediate(k9.gameObject);}
                EditorSceneManager.CloseScene(scene,true);
            }
        }
        /// <summary>
        /// Ek 4 · E1 (3c) menü dolabının yapısı (Giris dünyası, m): kapak pivotu ve hedefi, kapalı hedef kapalı GLB'nin kutusunda, kalkış yok, iç kökte
        /// kapalı model takası, kabin lambası kendi token anahtarıyla, sürgü/ibre/lamba parçaları, SES ve DİL düğmeleri, 140 mm DİL levhası (ses çapası SettingsCabinetTests.EntranceScene_IsWired_AndOpensFirst'te).
        /// </summary>
        static void Ek4MenuCabinet(SettingsCabinet c,GameObject interior)
        {
            const float mm=.0005f;
            var hinge=R<Transform>(c,"leafHinge");Assert.AreEqual("Pivot_kapak",hinge.name);Assert.AreSame(interior.transform,hinge.parent);
            Assert.Less(Vector3.Distance(new Vector3(2.422f,1.490f,.350f),hinge.position),mm,"kapak menteşesi solda (K3)");Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,hinge.localRotation),.01f);
            Assert.IsNull(R<Transform>(c,"latch"),"tasarımda mandal yok");
            var leaf=R<DeskTarget>(c,"leafTarget");Assert.AreSame(hinge,leaf.transform.parent);var lb=(BoxCollider)leaf.GetComponent<Collider>();
            Assert.Less(Vector3.Distance(new Vector3(2.412f,1.490f,.620f),leaf.transform.TransformPoint(lb.center)),.001f,"kapak hedefi kapak levhasında");
            var box=(BoxCollider)c.GetComponent<Collider>();Assert.Less(Vector3.Distance(new Vector3(2.331f,1.490f,.617f),c.transform.TransformPoint(box.center)),.002f,"kapalı hedef kapalı GLB'nin kutusu");
            Assert.AreEqual(.553f,box.size.x,.002f);Assert.AreEqual(.741f,box.size.y,.002f);Assert.AreEqual(.262f,box.size.z,.002f);
            Assert.IsNull(R<Transform>(c.GetComponent<DeskTarget>(),"lift"),"K49: dolap üzerine gelince kalkmaz");
            var swap=interior.GetComponent<CabinetClosedModel>();Assert.IsNotNull(swap,"V6 takası");Assert.AreEqual("Dolap · kapalı",swap.ClosedModel.name);Assert.IsFalse(swap.ClosedModel.transform.IsChildOf(interior.transform));
            var bulb=R<Light>(c,"bulb");Assert.AreSame(interior.transform,bulb.transform.parent);Assert.AreEqual(LightType.Spot,bulb.type);
            Assert.Less(Vector3.Distance(new Vector3(2.360f,1.820f,.620f),bulb.transform.position),mm);Assert.Less(Vector3.Angle(new Vector3(-.14f,-.58f,0),bulb.transform.forward),.1f);
            Assert.AreEqual("menu.rev6.lights.cabinetLamp",P(c,"bulbIntensityKey").stringValue,"K24");Assert.AreEqual(.1337f,SiginakTheme.Active.NumberOf("menu.rev6.lights.cabinetLamp",-1),1e-4f);
            Assert.AreEqual("Node-21",R<Renderer>(c,"bulbGlass").name);Assert.AreEqual(2,R<PartDriver>(c,"bulbPart").SwapCount);
            var faders=c.GetComponentsInChildren<CabinetFader>(true);Assert.AreEqual(4,faders.Length);float[] slotZ={.463f,.575f,.687f,.799f};
            // E1 8a: sürgü yolu ve döner düğme açısı tokenda (menu.rev6.cabinet.faderTravelM, knobDeg)
            float travel=SiginakTheme.Active.NumberOf("menu.rev6.cabinet.faderTravelM",-1),knobDeg=SiginakTheme.Active.NumberOf("menu.rev6.cabinet.knobDeg",-1);Assert.Greater(travel,0);Assert.Greater(knobDeg,0);
            for(int i=0;i<4;i++)
            {
                var f=(CabinetFader)P(c,"channels").GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.Less(Vector3.Distance(new Vector3(2.2338f,1.492f,slotZ[i]),f.transform.position),mm,f.name+" yarık ekseni");Assert.Less((f.transform.lossyScale-Vector3.one).magnitude,1e-4f,f.name+" ölçek 1");
                Assert.AreEqual(-travel,P(f,"travelMin").floatValue,1e-5f);Assert.AreEqual(travel,P(f,"travelMax").floatValue,1e-5f);
                var h=R<PartDriver>(f,"handlePart");Assert.AreEqual(PartKind.Slide,h.Kind);Assert.AreEqual(PartAxis.Y,h.Axis);Assert.AreSame(f.transform,h.transform.parent);
                var n=R<PartDriver>(f,"needlePart");Assert.AreEqual(PartAxis.Z,n.Axis);Assert.AreEqual(50,P(f,"needleMinDeg").floatValue);Assert.AreEqual(-50,P(f,"needleMaxDeg").floatValue);
                Assert.IsTrue(R<PartDriver>(f,"lampPart").name.StartsWith("Node-"),f.name+" lambası GLB düğümü");Assert.AreEqual(5,h.GetComponentsInChildren<MeshRenderer>(true).Length,f.name+" kol kopyaları");
            }
            var s=R<CabinetToggle>(c,"sound");Assert.AreEqual(-knobDeg,P(s,"onDeg").floatValue);Assert.AreEqual(knobDeg,P(s,"offDeg").floatValue);
            Assert.Less(Vector3.Distance(new Vector3(2.252f,1.2867f,.455f),R<PartDriver>(s,"handlePart").transform.position),mm,"SES ekseni");
            var l=R<CabinetSelector>(c,"language");var ang=P(l,"angles");Assert.AreEqual(2,ang.arraySize);Assert.AreEqual(knobDeg,ang.GetArrayElementAtIndex(0).floatValue);Assert.AreEqual(-knobDeg,ang.GetArrayElementAtIndex(1).floatValue);
            Assert.Less(Vector3.Distance(new Vector3(2.252f,1.2867f,.628f),R<PartDriver>(l,"knobPart").transform.position),mm,"DİL ekseni");
            var plate=interior.transform.Find("GLB_kok_govde/ayarlar_dolabi_govde/Node-105").GetComponent<MeshRenderer>();Assert.AreEqual(.140f,plate.bounds.size.z,.001f,"K6: DİL levhası 140 mm");
            Assert.IsFalse(c.transform.Find("Interior/Exit lever").gameObject.activeSelf);
        }
        /// <summary>
        /// Ek 4 · E1 (4. adım) menü dolabının etiketleri (Giris dünyası): on yazı <c>Interior/Etiketler</c> altında, otomatik boyut kapalı, lossy 1
        /// ve gerilmemiş; tasarım biriminde büyük harf ≥ 6,7 mm; M1 çapasından ekranda em ≥ <c>menu.rev6.cabinet.labelMinPx</c> (KAPALI, TÜRKÇE,
        /// ENGLISH, YALNIZ OYUNDA eşikte tasarlandı, K6–K8: kayan nokta payı 0,01 px); her glif kendi GLB etiket yüzünün sınırında (kanal
        /// etiketleri Node-38/57/76/95, SES Node-120, YALNIZ OYUNDA Node-124, KAPALI/AÇIK SES levhası Node-98, TÜRKÇE/ENGLISH 140 mm DİL levhası Node-105).
        /// </summary>
        static void Ek4MenuLabels(GameObject interior,Camera m1,float minPx)
        {
            var labels=interior.transform.Find("Etiketler");Assert.IsNotNull(labels,"Interior/Etiketler");
            var body=interior.transform.Find("GLB_kok_govde/ayarlar_dolabi_govde");
            var faces=new (string text,int node)[]{("GENEL",38),("MÜZİK",57),("ORTAM",76),("EFEKT",95),("SES",120),("YALNIZ OYUNDA",124),("KAPALI",98),("AÇIK",98),("TÜRKÇE",105),("ENGLISH",105)};
            Assert.AreEqual(faces.Length,labels.GetComponentsInChildren<TMPro.TextMeshPro>(true).Length,"on etiket");
            foreach(var (text,node) in faces)
            {
                var t=labels.Find("TXT_"+text).GetComponent<TMPro.TextMeshPro>();Assert.AreEqual(text,t.text);
                Assert.IsFalse(t.enableAutoSizing,text);Assert.AreEqual(1,t.transform.lossyScale.x,1e-4f,text+" lossy 1");Assert.AreEqual(1,t.transform.lossyScale.x/t.transform.lossyScale.y,.001f,text+" yatayda gerilmiş");
                Assert.GreaterOrEqual(t.fontSize*0.1f*t.font.faceInfo.capLine/t.font.faceInfo.pointSize,.0067f,text+" büyük harf");
                var (px,_)=SiginakTextScan.MeasureWorld(t,new[]{("M1",m1)},false,false);Assert.GreaterOrEqual(px,minPx-.01f,text+" M1 çapasından ekranda (px)");
                var b=body.Find("Node-"+node).GetComponent<MeshRenderer>().bounds;
                t.ForceMeshUpdate(true,true);var info=t.textInfo;Assert.Greater(info.characterCount,0,text);
                for(int i=0;i<info.characterCount;i++)
                {
                    var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                    foreach(var v in new[]{ch.bottomLeft,ch.topRight})
                    {
                        var w=t.transform.TransformPoint(v);
                        Assert.GreaterOrEqual(w.z,b.min.z,text+" sol ucu Node-"+node+" yüzünde");Assert.LessOrEqual(w.z,b.max.z,text+" sağ ucu Node-"+node+" yüzünde");
                        Assert.GreaterOrEqual(w.y,b.min.y,text+" alt ucu Node-"+node+" yüzünde");Assert.LessOrEqual(w.y,b.max.y,text+" üst ucu Node-"+node+" yüzünde");
                    }
                }
            }
        }
        /// <summary>
        /// Ek 4 · E1 (3d, 3e): menünün görünen modelleri GLB setidir. Kapı, zil ve interkom yok; eski gövdeler (SM_PowerBox3, kol, dil,
        /// DİKKAT plakası, kafes ve cam, beton duvar, buat, borular, levha gövdeleri) görünmez: etkin ve yazı olmayan her renderer GLB
        /// ağı ya da E1'in yerleşik dörtgeni/kutusudur (kart yüzü, kepenk, dB ibresi; dolabın iç kökü de açılarak sayılır). On üç duruk GLB
        /// <c>Menu wall/GLB_kok</c> (yerel 0, Y180, ölçek 1) altında, yerel 0'da varyant örneği. Hareketli parça pivotları Menu wall'un doğrudan
        /// çocuğu, ölçek 1, birim (ÇIKIŞ kolu dinlenmede leverUpDeg; altındaki telafi düğümüyle birleşimi birim); ayrı GLB'li kol ve dil
        /// örnekleri dinlenmede GLB_kok'un dünya pozunda. Dolap kökü ve iç kökü birim. Dört levha çevrilir; 4. adımdan beri otomatik boyut
        /// kapalı, ana ve alt satırın mürekkebi Türkçede de İngilizcede de punto değişmeden tasarımın sığma genişliğinde (<c>menu.rev6.plates.fitMm</c>
        /// 454 / 459 mm; en uzunu "pull the main switch" 453 mm). Başlık ve altyazı duvarda.
        /// </summary>
        [Test]
        public void Menu_Ek4GlbSet_ReplacesOldModels()
        {
            var menu=EditorSceneManager.OpenScene(EntranceScene,OpenSceneMode.Additive);
            try
            {
                Assert.IsEmpty(All<DoorProp>(menu),"kapı yok");
                Assert.IsFalse(All<MeshFilter>(menu).Any(f=>f.sharedMesh&&(f.sharedMesh.name.StartsWith("Door")||f.sharedMesh.name.Contains("Intercom"))),"kapı, zil ve interkom modelleri yok");
                var ctrl=All<EntranceController>(menu).Single();var sw=R<ShiftSwitch>(ctrl,"mainSwitch");var cab=All<SettingsCabinet>(menu).Single();
                var wall=menu.GetRootGameObjects().Single(g=>g.name=="Entrance").transform.Find("Menu wall");
                // Duruk GLB'ler
                var glb=wall.Find("GLB_kok");Assert.IsNotNull(glb);Same(Vector3.zero,glb.localPosition,"GLB_kok yerel 0");Assert.Less(Quaternion.Angle(Quaternion.Euler(0,180,0),glb.localRotation),.001f,"GLB_kok Y180");Same(Vector3.one,glb.localScale,"GLB_kok ölçek 1");
                foreach(string n in new[]{"duvar","puantaj_saati","kart_rafi_V014","kart_rafi_V001","buat","boru_kablo","lamba_sol","lamba_sag","levha_DEVAM","levha_YENI_HAREKAT","levha_AYARLAR","levha_CIKIS","cikis_govde"})
                {
                    var t=glb.Find(n);Assert.IsNotNull(t,n);Assert.IsTrue(t.gameObject.activeInHierarchy,n+" etkin");
                    Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Menu/"+n+".prefab",AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)),n+" varyant örneği");
                    Same(Vector3.zero,t.localPosition,n);Same(Quaternion.identity,t.localRotation,n);Same(Vector3.one,t.localScale,n);
                }
                // Eski gövdeler görünmez: etkin, yazı olmayan her renderer GLB ağı ya da E1'in yerleşik parçası (dolabın iç kökü açık sayılır)
                var interior=R<GameObject>(cab,"interior");interior.SetActive(true);
                string[] builtIn={"Quad","Cube"};
                var visible=menu.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(false)).Where(r=>r.enabled&&r.GetComponent<TMPro.TMP_Text>()==null).ToArray();
                Assert.Greater(visible.Length,250,"GLB seti görünür");
                foreach(var r in visible)
                {
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;var path=AssetDatabase.GetAssetPath(mesh);
                    Assert.IsTrue(path.StartsWith("Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu/Glb/")||builtIn.Contains(mesh.name)&&path.StartsWith("Library/"),r.name+": "+mesh.name+" ("+path+") eski model görünüyor");
                }
                string[] old={"PowerBox3Body_SM","MenuExitLever_SM","MenuExitLatch_SM","MenuCaution_SM","MenuPlate_SM","KnockLightCage_SM","KnockLightGlass_SM","MenuWall_SM","MenuJunction_SM","MenuPipes_SM","MenuTransferPipe_SM"};
                Assert.IsFalse(visible.Any(r=>old.Contains(r.GetComponent<MeshFilter>().sharedMesh.name)),"eski gövde mesh'leri görünmez");
                foreach(string n in new[]{"Duvar · beton","Buat","Borular ve kablolar","AYARLAR ↔ ÇIKIŞ borusu","ÇIKIŞ/Gövde · SM_PowerBox3","ÇIKIŞ/Kol","ÇIKIŞ/Dil yönü","Lamba · sol (saat)/Kafes","Lamba · sol (saat)/Cam","Lamba · sağ (dolap)/Kafes","Lamba · sağ (dolap)/Cam"})
                    Assert.IsFalse(wall.Find(n).gameObject.activeSelf,n+" kapalı");
                foreach(string n in new[]{"Lamba · sol (saat)","Lamba · sağ (dolap)"})Assert.IsTrue(wall.Find(n).gameObject.activeSelf&&wall.Find(n).GetComponentsInChildren<Light>(false).Length==2,n+": kök ve iki ışığı açık");
                // Pivotlar: Menu wall'un doğrudan çocuğu, ölçek 1, birim (ÇIKIŞ kolu dinlenmede leverUpDeg, telafiyle birleşimi birim)
                var lever=R<Transform>(sw,"lever");var hinge=R<Transform>(sw,"coverHinge");
                Assert.AreEqual("Pivot_kol",lever.name);Assert.AreSame(wall,lever.parent,"kol pivotu Menu wall'un çocuğu");
                Assert.Less(Quaternion.Angle(Quaternion.Euler(P(sw,"leverUpDeg").floatValue,0,0),lever.localRotation),.01f,"kol dinlenmede");
                var comp=lever.Find("Kol telafi");Assert.Less(Quaternion.Angle(Quaternion.identity,lever.localRotation*comp.localRotation),.01f,"K46: kol × telafi = birim");
                Assert.AreEqual(-18.3f,P(sw,"leverUpDeg").floatValue,1e-4f);Assert.AreEqual(-126,P(sw,"leverDownDeg").floatValue,1e-4f);
                var latch=wall.Find("Pivot_dil");Assert.AreSame(latch,hinge.parent.parent,"dil: Pivot_dil → Dil yönü → Dil");Assert.AreEqual("Dil",hinge.name);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0,270,0),hinge.parent.localRotation),.01f,"Dil yönü Y270 (dil duvar normalinde döner)");Same(Quaternion.identity,hinge.localRotation,"dil dinlenmede");
                Assert.Less(Vector3.Angle(Vector3.left,hinge.rotation*Vector3.right),.01f,"dil ekseni duvar normali");Assert.Less(Vector3.Angle(Vector3.forward,lever.rotation*Vector3.right),.01f,"kol ekseni duvar boyunca");
                Assert.Less(Vector3.Distance(new Vector3(2.3100f,1.5407f,1.3994f),lever.position),.0001f,"K1: kol göbeği GLB'den");Assert.Less(Vector3.Distance(new Vector3(2.3100f,1.6257f,1.4151f),latch.position),.0001f,"K1: dil mafsalı GLB'den");
                foreach(var p in new[]{wall.Find("Pivot_ibreler"),latch,lever})
                {
                    Assert.AreSame(wall,p.parent,p.name);Same(Vector3.one,p.localScale,p.name);
                    if(p!=lever)Same(Quaternion.identity,p.localRotation,p.name+" birim");
                }
                foreach(var (pivot,name) in new[]{(comp,"cikis_kol"),(hinge,"cikis_dil")})
                {
                    var inst=pivot.Find(name);Assert.IsNotNull(inst,name);Assert.IsTrue(inst.gameObject.activeInHierarchy,name);
                    Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Menu/"+name+".prefab",AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(inst.gameObject)),name+" varyant örneği");
                    Assert.Less(Vector3.Distance(glb.position,inst.position),1e-4f,name+" dinlenmede GLB pozunda");Assert.Less(Quaternion.Angle(glb.rotation,inst.rotation),.01f,name);
                }
                // ÇIKIŞ kökü: DeskTarget ve ShiftSwitch, çarpıştırıcı gövde + kol + kalkık dilin kutusu
                Assert.IsTrue(sw.gameObject.activeInHierarchy);Assert.IsNotNull(sw.GetComponent<DeskTarget>());
                var box=(BoxCollider)sw.GetComponent<Collider>();var c0=sw.transform.TransformPoint(box.center-box.size/2);var c1=sw.transform.TransformPoint(box.center+box.size/2);
                var bmin=Vector3.Min(c0,c1);var bmax=Vector3.Max(c0,c1);
                Assert.Less(Vector3.Distance(new Vector3(2.196f,1.239f,.965f),bmin),.003f,"ÇIKIŞ kutusu alt köşe");Assert.Less(Vector3.Distance(new Vector3(2.439f,1.846f,1.511f),bmax),.003f,"ÇIKIŞ kutusu üst köşe (kalkık dil dahil)");
                // Dolap kökü ve iç kökü birim
                Assert.AreSame(wall,cab.transform.parent);Same(Vector3.zero,cab.transform.localPosition,"dolap kökü yerel 0");Same(Quaternion.identity,cab.transform.localRotation,"dolap kökü birim");Same(Vector3.one,cab.transform.localScale,"dolap kökü ölçek 1");
                Same(Quaternion.identity,interior.transform.localRotation,"iç kök birim");Same(Vector3.one,interior.transform.localScale,"iç kök ×1");
                // Dört levha: ana satır ve alt satır çevrilir; otomatik boyut kapalı, iki dilde de punto değişmeden sığma genişliğinde; çarpıştırıcı GLB levhasında
                float[] fit={SiginakTheme.Active.Number("menu.rev6.plates.fitMm[0]")*.001f,SiginakTheme.Active.Number("menu.rev6.plates.fitMm[1]")*.001f};Assert.AreEqual(.454f,fit[0],1e-6f);Assert.AreEqual(.459f,fit[1],1e-6f);
                string[] main={"DEVAM","YENİ HAREKÂT","AYARLAR","ÇIKIŞ"},en={"CONTINUE","NEW CAMPAIGN","SETTINGS","EXIT"};
                for(int i=0;i<4;i++)
                {
                    var t=R<DeskTarget>(ctrl,new[]{"plateContinue","plateNew","plateSettings","plateExit"}[i]);Assert.AreEqual(main[i],P(t,"title").stringValue);
                    var texts=t.GetComponentsInChildren<TMPro.TextMeshPro>(true);var m=texts.Single(x=>x.name=="TXT_Main");Assert.AreEqual(main[i],P(m.GetComponent<DeskLocText>(),"source").stringValue);
                    Assert.IsNotNull(texts.Single(x=>x.name=="TXT_Sub").GetComponent<DeskLocText>());
                    foreach(var (x,width) in new[]{(m,fit[0]),(texts.Single(y=>y.name=="TXT_Sub"),fit[1])})
                    {
                        Assert.IsFalse(x.enableAutoSizing,x.name+" otomatik boyut kapalı");float size=x.fontSize;string src=x.GetComponent<DeskLocText>().Source;
                        foreach(var s in new[]{src,DeskLoc.Instance.In(src,Corrigible.Core.Loc.English)})
                        {
                            x.text=s;x.ForceMeshUpdate(true,true);var info=x.textInfo;float a=float.MaxValue,b=float.MinValue;
                            for(int k=0;k<info.characterCount;k++){var ch=info.characterInfo[k];if(!ch.isVisible)continue;a=Mathf.Min(a,ch.bottomLeft.x);b=Mathf.Max(b,ch.topRight.x);}
                            Assert.AreEqual(size,x.fontSize,1e-6f,s+" punto değişmez");Assert.LessOrEqual(Mathf.Max(-a,b),width/2+1e-4f,s+" sığar ("+(b-a)*1000+" mm)");
                        }
                    }
                    Assert.AreEqual(en[i],DeskLoc.Instance.In(main[i],Corrigible.Core.Loc.English),main[i]+" çevirisi");
                    var pc=(BoxCollider)t.GetComponent<Collider>();Assert.AreEqual(2.2053f,t.transform.TransformPoint(pc.center).x,1e-4f,main[i]+" çarpıştırıcısı GLB levhasının ortasında");
                    Assert.AreEqual(.521f,pc.size.x,1e-4f);Assert.AreEqual(.152f,pc.size.y,1e-4f);Assert.AreEqual(.011f,pc.size.z,1e-4f);
                }
                var titles=All<DeskLocText>(menu).Select(x=>P(x,"source").stringValue).ToArray();CollectionAssert.DoesNotContain(titles,"SON ŞALTER","oyunun adı çevrilmez (23 Aralık 2026)");CollectionAssert.Contains(titles,"SIĞINAK 07 · KYGA SİVİL SAVUNMA");
                Assert.AreEqual("CORRIGIBLE",All<TMPro.TMP_Text>(menu).Single(x=>x.name=="TXT_Title"&&x.transform.parent.parent.name=="TitleStencil").text,"duvardaki başlık iki dilde CORRIGIBLE");
            }
            finally{EditorSceneManager.CloseScene(menu,true);}
        }
        /// <summary>Rev6 Aşama 2: sahnedeki menü pozları (MenuPose) tokenlarla (cameras.M0/M1/M2/MS) aynı: konum, hedef yönü, dikey FOV, lens kaydırması.</summary>
        [Test]
        public void MenuPoses_MatchTokens()
        {
            var scene=EditorSceneManager.OpenScene(EntranceScene,OpenSceneMode.Additive);
            try
            {
                var ctrl=All<EntranceController>(scene).Single();var t=SiginakTheme.Active;
                foreach(var (field,key) in new[]{("overview","M0"),("cabinetPose","M1"),("clockPose","M2"),("switchPose","MS")})
                {
                    var p=P(ctrl,field);var anchor=(Transform)p.FindPropertyRelative("anchor").objectReferenceValue;Assert.IsNotNull(anchor,field);
                    var pos=t.Vector("cameras."+key+".pos");var target=t.Vector("cameras."+key+".target");
                    Assert.Less(Vector3.Distance(anchor.position,pos),.01f,key+" konum");
                    Assert.Less(Vector3.Angle(anchor.forward,target-pos),.5f,key+" bakış");
                    Assert.AreEqual(t.Number("cameras."+key+".fovV"),p.FindPropertyRelative("fieldOfView").floatValue,.01f,key+" FOV");
                    Assert.AreEqual(t.NumberOf("cameras."+key+".lensShiftY",0),p.FindPropertyRelative("lensShiftY").floatValue,1e-4f,key+" lens kaydırması");
                }
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }
        /// <summary>
        /// Ek 4 · E1 · 3a/3b (K9, K10, K20): saatin üç penceresi (birim tutucuda, lossy 1), kartın sekiz damga satırı (yukarıdan aşağı, aynı sütun,
        /// 22 mm adım), boş kartın ilk satırı ayrı; ibreler Menu wall'un doğrudan çocuğu olan birim pivotta (eğik ve ×1,25 PunchClock kökünün dışında).
        /// </summary>
        [Test]
        public void Clock_Ek4_WindowsAndStampRows()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/Giris.unity",OpenSceneMode.Additive);
            try
            {
                var ctrl=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<EntranceController>(true)).Single();var c=R<TimeClock>(ctrl,"clock");
                var menuWall=scene.GetRootGameObjects().Single(g=>g.name=="Entrance").transform.Find("Menu wall");
                var w=P(c,"windows");Assert.AreEqual(3,w.arraySize,"üç pencere");
                var win=Enumerable.Range(0,3).Select(i=>(TMPro.TMP_Text)w.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.AreEqual(3,win.Where(x=>x!=null).Distinct().Count());
                for(int i=0;i<3;i++){Assert.AreEqual(1,win[i].transform.lossyScale.x,1e-4f,"pencere ölçeksiz");if(i>0)Assert.Greater(menuWall.InverseTransformPoint(win[i].transform.position).x,menuWall.InverseTransformPoint(win[i-1].transform.position).x,"soldan sağa");}
                Assert.AreEqual(0,P(c,"digits").arraySize,"sayaç tamburları kalktı");
                // E1 8a: satır sayısı, sütun ve tabanlar menu.rev6.card.stampRows'ta
                var T=SiginakTheme.Active;float rx=T.NumberOf("menu.rev6.card.stampRows.x",float.NaN),y0=T.NumberOf("menu.rev6.card.stampRows.y0",float.NaN),dy=T.NumberOf("menu.rev6.card.stampRows.dy",float.NaN);
                var r=P(c,"stampRows");Assert.AreEqual(8,r.arraySize,"sekiz damga satırı");Assert.AreEqual(T.NumberOf("menu.rev6.card.stampRows.count",-1),r.arraySize,"menu.rev6.card.stampRows.count");
                var rows=Enumerable.Range(0,8).Select(i=>(TMPro.TMP_Text)r.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.AreEqual(8,rows.Where(x=>x!=null).Distinct().Count());var card=R<Transform>(c,"card");
                for(int i=0;i<8;i++)
                {
                    Assert.IsTrue(rows[i].transform.IsChildOf(card),"satır kartta");Assert.AreEqual(1,rows[i].transform.lossyScale.x,1e-4f);
                    var l=card.InverseTransformPoint(rows[i].transform.position);Assert.AreEqual(rx,l.x,1e-4f,"sağ (damga) sütun");Assert.AreEqual(y0-dy*i,l.y,1e-4f,"satır tabanı");
                }
                var fresh=R<TMPro.TMP_Text>(c,"freshRow");Assert.IsNotNull(fresh);Assert.IsTrue(fresh.transform.IsChildOf(R<Transform>(c,"blank")),"yeni kartın satırı boş kartta");
                foreach(string f in new[]{"hourPart","minutePart"})
                {
                    var piv=R<PartDriver>(c,f).transform.parent;Assert.AreEqual(menuWall,piv.parent,f+" pivotu Menu wall'un çocuğu");
                    Assert.AreEqual(Quaternion.identity,piv.localRotation,f+" pivotu birim");Assert.AreEqual(Vector3.one,piv.localScale);
                    Assert.AreEqual(PartAxis.Z,R<PartDriver>(c,f).Axis);
                }
                foreach(string f in new[]{"cardFree","newCardShift","newCardFree","clipPart","tiltPart","plungerPart","lampPart","hourPart","minutePart"})Assert.IsNotNull(P(c,f).objectReferenceValue,f);
                Assert.IsNull(P(c,"cardRole"),"KOMUTAN satırı kalktı (Ek4-S2)");Assert.IsNull(P(c,"punches"),"delikler kalktı");
                Assert.IsFalse(R<Transform>(c,"blank").gameObject.activeSelf);
                Assert.IsNotNull(P(ctrl,"instruments").objectReferenceValue,"instruments");Assert.IsNotNull(P(ctrl,"switchPose").FindPropertyRelative("anchor").objectReferenceValue,"switchPose");
                foreach(string f in new[]{"cardHover","shutter"})Assert.IsNotNull(P(c,f).objectReferenceValue,f);Assert.IsTrue(P(c,"showBlankCode").boolValue);
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }
        [TestCase("CabCounter_Wheel0")] [TestCase("PunchClock_Wheel0")] [TestCase("CabGauge_Body")] [TestCase("ShiftCard_Tilt")]
        public void PrintedMeshes_HaveNormalizedUV_NotMetreProjection(string name)
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Corrigible/Desk/Art/Rev3/SceneMeshes/Menu/"+name+".asset");Assert.IsNotNull(mesh);
            Assert.Greater(mesh.uv.Max(p=>p.x)-mesh.uv.Min(p=>p.x),.9f);Assert.Greater(mesh.uv.Max(p=>p.y)-mesh.uv.Min(p=>p.y),.9f);
            Assert.IsFalse(mesh.uv.Any(p=>float.IsNaN(p.x)||float.IsNaN(p.y)),"sıfır genişlikli izdüşüm yok");
        }

        /// <summary>
        /// İPTAL EDİLİR fişi (Ek 4 · E1 3b; 8b'den beri dünya ölçüsüyle): kart kökü 1,58 → 1 olurken fişin dünya ölçüsü ve yeri korundu (gövde
        /// ≈ 165 × 81 mm, merkezi kart merkezinin 115 mm üstünde). Yazı §4 kuralında: fişin gövdesi ölçekli (×2,291 / ×2,054 / ×1,58) olduğu için
        /// yazı ölçeksiz tutucu "Fiş yazısı"nın altında, lossy 1, taban hizalı (Baseline), otomatik boyut kapalı; dünya em'i 3b öncesindeki gibi
        /// 14,43 mm (punto 0,1443). İki dilde de iki satır: ilk satırın tabanı kart yerelinde (0; 98,7 mm), satır aralığı 16,2 mm (yazı tutucuya
        /// taşınırken Center hizasındaki yeriyle aynı, ±0,2 mm); mürekkep fiş gövdesinin içinde; tercih edilen boyut dikdörtgene sığar.
        /// </summary>
        [TestCase("İPTAL EDİLİR\nV.014")] [TestCase("TO BE CANCELLED\nS.014")]
        public void CancellationSlip_FitsBothLanguages_WithoutShrinking(string text)
        {
            var scene=EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/Giris.unity",OpenSceneMode.Additive);
            try
            {
                var clock=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<TimeClock>(true)).Single();var t=R<TMPro.TMP_Text>(clock,"voidText");
                var preferred=t.GetPreferredValues(text,float.PositiveInfinity,float.PositiveInfinity);
                Assert.IsFalse(t.enableAutoSizing);Assert.LessOrEqual(preferred.x,t.rectTransform.rect.width);Assert.LessOrEqual(preferred.y,t.rectTransform.rect.height);
                // §4: lossy 1 (ölçeksiz tutucu), taban hizası
                var tag=R<GameObject>(clock,"voidTag");Assert.AreEqual("Fiş yazısı",t.transform.parent.name);Assert.IsTrue(t.transform.IsChildOf(tag.transform),"fişle açılıp kapanır");
                Assert.Less((t.transform.parent.lossyScale-Vector3.one).magnitude,1e-4f,"tutucu ölçeksiz (lossy 1)");Assert.Less((t.transform.lossyScale-Vector3.one).magnitude,1e-4f,"yazı lossy 1");
                Assert.AreEqual(TMPro.TextAlignmentOptions.Baseline,t.alignment,"taban hizası");
                Assert.AreEqual(.01443f,t.fontSize*.1f*t.transform.lossyScale.y,.00005f,"dünya em'i 14,43 mm (3b öncesi boyu)");
                // Fişin gövdesi (dünya, kart yerelinde)
                var card=R<Transform>(clock,"card");var body=tag.GetComponentsInChildren<MeshFilter>(true).Single(f=>!f.GetComponent<TMPro.TMP_Text>());
                var size=Vector3.Scale(body.sharedMesh.bounds.size,body.transform.lossyScale);
                Assert.AreEqual(.1648f,size.x,.002f,"fiş genişliği");Assert.AreEqual(.0807f,size.y,.002f,"fiş yüksekliği");
                var center=card.InverseTransformPoint(body.transform.TransformPoint(body.sharedMesh.bounds.center));
                Assert.AreEqual(0,center.x,.002f);Assert.AreEqual(.1154f,center.y,.002f,"fiş kartın üst kenarında");
                // Satırlar ve mürekkep (yazı kapalı fişte durur; ölçmek için fiş geçici açılır, sahne kaydedilmeden kapanır)
                tag.SetActive(true);t.text=text;t.ForceMeshUpdate(true,true);var info=t.textInfo;
                Assert.AreEqual(2,info.lineCount,"iki satır");
                Vector3 Base(int i)=>card.InverseTransformPoint(t.transform.TransformPoint(new Vector3(0,info.lineInfo[i].baseline,0)));
                Assert.AreEqual(0,Base(0).x,.0002f,"ilk satır kartın ortasında");Assert.AreEqual(.0987f,Base(0).y,.0002f,"ilk satırın tabanı (kart yereli)");
                Assert.AreEqual(.0162f,Base(0).y-Base(1).y,.0002f,"satır aralığı");
                float x0=float.MaxValue,x1=float.MinValue,y0=float.MaxValue,y1=float.MinValue;
                for(int i=0;i<info.characterCount;i++){var ch=info.characterInfo[i];if(!ch.isVisible)continue;foreach(var v in new[]{ch.bottomLeft,ch.topRight}){var w=card.InverseTransformPoint(t.transform.TransformPoint(v));x0=Mathf.Min(x0,w.x);x1=Mathf.Max(x1,w.x);y0=Mathf.Min(y0,w.y);y1=Mathf.Max(y1,w.y);}}
                Assert.GreaterOrEqual(x0,center.x-size.x/2,text+": sol uç fişte");Assert.LessOrEqual(x1,center.x+size.x/2,text+": sağ uç fişte");
                Assert.GreaterOrEqual(y0,center.y-size.y/2,text+": alt uç fişte");Assert.LessOrEqual(y1,center.y+size.y/2,text+": üst uç fişte");
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
