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
    /// on tur (Ek5-E3) ve dalga işareti, geri çekilme metni ve kurallar kartının savunma bölümü (iki dilde; İÇERİ ÇEKİL düğmesi Ek5-E7'de kalktı; Ek 5, Ek5-B6b: antet ve
    /// görev çipi kalktı, savunmanın konum verisi FacilityDefensePresentationTests'te); saha rölesinin parçası (<c>RaidPieceLibrary.relay</c>, kendi prefab'ı) ve inceleme kartındaki başlığı (Ek5-E6a: küçük resim kalktı). Boş sahne açıkken
    /// koşar (Baskin.unity eklemeli açılır).
    /// </summary>
    public sealed class FacilityDefenseSceneTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";

        static T Field<T>(SerializedObject so, string name) where T : Object => (T)so.FindProperty(name).objectReferenceValue;
        static T Element<T>(SerializedObject so, string name, int i) where T : Object => (T)so.FindProperty(name).GetArrayElementAtIndex(i).objectReferenceValue;

        static RaidViewModel Vm(int turns) => new RaidViewModel
        {
            Turn = 2, Turns = turns, Phase = "player", Civilians = 2, Trust = 11, TrustMax = 20,
            Goal = "Amaç: 10. tura dayan", BlueprintSheet = 1, BlueprintWing = 1,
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

        /// <summary>Savunmanın on turu TUR panelinde (Ek5-E3; PROMPT_rev6_ek5.md §3.7): N = 8 en 370, N = 10 en 382, hücre 26 → 21; dalga turunun
        /// rakamında D. Ters sınama hedefi: eski prefab'ta şerit 8 hücreydi (9. ve 10. tur çizilmezdi). Panelin öbür hâlleri RaidTurnPanelTests'te.</summary>
        [Test]
        public void TurnPanel_EightTurns370_TenTurns382_WaveTurnsMarked()
        {
            WithHud((hud, so) =>
            {
                var view = new SerializedObject(Field<RaidTurnPanelView>(so, "turnPanel"));
                var panel = Field<SteelPanelGraphic>(view, "panel").rectTransform;
                RectTransform Cell(int turn) => Element<SteelPartGraphic>(view, "cells", turn - 1).rectTransform;
                int Shown() => Enumerable.Range(1, view.FindProperty("cells").arraySize).Count(t => Cell(t).gameObject.activeInHierarchy);
                // Saldırı odası 8 tur (Ek5-S78; na kısa nöbetle 7), Eşik ya da Açık hatla 9, ikisiyle ve savunmada 10
                foreach (var (turns, width, size) in new[] { (6, 308f, 26f), (8, 370f, 26f), (9, 356f, 21f), (10, 382f, 21f) })
                {
                    hud.Render(Vm(turns));
                    Assert.AreEqual(turns, Shown(), turns + " turda açık hücre");
                    Assert.AreEqual(new Vector2(width, 116), panel.sizeDelta, turns + " turda panel");
                    Assert.AreEqual(new Vector2(size, size), Cell(1).sizeDelta, turns + " turda hücre");
                }

                // Savunma: on tur ve dalga işaretleri. Ek5-G7: dalga turu çubukla (E13b'nin 8 px'lik "D" / "W" harfi kalktı); rengi verinin
                // (RaidViewModel.TurnEventColor; savunmada tasarımın varsayılanı #9B6BE6)
                var vm = Vm(10);
                vm.TurnEvents = new string[11];
                vm.TurnEvents[2] = vm.TurnEvents[5] = vm.TurnEvents[8] = FacilityDefenseRaidText.WaveGlyph;
                vm.TurnEventColor = new Color32(0x9B, 0x6B, 0xE6, 255);
                hud.Render(vm);
                string Digit(int turn) => Element<TMPro.TMP_Text>(view, "digits", turn - 1).text;
                bool Bar(int turn) => Element<SteelPartGraphic>(view, "marks", turn - 1).gameObject.activeSelf;
                Assert.AreEqual("2/10", Field<TMPro.TMP_Text>(view, "number").text);
                Assert.AreEqual("5", Digit(5), "dalga turunun rakamı düz");
                CollectionAssert.AreEqual(new[] { 2, 5, 8 }, Enumerable.Range(1, 10).Where(Bar), "dalga turları çubuklu");
                Assert.AreEqual("4", Digit(4)); Assert.AreEqual("10", Digit(10));
            });
        }

        /// <summary>Ek5-E7: İÇERİ ÇEKİL düğmesi (GEÇ dalı) kalktı, testin o satırları da; geri çekilme metni ve kurallar kartı savunmanınki.</summary>
        [Test]
        public void RetreatBody_Rules_AreTheDefenses_InBothLanguages()
        {
            WithHud((hud, so) =>
            {
                var vm = Vm(10); vm.Defense = vm.BlueprintDefense = true;
                var rules = new SerializedObject(hud.Panels.Rules);
                var retreatBody = Element<TMPro.TMP_Text>(new SerializedObject(Field<RaidConfirmPanelView>(so, "retreatConfirm")), "lines", 0);
                var rule6 = Element<TMPro.TMP_Text>(rules, "lines", 5);
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    vm.RetreatBody = FacilityDefenseRaidText.RetreatBody(2); vm.RulesDefense = FacilityDefenseRaidText.Rules(10, 1);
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
        public void Relay_OwnPiece_GreenTitleOnTheInspectCard()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            Assert.IsNotNull(lib.relay, "RaidPieceLibrary.relay atanmış");
            Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Raid/Gear/Relay.prefab", AssetDatabase.GetAssetPath(lib.relay));
            Assert.IsTrue(lib.HasOwnPiece(Baskin.RelayKind));
            Assert.AreSame(lib.relay, lib.Object(Baskin.RelayKind), "röle sivil sunucu çizilmez");
            Assert.AreNotSame(lib.civilian, lib.Object(Baskin.RelayKind));
            Assert.AreEqual(Vector3.one, lib.FallbackScale(Baskin.RelayKind));
            // Ek 4 · E5 B4: röle tasarımın saha_rolesi GLB'si (anten direkli), tek kareye ölçekli (S38)
            Assert.IsNotNull(lib.relay.transform.Find("Visual/GLB_kok/saha_rolesi"), "anten direği");
            Assert.IsNotNull(lib.relay.GetComponent<BoxCollider>(), "tıklanır");

            var empty = ScriptableObject.CreateInstance<RaidPieceLibrary>();
            try
            {
                Assert.IsFalse(empty.HasOwnPiece(Baskin.RelayKind));
                Assert.AreEqual(empty.relayFallbackScale, empty.FallbackScale(Baskin.RelayKind), "atanmamışsa yedek ölçek");
            }
            finally { Object.DestroyImmediate(empty); }

            // İnceleme kartında adı, ekibin renginde; canı yeşil karelerle
            WithHud((hud, so) =>
            {
                var vm = Vm(10); vm.HoverCard = new RaidInspectorModel { Title = FacilityDefenseRaidText.RelayName, Hp = 3, Max = 4, Tone = RaidInspectTone.Own };
                hud.Render(vm);
                var card = new SerializedObject(Field<RaidInspectCardView>(so, "inspectCard")); var title = Field<TMPro.TMP_Text>(card, "title");
                Assert.AreEqual("SAHA RÖLESİ", title.text); Assert.AreEqual("3DD68C", ColorUtility.ToHtmlStringRGB(title.color), "ekibin rengi");
                var squares = Enumerable.Range(0, 7).Select(i => Element<SteelPartGraphic>(card, "pips", i)).Where(p => p.gameObject.activeSelf).Select(p => p.Kind);
                CollectionAssert.AreEqual(new[] { SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.Pip, SteelPartGraphic.PartKind.PipLost }, squares);
            });
        }
    }
}
