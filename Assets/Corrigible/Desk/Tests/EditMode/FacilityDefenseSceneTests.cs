using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 11, parça P4b (aşama 11 tasarımı §8.8, §8.10): savunmanın sahne ve asset bağları. Baskın HUD'unun TUR panelinde
    /// turların penceresi (Ek5-E3) ve dalga işareti, geri çekilme metni ve kurallar kartının savunma bölümü (iki dilde; İÇERİ ÇEKİL düğmesi Ek5-E7'de kalktı; Ek 5, Ek5-B6b: antet ve
    /// görev çipi kalktı, savunmanın konum verisi FacilityDefensePresentationTests'te); telsiz istasyonunun parçası (<c>RaidPieceLibrary.relay</c>, kendi prefab'ı) ve inceleme kartındaki başlığı (Ek5-E6a: küçük resim kalktı). Boş sahne açıkken
    /// koşar (Baskin.unity eklemeli açılır).
    /// </summary>
    public sealed class FacilityDefenseSceneTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";

        static T Field<T>(SerializedObject so, string name) where T : Object => (T)so.FindProperty(name).objectReferenceValue;
        static T Element<T>(SerializedObject so, string name, int i) where T : Object => (T)so.FindProperty(name).GetArrayElementAtIndex(i).objectReferenceValue;

        static RaidViewModel Vm(int turn = 2) => new RaidViewModel
        {
            Turn = turn, Phase = "player", Trust = 11, TrustMax = 20,
            Goal = "Amaç: 3 dalgayı durdur", BlueprintSheet = 1, BlueprintWing = 1,
            Targets = new[] { new RaidTargetModel { Name = "İleri geçit", Cell = "1-H4/H5", Thumb = "ic_arrow_s", Max = 0 } },
            Team = new[] { 'T', 'E', 'A' }.Select(l => new RaidTeamModel { Letter = l, Name = l.ToString(), Hp = 3, Max = 3, Move = true, Ability = true }).ToArray(),
        };

        static void WithHud(System.Action<RaidHudView, SerializedObject> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidHudView>(true)).Single();
                body(hud, new SerializedObject(hud));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Savunmanın dalga turları TUR panelinde (Ek5-E3; tur sınırı yok): takvimsiz panel dar ve hücresiz (250); dalga takvimiyle sekiz hücrelik pencere
        /// (370), son iki tur, bu tur ve sonrakiler. Panelin öbür hâlleri RaidTurnPanelTests'te.</summary>
        [Test]
        public void TurnPanel_WaveTurnsMarked_InTheSlidingWindow()
        {
            WithHud((hud, so) =>
            {
                var view = new SerializedObject(Field<RaidTurnPanelView>(so, "turnPanel"));
                var panel = Field<SteelPanelGraphic>(view, "panel").rectTransform;
                int cells = view.FindProperty("cells").arraySize;
                RectTransform Cell(int i) => Element<SteelPartGraphic>(view, "cells", i).rectTransform;
                int Shown() => Enumerable.Range(0, cells).Count(i => Cell(i).gameObject.activeInHierarchy);
                hud.Render(Vm());
                Assert.AreEqual(0, Shown(), "takvim yokken hücre yok"); Assert.AreEqual(new Vector2(250, 116), panel.sizeDelta);

                // Ek5-G7: dalga turu çubukla, rakamı düz; rengi verinin (RaidViewModel.TurnEventColor; savunmada tasarımın varsayılanı #9B6BE6)
                string Digit(int i) => Element<TMPro.TMP_Text>(view, "digits", i).text;
                int[] Barred() => Enumerable.Range(0, cells).Where(i => Cell(i).gameObject.activeSelf && Element<SteelPartGraphic>(view, "marks", i).gameObject.activeSelf).Select(i => int.Parse(Digit(i))).ToArray();
                foreach (var (turn, first, waves) in new[] { (1, 1, new[] { 2, 5, 8 }), (2, 1, new[] { 2, 5, 8 }), (5, 3, new[] { 5, 8 }), (8, 6, new[] { 8 }) })
                {
                    var vm = Vm(turn);
                    vm.TurnEvents = new string[turn + Baskin.TurnsAhead + 1];
                    foreach (int w in new[] { 2, 5, 8 }) if (w < vm.TurnEvents.Length) vm.TurnEvents[w] = FacilityDefenseRaidText.WaveGlyph;
                    vm.TurnEventColor = new Color32(0x9B, 0x6B, 0xE6, 255);
                    hud.Render(vm);
                    Assert.AreEqual(8, Shown(), "tur " + turn); Assert.AreEqual(new Vector2(370, 116), panel.sizeDelta); Assert.AreEqual(new Vector2(26, 26), Cell(0).sizeDelta);
                    Assert.AreEqual(turn.ToString(), Field<TMPro.TMP_Text>(view, "number").text, "yalnız oynanan tur");
                    CollectionAssert.AreEqual(Enumerable.Range(first, 8).Select(t => t.ToString()), Enumerable.Range(0, 8).Select(Digit), "tur " + turn + " penceresi");
                    CollectionAssert.AreEqual(waves, Barred(), "tur " + turn + ": dalga turları çubuklu");
                }
            });
        }

        /// <summary>Ek5-E7: İÇERİ ÇEKİL düğmesi (GEÇ dalı) kalktı, testin o satırları da; geri çekilme metni ve kurallar kartı savunmanınki.</summary>
        [Test]
        public void RetreatBody_Rules_AreTheDefenses_InBothLanguages()
        {
            WithHud((hud, so) =>
            {
                var vm = Vm(); vm.Defense = vm.BlueprintDefense = true;
                var rules = new SerializedObject(hud.Panels.Rules);
                var retreatBody = Element<TMPro.TMP_Text>(new SerializedObject(Field<RaidConfirmPanelView>(so, "retreatConfirm")), "lines", 0);
                var rule6 = Element<TMPro.TMP_Text>(rules, "lines", 5);
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    vm.RetreatBody = FacilityDefenseRaidText.RetreatBody(2); vm.RulesDefense = FacilityDefenseRaidText.Rules();
                    vm.RetreatArmed = true; vm.OpenPanel = null;
                    hud.Render(vm);
                    StringAssert.EndsWith(">" + vm.RetreatBody, retreatBody.text, lang + ": geri çekilme metni savunmanın");
                    vm.RetreatArmed = false; vm.OpenPanel = "rules";
                    hud.Render(vm);
                    StringAssert.EndsWith(">" + vm.RulesDefense, rule6.text, lang + ": kurallar kartında savunma bölümü");
                }
            });
        }

        [Test]
        public void Station_OwnPiece_GreenTitleOnTheInspectCard()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            Assert.IsNotNull(lib.relay, "RaidPieceLibrary.relay atanmış");
            Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Raid/Gear/RadioStation.prefab", AssetDatabase.GetAssetPath(lib.relay));
            Assert.IsTrue(lib.HasOwnPiece(Baskin.StationKind));
            Assert.AreSame(lib.relay, lib.Object(Baskin.StationKind), "istasyon eski sivil sunucuyla çizilmez");
            Assert.AreNotSame(lib.civilian, lib.Object(Baskin.StationKind));
            Assert.AreEqual(Vector3.one, lib.FallbackScale(Baskin.StationKind));
            // 22 Aralık 2026 (SonSalter_TelsizIstasyonu): telsiz_istasyonu GLB'si (direk, iki çanak, üç lamba), ölçeksiz; enkazı yanında, gizli
            Assert.IsNotNull(lib.relay.transform.Find("Visual/GLB_kok/telsiz_istasyonu"), "telsiz istasyonu modeli");
            Assert.IsNotNull(lib.relay.transform.Find("Visual/Enkaz_kok/telsiz_istasyonu_enkaz"), "enkazı");
            Assert.IsNotNull(lib.relay.GetComponent<BoxCollider>(), "tıklanır");

            var empty = ScriptableObject.CreateInstance<RaidPieceLibrary>();
            try { Assert.IsFalse(empty.HasOwnPiece(Baskin.StationKind)); }
            finally { Object.DestroyImmediate(empty); }

            // İnceleme kartında adı, ekibin renginde; canı yeşil karelerle
            WithHud((hud, so) =>
            {
                var vm = Vm(); vm.HoverCard = new RaidInspectorModel { Title = Loc.T(Baskin.ObjNames[Baskin.StationKind]), Hp = 3, Max = 4, Tone = RaidInspectTone.Station };
                hud.Render(vm);
                var card = new SerializedObject(Field<RaidInspectCardView>(so, "inspectCard")); var title = Field<TMPro.TMP_Text>(card, "title");
                Assert.AreEqual("TELSİZ İSTASYONU", title.text); Assert.AreEqual("3DD68C", ColorUtility.ToHtmlStringRGB(title.color), "ekibin rengi");
                var squares = Enumerable.Range(0, 7).Select(i => Element<SteelPartGraphic>(card, "pips", i)).Where(p => p.gameObject.activeSelf).Select(p => p.Kind);
                CollectionAssert.AreEqual(new[] { SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.PipLost }, squares);
            });
        }
    }
}
