using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E2 2c (K25, S-E2-1): KURTARILAN BÖLGELER panosunun on iki sabit yuvası. Her yuvada simülasyonun bölge sırasıyla bir bölge:
    /// özgür değilse fiş (ad), özgürse büyük kart (ad, V.###), ikisi de yuvanın raptiyesinde; kurşun kalem notu hiç gösterilmez; sayaç özgür bölge sayısı;
    /// üzerine gelme satırı yeni tablo satırı. Bağlayıcının verisi (<see cref="SiginakDesk.FreedBoardData"/>) simülasyonu yalnız okur.
    /// </summary>
    public sealed class FreedRegionsBoardTests
    {
        GameObject root;

        [TearDown]
        public void Clean()
        {
            if (root != null) Object.DestroyImmediate(root);
            Loc.SetLanguage(Loc.Turkish);
        }

        static TextMeshPro Text(Transform parent, string name)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            return t;
        }

        FreedRegionsBoard Make(int count, out TextMeshPro counter, out DeskTarget target)
        {
            root = new GameObject("Freed board");
            root.AddComponent<BoxCollider>();
            target = root.AddComponent<DeskTarget>();
            var board = root.AddComponent<FreedRegionsBoard>();
            counter = Text(root.transform, "TXT_Count");
            var so = new SerializedObject(board);
            so.FindProperty("count").objectReferenceValue = counter;
            so.FindProperty("target").objectReferenceValue = target;
            var slots = so.FindProperty("slots");
            slots.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                var slot = new GameObject("Slot " + (i + 1)).transform;
                slot.SetParent(root.transform, false);
                var card = new GameObject("Card").transform; card.SetParent(slot, false);
                var strip = new GameObject("Fiş").transform; strip.SetParent(slot, false);
                var next = new GameObject("Next").transform; next.SetParent(slot, false);
                var pin = new GameObject("SlotPin").transform; pin.SetParent(root.transform, false);
                var e = slots.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("card").objectReferenceValue = card;
                e.FindPropertyRelative("name").objectReferenceValue = Text(card, "TXT_Region");
                e.FindPropertyRelative("shift").objectReferenceValue = Text(card, "TXT_Shift");
                e.FindPropertyRelative("strip").objectReferenceValue = strip.gameObject;
                e.FindPropertyRelative("stripName").objectReferenceValue = Text(strip, "TXT_Name");
                e.FindPropertyRelative("next").objectReferenceValue = next.gameObject;
                e.FindPropertyRelative("nextName").objectReferenceValue = Text(next, "TXT_Note");
                e.FindPropertyRelative("emptyPin").objectReferenceValue = pin.gameObject;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return board;
        }

        static FreedRegionsBoard.Slot[] Slots(FreedRegionsBoard b) =>
            (FreedRegionsBoard.Slot[])typeof(FreedRegionsBoard).GetField("slots", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(b);

        static List<FreedRegionsBoard.RegionCardData> Twelve(params int[] freed) =>
            Enumerable.Range(0, 12).Select(i => new FreedRegionsBoard.RegionCardData("B" + i, freed.Contains(i), freed.Contains(i) ? 10 + i : 0)).ToList();

        [Test]
        public void Show_TwelveFixedSlots_FreedStamped_OthersOnStrips()
        {
            var board = Make(12, out var counter, out var target);
            board.Show(Twelve(1, 7), false);
            var slots = Slots(board);
            Assert.AreEqual("02", counter.text, "sayaç özgür bölge sayısı");
            for (int i = 0; i < 12; i++)
            {
                bool freed = i == 1 || i == 7;
                Assert.AreEqual(freed, slots[i].card.gameObject.activeSelf, "kart " + i);
                Assert.AreEqual(!freed, slots[i].strip.activeSelf, "fiş " + i);
                Assert.IsTrue(slots[i].emptyPin.activeSelf, "yuvanın raptiyesi (fiş de kart da onda) " + i);
                Assert.IsFalse(slots[i].next.activeSelf, "kurşun kalem notu gösterilmez " + i);
                Assert.AreEqual("B" + i, slots[i].stripName.text, "yuva " + i + " hep aynı bölge (simülasyon sırası)");
            }
            Assert.AreEqual("B1", slots[1].name.text);
            Assert.AreEqual("V.011", slots[1].shift.text);
            Assert.AreEqual("V.017", slots[7].shift.text);
            Assert.AreEqual("On iki bölgenin kartı; özgür olanlar damgalı.", target.Line, "yeni üzerine gelme satırı (S-E2-9)");

            // Özgürlüğünü kaybeden bölge fişine döner (oyun dışı: canlandırmasız), sayaç düşer
            board.Show(Twelve(7), true);
            Assert.IsFalse(slots[1].card.gameObject.activeSelf);
            Assert.IsTrue(slots[1].strip.activeSelf);
            Assert.AreEqual("01", counter.text);
        }

        [Test]
        public void Show_FewerRegionsThanSlots_EmptySlotsHidden_English()
        {
            Loc.SetLanguage(Loc.English, Loc.ParseTable(System.IO.File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English]);
            var board = Make(12, out var counter, out var target);
            var five = Enumerable.Range(0, 5).Select(i => new FreedRegionsBoard.RegionCardData("R" + i, i == 0, 3)).ToList();
            board.Show(five, false);
            var slots = Slots(board);
            Assert.AreEqual("01", counter.text);
            Assert.AreEqual("S.003", slots[0].shift.text, "EN damga S.###");
            for (int i = 5; i < 12; i++)
            {
                Assert.IsFalse(slots[i].card.gameObject.activeSelf || slots[i].strip.activeSelf || slots[i].emptyPin.activeSelf, "boş yuva " + i);
                Assert.IsFalse(slots[i].next.activeSelf);
            }
            Assert.AreEqual("A card for each of the twelve regions; freed ones are stamped.", target.Line);
            board.Show(null, false);
            Assert.AreEqual("00", counter.text);
            Assert.IsTrue(slots.All(s => !s.strip.activeSelf && !s.card.gameObject.activeSelf));
        }

        /// <summary>Bağlayıcının verisi: <c>Liberation.Regions</c> sırasıyla bütün bölgeler, özgürlük ve vardiya simülasyondan; okumak durumu değiştirmez.</summary>
        [Test]
        public void FreedBoardData_AllRegionsInSimulationOrder_ReadOnly()
        {
            var sim = LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false });
            var lib = sim.S.Liberation;
            if (lib.Regions.Count == 0) Assert.Ignore("harekât yok");
            var region = lib.Regions[2];
            foreach (var s in region.Sectors) { s.Captured = true; s.CapturedDay = 6; }
            string State() => sim.S.Day + "|" + lib.CurrentRegion + "|" + string.Join(",", lib.Regions.Select(r => r.Id + ":" + string.Join("", r.Sectors.Select(x => x.Captured ? x.CapturedDay.ToString() : "-"))));
            string before = State();
            var data = SiginakDesk.FreedBoardData(sim);
            Assert.AreEqual(before, State(), "yalnız okur");
            Assert.AreEqual(lib.Regions.Count, data.Count);
            for (int i = 0; i < data.Count; i++)
            {
                Assert.AreEqual(DeskText.Upper(sim.RegionName(lib.Regions[i].Id)), data[i].Name, "sıra " + i);
                Assert.AreEqual(lib.Regions[i].Completed, data[i].Freed);
            }
            Assert.IsTrue(data[2].Freed);
            Assert.AreEqual(7, data[2].Shift, "en geç ele geçirilen gün + 1");
        }
    }
}
