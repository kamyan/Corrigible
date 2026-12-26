using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Sakin tohumlar (ilk saatler planı, aşama 3; <see cref="CalmSeeds"/>): havuzun her tohumu ölçüte uyar, yeni harekât tohumunu havuzdan
    /// alır, verilen tohuma dokunulmaz. Ölçüm oyunun denge dosyasıyla yapılır; dünya haritası kapalıdır (tohum başına ~130 ms; odayı,
    /// çekimleri ve baskın tohumunu etkilemez).
    /// </summary>
    public sealed class CalmSeedTests
    {
        const string Hint = " (havuz bayatladı: CalmSeedTests.Generate ile yeniden üret)";

        static BalanceConfig Config => AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/Corrigible/Settings/BalanceConfig.asset");

        static Balance Measured()
        {
            var b = Config.CreateRuntimeCopy();
            b.liberationMapGen = 0;
            return b;
        }

        static Baskin.BState FirstRaid(Simulation sim)
        {
            FacilityDeskKit.StartFirst(sim);
            return new FacilityRaidSession(sim, null).Open();
        }

        /// <summary>Kapıdan hedefin yanındaki en yakın kareye adım (birimler sayılmaz); yol yoksa 99.</summary>
        static int PathToTarget(Baskin.BState B)
        {
            var steps = new Dictionary<(int x, int y), int>();
            var queue = new Queue<(int x, int y)>();
            foreach (var g in B.Room.West) { steps[(g.X, g.Y)] = 0; queue.Enqueue((g.X, g.Y)); }
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    var to = (x: at.x + d[0], y: at.y + d[1]);
                    if (to.x < 0 || to.y < 0 || to.x >= Baskin.N || to.y >= Baskin.N || steps.ContainsKey(to)) continue;
                    var cell = Baskin.CellAt(B, to.x, to.y);
                    if (cell.T == "wall" || cell.O != null) continue;
                    steps[to] = steps[at] + 1; queue.Enqueue(to);
                }
            }
            return Baskin.TargetsLeft(B).SelectMany(t => Baskin.Dirs.Select(d => (t.X + d[0], t.Y + d[1])))
                .Select(p => steps.TryGetValue(p, out int n) ? n : 99).DefaultIfEmpty(99).Min();
        }

        static int AimedStations(Baskin.BState B) => Baskin.Intents(B)
            .Count(i => i.HasTarget && !i.TargetNone && Baskin.CellAt(B, i.TargetX, i.TargetY).O?.K == Baskin.StationKind);

        /// <summary>Odanın sakinliği: uymayan ilk şart, uyuyorsa null.</summary>
        static string RoomWhy(Baskin.BState B)
        {
            int path = PathToTarget(B), aimed = AimedStations(B);
            return path > CalmSeeds.MaxPath ? "yol " + path : aimed > CalmSeeds.MaxAimedStations ? "nişan alınan istasyon " + aimed : null;
        }

        /// <summary>Yalnız yanan işareti izleyen oyuncunun baskını: uymayan ilk şart, uyuyorsa null.</summary>
        static string PlayWhy(Baskin.BState B, string where)
        {
            if (!RaidCueTests.Follow(B, where)) return "kaybedildi";
            int down = B.Units.Count(u => u.Side == 'p' && u.Dead);
            return down > 0 ? "düşen " + down : B.Collateral > 1 ? "yıkılan istasyon " + B.Collateral : null;
        }

        [Test]
        public void EverySeed_OpensACalmRoom_AndTheFirstGroupComesInV005()
        {
            Assert.GreaterOrEqual(CalmSeeds.Pool.Count, 200, "harekâtlar birbirine benzemesin");
            CollectionAssert.AllItemsAreUnique(CalmSeeds.Pool);
            var b = Measured();
            foreach (uint seed in CalmSeeds.Pool)
            {
                var sim = Simulation.NewGame(seed, b);
                Assert.AreEqual(CalmSeeds.FirstGroupDay, sim.Admission.NextArrivalShift, seed + ": ilk grup" + Hint);
                Assert.IsNull(RoomWhy(FirstRaid(sim)), seed + Hint);
            }
        }

        /// <summary>
        /// SonSalter_IlkSaatler PROMPT §9: tasarımın ilk odasına (sandığın yanına 3–4 adım, istasyonlar en çok 2 aralık, çıkış en çok 4 kare, iki makine) havuzdan kaç
        /// tohum uyuyor? 20'den azsa bütün havuz kalır.
        /// </summary>
        [Test, Explicit("ölçüm")]
        public void HowManySeeds_MatchTheDesignedFirstRoom()
        {
            var b = Measured();
            var paths = new SortedDictionary<int, int>();
            var machines = new SortedDictionary<int, int>();
            int near = 0;
            foreach (uint seed in CalmSeeds.Pool)
            {
                var B = FirstRaid(Simulation.NewGame(seed, b));
                int path = PathToTarget(B), foes = B.Units.Count(u => u.Side != 'p' && !u.Dead);
                paths[path] = paths.TryGetValue(path, out int n) ? n + 1 : 1;
                machines[foes] = machines.TryGetValue(foes, out int m) ? m + 1 : 1;
                if (path >= 3 && path <= 4) near++;
            }
            string found = near + " / " + CalmSeeds.Pool.Count + " · yol " + string.Join(", ", paths.Select(p => p.Key + ":" + p.Value)) + " · makine " + string.Join(", ", machines.Select(p => p.Key + ":" + p.Value));
            Debug.Log("ilk oda ölçümü: " + found);
            Assert.Less(near, 20, "artık yeterince tohum var: CalmSeeds.Pick yalnız bunlardan seçmeli (" + found + ")");
        }

        [Test]
        public void FollowingTheCue_WinsTheFirstRaid()
        {
            var b = Measured();
            foreach (uint seed in CalmSeeds.Pool)
                Assert.IsNull(PlayWhy(FirstRaid(Simulation.NewGame(seed, b)), "tohum " + seed), seed + Hint);
        }

        /// <summary>Vardiyalar kapanınca ilk grup gerçekten V.005'te kapıdadır, daha önce değil.</summary>
        [Test]
        public void FirstGroup_WaitsAtTheDoorInV005()
        {
            var b = Measured();
            b.shelterEventsEnabled = false;
            var sim = Simulation.NewGame(CalmSeeds.Pool[0], b);
            for (int day = 1; day <= CalmSeeds.FirstGroupDay; day++)
            {
                Assert.IsEmpty(sim.Admission.Group, "gün " + sim.S.Day);
                Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
                Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
                Assert.AreEqual(day, sim.S.Day);
            }
            Assert.IsNotEmpty(sim.Admission.Group);
        }

        [Test]
        public void NewCampaign_TakesACalmSeed_AndAGivenSeedStays()
        {
            var go = new GameObject("game"); go.SetActive(false);
            try
            {
                var game = go.AddComponent<GameController>();
                var so = new SerializedObject(game);
                so.FindProperty("balanceConfig").objectReferenceValue = Config;
                so.ApplyModifiedPropertiesWithoutUndo();
                var seen = new HashSet<uint>();
                for (int i = 0; i < 6; i++)
                {
                    game.NewGame();
                    CollectionAssert.Contains(CalmSeeds.Pool, game.Sim.S.Seed);
                    Assert.AreEqual(game.Sim.S.Seed, game.Sim.Record.seed, "tohum kayda yazılır");
                    seen.Add(game.Sim.S.Seed);
                }
                Assert.Greater(seen.Count, 1, "harekât her seferinde aynı değil");
                CollectionAssert.DoesNotContain(CalmSeeds.Pool, 79u);
                game.NewGame(79);
                Assert.AreEqual(79u, game.Sim.S.Seed, "verilen tohum değişmez");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Pick_StaysInThePool()
        {
            Assert.AreEqual(CalmSeeds.Pool[0], CalmSeeds.Pick(0));
            Assert.AreEqual(CalmSeeds.Pool[0], CalmSeeds.Pick((uint)CalmSeeds.Pool.Count));
            CollectionAssert.Contains(CalmSeeds.Pool, CalmSeeds.Pick(uint.MaxValue));
            Assert.AreEqual(CalmSeeds.Pool[2], CalmSeeds.Pick(0, new HashSet<uint> { CalmSeeds.Pool[0], CalmSeeds.Pool[1] }), "atlananın sıradakisi");
            Assert.AreEqual(CalmSeeds.Pool[0], CalmSeeds.Pick((uint)CalmSeeds.Pool.Count - 1, new HashSet<uint> { CalmSeeds.Pool.Last() }), "sondan başa döner");
            Assert.AreEqual(CalmSeeds.Pool[3], CalmSeeds.Pick(3, new HashSet<uint>(CalmSeeds.Pool)), "hepsi atlanıyorsa yine bir tohum");
        }

        /// <summary>
        /// Masa notları ve pano yerleşimi harekâtı tohumundan tanır ve harekât bitince silinmez: üç dosyanın tohumu da yeni harekâta verilmez,
        /// yoksa yeni harekât eskisinin satırlarını devralırdı.
        /// </summary>
        [Test]
        public void SeedsOnDisk_AreNotGivenToANewCampaign()
        {
            const string key = "Corrigible.TestStorage";
            string before = SessionState.GetString(key, "");
            string dir = Path.Combine(Path.GetTempPath(), "corrigible-sakin-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SessionState.SetString(key, dir);
            try
            {
                Assert.IsEmpty(SaveStore.SeedsOnDisk(), "dosya yok");
                var notes = new GameRecord { seed = CalmSeeds.Pool[0] };
                var board = new GameRecord { seed = CalmSeeds.Pool[1] };
                var save = Simulation.NewGame(CalmSeeds.Pool[2], Measured()).Record;
                SiginakDeskStore.Save(notes, null, null, "Desk");
                PlanningBoardLayoutStore.Save(board, new PlanningBoardLayout());
                SaveStore.Write(save);
                CollectionAssert.AreEquivalent(new[] { notes.seed, board.seed, save.seed }, SaveStore.SeedsOnDisk());
                Assert.AreEqual(CalmSeeds.Pool[3], CalmSeeds.Pick(0, SaveStore.SeedsOnDisk()));
                File.WriteAllText(SaveStore.SavePath, "{bozuk");
                CollectionAssert.AreEquivalent(new[] { notes.seed, board.seed }, SaveStore.SeedsOnDisk(), "bozuk dosya atlanır");
            }
            finally
            {
                if (before.Length > 0) SessionState.SetString(key, before); else SessionState.EraseString(key);
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// Havuzu yeniden üretir (elle çalıştırılır, ~1–2 dk): uyan ilk 256 tohumu <c>Temp/sakin_tohumlar.txt</c>'ye <c>CalmSeeds.pool</c>
        /// satırları olarak yazar.
        /// </summary>
        [Test, Explicit("Havuzu yeniden üretir")]
        public void Generate()
        {
            const int size = 256;
            var b = Measured();
            var found = new List<uint>();
            int tried = 0;
            for (uint seed = 500001; found.Count < size; seed++, tried++)
            {
                Assert.Less(tried, 200000, "ölçüte uyan tohum çok az: " + found.Count);
                var sim = Simulation.NewGame(seed, b);
                if (sim.Admission.NextArrivalShift != CalmSeeds.FirstGroupDay) continue;
                var raid = FirstRaid(sim);
                if (RoomWhy(raid) == null && PlayWhy(raid, "tohum " + seed) == null) found.Add(seed);
            }
            var lines = Enumerable.Range(0, (size + 7) / 8).Select(i => "            " + string.Join(", ", found.Skip(i * 8).Take(8)) + ",");
            File.WriteAllText("Temp/sakin_tohumlar.txt", string.Join("\n", lines));
            Debug.Log($"{found.Count} sakin tohum, denenen {tried}");
        }
    }
}
