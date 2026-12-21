using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskın HUD'u, Revizyon 2 · S6: köşe panellerinin yeri (raid_tokens › layout1080 ve S6 notu), Ek 4 katmanlarının yokluğu (Ek5-B6b, E3, E5a, E7),
    /// etiketlerde makine türü işareti; S7 sonuç kartı. TUR paneli <see cref="RaidTurnPanelTests"/>'te, sağ üst düğmeler <see cref="RaidTopButtonsTests"/>'te, Geri al,
    /// EMRİ İLET ve makine paneli <see cref="RaidCommandTests"/>'te.
    /// </summary>
    public class SadeRaidRev2Tests
    {
        static RaidViewModel Vm(int turn, string phase) => new RaidViewModel
        {
            Turn = turn, Phase = phase, Locked = phase != "player", Trust = 11, TrustMax = 20, IsLootMission = true,
            Goal = "Amaç: kasadan ikmal al", MachineMove = 2, MachineMoves = 3,
            Targets = new[] { new RaidTargetModel { Name = "İkmal kasası", Cell = "F4", Thumb = "thumb_cabinet_core", Hp = 4, Max = 4 } },
            Team = new[] { 'T', 'E', 'A' }.Select(l => new RaidTeamModel { Letter = l, Name = l.ToString(), Hp = 3, Max = 3, Move = true, Ability = true }).ToArray(),
        };

        static T Field<T>(SerializedObject so, string name) where T : Object => (T)so.FindProperty(name).objectReferenceValue;

        /// <summary>Ek 5 (Ek5-B6b, E3, E4, E5a, E7; PROMPT_rev6_ek5.md §3.7 Kalkanlar): görev formu, "SON 2 TUR", konum kartı, kilitli kâğıt, telsiz masası,
        /// durum kartı, Ek 4'ün tur şeridi , kâğıt düğmeleri (EMRİ İLET'in gölgesiyle), ekip kartları ve yetenek kartı HUD prefab'ında yok. TUR ve TELSİZ İSTASYONLARI paneli ile sağ üst
        /// düğmeler kökte, köşelerde seçili kişi kartı ve komut paneli durur; kayıp script yok, rehberin baskın çapaları yerinde.</summary>
        [Test]
        public void Hud_Ek4Layers_AreGone_AnchorsStay()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab");
            var all = hud.GetComponentsInChildren<Transform>(true);
            CollectionAssert.AreEquivalent(new[] { "Turn panel", "Station panel", "Top buttons", "Corners", "Inspect card", "Guide note" }, hud.transform.Cast<Transform>().Select(t => t.name), "kökte TUR ve telsiz istasyonları paneli, sağ üst düğmeler, köşeler, üzerine gelme kartı ve rehber notu");
            CollectionAssert.AreEquivalent(new[] { "Command", "Person card", "Field log", "End confirm", "Retreat confirm", "Event strip" }, hud.transform.Find("Corners").Cast<Transform>().Select(t => t.name), "köşe panelleri");
            CollectionAssert.AreEquivalent(new[] { "Label", "Number", "Cells", "Chip" }, hud.transform.Find("Turn panel").Cast<Transform>().Select(t => t.name), "TUR panelinde damga ve kâğıt yok");
            CollectionAssert.AreEquivalent(new[] { "Undo", "End", "Machines" }, hud.transform.Find("Corners/Command").Cast<Transform>().Select(t => t.name), "komut panelinde kontrplak ve kilitli kâğıt yok");
            foreach (var t in all) Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), "kayıp script: " + t.name);
            var anchors = hud.GetComponentsInChildren<TutorialAnchor>(true).Select(a => a.Id).ToList();
            foreach (var id in new[] { "raid.turns", "raid.stations", "raid.undo", "raid.end", "raid.ability" }) CollectionAssert.Contains(anchors, id);
        }

        /// <summary>
        /// Panellerin prefab'daki köşesi, kaydığı yön ve eni (Ek 5; PROMPT_rev6_ek5.md §3.7, 1920 × 1080): TUR ve altında telsiz istasyonları sol üstte, düğmeler sağ üstte, kişi kartı,
        /// günlük ve rehberin notu sol altta, inceleme kartı ve emrin yeri sağ altta, olay şeridi üst ortada. Her biri kendi köşesinden büyür; boyları ve
        /// bir aradaki hâlleri <see cref="RaidHudEk5LayoutTests"/>'te.
        /// </summary>
        [Test]
        public void HudPanels_SitInTheirS6Corners_AndKeepClearOfTheBoard()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab");
            try
            {
                void At(string path, Vector2 corner, Vector2 pos, float width, float height = 0)
                {
                    var rt = (RectTransform)root.transform.Find(path); Assert.IsNotNull(rt, path);
                    Assert.AreEqual((corner, corner, corner), (rt.anchorMin, rt.anchorMax, rt.pivot), path); Assert.AreEqual(pos, rt.anchoredPosition, path);
                    Assert.AreEqual(width, rt.sizeDelta.x, 0.01f, path); if (height > 0) Assert.AreEqual(height, rt.sizeDelta.y, 0.01f, path);
                }
                Vector2 topLeft = Vector2.up, topRight = Vector2.one, bottomLeft = Vector2.zero, bottomRight = Vector2.right;
                At("Turn panel", topLeft, new Vector2(16, -16), 370, 116);
                At("Station panel", topLeft, new Vector2(16, -140), 280, 82);
                At("Top buttons", topRight, new Vector2(-16, -16), 400, 106);
                At("Top buttons/Log", topLeft, Vector2.zero, 124, 50); At("Top buttons/Rules", topLeft, new Vector2(132, 0), 138, 50);
                At("Top buttons/Retreat", topLeft, new Vector2(278, 0), 122, 50); At("Top buttons/Orders", topLeft, new Vector2(204, -60), 196, 46);
                At("Corners/Person card", bottomLeft, new Vector2(16, 16), 380); At("Corners/Field log", bottomLeft, new Vector2(16, 16), 420); At("Guide note", bottomLeft, new Vector2(16, 16), 420);
                At("Inspect card", bottomRight, new Vector2(-16, 120), 400);
                At("Corners/Command", bottomRight, new Vector2(-16, 16), 400, 88);
                At("Corners/Command/Undo", topLeft, Vector2.zero, 116, 88); At("Corners/Command/End", topLeft, new Vector2(128, 0), 272, 88); At("Corners/Command/Machines", topLeft, new Vector2(128, 0), 272, 88);
                At("Corners/End confirm", bottomRight, new Vector2(-16, 16), 400); At("Corners/Retreat confirm", topRight, new Vector2(-16, -132), 400);
                At("Corners/Event strip", new Vector2(.5f, 1), new Vector2(0, -16), 160, 54);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void HudTexts_AndBoardLabels_AreAtLeast14Px()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab");
            try
            {
                var small = new[] { "Corners", "Turn panel", "Station panel", "Top buttons" }.SelectMany(p => root.transform.Find(p).GetComponentsInChildren<TMPro.TMP_Text>(true)).Where(t => t.fontSize < 14)
                    .Select(t => AnimationUtility.CalculateTransformPath(t.transform, root.transform) + " " + t.fontSize).ToArray();
                Assert.IsEmpty(small, string.Join("\n", small));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            // Ek 5 (Ek5-D2a, D2b; PROMPT_rev6_ek5.md §3.6): etiket 32 px, can karesi 14 px, makinenin simgesi 26 px tuvalde (çizimi 18–24 px); sıra kutusu
            // 32 px, rakamı 20 px; hiçbir yazı 16 px altında değil
            var label = AssetDatabase.LoadAssetAtPath<RaidScreenLabel>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidScreenLabel.prefab").Style;
            Assert.AreEqual(14, label.pip);
            Assert.AreEqual(26, label.iconPixels);
            Assert.AreEqual(32, label.height);
            Assert.AreEqual(32, label.orderBox);
            Assert.GreaterOrEqual(label.orderPixels, 20);
            Assert.GreaterOrEqual(Mathf.Min(label.leadPixels, label.placePixels, label.damagePixels, label.guidePixels), 16);
        }

        [Test]
        public void ResultCard_SitsRightOfTheBoard_StampOnceInTheTitlesPlace()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidPanels.prefab");
            try
            {
                // Ek5-E12b: 560 px kart x 1300 · y 300 (PROMPT_rev6_ek5.md §3.7); sonucu tek damga söyler, yer ve tur satırı yok
                var view = root.GetComponentInChildren<RaidResultCardView>(true);
                var so = new SerializedObject(view);
                var card = (RectTransform)view.transform;
                var vm = Vm(6, "won");
                vm.Finished = true; vm.Success = true; vm.Locked = true;
                vm.ResultHead = "BASKIN · V.006"; vm.ResultTitle = Loc.T("SEKTÖR GERİ ALINDI");
                vm.ResultRows = new[]
                {
                    new RaidResultRow { Label = Loc.T("HEDEF"), Value = "İkmal kasası alındı" },
                    new RaidResultRow { Label = Loc.T("TAHLİYE"), Value = "3/3" },
                };
                view.Render(vm);
                Assert.IsTrue(card.gameObject.activeSelf);
                Assert.AreEqual(new Vector2(0, 1), card.anchorMin);
                Assert.AreEqual(new Vector2(1300, -300), card.anchoredPosition);
                Assert.AreEqual(560, card.sizeDelta.x, 0.5f);
                var shown = card.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(t => t.text).ToList();
                Assert.AreEqual(1, shown.Count(t => t == vm.ResultTitle), "sonuç tek damgada söylenir: " + string.Join(" | ", shown));
                Assert.AreEqual(shown.Count, shown.Distinct().Count(), "aynı söz kartta iki kez geçmez: " + string.Join(" | ", shown));
                Assert.AreEqual(RaidHudView.C("hud.ek5.result.stamp.won.ink"), Field<TMPro.TMP_Text>(so, "stampText").color, "geri alınan sektör mavi");
                var values = so.FindProperty("values");
                Assert.AreEqual(RaidHudView.C("hud.ek5.ink.ink"), ((TMPro.TMP_Text)values.GetArrayElementAtIndex(0).objectReferenceValue).color, "değerler tek renk (Ek5-V232)");
                Assert.IsFalse(((Component)values.GetArrayElementAtIndex(2).objectReferenceValue).gameObject.activeSelf, "boş satır gizli");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void EveryMachineType_HasALabelGlyph()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            foreach (var pair in Baskin.UnitTypes.Where(p => p.Value.Side == 'e'))
                Assert.IsNotNull(lib.Glyph(pair.Key), pair.Key + " için etiket işareti yok");
            // Ek5-D2b: her türün kendi çizimi (sa8.js MICO); tasarımda olmayan İtki dronu dronunkini paylaşır
            var own = Baskin.UnitTypes.Where(p => p.Value.Side == 'e' && p.Key != "itki").Select(p => lib.Glyph(p.Key)).ToList();
            Assert.AreEqual(own.Count, own.Distinct().Count(), "iki tür aynı simgede"); Assert.AreEqual(lib.Glyph("dron"), lib.Glyph("itki"));
            Assert.IsNull(lib.Glyph("tek"), "uzman etiketinde tür işareti yok");
            foreach (var badge in new[] { lib.badgeClamp, lib.badgeWrench, lib.badgeShield, lib.badgeClone, lib.armorIcon }) Assert.IsNotNull(badge);
        }
    }
}
