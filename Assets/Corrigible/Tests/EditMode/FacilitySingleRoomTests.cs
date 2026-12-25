using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Ek 5 (Ek5-A3a), tek odalı tesis baskınının kapısı ve bitişi (sürüm 16; Ek5-S7 (c), Ek5-S60, Ek5-S5, Ek5-S59, Ek5-S58 (a)):
    /// <list type="bullet">
    /// <item>Kadro saldırı odasının kapısından girer: D8/E8 ((3,0)(4,0)), Katar'da H5/H4 ((7,3)(7,4)); kadronun ilk ikisi kapı karelerinde
    /// başlar. Kaçıştan önce kapı karesi yoktur (kapıya basmak çıkarmaz).</item>
    /// <item>Kaçış (kasa açıldı ya da taşıyıcısız görevde hedef kırıldı) kapıyı ÇIKIŞ yapar (<see cref="Baskin.IsFinalExit"/>): kendi
    /// yürüyüşüyle kapıya basan 22 Aralık 2026'dan beri kapıda durur ve Çık (EnterGate) ile çıkar; kapıya konan (çekilen, kurulumda duran) uzman tahtada kalır ve
    /// <see cref="Baskin.EnterGate"/> ile çıkar. Herkes çıkınca ya da süre dolunca biter; süre dolunca tahtada kalan "l".</item>
    /// <item>Sunucu görevi ve Mars çekirdeği aynı biter; kazanç hedefin kırılması, sonuç satırları aynı.</item>
    /// <item>Katar'ın takibi yok. Açık hat kaçış başlarken tur ekler. Kapıya erişim
    /// <see cref="Baskin.DoorReach"/> salt okuyucudur.</item>
    /// <item>Ek5-A3b: Eşik saldırı odasına +1 tur (Ek5-S57); önlem defterinin çift cidarı kademe 1'de de saldırı odasında (Ek5-S56);
    /// savunma tek oda (Ek5-S8 a): saha rölesi hedefin yerinde, ekip rölenin yanında, dalgalar kapıdan, İÇERİ ÇEKİL yok.</item>
    /// </list>
    /// Değişen bütün yollar <c>B.Room != null</c> arkasında; örnek tahta <see cref="RaidEngineTests"/>'te kilitli.
    /// </summary>
    public class FacilitySingleRoomTests
    {
        static Balance B0 => Bal(events: false);

        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        static (int, int)[] Xy(IEnumerable<Baskin.Pt> tiles) => tiles.Select(t => (t.X, t.Y)).ToArray();

        static readonly (int, int)[] DoorNorth = { (3, 0), (4, 0) }, DoorKatar = { (7, 3), (7, 4) };

        static List<IReadOnlyList<FacilityRoom>> ServerWings => Wings.Where(w => w[0].Mission == "server").ToList();

        static List<IReadOnlyList<FacilityRoom>> LootWings => Wings.Where(w => w[0].Mission == "loot").ToList();

        /// <summary>Kapısı kuzeyde (D8/E8) olan ilk sunucu kanadı (Katar değil; na_3 Katar'dır, kapısı H5/H4).</summary>
        static IReadOnlyList<FacilityRoom> NorthServer => ServerWings.First(w => w[0].Event != "katar");

        /// <summary>Kanadın tek tahtası (olaysız, raporsuz ilk ziyaret), makineler kalkmış.</summary>
        static Baskin.BState Calmed(RaidParams p)
        {
            var B = Open(p, new List<RoomReport>(), B0);
            Calm(B);
            return B;
        }

        /// <summary>Hedefi gerçek yoldan kırdırır (kaçış hamlenin kendisiyle başlar): tek hedef kalır, canı 1; Teknisyen (yoksa ilk
        /// uzman) hedefin boş bir komşusuna konur ve yeteneğini hedefe kullanır. Hamleden önce önizleme alınır ve döner.</summary>
        static Baskin.PreviewResult BreakTarget(Baskin.BState B)
        {
            var targets = Baskin.TargetsLeft(B);
            Assert.IsNotEmpty(targets, "hedef yok: " + B.Room.Id);
            foreach (var t in targets.Skip(1)) Baskin.CellAt(B, t.X, t.Y).O = null;
            var aim = Pt(targets[0].X, targets[0].Y);
            Baskin.CellAt(B, aim.X, aim.Y).O.Hp = 1;
            var u = Standing(B).FirstOrDefault(v => v.Type == "tek") ?? Standing(B).First();
            var near = FreeNeighbor(B, aim);
            Assert.IsNotNull(near, "hedefin boş komşusu yok: " + B.Room.Id);
            Place(u, near.Value);
            u.Moved = u.Acted = false;
            string dump = FullDump(B);
            var pv = Baskin.Preview(B, u.Id, aim.X, aim.Y);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi");
            Assert.IsTrue(Baskin.DoAct(B, u.Id, aim.X, aim.Y), "yetenek: " + B.Room.Id);
            return pv;
        }

        /// <summary>İkmal kasasını gerçek yoldan açtırır: Teknisyen (yoksa ilk uzman) kasanın boş bir komşusuna konur ve kasayı açar.
        /// Hamleden önce önizleme alınır ve döner; açan uzman <paramref name="opener"/>.</summary>
        static Baskin.PreviewResult OpenCrate(Baskin.BState B, out Baskin.Unit opener)
        {
            var cab = Baskin.TargetsLeft(B).Single();
            var aim = Pt(cab.X, cab.Y);
            opener = Standing(B).FirstOrDefault(v => v.Type == "tek") ?? Standing(B).First();
            var near = FreeNeighbor(B, aim);
            Assert.IsNotNull(near, "kasanın boş komşusu yok: " + B.Room.Id);
            Place(opener, near.Value);
            opener.Moved = opener.Acted = false;
            string dump = FullDump(B);
            var pv = Baskin.Preview(B, opener.Id, aim.X, aim.Y);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi");
            Assert.IsTrue(Baskin.DoAct(B, opener.Id, aim.X, aim.Y), "kasa: " + B.Room.Id);
            return pv;
        }

        // ---------- Giriş: kapı D8/E8, Katar H5/H4 ----------
        /// <summary>Her kanadın tek tahtası saldırı odasıdır (dizin 3); kapı kareleri ve çıkışlar D8/E8 (Katar H5/H4); kadronun 0. ve
        /// 1. üyesi kapı karelerinde, 2. üyesi kapı dışında başlar. Kaçıştan önce ileri geçit ve kapı karesi yok, tesisin girişi değil.
        /// Ek5-A1c'nin devri (Ek5-S71 b, saldırı odasında kepenk ve menfez): kapı kareleri düz zemindir (menfez ucu, kepenk, nesne yok);
        /// menfez kimseyi kapıya indirmez, kepenk kapıyı kapatmaz. Taranan kanatların içinde kepenkli ve menfezli odalar var.</summary>
        [Test]
        public void Entry_SquadStartsOnDoor_D8E8_KatarH5H4()
        {
            int katar = 0, tested = 0, shutters = 0, vents = 0;
            foreach (var wing in Wings)
            {
                var B = Open(Params(wing, 81, 1, false), new List<RoomReport>(), B0);
                string id = B.Room.Id;
                Assert.IsTrue(Baskin.IsAttackRoom(B), id);
                Assert.AreEqual(3, B.Room.Index, id);
                bool k = wing[0].Event == "katar";
                if (k) katar++;
                var door = k ? DoorKatar : DoorNorth;
                CollectionAssert.AreEqual(door, Xy(B.Room.West), id + ": kapı kareleri");
                CollectionAssert.AreEqual(door, Xy(B.Exits), id + ": çıkışlar");
                for (int slot = 0; slot < 2; slot++)
                    Assert.AreEqual(door[slot], (BySlot(B, slot).X, BySlot(B, slot).Y), id + ": kadro " + slot + " kapıda başlar");
                var third = BySlot(B, 2);
                Assert.IsFalse(door.Contains((third.X, third.Y)), id + ": 2. üye kapı dışında");
                Assert.IsTrue(Standing(B).All(Baskin.OnBoard), id);
                Assert.IsEmpty(Baskin.GateTiles(B), id + ": kaçıştan önce kapı karesi yok");
                Assert.IsFalse(Baskin.IsFinalExit(B), id);
                foreach (var (x, y) in door)
                {
                    var c = Baskin.CellAt(B, x, y);
                    Assert.IsTrue(c.T == "floor" && c.Vent == 0 && !c.Shutter && c.O == null, id + ": kapı karesi düz zemin " + (x, y));
                }
                if (B.Room.Shutter != null) shutters++;
                if (B.Room.Vents.Count > 0) vents++;
                tested++;
            }
            Assert.AreEqual(36, tested);
            Assert.AreEqual(3, katar, "Katar'ın üç odası (na)");
            Assert.Greater(shutters, 0, "kepenkli saldırı odası taranmadı");
            Assert.Greater(vents, 0, "menfezli saldırı odası taranmadı");

            // Olaylı emirde Katar'ın şartı tahtada, kapı yine H5/H4
            var K = Open(Params(Wing("na_1"), 11), new List<RoomReport>());
            Assert.AreEqual("katar", K.Ev?.Id);
            CollectionAssert.AreEqual(DoorKatar, Xy(K.Room.West));
        }

        /// <summary>Kapı tabelası GİRİŞ → ÇIKIŞ (sunumun okuduğu durum <see cref="Baskin.IsFinalExit"/>): kasa açılmadan kapı karesi
        /// yok ve tesisin girişi değil; kasa gerçek yoldan (yetenek) açılınca kaçış başlar, açan taşıyıcıdır, kapı kareleri batı girişidir.
        /// Önizleme kaçışı ve taşıyıcıyı uygulamayla aynı söyler.</summary>
        [Test]
        public void DoorSign_EntryUntilCrateOpens_ThenExit()
        {
            int tested = 0;
            foreach (var wing in LootWings.Take(6))
            {
                var B = Calmed(Params(wing, 81, 1, false));
                string id = B.Room.Id;
                Assert.IsFalse(B.Escape, id);
                Assert.IsFalse(Baskin.IsFinalExit(B), id + ": GİRİŞ");
                Assert.IsEmpty(Baskin.GateTiles(B), id);
                var pv = OpenCrate(B, out var opener);
                Assert.IsTrue(pv.Escape, id + ": önizleme kaçışı söyler");
                Assert.AreEqual(opener.Id, pv.Carrier, id + ": önizlemenin taşıyıcısı");
                Assert.IsTrue(B.Escape, id);
                Assert.AreEqual(opener.Id, B.Carrier, id);
                Assert.IsTrue(Baskin.IsFinalExit(B), id + ": ÇIKIŞ");
                CollectionAssert.AreEqual(Xy(B.Room.West), Xy(Baskin.GateTiles(B)), id + ": kapı kareleri batı girişi");
                tested++;
            }
            Assert.AreEqual(6, tested);
        }

        // ---------- Bitiş: Ek5-S7 (c) ----------
        /// <summary>
        /// Ek5-A2'nin devri (sürüm 15'in <c>FinalExit_OwnWalkOnly</c>'ı, saldırı odasının kaçışında). 22 Aralık 2026: kendi yürüyüşüyle
        /// kapıya basan çıkmaz, kapıda durur (kartın Çık satırı, EnterGate ile çıkar); kurulumda kapı karesinde duran uzman da tahtada kalır
        /// (evre "player") ve EnterGate ile çıkar; herkes çıkınca evre "won", rapor son, başarılı, bitiş "won", kadro "a". Bütün sunucu kanatları.
        /// </summary>
        [Test]
        public void FinalExit_OwnWalkOnly()
        {
            int tested = 0;
            foreach (var wing in ServerWings)
            {
                var p = Params(wing, 81, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                StartEscape(B);
                string id = B.Room.Id;
                Assert.IsTrue(Baskin.IsFinalExit(B), id);
                var w0 = B.Room.West[0];
                var w1 = B.Room.West[1];
                var u0 = BySlot(B, 0);
                var u1 = BySlot(B, 1);
                // Kurulumda kapıda duranlar kaçış başlarken çıkmaz
                Assert.AreEqual((w1.X, w1.Y), (u1.X, u1.Y), id);
                Assert.IsTrue(Baskin.OnBoard(u0) && Baskin.OnBoard(u1), id + ": kapıda duran tahtada");
                var near = FreeNeighbor(B, w0);
                if (near == null) continue;
                Place(u0, near.Value);
                Assert.IsTrue(Baskin.DoMove(B, u0.Id, w0.X, w0.Y), id);
                Assert.IsFalse(u0.Out, id + ": kapıya basan kapıda durur");
                Assert.IsTrue(Baskin.CanEnterGate(B, u0), id + ": Çık açık");
                Assert.AreEqual(Baskin.DoorReachState.AtDoor, Baskin.DoorReach(B).Single(r => r.Unit == u0.Id).State, id);
                Assert.IsTrue(Baskin.EnterGate(B, u0.Id), id);
                Assert.IsTrue(u0.Out, id + ": Çık ile çıkar");
                Assert.AreEqual("player", B.Phase, id);
                Assert.IsTrue(Baskin.OnBoard(u1), id + ": konan uzman tahtada");
                Assert.IsFalse(u1.Out, id);
                Assert.IsTrue(Baskin.EnterGate(B, u1.Id), id);
                Assert.IsTrue(u1.Out, id + ": EnterGate çıkarır");
                ToGate(B);
                Assert.AreEqual("won", B.Phase, id);
                Assert.IsTrue(B.Units.Where(Baskin.IsSpecialist).All(u => u.Out), id);
                var r = File(p, reps, B);
                Assert.IsTrue(r.Last, id);
                Assert.IsTrue(r.Success, id);
                Assert.AreEqual("won", r.End, id);
                Assert.IsTrue(r.Team.All(m => m.State == "a"), id);
                Assert.IsNull(RaidChain.Next(p, reps), id + ": tek oda");
                Assert.IsTrue(RaidChain.Result(p, reps).Success, id);
                tested++;
            }
            Assert.Greater(tested, 6);
        }

        /// <summary>Kaçışta Analist'in kancası dost uzmanı kapı karesine çeker: çekilen uzman çıkmaz, tahtada kalır (evre "player");
        /// EnterGate ile çıkar. Düz zemin, sunucu kanadı.</summary>
        [Test]
        public void FinalExit_PulledOntoDoor_StaysUntilEnterGate()
        {
            var B = Calmed(Params(NorthServer, 81, 1, false));
            var team = Standing(B);
            var ana = team.FirstOrDefault(u => u.Type == "ana");
            Assert.IsNotNull(ana, "kadroda Analist yok");
            var ally = team.First(u => u != ana);
            var rest = team.First(u => u != ana && u != ally);
            // Kayıt 28: kanca dostu kullananın yanına kadar çeker; kancacı D8'de, dost F8'den E8'e (kapı karesi) çekilir
            Flat(B, team.Select(u => u == ana ? Pt(3, 0) : u == ally ? Pt(5, 0) : Pt(6, 6)).ToArray());
            StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            Assert.IsTrue(Baskin.Targets(B, ana).Any(t => t.X == 5 && t.Y == 0), "kanca hattı");
            Assert.IsTrue(Baskin.DoAct(B, ana.Id, 5, 0));
            Assert.AreEqual((4, 0), (ally.X, ally.Y), "dost E8'e çekildi");
            Assert.IsTrue(Baskin.IsGateTile(B, ally.X, ally.Y));
            Assert.IsFalse(ally.Out, "çekilen uzman çıkmaz");
            Assert.IsTrue(Baskin.OnBoard(ally));
            Assert.AreEqual("player", B.Phase);
            Assert.IsTrue(Baskin.EnterGate(B, ally.Id));
            Assert.IsTrue(ally.Out);
            Assert.IsTrue(Baskin.OnBoard(rest), "öbürü tahtada");
            Assert.AreEqual("player", B.Phase);
        }

        /// <summary>
        /// 22 Aralık 2026: kapıdan çıkışın şartı (<see cref="Baskin.CanEnterGate"/>): kaçışta kapı karesinde duran uzman, yürüyüşünü ve
        /// yeteneğini harcamış olsa da çıkar; köpek tesisin girişinde çıkar; tutsak çıkmaz; kapı karesinde olmayan çıkmaz; makine evresinde
        /// çıkılmaz. Kapıda kendiliğinden düşmüş gövde çıkanla gitmez (yalnız sürüklenen gider: <c>Preview_EqualsApply_AtTheDoor</c>).
        /// </summary>
        [Test]
        public void EnterGate_Conditions()
        {
            var B = Calmed(Params(NorthServer, 81, 1, false));
            var team = Standing(B);
            Flat(B, Pt(4, 1), Pt(3, 2), Pt(6, 6));
            StartEscape(B);
            var u = team[0];
            Assert.IsFalse(Baskin.CanEnterGate(B, u), "kapıda değil");
            Assert.IsTrue(Baskin.DoMove(B, u.Id, 4, 0));
            Assert.IsTrue(Baskin.IsGateTile(B, 4, 0));
            u.Acted = true;
            Assert.IsTrue(Baskin.CanEnterGate(B, u), "yürüyüş ve yetenek harcanmış olsa da");
            B.Phase = "enemy";
            Assert.IsFalse(Baskin.CanEnterGate(B, u), "makine evresinde yok");
            Assert.IsFalse(Baskin.EnterGate(B, u.Id));
            B.Phase = "player";
            // Kapıda kendiliğinden yatan (sürüklenmemiş) gövde çıkanla gitmez
            var body = team[1];
            Down(B, body);
            body.X = 4; body.Y = 0;
            Assert.IsNull(Baskin.GateBodyOf(B, u));
            Assert.IsTrue(Baskin.EnterGate(B, u.Id));
            Assert.IsTrue(u.Out, "çıktı");
            Assert.IsFalse(body.Out, "sürüklenmeyen gövde kalır");
            Assert.AreEqual("player", B.Phase, "üçüncü uzman tahtada");
        }

        /// <summary>Kaçıştan önce kapıya basmak çıkarmaz: kapı karesi yok; kapıdan çıkıp kendi yürüyüşüyle kapı karesine geri dönen uzman
        /// tahtada kalır, EnterGate verilmez, kapı erişimi boş.</summary>
        [Test]
        public void BeforeEscape_SteppingOnDoorDoesNotExit()
        {
            foreach (var wing in new[] { NorthServer, LootWings.First(w => w[0].Event != "katar"), Wing("na_1") })
            {
                var B = Calmed(Params(wing, 81, 1, false));
                string id = B.Room.Id;
                var w0 = B.Room.West[0];
                var u0 = BySlot(B, 0);
                var near = FreeNeighbor(B, w0);
                Assert.IsNotNull(near, id);
                Place(u0, near.Value);
                Assert.IsTrue(Baskin.DoMove(B, u0.Id, w0.X, w0.Y), id);
                Assert.IsFalse(u0.Out, id + ": kaçıştan önce çıkılmaz");
                Assert.IsTrue(Baskin.OnBoard(u0), id);
                Assert.IsFalse(Baskin.EnterGate(B, u0.Id), id);
                Assert.IsEmpty(Baskin.DoorReach(B), id);
                Assert.AreEqual("player", B.Phase, id);
            }
        }

        /// <summary>İkmal: kasa açılır, taşıyıcı ve ekip kapıdan çıkar, baskın kazanılır (yük kadronun taşıyıcısında).</summary>
        [Test]
        public void Loot_CarrierExits_Won()
        {
            foreach (var wing in LootWings.Take(4))
            {
                var p = Params(wing, 81, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                OpenCrate(B, out var opener);
                ToGate(B);
                Assert.AreEqual("won", B.Phase, B.Room.Id);
                Assert.AreEqual(Loc.T("İkmal malzemeleri alındı. Ekip tahliye edildi."), B.OutcomeReason);
                var r = File(p, reps, B);
                Assert.AreEqual(opener.Slot, r.Cargo, B.Room.Id);
                Assert.IsTrue(r.Last && r.Success && r.End == "won");
            }
        }

        // ---------- Sunucu görevi ve Mars çekirdeği: Ek5-S60 ----------
        /// <summary>Sunucu görevi (kanat 3): hedef gerçek yoldan kırılır → kaçış (önizleme aynı söyler); kapıya basan Çık ile çıkar; herkes
        /// çıkınca kazanılır, sonuç satırı bugünkü "YZ düğümü kırıldı. Ekip tahliye edildi.".</summary>
        [Test]
        public void ServerMission_TargetBroken_Escape_AllOut_Won()
        {
            int tested = 0;
            foreach (var wing in ServerWings.Take(6))
            {
                var p = Params(wing, 81, 1, false);
                Assert.AreEqual("server", p.MissionKind);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                Assert.IsFalse(B.IsCore);
                var pv = BreakTarget(B);
                Assert.IsTrue(pv.Escape, B.Room.Id + ": önizleme kaçışı söyler");
                Assert.IsTrue(B.Escape && Baskin.IsFinalExit(B), B.Room.Id);
                Assert.IsEmpty(Baskin.TargetsLeft(B));
                ToGate(B);
                Assert.AreEqual("won", B.Phase, B.Room.Id);
                Assert.AreEqual(Loc.T("YZ düğümü kırıldı. Ekip tahliye edildi."), B.OutcomeReason);
                var r = File(p, reps, B);
                Assert.IsTrue(r.Last && r.Success && r.End == "won");
                Assert.AreEqual(-1, r.Cargo);
                tested++;
            }
            Assert.AreEqual(6, tested);
        }

        /// <summary>Mars çekirdeği (<see cref="RaidParams.IsCore"/>, Mars'ın sunucu kanadı): aynı bitiş; hedef çekirdek, sonuç satırları
        /// "Çekirdek yok edildi. Ekip tahliye edildi." ve süre dolunca "Çekirdek yok edildi. Ekipten 2/3 uzman çıktı." (kalan "l").</summary>
        [Test]
        public void MarsCore_SameEnding()
        {
            var mars = Plan79.Region(GameData.MarsId).Where(r => r.Mission == "server").ToList();
            Assert.IsNotEmpty(mars, "Mars'ın sunucu kanadı");
            var p = Params(new[] { mars[0] }, 81, 3, false);
            p.IsCore = true;
            var reps = new List<RoomReport>();
            var B = Open(p, reps, B0);
            Calm(B);
            Assert.IsTrue(B.IsCore, "çekirdek");
            Assert.IsTrue(Baskin.IsAttackRoom(B));
            Assert.IsTrue(Baskin.TargetsLeft(B).All(t => t.O.K == "core"), "hedef çekirdek");
            var pv = BreakTarget(B);
            Assert.IsTrue(pv.Escape);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            Assert.AreEqual(Loc.T("Çekirdek yok edildi. Ekip tahliye edildi."), B.OutcomeReason);
            var r = File(p, reps, B);
            Assert.IsTrue(r.Last && r.Success);
            CollectionAssert.AreEqual(new[] { "a", "a", "a" }, r.Team.Select(m => m.State));
        }

        // ---------- Katar ----------
        /// <summary>Katar (na_1, olaylı): kapı H5/H4; kaçışta kapının bitişiğinde makine varken ekip kapıdan çıkar, baskın
        /// biter (eski adı <c>Katar_DoorH5H4_EscapeExits_NoFollowNoDecouple</c>; takip ve AYIR Ek5-Y5a'da silindi).</summary>
        [Test]
        public void Katar_DoorH5H4_EscapeExits()
        {
            var p = Params(Wing("na_1"), 11);
            var reps = new List<RoomReport>();
            var B = Open(p, reps);
            Assert.AreEqual("katar", B.Ev?.Id);
            Calm(B);
            StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            CollectionAssert.AreEqual(DoorKatar, Xy(Baskin.GateTiles(B)));
            var w = B.Room.West[0];
            var spot = FreeNeighbor(B, w);
            Assert.IsNotNull(spot);
            AddMachine(B, "dron", spot.Value);
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            var r = File(p, reps, B);
            Assert.AreEqual("won", r.End);
        }

        // ---------- Kapıya erişim (DoorReach) ----------
        /// <summary>
        /// <see cref="Baskin.DoorReach"/>: tesisin girişinde tahtadaki uzmanlar birim sırasıyla; kapı karesinde duran "kapıda", bu tur
        /// kendi yürüyüşüyle kapıya basabilen "yetişir", öbürleri (uzak, yürümüş, kilitli) "YETİŞEMEZ"; çıkan listede yok. Kaçıştan önce
        /// boş. Salt okur: durum ve RNG değişmez.
        /// </summary>
        [Test]
        public void DoorReach_AtDoor_Reaches_Cannot()
        {
            var B = Calmed(Params(NorthServer, 81, 1, false));
            var team = Standing(B);
            Flat(B, Pt(3, 0), Pt(4, 1), Pt(7, 7));
            Assert.IsEmpty(Baskin.DoorReach(B), "kaçıştan önce boş");
            StartEscape(B);
            string dump = FullDump(B);
            int rs = B.Rs;
            var reach = Baskin.DoorReach(B);
            Assert.AreEqual(dump, FullDump(B), "salt okur");
            Assert.AreEqual(rs, B.Rs, "RNG çekmez");
            CollectionAssert.AreEqual(team.Select(u => u.Id).OrderBy(i => i), reach.Select(r => r.Unit).OrderBy(i => i));
            CollectionAssert.AreEqual(B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u)).Select(u => u.Id), reach.Select(r => r.Unit), "birim sırası");
            Baskin.DoorReachState Of(Baskin.Unit u) => Baskin.DoorReach(B).Single(r => r.Unit == u.Id).State;
            Assert.AreEqual(Baskin.DoorReachState.AtDoor, Of(team[0]));
            Assert.AreEqual(Baskin.DoorReachState.Reaches, Of(team[1]));
            Assert.AreEqual(Baskin.DoorReachState.Cannot, Of(team[2]), "YETİŞEMEZ");

            // Kilitli uzman yetişemez; yürümüş uzman yetişemez
            team[1].Locked = true; team[1].Moved = true;
            Assert.AreEqual(Baskin.DoorReachState.Cannot, Of(team[1]));
            team[1].Locked = false; team[1].Moved = false;
            Assert.AreEqual(Baskin.DoorReachState.Reaches, Of(team[1]));

            // Kapıdaki EnterGate ile çıkar: listeden düşer
            Assert.IsTrue(Baskin.EnterGate(B, team[0].Id));
            Assert.IsFalse(Baskin.DoorReach(B).Any(r => r.Unit == team[0].Id), "çıkan listede yok");
            Assert.AreEqual(2, Baskin.DoorReach(B).Count);
        }

        // ---------- Geri alma ve önizleme ----------
        /// <summary>Kapıdan çıkış geri alınır (tam döküm ve imza): kendi yürüyüşüyle kapıya basan ve kapıda duranın EnterGate'i. Son
        /// uzmanın çıkışı baskını bitirir (evre "won"; biten tahtada geri alma yok).</summary>
        [Test]
        public void DoorExit_UndoRestores()
        {
            var B = Calmed(Params(ServerWings[1], 81, 1, false));
            StartEscape(B);
            var w0 = B.Room.West[0];
            var u0 = BySlot(B, 0);
            var u1 = BySlot(B, 1);
            var near = FreeNeighbor(B, w0);
            Assert.IsNotNull(near);
            Place(u0, near.Value);
            AssertUndoRestores(B, s => Baskin.DoMove(s, u0.Id, w0.X, w0.Y), "kapıya yürüyüş");
            AssertUndoRestores(B, s => Baskin.EnterGate(s, u1.Id), "kapıda duranın çıkışı");
            Assert.IsTrue(Baskin.DoMove(B, u0.Id, w0.X, w0.Y));
            Assert.IsFalse(Fresh(B, u0).Out, "22 Aralık 2026: kapıya basan durur");
            AssertUndoRestores(B, s => Baskin.EnterGate(s, u0.Id), "yürüyerek gelenin çıkışı");
            Assert.IsTrue(Baskin.EnterGate(B, u0.Id));
            Assert.IsTrue(Fresh(B, u0).Out);
            Assert.IsTrue(Baskin.EnterGate(B, u1.Id));
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            Assert.IsFalse(Baskin.Undo(B), "biten tahtada geri alma yok");
        }

        /// <summary>Önizleme = uygulama, kapıda: son uzman yatan gövdeyi sırtlar (önizlemenin efektleri ve yer değişimleri uygulamayla aynı,
        /// asıl durum değişmez), sonra kapıya taşır. 22 Aralık 2026: ikisi kapıda durur, baskın sürer; uzmanın Çık'ı (EnterGate) gövdeyle
        /// birlikte çıkarır, baskın biter.</summary>
        [Test]
        public void Preview_EqualsApply_AtTheDoor()
        {
            var B = Calmed(Params(NorthServer, 81, 1, false));
            Flat(B, Pt(3, 1), Pt(3, 2));
            StartEscape(B);
            var u = BySlot(B, 0);
            var body = BySlot(B, 1);
            Down(B, body);
            Assert.IsTrue(Baskin.LyingBody(body));
            string dump = FullDump(B);
            var pv = Baskin.PreviewAction(B, u.Id, Baskin.ActCarry, body.X, body.Y, body.Id);
            Assert.IsNotNull(pv);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi");
            Assert.IsFalse(pv.Won);
            var before = B.Units.ToDictionary(v => v.Id, v => (v.X, v.Y));
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActCarry, body.X, body.Y, body.Id), "sırtlama");
            CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj), B.FxList.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj), "efektler");
            var moved = B.Units.Where(v => before.ContainsKey(v.Id) && before[v.Id] != (v.X, v.Y)).Select(v => v.Id).OrderBy(i => i);
            CollectionAssert.AreEqual(moved, pv.Moves.Select(m => m.Unit).OrderBy(i => i), "yer değişimleri");
            Assert.IsTrue(Baskin.DoMove(B, u.Id, 3, 0), "taşıyarak kapıya yürüme");
            Assert.AreEqual("player", B.Phase);
            Assert.IsFalse(u.Out || body.Out, "ikisi kapıda");
            Assert.AreEqual((3, 0), (u.X, u.Y));
            Assert.AreEqual((3, 0), (body.X, body.Y), "gövde taşıyanın karesinde");
            Assert.IsTrue(Baskin.CanEnterGate(B, u));
            Assert.AreSame(body, Baskin.GateBodyOf(B, u), "taşınan gövde Çık'ta onunla");
            Assert.IsTrue(Baskin.EnterGate(B, u.Id));
            Assert.AreEqual("won", B.Phase);
            Assert.IsTrue(u.Out && body.Out, "Çık: uzman ve gövde çıktı");
            var r = RaidChain.Report(B.Params, new List<RoomReport>(), B);
            Assert.AreEqual(2, r.Team[body.Slot].Body, "gövde tesisten çıkarıldı");
        }

        // ---------- Açık hat ----------
        /// <summary>Açık hat emirdeyse kaçış başladığı anda (kasa açıldı, hedef kırıldı) kopya dolapları sonraki <c>facilityOpenLineTurns</c>
        /// tur makine uyandırmaz (kayıt 27: tur sınırı yok, süre eklemez); kazanım yoksa değişmez. RNG çekmez; geri alma eski hâli getirir;
        /// önizlemenin kopyasında aynı kural uygulanır.</summary>
        [Test]
        public void OpenLine_QuietsCabinetsWhenEscapeBegins()
        {
            int extra = Bal().facilityOpenLineTurns;
            Assert.Greater(extra, 0, "denge: Açık hat turu");
            Assert.AreEqual(0, MoveRules.From(Bal(), Params(LootWings[0], 81)).OpenLineTurns, "kazanım yok");
            foreach (bool perk in new[] { false, true })
                foreach (var wing in new[] { LootWings[0], ServerWings[0] })
                {
                    var p = Params(wing, 81, 1, false);
                    if (perk) p.Perks = new List<string> { FacilityGear.OpenLine };
                    var B = Calmed(p);
                    string id = B.Room.Id + (perk ? " Açık hat" : "");
                    Assert.AreEqual(perk ? extra : 0, B.Moves.OpenLineTurns, id);
                    int quiet = B.QuietTurns, rs = B.Rs;
                    var C = B.Clone();
                    if (wing[0].Mission == "loot") OpenCrate(B, out _);
                    else BreakTarget(B);
                    Assert.IsTrue(B.Escape, id);
                    Assert.AreEqual(perk ? B.Turn + extra : quiet, B.QuietTurns, id + ": susan dolaplar");
                    Assert.AreEqual(rs, B.Rs, id + ": RNG çekmez");
                    if (wing[0].Mission == "loot") OpenCrate(C, out _);
                    else BreakTarget(C);
                    Assert.AreEqual(B.QuietTurns, C.QuietTurns, id + ": kopya = asıl");
                    Assert.IsTrue(Baskin.Undo(B), id);
                    Assert.IsFalse(B.Escape, id);
                    Assert.AreEqual(quiet, B.QuietTurns, id + ": geri alma");
                }
        }

        // ---------- Ek5-A3b: Eşik, çift cidar, savunma ----------
        /// <summary>Eşik (kayıt 27): saldırı odasında makineler ilk <c>facilityThresholdTurns</c> tur yürüyemez (kurulumun planı dahil); yerinden
        /// ateş edebilir. Kazanımsız emirde sınır yok. Her kanatta.</summary>
        [Test]
        public void Threshold_MachinesStandStillAtFirst()
        {
            var b = B0;
            Assert.AreEqual(1, b.facilityThresholdTurns);
            foreach (var wing in Wings)
            {
                var p = Params(wing, 81, 1, false);
                var q = Params(wing, 81, 1, false);
                q.Perks = new List<string> { FacilityGear.Threshold };
                string id = wing[0].Id;
                Assert.AreEqual(0, RaidChain.Setup(b, wing[0], p).ThresholdTurns, id);
                Assert.AreEqual(b.facilityThresholdTurns, RaidChain.Setup(b, wing[0], q).ThresholdTurns, id + ": Eşik");
                Assert.AreEqual(0, Open(p, new List<RoomReport>(), b).StillTurns, id);
                Assert.AreEqual(b.facilityThresholdTurns, Open(q, new List<RoomReport>(), b).StillTurns, id + ": Eşik");
            }
        }

        /// <summary>Çift cidar (Ek5-S56): önlem defterinde yıkım kademe 1'de de saldırı odası <c>facilityDoubleWalls</c> (2) çift duvar alır;
        /// kademe 2 onun iki katını (Ek5-S75 b, kayıt 26) ve 1.'nin duvarlarını içerir; tahta = bina planı. Önlemsiz emirde çift duvar yok.
        /// Her kanatta (olaysız).</summary>
        [Test]
        public void DoubleWall_Level1_InAttackRoom()
        {
            var b = B0;
            int full = 0, full2 = 0;
            foreach (var wing in Wings)
            {
                var room = wing[0];
                var p1 = Params(wing, 81, 1, false);
                p1.Counters = new List<int> { 0, 1, 0, 0, 0, 0 };
                var p2 = Params(wing, 81, 1, false);
                p2.Counters = new List<int> { 0, 2, 0, 0, 0, 0 };
                var B1 = Open(p1, new List<RoomReport>(), b);
                var B2 = Open(p2, new List<RoomReport>(), b);
                var d1 = Doubles(B1);
                Assert.IsNotEmpty(d1, room.Id + ": kademe 1'de çift cidar");
                Assert.LessOrEqual(d1.Length, b.facilityDoubleWalls, room.Id);
                if (d1.Length == b.facilityDoubleWalls) full++;
                var d2 = Doubles(B2);
                CollectionAssert.IsSubsetOf(d1, d2, room.Id + ": kademe 2, 1.'nin duvarlarını içerir");
                Assert.LessOrEqual(d2.Length, 2 * b.facilityDoubleWalls, room.Id);
                if (d2.Length == 2 * b.facilityDoubleWalls) full2++;
                var plan = room.PlanCells(1, false);
                Baskin.ApplyCounterCells(plan, room, false, p1.Counters, b);
                var dp = new List<(int, int)>();
                for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (plan[y, x].Double) dp.Add((x, y));
                CollectionAssert.AreEqual(d1, dp.ToArray(), room.Id + ": tahta = plan");
                Assert.IsEmpty(Doubles(Open(Params(wing, 81, 1, false), new List<RoomReport>(), b)), room.Id + ": önlemsiz");
            }
            Assert.Greater(full, Wings.Count * 9 / 10, "kanatların çoğunda iki çift duvar");
            Assert.Greater(full2, Wings.Count * 8 / 10, "kademe 2: kanatların çoğunda dört çift duvar (ölçüm 32/36)");
        }

        static (int, int)[] Doubles(Baskin.BState B)
        {
            var o = new List<(int, int)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).Double) o.Add((x, y));
            return o.ToArray();
        }

        /// <summary>Savunma (Ek5-S8 a) tek oda, kanadın saldırı odası: hedefin yeri boş zemin, üç telsiz istasyonu planın karelerinde; ekip
        /// hedefin eski yerinin çevresinde, kapı karesinde değil; dalgalar kapıdan (D8/E8, Katar H5/H4); kapı karesi yok, kapıya giriş verilmez;
        /// terk ve takipçi yok. Her kanatta.</summary>
        [Test]
        public void Defense_SingleRoom_ThreeStations_TeamAroundTarget_WavesFromDoor_NoWithdraw()
        {
            foreach (var wing in Wings)
            {
                var p = Params(wing, 81, 1, false);
                p.Mode = "defense";
                var B = Open(p, new List<RoomReport>(), B0);
                string id = B.Room.Id;
                Assert.IsTrue(Baskin.IsDefense(B) && Baskin.IsAttackRoom(B), id);
                var t = B.Room.TargetAt.Value;
                Assert.IsNull(Baskin.CellAt(B, t.X, t.Y).O, id + ": hedefin yeri boş");
                Assert.AreEqual(3, Baskin.Stations(B).Count, id + ": üç istasyon");
                var team = Standing(B);
                Assert.IsTrue(team.Any(u => System.Math.Abs(u.X - t.X) + System.Math.Abs(u.Y - t.Y) <= 1), id + ": ekip hedefin eski yerinde");
                Assert.IsTrue(team.All(u => Baskin.CellAt(B, u.X, u.Y).Door == 0), id + ": kapıda kimse yok");
                CollectionAssert.AreEquivalent(wing[0].Event == "katar" ? DoorKatar : DoorNorth, Xy(B.Room.West), id);
                var view = Baskin.DefenseIncoming(B);
                Assert.IsTrue(view.Take(2).All(v => B.Room.West.Any(w => w.X == v.X && w.Y == v.Y)), id + ": dalga kapıdan");
                Assert.IsEmpty(Baskin.GateTiles(B), id);
                Place(team[0], B.Room.West[0]);
                Assert.IsFalse(Baskin.EnterGate(B, team[0].Id), id + ": kapıya girilmez");
                Assert.IsTrue(B.Incoming.All(i => i.Wave > 0), id + ": takipçi yok");
            }
        }
    }
}
