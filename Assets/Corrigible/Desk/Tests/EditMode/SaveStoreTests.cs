using System;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Gerçek oyuncu klasörüne dokunmadan disk kaydı, sürüm arşivi ve kartlı modelin devamı.</summary>
    public sealed class SaveStoreTests
    {
        const string StorageKey = "Corrigible.TestStorage";
        string originalStorage, directory;

        [SetUp]
        public void UseIsolatedStorage()
        {
            originalStorage = SessionState.GetString(StorageKey, "");
            directory = Path.Combine(Path.GetTempPath(), "Corrigible-SaveStore-" + Guid.NewGuid().ToString("N"));
            SessionState.SetString(StorageKey, directory);
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void RestoreStorage()
        {
            if (string.IsNullOrEmpty(originalStorage)) SessionState.EraseString(StorageKey);
            else SessionState.SetString(StorageKey, originalStorage);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        /// <summary><paramref name="kitTurns"/>: iki vardiyalık iş isteyen test kiti 2 yapar (oyunda kit tek vardiyadır).</summary>
        static Simulation NewGame(uint seed = 79, int kitTurns = 1) => Simulation.NewGame(seed, new Balance
        { shelterEventsEnabled = false, boardKitTurns = kitTurns,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 1, admissionKnockMax = 1
        });

        static void Close(Simulation sim)
        {
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
        }

        static string GroupDump(Simulation sim)
        {
            var a = sim.Admission;
            return a.GroupArrivalShift + "|" + a.GroupWaitingUntil + "|" + a.GroupEmergency + "|" + a.NextArrivalShift + "|" + a.Passed.Count + "|" +
                string.Join(";", a.Group.Select(c => c.Resident.Id + ":" + c.Resident.Name + ":" + c.Tier + ":" + c.SuspicionKey + ":" + c.SuspicionArg + ":" +
                    string.Join(",", c.Perks) + ":" + JsonUtility.ToJson(c.Resident)));
        }

        [Test]
        public void DiskRoundTrip_RestoresLockedReceiptProductionDevelopmentAndCandidateGroup_ThenContinuesIdentically()
        {
            var sim = NewGame(kitTurns: 2);
            // KARAKTER GELİŞTİRME (board_develop): iki kapanış yuvada, üçüncüsü yüklemeden sonra iki oyunda da tamamlanır
            var trainee = sim.Board.People.First(p => p.Job == "rest");
            Assert.IsTrue(sim.DevelopResident(trainee.Id, "can").Ok);
            Assert.IsTrue(sim.QueueProduction("kit_emp").Ok);
            foreach (var input in sim.BoardRecipes.Single(r => r.Id == "kit_emp").Inputs)
                Assert.IsTrue(sim.ReserveProductionMaterial(input.Kind, input.Quantity).Ok);
            Close(sim);
            // İlk gruptan bir aday alınır (candidate_choose kayıtta), sonraki kapanışta ikinci grup kapıda bekler
            Assert.Greater(sim.Admission.Group.Count, 1, "kapıda aday grubu");
            string chosen = sim.Admission.Group[0].Resident.Id;
            Assert.IsTrue(sim.ChooseCandidate(chosen).Ok);
            Close(sim);
            Assert.Greater(sim.Admission.Group.Count, 1, "ikinci grup");
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.AreEqual(2, trainee.Growth, "kurulum: gelişim 2/3 kapanış");
            sim.Record.day = sim.S.Day;

            SaveStore.Write(sim.Record);
            Assert.IsFalse(File.Exists(SaveStore.SavePath + ".writing"));
            var loaded = SaveStore.Load();
            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.commands.Any(c => c.kind == "candidate_choose" && c.a == chosen), "seçim komutu kayıtta");
            Assert.IsTrue(loaded.commands.Any(c => c.kind == "board_develop" && c.a == trainee.Id && c.b == "can"), "gelişim komutu kayıtta");
            var restored = Replay.Restore(loaded);
            Assert.AreEqual(JsonUtility.ToJson(sim.Board), JsonUtility.ToJson(restored.Board));
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
            Assert.IsNotNull(restored.Board.Person(chosen), "alınan kişi yüklemeden sonra panoda");
            Assert.AreEqual(GroupDump(sim), GroupDump(restored), "bekleyen grup (kimlikler, kademeler, şüphe, özellikler) aynı");

            string receipt = sim.Board.ReceiptId;
            Assert.IsTrue(sim.FileShift(receipt).Ok);
            Assert.IsTrue(restored.FileShift(receipt).Ok);
            Assert.AreEqual(JsonUtility.ToJson(sim.Board), JsonUtility.ToJson(restored.Board));
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
            Assert.AreEqual(sim.Shelter.Supplies, restored.Shelter.Supplies);
            Assert.AreEqual(sim.S.Day, restored.S.Day);
            Assert.AreEqual("rest", restored.Board.Person(trainee.Id).Job, "gelişim üçüncü kapanışta bitti");
            Assert.AreEqual(1, restored.Board.Person(trainee.Id).HpGains);

            // Aynı seçim iki oyunda aynı duruma varır
            Assert.AreEqual(GroupDump(sim), GroupDump(restored));
            string second = sim.Admission.Group[sim.Admission.Group.Count - 1].Resident.Id;
            Assert.IsTrue(sim.ChooseCandidate(second).Ok);
            Assert.IsTrue(restored.ChooseCandidate(second).Ok);
            Assert.AreEqual(JsonUtility.ToJson(sim.Board), JsonUtility.ToJson(restored.Board));
            Assert.AreEqual(GroupDump(sim), GroupDump(restored));
            Close(sim);
            Close(restored);
            Assert.AreEqual(JsonUtility.ToJson(sim.Board), JsonUtility.ToJson(restored.Board));
            Assert.AreEqual(sim.Shelter.Supplies, restored.Shelter.Supplies);
            Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State);
        }

        [Test]
        public void NewVersion_PreservesEveryDistinctOlderFileBeforeAtomicReplacement()
        {
            var current = NewGame().Record;
            var older = new GameRecord { version = GameRecord.CurrentVersion - 1, seed = 1, day = 4 };
            string first = JsonUtility.ToJson(older);
            File.WriteAllText(SaveStore.SavePath, first);
            SaveStore.Write(current);
            string archive = SaveStore.SavePath + ".v" + older.version + ".backup";
            Assert.AreEqual(first, File.ReadAllText(archive));

            older.seed = 2;
            string second = JsonUtility.ToJson(older);
            File.WriteAllText(SaveStore.SavePath, second);
            SaveStore.Write(current);
            Assert.AreEqual(first, File.ReadAllText(archive));
            Assert.AreEqual(second, File.ReadAllText(archive + ".1"));
            Assert.AreEqual(JsonUtility.ToJson(current), File.ReadAllText(SaveStore.SavePath));
            Assert.IsFalse(File.Exists(SaveStore.SavePath + ".writing"));
        }

        /// <summary>
        /// Kayıt 21 (tek kip: tek tahta kaldırıldı, tesis baskını tek baskın kipi): sürüm 20 kaydı (tek tahtada ya da tesiste) yüklenmez;
        /// yeni oyun yazılırken <c>.v20.backup</c> olarak aynen arşivlenir. Aynı kayıt güncel sürümle yüklenir (red yalnız sürümden).
        /// </summary>
        [Test]
        public void Load_RejectsVersion20()
        {
            Assert.AreEqual(28, GameRecord.CurrentVersion); // kayıt 28: roller kalktı
            var sim = NewGame();
            Close(sim);
            sim.Record.day = sim.S.Day;
            var current = JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record));
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNotNull(SaveStore.Load(), "güncel sürüm yüklenir");

            current.version = 20;
            string old = JsonUtility.ToJson(current);
            File.WriteAllText(SaveStore.SavePath, old);
            Assert.IsNull(SaveStore.Load(), "sürüm 20 yüklenmez");
            current.facility = "";
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNull(SaveStore.Load(), "tek tahta kaydı (izsiz, sürüm 20) yüklenmez");
            File.WriteAllText(SaveStore.SavePath, old);

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(old, File.ReadAllText(SaveStore.SavePath + ".v20.backup"), "eski kayıt aynen arşivlenir");
            Assert.AreEqual(27u, SaveStore.Load().seed);
        }

        /// <summary>
        /// Kayıt 25 (Ek5-A4: tesis baskını tek oda; tesis izi o gün f16, bugün f18): Ek 4'ün sürüm 24 kaydı iki yoldan da yüklenmez: sürümden (24) ve tesis
        /// izinden (f15; üç odalı kanadın üreticisi). Sürüm 24'ü taşıyan kayıt yeni oyun yazılırken <c>.v24.backup</c> olarak aynen arşivlenir;
        /// sürümü güncel ama izi f15 olan kayıt <c>.map.backup</c>'a. Aynı kayıt güncel sürüm ve izle yüklenir (red yalnız bu iki alandan).
        /// </summary>
        [Test]
        public void Load_RejectsVersion24_ByVersionAndFacilityPrint_ArchivesV24Backup()
        {
            Assert.AreEqual(28, GameRecord.CurrentVersion); // kayıt 28: roller kalktı
            var sim = NewGame();
            Close(sim);
            sim.Record.day = sim.S.Day;
            var current = JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record));
            Assert.AreEqual("f18", current.facility);
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNotNull(SaveStore.Load(), "güncel sürüm ve iz yüklenir");

            current.facility = "f15";
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNull(SaveStore.Load(), "güncel sürüm ama tesis izi f15: yüklenmez (MapMatches)");
            current.facility = "f18";
            current.version = 24;
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNull(SaveStore.Load(), "sürüm 24 (izi güncel olsa da) yüklenmez");
            current.facility = "f15";
            string old = JsonUtility.ToJson(current);
            File.WriteAllText(SaveStore.SavePath, old);
            Assert.IsNull(SaveStore.Load(), "Ek 4'ün kaydı (sürüm 24, iz f15) yüklenmez");

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(old, File.ReadAllText(SaveStore.SavePath + ".v24.backup"), "sürüm 24 kaydı aynen arşivlenir");
            Assert.AreEqual(27u, SaveStore.Load().seed);
            Assert.AreEqual(28, SaveStore.Load().version);

            current.version = GameRecord.CurrentVersion;
            string wrongPrint = JsonUtility.ToJson(current);
            File.WriteAllText(SaveStore.SavePath, wrongPrint);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(wrongPrint, File.ReadAllText(SaveStore.SavePath + ".map.backup"), "izi tutmayan güncel sürüm kaydı da aynen saklanır");
            Assert.AreEqual(old, File.ReadAllText(SaveStore.SavePath + ".v24.backup"), "önceki arşiv değişmez");
        }

        /// <summary>
        /// Üretici 17 (24 Aralık 2026: menfez çifti bir duvarın iki yanında; kayıt sürümü 28'de kaldı): sürümü güncel ama tesis izi f16 olan
        /// kayıt yüklenmez (odaları bugün başka üretilirdi) ve yeni oyun yazılırken <c>.map.backup</c> olarak aynen saklanır.
        /// </summary>
        [Test]
        public void Load_RejectsGenerator16Print_ArchivesMapBackup()
        {
            var sim = NewGame();
            Close(sim);
            sim.Record.day = sim.S.Day;
            var current = JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record));
            Assert.AreEqual(GameRecord.CurrentVersion, current.version);
            Assert.AreEqual("f18", current.facility);
            current.facility = "f16";
            string old = JsonUtility.ToJson(current);
            File.WriteAllText(SaveStore.SavePath, old);
            Assert.IsNull(SaveStore.Load(), "üretici 16'nın kaydı (sürüm 28, iz f16) yüklenmez");

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(old, File.ReadAllText(SaveStore.SavePath + ".map.backup"), "eski kayıt aynen saklanır");
            Assert.AreEqual(27u, SaveStore.Load().seed);
        }

        /// <summary>
        /// Kayıt 26 (Ek5-Y2: Sedye ve yıkım önleminin 2. kademesi), kayıt 27 (tur sınırı yok, telsiz istasyonları) ve kayıt 28 (roller kalktı):
        /// bir önceki sürümlerin kaydı tesis izi güncel (f18) olsa da yüklenmez (red yalnız sürümden) ve yeni oyun yazılırken
        /// <c>.v25.backup</c>, <c>.v26.backup</c>, <c>.v27.backup</c> olarak aynen arşivlenir.
        /// </summary>
        [TestCase(25)]
        [TestCase(26)]
        [TestCase(27)]
        public void Load_RejectsEarlierVersion_SamePrint_ArchivesItsBackup(int version)
        {
            Assert.AreEqual(28, GameRecord.CurrentVersion);
            var sim = NewGame();
            Close(sim);
            sim.Record.day = sim.S.Day;
            var current = JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record));
            Assert.AreEqual("f18", current.facility, "güncel tesis izi");
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(current));
            Assert.IsNotNull(SaveStore.Load(), "güncel sürüm yüklenir");

            current.version = version;
            string old = JsonUtility.ToJson(current);
            File.WriteAllText(SaveStore.SavePath, old);
            Assert.IsNull(SaveStore.Load(), "sürüm " + version + " yüklenmez");
            string archive = SaveStore.SavePath + ".v" + version + ".backup";
            Assert.IsFalse(File.Exists(archive), "okumak arşivlemez");

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(old, File.ReadAllText(archive), "önceki sürümün kaydı aynen arşivlenir");
            Assert.AreEqual((27u, 28), (SaveStore.Load().seed, SaveStore.Load().version));
        }

        [Test]
        public void UnreadableOldJson_IsPreservedAndDoesNotPreventSavingTheNewGame()
        {
            const string broken = "{this is not json";
            const string earlier = "an earlier damaged save";
            string archive = SaveStore.SavePath + ".unreadable.backup";
            File.WriteAllText(archive, earlier);
            File.WriteAllText(SaveStore.SavePath, broken);
            var sim = NewGame();
            Assert.IsTrue(sim.PrintShift().Ok);

            SaveStore.Write(sim.Record);
            Assert.AreEqual(earlier, File.ReadAllText(archive));
            Assert.AreEqual(broken, File.ReadAllText(archive + ".1"));
            Assert.IsNotNull(SaveStore.Load());
            Assert.AreEqual(JsonUtility.ToJson(sim.Record), File.ReadAllText(SaveStore.SavePath));
        }

        [Test]
        public void Load_RejectsARecordWithoutCommandHistoryEvenIfItHasADay()
        {
            var invalid = new GameRecord { day = 2, balance = new Balance { shelterEventsEnabled = false }, commands = null };
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(invalid));
            Assert.IsNull(SaveStore.Load());
        }

        /// <summary>
        /// Sürüm 16'nın olaylardan önceki (aşama 1–2) kayıtlarında olay alanı yoktur; JsonUtility onu C# varsayılanıyla (olaylar açık)
        /// doldururdu ve kayıt olaylar açık yeniden oynanırdı. Alanı taşımayan kayıt yüklenmez; aynı kayıt alanla yüklenir.
        /// </summary>
        [Test]
        public void Load_RejectsAVersion16RecordWrittenBeforeShelterEvents()
        {
            var sim = NewGame();
            Close(sim);
            string json = JsonUtility.ToJson(sim.Record);
            StringAssert.Contains("\"shelterEventsEnabled\":false", json);
            File.WriteAllText(SaveStore.SavePath, json);
            Assert.IsNotNull(SaveStore.Load(), "olay alanını taşıyan kayıt yüklenir");

            File.WriteAllText(SaveStore.SavePath, json.Replace("\"shelterEventsEnabled\":false,", ""));
            var fromDefaults = JsonUtility.FromJson<GameRecord>(File.ReadAllText(SaveStore.SavePath));
            Assert.AreEqual(GameRecord.CurrentVersion, fromDefaults.version);
            Assert.IsTrue(fromDefaults.balance.shelterEventsEnabled, "eksik alan C# varsayılanıyla dolar");
            Assert.IsNull(SaveStore.Load(), "aşama 1–2 kaydı olaylar açık yeniden oynanmaz");
        }

        /// <summary>
        /// KOS aşama 7: silinen eski kabul komutlarından birini taşıyan sürüm 17 kaydı (olaylar kapalı geliştirme kaydı) yüklenmez, çünkü
        /// Replay o komutları artık tanımaz; yeni oyun yazılırken arşivlenir. Aynı kayıt komut olmadan yüklenir.
        /// </summary>
        [Test]
        public void Load_RejectsARecordWithARetiredAdmissionCommand_AndWriteArchivesIt()
        {
            var sim = NewGame();
            Close(sim);
            string json = JsonUtility.ToJson(sim.Record);
            File.WriteAllText(SaveStore.SavePath, json);
            Assert.IsNotNull(SaveStore.Load(), "eski komutsuz kayıt yüklenir");
            foreach (string kind in new[] { "inspectApplicant", "decideApplicant", "reviewResident", "restrictResident", "dismissResident" })
            {
                var rec = JsonUtility.FromJson<GameRecord>(json);
                rec.commands.Add(new SavedCommand { day = rec.day, kind = kind, a = "resident-1" });
                Assert.IsTrue(SaveStore.HasRetiredCommand(rec), kind);
                File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(rec));
                Assert.IsNull(SaveStore.Load(), kind + ": yüklenmez");
            }
            string retired = File.ReadAllText(SaveStore.SavePath);
            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(retired, File.ReadAllText(SaveStore.SavePath + ".retired.backup"), "yeni oyun yazılırken arşivlenir");
            Assert.AreEqual(27u, SaveStore.Load().seed);
        }

        /// <summary>
        /// Kaldırılan EMP hücresinin emrini (<c>board_queue</c> · <c>emp_cell</c>) taşıyan kayıt yüklenmez, çünkü yeniden oynatılınca emir
        /// açılmaz; yeni oyun yazılırken arşivlenir. Aynı kayıt zırh emriyle yüklenir.
        /// </summary>
        [Test]
        public void Load_RejectsARecordWithAnEmpCellOrder_AndWriteArchivesIt()
        {
            var sim = NewGame();
            Close(sim);
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            string json = JsonUtility.ToJson(sim.Record);
            var rec = JsonUtility.FromJson<GameRecord>(json);
            Assert.IsFalse(SaveStore.HasRetiredCommand(rec), "zırh emri");
            File.WriteAllText(SaveStore.SavePath, json);
            Assert.IsNotNull(SaveStore.Load(), "zırh emirli kayıt yüklenir");

            rec.commands.Single(c => c.kind == "board_queue").a = "emp_cell";
            Assert.IsTrue(SaveStore.HasRetiredCommand(rec), "EMP hücresi emri");
            string retired = JsonUtility.ToJson(rec);
            File.WriteAllText(SaveStore.SavePath, retired);
            Assert.IsNull(SaveStore.Load(), "EMP hücresi emirli kayıt yüklenmez");

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(retired, File.ReadAllText(SaveStore.SavePath + ".retired.backup"), "yeni oyun yazılırken arşivlenir");
            Assert.AreEqual(27u, SaveStore.Load().seed);
        }

        /// <summary>
        /// Harita kayda yazılmaz, tohum ve dengeden yeniden üretilir. Aynı sürümde parmak izi tutmayan (üretici değişmiş) ya da izi
        /// eksik kayıt yüklenmez ve yeni oyun yazılırken üstüne yazılmadan ".map.backup" olarak saklanır. Üretilmiş haritalı
        /// (anahtar 1) kayıt diskten yüklenir.
        /// </summary>
        [Test]
        public void Load_RejectsAMapFingerprintMismatch_AndWriteArchivesIt()
        {
            var generated = Simulation.NewGame(31, new Balance
            { shelterEventsEnabled = false, planningBoardEnabled = true, liberationMapGen = 1, admissionKnockMin = 1, admissionKnockMax = 1 });
            Close(generated);
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(generated.Record));
            var loaded = SaveStore.Load();
            Assert.IsNotNull(loaded, "üretilmiş haritalı kayıt yüklenir");
            StringAssert.StartsWith("m1-", loaded.map);
            Assert.AreEqual(generated.MapFingerprint, Replay.Restore(loaded).MapFingerprint);

            var sim = NewGame();
            Close(sim);
            var rec = JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record));
            rec.map = null;
            File.WriteAllText(SaveStore.SavePath, JsonUtility.ToJson(rec));
            Assert.IsNull(SaveStore.Load(), "izi eksik kayıt yüklenmez");
            rec.map = "m0-00000000";
            string stale = JsonUtility.ToJson(rec);
            File.WriteAllText(SaveStore.SavePath, stale);
            Assert.IsNull(SaveStore.Load(), "izi tutmayan kayıt yüklenmez");

            var fresh = NewGame(27);
            Assert.IsTrue(fresh.PrintShift().Ok);
            SaveStore.Write(fresh.Record);
            Assert.AreEqual(stale, File.ReadAllText(SaveStore.SavePath + ".map.backup"), "yeni oyun yazılırken arşivlenir");
            Assert.AreEqual(27u, SaveStore.Load().seed);
        }

        [Test]
        public void StorageOverride_SeparatesWriteAndDeleteFromOtherSessions()
        {
            var first = NewGame(13);
            Assert.IsTrue(first.PrintShift().Ok);
            SaveStore.Write(first.Record);
            string firstPath = SaveStore.SavePath;
            string firstJson = File.ReadAllText(firstPath);

            string secondDirectory = Path.Combine(directory, "second-session");
            SessionState.SetString(StorageKey, secondDirectory);
            var second = NewGame(27);
            Assert.IsTrue(second.PrintShift().Ok);
            SaveStore.Write(second.Record);
            Assert.AreEqual(secondDirectory, SaveStore.StorageDirectory);
            Assert.AreEqual(27u, SaveStore.Load().seed);
            SaveStore.Delete();
            Assert.IsFalse(File.Exists(SaveStore.SavePath));
            Assert.AreEqual(firstJson, File.ReadAllText(firstPath));

            SessionState.EraseString(StorageKey);
            Assert.AreEqual(Application.persistentDataPath, SaveStore.StorageDirectory);
        }
    }
}
