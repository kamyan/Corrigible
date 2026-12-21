using System;
using System.IO;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Serbest kart yerleşimi yalnız sunumdur; simülasyondan ve gerçek oyuncu klasöründen ayrıdır.</summary>
    public sealed class PlanningBoardLayoutTests
    {
        const string StorageKey = "Corrigible.TestStorage";
        string previousStorage, directory;

        [SetUp]
        public void IsolateStorage()
        {
            previousStorage = SessionState.GetString(StorageKey, "");
            directory = Path.Combine(Path.GetTempPath(), "Corrigible-BoardLayout-" + Guid.NewGuid().ToString("N"));
            SessionState.SetString(StorageKey, directory);
        }

        [TearDown]
        public void RestoreStorage()
        {
            if (string.IsNullOrEmpty(previousStorage)) SessionState.EraseString(StorageKey);
            else SessionState.SetString(StorageKey, previousStorage);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void DiskRoundTrip_KeepsFreeCoordinatesAndEquipmentOffset_WithoutChangingTheSimulation()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            var layout = new PlanningBoardLayout();
            layout.Entries.Add(new PlanningBoardPlacement { Key = "0:sakin-1", Position = new Vector2(125.5f, -83.75f) });
            layout.Entries.Add(new PlanningBoardPlacement { Key = "1:esya-1", OwnerId = "sakin-1", Position = new Vector2(38.25f, -41.5f) });

            PlanningBoardLayoutStore.Save(sim.Record, layout);
            Assert.AreEqual(Path.Combine(directory, PlanningBoardLayoutStore.FileName), PlanningBoardLayoutStore.FilePath);
            Assert.IsTrue(File.Exists(PlanningBoardLayoutStore.FilePath));
            Assert.IsFalse(File.Exists(PlanningBoardLayoutStore.FilePath + ".writing"));
            var loaded = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(sim.Record.seed, loaded.Seed);
            Assert.AreEqual(2, loaded.Entries.Count);
            Assert.AreEqual(layout.Entries[0].Position, loaded.Entries[0].Position, "Kartın kesirli konumu ızgaraya yuvarlanmamalı.");
            Assert.AreEqual("sakin-1", loaded.Entries[1].OwnerId);
            Assert.AreEqual(layout.Entries[1].Position, loaded.Entries[1].Position, "Bağlı eşyanın kişi üzerindeki görsel ofseti korunmalı.");
            Assert.IsNull(PlanningBoardLayoutStore.Load(Simulation.NewGame(80, new Balance { shelterEventsEnabled = false }).Record), "Başka harekâtın konumları yüklenmemeli.");
            Assert.AreEqual(commands, sim.Record.commands.Count, "Yerleşim yeni oyuncu komutu üretmemeli.");
            Assert.AreEqual(rng, sim.S.Rng.State, "Dosya okuma/yazma oyun rastgeleliğini tüketmemeli.");
        }

        /// <summary>
        /// Sürüm 2 (PLAN §1.7, eleştiri 14): fiş yerleri pano mm ve açıyla, anahtar <c>production:&lt;tür&gt;:&lt;k&gt;</c>; depoya geri alınan
        /// fişin yeri silinir, sonrakiler birer sıra kayar; eğitim konusu saklanır. Diskten dönüşte hepsi aynı, simülasyon değişmez.
        /// </summary>
        [Test]
        public void V2RoundTrip_KeepsChipPosesAnglesAndTrainingTopic_AfterUnstageCompaction()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;

            var ui = new BoardUiState { TrainingTopic = "cook" };
            ui.SetChipPose(BoardUiState.ChipId("metal", 0), new Vector3(612.25f, 318.5f, -7.5f));
            ui.SetChipPose(BoardUiState.ChipId("metal", 1), new Vector3(655.75f, 330.125f, 4.25f));
            ui.SetChipPose(BoardUiState.ChipId("metal", 2), new Vector3(701.5f, 322f, 11f));
            ui.SetChipPose(BoardUiState.ChipId("devre", 0), new Vector3(780.5f, 341.25f, -2f));
            // metal:1 depoya geri alındı (board_stage 3 → 2): metal:2'nin yeri metal:1'e kayar
            ui.RemoveChip("metal", 1, 3);
            Assert.AreEqual(3, ui.ChipPoses.Count);
            Assert.AreEqual(new Vector3(701.5f, 322f, 11f), ui.ChipPose(BoardUiState.ChipId("metal", 1)), "Sonraki fiş yerinde kalmalı.");
            Assert.IsNull(ui.ChipPose(BoardUiState.ChipId("metal", 2)));

            var layout = new PlanningBoardLayout();
            layout.Entries.Add(new PlanningBoardPlacement { Key = "0:sakin-1", Position = new Vector2(1, 2) });   // sürüm 1 artığı
            PlanningBoardLayoutStore.Capture(ui, layout);
            Assert.AreEqual(3, layout.Entries.Count, "Yerleşim yalnız fiş yerlerinden kurulur.");
            Assert.IsTrue(layout.Entries.TrueForAll(e => e.Key.StartsWith("production:", StringComparison.Ordinal)));
            PlanningBoardLayoutStore.Save(sim.Record, layout);
            StringAssert.Contains("\"Version\":" + PlanningBoardLayoutStore.CurrentVersion, File.ReadAllText(PlanningBoardLayoutStore.FilePath));

            var loaded = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(PlanningBoardLayoutStore.CurrentVersion, loaded.Version);
            Assert.AreEqual("cook", loaded.TrainingTopic);
            var back = new BoardUiState { SelectedId = "sakin-1" };
            PlanningBoardLayoutStore.Apply(loaded, back);
            Assert.IsNull(back.SelectedId, "Seçim dosyaya girmez; yükleme sıfırlar.");
            Assert.AreEqual("cook", back.TrainingTopic);
            CollectionAssert.AreEquivalent(ui.ChipPoses, back.ChipPoses, "Fiş yeri ve açısı kesirleriyle korunmalı.");
            Assert.AreEqual(new Vector3(612.25f, 318.5f, -7.5f), back.ChipPose("chip:metal:0"));
            Assert.AreEqual(new Vector3(780.5f, 341.25f, -2f), back.ChipPose("chip:devre:0"));

            Assert.IsNull(PlanningBoardLayoutStore.Load(Simulation.NewGame(80, new Balance { shelterEventsEnabled = false }).Record), "Başka harekâtın yerleşimi yüklenmemeli.");
            Assert.AreEqual(commands, sim.Record.commands.Count, "Yerleşim komut üretmemeli.");
            Assert.AreEqual(rng, sim.S.Rng.State, "Yerleşim oyun rastgeleliğini tüketmemeli.");
        }

        /// <summary>
        /// Sürüm 1 dosyası (sürüm alanı yok): tohum denetimi kalır; tuval birimli <c>production:*</c> girdileri okunmaz; eğitim konusu
        /// yoktur ("tek"). Geçersiz konu ve bilinmeyen fiş anahtarı da sunuma girmez.
        /// </summary>
        [Test]
        public void V1File_IgnoresCanvasProductionEntries_AndKeepsSeedCheck()
        {
            var record = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false }).Record;
            string seed = record.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(directory);
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Seed\":" + seed + ",\"Entries\":[" +
                "{\"Key\":\"production:metal\",\"OwnerId\":\"\",\"Position\":{\"x\":540.0,\"y\":345.0}}," +
                "{\"Key\":\"production:devre:0\",\"OwnerId\":\"\",\"Position\":{\"x\":-120.0,\"y\":80.0}}," +
                "{\"Key\":\"0:sakin-1\",\"OwnerId\":\"\",\"Position\":{\"x\":12.5,\"y\":-3.0}}]}");

            var loaded = PlanningBoardLayoutStore.Load(record);
            Assert.IsNotNull(loaded, "Tohumu tutan sürüm 1 dosyası okunur.");
            Assert.AreEqual(PlanningBoardLayoutStore.CurrentVersion, loaded.Version, "Okunan dosya bellekte güncel sürüme geçer.");
            Assert.AreEqual(1, loaded.Entries.Count);
            Assert.AreEqual("0:sakin-1", loaded.Entries[0].Key);
            Assert.IsNull(loaded.TrainingTopic);
            var ui = new BoardUiState { TrainingTopic = "emp" };
            PlanningBoardLayoutStore.Apply(loaded, ui);
            Assert.AreEqual("tek", ui.TrainingTopic);
            Assert.IsEmpty(ui.ChipPoses, "Tuval birimli eski fiş yerleri pano mm sayılmamalı.");

            File.WriteAllText(PlanningBoardLayoutStore.FilePath, "{\"Seed\":" + (record.seed + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"Entries\":[]}");
            Assert.IsNull(PlanningBoardLayoutStore.Load(record), "Başka tohumun sürüm 1 dosyası yüklenmemeli.");

            var odd = new PlanningBoardLayout { Version = PlanningBoardLayoutStore.CurrentVersion, TrainingTopic = "uçuş" };
            odd.Entries.Add(new PlanningBoardPlacement { Key = "production:altin:0", Position = new Vector2(500, 300) });
            odd.Entries.Add(new PlanningBoardPlacement { Key = "production:metal:x", Position = new Vector2(500, 300) });
            odd.Entries.Add(new PlanningBoardPlacement { Key = "production:kumas:3", Position = new Vector2(600.5f, 310), Angle = 9 });
            PlanningBoardLayoutStore.Apply(odd, ui);
            Assert.AreEqual("tek", ui.TrainingTopic);
            Assert.AreEqual(1, ui.ChipPoses.Count);
            Assert.AreEqual(new Vector3(600.5f, 310, 9), ui.ChipPose("chip:kumas:3"));
        }

        /// <summary>
        /// Sürüm 6 (Ek5-F6; sürüm 5 ve 4'ün biçimi, Rev6 A3 · K4; sürüm 3'ün alanları, Aşama 5 · PLAN §1.15, E22): defter açılımı, formdaki tarif kartının yeri
        /// (<c>recipe:&lt;iş emri&gt;</c>) ve yeni ürünün durumu diskten aynı döner. Sürüm 2 dosyası hatasız okunur, eğitim konusu korunur;
        /// pano büyüyüp iş emri yuvalı olduğu için eski fiş yerleri atılır. Sürüm 1'in tuval birimli fiş girdileri yine atılır. Simülasyon değişmez.
        /// </summary>
        [Test]
        public void Layout_V4_RoundTrip_OldFilesLoad()
        {
            Assert.AreEqual(6, PlanningBoardLayoutStore.CurrentVersion, "Ek5-F6: sürüm 6 (oyun kaydının sürümü değişmez)");
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            string seed = sim.Record.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);

            // v3 gidiş-dönüş
            var ui = new BoardUiState { TrainingTopic = "craft", BookSpread = 2 };
            ui.SetChipPose(BoardUiState.ChipId("metal", 0), new Vector3(612.25f, 318.5f, -7.5f));
            ui.SetChipPose(BoardUiState.ChipId("kumas", 0), new Vector3(668.5f, 331.75f, 6f));
            ui.NewItem = new NewItemState { Day = 4, Id = "esya-12", Slid = true, Touched = false };
            var layout = new PlanningBoardLayout();
            PlanningBoardLayoutStore.Capture(ui, layout);
            CollectionAssert.AreEqual(new[] { "production:kumas:0", "production:metal:0" },
                layout.Entries.ConvertAll(e => e.Key), "Fişler anahtar sırasıyla; tarif kartının yeri yazılmaz (Ek5-F12a).");
            Assert.AreEqual(2, layout.BookSpread);
            Assert.AreEqual("esya-12", layout.NewItem.Id);
            PlanningBoardLayoutStore.Save(sim.Record, layout);
            string json = File.ReadAllText(PlanningBoardLayoutStore.FilePath);
            StringAssert.Contains("\"Version\":6", json);
            StringAssert.Contains("\"BookSpread\":2", json);

            var back = new BoardUiState { SelectedId = "sakin-1" };
            PlanningBoardLayoutStore.Apply(PlanningBoardLayoutStore.Load(sim.Record), back);
            Assert.IsNull(back.SelectedId);
            Assert.AreEqual("craft", back.TrainingTopic);
            Assert.AreEqual(2, back.BookSpread);
            CollectionAssert.AreEquivalent(ui.ChipPoses, back.ChipPoses);
            Assert.IsNotNull(back.NewItem);
            Assert.AreEqual(4, back.NewItem.Day);
            Assert.AreEqual("esya-12", back.NewItem.Id);
            Assert.IsTrue(back.NewItem.Slid);
            Assert.IsFalse(back.NewItem.Touched);
            Assert.AreNotSame(ui.NewItem, back.NewItem);

            // yeni ürün yoksa dosyada boş kalır ve geri yüklenmez; açılım 0–2'ye kırpılır
            var none = new BoardUiState { BookSpread = 7 };
            var noneLayout = new PlanningBoardLayout();
            PlanningBoardLayoutStore.Capture(none, noneLayout);
            Assert.AreEqual(2, noneLayout.BookSpread);
            Assert.IsNull(noneLayout.NewItem);
            PlanningBoardLayoutStore.Save(sim.Record, noneLayout);
            var noneBack = new BoardUiState { NewItem = new NewItemState { Id = "esya-1" } };
            PlanningBoardLayoutStore.Apply(PlanningBoardLayoutStore.Load(sim.Record), noneBack);
            Assert.IsNull(noneBack.NewItem, "Kimliksiz yeni ürün yok sayılır.");
            Assert.AreEqual(2, noneBack.BookSpread);
            var odd = new PlanningBoardLayout { Version = 3, BookSpread = -4 };
            odd.Entries.Add(new PlanningBoardPlacement { Key = "recipe:", Position = new Vector2(1, 2) });
            PlanningBoardLayoutStore.Apply(odd, noneBack);
            Assert.AreEqual(0, noneBack.BookSpread);
            Assert.IsEmpty(noneBack.ChipPoses, "Tarif anahtarı fiş yeri sayılmaz.");

            // v2 dosyası: konu korunur; fiş yerleri atılır (Rev6 A3 · K4: pano büyüdü, fiş yuvasına oturur); yeni alanlar varsayılan
            Directory.CreateDirectory(directory);
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Version\":2,\"Seed\":" + seed + ",\"TrainingTopic\":\"cook\",\"Entries\":[" +
                "{\"Key\":\"production:metal:0\",\"OwnerId\":\"\",\"Position\":{\"x\":612.5,\"y\":318.0},\"Angle\":-7.5}," +
                "{\"Key\":\"production:devre:1\",\"OwnerId\":\"\",\"Position\":{\"x\":742.25,\"y\":326.0},\"Angle\":3.0}]}");
            var v2 = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.IsNotNull(v2, "Sürüm 2 dosyası hatasız okunur.");
            Assert.AreEqual(6, v2.Version, "Bellekte sürüm 6.");
            Assert.AreEqual(0, v2.Entries.Count, "Sürüm 2'nin fiş yerleri atılır (pano büyüdü).");
            Assert.AreEqual("cook", v2.TrainingTopic, "Sürüm 2'nin eğitim konusu silinmez.");
            var v2ui = new BoardUiState { BookSpread = 1 };
            PlanningBoardLayoutStore.Apply(v2, v2ui);
            Assert.AreEqual("cook", v2ui.TrainingTopic);
            Assert.IsNull(v2ui.ChipPose("chip:metal:0"), "eski fiş yeri yok");
            Assert.IsEmpty(v2ui.ChipPoses);
            Assert.AreEqual(0, v2ui.BookSpread);
            Assert.IsNull(v2ui.NewItem);

            // v1 dosyası: tuval birimli fiş girdileri ve konu yine atılır
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Seed\":" + seed + ",\"TrainingTopic\":\"cook\",\"Entries\":[" +
                "{\"Key\":\"production:metal:0\",\"OwnerId\":\"\",\"Position\":{\"x\":-120.0,\"y\":80.0}}]}");
            var v1 = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.AreEqual(6, v1.Version);
            Assert.IsEmpty(v1.Entries);
            Assert.IsNull(v1.TrainingTopic);

            Assert.AreEqual(commands, sim.Record.commands.Count, "Yerleşim komut üretmez.");
            Assert.AreEqual(rng, sim.S.Rng.State, "Yerleşim RNG çekmez.");
        }

        /// <summary>
        /// Rev6 A3 · K4: sürüm 3 dosyasında fiş (<c>production:</c>) ve tarif kartı (<c>recipe:</c>) yerleri atılır (pano 1430 × 820'ye büyüdü,
        /// iş emri yuvalı); defter açılımı, yeni ürün ve eğitim konusu korunur; öteki girdiler (kişi, eşya) silinmez. Okumak RNG çekmez.
        /// </summary>
        [Test]
        public void V3File_DropsChipAndRecipePoses_KeepsBookSpreadAndNewItem()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            string seed = sim.Record.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(directory);
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Version\":3,\"Seed\":" + seed + ",\"TrainingTopic\":\"cook\",\"BookSpread\":2," +
                "\"NewItem\":{\"Day\":4,\"Id\":\"esya-12\",\"Slid\":true,\"Touched\":false},\"Entries\":[" +
                "{\"Key\":\"production:metal:0\",\"OwnerId\":\"\",\"Position\":{\"x\":612.5,\"y\":318.0},\"Angle\":-7.5}," +
                "{\"Key\":\"recipe:is-3\",\"OwnerId\":\"\",\"Position\":{\"x\":520.5,\"y\":330.25},\"Angle\":-6.0}," +
                "{\"Key\":\"0:sakin-1\",\"OwnerId\":\"\",\"Position\":{\"x\":12.5,\"y\":-3.0}}]}");

            var v3 = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.IsNotNull(v3, "Sürüm 3 dosyası hatasız okunur.");
            Assert.AreEqual(6, v3.Version, "Bellekte sürüm 6.");
            CollectionAssert.AreEqual(new[] { "0:sakin-1" }, v3.Entries.ConvertAll(e => e.Key), "fiş ve tarif kartı yerleri atılır, öteki girdi kalır");
            Assert.AreEqual(2, v3.BookSpread, "defter açılımı korunur");
            Assert.IsNotNull(v3.NewItem, "yeni ürün korunur");
            Assert.AreEqual("esya-12", v3.NewItem.Id);
            Assert.AreEqual("cook", v3.TrainingTopic);
            var ui = new BoardUiState();
            PlanningBoardLayoutStore.Apply(v3, ui);
            Assert.IsEmpty(ui.ChipPoses, "eski fiş yeri uygulanmaz");
            Assert.AreEqual(2, ui.BookSpread);
            Assert.AreEqual("esya-12", ui.NewItem.Id);
            Assert.AreEqual(commands, sim.Record.commands.Count, "Yerleşim komut üretmez.");
            Assert.AreEqual(rng, sim.S.Rng.State, "Yerleşim RNG çekmez.");
        }

        /// <summary>
        /// Ek 4 · E3 11.8 (sürüm 5): pano × 0,918, iç alanın kökeni, k4b'nin formu, 95 × 55 fiş ve formdaki tarif şeridi değişti: sürüm 4 dosyasının fiş
        /// (<c>production:</c>) ve tarif kartı (<c>recipe:</c>) yerleri atılır (v4 göçünün kalıbı); defter açılımı, yeni ürün, eğitim konusu ve öteki
        /// girdiler (kişi, eşya) korunur. Ek5-F6 (sürüm 6): form taşındı, sürüm 5 dosyasında da aynısı; sürüm 6 dosyasının fiş yerleri korunur, tarif kartınınki atılır (Ek5-F12a). Okumak komut yazmaz, RNG çekmez; oyun kaydının sürümü değişmez (o gün 24, Ek5-A4'ten beri 25).
        /// </summary>
        [TestCase(4)]
        [TestCase(5)]
        public void V4V5File_DropsChipAndRecipePoses_V6KeepsChips(int old)
        {
            Assert.AreEqual(6, PlanningBoardLayoutStore.CurrentVersion);
            Assert.AreEqual(27, Corrigible.Core.GameRecord.CurrentVersion, "oyun kaydının sürümü pano yerleşimiyle değişmez (20 Aralık 2026'dan beri 27: tur sınırı yok, telsiz istasyonları)");
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            string seed = sim.Record.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(directory);
            string entries = "\"Entries\":[" +
                "{\"Key\":\"production:metal:0\",\"OwnerId\":\"\",\"Position\":{\"x\":577.0,\"y\":330.0},\"Angle\":-4.0}," +
                "{\"Key\":\"recipe:is-3\",\"OwnerId\":\"\",\"Position\":{\"x\":287.0,\"y\":356.0},\"Angle\":0.0}," +
                "{\"Key\":\"0:sakin-1\",\"OwnerId\":\"\",\"Position\":{\"x\":12.5,\"y\":-3.0}}]}";
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Version\":" + old + ",\"Seed\":" + seed + ",\"TrainingTopic\":\"cook\",\"BookSpread\":1," +
                "\"NewItem\":{\"Day\":6,\"Id\":\"esya-4\",\"Slid\":false,\"Touched\":false}," + entries);
            var v4 = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.IsNotNull(v4, "Sürüm " + old + " dosyası hatasız okunur.");
            Assert.AreEqual(6, v4.Version, "Bellekte sürüm 6.");
            CollectionAssert.AreEqual(new[] { "0:sakin-1" }, v4.Entries.ConvertAll(e => e.Key), "fiş ve tarif kartı yerleri atılır, öteki girdi kalır");
            Assert.AreEqual(1, v4.BookSpread, "defter açılımı korunur");
            Assert.AreEqual("esya-4", v4.NewItem.Id, "yeni ürün korunur");
            Assert.AreEqual("cook", v4.TrainingTopic, "eğitim konusu korunur");
            var ui = new BoardUiState();
            PlanningBoardLayoutStore.Apply(v4, ui);
            Assert.IsEmpty(ui.ChipPoses, "eski fiş yeri uygulanmaz");

            // Sürüm 6 dosyası (tarif kartının yerini yazan son sürümden): fiş yeri korunur, tarif kartınınki atılır (kart formda tek yerde; Ek5-F12a)
            File.WriteAllText(PlanningBoardLayoutStore.FilePath,
                "{\"Version\":6,\"Seed\":" + seed + ",\"TrainingTopic\":\"cook\",\"BookSpread\":1," + entries);
            var v6 = PlanningBoardLayoutStore.Load(sim.Record);
            Assert.AreEqual("cook", v6.TrainingTopic, "eğitim konusu korunur");
            Assert.AreEqual(1, v6.BookSpread, "defter açılımı korunur");
            CollectionAssert.AreEqual(new[] { "production:metal:0", "0:sakin-1" }, v6.Entries.ConvertAll(e => e.Key), "sürüm 6'nın fiş yeri korunur, tarif kartınınki atılır");
            var ui6 = new BoardUiState();
            PlanningBoardLayoutStore.Apply(v6, ui6);
            Assert.AreEqual(new Vector3(577f, 330f, -4f), ui6.ChipPose("chip:metal:0"));
            var rewritten = new PlanningBoardLayout();
            PlanningBoardLayoutStore.Capture(ui6, rewritten);
            CollectionAssert.AreEqual(new[] { "production:metal:0" }, rewritten.Entries.ConvertAll(e => e.Key), "yeniden yazınca tarif girdisi yok");
            Assert.AreEqual(commands, sim.Record.commands.Count, "Yerleşim komut üretmez.");
            Assert.AreEqual(rng, sim.S.Rng.State, "Yerleşim RNG çekmez.");
        }

        [Test]
        public void StorageOverride_DoesNotReadOrOverwriteAnotherSessionsLayout()
        {
            var record = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false }).Record;
            var first = new PlanningBoardLayout();
            first.Entries.Add(new PlanningBoardPlacement { Key = "0:sakin-1", Position = new Vector2(11.5f, 24.25f) });
            PlanningBoardLayoutStore.Save(record, first);
            string firstFile = PlanningBoardLayoutStore.FilePath;
            string firstJson = File.ReadAllText(firstFile);

            SessionState.SetString(StorageKey, Path.Combine(directory, "second-session"));
            Assert.IsNull(PlanningBoardLayoutStore.Load(record));
            var second = new PlanningBoardLayout();
            second.Entries.Add(new PlanningBoardPlacement { Key = "0:sakin-1", Position = new Vector2(-91.25f, 14.5f) });
            PlanningBoardLayoutStore.Save(record, second);
            Assert.AreNotEqual(firstFile, PlanningBoardLayoutStore.FilePath);
            Assert.AreEqual(second.Entries[0].Position, PlanningBoardLayoutStore.Load(record).Entries[0].Position);
            Assert.AreEqual(firstJson, File.ReadAllText(firstFile));

            SessionState.SetString(StorageKey, directory);
            Assert.AreEqual(first.Entries[0].Position, PlanningBoardLayoutStore.Load(record).Entries[0].Position);
        }
    }
}
