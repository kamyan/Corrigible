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
    /// yürüyüşüyle kapıya basan hemen çıkar (Out); kapıya konan (çekilen, kurulumda duran) uzman tahtada kalır ve
    /// <see cref="Baskin.EnterGate"/> ile çıkar. Herkes çıkınca ya da süre dolunca biter; süre dolunca tahtada kalan "l".</item>
    /// <item>Sunucu görevi ve Mars çekirdeği aynı biter; kazanç hedefin kırılması, sonuç satırları aynı.</item>
    /// <item>Katar'ın takibi yok. Açık hat kaçış başlarken tur ekler. Kapıya erişim
    /// <see cref="Baskin.DoorReach"/> salt okuyucudur.</item>
    /// <item>Ek5-A3b: Eşik saldırı odasına +1 tur (Ek5-S57); önlem defterinin çift cidarı kademe 1'de de saldırı odasında (Ek5-S56);
    /// savunma tek oda (Ek5-S8 a): saha rölesi hedefin yerinde, ekip rölenin yanında, dalgalar kapıdan, İÇERİ ÇEKİL yok.</item>
    /// <item>Ek5-A3c: donanım saldırı odasında tahta nesnesi (Ek5-S9 a; canı türüne göre dengeden); kırılınca etkisi aynı baskında sonraki
    /// turdan (pano: kopya dolapları 2 tur uyanmaz; anten: sonraki uyanmada 1 makine eksik; vana: makineler 1 tur yürümez); satırları
    /// Ek5-A5'ten beri kırılma anının sözüyle ("etkisi sonraki turdan başlar", "sonraki {0} tur"; antenin satırı hazırlık satırının
    /// aynısı); savunmada etkisiz.</item>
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

        /// <summary>Oyuncu evresi sürdükçe turu bitirir (makineler kalkmış; süre dolana kadar).</summary>
        static void RunOut(Baskin.BState B)
        {
            for (int guard = 0; guard < 40 && B.Phase == "player"; guard++)
            {
                Assert.IsTrue(Baskin.EndTurn(B), "EndTurn t" + B.Turn);
                Calm(B);
            }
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
        /// Ek5-A2'nin devri (sürüm 15'in <c>FinalExit_OwnWalkOnly</c>'ı, saldırı odasının kaçışında): kendi yürüyüşüyle kapıya
        /// basan hemen çıkar; kurulumda kapı karesinde duran uzman tahtada kalır (evre "player") ve EnterGate ile çıkar; herkes
        /// çıkınca evre "won", rapor son, başarılı, bitiş "won", kadro "a". Bütün sunucu kanatları.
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
                Assert.IsTrue(u0.Out, id + ": kendi yürüyüşüyle çıkar");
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
            Flat(B, team.Select(u => u == ana ? Pt(0, 0) : u == ally ? Pt(5, 0) : Pt(6, 6)).ToArray());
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

        /// <summary>Kaçışta süre dolar: kapıdan çıkanlar "a", tahtada kalan "l" (geride kaldı, ölür). Sunucu görevi hedef kırıldığı için
        /// kazanılır ("YZ düğümü kırıldı. Ekipten 2/3 uzman çıktı."); ikmalde geride kalan taşıyıcıysa yük kaybedilir.</summary>
        [Test]
        public void Escape_TimeUp_LeftOnBoardIsL()
        {
            foreach (var wing in ServerWings.Take(3))
            {
                var p = Params(wing, 81, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                StartEscape(B);
                ToGate(B, BySlot(B, 0));
                ToGate(B, BySlot(B, 1));
                var late = BySlot(B, 2);
                Assert.IsTrue(Baskin.OnBoard(late));
                Assert.AreEqual("player", B.Phase, "tahtada uzman var");
                RunOut(B);
                Assert.AreEqual("won", B.Phase, B.Room.Id);
                Assert.IsTrue(late.Left && late.Dead, "geride kaldı");
                Assert.AreEqual(Loc.F("YZ düğümü kırıldı. Ekipten {0}/{1} uzman çıktı.", 2, 3), B.OutcomeReason);
                var r = File(p, reps, B);
                CollectionAssert.AreEqual(new[] { "a", "a", "l" }, r.Team.Select(m => m.State).ToArray(), B.Room.Id);
                Assert.IsTrue(r.Last && r.Success);
            }

            // İkmal: taşıyıcı geride kalır
            {
                var p = Params(LootWings[0], 81, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                StartEscape(B);
                var carrier = B.Units.First(u => u.Id == B.Carrier);
                foreach (var u in Standing(B).Where(u => u != carrier).ToList()) ToGate(B, u);
                Assert.AreEqual("player", B.Phase);
                if (Baskin.IsGateTile(B, carrier.X, carrier.Y))
                {
                    var spot = FreeNeighbor(B, Pt(carrier.X, carrier.Y));
                    Assert.IsNotNull(spot);
                    Place(carrier, spot.Value);
                }
                RunOut(B);
                Assert.AreEqual("lost", B.Phase);
                Assert.IsTrue(carrier.Left);
                Assert.AreEqual(Loc.T("Süre doldu: ekip malzemelerle çıkamadı."), B.OutcomeReason);
                var r = File(p, reps, B);
                Assert.AreEqual("l", r.Team[carrier.Slot].State);
                Assert.AreEqual(-2, r.Cargo);
                Assert.IsFalse(r.Success);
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
        /// <summary>Sunucu görevi (kanat 3): hedef gerçek yoldan kırılır → kaçış (önizleme aynı söyler); kapıya basan çıkar; herkes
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
            foreach (bool late in new[] { false, true })
            {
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
                if (!late)
                {
                    ToGate(B);
                    Assert.AreEqual("won", B.Phase);
                    Assert.AreEqual(Loc.T("Çekirdek yok edildi. Ekip tahliye edildi."), B.OutcomeReason);
                }
                else
                {
                    var stay = BySlot(B, 2);
                    foreach (var u in Standing(B).Where(u => u != stay).ToList()) ToGate(B, u);
                    if (Baskin.IsGateTile(B, stay.X, stay.Y)) Place(stay, FreeNeighbor(B, Pt(stay.X, stay.Y)).Value);
                    RunOut(B);
                    Assert.AreEqual("won", B.Phase);
                    Assert.AreEqual(Loc.F("Çekirdek yok edildi. Ekipten {0}/{1} uzman çıktı.", 2, 3), B.OutcomeReason);
                }
                var r = File(p, reps, B);
                Assert.IsTrue(r.Last && r.Success);
                Assert.AreEqual(late ? "l" : "a", r.Team[2].State);
            }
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
            Assert.IsTrue(Fresh(B, u0).Out);
            Assert.IsTrue(Baskin.EnterGate(B, u1.Id));
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            Assert.IsFalse(Baskin.Undo(B), "biten tahtada geri alma yok");
        }

        /// <summary>Önizleme = uygulama, kapıda: son uzman yatan gövdeyi kapıya sürükler; önizleme baskının bittiğini söyler, efektler ve
        /// yer değişimleri uygulamayla aynı, asıl durum değişmez; uygulamada ikisi de çıkar, baskın biter.</summary>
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
            Assert.IsTrue(Baskin.ActionTargets(B, u, Baskin.ActDrag, body.Id).Any(t => t.X == 3 && t.Y == 0), "kapıya sürükleme");
            string dump = FullDump(B);
            var pv = Baskin.PreviewAction(B, u.Id, Baskin.ActDrag, 3, 0, body.Id);
            Assert.IsNotNull(pv);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi");
            Assert.IsTrue(pv.Won, "önizleme: son uzman çıkar, baskın biter");
            var before = B.Units.ToDictionary(v => v.Id, v => (v.X, v.Y));
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActDrag, 3, 0, body.Id));
            Assert.AreEqual("won", B.Phase);
            Assert.IsTrue(u.Out && body.Out, "uzman ve gövde çıktı");
            CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj), B.FxList.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj), "efektler");
            var moved = B.Units.Where(v => before.ContainsKey(v.Id) && before[v.Id] != (v.X, v.Y)).Select(v => v.Id).OrderBy(i => i);
            CollectionAssert.AreEqual(moved, pv.Moves.Select(m => m.Unit).OrderBy(i => i), "yer değişimleri");
            var r = RaidChain.Report(B.Params, new List<RoomReport>(), B);
            Assert.AreEqual(2, r.Team[body.Slot].Body, "gövde tesisten çıkarıldı");
        }

        // ---------- Açık hat: Ek5-S58 (a) ----------
        /// <summary>Açık hat emirdeyse kaçış başladığı anda (kasa açıldı, hedef kırıldı) tur bütçesi +<c>facilityOpenLineTurns</c>; kazanım
        /// yoksa değişmez. RNG çekmez; geri alma eski bütçeyi getirir; önizleme asıl durumu değiştirmez, aynı kural kopyada uygulanır
        /// (kopyada yetenek = asıl hamle).</summary>
        [Test]
        public void OpenLine_AddsTurnsWhenEscapeBegins()
        {
            int extra = System.Math.Max(0, Bal().facilityOpenLineTurns);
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
                    int max = B.MaxTurns, rs = B.Rs;
                    var C = B.Clone();
                    if (wing[0].Mission == "loot") OpenCrate(B, out _);
                    else BreakTarget(B);
                    Assert.IsTrue(B.Escape, id);
                    Assert.AreEqual(max + (perk ? extra : 0), B.MaxTurns, id + ": tur bütçesi");
                    Assert.AreEqual(rs, B.Rs, id + ": RNG çekmez");
                    // Aynı hamle kopyada (önizlemenin yolu): aynı bütçe
                    if (wing[0].Mission == "loot") OpenCrate(C, out _);
                    else BreakTarget(C);
                    Assert.AreEqual(B.MaxTurns, C.MaxTurns, id + ": kopya = asıl");
                    // Geri alma kaçışı ve eki geri alır
                    Assert.IsTrue(Baskin.Undo(B), id);
                    Assert.IsFalse(B.Escape, id);
                    Assert.AreEqual(max, B.MaxTurns, id + ": geri alma");
                }
        }

        /// <summary>Açık hat bir kez eklenir: kaçış başladıktan sonraki hamleler bütçeyi yeniden uzatmaz; kaçışın geri alınması ve yeniden
        /// başlaması bir kez ekler (geri alma tam durumu getirir).</summary>
        [Test]
        public void OpenLine_AddsOnce_UndoRestores()
        {
            var p = Params(LootWings[0], 81, 1, false);
            p.Perks = new List<string> { FacilityGear.OpenLine };
            var B = Calmed(p);
            int max = B.MaxTurns;
            var cab = Baskin.TargetsLeft(B).Single();
            var opener = Standing(B).FirstOrDefault(v => v.Type == "tek") ?? Standing(B).First();
            var near = FreeNeighbor(B, Pt(cab.X, cab.Y));
            Assert.IsNotNull(near);
            Place(opener, near.Value);
            AssertUndoRestores(B, s => Baskin.DoAct(s, opener.Id, cab.X, cab.Y), "kasa (Açık hat)");
            Assert.AreEqual(max, B.MaxTurns);
            Assert.IsTrue(Baskin.DoAct(B, opener.Id, cab.X, cab.Y));
            int after = B.MaxTurns;
            Assert.Greater(B.Moves.OpenLineTurns, 0);
            Assert.AreEqual(max + B.Moves.OpenLineTurns, after, "kasa açılınca ek");
            // Kaçış sürerken turlar ve hamleler bütçeyi yeniden uzatmaz
            for (int i = 0; i < 2 && B.Phase == "player"; i++)
            {
                Assert.IsTrue(Baskin.EndTurn(B));
                Calm(B);
                Assert.AreEqual(after, B.MaxTurns, "kaçışta ek bir kez");
            }
            Assert.IsTrue(B.Escape);
        }

        // ---------- Ek5-A3b: Eşik, çift cidar, savunma ----------
        /// <summary>Eşik (Ek5-S57): gidişte saldırı odasına +<c>facilityThresholdTurns</c> (1): her kanatta 8 → 9 ("kisa" özellikli
        /// bölgede 7 → 8, <see cref="Baskin.FirstVisitTurns"/>); kazanımsız değişmez. Tahta kurulumun süresiyle kurulur.</summary>
        [Test]
        public void Threshold_AttackRoomPlusOne()
        {
            var b = B0;
            Assert.AreEqual(1, b.facilityThresholdTurns);
            foreach (var wing in Wings)
            {
                var p = Params(wing, 81, 1, false);
                var q = Params(wing, 81, 1, false);
                q.Perks = new List<string> { FacilityGear.Threshold };
                string id = wing[0].Id;
                int plain = Baskin.FirstVisitTurns(b.facilityTargetTurns, wing[0], p.Traits);
                Assert.AreEqual(b.facilityTargetTurns, RaidChain.Setup(b, wing[0], p).Turns, id);
                Assert.AreEqual(b.facilityTargetTurns + b.facilityThresholdTurns, RaidChain.Setup(b, wing[0], q).Turns, id + ": Eşik");
                Assert.AreEqual(plain, Open(p, new List<RoomReport>(), b).MaxTurns, id);
                Assert.AreEqual(plain + b.facilityThresholdTurns, Open(q, new List<RoomReport>(), b).MaxTurns, id + ": Eşik");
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

        /// <summary>Savunma (Ek5-S8 a) tek oda, kanadın saldırı odası: saha rölesi hedefin yerinde; ekip rölenin yanında (biri dibinde),
        /// kapı karesinde değil; dalgalar kapıdan (D8/E8, Katar H5/H4); kapı karesi yok, kapıya giriş verilmez;
        /// terk ve takipçi yok. Her kanatta.</summary>
        [Test]
        public void Defense_SingleRoom_RelayOnTarget_TeamByRelay_WavesFromDoor_NoWithdraw()
        {
            foreach (var wing in Wings)
            {
                var p = Params(wing, 81, 1, false);
                p.Mode = "defense";
                var B = Open(p, new List<RoomReport>(), B0);
                string id = B.Room.Id;
                Assert.IsTrue(Baskin.IsDefense(B) && Baskin.IsAttackRoom(B), id);
                var t = B.Room.TargetAt.Value;
                Assert.AreEqual(Baskin.RelayKind, Baskin.CellAt(B, t.X, t.Y).O?.K, id + ": röle hedefin yerinde");
                var team = Standing(B);
                Assert.IsTrue(team.Any(u => System.Math.Abs(u.X - t.X) + System.Math.Abs(u.Y - t.Y) == 1), id + ": ekip rölenin yanında");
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

        // ---------- Ek5-A3c: donanım (Ek5-S9 a) ----------
        /// <summary>Tahtadaki makineleri devre dışı bırakır (kopya dolapları, uyanma işaretleri ve uyanma hızı kalır; <see cref="Calm"/>'den farkı).</summary>
        static void KillMachines(Baskin.BState B)
        {
            foreach (var e in B.Units.Where(u => u.Side == 'e' && !u.Dead)) { e.Dead = true; e.Intent = null; }
        }

        /// <summary>Teknisyen'i donanımın boş bir komşusuna koyar, oynayabilir yapar ve döndürür (Assert; vana yalnız Teknisyen'le kapanır).</summary>
        static Baskin.Unit TechBesideDevice(Baskin.BState B)
        {
            var d = B.Room.DeviceAt.Value;
            var tek = Standing(B).First(u => u.Type == "tek");
            var near = FreeNeighbor(B, d, gateToo: true);
            Assert.IsNotNull(near, "donanımın boş komşusu yok: " + B.Room.Id);
            Place(tek, near.Value);
            tek.Moved = tek.Acted = false;
            return tek;
        }

        /// <summary>Teknisyen'in sabotajıyla donanımı kırar (gerçek yol; Assert).</summary>
        static void Sabotage(Baskin.BState B, Baskin.Unit tek)
        {
            var d = B.Room.DeviceAt.Value;
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, d.X, d.Y), "sabotaj: " + B.Room.Id);
            Assert.IsNull(Baskin.CellAt(B, d.X, d.Y).O, "donanım kırıldı: " + B.Room.Id);
        }

        // Ek5-A5: kırılma anının satırları yeni anahtarlar (S9 a: etki aynı baskında sonraki turdan); hazırlık satırları ("ilk {0} tur")
        // yalnız odanın kurulumunda (RoomBoard) yazılır. Antenin satırı eksiltme anında yazılır, hazırlıktakiyle aynı metindir.
        static string BreakLine(string kind) => Loc.F("{0} devre dışı: etkisi sonraki turdan başlar.", Loc.T(Baskin.ObjNames[kind]));
        static string OldBreakLine(string kind) => Loc.F("{0} devre dışı: etkisi hedef odasında görülecek.", Loc.T(Baskin.ObjNames[kind]));
        static string PanelLine(int n) => Loc.F("Sigorta panosu kırık: kopya dolapları sonraki {0} tur makine uyandırmaz.", n);
        static string PanelSetupLine(int n) => Loc.F("Sigorta panosu kırık: kopya dolapları ilk {0} tur makine uyandırmaz.", n);
        static string AntennaLine(int n) => Loc.F("Çağrı anteni kırık: {0} makine eksik geldi.", n);
        static string ValveLine(int n) => Loc.F("Soğutma vanası kapalı: makineler sonraki {0} tur yürüyemez.", n);
        static string ValveSetupLine(int n) => Loc.F("Soğutma vanası kapalı: makineler ilk {0} tur yürüyemez.", n);

        /// <summary>Üretilen saldırı odaları (plan 79'un 36 kanadının tek odası): donanım tahtada nesne (<see cref="Baskin.IsDevice"/>, odanın
        /// <c>DeviceAt</c> karesinde), canı türüne göre dengeden (pano <c>facilityPanelHp</c>, anten <c>facilityAntennaHp</c>, vana
        /// <c>facilityValveHp</c>); üç tür de var. Kadro kapıdan (<c>room.West</c>) girer. Hazırlıksız açılışta etki alanları 0.</summary>
        [Test]
        public void Device_OnBoard_HpPerKind_SquadFromWest()
        {
            var b = B0;
            var seen = new HashSet<string>();
            foreach (var wing in Wings)
            {
                var room = wing[0];
                Assert.IsNotNull(room.DeviceAt, room.Id + ": donanım");
                var B = Open(Params(wing, 41, 1, false), new List<RoomReport>(), b);
                var d = room.DeviceAt.Value;
                var o = Baskin.CellAt(B, d.X, d.Y).O;
                Assert.IsNotNull(o, room.Id);
                Assert.IsTrue(Baskin.IsDevice(o.K), room.Id);
                Assert.AreEqual(room.Device, o.K, room.Id);
                int hp = o.K == "pano" ? b.facilityPanelHp : o.K == "anten" ? b.facilityAntennaHp : b.facilityValveHp;
                Assert.AreEqual((hp, hp), (o.Hp, o.Max), room.Id + ": " + o.K);
                Assert.AreEqual((0, 0, 0), (B.QuietTurns, B.StillTurns, B.WakeLess), room.Id);
                var team = Standing(B);
                CollectionAssert.AreEquivalent(Xy(room.West), team.Take(2).Select(u => (u.X, u.Y)).ToArray(), room.Id + ": kadro kapıdan");
                seen.Add(o.K);
            }
            CollectionAssert.AreEquivalent(new[] { "pano", "anten", "vana" }, seen);
        }

        /// <summary>Sigorta panosu kırılınca (tur t) kopya dolapları sonraki <see cref="MoveRules.PanelQuietTurns"/> (2) turun planında uyanma
        /// yeri seçmez; t'nin işaretli uyanmaları sürer, t + 3'te uyanma döner (eş tahtanın t + 1'deki sayısından az değil: dolapların yanı
        /// daha boş). Satırlar kırılma anının sözüyle (Ek5-A5: "etkisi sonraki turdan başlar", "sonraki {0} tur"); odanın hazırlık satırı
        /// ("ilk {0} tur") yazılmaz. Eş tahta (kırılmamış) t + 1 ya da t + 2'de uyanır.</summary>
        [Test]
        public void Device_Panel_NoWakeForTwoTurns_FromNextTurn()
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Device == "pano"))
            {
                var B = Open(Params(wing, 41, 1, false), new List<RoomReport>(), B0);
                KillMachines(B);
                var tek = TechBesideDevice(B);
                int n = B.Moves.PanelQuietTurns, t0 = B.Turn;
                Assert.AreEqual(B0.facilityPanelQuietTurns, n);
                var twin = B.Clone();
                var marked = Xy(B.Spawns);
                Sabotage(B, tek);
                Assert.AreEqual(t0 + n, B.QuietTurns);
                CollectionAssert.AreEqual(marked, Xy(B.Spawns), "bu turun uyanmaları sürer");
                Assert.IsTrue(B.Log.Any(l => l.Text == BreakLine("pano")));
                Assert.IsTrue(B.Log.Any(l => l.Text == PanelLine(n)), "kırılma anının satırı (Ek5-A5)");
                Assert.IsFalse(B.Log.Any(l => l.Text == PanelSetupLine(n)), "hazırlık satırı kırılmada yazılmaz");
                StringAssert.Contains("|p" + (t0 + n) + ".0", Baskin.Signature(B));
                int twinFirst = -1;
                bool twinWakes = false;
                for (int k = 1; k <= n; k++)
                {
                    Assert.IsTrue(Baskin.EndTurn(B)); Assert.IsTrue(Baskin.EndTurn(twin));
                    Assert.AreEqual("player", B.Phase, wing[0].Id);
                    KillMachines(B); KillMachines(twin);
                    Assert.IsEmpty(B.Spawns, wing[0].Id + ": tur " + B.Turn + " uyanma yok");
                    if (twinFirst < 0) twinFirst = twin.Spawns.Count;
                    twinWakes |= twin.Spawns.Count > 0;
                }
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.GreaterOrEqual(B.Spawns.Count, twinFirst, wing[0].Id + ": sonra uyanma döner");
                if (twinWakes) tested++;
            }
            Assert.Greater(tested, 2);
        }

        /// <summary>Çağrı anteni kırılınca (tur t) bu turun uyanmaları sürer; sonraki uyanma yeri seçimi <see cref="MoveRules.AntennaMachines"/>
        /// (1) eksik ve satırı odanın hazırlık satırının aynısı ("makine eksik geldi"); eksiltme bir kez. Seçilecek yer yoksa eksiltme bekler.</summary>
        [Test]
        public void Device_Antenna_NextWakeOneLess()
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Device == "anten"))
            {
                var B = Open(Params(wing, 41, 1, false), new List<RoomReport>(), B0);
                KillMachines(B);
                var tek = TechBesideDevice(B);
                int n = B.Moves.AntennaMachines;
                Assert.AreEqual(B0.facilityAntennaMachines, n);
                var twin = B.Clone();
                var marked = Xy(B.Spawns);
                Sabotage(B, tek);
                Assert.AreEqual((n, 0, 0), (B.WakeLess, B.QuietTurns, B.StillTurns));
                CollectionAssert.AreEqual(marked, Xy(B.Spawns), "bu turun uyanmaları sürer");
                Assert.IsTrue(B.Log.Any(l => l.Text == BreakLine("anten")));
                Assert.IsFalse(B.Log.Any(l => l.Text == OldBreakLine("anten")), "eski kırılma satırı (Ek5-A5)");
                Assert.IsFalse(B.Log.Any(l => l.Text == AntennaLine(n)), "satır eksiltmede");
                StringAssert.Contains("|p0.0." + n, Baskin.Signature(B));
                Assert.IsTrue(Baskin.EndTurn(B)); Assert.IsTrue(Baskin.EndTurn(twin));
                Assert.AreEqual("player", B.Phase, wing[0].Id);
                KillMachines(B); KillMachines(twin);
                if (twin.Spawns.Count == 0)
                {
                    Assert.AreEqual(n, B.WakeLess, wing[0].Id + ": yer yok, eksiltme bekler");
                    continue;
                }
                Assert.AreEqual(System.Math.Max(0, twin.Spawns.Count - n), B.Spawns.Count, wing[0].Id + ": bir makine eksik");
                Assert.AreEqual(0, B.WakeLess);
                Assert.AreEqual(1, B.Log.Count(l => l.Text == AntennaLine(System.Math.Min(n, twin.Spawns.Count))), "hazırlık satırının aynısı");
                int lines = B.Log.Count(l => l.Text.StartsWith(AntennaLine(1).Substring(0, 18)));
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.AreEqual(0, B.WakeLess);
                Assert.AreEqual(lines, B.Log.Count(l => l.Text.StartsWith(AntennaLine(1).Substring(0, 18))), wing[0].Id + ": eksiltme bir kez");
                tested++;
            }
            Assert.Greater(tested, 2);
        }

        /// <summary>Soğutma vanası (yalnız Teknisyen kapatır) kırılınca (tur t) sonraki <see cref="MoveRules.ValveStillTurns"/> (1) turun makine
        /// planı yürüyüşsüz; her görevde (ikmal ve sunucu; VARSAYIM Ek5-V68). Ekipten uzaktaki makine eşinde yürür, burada t + 1'in planında
        /// yerinde kalır. Satırlar kırılma anının sözüyle (Ek5-A5: "etkisi sonraki turdan başlar", "sonraki {0} tur").</summary>
        [Test]
        public void Device_Valve_MachinesStillNextTurn_EveryMission()
        {
            int tested = 0;
            var missions = new HashSet<string>();
            foreach (var wing in Wings.Where(w => w[0].Device == "vana"))
            {
                var B = Open(Params(wing, 41, 1, false), new List<RoomReport>(), B0);
                Calm(B, keep: 1);
                var foe = B.Units.SingleOrDefault(u => u.Side == 'e' && !u.Dead);
                if (foe == null) continue;
                foe.Dead = true;   // yerleştirme sırasında yolda olmasın (yeri aşağıda seçilir)
                var tek = TechBesideDevice(B);
                foe.Dead = false;
                // Ekipten en uzak boş kare: yürümeden ekibe yetişemesin
                var team = Standing(B);
                var dv = B.Room.DeviceAt.Value;
                Baskin.Pt? far = null; int best = -1;
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        if (!FreeAt(B, x, y) || Baskin.IsGateTile(B, x, y) || B.Room.West.Any(w => w.X == x && w.Y == y)) continue;
                        if (System.Math.Abs(dv.X - x) + System.Math.Abs(dv.Y - y) <= 1) continue;
                        int dist = team.Min(u => System.Math.Abs(u.X - x) + System.Math.Abs(u.Y - y));
                        if (dist > best) { best = dist; far = Pt(x, y); }
                    }
                Assert.IsNotNull(far, wing[0].Id);
                Place(foe, far.Value);
                foe.Intent = null;
                int n = B.Moves.ValveStillTurns, t0 = B.Turn;
                Assert.AreEqual(B0.facilityValveStillTurns, n);
                var twin = B.Clone();
                Sabotage(B, tek);
                Assert.AreEqual(t0 + n, B.StillTurns);
                Assert.IsTrue(B.Log.Any(l => l.Text == BreakLine("vana")));
                Assert.IsTrue(B.Log.Any(l => l.Text == ValveLine(n)), "kırılma anının satırı (Ek5-A5)");
                Assert.IsFalse(B.Log.Any(l => l.Text == ValveSetupLine(n)), "hazırlık satırı kırılmada yazılmaz");
                StringAssert.Contains("|p0." + (t0 + n), Baskin.Signature(B));
                Assert.IsTrue(Baskin.EndTurn(B)); Assert.IsTrue(Baskin.EndTurn(twin));
                Assert.AreEqual("player", B.Phase, wing[0].Id);
                var bf = Fresh(B, foe); var tf = Fresh(twin, foe);
                Assert.AreEqual((far.Value.X, far.Value.Y), (bf.X, bf.Y), wing[0].Id + ": t + 1'in planı yürüyüşsüz");
                if ((tf.X, tf.Y) == (far.Value.X, far.Value.Y)) continue;
                missions.Add(wing[0].Mission);
                tested++;
            }
            Assert.Greater(tested, 3);
            CollectionAssert.AreEquivalent(new[] { "loot", "server" }, missions, "her görevde");
        }

        /// <summary>Kırılmanın etkisi geri alınır (tam döküm ve imza), önizleme durumu değiştirmez ve aynı efektleri verir; savunmada donanım
        /// kırılır ama etkisi yoktur ("{0} kırıldı.").</summary>
        [Test]
        public void Device_UndoPreview_DefenseNoEffect()
        {
            int defense = 0;
            foreach (var kind in new[] { "pano", "anten", "vana" })
            {
                var wing = Wings.First(w => w[0].Device == kind);
                var B = Calmed(Params(wing, 41, 1, false));
                var d = B.Room.DeviceAt.Value;
                var tek = TechBesideDevice(B);
                AssertUndoRestores(B, s => Baskin.DoAct(s, tek.Id, d.X, d.Y), kind);
                Assert.AreEqual((0, 0, 0), (B.QuietTurns, B.StillTurns, B.WakeLess), kind + ": geri alındı");
                string dump = FullDump(B);
                var pv = Baskin.Preview(B, tek.Id, d.X, d.Y);
                Assert.AreEqual(dump, FullDump(B), kind + ": önizleme durumu değiştirmez");
                Assert.IsTrue(Baskin.DoAct(B, tek.Id, d.X, d.Y));
                CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Obj), B.FxList.Select(f => f.K + f.X + f.Y + f.Obj), kind);
                Assert.AreNotEqual((0, 0, 0), (B.QuietTurns, B.StillTurns, B.WakeLess), kind);

                // Savunma (Ek5-S8 a): aynı oda; donanım tahtadaysa kırılır, etkisi yok
                foreach (var w2 in Wings.Where(w => w[0].Device == kind))
                {
                    var dp = Params(w2, 41, 1, false);
                    dp.Mode = "defense";
                    var D = Open(dp, new List<RoomReport>(), B0);
                    Assert.IsTrue(D.Defense);
                    Calm(D);
                    var dd = w2[0].DeviceAt.Value;
                    var o = Baskin.CellAt(D, dd.X, dd.Y).O;
                    if (o == null || o.K != kind) continue;
                    var dt = Standing(D).FirstOrDefault(u => u.Type == "tek");
                    var dn = FreeNeighbor(D, dd, gateToo: true);
                    if (dt == null || dn == null) continue;
                    Place(dt, dn.Value);
                    dt.Moved = dt.Acted = false;
                    Assert.IsTrue(Baskin.DoAct(D, dt.Id, dd.X, dd.Y), kind + ": savunmada sabotaj");
                    Assert.IsNull(Baskin.CellAt(D, dd.X, dd.Y).O);
                    Assert.IsTrue(D.Log.Any(l => l.Text == Loc.F("{0} kırıldı.", Loc.T(Baskin.ObjNames[kind]))), kind);
                    Assert.AreEqual((0, 0, 0), (D.QuietTurns, D.StillTurns, D.WakeLess), kind + ": savunmada etkisiz");
                    defense++;
                    break;
                }
            }
            Assert.Greater(defense, 0, "savunmada donanım sınandı");
        }
    }
}
