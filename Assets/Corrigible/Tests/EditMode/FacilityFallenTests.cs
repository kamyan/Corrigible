using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis baskınında düşen kişi (aşama 6, Docs/TESIS-BASKINLARI-TASARIMI.md §4.3–4.4, §3.6): gövde tahtada kalır, taşıma
    /// (25 Aralık 2026, eski sürüklemenin yerine: sırtlama, aynı kare, yalnız yürüme, yavaş menzil, yere bırakma, tesisin girişi, geri alma), yerdeki yük (düşme, alma, odada kalma), oda raporunun yeni parçaları,
    /// zincirde taşıma ve dönüşte yerleştirme, temiz odadan toplama, yürüyerek çıkış, ölüm kuralının tablo satırları ve kayıt.
    /// Motor testleri olaysız kurulur ve makineleri kapatır.
    /// <para>Ek5-A3c (sürüm 16, tek oda; Ek5-S5, Ek5-S7 c): baskının tek tahtası saldırı odasıdır. Kaçıştan önce kapı karesi yoktur; kaçışta
    /// batı girişi tesisin girişidir (kapıya basan Çık ile çıkar). Sonraki oda, dönüş tahtası, GEÇ ve temiz odadan toplama yoktur: düşen yalnız
    /// kapıdan taşınarak (<c>Body</c> 2) ya da son nefesle tesisin girişinde çıkarılır; yerde kalan ölür. Zincir testleri buna göre
    /// yeniden yazıldı (eski adları her testin belgesinde).</para>
    /// </summary>
    public class FacilityFallenTests
    {
        static Balance B0 => Bal(events: false);

        static Simulation NewSim() => Sim(tune: b => b.liberationRegionEvents = false);

        /// <summary>Makineler ve kopya dolapları kalkar: oda geçilince temizdir.</summary>
        static void Clean(Baskin.BState B)
        {
            Calm(B);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).O?.K == "spawner") Baskin.CellAt(B, x, y).O = null;
        }

        /// <summary>Saldırı odasının tahtası (olaysız, makinesiz; Ek5-A3c: tek oda, sürüm 15'te G): kadro batı girişinde, 0 ve 1 bitişik.</summary>
        static (RaidParams P, List<RoomReport> Reps, Baskin.BState B) Entry(IReadOnlyList<FacilityRoom> wing, int seed = 13)
        {
            var p = Params(wing, seed, 1, false);
            var reps = new List<RoomReport>();
            var B = Open(p, reps, B0);
            Calm(B);
            return (p, reps, B);
        }

        /// <summary>İkmal kanadının saldırı odası, kaçış başladı (taşıyıcı Teknisyen), makinesiz. Ek5-A3c: raporsuz açılır (sürüm 15'te elle
        /// G ve A raporundan sonraki H).</summary>
        static (RaidParams P, List<RoomReport> Reps, Baskin.BState B) LootTarget(int seed = 17)
        {
            var wing = Wings.First(w => w[0].Mission == "loot");
            var p = Params(wing, seed, 1, false);
            var reps = new List<RoomReport>();
            var H = Open(p, reps, B0);
            Calm(H);
            StartEscape(H);
            return (p, reps, H);
        }

        /// <summary>Uzmanı bir kapı karesinin boş komşusuna, gövdeyi aynı kareye koyar; sırtlar, kapıya yürür ve Çık der (Assert).</summary>
        static void CarryToGate(Baskin.BState B, Baskin.Unit bearer, Baskin.Unit body)
        {
            foreach (var g in Baskin.GateTiles(B))
            {
                if (Baskin.UnitAt(B, g.X, g.Y) != null) continue;
                var n = FreeNeighbor(B, g);
                if (n == null) continue;
                Place(bearer, n.Value);
                Place(body, n.Value);
                Assert.IsTrue(Carry(B, bearer, body), "sırtlama: " + B.Room.Id);
                Assert.IsTrue(Baskin.DoMove(B, bearer.Id, g.X, g.Y), "kapıya taşıma: " + B.Room.Id);
                // 22 Aralık 2026: ikisi kapıda durur; taşıyanın Çık'ı gövdeyle çıkarır
                Assert.IsFalse(bearer.Out || body.Out, "kapıda durur: " + B.Room.Id);
                Assert.IsTrue(Baskin.EnterGate(B, bearer.Id), "Çık: " + B.Room.Id);
                return;
            }
            Assert.Fail("kapıya taşıma yeri yok: " + B.Room.Id);
        }

        /// <summary>Gövdeyi sırtlar (hedef gövdenin karesi).</summary>
        static bool Carry(Baskin.BState B, Baskin.Unit bearer, Baskin.Unit body) =>
            Baskin.DoAction(B, bearer.Id, Baskin.ActCarry, body.X, body.Y, body.Id);

        /// <summary>Taşıyan gövdeyi yere bırakır.</summary>
        static bool Drop(Baskin.BState B, Baskin.Unit bearer) => Baskin.DoAction(B, bearer.Id, Baskin.ActDrop, bearer.X, bearer.Y);

        /// <summary>Öbür ayaktakiler kapıya girer, sonra <paramref name="bearer"/> gövdeyi kapıdan çıkarır.</summary>
        static void CarryOut(Baskin.BState B, Baskin.Unit bearer, Baskin.Unit body)
        {
            foreach (var u in Standing(B).Where(u => u != bearer).ToList()) ToGate(B, u);
            CarryToGate(B, bearer, body);
        }

        // ---------- Tahta: gövde ----------
        [Test]
        public void Body_StaysOnTile_NotTargeted()
        {
            var (_, _, B) = Entry(Wings[0]);
            var dragger = BySlot(B, 0); var body = BySlot(B, 1);
            int x = body.X, y = body.Y;
            Down(B, body);
            Assert.IsTrue(B.Units.Contains(body), "gövde tahtada kalır");
            Assert.IsTrue(Baskin.IsBody(body));
            Assert.IsTrue(Baskin.LyingBody(body));
            Assert.IsNull(Baskin.UnitAt(B, x, y), "gövde kareyi kapatmaz");
            Assert.IsFalse(Baskin.Alive(B, 'p').Contains(body));
            Assert.IsTrue(Baskin.Reachable(B, dragger).Any(t => t.X == x && t.Y == y), "gövdenin karesine yürünür");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((x, y), (body.X, body.Y), "makine evresinden sonra yerinde");
        }

        // ---------- Taşıma (25 Aralık 2026) ----------
        /// <summary>Sırtlama: gövde taşıyanın karesine gelir, yetenek harcanır ama yürüyüş durur; yürüyünce gövde onunla gider. Taşıyan yalnız
        /// yürür: yetenek ve öbür hamleler kapalı, tek hamlesi yere bırakmak.</summary>
        [Test]
        public void Carry_SameTile_ThenOnlyWalks()
        {
            int tested = 0;
            foreach (var wing in Wings.Take(12))
            {
                var (_, _, B) = Entry(wing);
                var bearer = BySlot(B, 0); var body = BySlot(B, 1);
                int ox = body.X, oy = body.Y;
                Down(B, body);
                CollectionAssert.Contains(Baskin.CarryBodies(B, bearer), body.Id);
                CollectionAssert.AreEqual(new[] { (ox, oy) }, Baskin.ActionTargets(B, bearer, Baskin.ActCarry, body.Id).Select(t => (t.X, t.Y)), "hedef gövdenin karesi");
                string plain = Baskin.Signature(B);
                Assert.IsTrue(Carry(B, bearer, body), wing[0].Id);
                Assert.AreEqual(body.Id, bearer.Carry);
                Assert.AreSame(bearer, Baskin.CarrierOf(B, body));
                Assert.AreEqual((bearer.X, bearer.Y), (body.X, body.Y), "aynı kare");
                Assert.AreNotEqual(plain, Baskin.Signature(B), "taşıma imzada");
                var fx = B.FxList.Single(f => f.K == "carry");
                Assert.AreEqual((body.Id, bearer.Id, ox, oy, bearer.X - ox, bearer.Y - oy), (fx.Unit, fx.N, fx.X, fx.Y, fx.Dx, fx.Dy));
                Assert.IsTrue(bearer.Acted && !bearer.Moved, "yetenek harcanır, yürüyüş kalır");
                Assert.IsTrue(Baskin.CanMove(B, bearer) && !Baskin.CanAct(B, bearer));
                var t = Baskin.Reachable(B, bearer).First();
                Assert.IsTrue(Baskin.DoMove(B, bearer.Id, t.X, t.Y));
                Assert.AreEqual((t.X, t.Y), (body.X, body.Y), wing[0].Id + ": gövde onunla gider");
                Assert.IsTrue(Baskin.EndTurn(B));
                if (B.Phase != "player" || bearer.Dead) continue;
                Assert.AreEqual(body.Id, bearer.Carry, "taşıma turlar arası sürer");
                Assert.IsFalse(Baskin.CanAct(B, bearer), "taşırken yetenek yok");
                Assert.IsEmpty(Baskin.Targets(B, bearer).Where(q => Baskin.CanAct(B, bearer)));
                foreach (var kind in Baskin.AllActionKinds)
                    Assert.AreEqual(kind == Baskin.ActDrop, Baskin.CanAction(B, bearer, kind), kind);
                tested++;
            }
            Assert.Greater(tested, 8);
        }

        /// <summary>Taşıyanın yürüyüşü normalden <see cref="MoveRules.DragCost"/> kısa (en az 1); her kare normal yürüyüşün içinde. Bedel 0 iken
        /// aynısı.</summary>
        [Test]
        public void Carry_WalksSlower()
        {
            foreach (var wing in Wings.Take(6))
            {
                var (_, _, B) = Entry(wing);
                var bearer = BySlot(B, 0); var body = BySlot(B, 1);
                Down(B, body);
                Place(body, new Baskin.Pt(bearer.X, bearer.Y));
                int move = Baskin.WalkNow(B, bearer);
                var walk = Baskin.Reachable(B, bearer);
                Assert.IsTrue(Carry(B, bearer, body));
                Assert.AreEqual(Math.Max(1, move - B.Moves.DragCost), Baskin.WalkNow(B, bearer));
                Assert.Less(Baskin.WalkNow(B, bearer), move, "normalden yavaş");
                var slow = Baskin.Reachable(B, bearer);
                Assert.Less(slow.Count, walk.Count, wing[0].Id);
                Assert.IsTrue(slow.All(t => walk.Any(w => w.X == t.X && w.Y == t.Y)));
                Assert.IsTrue(slow.All(t => Baskin.MovePath(B, bearer, t.X, t.Y).Count - 1 <= move - B.Moves.DragCost), "yol da kısa menzille");
                B.Moves = new MoveRules(3, 2, 3, 0);
                CollectionAssert.AreEqual(walk.Select(t => t.Y * 8 + t.X), Baskin.Reachable(B, bearer).Select(t => t.Y * 8 + t.X), "bedel 0");
                B.Moves = new MoveRules(3, 2, 3, 9);
                Assert.AreEqual(1, Baskin.WalkNow(B, bearer), "en az bir kare");
            }
        }

        /// <summary>Önce yürüyüp sonra sırtlayan o tur bir daha yürümez; sonraki tur gövdeyle yürür.</summary>
        [Test]
        public void Carry_AfterWalking_WalksNextTurn()
        {
            var (_, _, B) = Entry(Wings[1]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            var side = Baskin.Reachable(B, bearer).First(t => Math.Abs(t.X - body.X) + Math.Abs(t.Y - body.Y) == 1);
            Assert.IsTrue(Baskin.DoMove(B, bearer.Id, side.X, side.Y));
            Assert.IsTrue(Carry(B, bearer, body));
            Assert.IsFalse(Baskin.CanMove(B, bearer), "yürüyüşü bitti");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(Baskin.CanMove(B, bearer), "sonraki tur yürür");
            Assert.AreEqual((bearer.X, bearer.Y), (body.X, body.Y));
        }

        /// <summary>Sırtlanacak gövde yanda ya da aynı karede olmalı; uzak gövde, ayaktaki uzman ve başkasının sırtındaki olmaz. Yetenek harcanmışsa
        /// sırtlanmaz; yürüyüş bitmiş olsa da sırtlanır.</summary>
        [Test]
        public void Carry_NeedsBodyNear_AndAbility()
        {
            var (_, _, B) = Entry(Wings[1]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1); var third = BySlot(B, 2);
            Down(B, body);
            Assert.IsEmpty(Baskin.ActionTargets(B, bearer, Baskin.ActCarry, 0), "gövde verilmedi");
            Assert.IsEmpty(Baskin.ActionTargets(B, bearer, Baskin.ActCarry, third.Id), "ayaktaki uzman taşınmaz");
            Assert.IsFalse(Baskin.CanAction(B, bearer, Baskin.ActDrop), "taşımayan bırakamaz");
            var far = FindLine(B, 0, pt => Math.Abs(pt.X - bearer.X) + Math.Abs(pt.Y - bearer.Y) >= 3);
            Assert.IsNotNull(far);
            Place(body, far.Value.At);
            Assert.IsEmpty(Baskin.CarryBodies(B, bearer), "uzak gövde");
            Place(body, new Baskin.Pt(bearer.X, bearer.Y));
            CollectionAssert.AreEqual(new[] { body.Id }, Baskin.CarryBodies(B, bearer), "üstündeki gövde");
            bearer.Moved = true;
            Assert.IsNotEmpty(Baskin.ActionTargets(B, bearer, Baskin.ActCarry, body.Id), "yürümüş uzman da sırtlar");
            bearer.Acted = true;
            Assert.IsFalse(Baskin.CanAction(B, bearer, Baskin.ActCarry), "yeteneği bitti");
            bearer.Moved = bearer.Acted = false;
            Assert.IsTrue(Carry(B, bearer, body));
            Place(third, FreeNeighbor(B, new Baskin.Pt(bearer.X, bearer.Y)).Value);
            CollectionAssert.DoesNotContain(Baskin.CarryBodies(B, third), body.Id, "başkasının sırtındaki");
        }

        /// <summary>Yere bırakma bedelsizdir: hakkı bitmiş taşıyan da bırakır; gövde onun karesinde yatar, taşıyan sonraki tur her şeyi yapar.</summary>
        [Test]
        public void Drop_Free_BodyStays_BearerFreeAgain()
        {
            var (_, _, B) = Entry(Wings[2]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            Assert.IsTrue(Carry(B, bearer, body));
            var t = Baskin.Reachable(B, bearer).First();
            Assert.IsTrue(Baskin.DoMove(B, bearer.Id, t.X, t.Y));
            Assert.IsTrue(bearer.Moved && bearer.Acted);
            CollectionAssert.AreEqual(new[] { (t.X, t.Y) }, Baskin.ActionTargets(B, bearer, Baskin.ActDrop).Select(q => (q.X, q.Y)), "hedef kendi karesi");
            AssertUndoRestores(B, b => Baskin.DoAction(b, bearer.Id, Baskin.ActDrop, t.X, t.Y), "yere bırakma");
            bearer = BySlot(B, 0); body = BySlot(B, 1);
            Assert.IsTrue(Drop(B, bearer));
            Assert.AreEqual(0, bearer.Carry);
            Assert.IsNull(Baskin.CarrierOf(B, body));
            var fx = B.FxList.Single(f => f.K == "carry-drop");
            Assert.AreEqual((body.Id, bearer.Id, t.X, t.Y), (fx.Unit, fx.N, fx.X, fx.Y));
            Assert.IsTrue(Baskin.LyingBody(body));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((t.X, t.Y), (body.X, body.Y), "gövde bırakıldığı yerde");
            Assert.IsTrue(Baskin.CanMove(B, bearer) && Baskin.CanAct(B, bearer));
        }

        /// <summary>Yürümeden bırakan yürüyüşünü yitirmez (bırakma bedelsizdir); yeteneği sırtlamaya gitti: koşu darbesi, ikinci sırtlama yok.
        /// Yürüyüş bu tura özgüdür, geri alma eski hâli getirir.</summary>
        [Test]
        public void Drop_BeforeWalking_KeepsTheWalk()
        {
            var (_, _, B) = Entry(Wings[2]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            int full = Baskin.Reachable(B, bearer).Count;
            Assert.IsTrue(Carry(B, bearer, body));
            AssertUndoRestores(B, b => Baskin.DoAction(b, bearer.Id, Baskin.ActDrop, bearer.X, bearer.Y), "yürümeden bırakma");
            bearer = BySlot(B, 0); body = BySlot(B, 1);
            Assert.IsTrue(Drop(B, bearer));
            Assert.IsTrue(Baskin.CanMove(B, bearer), "yürüyüşü durur");
            Assert.IsFalse(Baskin.CanAct(B, bearer));
            Assert.IsFalse(Baskin.CanAction(B, bearer, Baskin.ActRush) || Baskin.CanAction(B, bearer, Baskin.ActCarry));
            Assert.AreEqual(full, Baskin.Reachable(B, bearer).Count, "yük yok: tam menzil");
            var t = Baskin.Reachable(B, bearer).First();
            Assert.IsTrue(Baskin.DoMove(B, bearer.Id, t.X, t.Y));
            Assert.IsFalse(Baskin.CanMove(B, bearer));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsFalse(bearer.WalkKept);
        }

        /// <summary>Taşıyan düşerse gövde onun karesinde yere iner; ikisi de yatar.</summary>
        [Test]
        public void BearerFalls_BodyBackOnTheFloor()
        {
            var (_, _, B) = Entry(Wings[2]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            Assert.IsTrue(Carry(B, bearer, body));
            Down(B, bearer);
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, bearer.Carry);
            Assert.IsNull(Baskin.CarrierOf(B, body));
            Assert.IsTrue(Baskin.LyingBody(body) && Baskin.LyingBody(bearer));
            Assert.AreEqual((bearer.X, bearer.Y), (body.X, body.Y));
        }

        /// <summary>Tek oda (Ek5-S7 c): kaçıştan önce saldırı odasında kapı yoktur. Kapı karesine (batı girişi) gövdeyle yürüyen çıkmaz; geri
        /// çekilmede sırtındaki, ekiple birlikte çıkar (Body 2), yere bırakılan yerde kalır (Body 0).</summary>
        [Test]
        public void Carry_BeforeEscape_DoorIsNoGate_RetreatTakesTheCarried([Values(false, true)] bool drop)
        {
            int tested = 0;
            foreach (var wing in Wings.Take(9))
            {
                var (p, reps, B) = Entry(wing);
                Assert.IsEmpty(Baskin.GateTiles(B), wing[0].Id + ": kaçıştan önce kapı karesi yok");
                var bearer = BySlot(B, 0); var body = BySlot(B, 1);
                Down(B, body);
                Baskin.Pt? door = null, from = null;
                foreach (var w in B.Room.West)
                {
                    if (!FreeAt(B, w.X, w.Y) && !(Baskin.UnitAt(B, w.X, w.Y) == bearer)) continue;
                    var n = FreeNeighbor(B, w);
                    if (n == null) continue;
                    door = w; from = n;
                    break;
                }
                if (door == null) continue;
                Place(bearer, from.Value); Place(body, from.Value);
                Assert.IsTrue(Carry(B, bearer, body));
                Assert.IsTrue(Baskin.DoMove(B, bearer.Id, door.Value.X, door.Value.Y), wing[0].Id + ": kapı karesine taşıma");
                Assert.IsFalse(bearer.Out, "kapı karesi kapı değil: taşıyan tahtada");
                Assert.AreEqual((door.Value.X, door.Value.Y), (body.X, body.Y), "gövde onunla");
                if (drop) Assert.IsTrue(Drop(B, bearer));
                Assert.IsTrue(Baskin.Retreat(B), wing[0].Id + ": geri çekilme");
                var r = File(p, reps, B);
                Assert.AreEqual(("d", drop ? 0 : 2, 0, B.Room.Index), (r.Team[1].State, r.Team[1].Body, r.Team[1].Picked, r.Team[1].Fell));
                Assert.IsTrue(r.Last && r.Retreat);
                Assert.IsNull(RaidChain.Next(p, reps), "sonraki oda yok");
                CollectionAssert.AreEqual(drop ? new int[0] : new[] { 1 }, RaidChain.Result(p, reps).Extracted);
                tested++;
            }
            Assert.Greater(tested, 6);
        }

        [Test]
        public void Carry_FinalExit_BodyOut()
        {
            foreach (var wing in Wings.Where(w => w[0].Mission == "server").Take(4))
            {
                var (p, reps, B) = Entry(wing);
                B.Escape = true;
                Assert.IsTrue(Baskin.IsFinalExit(B));
                var bearer = BySlot(B, 0); var body = BySlot(B, 1);
                Down(B, body);
                CarryOut(B, bearer, body);
                Assert.IsTrue(bearer.Out && body.Out, "ikisi de tesisten çıktı");
                Assert.AreEqual("won", B.Phase);
                StringAssert.Contains("2/3", B.OutcomeReason, "çıkarılan düşen çıkan uzman sayılmaz");
                var r = File(p, reps, B);
                Assert.AreEqual(2, r.Team[1].Body, "tesisten çıkarıldı");
                Assert.IsTrue(r.Last);
                CollectionAssert.AreEqual(new[] { 1 }, RaidChain.Result(p, reps).Extracted);
            }
        }

        [Test]
        public void Carry_Undo()
        {
            var (_, _, B) = Entry(Wings[2]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            AssertUndoRestores(B, b => Baskin.DoAction(b, bearer.Id, Baskin.ActCarry, body.X, body.Y, body.Id), "sırtlama");
            // Gövdeyle yürüyüş de geri alınır (geri alma birimleri kopyalarıyla değiştirir)
            bearer = BySlot(B, 0); body = BySlot(B, 1);
            Assert.IsTrue(Carry(B, bearer, body));
            var t = Baskin.Reachable(B, bearer).First();
            AssertUndoRestores(B, b => Baskin.DoMove(b, bearer.Id, t.X, t.Y), "taşıyarak yürüyüş");
            Assert.AreEqual(BySlot(B, 1).Id, BySlot(B, 0).Carry, "geri alındı: hâlâ sırtında");
        }

        [Test]
        public void Carry_Preview_EqualsDoAction()
        {
            var (_, _, B) = Entry(Wings[3]);
            var bearer = BySlot(B, 0); var body = BySlot(B, 1);
            Down(B, body);
            string dump = FullDump(B);
            var pv = Baskin.PreviewAction(B, bearer.Id, Baskin.ActCarry, body.X, body.Y, body.Id);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirmez");
            Assert.IsNull(Baskin.PreviewAction(B, bearer.Id, Baskin.ActCarry, body.X, body.Y, 0), "geçersiz eylem");
            var before = B.Units.ToDictionary(u => u.Id, u => (u.X, u.Y));
            Assert.IsTrue(Carry(B, bearer, body));
            var moved = B.Units.Where(u => before[u.Id] != (u.X, u.Y)).Select(u => (u.Id, before[u.Id].X, before[u.Id].Y, u.X, u.Y)).ToList();
            CollectionAssert.AreEquivalent(moved, pv.Moves.Select(m => (m.Unit, m.From.X, m.From.Y, m.To.X, m.To.Y)).ToList(), "gövdenin yer değişimi önizlemede");
            CollectionAssert.AreEqual(B.FxList.Select(f => f.K), pv.Fx.Select(f => f.K));
            Assert.AreEqual(B.Carrier, pv.Carrier);
        }

        // ---------- Yük ----------
        [Test]
        public void CarrierFalls_CargoDrops()
        {
            var (_, _, H) = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            int x = c.X, y = c.Y;
            Down(H, c);
            Assert.AreEqual(0, H.Carrier, "taşıyıcı yok");
            Assert.AreEqual((x, y), (H.CargoX, H.CargoY), "yük düştüğü karede");
            Assert.IsTrue(H.FxList.Any(f => f.K == "cargo-drop" && f.X == x && f.Y == y));
            Assert.AreEqual(Loc.F("{0} düştü: yük yere düştü. Kareye giren ilk ekip üyesi alır.", Baskin.UnitTypes[c.Type].Name), H.Log.Last().Text);
            StringAssert.Contains($"|y{x}{y}", Baskin.Signature(H));
        }

        [Test]
        public void Cargo_PickedByOwnMove()
        {
            foreach (string how in new[] { "walk", "carry" })
            {
                var (_, _, H) = LootTarget();
                var c = H.Units.First(u => u.Id == H.Carrier);
                var team = Standing(H).Where(u => u != c).ToList();
                var cargo = new Baskin.Pt(c.X, c.Y);
                Down(H, c);
                var mover = team[0];
                var n = FreeNeighbor(H, cargo);
                Assert.IsNotNull(n);
                Place(mover, n.Value);
                if (how == "walk")
                {
                    AssertUndoRestores(H, b => Baskin.DoMove(b, mover.Id, cargo.X, cargo.Y), "yük alma geri alınır");
                    Assert.IsTrue(Baskin.DoMove(H, mover.Id, cargo.X, cargo.Y));
                }
                else
                {
                    // Düşen taşıyıcıyı sırtlayan, gövdeyle yükün karesine yürüyünce yükü de alır (yürüyüş onundur)
                    Assert.IsTrue(Carry(H, mover, c));
                    Assert.AreEqual(0, H.Carrier, "sırtlamak yükü almaz");
                    Assert.IsTrue(Baskin.DoMove(H, mover.Id, cargo.X, cargo.Y));
                    Assert.AreEqual((mover.X, mover.Y), (c.X, c.Y), "gövde onunla");
                }
                Assert.AreEqual(mover.Id, H.Carrier, how);
                Assert.AreEqual(-1, H.CargoX);
                Assert.IsTrue(H.FxList.Any(f => f.K == "cargo-pick"));
            }
        }

        [Test]
        public void Cargo_LeftInRoom_ReportMinus2()
        {
            var (p, reps, H) = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            int key = c.Y * Baskin.N + c.X;
            Down(H, c);
            // Ek5-A3c (tek oda, Ek5-S7 c): öbürleri kapıdan çıkar, oda "lost" biter (sürüm 15'te H geçilirdi, GEÇ)
            ToGate(H);
            Assert.AreEqual("lost", H.Phase);
            var r = File(p, reps, H);
            Assert.AreEqual(-2, r.Cargo, "yük odada kaldı: kayıp");
            Assert.AreEqual(key, r.CargoAt);
            Assert.IsTrue(r.Last);
            Assert.IsFalse(r.Success);
            Assert.AreEqual(key, RoomReport.Decode(r.Encode()).CargoAt);
        }

        [Test]
        public void Cargo_LeftInRoom_FinalExitReason()
        {
            var wing = Wings.First(w => w[0].Mission == "loot");
            var (p, reps, G) = Entry(wing);
            G.Escape = true;
            var tek = Standing(G).First(u => u.Type == "tek");
            G.Carrier = tek.Id;
            Down(G, tek);
            foreach (var u in Standing(G)) ToGate(G, u);
            Assert.AreEqual("lost", G.Phase);
            Assert.AreEqual(Loc.T("Yük odada kaldı: ikmal malzemeleri kaybedildi."), G.OutcomeReason);
        }

        // ---------- Rapor biçimi ----------
        [Test]
        public void Report_BodyParts_OnlyWhenSet()
        {
            var r = Rep(1);
            r.Team[1] = new RoomMember { State = "d", Fell = 1, X = 2, Y = 3 };
            Assert.AreEqual("1|0|0|won|0|0|0|-1|0|0||a:3:0:0:-1:0:-1:-1,d:0:0:0:-1:1:2:3,a:3:0:0:-1:0:-1:-1|||", r.Encode(), "gövdesiz: eski dizgi");
            r.Team[1].Body = 2;
            StringAssert.Contains(",d:0:0:0:-1:1:2:3:2:0,", r.Encode());
            r.Team[1].Body = 0; r.Team[1].Picked = 1;
            StringAssert.Contains(",d:0:0:0:-1:1:2:3:0:1,", r.Encode());
            var d = RoomReport.Decode(r.Encode());
            Assert.AreEqual((0, 1), (d.Team[1].Body, d.Team[1].Picked));
            Assert.AreEqual(r.Encode(), d.Encode());
        }

        [Test]
        public void Report_Decode_OldString_Defaults()
        {
            const string old = "3|0|7|won|1|1|0|-2|2|1||a:3:1:2:-1:0:5:2,d:0:0:0:1:1:4:4,l:0:1:0:0:3:0:7|dron:5:2:2:0|civ:1:3:2:2|19,27";
            var r = RoomReport.Decode(old);
            Assert.IsTrue(r.Team.All(m => m.Body == 0 && m.Picked == 0));
            Assert.AreEqual(-1, r.CargoAt);
            Assert.IsEmpty(r.Opened);
            // Dördüncü parça EMP hücresiydi (25 Aralık 2026'da kalktı): okunur, yazılırken 0; gerisi aynen döner
            Assert.AreEqual(old.Replace("a:3:1:2:", "a:3:1:0:"), r.Encode(), "eski dizgi, hücresiz aynen döner");
        }

        [Test]
        public void Report_TailFields_Trimmed()
        {
            var r = Rep(2);
            string baseline = r.Encode();
            Assert.AreEqual(15, baseline.Split('|').Length);
            r.CargoAt = 12;
            Assert.AreEqual(baseline + "|12", r.Encode());
            r.CargoAt = -1; r.Opened.Add(19);
            Assert.AreEqual(baseline + "|-1|19", r.Encode());
            r.Opened.Add(27); r.Sniff = 1;
            string tail = r.Encode();
            StringAssert.StartsWith(baseline + "|-1|19,27|0|", tail, "18. alan (kaldırılan büyük sandık) hep 0");
            r.Opened.Clear();
            StringAssert.StartsWith(baseline + "|-1||0|", r.Encode(), "boş liste yer tutar");
            var d = RoomReport.Decode(r.Encode());
            Assert.AreEqual(1, d.Sniff);
            Assert.IsEmpty(d.Opened);
            Assert.AreEqual(r.Encode(), d.Encode());
        }

        [Test]
        public void RaidResult_Extracted_RoundTrip_OldStringSame()
        {
            var a = new RaidResult { Success = true, Collateral = 1, Down = 1, Turns = 9, Hp = { 3, 0, 2 }, Armor = { 0, 0, 1 }, CiviliansLeft = 2 };
            Assert.AreEqual("1|0|1|1|9|3,0,2|0,0,1|2", a.Encode(), "Extracted boş: eski dizgi");
            a.Left.Add(2);
            Assert.AreEqual("1|0|1|1|9|3,0,2|0,0,1|2|2", a.Encode());
            a.Left.Clear(); a.Extracted.Add(1);
            Assert.AreEqual("1|0|1|1|9|3,0,2|0,0,1|2||1", a.Encode(), "Left boş da olsa yer tutar");
            var d = RaidResult.Decode(a.Encode());
            Assert.IsEmpty(d.Left);
            CollectionAssert.AreEqual(new[] { 1 }, d.Extracted);
            Assert.IsEmpty(RaidResult.Decode("1|0|1|1|9|3,0,2|0,0,1|2|2").Extracted);
        }

        // ---------- Zincir (Ek5-A3c: tek oda) ----------
        /// <summary>Ek5-A3c (tek oda, Ek5-S5): dönüş tahtası yoktur. Saldırı odasında yatan gövdenin raporu düştüğü odayı ve kareyi taşır (Body
        /// 0); ayaktakiler kaçışta kapıdan çıkar, sonraki oda yoktur, gövde çıkarılmaz. Eski adı <c>Lying_PlacedOnReturnBoard</c> (sürüm 15: A'da
        /// yatan gövde dönüşte A'nın tahtasına konardı).</summary>
        [Test]
        public void Lying_ReportKeepsTile_NoReturnBoard()
        {
            foreach (var wing in Wings.Take(12))
            {
                var p = Params(wing, 23, 1, false);
                var reps = new List<RoomReport>();
                var H = Open(p, reps, B0);
                Calm(H);
                var body = Standing(H)[1];
                int slot = body.Slot, x = body.X, y = body.Y;
                Down(H, body);
                StartEscape(H);
                ToGate(H);
                Assert.AreEqual("won", H.Phase, wing[0].Id + ": ayaktakiler kapıdan çıktı");
                var r = File(p, reps, H);
                Assert.AreEqual(("d", 0, H.Room.Index, x, y), (r.Team[slot].State, r.Team[slot].Body, r.Team[slot].Fell, r.Team[slot].X, r.Team[slot].Y));
                Assert.IsTrue(r.Last && r.Success);
                Assert.IsNull(RaidChain.Next(p, reps), "dönüş odası yok");
                CollectionAssert.IsEmpty(RaidChain.Result(p, reps).Extracted, "yerde kalan çıkarılmaz");
            }
        }

        /// <summary>Ek5-A3c (tek oda, Ek5-S7 c): temiz odadan toplama yoktur. Temiz (makinesiz, kopya dolapsız) saldırı odasında iki düşen:
        /// kaçışta ayaktaki son uzman birini sırtlayıp kapıdan çıkarır (Body 2, Picked 0), öbürü yerde kalır (Body 0, Picked 0). Eski adı
        /// <c>Clean_Collects_IntoNextReturnRoom_ThenExtracted</c> (sürüm 15: temiz A'da yatan gövde dönüşte toplanıp G'ye girerdi, Picked 1).</summary>
        [Test]
        public void Clean_NoCollect_OnlyCarriedOutExtracted()
        {
            foreach (var wing in Wings.Take(12))
            {
                var p = Params(wing, 29, 1, false);
                var reps = new List<RoomReport>();
                var H = Open(p, reps, B0); Clean(H);
                var carried = BySlot(H, 1); var lying = BySlot(H, 2);
                Down(H, carried); Down(H, lying);
                StartEscape(H);
                var bearer = BySlot(H, 0);
                Assert.AreEqual(new[] { bearer }, Standing(H).ToArray());
                CarryOut(H, bearer, carried);
                Assert.AreEqual("won", H.Phase, wing[0].Id + ": ayaktaki son uzman çıktı");
                var r = File(p, reps, H);
                Assert.AreEqual((2, 0), (r.Team[1].Body, r.Team[1].Picked), "kapıdan taşınan çıkarıldı");
                Assert.AreEqual((0, 0), (r.Team[2].Body, r.Team[2].Picked), "temiz odada yatan toplanmaz");
                Assert.IsTrue(r.Last);
                Assert.IsNull(RaidChain.Next(p, reps));
                CollectionAssert.AreEqual(new[] { 1 }, RaidChain.Result(p, reps).Extracted);
            }
        }

        /// <summary>Ek5-A3c (tek oda, Ek5-S7 c): yürüyerek çıkış yalnız saldırı odasının kapısından. Kaçıştan önce düşen yerde kalır (Body 0,
        /// Picked 0); kaçışta düşen ve kapıdan taşınan çıkarılır (Body 2). Eski adı <c>WalkOut_ExtractsCarriedAndClean</c> (sürüm 15: G'de
        /// yatan da batıdaki temiz odadan toplanır, H'nin kapısından ekiple geçen GEÇ'le çıkardı).</summary>
        [Test]
        public void WalkOut_CarriedExtracted_EarlierLyingNot()
        {
            foreach (var wing in Wings.Take(6))
            {
                var p = Params(wing, 31, 1, false);
                var reps = new List<RoomReport>();
                var H = Open(p, reps, B0); Clean(H);
                var early = Standing(H)[1];
                Down(H, early);
                StartEscape(H);
                var team = Standing(H);
                var victim = team.First(u => u.Id != H.Carrier);
                var bearer = team.First(u => u != victim);
                Down(H, victim);
                CarryOut(H, bearer, victim);
                Assert.AreEqual("won", H.Phase, wing[0].Id);
                var r = File(p, reps, H);
                Assert.IsTrue(r.Last);
                Assert.AreEqual((0, 0), (r.Team[early.Slot].Body, r.Team[early.Slot].Picked), "kaçıştan önce yatan yerde kalır");
                Assert.AreEqual((2, 0), (r.Team[victim.Slot].Body, r.Team[victim.Slot].Picked), "kapıdan taşınan çıkarılır");
                CollectionAssert.AreEquivalent(new[] { victim.Slot }, RaidChain.Result(p, reps).Extracted);
            }
        }

        /// <summary>Saldırı odasında (son oda) yerde kalan çıkarılmaz. Ek5-A3c: ayaktakiler kaçışta kapıdan çıkar (sürüm 15'te H geçilirdi,
        /// GEÇ).</summary>
        [Test]
        public void WalkOut_LyingInLastRoom_NotExtracted()
        {
            var wing = Wings[5];
            var p = Params(wing, 33, 1, false);
            var reps = new List<RoomReport>();
            var H = Open(p, reps, B0); StartEscape(H); Clean(H);
            var victim = Standing(H).First(u => u.Id != H.Carrier);
            Down(H, victim);
            ToGate(H);
            var r = File(p, reps, H);
            Assert.IsTrue(r.Last);
            Assert.AreEqual(0, r.Team[victim.Slot].Body, "son odada yerde kalan çıkarılmaz");
            Assert.IsEmpty(RaidChain.Result(p, reps).Extracted);
        }

        /// <summary>Ek5-A3c (tek oda; Ek5-S71 b: saldırı odasında kepenk): saldırı odasında açılan kepenk imzada ("|k") ve oda raporunda
        /// (<c>Opened</c>); dönüş tahtası yok. Eski adı <c>Opened_ShutterStaysOpenOnReturn</c> (sürüm 15: A'da açılan kepenk dönüşte açık
        /// kalırdı).</summary>
        [Test]
        public void Opened_ShutterInReport_NoReturnBoard()
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Shutter != null).Take(12))
            {
                var p = Params(wing, 37, 1, false);
                var reps = new List<RoomReport>();
                var H = Open(p, reps, B0); Calm(H);
                var s = wing[0].Shutter.Value;
                Assert.IsTrue(Baskin.CellAt(H, s.X, s.Y).Shutter && Baskin.CellAt(H, s.X, s.Y).T == "wall");
                Baskin.CellAt(H, s.X, s.Y).T = "floor";
                StringAssert.Contains($"|k{s.X}{s.Y}", Baskin.Signature(H));
                StartEscape(H);
                ToGate(H);
                var r = File(p, reps, H);
                CollectionAssert.AreEqual(new[] { s.Y * 8 + s.X }, r.Opened, wing[0].Id);
                Assert.IsTrue(r.Last);
                Assert.IsNull(RaidChain.Next(p, reps), "dönüş tahtası yok");
                tested++;
            }
            Assert.Greater(tested, 6);
        }

        // ---------- Ölüm kuralı (simülasyon) ----------
        [Test]
        public void Death_CollectedOrExtracted_Recovers([Values(0, 1)] int picked)
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            int n = squad.Count;
            var last = Rep(3, squad: n); last.Last = true; last.Success = true;
            last.Team[1] = new RoomMember { State = "d", Fell = picked == 1 ? 1 : 3, Body = 2, Picked = picked };
            Assert.IsTrue(sim.AdvanceRaidRoom(last).Ok);
            CollectionAssert.AreEqual(new[] { 1 }, sim.FacilityRaidResult().Extracted);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            var person = sim.Board.Person(squad[1].PersonId);
            Assert.IsTrue(person.Alive, "çıkarılan düşen yaşar");
            Assert.Greater(person.Down, 0, "yatış");
            StringAssert.EndsWith("||1", sim.Record.commands.Last(c => c.kind == "raidres").a, "raidres Extracted taşır (Left boş)");
        }

        [Test]
        public void Death_NotCarried_Dies([Values(1, 3)] int fell)
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            int n = squad.Count;
            var last = Rep(3, squad: n); last.Last = true; last.Success = true;
            last.Team[1] = new RoomMember { State = "d", Fell = fell, Body = 0 };
            Assert.IsTrue(sim.AdvanceRaidRoom(last).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsFalse(sim.Board.Person(squad[1].PersonId).Alive, "taşınmayan düşen ölür");
            Assert.IsTrue(sim.Board.Person(squad[0].PersonId).Alive);
            Assert.IsTrue(sim.Board.Person(squad[2].PersonId).Alive);
        }

        [Test]
        public void Death_Retreat_LyingDie_StandingReturn()
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            var G = sim.OpenRaidRoom();
            Calm(G);
            Down(G, BySlot(G, 1));
            Assert.IsTrue(Baskin.Retreat(G));
            var r = sim.RaidRoomReport(G);
            Assert.IsTrue(r.Last && r.Retreat);
            Assert.IsTrue(sim.AdvanceRaidRoom(r).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsFalse(sim.Board.Person(squad[1].PersonId).Alive, "geri çekilmede yerde yatan ölür");
            Assert.IsTrue(sim.Board.Person(squad[0].PersonId).Alive, "ayaktakiler döner");
            Assert.IsTrue(sim.Board.Person(squad[2].PersonId).Alive);
        }

        /// <summary>Ek5-A3c (tek oda, Ek5-S7 c): kaçıştan önce kapı yok; gövdeyi kapı karesine taşıyan tahtada kalır, yere bırakınca
        /// gövde orada yatar. Geri çekilmede gövde yerde sayılır ve kişi ölür, taşıyan döner. Eski adı <c>Death_Retreat_BodyAtGate_Dies</c> (sürüm 15: G'nin
        /// kapısında ekiple bekleyen gövde, oda geçilmeden geri çekilince yerde sayılırdı).</summary>
        [Test]
        public void Death_Retreat_BodyDroppedAtDoor_Dies()
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            var H = sim.OpenRaidRoom();
            Calm(H);
            var body = BySlot(H, 1); var bearer = BySlot(H, 0);
            Down(H, body);
            var door = H.Room.West.First(w => FreeAt(H, w.X, w.Y) || Baskin.UnitAt(H, w.X, w.Y) == bearer);
            var from = FreeNeighbor(H, door).Value;
            Place(bearer, from); Place(body, from);
            Assert.IsTrue(Carry(H, bearer, body));
            Assert.IsTrue(Baskin.DoMove(H, bearer.Id, door.X, door.Y));
            Assert.IsTrue(Drop(H, bearer));
            Assert.IsTrue(Baskin.LyingBody(body) && !bearer.Out, "kapı yok: ikisi de tahtada");
            Assert.IsTrue(Baskin.Retreat(H));
            var r = sim.RaidRoomReport(H);
            Assert.AreEqual(0, r.Team[1].Body, "yerde");
            Assert.IsTrue(r.Last && r.Retreat);
            Assert.IsTrue(sim.AdvanceRaidRoom(r).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsFalse(sim.Board.Person(squad[1].PersonId).Alive, "çıkarılmadı: ölür");
            Assert.IsTrue(sim.Board.Person(squad[0].PersonId).Alive, "taşıyan döner");
        }

        /// <summary>Kaçıştan önce süre doldu: yerde yatan ölür, ayaktakiler döner. Ek5-A3c (tek oda): saldırı odası hedef odasıdır, süre
        /// dolması kayıptır. Eski adı <c>Death_TimeoutBeforeEscape_GAH</c> (sürüm 15: G, A ya da H'de; parametre oda sırasıydı).</summary>
        [Test]
        public void Death_StationsLost_LyingDies()
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            var B = sim.OpenRaidRoom();
            Calm(B);
            Down(B, BySlot(B, 1));
            BreakStations(B);
            Assert.AreEqual("lost", B.Phase);
            Assert.IsFalse(B.Retreated, "istasyonların yıkılması geri çekilme değildir");
            var r = sim.RaidRoomReport(B);
            Assert.IsTrue(r.Last);
            Assert.IsTrue(sim.AdvanceRaidRoom(r).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsFalse(sim.Board.Person(squad[1].PersonId).Alive, "istasyonlar yıkıldı: yerde yatan ölür");
            Assert.IsTrue(sim.Board.Person(squad[0].PersonId).Alive);
        }

        /// <summary>Kapıdan taşınarak çıkarılan düşen yaşar (yatar); kayıttan devam ve tam yeniden oynatma aynı. Ek5-A3c (tek oda, Ek5-S7 c):
        /// saldırı odasında kaçıştan önce düşer, kaçışta sırtlanıp kapıdan çıkarılır (Body 2). Eski adıyla aynı (sürüm 15: G ve A'da ekiple kapıya
        /// sürüklenip taşınır, H'nin kapısından GEÇ'le yürüyerek çıkardı).</summary>
        [Test]
        public void Death_CarriedOut_Recovers_FullReplaySame()
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            // Kayıttan devam: emirden sonra açılan tahta aynı
            sim.Record.day = sim.S.Day;
            var mid = Replay.Restore(sim.Record);
            Assert.AreEqual(0, mid.ReplayFailures);
            Assert.AreEqual(Baskin.Signature(sim.OpenRaidRoom()), Baskin.Signature(mid.OpenRaidRoom()));
            var H = sim.OpenRaidRoom(); Clean(H);
            var body = BySlot(H, 1);
            Down(H, body);
            StartEscape(H);
            Assert.IsTrue(Baskin.LyingBody(body), "kaçıştan önce düştü, yerde");
            var bearer = Standing(H).First(u => u.Id == H.Carrier || !Baskin.IsLoot(H));
            CarryOut(H, bearer, body);
            Assert.AreEqual("won", H.Phase);
            var rh = sim.RaidRoomReport(H);
            Assert.IsTrue(rh.Last);
            Assert.AreEqual(2, rh.Team[1].Body, "kapıdan taşınan çıkarıldı");
            Assert.IsTrue(sim.AdvanceRaidRoom(rh).Ok);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            var person = sim.Board.Person(squad[1].PersonId);
            Assert.IsTrue(person.Alive);
            Assert.Greater(person.Down, 0);
            Assert.IsTrue(sim.S.RaidLog.Last().Success);
            // Tam yeniden oynatma aynı durumu verir
            sim.Record.day = sim.S.Day;
            var again = Replay.Restore(sim.Record);
            Assert.AreEqual(0, again.ReplayFailures);
            Assert.AreEqual(State(sim), State(again));
        }

        // ---------- Aşama 6 kapanışı: eksik tablo satırları ve kural kenarları ----------

        /// <summary>Kaçışta herkes çıkınca tahtada yatan ölür, kapıya taşınan gövde çıkarılır ve yaşar (kayıt 27: süre yok, baskın son uzman
        /// çıkınca biter). 22 Aralık 2026: taşıyan ve gövde kapıda durur, taşıyanın Çık'ı ikisini çıkarır (Ek5-S7 c'de basınca hemen çıkardı).</summary>
        [Test]
        public void Death_Escape_LyingDies_CarriedOutLives()
        {
            var sim = NewSim();
            var squad = sim.S.Raid.Params.Squad.ToList();
            var H = sim.OpenRaidRoom();
            Clean(H);
            StartEscape(H);
            var bearer = BySlot(H, 0); var body = BySlot(H, 1); var lying = BySlot(H, 2);
            Down(H, body);
            Down(H, lying);
            CarryToGate(H, bearer, body);
            Assert.IsTrue(bearer.Out && body.Out, "taşıyan ve gövde Çık ile kapıdan çıktı");
            Assert.AreEqual("won", H.Phase, "ayakta kimse kalmadı: baskın biter, taşıyıcı çıktı");
            var r = sim.RaidRoomReport(H);
            Assert.AreEqual(("d", 2), (r.Team[1].State, r.Team[1].Body), "kapıya taşınan gövde tesisten çıkarıldı");
            Assert.AreEqual(("d", 0), (r.Team[2].State, r.Team[2].Body), "tahtada yatan");
            Assert.IsTrue(sim.AdvanceRaidRoom(r).Ok);
            var res = sim.FacilityRaidResult();
            Assert.IsEmpty(res.Left, "geride kalan ayakta uzman olmaz");
            CollectionAssert.AreEqual(new[] { 1 }, res.Extracted);
            Assert.IsTrue(sim.ResolveRaid(res).Ok);
            Assert.IsFalse(sim.Board.Person(squad[2].PersonId).Alive, "tahtada yatan ölür");
            Assert.IsTrue(sim.Board.Person(squad[1].PersonId).Alive, "kapıdaki gövde kurtarıldı");
        }

        /// <summary>Kartsız yol (planlama panosu kapalı, <c>ReturnSquad</c>) değişmez: çıkarılmayan düşen ölmez, sonucu çıkarılanla aynı.</summary>
        [Test]
        public void Death_CardlessPath_Unchanged()
        {
            var outcomes = new List<string>();
            foreach (int body in new[] { 0, 2 })
            {
                var sim = LegacySimulation.NewGame(101, new Balance
                {
                    shelterEventsEnabled = false, liberationRegionEvents = false,
                });
                Assert.IsNull(sim.Board, "kartsız yol");
                while (!sim.S.Teams.Any(Simulation.TeamReady)) sim.Step();
                var started = sim.StartLiberationRaid("weu_1");
                Assert.IsTrue(started.Ok, started.Msg);
                Assert.IsTrue(RaidChain.IsFacility(sim.S.Raid.Params));
                Assert.AreEqual("loot", sim.S.Raid.Params.MissionKind);
                var team = sim.S.Teams.First(t => t.Id == sim.S.Raid.Team);
                int n = sim.S.Raid.Params.Squad.Count;
                var last = Rep(3, squad: n); last.Last = true; last.Success = true; last.Cargo = 0;
                last.Team[1] = new RoomMember { State = "d", Fell = 3, Body = body };
                Assert.IsTrue(sim.AdvanceRaidRoom(last).Ok);
                var res = sim.FacilityRaidResult();
                Assert.AreEqual(body == 2 ? 1 : 0, res.Extracted.Count);
                double materials = sim.Shelter.Materials;
                Assert.IsTrue(sim.ResolveRaid(res).Ok);
                var rw = sim.S.RaidLog.Last().LiberationReward;
                outcomes.Add(string.Join(";", rw.Squad.Select(s => $"{s.Type}:{s.HpAfter}:{s.Down}:{s.Left}"))
                    + "|" + string.Join(";", team.Members.Select(m => $"{m.Role}:{m.Down}:{m.Wounds}"))
                    + $"|m{sim.Shelter.Materials - materials:R}");
            }
            Assert.IsTrue(outcomes.All(o => o == outcomes[0]), "gövde kartsız yolu değiştirmez:\n" + string.Join("\n", outcomes));
            StringAssert.Contains(":0:True:", outcomes[0], "düşen yatar (ölüm yok)");
        }

        /// <summary>Gövde itilmez: EMP'nin itmesi yanındaki ayaktaki uzmanı iter, aynı karedeki gövdeyi itmez.</summary>
        [Test]
        public void Body_NotPushed()
        {
            int tested = 0;
            foreach (bool dead in new[] { false, true })
                foreach (var wing in Wings.Take(6))
                {
                    var (_, _, B) = Entry(wing);
                    var line = FindLine(B, 5);
                    if (line == null) continue;
                    var (at, d) = line.Value;
                    foreach (var v in B.Units.Where(v => v.Side == 'p')) Place(v, new Baskin.Pt(-5, -5));
                    var emp = BySlot(B, 1);
                    Assert.AreEqual("emp", emp.Type);
                    var other = BySlot(B, 2);
                    Place(emp, at);
                    Place(other, Step(at, d, 4));
                    if (dead) Down(B, other);
                    var t = Step(at, d, 3);
                    Assert.IsTrue(Baskin.DoAct(B, emp.Id, t.X, t.Y), wing[0].Id);
                    var to = dead ? Step(at, d, 4) : Step(at, d, 5);
                    Assert.AreEqual((to.X, to.Y), (other.X, other.Y), dead ? "gövde yerinde" : "ayaktaki itilir");
                    Assert.AreEqual(!dead, B.FxList.Any(f => f.K == "push" && f.Unit == other.Id));
                    tested++;
                    break;
                }
            Assert.AreEqual(2, tested);
        }

        /// <summary>İtilen ya da çekilen uzman yükü almaz (EMP itmesi, kanca çekmesi); yalnız kendi hareketiyle varan alır (karar D14).</summary>
        [Test]
        public void Cargo_NotPickedWhenPushed([Values("itme", "cekme")] string how)
        {
            int tested = 0;
            foreach (var wing in Wings.Take(6))
            {
                var (_, _, B) = Entry(wing);
                var line = FindLine(B, 5);
                if (line == null) continue;
                var (at, d) = line.Value;
                foreach (var v in B.Units.Where(v => v.Side == 'p')) Place(v, new Baskin.Pt(-5, -5));
                var friend = BySlot(B, 0);
                Baskin.Pt cargo;
                if (how == "itme")
                {
                    var emp = BySlot(B, 1);
                    Place(emp, at);
                    Place(friend, Step(at, d, 4));
                    cargo = Step(at, d, 5);
                    B.CargoX = cargo.X; B.CargoY = cargo.Y;
                    Assert.IsTrue(Baskin.DoAct(B, emp.Id, Step(at, d, 3).X, Step(at, d, 3).Y));
                }
                else
                {
                    var ana = BySlot(B, 2);
                    Assert.AreEqual("ana", ana.Type);
                    Place(ana, at);
                    Place(friend, Step(at, d, 3));
                    // Kayıt 28: kanca dostu kullananın yanına kadar çeker; yük o karede (çekilen uzman oraya varır, yükü almaz)
                    cargo = Step(at, d, 1);
                    B.CargoX = cargo.X; B.CargoY = cargo.Y;
                    Assert.IsTrue(Baskin.DoAct(B, ana.Id, friend.X, friend.Y));
                }
                Assert.AreEqual((cargo.X, cargo.Y), (friend.X, friend.Y), how + ": uzman yükün karesine geldi");
                Assert.AreEqual(0, B.Carrier, how + ": yükü almadı");
                Assert.AreEqual((cargo.X, cargo.Y), (B.CargoX, B.CargoY));
                Assert.IsFalse(B.FxList.Any(f => f.K == "cargo-pick"));
                tested++;
                break;
            }
            Assert.AreEqual(1, tested);
        }

        /// <summary>Taşıyıcı geçilemez bir karede (raf kaymasının duvarı) düşerse yük en yakın açık kareye düşer (çekimsiz) ve kendi
        /// hareketiyle varan uzman alır.</summary>
        [Test]
        public void CarrierFalls_OnImpassable_CargoToNearestOpen()
        {
            var (_, _, H) = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            Baskin.CellAt(H, c.X, c.Y).T = "wall";
            var C = H.Clone();
            int rs = H.Rs;
            Down(H, c);
            Assert.AreEqual(0, H.Carrier);
            Assert.IsTrue(H.CargoX >= 0);
            Assert.AreNotEqual((c.X, c.Y), (H.CargoX, H.CargoY), "duvara düşmez");
            var cell = Baskin.CellAt(H, H.CargoX, H.CargoY);
            Assert.IsTrue(cell.T != "wall" && cell.O == null && cell.Door == 0 && cell.Vent == 0);
            Assert.IsNull(Baskin.UnitAt(H, H.CargoX, H.CargoY));
            bool freeNb = Baskin.Dirs.Any(d => FreeAt(C, c.X + d[0], c.Y + d[1]) && Baskin.CellAt(C, c.X + d[0], c.Y + d[1]).Door == 0
                && Baskin.CellAt(C, c.X + d[0], c.Y + d[1]).Vent == 0);
            if (freeNb) Assert.AreEqual(1, Math.Abs(H.CargoX - c.X) + Math.Abs(H.CargoY - c.Y), "boş komşu varken komşuya");
            Assert.IsTrue(H.FxList.Any(f => f.K == "cargo-drop" && f.X == H.CargoX && f.Y == H.CargoY));
            Assert.AreEqual(rs, H.Rs, "RNG çekmez");
            Down(C, C.Units.First(u => u.Id == c.Id));
            Assert.AreEqual((H.CargoX, H.CargoY), (C.CargoX, C.CargoY), "deterministik");
            var cargo = new Baskin.Pt(H.CargoX, H.CargoY);
            var mover = Standing(H).FirstOrDefault(u => Baskin.Reachable(H, u).Any(t => t.X == cargo.X && t.Y == cargo.Y));
            if (mover == null)
            {
                mover = Standing(H).First();
                var nb = FreeNeighbor(H, cargo);
                Assert.IsNotNull(nb);
                Place(mover, nb.Value);
            }
            Assert.IsTrue(Baskin.DoMove(H, mover.Id, cargo.X, cargo.Y));
            Assert.AreEqual(mover.Id, H.Carrier, "yük alınabilir");
        }

        // ---------- Son nefes (aşama 6 kapanışı, geliştirici kararı) ----------
        /// <summary>Makineleri kapatır, birini dron olarak hedefin dik komşusuna koyar ve hedefe ateş niyeti verir (makine evresinde
        /// vurur). Boş komşu yoksa false.</summary>
        static bool Shooter(Baskin.BState B, Baskin.Unit target)
        {
            Calm(B);
            var e = B.Units.FirstOrDefault(u => u.Side == 'e');
            if (e == null) return false;
            for (int d = 0; d < 4; d++)
            {
                int x = target.X - Baskin.Dirs[d][0], y = target.Y - Baskin.Dirs[d][1];
                if (!FreeAt(B, x, y)) continue;
                e.Dead = false; e.Type = "dron"; e.Hp = e.Max = 5; e.Armor = 0; e.Ice = 0; e.Frozen = false;
                Place(e, new Baskin.Pt(x, y));
                e.Intent = new Baskin.Intent { Kind = "shoot", Dir = d };
                return true;
            }
            return false;
        }

        /// <summary>Uzman tek darbede düşer (can 1, plakasız, buzsuz).</summary>
        static void Frail(Baskin.Unit u) { u.Hp = 1; u.Armor = 0; u.Ice = 0; }

        /// <summary>Makine evresinde tahtadaki son uzman düşer, kalanlar tesisin girişinden çıkmış: baskın o evrede biter ve gövde ekiple
        /// gider (son nefes, Body 2). Kural kapalıyken (ölçüm anahtarı) eski kural: yerde kalır. RNG çekilmez. Ek5-A3c (tek oda, Ek5-S7 c):
        /// saldırı odasının kaçışında; eski adı <c>LastBreath_MachinePhase_AutoPass_GoesWithTeam</c> (sürüm 15: G'de öbürleri kapıda beklerken
        /// oda kendiliğinden geçilir, gövde Body 1 ile A'ya konardı).</summary>
        [Test]
        public void LastBreath_MachinePhase_FinalExit_GoesWithTeam([Values(false, true)] bool off)
        {
            int tested = 0;
            foreach (var wing in Wings.Take(9))
            {
                var bal = B0;
                bal.facilityLastBreathDies = off;
                var p = Params(wing, 13, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, bal);
                Assert.AreEqual(!off, B.Moves.LastBreath);
                Calm(B);
                StartEscape(B);
                var last = BySlot(B, 2);
                if (!Shooter(B, last)) continue;
                Frail(last);
                ToGate(B, BySlot(B, 0));
                ToGate(B, BySlot(B, 1));
                Assert.IsTrue(BySlot(B, 0).Out && BySlot(B, 1).Out, "kapıya basan çıktı");
                var twin = B.Clone();
                twin.Moves = MoveRules.From(new Balance { facilityLastBreathDies = !off });
                Assert.IsTrue(Baskin.EndTurn(B), wing[0].Id);
                Assert.IsTrue(Baskin.EndTurn(twin));
                Assert.IsTrue(last.Dead);
                Assert.AreEqual("won", B.Phase, wing[0].Id + ": tahtada uzman kalmadı, baskın biter");
                Assert.AreEqual(!off, last.Breath);
                Assert.AreEqual(twin.Rs, B.Rs, "kural RNG çekmez");
                Assert.AreEqual(!off, B.Log.Any(l => l.Text == Loc.F("{0} son nefeste düştü; ekip onu da götürdü.", Baskin.UnitTypes[last.Type].Name)));
                var r = File(p, reps, B);
                Assert.AreEqual("d", r.Team[2].State);
                Assert.AreEqual(off ? 0 : 2, r.Team[2].Body, off ? "kural kapalı: yerde" : "ekiple çıkarıldı");
                Assert.IsNull(RaidChain.Next(p, reps), "sonraki oda yok");
                CollectionAssert.AreEqual(off ? new int[0] : new[] { 2 }, RaidChain.Result(p, reps).Extracted);
                tested++;
            }
            Assert.Greater(tested, 4);
        }

        /// <summary>Oyuncuya bir tur verilen gövde (bir oyuncu turunun başında tahtada yattı) eski kurala tabidir: taşınmazsa yerde kalır.
        /// Aynı odada sonraki makine evresinde düşen ve oda o evrede biterse ekiple gider. Ek5-A3c (tek oda, Ek5-S7 c): saldırı odasının
        /// kaçışında; sonuncu tesisin girişinde çıkarılır (Body 2; sürüm 15'te G'nin kendiliğinden geçişinde Body 1).</summary>
        [Test]
        public void LastBreath_LyingOneTurn_NotCarried_Dies()
        {
            int tested = 0;
            foreach (var wing in Wings.Take(9))
            {
                var p = Params(wing, 13, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Calm(B);
                StartEscape(B);
                var early = BySlot(B, 2);
                if (!Shooter(B, early)) continue;
                Frail(early);
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.AreEqual("player", B.Phase, "ayaktakiler tahtada: oda sürer");
                Assert.IsTrue(early.Dead && !early.Breath);
                ToGate(B, BySlot(B, 0));
                var late = BySlot(B, 1);
                if (!Shooter(B, late)) continue;
                Frail(late);
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.AreEqual("won", B.Phase);
                Assert.IsFalse(early.Breath, "bir tur yatan: eski kural");
                Assert.IsTrue(late.Breath, "bu evrede düşen: son nefes");
                var r = File(p, reps, B);
                Assert.AreEqual((0, 2), (r.Team[2].Body, r.Team[1].Body));
                tested++;
            }
            Assert.Greater(tested, 4);
        }

        /// <summary>Tesisin girişinde (kaçış) öbürleri tahliye edildikten sonra son uzman makine evresinde düşerse gövde de çıkarılır
        /// (Body 2, yaşar).</summary>
        [Test]
        public void LastBreath_FinalExit_Extracted()
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Mission == "server").Take(6))
            {
                var (p, reps, B) = Entry(wing);
                B.Escape = true;
                Assert.IsTrue(Baskin.IsFinalExit(B));
                var last = BySlot(B, 2);
                ToGate(B, BySlot(B, 0));
                ToGate(B, BySlot(B, 1));
                Assert.IsTrue(BySlot(B, 0).Out && BySlot(B, 1).Out);
                if (!Shooter(B, last)) continue;
                Frail(last);
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.AreEqual("won", B.Phase, wing[0].Id);
                Assert.IsTrue(last.Breath);
                var r = File(p, reps, B);
                Assert.AreEqual(2, r.Team[2].Body);
                CollectionAssert.AreEqual(new[] { 2 }, RaidChain.Result(p, reps).Extracted);
                tested++;
            }
            Assert.Greater(tested, 1);
        }

        /// <summary>Yeni alan geri almada gelir (Unit kopyası) ve imzaya yalnız varsa girer.</summary>
        [Test]
        public void LastBreath_Undo_Signature()
        {
            var (_, _, B) = Entry(Wings[2]);
            var body = BySlot(B, 1);
            Down(B, body);
            string sig = Baskin.Signature(B);
            body.Breath = true;
            Assert.AreNotEqual(sig, Baskin.Signature(B), "imzada");
            var mover = BySlot(B, 0);
            var to = Baskin.Reachable(B, mover).First(t => !Baskin.IsGateTile(B, t.X, t.Y));
            AssertUndoRestores(B, b => Baskin.DoMove(b, mover.Id, to.X, to.Y), "Breath tam dökümde");
            body = BySlot(B, 1);
            Assert.IsTrue(body.Breath);
            Assert.IsTrue(Baskin.DoMove(B, mover.Id, to.X, to.Y));
            BySlot(B, 1).Breath = false;
            Assert.IsTrue(Baskin.Undo(B));
            Assert.IsTrue(BySlot(B, 1).Breath, "geri alma alanı getirir");
        }

        /// <summary>Uzman bir kapı karesindeyse kapı karesi olmayan ilk boş kareye konur: kapıya girmeden tahtada kalır (Assert).</summary>
        static void OffGate(Baskin.BState B, Baskin.Unit u)
        {
            if (!Baskin.IsGateTile(B, u.X, u.Y)) return;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (FreeAt(B, x, y) && !Baskin.IsGateTile(B, x, y)) { Place(u, new Baskin.Pt(x, y)); return; }
            Assert.Fail("kapı dışında boş kare yok: " + B.Room.Id);
        }

        /// <summary>Kaçış kurulumu (hedef odası, kaçış başladı, makineler kalktı): kapıya giren (taşıyıcı varsa o, yükle geçsin), makine
        /// evresinde düşecek gövde ve kapıya girmeden tahtada kalan ayaktaki(ler). Kapıdaki kapıya girer, kalan kapı karesinden çekilir.</summary>
        static (Baskin.Unit Gate, Baskin.Unit Body, List<Baskin.Unit> Stay) EscapeTrio(Baskin.BState B)
        {
            var team = Standing(B);
            Assert.GreaterOrEqual(team.Count, 3, "kadro üç kişi");
            var gate = team.FirstOrDefault(u => u.Id == B.Carrier) ?? team[0];
            var body = team.First(u => u != gate);
            var stay = team.Where(u => u != gate && u != body).ToList();
            ToGate(B, gate);
            foreach (var u in stay) OffGate(B, u);
            return (gate, body, stay);
        }

        /// <summary>Tesisin girişinde (kaçış) öbürleri tahliye edildikten sonra taşıyıcı makine evresinde düşer: yük yerde kalır ve oda
        /// FinishEscape ile kaybedilir ("lost"), ama gövde son nefesle yine çıkarılır (Body 2, Extracted). Kural kapalıyken yerde kalır.</summary>
        [Test]
        public void LastBreath_FinalExit_CargoLost_StillExtracted([Values(false, true)] bool off)
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Mission == "loot").Take(6))
            {
                var bal = B0;
                bal.facilityLastBreathDies = off;
                var p = Params(wing, 13, 1, false);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, bal);
                Calm(B);
                B.Escape = true;
                Assert.IsTrue(Baskin.IsFinalExit(B) && Baskin.IsLoot(B));
                var team = Standing(B);
                var carrier = team.FirstOrDefault(u => u.Type == "tek") ?? team[0];
                B.Carrier = carrier.Id;
                foreach (var u in team.Where(u => u != carrier)) ToGate(B, u);
                Assert.IsTrue(team.Where(u => u != carrier).All(u => u.Out && !u.Dead), "öbürleri tahliye edildi");
                if (!Shooter(B, carrier)) continue;
                Frail(carrier);
                var twin = B.Clone();
                twin.Moves = MoveRules.From(new Balance { facilityLastBreathDies = !off });
                Assert.IsTrue(Baskin.EndTurn(B), wing[0].Id);
                Assert.IsTrue(Baskin.EndTurn(twin));
                Assert.AreEqual("lost", B.Phase, wing[0].Id + ": yük kayıp");
                Assert.AreEqual(Loc.T("Yük odada kaldı: ikmal malzemeleri kaybedildi."), B.OutcomeReason);
                Assert.IsTrue(carrier.Dead && B.Carrier == 0 && B.CargoX >= 0, "yük yerde");
                Assert.AreEqual(!off, carrier.Breath);
                Assert.AreEqual(twin.Rs, B.Rs, "kural RNG çekmez");
                var r = File(p, reps, B);
                Assert.AreEqual(("lost", -2, false, true), (r.End, r.Cargo, r.Success, r.Last));
                Assert.AreEqual(off ? 0 : 2, r.Team[carrier.Slot].Body, off ? "kural kapalı: yerde" : "kayıp odada da çıkarıldı");
                var res = RaidChain.Result(p, reps);
                Assert.IsFalse(res.Success);
                CollectionAssert.IsEmpty(res.Left);
                CollectionAssert.AreEqual(off ? new int[0] : new[] { carrier.Slot }, res.Extracted);
                tested++;
            }
            Assert.Greater(tested, 1);
        }
    }
}
