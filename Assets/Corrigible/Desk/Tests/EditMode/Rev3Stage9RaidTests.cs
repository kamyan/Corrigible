using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Corrigible.Desk.Tests
{
    /// <summary>R11/R12: bölge kitlerinin gerçek model yolları, kanal maskeleri ve menteşe sözleşmesi.</summary>
    public sealed class Rev3Stage9RaidTests
    {
        static RaidPieceLibrary Lib=>AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitPreview.LibraryPath);
        static SerializedProperty P(Object o,string n)=>new SerializedObject(o).FindProperty(n);
        static T R<T>(Object o,string n)where T:Object=>(T)P(o,n).objectReferenceValue;
        [Test]
        public void AllThirteenKits_UseDifferentReliefsAndCivilDevices_AndDesignEntryDoors()
        {
            var kits=new[]{Lib.defaultKit}.Concat(Lib.kits).ToArray();Assert.AreEqual(13,kits.Length);
            Assert.AreEqual(13,kits.Select(k=>k.wallModel.mesh).Distinct().Count());Assert.AreEqual(13,kits.Select(k=>k.civilianModel).Distinct().Count());
            foreach(var k in kits)
            {
                Assert.IsNotNull(k.wallModel.mesh,k.id);Assert.IsNotNull(k.isolatedModel.mesh,k.id);if(k!=Lib.defaultKit){Assert.AreEqual(k.bridgeModel.mesh!=null,k.bridges,k.id+": köprü yalnız köprü modeliyle");Assert.IsNotNull(k.wallRubble,k.id);}
                // Ek 4 · E5 B4: bölge kitinin kapısı tasarımın kapi_giris GLB'si; varsayılan kitin alçak kapısı bugünkü gibi. Ek5-G2b: kit kapıları tasarımın tahtadaki
                // ölçüsünde (astates8.js DOOR w 1,62 · h 1,3), tepe lamba ya da levha: 1,617–1,728 (önce 1,5–1,65)
                var door=Object.Instantiate(k.entryDoor);try{Assert.IsEmpty(door.GetComponentsInChildren<Collider>(true));float top=door.GetComponentsInChildren<Renderer>().Max(r=>r.bounds.max.y);
                    if(k==Lib.defaultKit)Assert.LessOrEqual(top,.2901f,k.id);
                    else{Assert.That(top,Is.InRange(1.6f,1.75f),k.id);Assert.IsTrue(PrefabUtility.GetCorrespondingObjectFromSource(k.entryDoor.transform.GetChild(0).GetChild(0).gameObject) is GameObject v&&AssetDatabase.GetAssetPath(v).EndsWith("/kapi_giris.prefab"),k.id+": kapi_giris varyantı");}}finally{Object.DestroyImmediate(door);}
            }
        }
        /// <summary>Ek5-H2 (Ek5-S162 a): kopya dolabı yalnız EDDY'de kitin kendi parçası (CopyCabinet_sea: kök, RaidPiece ve çarpıştırıcı ortak dolabınki,
        /// Visual yaw 0, GLB_kok yaw 180, içinde EDDY/kopya_kabini varyantı); öbür on iki kit kütüphanenin ortak dolabını kullanır. Tahta ve kit
        /// önizlemesi aynı kuralla (<see cref="RaidBoard3D.ObjectPrefab"/>).</summary>
        [Test]
        public void SpawnerModel_OnlyEddy_KopyaKabini()
        {
            var kits=new[]{Lib.defaultKit}.Concat(Lib.kits).ToArray();Assert.AreEqual(13,kits.Length);
            foreach(var k in kits)
            {
                var piece=RaidBoard3D.ObjectPrefab(Lib,k,"spawner");
                if(k.id!="sea"){Assert.IsNull(k.spawnerModel,k.id);Assert.AreSame(Lib.spawner,piece,k.id+": ortak dolap");continue;}
                Assert.AreSame(k.spawnerModel,piece,"EDDY: kitin kabini");Assert.AreEqual("CopyCabinet_sea",piece.name);
                var visual=piece.transform.Find("Visual");Assert.IsNotNull(visual);Assert.AreEqual(0f,visual.localEulerAngles.y,1e-3f,"Visual yaw 0");
                var kok=visual.Find("GLB_kok");Assert.IsNotNull(kok);Assert.AreEqual(180f,kok.localEulerAngles.y,1e-3f,"GLB_kok yaw 180");
                Assert.AreEqual(1,kok.childCount);
                Assert.IsTrue(PrefabUtility.GetCorrespondingObjectFromSource(kok.GetChild(0).gameObject) is GameObject v&&AssetDatabase.GetAssetPath(v).EndsWith("/EDDY/kopya_kabini.prefab"),"EDDY/kopya_kabini varyantı");
                Assert.IsTrue(piece.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Any(m=>m!=null&&m.name.StartsWith("e5b_EDDY_kopya_kabini_m")),"kabinin malzemeleri");
                Assert.AreEqual(Lib.spawner.GetComponent<RaidPiece>().GetType(),piece.GetType());
                var box=piece.GetComponent<BoxCollider>();Assert.IsNotNull(box);Assert.LessOrEqual(Mathf.Max(box.size.x,box.size.z),.96f,"çarpıştırıcı karede");
            }
        }
        [Test]
        public void AllSixteenChannelMasks_UseOneShadowlessRenderer_AndNoProceduralMesh()
        {
            var root=Object.Instantiate(Lib.cable);try
            {
                var skin=root.GetComponent<RaidTileSkin>();Assert.AreEqual(16,P(skin,"channelModels").arraySize);
                for(int mask=0;mask<16;mask++)
                {
                    skin.Apply(mask,false,0,Lib.kits[0]);var renderers=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();Assert.AreEqual(1,renderers.Length,mask.ToString());Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderers[0].shadowCastingMode);
                    Assert.IsTrue(AssetDatabase.Contains(renderers[0].GetComponent<MeshFilter>().sharedMesh));
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void NamedPawns_SeparateLetterAndFallHinges_AndKeepLegacySpecialists()
        {
            foreach(var pawn in new[]{Lib.technician,Lib.emp,Lib.analyst})
            {
                Assert.AreEqual("Letter",R<Transform>(pawn,"letterPivot").name);Assert.AreEqual("Tilt",R<Transform>(pawn,"fallPivot").name);Assert.AreEqual(-70,P(pawn,"downEuler").vector3Value.x);Assert.AreEqual(.2f,P(pawn,"turnSeconds").floatValue);
                // Ek 5 (Ek5-C3): oynamış piyon malzemeyle anlatılır (PROMPT_rev6_ek5.md §4, R03); ✓ ve arkasını dönen harf kalktı
                Assert.IsNull(R<GameObject>(pawn,"spentMark"));Assert.IsFalse(P(pawn,"standee").boolValue);Assert.IsNotNull(R<RaidPieceState>(pawn,"state"));
            }
            // Ek5-I5a (Ek5-S113 b): zırh plakası ve hasar bandı piyonda yok; ikisini de künye ve kişi kartı yazar
            foreach(var pawn in new[]{Lib.technician,Lib.emp,Lib.analyst,Lib.miner,Lib.smokeSpecialist})
            {
                Assert.IsNotNull(pawn);CollectionAssert.IsEmpty(pawn.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Plate"||t.name=="Tape").Select(t=>t.name),pawn.name);
                foreach(string field in new[]{"damageMark","plateMark"})Assert.IsNull(P(pawn,field),pawn.name+": "+field+" alanı kalktı");
                var tinted=P(pawn,"tinted");Assert.Greater(tinted.arraySize,0,pawn.name);for(int i=0;i<tinted.arraySize;i++)Assert.IsNotNull(tinted.GetArrayElementAtIndex(i).objectReferenceValue,pawn.name+": tinted "+i);
            }
            Assert.IsNotNull(R<Transform>(Lib.weldArm,"aimingArm"));
        }
        /// <summary>Ek5-D2b: bir etiket nesnesi sırayla uzman, makine, sıra kutusu, bina, durum yazısı, hasar ve rehber sekmesi olur; yazılar iki dilde
        /// kutularına (en ve boy) sığar, pipler ve simgeler kutunun içinde kalır.</summary>
        [Test]
        public void ScreenLabel_PawnMachineOrderBuilding_FitBothLanguages()
        {
            var canvas = new GameObject("Label canvas", typeof(Canvas)).GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var camera = new GameObject("Label camera").AddComponent<Camera>();
            var lang = DeskLoc.Instance.Lang;
            try
            {
                var label = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RaidScreenLabel>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidScreenLabel.prefab"), canvas.transform);
                var text = R<TMPro.TMP_Text>(label, "caption"); label.Configure(camera, canvas, text.font, 14);
                void Fits(string what)
                {
                    label.Refresh(Vector3.zero); Canvas.ForceUpdateCanvases();
                    float width = label.Size.x, half = label.Size.y / 2;
                    if (text.gameObject.activeSelf)
                    {
                        // Yazı çizilen kutuyla ölçülür: yazının kendi dikdörtgeni hep 32 px, sıra kutusu 44, hasar damgası 56
                        text.ForceMeshUpdate(); Assert.AreEqual(1, text.textInfo.lineCount, what + ": tek satır");
                        var r = text.rectTransform; var ink = text.textBounds; float y = r.anchoredPosition.y;
                        Assert.Greater(ink.size.y, 0, what + ": yazı çizilir"); Assert.LessOrEqual(y + ink.max.y, half, what + ": yazının üstü"); Assert.GreaterOrEqual(y + ink.min.y, -half, what + ": yazının altı");
                        float left = r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x, w = text.GetPreferredValues(text.text).x, x0 = text.alignment == TMPro.TextAlignmentOptions.BaselineLeft ? left : r.anchoredPosition.x - w / 2;
                        Assert.GreaterOrEqual(x0, 3, what + ": yazının solu"); Assert.LessOrEqual(x0 + w, width - 3, what + ": yazının sağı");
                    }
                    foreach (var g in label.GetComponentsInChildren<UnityEngine.UI.Image>(false).Where(g => g.name != "Shade" && g.name != "Edge" && g.name != "Paper"))
                    {
                        var r = g.rectTransform;
                        Assert.GreaterOrEqual(r.anchoredPosition.x - r.sizeDelta.x * r.pivot.x, 4, what + ": " + g.name); Assert.LessOrEqual(r.anchoredPosition.x + r.sizeDelta.x * (1 - r.pivot.x), width - 4, what + ": " + g.name);
                    }
                }
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    foreach (var type in Baskin.UnitTypes)
                    {
                        if (type.Value.Side == 'e') { label.ShowMachine(1, 5, true); Fits(l + " " + type.Key); label.ShowMachine(1, 2, true, Loc.T("CIVATALI")); Fits(l + " cıvatalı " + type.Key); }
                        else if (type.Value.Short != null) { label.ShowPawn(1, 5, true, true); Assert.IsFalse(text.gameObject.activeSelf, type.Key + " yazısız"); Fits(l + " " + type.Key); label.ShowPawn(1, 3, note: Loc.F("{0} TUR", 3)); Fits(l + " kalan tur " + type.Key); }
                    }
                    foreach (var order in new[] { "1", "12" }) { label.ShowOrder(order, RaidScreenLabel.Order.Normal); Fits(l + " sıra " + order); }
                    foreach (var building in new[] { (Loc.T("İSTASYON"), RaidScreenLabel.Kind.Relay), (Loc.T("KASA"), RaidScreenLabel.Kind.Crate), (Loc.T("PANO"), RaidScreenLabel.Kind.Warn), (Loc.T("UYANDI"), RaidScreenLabel.Kind.Ai) })
                    { label.ShowBuilding(building.Item1, building.Item2, 1, 3); Fits(l + " " + building.Item1); label.ShowBuilding(building.Item1, building.Item2); Fits(l + " " + building.Item1 + " cansız"); }
                    foreach (var state in new[] { Loc.T("DÜŞTÜ"), Loc.T("KİLİTLİ"), Loc.T("DONDU") }) { label.ShowText(state, Color.black, Color.black, 14); Fits(l + " " + state); }
                    label.ShowDamage("−4"); Fits(l + " hasar");
                    label.ShowGuideTab("ÜSTÜNE GEL"); Fits(l + " sekme");
                }
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject); }
        }
        [Test]
        public void Hud_RealStats_AndPermanentLossWarning()
        {
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab");   // Ek 5 (Ek5-B6b): konum kartı ve yük içeriği satırı HUD'dan kalktı
            // Sayılar (adım, güç) seçili kişi kartında simgeleriyle; can yazısız, kareyle (SonSalter_BaskinYenileme PROMPT §5)
            var card=hud.GetComponentInChildren<RaidPersonCardView>(true);foreach(var field in new[]{"person","role","move","power"})Assert.GreaterOrEqual(R<TMPro.TMP_Text>(card,field).fontSize,14,field);
            foreach(var field in new[]{"moveIcon","powerIcon"})Assert.IsNotNull(R<UnityEngine.UI.Image>(card,field).sprite,field);
            var pips=PersonCardProbe.All<SteelPartGraphic>(card,"pips");Assert.GreaterOrEqual(pips.Length,Baskin.UnitTypes.Values.Where(t=>t.Side=='p').Max(t=>t.Hp),"en canlı kişinin kareleri");
            float side=RaidTheme.Active.Number("hud.ek5.card.pips.sizePx");Assert.AreEqual(21,side,1e-3f);foreach(var pip in pips)Assert.AreEqual(new Vector2(side,side),pip.rectTransform.sizeDelta,pip.name);
            foreach(var confirm in hud.GetComponentsInChildren<RaidConfirmPanelView>(true))foreach(var text in confirm.GetComponentsInChildren<TMPro.TMP_Text>(true))Assert.GreaterOrEqual(text.fontSize,14,confirm.name+"/"+text.name);
        }
    }
}
