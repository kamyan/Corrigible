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
    /// <summary>Baskin sahnesinin bağlantıları, kural/lejant metinlerinin çevrilmesi ve güven ile telsiz istasyonlarının verisi.</summary>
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

        /// <summary>Güven ve telsiz istasyonlarının verisi: canlı kaynak güveni ve tavanını simülasyondan, üç istasyonu tahtadan okur; yıkılan istasyon listede
        /// canı bitmiş kalır ve güveni dengedeki kadar düşürür. Görünüşü <see cref="RaidStationPanelTests"/>'te, inceleme kartında ve sonuç satırında.</summary>
        [Test]
        public void Data_CarriesTrustAndStations()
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
                var onBoard = Baskin.Stations(B);
                Assert.AreEqual(3, onBoard.Count, "odada üç telsiz istasyonu");
                CollectionAssert.AreEquivalent(onBoard.Select(s => (s.O.Hp, s.O.Max)), source.Current.Stations.Select(s => (s.Hp, s.Max)), "tahtadaki istasyonlar");
                Assert.AreEqual(3, source.Current.Stations.Select(s => s.Cell).Distinct().Count(), "kareleri ayrı");
                Assert.IsFalse(source.Current.Stations.Any(s => s.Broken));
                Assert.AreEqual(sim.S.Trust, source.Current.Trust, "güven simülasyondan");
                Assert.AreEqual(sim.TrustMax, source.Current.TrustMax, "güvenin tavanı");
                string cell = source.Current.Stations[1].Cell;
                onBoard[0].O.Hp = 1;
                foreach (var s in onBoard) if (FacilityRaidText.Cell(B.Room.Index, s.X, s.Y) == cell) Baskin.CellAt(B, s.X, s.Y).O = null;
                B.Collateral = 1;   // kurulum: bir istasyon yıkıldı
                FacilityMovesTestKit.Republish(source);
                Assert.AreEqual(3, source.Current.Stations.Length, "yıkılan listeden çıkmaz");
                Assert.AreEqual(cell, source.Current.Stations.Single(s => s.Broken).Cell, "yıkılan istasyon");
                Assert.AreEqual(sim.S.Trust - sim.B.liberationTrustPerCivilian, source.Current.Trust, "yıkılan istasyonun güven bedeli");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
