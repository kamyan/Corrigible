using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Baskin sahnesinin bağlantıları, kural/lejant metinlerinin çevrilmesi ve güven ile sivil sunucu verisi.</summary>
    public class SadeRaidStateTests
    {
        [Test]
        public void RuleAndLegendKeysAreTranslated()
        {
            Assert.AreNotEqual("rules.1", RaidText.Get("rules.1"));
            Assert.AreNotEqual("legend.armor", RaidText.Get("legend.armor"));
        }

        [Test]
        public void LiveScene_UsesSerializedSadeSourceAndCommands()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                var live = all.OfType<LiveRaidDataSource>().Single();
                var hud = all.OfType<RaidHudView>().Single();
                var commands = all.OfType<RaidCommands>().Single();
                Assert.AreSame(live, new SerializedObject(hud).FindProperty("dataSource").objectReferenceValue);
                Assert.AreSame(commands, new SerializedObject(hud).FindProperty("commandSource").objectReferenceValue);
                Assert.AreSame(live, new SerializedObject(commands).FindProperty("source").objectReferenceValue);
                Assert.IsNotNull(new SerializedObject(hud).FindProperty("panels").objectReferenceValue);
                Assert.AreEqual(1, all.OfType<RaidEventSystemGate>().Count());
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Güven ve sivil sunucu verisi (Ek 5, Ek5-B6b: görev formu HUD'dan kalktı, veri durur): canlı kaynak güveni ve tavanını
        /// simülasyondan, sivil sunucuları tahtadan okur; kırılan sunucu sayılır ve güveni dengedeki kadar düşürür. Görünüşü Ek5-E6 (inceleme
        /// kartı) ve Ek5-E12'nin (sonuç satırı).</summary>
        [Test]
        public void Data_CarriesTrustAndBrokenCivilians()
        {
            var root = new GameObject("Güven verisi");
            root.SetActive(false);
            try
            {
                var source = root.AddComponent<LiveRaidDataSource>();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                // Güven simülasyondan GameController üzerinden okunur: kurulumda nesneye simülasyon verilir (Play'deki bağ)
                var game = root.AddComponent<GameController>();
                typeof(GameController).GetProperty(nameof(GameController.Sim)).SetValue(game, sim);
                var so = new SerializedObject(source);
                so.FindProperty("game").objectReferenceValue = game;
                so.ApplyModifiedPropertiesWithoutUndo();
                source.OpenFacilityForValidation(sim);
                var B = source.State;
                int onBoard = Enumerable.Range(0, 64).Count(k => B.Cells[k / 8, k % 8].O?.K == "civ");
                Assert.AreEqual(onBoard, source.Current.Civilians, "tahtadaki sivil sunucular");
                Assert.AreEqual(0, source.Current.CivilianBroken);
                Assert.AreEqual(sim.S.Trust, source.Current.Trust, "güven simülasyondan");
                Assert.AreEqual(sim.TrustMax, source.Current.TrustMax, "güvenin tavanı");
                B.Collateral = 1;   // kurulum: bir sivil sunucu kırıldı
                FacilityMovesTestKit.Republish(source);
                Assert.AreEqual(1, source.Current.CivilianBroken, "kırılan sayılır");
                Assert.AreEqual(sim.S.Trust - sim.B.liberationTrustPerCivilian, source.Current.Trust, "kırılan sunucunun güven bedeli");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
