using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk.Tests
{
    /// <summary>Sığınak Aşama 4: sayaç çarkları, teleks, sayılı gerekçeler, şalter ve sahne bağlantıları.</summary>
    public class SiginakDeskTests
    {
        static readonly int StId = Shader.PropertyToID("_BaseMap_ST");

        static Simulation NewLiberation() => LegacySimulation.NewGame(731, new Balance { shelterEventsEnabled = false });

        static CounterWheel Wheel(GameObject parent)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.transform.SetParent(parent.transform);
            return q.AddComponent<CounterWheel>();
        }

        static float OffsetY(CounterWheel w)
        {
            var block = new MaterialPropertyBlock();
            w.GetComponent<Renderer>().GetPropertyBlock(block);
            return block.GetVector(StId).w;
        }

        [Test]
        public void CounterWheel_OffsetFollowsReadmeFormula()
        {
            var go = new GameObject("Wheel");
            try
            {
                var w = Wheel(go);
                for (int d = 0; d < 10; d++)
                {
                    w.Set(d);
                    Assert.AreEqual(1 - (d + 1) / 11f, OffsetY(w), 1e-5f, "rakam " + d);
                    Assert.AreEqual(d, w.Digit);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CounterModule_ShowsFlooredIntegerAndClamps()
        {
            // Sayaç rayı (22 Aralık 2026): onda bir çarkı FON'la birlikte kalktı; bütün sayaçlar tam sayı, aşağı yuvarlanır
            var go = new GameObject("Module");
            try
            {
                var wheels = new[] { Wheel(go), Wheel(go), Wheel(go) };
                var module = go.AddComponent<CounterModule>();
                module.Configure(wheels, null, null);
                Assert.AreEqual(999, module.Max, 1e-9, "üç hane: en çok 999");
                module.Show(62.04, null, false);
                Assert.AreEqual("062", string.Concat(wheels.Select(w => w.Digit)));
                module.Show(52.5, null, false);
                Assert.AreEqual("052", string.Concat(wheels.Select(w => w.Digit)), "aşağı yuvarlanır");
                module.Show(12345, null, false);
                Assert.AreEqual("999", string.Concat(wheels.Select(w => w.Digit)));
                module.Show(-3, null, false);
                Assert.AreEqual("000", string.Concat(wheels.Select(w => w.Digit)));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TelexFeed_CodesCountPerShiftAndRestoreContinues()
        {
            var go = new GameObject("Telex");
            try
            {
                var feed = go.AddComponent<TelexFeed>();
                Assert.AreEqual("014/01", feed.Post(14, "A", "x", TelexKind.Done).code);
                Assert.AreEqual("014/02", feed.Post(14, "B", "y", TelexKind.Failed).code);
                Assert.AreEqual("015/01", feed.Post(15, "C", "z", TelexKind.Info).code, "yeni vardiyada sayaç baştan");
                for (int i = 0; i < 40; i++) feed.Post(15, "D", "n", TelexKind.Info);
                Assert.AreEqual(30, feed.Lines.Count, "son 30 satır");
                var saved = feed.Lines.ToList();
                feed.Clear();
                Assert.AreEqual(0, feed.Lines.Count);
                feed.Restore(saved);
                Assert.AreEqual("015/42", feed.Post(15, "E", "m", TelexKind.Info).code, "kayıttan devamda sayaç sürer");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>PROMPT Aşama 4 kabulü: yapılamayan eylem teleksten gerekçeyle ve sayıyla basılır.</summary>
        [Test]
        public void TelexReasons_IncludeNeededAndHeldAmounts()
        {
            var sim = NewLiberation();
            sim.Shelter.Materials = 5;
            var cost = ShelterLogic.UpgradeCost(sim.Shelter, ShelterLogic.Infirmary, sim.B);
            string why = TelexReasons.Upgrade(sim, ShelterLogic.Infirmary);
            StringAssert.Contains(DeskFormat.Number(cost.Materials, 0), why);
            StringAssert.Contains(Loc.F("{0}: malzeme yetersiz ({1} gerekli / {2} var)", Loc.F("{0} onarımı", ShelterLogic.RoomName(ShelterLogic.Infirmary)),
                DeskFormat.Number(cost.Materials, 0), DeskFormat.Number(5, 0)), why);

            Assert.IsNull(TelexReasons.Raid(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id), "yapılabilir emir için gerekçe yok");
        }

        [Test]
        public void ShiftSwitch_TwoStepsAndCancel()
        {
            var go = new GameObject("Switch");
            try
            {
                var sw = go.AddComponent<ShiftSwitch>();
                int armed = 0, thrown = 0, cancelled = 0;
                sw.Armed += () => armed++; sw.Thrown += () => thrown++; sw.Cancelled += () => cancelled++;
                sw.Press();
                Assert.AreEqual(ShiftSwitch.State.CoverOpen, sw.Current);
                Assert.IsTrue(sw.Cancel());
                Assert.AreEqual(ShiftSwitch.State.Idle, sw.Current);
                Assert.IsFalse(sw.Cancel(), "kapalı kapakta Esc ayarlara kalır");
                sw.Press(); sw.Press();
                Assert.AreEqual(ShiftSwitch.State.Thrown, sw.Current);
                Assert.AreEqual((2, 1, 1), (armed, thrown, cancelled));
                sw.Press();
                Assert.AreEqual(1, thrown, "kol inikken yeni basış yok sayılır");
                sw.Release();
                sw.SetDisabled(true, "baskın");
                sw.Press();
                Assert.AreEqual(ShiftSwitch.State.Disabled, sw.Current);
                Assert.AreEqual(2, armed);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DeskGameScene_CounterBankHasFiveDialsInOrder()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var bank = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CounterBank>(true)).Single();
                var modules = new SerializedObject(bank).FindProperty("modules");
                Assert.AreEqual(System.Enum.GetValues(typeof(CounterBank.Slot)).Length, modules.arraySize);
                // Revizyon 3: tekerler sayaç rafı modelinin tamburları. Rev6 Aşama 3: etiketler modelin TXT_Label_0–5 yuvalarından
                // sayaç plakalarına (CounterPlate) taşındı; yuvalar boş ve çevrilmezdi. Ek 4 · E3 plaka (geliştiricinin 3 Aralık talimatı "sarı
                // eski isim etiketlerini sil"): boş yuvalar DeskGame örneğinden kaldırıldı (eski pirinç şeritler gövde mesh'inden de silindi).
                // Sayaç rayı (22 Aralık 2026): FON kalktı, beş sayaç; modelde ad şeridi ve TXT_Label yuvası hiç yok
                Assert.AreEqual(5, modules.arraySize, "beş sayaç");
                Assert.AreEqual(modules.arraySize, bank.PlateCount, "her sayaca bir plaka");
                var rack = bank.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "CounterRack");
                var digits = new[] { 3, 2, 3, 2, 2 };
                var axes = new[] { -0.6304f, -0.3152f, 0, 0.3152f, 0.6304f };
                var bound = new System.Collections.Generic.HashSet<CounterWheel>();
                float last = float.NegativeInfinity;
                for (int i = 0; i < modules.arraySize; i++)
                {
                    var module = (CounterModule)modules.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(module, "sayaç " + i);
                    var wheels = new SerializedObject(module).FindProperty("wheels");
                    Assert.AreEqual(digits[i], wheels.arraySize, module.name + " hane sayısı");
                    for (int k = 0; k < wheels.arraySize; k++)
                    {
                        var w = (CounterWheel)wheels.GetArrayElementAtIndex(k).objectReferenceValue;
                        Assert.IsNotNull(w, module.name + " çark " + k);
                        Assert.AreEqual("Wheel_" + i + "_" + k, w.name, module.name + " çarkı modelin sırasıyla");
                        Assert.IsNotNull(new SerializedObject(w).FindProperty("drum").objectReferenceValue, w.name + " tamburu");
                        Assert.IsTrue(bound.Add(w), w.name + " tek modülde");
                    }
                    var first = (CounterWheel)wheels.GetArrayElementAtIndex(0).objectReferenceValue;
                    var middle = (CounterWheel)wheels.GetArrayElementAtIndex(1).objectReferenceValue;
                    Assert.AreEqual(axes[i], rack.transform.InverseTransformPoint(middle.transform.position).x, 2e-4f, module.name + " ekseni (Wheel_i_1)");
                    var plate = bank.Plate((CounterBank.Slot)i);
                    Assert.IsNotNull(plate, module.name + " plakası");
                    var label = plate.Label;
                    Assert.IsNotNull(label, module.name + " plakasının yazısı");
                    Assert.IsNotNull(label.GetComponent<DeskLocText>(), module.name + " plakasının yazısı çevrilir");
                    Assert.IsNull(rack.Slot("TXT_Label_" + i), "eski yazı yuvası TXT_Label_" + i + " kaldırıldı (E3 plaka)");
                    Assert.IsFalse(rack.GetComponentsInChildren<Transform>(true).Any(c => c.name == "TXT_Label_" + i), "TXT_Label_" + i + " sahnede yok");
                    float x = rack.transform.InverseTransformPoint(first.transform.position).x;
                    // Plaka ve fark fişi modülün ekseninde (PROMPT §2: −0,6304 … 0,6304); sayaçlar soldan sağa sırayla
                    Assert.AreEqual(axes[i], rack.transform.InverseTransformPoint(plate.transform.position).x, 2e-4f, module.name + " plakası");
                    Assert.IsNotNull(module.Slip, module.name + " fişi");
                    Assert.AreEqual(axes[i], rack.transform.InverseTransformPoint(module.Slip.transform.position).x, 2e-4f, module.name + " fişi");
                    Assert.Greater(x, last, module.name);
                    last = x;
                }
                Assert.AreEqual(bound.Count, rack.GetComponentsInChildren<CounterWheel>(true).Length, "rafta modülsüz çark yok (FON'un çarkları gitti)");
                Assert.AreEqual(12, bound.Count, "on iki çark");
                Assert.IsFalse(bank.GetComponentsInChildren<DeskLocText>(true).Any(t => t.Source == "FON"), "rayda FON yazısı yok");
                var sources = new[] { "VARDİYA", "ERZAK", "HAMMADDE", "ÖZGÜR BÖLGE", "GÜVEN" };
                for (int i = 0; i < sources.Length; i++)
                    Assert.AreEqual(sources[i], bank.Plate((CounterBank.Slot)i).Label.GetComponent<DeskLocText>().Source, "plaka " + (CounterBank.Slot)i);
                Assert.AreEqual("GÜVEN", bank.Plate(CounterBank.Slot.Trust).Label.GetComponent<DeskLocText>().Source);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void AlarmPanel_LightsNearThresholdAndBlinksOnLastStep()
        {
            Assert.AreEqual(0, AlarmPanel.LevelFor(0, 10, 3));
            Assert.AreEqual(0, AlarmPanel.LevelFor(6.9, 10, 3));
            Assert.AreEqual(1, AlarmPanel.LevelFor(7, 10, 3));
            Assert.AreEqual(1, AlarmPanel.LevelFor(8.95, 10, 3), "gösterilen değer aşağı yuvarlanır");
            Assert.AreEqual(2, AlarmPanel.LevelFor(9, 10, 3));
        }

        [Test]
        public void DeskGameScene_AlarmPanelIsWired()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var desk = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SiginakDesk>(true)).Single();
                var panel = new SerializedObject(desk).FindProperty("alarm").objectReferenceValue as AlarmPanel;
                Assert.IsNotNull(panel, "masa alarm panosuna bağlı");
                var so = new SerializedObject(panel);
                foreach (var field in new[] { "counter", "beacon", "lampOn", "lampOff", "target" })
                    Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field);
                var board = panel.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "AlarmBoard");
                Assert.AreEqual("YZ ALARMI", board.Slot("TXT_Title").Text.GetComponent<DeskLocText>().Source);
                Assert.Greater(panel.GetComponent<BoxCollider>().size.sqrMagnitude, 0, "üzerine gelince açıklama için çarpıştırıcı");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>DeskGame klavye tuşu yazmaz: kısayollar çalışır ama ekranda “Enter”, “Esc”, “Home”… gibi ipucu yok.</summary>
        [Test]
        public void DeskGameScene_ShowsNoKeyboardHints()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var keys = new[] { "Enter", "Esc", "Tab", "Home", "Boşluk", "Space", "←", "→" };
                var roots = scene.GetRootGameObjects();
                // Tuş fişi yalnız kısayolu boş DeskButton'larda kalır (orada hiç görünmez)
                foreach (var chip in roots.SelectMany(g => g.GetComponentsInChildren<KeyChipView>(true)))
                {
                    var button = chip.GetComponentInParent<DeskButton>(true);
                    Assert.IsNotNull(button, chip.name + " tuş fişi");
                    Assert.IsEmpty(new SerializedObject(button).FindProperty("shortcut").stringValue, button.name + " kısayol yazıyor");
                }
                foreach (var text in roots.SelectMany(g => g.GetComponentsInChildren<TMPro.TMP_Text>(true)))
                {
                    string t = text.text.Trim();
                    if (text.transform.parent != null && text.transform.parent.GetComponent<UnityEngine.UI.Button>() != null && (t == "←" || t == "→")) continue;
                    Assert.IsFalse(keys.Contains(t), text.name + " tuş yazıyor: " + t);
                    StringAssert.DoesNotContain("Enter ·", t, text.name);
                }
                foreach (var plaque in roots.SelectMany(g => g.GetComponentsInChildren<SettingsPlaque>(true)))
                    Assert.IsNull(new SerializedObject(plaque).FindProperty("key"), "plakada tuş alanı yok");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void DeskGameScene_DeskControlsAreWired()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var desk = roots.SelectMany(g => g.GetComponentsInChildren<SiginakDesk>(true)).Single();
                var so = new SerializedObject(desk);
                foreach (var f in new[] { "game", "surface", "rig", "settings", "view", "counters", "rail", "shiftSwitch", "telex", "hope", "shelfTarget",
                             "trayTarget", "telexTarget", "plaque", "door", "freedBoard", "tally" })
                    Assert.IsNotNull(so.FindProperty(f)?.objectReferenceValue, f);
                // Rev6 Aşama 3: üst kenar satırı (EdgeLine) silindi; alt teleks şeridi kalıcı ve teleks akışına bağlı
                Assert.IsNull(so.FindProperty("edge"), "masada kenar satırı alanı yok");
                var telexFeed = (TelexFeed)so.FindProperty("telex").objectReferenceValue;
                Assert.IsNotNull(new SerializedObject(telexFeed).FindProperty("strip").objectReferenceValue, "teleks akışı şeride bağlı");
                Assert.AreEqual(12, ((FreedRegionsBoard)so.FindProperty("freedBoard").objectReferenceValue).Count, "her bölgeye bir kart yuvası");
                // Ek 4 · E2 2c (K25): her yuvada özgür kart (ad, damga) ve özgür olmayan bölgenin fişi (ad), fişin raptiyesi
                var freedSlots = new SerializedObject(so.FindProperty("freedBoard").objectReferenceValue).FindProperty("slots");
                for (int i = 0; i < freedSlots.arraySize; i++)
                    foreach (var f in new[] { "card", "name", "shift", "strip", "stripName", "emptyPin" })
                        Assert.IsNotNull(freedSlots.GetArrayElementAtIndex(i).FindPropertyRelative(f).objectReferenceValue, "yuva " + (i + 1) + ": " + f);

                var surface = roots.SelectMany(g => g.GetComponentsInChildren<LiberationDeskView>(true)).Single();
                var sv = new SerializedObject(surface);
                Assert.AreSame(desk, sv.FindProperty("siginak").objectReferenceValue);
                Assert.IsNotNull(sv.FindProperty("telex").objectReferenceValue);

                var room = desk.transform.parent.gameObject;
                // SIĞINAK · KAPI · MASA; dikkat parçaları (halka, fiş) yalnız kapı tuşunda, yanan mücevher üçünde (SIĞINAK ve MASA odanın tek işaretiyle). Tuş başlığında
                // tuş adı yerine istasyonun simgesi (aydınlatılan saydam dörtgen, çarpıştırıcısız)
                var rail = room.GetComponentInChildren<StationKeyRail>(true);
                Assert.AreEqual(3, rail.Count);
                var railModel = rail.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "KeyRail");
                Assert.Less(railModel.GetComponentInChildren<MeshRenderer>().bounds.size.x, 1f, "ray üç düğmeye göre daraltılmış");
                Assert.AreEqual(rail[1].transform.localPosition.x - rail[0].transform.localPosition.x,
                    rail[2].transform.localPosition.x - rail[1].transform.localPosition.x, 1e-4f, "düğmeler eşit aralıkta");
                var icons = new[] { "tx_keyIcon_shelter", "tx_keyIcon_door", "tx_keyIcon_desk" };   // Revizyon 3: krem karo, koyu çizgi
                for (int i = 0; i < rail.Count; i++)
                {
                    var ks = new SerializedObject(rail[i]);
                    Assert.IsNotNull(ks.FindProperty("jewelAttention").objectReferenceValue, rail[i].name);
                    Assert.AreEqual(i == StationKeyRail.Door, ks.FindProperty("attentionTag").objectReferenceValue != null, rail[i].name + " dikkat fişi");
                    var cap = (Transform)ks.FindProperty("cap").objectReferenceValue;
                    Assert.IsEmpty(cap.GetComponentsInChildren<TMPro.TMP_Text>(true), rail[i].name + " başlığında yazı yok");
                    // Revizyon 3: simge kapak modelinin ikon yuvasındaki opak karo malzemesi
                    var capRenderer = cap.GetComponent<MeshRenderer>();
                    Assert.IsTrue(capRenderer.sharedMaterials.Any(m => m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null
                        && m.GetTexture("_BaseMap").name == icons[i]), rail[i].name);
                    Assert.IsNull(cap.GetComponent<Collider>());
                }
                foreach (var target in room.GetComponentsInChildren<DeskTarget>(true))
                    Assert.Greater(target.GetComponent<BoxCollider>().size.sqrMagnitude, 0, target.name + " çarpıştırıcısı boş");
                // Ekran katmanı Overlay; harita fişleri (Aşama 5) ayrı World Space canvas'lardır
                var hud = room.GetComponentInChildren<HoverTag>(true).GetComponent<Canvas>();
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, hud.renderMode);

                var physics = roots.SelectMany(g => g.GetComponentsInChildren<PhysicsRaycaster>(true)).Single();
                Assert.IsTrue(physics.enabled, "odadaki hedefler için fizik ışını açık");
                // Baskında oda kamerası kapalıyken ışını açık kalırsa tahtanın parçaları "arayüz" sayılır, karelere tıklanamaz
                var launcher = roots.SelectMany(g => g.GetComponentsInChildren<Corrigible.Game.Raid.RaidLauncher>(true)).Single();
                var hidden = new SerializedObject(launcher).FindProperty("hideDuringRaid");
                Assert.IsTrue(Enumerable.Range(0, hidden.arraySize).Any(i => hidden.GetArrayElementAtIndex(i).objectReferenceValue == physics),
                    "odanın fizik ışını baskın sürerken kapanır");
                Assert.IsFalse(roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name == "LiberationHudCanvas"),
                    "eski HUD ve alt çubuk kaldırıldı (Aşama 10)");
                Assert.IsFalse(room.transform.Find("Hope marks/Child drawing").gameObject.activeSelf, "umut işaretleri açılışta gizli");
                // Revizyon 2: ikinci kupa harekât izlerine geçti (V.016'dan)
                Assert.IsFalse(room.transform.Find("Campaign wear/Second mug").gameObject.activeSelf, "harekât izleri açılışta gizli");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
