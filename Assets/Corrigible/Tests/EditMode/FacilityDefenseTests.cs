using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis aşama 11, parça P1 (Docs/TESIS-BASKINLARI-TASARIMI.md §9.2; uygulama tasarımı §2.3–2.9, §5.2): savunmanın tahtası, sahte
    /// emirle (<see cref="RaidParams.Mode"/> "defense") ve plan 79 ile oda zinciri düzeyinde. Ek 5 (Ek5-A3b, Ek5-S8 a): savunma tek odadır,
    /// kanadın saldırı odası. Barikat turu, dalga takvimi (2/5/8), saha rölesi hedefin yerinde ve Siper, ekip rölenin yanında, dalgalar
    /// kapıdan (D8/E8; Katar'da H5/H4), kapı karesi yok (İÇERİ ÇEKİL, terk, takipçi ve dalga gecikmesi kalktı), kazanma ve kaybetme,
    /// kaçışın ve ikmalin kapalı olması, şart takviminin ve uyanmanın işlememesi, makine aklının röleye yönelmesi, dalga türlerinin akışı,
    /// tahta çekimleri, geri alma, aynı emirden aynı tahta ve gövde kancası (<see cref="RaidChain.IsExtracted"/>).
    /// </summary>
    public class FacilityDefenseTests
    {
        static Balance B0 => Bal(events: false);

        /// <summary>Kanadın savunma emri (olaysız varsayılan).</summary>
        static RaidParams DP(int wing = 0, int seed = 41, int tier = 1, bool events = false)
        {
            var p = Params(Wings[wing], seed, tier, events);
            p.Mode = "defense";
            return p;
        }

        /// <summary>Savunmanın tek tahtası (kanadın saldırı odası, raporsuz).</summary>
        static Baskin.BState First(RaidParams p, Balance b = null) => Open(p, new List<RoomReport>(), b ?? B0);

        static List<Baskin.Unit> Foes(Baskin.BState B) => B.Units.Where(u => u.Side == 'e' && !u.Dead).ToList();

        /// <summary>Makinelerin niyeti silinir (bu makine evresinde vurmazlar; plan yeniden kurar).</summary>
        static void Passive(Baskin.BState B) { foreach (var e in Foes(B)) e.Intent = null; }

        /// <summary>
        /// Tur sonu (Assert true): bu turda eklenen makineler (yaratılış sırasıyla) döner; <paramref name="calm"/> ise sonra bütün makineler
        /// devre dışı kalır (ekip hasar almaz, sayım temiz kalır).
        /// </summary>
        static List<Baskin.Unit> End(Baskin.BState B, bool calm = true)
        {
            var before = new HashSet<int>(B.Units.Select(u => u.Id));
            Assert.IsTrue(Baskin.EndTurn(B), "EndTurn t" + B.Turn);
            var fresh = B.Units.Where(u => u.Side == 'e' && !before.Contains(u.Id)).OrderBy(u => u.Id).ToList();
            if (calm) foreach (var e in Foes(B)) { e.Dead = true; e.Intent = null; }
            return fresh;
        }

        /// <summary>Son EndTurn'ün yerleşim kareleri (Fx "spawn", sırayla).</summary>
        static List<Baskin.Pt> Spawned(Baskin.BState B) => B.FxList.Where(f => f.K == "spawn").Select(f => new Baskin.Pt(f.X, f.Y)).ToList();

        /// <summary>Tahtaya pasif makine ekler (birim sonuna; niyetsiz).</summary>
        static Baskin.Unit AddFoe(Baskin.BState B, Baskin.Pt at, string type = "dron")
        {
            var T = Baskin.UnitTypes[type];
            var u = new Baskin.Unit { Id = B.NextId++, Type = type, Side = 'e', X = at.X, Y = at.Y, Hp = T.Hp, Max = T.Hp, Armor = T.Armor };
            B.Units.Add(u);
            return u;
        }

        /// <summary>Boş zemin kareleri (geçilebilir, birimsiz, kapı ve menfez değil), y, x sırasıyla.</summary>
        static List<Baskin.Pt> FreeTiles(Baskin.BState B) =>
            Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Baskin.Pt(i % Baskin.N, i / Baskin.N))
                .Where(t => FreeAt(B, t.X, t.Y) && Baskin.CellAt(B, t.X, t.Y).T == "floor" && Baskin.CellAt(B, t.X, t.Y).Door == 0 && Baskin.CellAt(B, t.X, t.Y).Vent == 0).ToList();

        static bool Same(Baskin.Pt a, Baskin.Pt b) => a.X == b.X && a.Y == b.Y;

        static int Man(Baskin.Pt a, Baskin.Pt b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        /// <summary>Saha rölesinin karesi (tahtada tek; yoksa Assert).</summary>
        static Baskin.Pt Relay(Baskin.BState B)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).O?.K == Baskin.RelayKind) return new Baskin.Pt(x, y);
            Assert.Fail("tahtada saha rölesi yok: " + B.Room?.Id);
            return default;
        }

        /// <summary>
        /// Ek5-A3b'nin beklenen başlangıç kareleri (bağımsız hesap): saha rölesinin dik komşularından yürüme uzaklığı (duvar ve nesne
        /// geçilmez, birimler sayılmaz) en küçük <paramref name="count"/> zemin; kapı, menfez ve döküm oluğu değil; eşitlikte küçük y,
        /// sonra küçük x. Birimler sayılmaz (tahta kurulurken yalnız kadro yerleşir).
        /// </summary>
        static List<Baskin.Pt> NearRelay(Baskin.BState B, int count)
        {
            var r = Relay(B);
            var dist = new int[Baskin.N, Baskin.N];
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) dist[y, x] = -1;
            bool Walk(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(B, x, y).T != "wall" && Baskin.CellAt(B, x, y).O == null;
            var q = new Queue<Baskin.Pt>();
            foreach (var d in Baskin.Dirs)
            {
                int x = r.X + d[0], y = r.Y + d[1];
                if (Walk(x, y) && dist[y, x] < 0) { dist[y, x] = 0; q.Enqueue(new Baskin.Pt(x, y)); }
            }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    int x = c.X + d[0], y = c.Y + d[1];
                    if (!Walk(x, y) || dist[y, x] >= 0) continue;
                    dist[y, x] = dist[c.Y, c.X] + 1;
                    q.Enqueue(new Baskin.Pt(x, y));
                }
            }
            return Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Baskin.Pt(i % Baskin.N, i / Baskin.N))
                .Where(t => { var c = Baskin.CellAt(B, t.X, t.Y); return c.T == "floor" && c.O == null && c.Door == 0 && c.Vent == 0 && !c.Melt && dist[t.Y, t.X] >= 0; })
                .OrderBy(t => dist[t.Y, t.X]).ThenBy(t => t.Y).ThenBy(t => t.X).Take(count).ToList();
        }

        /// <summary>Ayaktaki uzmanları röleden uzak boş karelere taşır (Manhattan ≥ 3, en uzaktan; sürüm 15'in hedef odasında ekip batı
        /// geçidinden girerdi: makine aklı sınamaları rölenin yanını boş ister).</summary>
        static void AwayFromRelay(Baskin.BState B)
        {
            var r = Relay(B);
            var far = FreeTiles(B).Where(t => Man(t, r) >= 3 && !B.Room.West.Any(w => Same(w, t))).OrderByDescending(t => Man(t, r)).ThenBy(t => t.Y).ThenBy(t => t.X).ToList();
            var team = Standing(B);
            Assert.GreaterOrEqual(far.Count, team.Count);
            for (int i = 0; i < team.Count; i++) Place(team[i], far[i]);
        }

        // ---------- Kurulum ve takvim ----------
        /// <summary>
        /// Ek5-A3b (Ek5-S8 a): savunmanın tek tahtası kanadın saldırı odasıdır. Barikat turu makinesiz; saha rölesi hedefin yerinde
        /// (<see cref="FacilityRoom.TargetAt"/>); ekip rölenin yanında başlar (bağımsız hesapla aynı kareler, biri rölenin dibinde), kapı
        /// karesinde değil; dalgalar 2/5/8, ikişer makine; sonraki tur gelecekler kapının iki karesinde (D8/E8; Katar'da H5/H4). Her kanatta.
        /// </summary>
        [Test]
        public void Barricade_SingleRoom_RelayOnTarget_TeamNextToRelay_WavesAtDoor()
        {
            for (int w = 0; w < Wings.Count; w++)
            {
                var p = DP(w);
                var B = First(p);
                string at = B.Room.Id;
                Assert.IsTrue(Baskin.IsDefense(B), at);
                Assert.IsTrue(Baskin.IsAttackRoom(B), at + ": savunma saldırı odasında");
                Assert.AreEqual(RoomType.Target, B.Room.Type, at);
                Assert.AreEqual(1, B.Turn, at);
                Assert.AreEqual(10, B.MaxTurns, at);
                Assert.IsTrue(Baskin.BarricadeTurn(B), at);
                Assert.IsEmpty(Foes(B), at + ": barikat turunda makine yok");
                Assert.AreEqual(0, B.SpawnPerTurn, at);
                Assert.IsEmpty(B.Spawns, at);
                Assert.IsNull(B.Ev, at);
                // Röle hedefin yerinde
                Assert.AreEqual(4, Baskin.RelayHp(B), at);
                var r = Relay(B);
                Assert.IsTrue(B.Room.TargetAt.HasValue, at);
                Assert.IsTrue(Same(B.Room.TargetAt.Value, r), at + ": röle hedefin karesinde");
                // Ekip rölenin yanında: bağımsız hesabın kareleri, kadro sırasıyla; kapı karesinde değil
                var team = Standing(B);
                Assert.AreEqual(3, team.Count, at);
                var want = NearRelay(B, team.Count);
                CollectionAssert.AreEqual(want.Select(t => t.X + ":" + t.Y), team.Select(u => u.X + ":" + u.Y), at + ": ekip rölenin yanında");
                Assert.IsTrue(team.Any(u => Man(new Baskin.Pt(u.X, u.Y), r) == 1), at + ": biri rölenin dibinde");
                foreach (var u in team)
                {
                    Assert.AreEqual(0, Baskin.CellAt(B, u.X, u.Y).Door, at + ": kapı karesinde değil");
                }
                // Üç dalga 2/5/8, ikişer makine (kademe 1)
                var waves = Baskin.DefenseWaves(B);
                CollectionAssert.AreEqual(new[] { 2, 5, 8 }, waves.Select(x => x.Arrive), at);
                CollectionAssert.AreEqual(new[] { 2, 2, 2 }, waves.Select(x => x.Count), at);
                Assert.AreEqual(6, B.Incoming.Count, at);
                Assert.IsTrue(B.Incoming.All(i => i.Wave > 0), at + ": takipçi yok");
                StringAssert.Contains("|V1:", Baskin.Signature(B), at);
                // Sonraki tur gelecekler: dalga 1, kapının iki karesi; sonrakiler karesiz
                var view = Baskin.DefenseIncoming(B);
                Assert.AreEqual(6, view.Count, at);
                Assert.IsTrue(Same(B.Room.West[0], new Baskin.Pt(view[0].X, view[0].Y)) && Same(B.Room.West[1], new Baskin.Pt(view[1].X, view[1].Y)), at);
                Assert.IsTrue(view.Take(2).All(v => v.Turn == 2 && v.Wave == 1), at);
                Assert.IsTrue(view.Skip(2).All(v => v.X == -1 && v.Turn > 2), at);
            }
            // Kapı: Katar'ın tek odası H5/H4, öbürleri D8/E8
            for (int w = 0; w < Wings.Count; w++)
            {
                var B = First(DP(w));
                var door = B.Room.West.Select(t => t.X + ":" + t.Y).OrderBy(x => x).ToList();
                if (B.Room.Event == "katar") CollectionAssert.AreEqual(new[] { "7:3", "7:4" }, door, B.Room.Id);
                else CollectionAssert.AreEqual(new[] { "3:0", "4:0" }, door, B.Room.Id);
            }
        }

        [Test]
        public void Waves_ArriveAt_2_5_8_AtWestEntry_ThenWingHeld()
        {
            var p = DP();
            var B = First(p);
            var arrived = new Dictionary<int, int>();
            while (B.Phase == "player")
            {
                var f = End(B);
                if (f.Count > 0)
                {
                    arrived[B.Turn] = f.Count;
                    // Yerleşim kareleri kapı (batı girişi) sırasıyla (boş)
                    var at = Spawned(B);
                    for (int i = 0; i < at.Count; i++) Assert.IsTrue(Same(B.Room.West[i], at[i]), "batı girişi sırası");
                    Assert.IsTrue(B.FxList.Any(x => x.K == "wave" && x.Unit == f.Count), "dalga efekti");
                }
            }
            CollectionAssert.AreEqual(new[] { 2, 5, 8 }, arrived.Keys.OrderBy(k => k));
            Assert.IsTrue(arrived.Values.All(v => v == 2));
            Assert.AreEqual("won", B.Phase);
            Assert.IsTrue(B.OutcomeSuccess);
            Assert.AreEqual(Loc.T("Kanat tutuldu."), B.OutcomeReason);
            Assert.AreEqual(11, B.Turn);
            var reps = new List<RoomReport>();
            var r = File(p, reps, B);
            Assert.IsTrue(r.Last && r.Success);
            Assert.AreEqual(10, r.Turns);
            Assert.AreEqual(10, RaidChain.Result(p, reps).Turns);
        }

        [Test]
        public void WaveSize_ByTier_2_3_4_4()
        {
            var b = new Balance();
            foreach (var (tier, size) in new[] { (1, 2), (2, 3), (3, 4), (4, 4) })
            {
                var w = Baskin.DefenseSchedule(b.facilityDefenseFirstWave, b.facilityDefenseWaveTurns, b.facilityDefenseWaves, b.facilityDefenseWaveBase, tier);
                Assert.AreEqual(3, w.Count);
                Assert.IsTrue(w.All(x => x.Count == size), "kademe " + tier);
            }
            // Tahtada da (kademe 3 → 4 makine)
            var B = First(DP(tier: 3));
            Assert.IsTrue(Baskin.DefenseWaves(B).All(x => x.Count == 4));
            Assert.AreEqual(4, End(B).Count);
        }

        /// <summary>
        /// Ek5-A3b (Ek5-S8 a): dalga takvimi tek odanın takvimidir: gecikme yok
        /// (sürüm 15'te terk edilen her oda sonraki dalgaları bir tur geciktirirdi). Tahtanın dalgaları, emirden önceki önizleme
        /// (<see cref="Simulation.DefenseSchedulePreview"/>) ve dengeden takvim aynı; her kademede.
        /// </summary>
        [Test]
        public void Schedule_SingleRoom_AllWavesHere_NoDelay()
        {
            var b = B0;
            string D(IEnumerable<Baskin.DefenseWave> w) => string.Join(" ", w.Select(x => $"{x.N}@{x.Arrive}x{x.Count}"));
            Assert.AreEqual("1@2x2 2@5x2 3@8x2", D(RaidChain.DefenseSchedule(b, 1)));
            var sim = ShelterEventKit.New(b, 79);
            foreach (int tier in new[] { 1, 2, 3 })
            {
                var B = First(DP(tier: tier), b);
                string board = D(Baskin.DefenseWaves(B));
                Assert.AreEqual(D(RaidChain.DefenseSchedule(b, tier)), board, "kademe " + tier);
                Assert.AreEqual(D(sim.DefenseSchedulePreview(tier)), board, "önizleme = tahta, kademe " + tier);
            }
        }

        // ---------- Kapı yok: İÇERİ ÇEKİL, terk, takipçi kalktı ----------
        /// <summary>
        /// Ek5-A3b (Ek5-S8 a): savunma tahtasında kapı karesi yoktur (kaçış yok, ileri geçit yok): kapı karesine basan uzman çıkmaz,
        /// <see cref="Baskin.EnterGate"/> verilmez, tur bitebilir; kapıda duran tur sonunda yerinde kalır (kapı sığınak değildir, kapıdan
        /// dönüş yok). Takipçi gelmez; son turda da aynı, kanat tutulur. Her kanatta. Ek5-Y5a: İÇERİ ÇEKİL'in reddi yoluyla birlikte kalktı
        /// (eski adı <c>NoWithdraw_DoorIsFloor_PassRefused_NoFollowers</c>).
        /// </summary>
        [Test]
        public void NoWithdraw_DoorIsFloor_OnlyWaves()
        {
            for (int w = 0; w < Wings.Count; w++)
            {
                var B = First(DP(w));
                string at = B.Room.Id;
                Assert.IsEmpty(Baskin.GateTiles(B), at);
                var team = Standing(B);
                for (int i = 0; i < team.Count && i < B.Room.West.Count; i++)
                {
                    Place(team[i], B.Room.West[i]);
                    Assert.IsFalse(Baskin.IsGateTile(B, team[i].X, team[i].Y), at);
                    Assert.IsFalse(Baskin.EnterGate(B, team[i].Id), at + ": kapıya girilmez");
                }
                Assert.IsTrue(Baskin.CanEndTurn(B), at);
                Assert.AreEqual("player", B.Phase, at);
                var keep = team.Select(u => u.X + ":" + u.Y).ToList();
                End(B);
                CollectionAssert.AreEqual(keep, Standing(B).Select(u => u.X + ":" + u.Y), at + ": kapıdakiler yerinde kalır");
                Assert.IsTrue(Standing(B).All(Baskin.OnBoard), at);
                Assert.IsTrue(B.Incoming.All(i => i.Wave > 0), at + ": takipçi yok");
                Assert.IsFalse(B.Log.Any(l => l.Text.Contains("terk edilen odadan")), at);
            }
            // Son tur: kapıdaki ekip tahtada kalır, kanat tutulur
            var C = First(DP());
            while (C.Turn < 10) End(C);
            var u0 = Standing(C)[0];
            Place(u0, C.Room.West[0]);
            Assert.IsTrue(Baskin.CanEndTurn(C));
            End(C);
            Assert.AreEqual("won", C.Phase);
            Assert.IsTrue(C.Units.Where(Baskin.IsSpecialist).All(u => !u.Out));
            var reps = new List<RoomReport>();
            var r = File(DP(), reps, C);
            Assert.AreEqual("won", r.End);
        }

        /// <summary>Sınır dolunca dalga makinesi kuyrukta bekler (karesiz tahmin), bir makine düşünce yerleşir.</summary>
        [Test]
        public void Queue_AtMaxEnemies_PlacedLater()
        {
            var p = DP();
            var B = First(p);
            // Altı pasif makine (kapıda değil): dalga 1'in biri yerleşir, biri kuyrukta kalır
            var spots = FreeTiles(B).Where(t => !B.Room.West.Any(w => Same(w, t)) && t.X >= 1 && t.X <= 4).ToList();
            Assert.GreaterOrEqual(spots.Count, 6);
            for (int i = 0; i < 6; i++) AddFoe(B, spots[i]);
            Assert.AreEqual(1, End(B, calm: false).Count);
            Assert.AreEqual(2, B.Turn);
            var w1 = Baskin.DefenseWaves(B)[0];
            Assert.AreEqual(1, w1.Arrived);
            Assert.AreEqual(1, w1.Queued);
            Passive(B);
            Assert.AreEqual(0, End(B, calm: false).Count, "sınır dolu: kuyrukta kalır");
            Assert.AreEqual(1, B.Incoming.Count(i => i.Wave == 1));
            // Kuyruk tahmini: sınır dolu → karesiz
            var view = Baskin.DefenseIncoming(B);
            Assert.AreEqual(-1, view.First(v => v.Wave == 1).X);
            Assert.AreEqual(B.Turn + 1, view.First(v => v.Wave == 1).Turn);
            // Bir makine düşünce kuyruk yerleşir
            var D = First(p);
            for (int i = 0; i < 6; i++) AddFoe(D, spots[i]);
            End(D, calm: false);
            Passive(D);
            Foes(D)[0].Dead = true;
            Assert.AreEqual(1, End(D, calm: false).Count);
            Assert.AreEqual(0, D.Incoming.Count(i => i.Wave == 1));
        }

        [Test]
        public void EntryOccupied_NearestFreeTileFromWest()
        {
            var B = First(DP());
            foreach (var w in B.Room.West) AddFoe(B, w);
            // Beklenen: batıdan yürüme uzaklığı en küçük boş zemin (y, x eşitlikte)
            var dist = new int[Baskin.N, Baskin.N];
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) dist[y, x] = -1;
            var q = new Queue<Baskin.Pt>();
            foreach (var w in B.Room.West) { dist[w.Y, w.X] = 0; q.Enqueue(w); }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    int x = c.X + d[0], y = c.Y + d[1];
                    if (x < 0 || y < 0 || x >= Baskin.N || y >= Baskin.N || dist[y, x] >= 0) continue;
                    if (Baskin.CellAt(B, x, y).T == "wall" || Baskin.CellAt(B, x, y).O != null) continue;
                    dist[y, x] = dist[c.Y, c.X] + 1;
                    q.Enqueue(new Baskin.Pt(x, y));
                }
            }
            var cands = FreeTiles(B).Where(t => dist[t.Y, t.X] >= 0).OrderBy(t => dist[t.Y, t.X]).ThenBy(t => t.Y).ThenBy(t => t.X).ToList();
            Passive(B);
            End(B, calm: false);
            var at = Spawned(B);
            Assert.AreEqual(2, at.Count);
            Assert.IsTrue(Same(cands[0], at[0]) && Same(cands[1], at[1]), $"{cands[0].X}{cands[0].Y}/{at[0].X}{at[0].Y}");
        }

        // ---------- Saha rölesi ----------
        /// <summary>Röle hedefin yerinde, canı dengeden (4), Siper +1; röle hedef dolap sayılmaz, adı Core'un nesne adlarında; kapı karesi
        /// yok (Ek5-A3b: sürüm 15'te röle yalnız üçüncü odadaydı, giriş ve ara odada yoktu).</summary>
        [Test]
        public void Relay_OnTarget_CoverAddsOne()
        {
            var p = DP();
            var H = First(p);
            Assert.AreEqual(RoomType.Target, H.Room.Type);
            Assert.AreEqual(1, H.Turn);
            Assert.IsEmpty(Baskin.GateTiles(H));
            Assert.AreEqual(4, Baskin.RelayHp(H));
            Assert.AreEqual(4, Baskin.RelayMax(H));
            Assert.IsEmpty(Baskin.TargetsLeft(H), "röle hedef dolap değildir");
            var t = H.Room.TargetAt.Value;
            Assert.AreEqual(Baskin.RelayKind, Baskin.CellAt(H, t.X, t.Y).O.K);
            // Kapanış (inceleme bulgusu 4): rölenin adı Core'un nesne adlarında; tahtadaki her nesnenin adı var (genel ObjNames[o.K] yolu atmaz)
            Assert.AreEqual("Saha rölesi", Baskin.ObjNames[Baskin.RelayKind]);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var o = Baskin.CellAt(H, x, y).O;
                    if (o != null) Assert.IsTrue(Baskin.ObjNames.ContainsKey(o.K), "adsız nesne: " + o.K);
                }
            // Siper: +1
            var pc = DP();
            pc.Perks = new List<string> { FacilityGear.Cover };
            Assert.AreEqual(5, Baskin.RelayHp(First(pc)));
            Assert.AreEqual(5, Baskin.RelayMax(First(pc)));
        }

        // ---------- Kazanma ve kaybetme ----------
        [Test]
        public void RelayBroken_Loses()
        {
            var H = First(DP());
            var t = H.Room.TargetAt.Value;
            Baskin.CellAt(H, t.X, t.Y).O.Hp = 1;
            var tek = Standing(H).First(u => u.Type == "tek");
            AwayFromRelay(H);
            var n = FreeNeighbor(H, t);
            Assert.IsNotNull(n);
            Place(tek, n.Value);
            Assert.IsTrue(Baskin.DoAct(H, tek.Id, t.X, t.Y));
            Assert.AreEqual("lost", H.Phase);
            Assert.AreEqual(Loc.T("Saha rölesi kırıldı."), H.OutcomeReason);
            Assert.IsTrue(H.FxList.Any(f => f.K == "relay-break"));
            Assert.AreEqual(-1, Baskin.RelayHp(H));
        }

        [Test]
        public void Lose_TeamDown_And_Retreat()
        {
            var B = First(DP());
            foreach (var u in Standing(B)) Down(B, u);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("lost", B.Phase);
            Assert.AreEqual(Loc.T("Ekibin tamamı yere düştü."), B.OutcomeReason);
            var C = First(DP());
            End(C);
            Assert.IsTrue(Baskin.Retreat(C), "savunmada geri çekilme verilebilir");
            Assert.AreEqual("lost", C.Phase);
            Assert.IsTrue(C.Retreated);
            var p = DP();
            var reps = new List<RoomReport>();
            var r = File(p, reps, C);
            Assert.IsTrue(r.Last);
            Assert.IsFalse(r.Success);
            Assert.IsFalse(RaidChain.Result(p, reps).Success);
        }

        [Test]
        public void HeldWithOneStanding()
        {
            var B = First(DP());
            foreach (var u in Standing(B).Skip(1)) Down(B, u);
            while (B.Phase == "player") End(B);
            Assert.AreEqual("won", B.Phase);
        }

        [Test]
        public void CheckWin_NoEscape_IsLoot_False()
        {
            var p = DP(0);
            Assert.AreEqual("loot", p.MissionKind);
            var B = First(p);
            Assert.IsFalse(Baskin.IsLoot(B), "savunmada ikmal kuralı yok");
            Assert.IsTrue(Baskin.IsLoot(First(Params(Wings[0], 41, 1, false))), "saldırıda ikmal");
            // Hedef dolap tahtaya konup kırılsa da kaçış başlamaz
            var tek = Standing(B).First(u => u.Type == "tek");
            var n = FreeNeighbor(B, new Baskin.Pt(tek.X, tek.Y));
            Assert.IsNotNull(n);
            Baskin.CellAt(B, n.Value.X, n.Value.Y).O = new Baskin.Obj { K = "node", Hp = 1, Max = 1 };
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, n.Value.X, n.Value.Y));
            Assert.IsNull(Baskin.CellAt(B, n.Value.X, n.Value.Y).O);
            Assert.IsFalse(B.Escape, "CheckWin savunmada kaçış başlatmaz");
            Assert.AreEqual("player", B.Phase);
        }

        // ---------- Şart, uyanma ----------
        /// <summary>Şartlı kanatta (kademe 3) savunma tahtası şartın parçalarını yerinde gösterir (planla aynı; hedefin yerinde saha
        /// rölesi), şart takvimi ve tetikleri yok, makineler yalnız dalgalardan gelir; tahtanın yapısı değişmez. Ek5-A3b: tek odanın
        /// kendisi (sürüm 15'te ara odaydı).</summary>
        [Test]
        public void EventRoom_NoSchedule_PartsInPlace_NoWake()
        {
            int w = Wings.FindIndex(x => x[0].Event != null);
            Assert.GreaterOrEqual(w, 0);
            var p = DP(w, tier: 3, events: true);
            var b = Bal(events: true);
            var C = First(p, b);
            Assert.IsNull(C.Ev, "şart takvimi ve tetikler yok");
            var plan = C.Room.PlanCells(3, true);
            var relay = Relay(C);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = C.Cells[y, x];
                    Assert.AreEqual(plan[y, x].T, c.T, $"{x},{y}");
                    if (x == relay.X && y == relay.Y) Assert.AreEqual(Baskin.RelayKind, c.O?.K, "hedefin yerinde röle");
                    else Assert.AreEqual(plan[y, x].O?.K, c.O?.K, $"{x},{y}");
                }
            int made = 0;
            while (C.Phase == "player") made += End(C).Count;
            Assert.AreEqual("won", C.Phase);
            Assert.AreEqual(Baskin.DefenseWaves(C).Sum(x => x.Count), made, "uyanma yok: makineler yalnız dalga");
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++) Assert.AreEqual(plan[y, x].T, C.Cells[y, x].T, "tahta yapısı değişmez");
        }

        // ---------- Makine aklı ----------
        [Test]
        public void MachineAi_PrefersRelay_AndWalksToIt()
        {
            var H = First(DP());
            var t = H.Room.TargetAt.Value;
            AwayFromRelay(H);
            // Röleye bitişik dron röleye nişan alır: 11; sağlam EMP uzmanına 10
            var n = FreeNeighbor(H, t);
            Assert.IsNotNull(n);
            var dron = AddFoe(H, n.Value);
            int toRelay = Array.FindIndex(Baskin.Dirs, d => n.Value.X + d[0] == t.X && n.Value.Y + d[1] == t.Y);
            Assert.AreEqual(11.0, Baskin.TestScore(H, dron, "shoot", toRelay));
            var emp = Standing(H).First(u => u.Type == "emp");
            emp.Hp = emp.Max = 3;
            var free = Enumerable.Range(0, 4).Where(d => d != toRelay && FreeAt(H, n.Value.X + Baskin.Dirs[d][0], n.Value.Y + Baskin.Dirs[d][1])).ToList();
            Assert.IsNotEmpty(free);
            Place(emp, new Baskin.Pt(n.Value.X + Baskin.Dirs[free[0]][0], n.Value.Y + Baskin.Dirs[free[0]][1]));
            Assert.AreEqual(10.0, Baskin.TestScore(H, dron, "shoot", free[0]));
            // Patlama alanındaki röle +6
            var bomba = AddFoe(H, new Baskin.Pt(0, 0), "bomba");
            Place(bomba, n.Value);
            dron.Dead = true;
            double withRelay = Baskin.TestScore(H, bomba, "blast", 0);
            var keep = Baskin.CellAt(H, t.X, t.Y).O;
            Baskin.CellAt(H, t.X, t.Y).O = null;
            double without = Baskin.TestScore(H, bomba, "blast", 0);
            Baskin.CellAt(H, t.X, t.Y).O = keep;
            Assert.AreEqual(6.0, withRelay - without, 1e-9);
            bomba.Dead = true;
            // Ekip yokken (tahtada uzman yok) bakım robotu röleye yürür
            foreach (var u in H.Units.Where(Baskin.IsSpecialist)) { u.Dead = true; u.Hp = 0; }
            var far = FreeTiles(H).Where(x => Math.Abs(x.X - t.X) + Math.Abs(x.Y - t.Y) >= 4).OrderByDescending(x => Math.Abs(x.X - t.X) + Math.Abs(x.Y - t.Y)).ToList();
            Assert.IsNotEmpty(far);
            var bot = AddFoe(H, far[0], "bakim");
            int d0 = Math.Abs(bot.X - t.X) + Math.Abs(bot.Y - t.Y);
            int best = Baskin.Reachable(H, bot).Select(x => Math.Abs(x.X - t.X) + Math.Abs(x.Y - t.Y)).DefaultIfEmpty(d0).Min();
            Assert.Less(best, d0, "röleye yaklaşan kare var");
            Baskin.TestPlan(H);
            Assert.AreEqual(best, Math.Abs(bot.X - t.X) + Math.Abs(bot.Y - t.Y), "röleye en çok yaklaşan kareye yürür (ilerleme terimi)");
        }

        // ---------- RNG ----------
        /// <summary>Dalga türleri dalga başına ayrı akıştan (tohum ve dalga numarası): aynı emir aynı türler, tahtanın akışından bağımsız;
        /// başka tohum başka türler. Ek5-A3b: tek oda (sürüm 15'te dalganın hangi odaya düştüğünden bağımsızdı).</summary>
        [Test]
        public void WaveTypes_SameStreamWhicheverBoard()
        {
            var p = DP(seed: 77, tier: 3);
            var B = First(p);
            var C = First(DP(seed: 77, tier: 3));
            C.Rs += 12345;   // tahtanın akışı türleri değiştirmez (türler kurulumda, ayrı akıştan)
            CollectionAssert.AreEqual(B.Incoming.Select(i => i.Wave + i.Type), First(p).Incoming.Select(i => i.Wave + i.Type));
            CollectionAssert.AreEqual(B.Incoming.Where(i => i.Wave == 1).Select(i => i.Type), C.Incoming.Where(i => i.Wave == 1).Select(i => i.Type));
            // Başka tohum başka türler (en az bir dalgada)
            var q = DP(seed: 78, tier: 3);
            var E = First(q);
            Assert.AreNotEqual(string.Join(",", B.Incoming.Select(i => i.Type)), string.Join(",", E.Incoming.Select(i => i.Type)));
        }

        [Test]
        public void BoardDraws_OnlyMachinePlan()
        {
            var B = First(DP());
            End(B, calm: false);
            for (int k = 0; k < 4 && B.Phase == "player"; k++)
            {
                int rs = B.Rs;
                End(B, calm: false);
                if (B.Phase != "player") break;
                int n = B.Units.Count(u => u.Side == 'e' && !u.Dead && u.Intent != null);
                Assert.AreEqual(unchecked((uint)(n * 0x6D2B79F5)), unchecked((uint)(B.Rs - rs)), "çekim = planlanan makine (t" + B.Turn + ")");
            }
        }

        // ---------- Geri alma ve aynı tahta ----------
        /// <summary>Geri alma savunma durumunu (gelecekler, dalgalar, röle) geri getirir: dalga gelmişken yürüyüş ve kapı karesine basış
        /// (Ek5-A3b: kapı düz zemindir, basmak çıkarmaz).</summary>
        [Test]
        public void Undo_RestoresDefenseState()
        {
            var C = First(DP());
            End(C, calm: false);
            Passive(C);
            Assert.IsNotEmpty(C.Incoming);
            var u = Standing(C)[0];
            var to = Baskin.Reachable(C, u).First(t => C.Room.West.All(w => !Same(w, t)));
            AssertUndoRestores(C, s => Baskin.DoMove(s, u.Id, to.X, to.Y), "yürüyüş");
            // Kapı karesine basış: dalga 1 kapıdaysa makineler kalkar, uzman kapının dibine konur
            foreach (var e in Foes(C)) { e.Dead = true; e.Intent = null; }
            var v = Standing(C)[1];
            var door = C.Room.West[0];
            var near = FreeNeighbor(C, door);
            Assert.IsNotNull(near);
            Place(v, near.Value);
            AssertUndoRestores(C, s => Baskin.DoMove(s, v.Id, door.X, door.Y), "kapı karesine basış");
            Assert.IsTrue(Baskin.DoMove(C, v.Id, door.X, door.Y));
            v = Fresh(C, v);
            Assert.IsTrue(Baskin.OnBoard(v) && !v.Out, "kapıya basan çıkmaz");
        }

        [Test]
        public void CopyInto_CoversEveryField_DefenseBoard()
        {
            var C = First(DP());
            End(C, calm: false);
            Passive(C);
            var u = Standing(C)[0];
            var to = Baskin.Reachable(C, u).First(t => !Baskin.IsGateTile(C, t.X, t.Y));
            string before = FullDump(C);
            Assert.IsTrue(Baskin.DoMove(C, u.Id, to.X, to.Y));
            int changed = 0;
            foreach (var f in typeof(Baskin.BState).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (f.Name == "Hist" || f.Name == "Phase" || f.IsInitOnly) continue;
                var val = f.GetValue(C);
                if (f.FieldType == typeof(int)) f.SetValue(C, (int)val + 7);
                else if (f.FieldType == typeof(bool)) f.SetValue(C, !(bool)val);
                else if (f.FieldType == typeof(string)) f.SetValue(C, (string)val + "x");
                else if (f.FieldType == typeof(double)) f.SetValue(C, (double)val + 1);
                else if (!f.FieldType.IsValueType) f.SetValue(C, null);
                else Assert.Fail("sınanmayan alan türü: " + f.Name);
                changed++;
            }
            Assert.GreaterOrEqual(changed, 44);
            Assert.IsTrue(Baskin.Undo(C));
            Assert.AreEqual(before, FullDump(C), "CopyInto bir alanı atlıyor");
        }

        /// <summary>Aynı emirden aynı tahta (tahta kayda girmez; kayıttan devamda emirden yeniden kurulur): imza aynı, başlangıç turu 1;
        /// iki tahta aynı oynanır. Ek5-A3b: tek oda, önceki rapor yok (sürüm 15'te iç oda raporlardan kurulurdu, "|V4:1:").</summary>
        [Test]
        public void Resume_SameBoardFromTheSameOrder()
        {
            var p = DP(seed: 5, tier: 2);
            var C1 = First(p);
            var C2 = Open(DP(seed: 5, tier: 2), new List<RoomReport>(), B0);
            Assert.AreEqual(Baskin.Signature(C1), Baskin.Signature(C2));
            StringAssert.Contains("|V1:", Baskin.Signature(C1));
            // İki tahta aynı oynanır
            End(C1, calm: false); End(C2, calm: false);
            Assert.AreEqual(Baskin.Signature(C1), Baskin.Signature(C2));
            Passive(C1); Passive(C2);
            End(C1); End(C2);
            Assert.AreEqual(Baskin.Signature(C1), Baskin.Signature(C2));
        }

        // ---------- Gövde kancası ----------
        [Test]
        public void IsExtracted_DefenseHook()
        {
            var p = DP();
            var a = new RaidParams();
            int room = FacilityMaps.AttackIndex;
            RoomMember M(string st, int body, int fell) => new RoomMember { State = st, Body = body, Fell = fell };
            var won = new RoomReport { Room = room, End = "won", Success = true, Last = true };
            var lost = new RoomReport { Room = room, End = "lost", Success = false, Last = true };
            Assert.IsTrue(RaidChain.IsExtracted(p, won, M("d", 0, room)), "ekibin odasında yatan");
            Assert.IsFalse(RaidChain.IsExtracted(p, won, M("d", 0, room - 1)), "terk edilen odada yatan");
            Assert.IsFalse(RaidChain.IsExtracted(p, won, M("a", 0, 0)));
            Assert.IsFalse(RaidChain.IsExtracted(p, lost, M("d", 0, room)), "kayıpta kimse");
            // Saldırı dalı aynen: yalnız Body 2
            Assert.IsFalse(RaidChain.IsExtracted(a, won, M("d", 0, room)));
            Assert.IsTrue(RaidChain.IsExtracted(a, won, M("d", 2, room)));
            // Uçtan uca: tek odada düşen uzman kazanılan savunmada çıkarılır
            var reps = new List<RoomReport>();
            var C = First(p);
            var fallen = Standing(C)[1];
            Down(C, fallen);
            while (C.Phase == "player") End(C);
            Assert.AreEqual("won", C.Phase);
            var r = File(p, reps, C);
            Assert.AreEqual(room, r.Team[fallen.Slot].Fell);
            var res = RaidChain.Result(p, reps);
            CollectionAssert.AreEqual(new[] { fallen.Slot }, res.Extracted);
            Assert.AreEqual(1, res.Down);
        }
    }
}
