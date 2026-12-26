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
    /// Tesis hamlelerinin API'si (aşama 6, Docs/TESIS-BASKINLARI-TASARIMI.md §4): eylem kimlikleri ve bedelleri, önkoşullar (eski
    /// tahta, kilit, kapı, kabin), fırlatma, hamle değerlerinin dengeden gelmesi ve geri almanın bütün durum alanlarını kapsaması.
    /// Parça B: pusu, koşu darbesi, iki kişilik iş (ağır kepenk), menfez; her
    /// hamlenin önizlemesi uygulamayla aynıdır ve geri alma tam durumu getirir. Taşıma ve yük <see cref="FacilityFallenTests"/>'te.
    /// </summary>
    public class FacilityMoveTests
    {
        static Balance B0 => Bal(events: false);

        /// <summary>G'nin tahtası (olaysız, makinesiz).</summary>
        static Baskin.BState Entry(int wing = 0, int seed = 41)
        {
            var p = Params(Wings[wing], seed, 1, false);
            var B = Open(p, new List<RoomReport>(), B0);
            Calm(B);
            return B;
        }

        /// <summary>İkmal kanadının saldırı odası (Ek5-A2: kanadın tek odası, raporsuz ilk ziyaret), kaçış başladı (taşıyıcı Teknisyen), makinesiz.</summary>
        static Baskin.BState LootTarget(int seed = 43)
        {
            var wing = Wings.First(w => w[0].Mission == "loot");
            var p = Params(wing, seed, 1, false);
            var H = Open(p, new List<RoomReport>(), B0);
            Calm(H);
            StartEscape(H);
            return H;
        }

        /// <summary>Taşıyıcıyı düz boş hattın başına, alıcıyı <paramref name="k"/> kare öteye koyar.</summary>
        static (Baskin.Unit From, Baskin.Unit To, Baskin.Pt At, int[] D) ThrowLine(Baskin.BState H, int k)
        {
            var line = FindLine(H, k);
            Assert.IsNotNull(line, "düz hat yok: " + H.Room.Id);
            var c = H.Units.First(u => u.Id == H.Carrier);
            var to = Standing(H).First(u => u != c);
            Place(c, line.Value.At);
            Place(to, Step(line.Value.At, line.Value.D, k));
            return (c, to, line.Value.At, line.Value.D);
        }

        // ---------- API ----------
        [Test]
        public void Kinds_AndCosts()
        {
            CollectionAssert.AreEqual(new[] { "pusu", "kosu", "tasi", "birak", "firlat", "ortak", "menfez" }, Baskin.ActionKinds);
            Assert.AreEqual(Baskin.ActionCost.Free, Baskin.CostOf(Baskin.ActAmbush), "kurmak bedava; tetiklenirse sonraki turun kiti");
            Assert.AreEqual(Baskin.ActionCost.Ability, Baskin.CostOf(Baskin.ActThrow));
            Assert.AreEqual(Baskin.ActionCost.Ability, Baskin.CostOf(Baskin.ActJoint));
            Assert.AreEqual(Baskin.ActionCost.MoveAndAbility, Baskin.CostOf(Baskin.ActRush));
            Assert.AreEqual(Baskin.ActionCost.AbilityOnly, Baskin.CostOf(Baskin.ActCarry), "sırtlayan aynı tur yürür");
            Assert.AreEqual(Baskin.ActionCost.Free, Baskin.CostOf(Baskin.ActDrop));
            Assert.AreEqual(Baskin.ActionCost.Move, Baskin.CostOf(Baskin.ActVent));
            Assert.Throws<ArgumentException>(() => Baskin.CostOf("yok"));
        }

        [Test]
        public void MoveRules_FromBalance()
        {
            var d = MoveRules.From(null);
            Assert.AreEqual((0, 3, 2, 3, 1), (d.AmbushDamage, d.RushRun, d.RushPush, d.ThrowRange, d.DragCost));
            var b = new Balance { facilitySightDamage = 5, facilityRushRun = 2, facilityRushPush = 1, facilityThrowRange = 4, facilityDragMoveCost = 0 };
            var m = MoveRules.From(b);
            Assert.AreEqual((0, 2, 1, 4, 0), (m.AmbushDamage, m.RushRun, m.RushPush, m.ThrowRange, m.DragCost));
            // Oda kurulumu dengeden taşır; tahtalar paylaşır
            var p = Params(Wings[0], 41, 1, false);
            var B = Open(p, new List<RoomReport>(), new Balance { liberationRegionEvents = false, facilityThrowRange = 5 });
            Assert.AreEqual(5, B.Moves.ThrowRange);
            Assert.AreSame(B.Moves, B.Clone().Moves);
        }

        [Test]
        public void NotOnBoard_NoActions()
        {
            var H = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            Assert.IsTrue(Baskin.CanAction(H, c, Baskin.ActThrow));
            foreach (var flag in new[] { "out", "cab", "dead" })
            {
                var C = H.Clone();
                var u = C.Units.First(v => v.Id == c.Id);
                if (flag == "out") u.Out = true; else if (flag == "cab") u.Cab = true; else u.Dead = true;
                foreach (var kind in Baskin.ActionKinds) Assert.IsFalse(Baskin.CanAction(C, u, kind), flag + " " + kind);
            }
            var machineTurn = H.Clone();
            machineTurn.Phase = "lost";
            Assert.IsFalse(Baskin.CanAction(machineTurn, machineTurn.Units.First(v => v.Id == c.Id), Baskin.ActThrow));
            Assert.IsFalse(Baskin.CanAction(H, H.Units.First(u => u.Side == 'e'), Baskin.ActThrow), "makine eylem yapmaz");
        }

        [Test]
        public void LockedOrFrozen_OnlyAbilityKinds()
        {
            var H = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            c.Moved = true; // kilitli ya da donmuş uzmanın turu böyle başlar
            Assert.IsTrue(Baskin.CanAction(H, c, Baskin.ActThrow), "fırlatma yeteneğin yerine: serbest");
            Assert.IsTrue(Baskin.CanAction(H, c, Baskin.ActAmbush));
            Assert.IsTrue(Baskin.CanAction(H, c, Baskin.ActJoint));
            Assert.IsFalse(Baskin.CanAction(H, c, Baskin.ActRush), "koşu yürüyüş ister");
            Assert.IsTrue(Baskin.CanAction(H, c, Baskin.ActCarry), "sırtlama yürüyüş istemez");
            c.Acted = true;
            foreach (var kind in Baskin.ActionKinds) Assert.AreEqual(kind == Baskin.ActAmbush, Baskin.CanAction(H, c, kind), kind + " (yalnız pusu hak istemez)");
        }

        [Test]
        public void TypeConditions()
        {
            var H = LootTarget();
            var c = H.Units.First(u => u.Id == H.Carrier);
            var other = Standing(H).First(u => u != c);
            Assert.IsFalse(Baskin.CanAction(H, other, Baskin.ActThrow), "fırlatma yalnız taşıyıcıda");
            // Kayıt 28: menfez her uzmana açık (köpek hariç)
            foreach (var u in Standing(H))
                Assert.IsTrue(Baskin.CanAction(H, u, Baskin.ActVent), "menfez herkese açık: " + u.Type);
        }

        // ---------- Fırlatma ----------
        [Test]
        public void Throw_ChangesCarrier([Values(1, 2, 3)] int k)
        {
            var H = LootTarget();
            var (c, to, _, _) = ThrowLine(H, k);
            var targets = Baskin.ActionTargets(H, c, Baskin.ActThrow);
            Assert.IsTrue(targets.Any(t => t.X == to.X && t.Y == to.Y), "alıcı hedef");
            var pv = Baskin.PreviewAction(H, c.Id, Baskin.ActThrow, to.X, to.Y);
            Assert.AreEqual(to.Id, pv.Carrier, "önizleme taşıyıcıyı gösterir");
            Assert.IsEmpty(pv.Moves);
            Assert.IsTrue(Baskin.DoAction(H, c.Id, Baskin.ActThrow, to.X, to.Y));
            Assert.AreEqual(to.Id, H.Carrier);
            Assert.IsTrue(c.Acted && c.Moved, "yeteneğin yerine");
            CollectionAssert.AreEqual(pv.Fx.Select(f => f.K), H.FxList.Select(f => f.K));
            var fx = H.FxList.Single(f => f.K == "throw");
            Assert.AreEqual((to.X, to.Y, c.Id, to.Id), (fx.X, fx.Y, fx.Unit, fx.N));
            Assert.AreEqual(Loc.F("{0} yükü fırlattı; yükü artık {1} taşıyor.", Baskin.UnitTypes[c.Type].Name, Baskin.UnitTypes[to.Type].Name), H.Log.Last().Text);
            Assert.IsTrue(Baskin.CanAction(H, to, Baskin.ActThrow), "alıcı geri atabilir");
        }

        [Test]
        public void Throw_LineBlocked_BodyDoesNot()
        {
            var H = LootTarget();
            var (c, to, at, d) = ThrowLine(H, 2);
            var mid = Step(at, d, 1);
            var cell = Baskin.CellAt(H, mid.X, mid.Y);
            cell.O = new Baskin.Obj { K = "civ", Hp = 1, Max = 1 };
            Assert.IsEmpty(Baskin.ActionTargets(H, c, Baskin.ActThrow).Where(t => t.X == to.X && t.Y == to.Y), "nesne keser");
            cell.O = null;
            cell.T = "wall";
            Assert.IsEmpty(Baskin.ActionTargets(H, c, Baskin.ActThrow).Where(t => t.X == to.X && t.Y == to.Y), "duvar keser");
            cell.T = "floor";
            var foe = H.Units.First(u => u.Side == 'e');
            foe.Dead = false; foe.Hp = 1; Place(foe, mid);
            Assert.IsEmpty(Baskin.ActionTargets(H, c, Baskin.ActThrow).Where(t => t.X == to.X && t.Y == to.Y), "makine keser");
            foe.Dead = true;
            var third = Standing(H).First(u => u != c && u != to);
            Place(third, mid);
            Assert.IsTrue(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == mid.X && t.Y == mid.Y), "aradaki ekip uzmanı ilk alıcıdır");
            Assert.IsFalse(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == to.X && t.Y == to.Y), "arkasındaki değil");
            third.Dead = true; third.Hp = 0;
            Assert.IsTrue(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == to.X && t.Y == to.Y), "gövde hattı kesmez");
        }

        [Test]
        public void Throw_RangeIsBalance()
        {
            var H = LootTarget();
            var (c, to, _, _) = ThrowLine(H, 4);
            Assert.IsFalse(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == to.X && t.Y == to.Y), "4 kare: menzil 3");
            H.Moves = new MoveRules(3, 2, 4, 1);
            Assert.IsTrue(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == to.X && t.Y == to.Y), "menzil dengeden");
        }

        /// <summary>Çıkan (tahliye edilen) uzmana fırlatılmaz. Eski adı <c>Throw_NotToGate</c> (kapıda bekleyen uzman kalktı).</summary>
        [Test]
        public void Throw_NotToExited()
        {
            var H = LootTarget();
            var (c, to, _, _) = ThrowLine(H, 2);
            to.Out = true;
            Assert.IsFalse(Baskin.ActionTargets(H, c, Baskin.ActThrow).Any(t => t.X == to.X && t.Y == to.Y), "çıkan tahtada değil");
        }

        [Test]
        public void Throw_Undo()
        {
            var H = LootTarget();
            var (c, to, _, _) = ThrowLine(H, 2);
            AssertUndoRestores(H, b => Baskin.DoAction(b, c.Id, Baskin.ActThrow, to.X, to.Y), "fırlatma");
            Assert.AreEqual(c.Id, H.Carrier);
        }

        [Test]
        public void Throw_ThenCatcherCarriesThroughGate()
        {
            var H = LootTarget();
            var (c, to, _, _) = ThrowLine(H, 2);
            Assert.IsTrue(Baskin.DoAction(H, c.Id, Baskin.ActThrow, to.X, to.Y));
            // Atılan yükü alıcı düşürürse yük yere düşer (taşıyıcı kimse o)
            Down(H, to);
            Assert.AreEqual(0, H.Carrier);
            Assert.AreEqual((to.X, to.Y), (H.CargoX, H.CargoY));
        }

        // ---------- Geri alma ----------
        /// <summary>CopyInto bütün BState alanlarını kapsar: hamleden sonra her alan (evre ve geçmiş hariç) varsayılan dışına çekilir;
        /// geri alma tam dökümü hamleden önceki hâle getirmeli. Yeni alan CopyInto'ya eklenmezse burada kırılır.</summary>
        [Test]
        public void CopyInto_CoversEveryField()
        {
            var B = LootTarget();
            var c = B.Units.First(u => u.Id == B.Carrier);
            var to = Reach(B, c);
            string before = FullDump(B);
            Assert.IsTrue(Baskin.DoMove(B, c.Id, to.X, to.Y));
            int changed = 0;
            foreach (var f in typeof(Baskin.BState).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (f.Name == "Hist" || f.Name == "Phase" || f.IsInitOnly) continue;
                var v = f.GetValue(B);
                if (f.FieldType == typeof(int)) f.SetValue(B, (int)v + 7);
                else if (f.FieldType == typeof(bool)) f.SetValue(B, !(bool)v);
                else if (f.FieldType == typeof(string)) f.SetValue(B, (string)v + "x");
                else if (f.FieldType == typeof(double)) f.SetValue(B, (double)v + 1);
                else if (!f.FieldType.IsValueType) f.SetValue(B, null);
                else Assert.Fail("sınanmayan alan türü: " + f.Name);
                changed++;
            }
            Assert.GreaterOrEqual(changed, 40);
            Assert.AreNotEqual(before, FullDump(B));
            Assert.IsTrue(Baskin.Undo(B));
            Assert.AreEqual(before, FullDump(B), "CopyInto bir alanı atlıyor");
        }

        static Baskin.Pt Reach(Baskin.BState B, Baskin.Unit u)
        {
            var r = Baskin.Reachable(B, u).Where(t => !Baskin.IsGateTile(B, t.X, t.Y)).ToList();
            Assert.IsNotEmpty(r);
            return r[0];
        }

        [Test]
        public void Signature_NewSegments_OnlyWhenSet()
        {
            var B = Entry();
            string sig = Baskin.Signature(B);
            StringAssert.DoesNotContain("|y", sig);
            StringAssert.DoesNotContain("|h", sig);
            StringAssert.DoesNotContain("|k", sig);
            StringAssert.DoesNotContain("|B", sig);
            B.CargoX = 3; B.CargoY = 4; B.HoldId = 2; B.HoldX = 5; B.HoldY = 6;
            var u = BySlot(B, 0);
            u.Ambush = true;
            string s2 = Baskin.Signature(B);
            StringAssert.Contains("|y34|h2.56", s2);
            StringAssert.DoesNotContain("|B", s2, "büyük sandığın eki kalktı");
            Assert.AreNotEqual(s2, SignatureWithout(B, u), "kurulu pusu imzada");
            Assert.IsTrue(s2.EndsWith("|R" + B.Room.Id), "oda eki sonda");
        }

        static string SignatureWithout(Baskin.BState B, Baskin.Unit u) { u.Ambush = false; string s = Baskin.Signature(B); u.Ambush = true; return s; }

        /// <summary>Tutuş tur sonunda boşa gider, kaçıştan önce de kaçışta da (eski adları <c>Hold_ClearedAtTurnEndAndPass</c>,
        /// <c>Hold_ClearedAtTurnEnd_NoPassInSingleRoom</c>; GEÇ Ek5-Y5a'da silindi).</summary>
        [Test]
        public void Hold_ClearedAtTurnEnd()
        {
            var B = Entry();
            B.HoldId = BySlot(B, 0).Id; B.HoldX = 1; B.HoldY = 1;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((0, -1, -1), (B.HoldId, B.HoldX, B.HoldY));
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.T("Tutuş boşa gitti.")));
            B.HoldId = BySlot(B, 0).Id; B.HoldX = 1; B.HoldY = 1;
            Assert.IsEmpty(Baskin.GateTiles(B), "kaçıştan önce kapı karesi yok");
            StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            Assert.AreEqual((BySlot(B, 0).Id, 1, 1), (B.HoldId, B.HoldX, B.HoldY), "kaçışın başlaması tutuşa dokunmaz");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((0, -1, -1), (B.HoldId, B.HoldX, B.HoldY), "tur sonu tutuşu bırakır");
        }

        // ---------- Parça B: yardımcılar ----------
        /// <summary>G tahtası (olaysız, makinesiz) ve üstünde <paramref name="len"/> + 1 karelik düz boş hat (kanatlar sırayla aranır).</summary>
        static (Baskin.BState B, Baskin.Pt At, int[] D) EntryLine(int len)
        {
            for (int w = 0; w < Wings.Count; w++)
            {
                var B = Entry(w);
                var line = FindLine(B, len);
                if (line != null) return (B, line.Value.At, line.Value.D);
            }
            Assert.Fail("düz hat yok: " + len);
            return default;
        }

        /// <summary>Devre dışı bir makineyi kareye dron olarak geri getirir (zırhsız, buzsuz, niyetsiz).</summary>
        static Baskin.Unit Foe(Baskin.BState B, Baskin.Pt at, int hp = 5)
        {
            var e = B.Units.First(u => u.Side == 'e');
            e.Dead = false; e.Type = "dron"; e.Hp = e.Max = hp; e.Armor = 0; e.Ice = 0; e.Frozen = false; e.Intent = null;
            Place(e, at);
            return e;
        }

        /// <summary>Kepenkli ve menfezli saldırı odasının tahtası (olaysız, makinesiz; raporsuz ilk ziyaret). Sürüm 15'te A odasıydı
        /// (elle G raporuyla); Ek5-S71 (b) ile ağır kepenk ve menfez çifti kanadın tek odasında (Ek5-A1c).</summary>
        static Baskin.BState VentRoom(int wing = 0, int seed = 41)
        {
            var p = Params(Wings[wing], seed, 1, false);
            var B = Open(p, new List<RoomReport>(), B0);
            Calm(B);
            Assert.IsTrue(IsAttackRoom(B), B.Room.Id);
            Assert.IsTrue(B.Room.Shutter != null && B.Room.Vents.Count == 2 && B.Room.ShutterDoors.Count == 2, B.Room.Id + ": kepenk ve menfez");
            return B;
        }

        /// <summary>İş karesinin sekiz komşusundan geçilebilir ve birimsiz olanlar (y, x sırası).</summary>
        static List<Baskin.Pt> WorkTiles(Baskin.BState B, Baskin.Pt at)
        {
            var o = new List<Baskin.Pt>();
            for (int y = at.Y - 1; y <= at.Y + 1; y++)
                for (int x = at.X - 1; x <= at.X + 1; x++)
                    if ((x != at.X || y != at.Y) && FreeAt(B, x, y)) o.Add(new Baskin.Pt(x, y));
            return o;
        }

        /// <summary>Önizleme uygulamayla aynı (efektler, yer değişimleri) ve asıl durumu değiştirmez; sonra eylem uygulanır (Assert).</summary>
        static Baskin.PreviewResult Act(Baskin.BState B, Baskin.Unit u, string kind, Baskin.Pt at, int other = 0)
        {
            string dump = FullDump(B);
            var pv = Baskin.PreviewAction(B, u.Id, kind, at.X, at.Y, other);
            Assert.IsNotNull(pv, "önizleme: " + kind);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi: " + kind);
            var before = B.Units.ToDictionary(v => v.Id, v => (v.X, v.Y));
            Assert.IsTrue(Baskin.DoAction(B, u.Id, kind, at.X, at.Y, other), "eylem: " + kind);
            CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Unit), B.FxList.Select(f => f.K + f.X + f.Y + f.Unit), "önizleme efektleri: " + kind);
            var moved = B.Units.Where(v => before.ContainsKey(v.Id) && before[v.Id] != (v.X, v.Y)).Select(v => v.Id).OrderBy(i => i);
            CollectionAssert.AreEqual(moved, pv.Moves.Select(m => m.Unit).OrderBy(i => i), "önizleme yer değişimleri: " + kind);
            Assert.AreEqual(B.Carrier, pv.Carrier);
            return pv;
        }

        // ---------- Pusu (26 Aralık 2026: kişinin kiti, kendi menzilinde) ----------
        /// <summary>Kadronun kitleri: 0 sabotaj (bitişik), 1 EMP (2–5), 2 kanca (1–5).</summary>
        static readonly string[] SlotKits = { "sabotaj", "emp", "kanca" };

        static (Baskin.BState B, Baskin.Unit U, Baskin.Pt At, int[] D) Ambusher(int slot)
        {
            var (B, at, d) = EntryLine(4);
            B.StillTurns = 99; // makineler yürümez
            var u = BySlot(B, slot);
            Assert.AreEqual(SlotKits[slot], Baskin.AmbushKit(u));
            Place(u, at);
            return (B, u, at, d);
        }

        static bool SetAmbush(Baskin.BState B, Baskin.Unit u) => Baskin.DoAction(B, u.Id, Baskin.ActAmbush, u.X, u.Y);

        [Test]
        public void Ambush_IsFree_AndCoversTheKitsRange([Values(0, 1, 2)] int slot)
        {
            var (B, u, at, d) = Ambusher(slot);
            CollectionAssert.AreEqual(new[] { (at.X, at.Y) }, Baskin.ActionTargets(B, u, Baskin.ActAmbush).Select(p => (p.X, p.Y)), "tek hedef kendi karesi");
            var pv = Act(B, u, Baskin.ActAmbush, at);
            Assert.IsTrue(u.Ambush);
            Assert.IsFalse(u.Acted || u.Moved, "hak harcamaz");
            var line = Enumerable.Range(1, 4).Where(k => pv.Line.Any(p => p.X == at.X + d[0] * k && p.Y == at.Y + d[1] * k));
            CollectionAssert.AreEqual(slot == 0 ? new[] { 1 } : slot == 1 ? new[] { 2, 3, 4 } : new[] { 1, 2, 3, 4 }, line, "kitin normal menzili");
            CollectionAssert.AreEqual(pv.Line.Select(p => (p.X, p.Y)), Baskin.AmbushTiles(B, u).Select(p => (p.X, p.Y)));
            Assert.IsFalse(Baskin.CanAction(B, u, Baskin.ActAmbush), "turda bir kez");
            Assert.AreEqual(Loc.F("{0} pusu kurdu.", Baskin.UnitTypes[u.Type].Name), B.Log.Last().Text);
        }

        [TestCase(0, 1)] [TestCase(1, 2)] [TestCase(1, 4)] [TestCase(2, 1)] [TestCase(2, 4)]
        public void Ambush_FiresTheKit_AndSpendsItNextTurn(int slot, int k)
        {
            var (B, u, at, d) = Ambusher(slot);
            var e = Foe(B, Step(at, d, k));
            // Aynı kitin oyuncu elinden vuruşu: hasarı (çekerken geçtiği kablo da) ve yeri aynı olmalı
            var C = B.Clone(); var same = C.Units.First(v => v.Id == e.Id);
            ApplyAbilityM.Invoke(null, new object[] { C, C.Units.First(v => v.Id == u.Id), e.X, e.Y, SlotKits[slot], 0 });
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.Less(e.Hp, 5);
            Assert.AreEqual((same.Hp, same.X, same.Y), (e.Hp, e.X, e.Y), "kitin kendi vuruşu");
            var hit = B.FxList.Single(f => f.K == "ambush-hit");
            Assert.AreEqual((e.Id, u.Id, SlotKits[slot]), (hit.Unit, hit.N, hit.Obj));
            if (slot == 2) Assert.AreEqual(1, Math.Abs(e.X - u.X) + Math.Abs(e.Y - u.Y), "kanca yanına çeker");
            Assert.IsTrue(u.Acted && u.Fired, "kit bu tur kullanılmış");
            Assert.IsFalse(u.Moved, "yürüyebilir");
            Assert.IsTrue(Baskin.CanMove(B, u));
            Assert.IsFalse(Baskin.CanAct(B, u));
            Assert.IsTrue(B.Units.All(v => !v.Ambush), "pusu tur sonunda silinir");
            e.Dead = true;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsFalse(u.Acted || u.Fired, "sonraki tur kit geri gelir");
        }

        [TestCase(0, 2)] [TestCase(1, 1)]
        public void Ambush_OutOfRange_CostsNothing(int slot, int k)
        {
            var (B, u, at, d) = Ambusher(slot);
            var e = Foe(B, Step(at, d, k));
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(5, e.Hp);
            Assert.IsFalse(u.Acted || u.Fired || u.Ambush, "tetiklenmeyen pusunun bedeli yok");
        }

        /// <summary>Kitini ve yürüyüşünü kullanan da kurar; kuran sonra yürüyebilir, pusu yeni yerinden ateşlenir.</summary>
        [Test]
        public void Ambush_AfterTheKit_AndBeforeTheWalk()
        {
            var (B, u, at, d) = Ambusher(1);
            var e = Foe(B, Step(at, d, 4));
            u.Acted = u.Moved = true;
            Assert.IsTrue(Baskin.CanAction(B, u, Baskin.ActAmbush), "hak istemez");
            Assert.IsTrue(SetAmbush(B, u));
            u.Acted = u.Moved = false;
            var to = Step(at, d, 1);
            Assert.IsTrue(Baskin.DoMove(B, u.Id, to.X, to.Y));
            Assert.IsTrue(u.Ambush, "yürüyünce kalır");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(4, e.Hp);
        }

        [Test]
        public void Ambush_BonusDamage()
        {
            var (B, u, at, d) = Ambusher(2);
            B.Moves = new MoveRules(3, 2, 3, 1, ambushDamage: 1);
            var e = Foe(B, Step(at, d, 3));
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(3, e.Hp, "kanca 1 + pusu 1");
        }

        [Test]
        public void Ambush_HookStopsAtFriendObjectWall([Values("dost", "nesne", "duvar")] string block)
        {
            var (B, u, at, d) = Ambusher(2);
            var e = Foe(B, Step(at, d, 3));
            var mid = Step(at, d, 2);
            var friend = BySlot(B, 1);
            int friendHp = friend.Hp;
            if (block == "dost") Place(friend, mid);
            else if (block == "nesne") Baskin.CellAt(B, mid.X, mid.Y).O = new Baskin.Obj { K = "rack", Hp = 1, Max = 1 };
            else Baskin.CellAt(B, mid.X, mid.Y).T = "wall";
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(5, e.Hp, block + " kancayı keser");
            Assert.AreEqual((friendHp, (at.X, at.Y)), (friend.Hp, (u.X, u.Y)), "dost vurulmaz, pusucu çekilmez");
            Assert.IsFalse(u.Fired);
        }

        /// <summary>EMP engelin üstünden gider ama arkadaşını itecekse atılmaz.</summary>
        [Test]
        public void Ambush_EmpOverObstacles_NeverPushesAFriend([Values(false, true)] bool friendBeside)
        {
            var (B, u, at, d) = Ambusher(1);
            var e = Foe(B, Step(at, d, 3));
            if (friendBeside) Place(BySlot(B, 0), Step(at, d, 2)); else Baskin.CellAt(B, at.X + d[0] * 2, at.Y + d[1] * 2).T = "wall";
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(friendBeside ? 5 : 4, e.Hp);
            Assert.AreEqual(!friendBeside, u.Fired);
        }

        [Test]
        public void Ambush_TwoPeopleHitTwice_KillDropsIntent()
        {
            var (B, a, at, d) = Ambusher(1);
            var b = BySlot(B, 2);
            Place(b, Step(at, d, 4));
            var e = Foe(B, Step(at, d, 2), hp: 2);
            Assert.IsTrue(SetAmbush(B, a));
            Assert.IsTrue(SetAmbush(B, b));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(e.Dead, "iki pusu ayrı ayrı vurur");
            Assert.AreEqual(2, B.FxList.Count(f => f.K == "ambush-hit"));
            Assert.IsFalse(Baskin.Intents(B).Any(i => i.Unit == e.Id), "ölen makinenin niyeti düşer");
            Assert.AreEqual("player", B.Phase);
        }

        [Test]
        public void Ambush_OwnerDownOrInCloud_NoFire([Values(false, true)] bool cloud)
        {
            var (B, u, at, d) = Ambusher(1);
            var e = Foe(B, Step(at, d, 2));
            Assert.IsTrue(SetAmbush(B, u));
            if (cloud) { B.Ev = new Baskin.EvState { Id = "bulut" }; Baskin.CellAt(B, at.X, at.Y).Cloud = true; } else Down(B, u);
            Assert.IsEmpty(Baskin.AmbushTiles(B, u));
            if (!cloud) { Assert.IsTrue(Baskin.EndTurn(B)); Assert.AreEqual(5, e.Hp, "düşenin pususu ateşlenmez"); Assert.IsFalse(u.Ambush); }
        }

        [Test]
        public void Ambush_NeedsAKitThatStrikes_AndEmptyHands()
        {
            var (B, u, _, _) = Ambusher(0);
            var friend = BySlot(B, 1);
            u.Carry = friend.Id;
            Assert.IsFalse(Baskin.CanAction(B, u, Baskin.ActAmbush), "taşırken yalnız yürür");
            u.Carry = 0;
            Assert.IsTrue(Baskin.CanAction(B, u, Baskin.ActAmbush));
            u.Type = Baskin.FieldType; u.Abilities = null; // kitsiz ekip üyesi
            Assert.IsNull(Baskin.AmbushKit(u));
            Assert.IsFalse(Baskin.CanAction(B, u, Baskin.ActAmbush), "vuran kit yok");
        }

        [Test]
        public void Ambush_MachineAiBlind_NoRngDraw()
        {
            var (B, u, at, d) = Ambusher(1);
            B.StillTurns = 0;
            var e = Foe(B, Step(at, d, 3));
            var C = B.Clone();
            Assert.IsTrue(SetAmbush(B, u));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(Baskin.EndTurn(C));
            var e2 = C.Units.First(v => v.Id == e.Id);
            Assert.AreEqual((e2.X, e2.Y, e2.Intent?.Kind, e2.Intent?.Dir), (e.X, e.Y, e.Intent?.Kind, e.Intent?.Dir), "plan pusuyu görmez");
            Assert.AreEqual(C.Rs, B.Rs, "pusu RNG çekmez");
        }

        [Test]
        public void Ambush_Undo()
        {
            var (B, u, _, _) = Ambusher(1);
            AssertUndoRestores(B, b => Baskin.DoAction(b, u.Id, Baskin.ActAmbush, u.X, u.Y), "pusu");
            Assert.IsFalse(B.Units.First(v => v.Id == u.Id).Ambush);
        }

        // ---------- Koşu darbesi ----------
        [Test]
        public void Rush_PushesTwo()
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0); // Teknisyen: yürüyüş 3
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            Assert.IsTrue(Baskin.ActionTargets(B, u, Baskin.ActRush).Any(t => t.X == e.X && t.Y == e.Y));
            var pv = Act(B, u, Baskin.ActRush, Step(at, d, 4));
            Assert.AreEqual((Step(at, d, 3).X, Step(at, d, 3).Y), (u.X, u.Y), "koşucu makinenin önünde");
            Assert.AreEqual((Step(at, d, 6).X, Step(at, d, 6).Y), (e.X, e.Y), "iki kare itme");
            Assert.AreEqual(5, e.Hp, "darbenin kendi hasarı yok");
            Assert.AreEqual(3, u.Hp);
            Assert.IsTrue(u.Acted && u.Moved);
            CollectionAssert.AreEqual(new[] { "rush", "push", "push" }, B.FxList.Select(f => f.K));
            Assert.AreEqual(2, pv.Moves.Count);
        }

        [Test]
        public void Rush_FirstPushBlocked_NoSecond([Values("duvar", "nesne")] string block)
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0);
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            var behind = Step(at, d, 5);
            if (block == "duvar") Baskin.CellAt(B, behind.X, behind.Y).T = "wall";
            else Baskin.CellAt(B, behind.X, behind.Y).O = new Baskin.Obj { K = "cool", Hp = 5, Max = 5 };
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, e.X, e.Y));
            Assert.AreEqual((Step(at, d, 4).X, Step(at, d, 4).Y), (e.X, e.Y), "yerinde kaldı");
            Assert.AreEqual(4, e.Hp, "tek çarpışma: 1 hasar");
            Assert.AreEqual(1, B.FxList.Count(f => f.K == "push"), "ikinci itme yok");
            if (block == "duvar") Assert.AreEqual(1, Baskin.CellAt(B, behind.X, behind.Y).WallHits, "23 Aralık 2026: çarpan robot duvarı çatlatır");
        }

        [Test]
        public void Rush_CableBurns()
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0);
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            var c = Step(at, d, 5);
            Baskin.CellAt(B, c.X, c.Y).T = "cable";
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, e.X, e.Y));
            Assert.AreEqual(4, e.Hp, "kablo 1 hasar");
            Assert.AreEqual((Step(at, d, 6).X, Step(at, d, 6).Y), (e.X, e.Y), "itme sürer");
        }

        [Test]
        public void Rush_LineLength([Values(2, 3, 4, 5, 6)] int k)
        {
            var (B, at, d) = EntryLine(6);
            var tek = BySlot(B, 0); // yürüyüş 3: koşu 3
            var ana = B.Units.First(v => v.Side == 'p' && v.Type == "ana"); // yürüyüş 4: koşu 3–4
            var e = Foe(B, Step(at, d, k));
            Place(tek, at);
            bool hit(Baskin.Unit v) => Baskin.ActionTargets(B, v, Baskin.ActRush).Any(t => t.X == e.X && t.Y == e.Y);
            Assert.AreEqual(k == 4, hit(tek), "Teknisyen L = " + (k - 1));
            Place(tek, Step(at, d, -10));
            Place(ana, at);
            Assert.AreEqual(k == 4 || k == 5, hit(ana), "Analist L = " + (k - 1));
        }

        [Test]
        public void Rush_FriendObjectWall_NotOffered_BodyDoesNot([Values("dost", "nesne", "duvar", "govde")] string block)
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0);
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            var mid = Step(at, d, 2);
            if (block == "dost") Place(BySlot(B, 1), mid);
            else if (block == "nesne") Baskin.CellAt(B, mid.X, mid.Y).O = new Baskin.Obj { K = "civ", Hp = 1, Max = 1 };
            else if (block == "duvar") Baskin.CellAt(B, mid.X, mid.Y).T = "wall";
            else { var b = BySlot(B, 1); Place(b, mid); Down(B, b); }
            bool hit = Baskin.ActionTargets(B, u, Baskin.ActRush).Any(t => t.X == e.X && t.Y == e.Y);
            Assert.AreEqual(block == "govde", hit, block);
            if (hit)
            {
                Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, e.X, e.Y));
                Assert.AreEqual((Step(at, d, 3).X, Step(at, d, 3).Y), (u.X, u.Y), "gövdenin üstünden koşar");
            }
        }

        /// <summary>Koşu darbesi kapı karesinde biter: uzman kapıdan çıkmaz, tahtada kalır, aynı tur EnterGate ile çıkabilir. Ek5-A3a: tek
        /// odada kapı saldırı odasının kaçışındaki batı girişidir (D8/E8, sunucu kanadı; sürüm 15'te G'nin ileri geçidi) ve tesisin
        /// girişidir: EnterGate çıkarır (Out).</summary>
        [Test]
        public void Rush_EndsOnGate_StaysOnBoard()
        {
            var B = Entry(Wings.FindIndex(w => w[0].Mission == "server"));
            StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            var g = B.Room.West[0];
            var g2 = B.Room.West[1];
            int dy = g2.Y - g.Y, dx = g2.X - g.X; // iki geçit karesi bitişik: koşu geçit boyunca, makine öbür geçitte
            var start = new Baskin.Pt(g.X - 3 * dx, g.Y - 3 * dy);
            if (start.X < 0 || start.Y < 0 || start.X >= Baskin.N || start.Y >= Baskin.N) { (g, g2) = (g2, g); dx = -dx; dy = -dy; start = new Baskin.Pt(g.X - 3 * dx, g.Y - 3 * dy); }
            for (int k = 0; k < 3; k++)
            {
                var c = Baskin.CellAt(B, start.X + dx * k, start.Y + dy * k);
                c.T = "floor"; c.O = null;
            }
            foreach (var v in B.Units.Where(v => v.Side == 'p')) Place(v, new Baskin.Pt(-5, -5));
            var u = BySlot(B, 0);
            Place(u, start);
            var e = Foe(B, g2);
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, g2.X, g2.Y));
            Assert.AreEqual((g.X, g.Y), (u.X, u.Y));
            Assert.IsFalse(u.Out, "koşu kapıdan çıkarmaz");
            Assert.IsTrue(Baskin.OnBoard(u));
            Assert.AreEqual("player", B.Phase);
            Assert.IsTrue(Baskin.EnterGate(B, u.Id), "aynı tur kapıya girebilir");
            Assert.IsTrue(u.Out, "tesisin girişinde EnterGate çıkarır");
        }

        [Test]
        public void Rush_PicksCargo_PushedMachineDoesNot()
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0);
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            var end = Step(at, d, 3);
            B.CargoX = end.X; B.CargoY = end.Y;
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, e.X, e.Y));
            Assert.AreEqual(u.Id, B.Carrier, "koşu bitişi yükü alır");
            Assert.AreEqual(-1, B.CargoX);
            // İtilen makine yükün karesine gelse de almaz (makineler yüke dokunmaz)
            var (C, at2, d2) = EntryLine(6);
            var r = BySlot(C, 0);
            Place(r, at2);
            var f = Foe(C, Step(at2, d2, 4));
            C.CargoX = Step(at2, d2, 6).X; C.CargoY = Step(at2, d2, 6).Y;
            Assert.IsTrue(Baskin.DoAction(C, r.Id, Baskin.ActRush, f.X, f.Y));
            Assert.AreEqual((C.CargoX, C.CargoY), (f.X, f.Y), "makine yükün karesinde");
            Assert.AreEqual(0, C.Carrier, "itilen almaz");
        }

        /// <summary>Koşu turnikenin kapalı yönünden geçmez (yürüyüşün kuralı, <see cref="Baskin.CanStep"/>); açık yönde geçer.</summary>
        [Test]
        public void Rush_Turnstile()
        {
            var B = Entry();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++) { var c = Baskin.CellAt(B, x, y); c.T = "floor"; c.O = null; }
            foreach (var v in B.Units.Where(v => v.Side == 'p')) Place(v, new Baskin.Pt(-5, -5));
            var u = BySlot(B, 0); // Teknisyen: koşu 3
            // Hol (4, 3) çevresinde; (2, 3) turnikeli dış kare; vardiya içeri (Mode 0): holden (3, 3) → (2, 3) kapalı
            B.Ev = new Baskin.EvState { Id = "turnike", Q = new Baskin.Pt(4, 3), Area2 = new List<Baskin.Pt> { new Baskin.Pt(2, 3) } };
            Assert.IsFalse(Baskin.CanStep(B, 3, 3, 2, 3));
            Assert.IsTrue(Baskin.CanStep(B, 2, 3, 3, 3));
            // Batıya, holün içinden dışarı: (4, 3) → (1, 3)'teki makine; yol kapalı kenardan geçer
            Place(u, new Baskin.Pt(5, 3));
            var e = Foe(B, new Baskin.Pt(1, 3));
            Assert.IsFalse(Baskin.ActionTargets(B, u, Baskin.ActRush).Any(t => t.X == 1 && t.Y == 3), "kapalı yön");
            var ev = B.Ev;
            B.Ev = null;
            Assert.IsTrue(Baskin.ActionTargets(B, u, Baskin.ActRush).Any(t => t.X == 1 && t.Y == 3), "turnikesiz aynı hat açık");
            B.Ev = ev;
            // Doğuya, dışarıdan hole: açık yön
            Place(u, new Baskin.Pt(1, 3));
            Place(e, new Baskin.Pt(5, 3));
            Assert.IsTrue(Baskin.ActionTargets(B, u, Baskin.ActRush).Any(t => t.X == 5 && t.Y == 3), "açık yön");
            Assert.IsTrue(Baskin.DoAction(B, u.Id, Baskin.ActRush, 5, 3));
            Assert.AreEqual((4, 3), (u.X, u.Y));
        }

        [Test]
        public void Rush_Undo()
        {
            var (B, at, d) = EntryLine(6);
            var u = BySlot(B, 0);
            Place(u, at);
            var e = Foe(B, Step(at, d, 4));
            AssertUndoRestores(B, b => Baskin.DoAction(b, u.Id, Baskin.ActRush, e.X, e.Y), "koşu");
        }

        // ---------- İki kişilik iş ----------
        [Test]
        public void Joint_TwoSameTurn_OpensShutter()
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var doors = B.Room.ShutterDoors;
            var a = BySlot(B, 0); var b = BySlot(B, 1);
            Assert.IsNull(Baskin.UnitAt(B, doors[0].X, doors[0].Y));
            Assert.IsNull(Baskin.UnitAt(B, doors[1].X, doors[1].Y));
            Place(a, doors[0]); Place(b, doors[1]);
            Assert.IsFalse(Baskin.Reachable(B, a).Any(t => t.X == sh.X && t.Y == sh.Y), "kepenk kapalı");
            var pv1 = Act(B, a, Baskin.ActJoint, sh);
            Assert.IsFalse(pv1.Opens);
            Assert.AreEqual((a.Id, sh.X, sh.Y), (B.HoldId, B.HoldX, B.HoldY), "ilk uzman tutar");
            Assert.IsTrue(a.Acted && a.Moved, "yeteneğin yerine");
            Assert.AreEqual("wall", Baskin.CellAt(B, sh.X, sh.Y).T);
            Assert.AreEqual(Loc.F("{0} kepengi tutuyor: ikinci uzman bu tur gelmeli.", Baskin.UnitTypes[a.Type].Name), B.Log.Last().Text);
            Assert.IsFalse(Baskin.ActionTargets(B, a, Baskin.ActJoint).Any(), "tutan ikinci kez yapamaz");
            var pv2 = Act(B, b, Baskin.ActJoint, sh);
            Assert.IsTrue(pv2.Opens);
            var c = Baskin.CellAt(B, sh.X, sh.Y);
            Assert.AreEqual("floor", c.T, "kepenk kalktı");
            Assert.IsTrue(c.Shutter, "bayrak kalır");
            Assert.AreEqual((0, -1, -1), (B.HoldId, B.HoldX, B.HoldY));
            Assert.AreEqual(Loc.T("Kepenk kalktı."), B.Log.Last().Text);
            StringAssert.Contains($"|k{sh.X}{sh.Y}", Baskin.Signature(B));
            // Yol kısalır: kepengin karesinden yürünür; açık kepenk artık iş değil
            Assert.IsTrue(Baskin.Reachable(B, a).Any(t => t.X == sh.X && t.Y == sh.Y), "kepengin karesi yürünür");
            var C = B.Clone();
            var ca = C.Units.First(v => v.Id == a.Id);
            ca.Acted = ca.Moved = false;
            Assert.IsEmpty(Baskin.ActionTargets(C, ca, Baskin.ActJoint).Where(t => t.X == sh.X && t.Y == sh.Y), "açık kepenk iş değil");
        }

        [Test]
        public void Joint_SecondNextTurn_Wasted()
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var a = BySlot(B, 0); var b = BySlot(B, 1);
            Place(a, B.Room.ShutterDoors[0]); Place(b, B.Room.ShutterDoors[1]);
            Assert.IsTrue(Baskin.DoAction(B, a.Id, Baskin.ActJoint, sh.X, sh.Y));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(0, B.HoldId, "tutuş boşa gitti");
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.T("Tutuş boşa gitti.")));
            Assert.IsTrue(Baskin.DoAction(B, b.Id, Baskin.ActJoint, sh.X, sh.Y));
            Assert.AreEqual("wall", Baskin.CellAt(B, sh.X, sh.Y).T, "ertesi tur açmaz, yeniden tutar");
            Assert.AreEqual(b.Id, B.HoldId);
        }

        [Test]
        public void Joint_HolderPulledAwayOrDown_Rehold([Values(false, true)] bool down)
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var a = BySlot(B, 0); var b = BySlot(B, 1);
            Place(a, B.Room.ShutterDoors[0]); Place(b, B.Room.ShutterDoors[1]);
            Assert.IsTrue(Baskin.DoAction(B, a.Id, Baskin.ActJoint, sh.X, sh.Y));
            if (down) Down(B, a);
            else Place(a, Baskin.Reachable(B, b).First(t => Math.Max(Math.Abs(t.X - sh.X), Math.Abs(t.Y - sh.Y)) >= 2));
            Assert.IsTrue(Baskin.DoAction(B, b.Id, Baskin.ActJoint, sh.X, sh.Y));
            Assert.AreEqual("wall", Baskin.CellAt(B, sh.X, sh.Y).T, "tutuş bozuldu");
            Assert.AreEqual(b.Id, B.HoldId, "ikinci yeni tutuş olur");
        }

        [Test]
        public void Joint_EightNeighbours()
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var u = BySlot(B, 0);
            for (int y = sh.Y - 2; y <= sh.Y + 2; y++)
                for (int x = sh.X - 2; x <= sh.X + 2; x++)
                {
                    if (!FreeAt(B, x, y) && !(u.X == x && u.Y == y)) continue;
                    Place(u, new Baskin.Pt(x, y));
                    bool near = Math.Max(Math.Abs(x - sh.X), Math.Abs(y - sh.Y)) == 1;
                    Assert.AreEqual(near, Baskin.ActionTargets(B, u, Baskin.ActJoint).Any(t => t.X == sh.X && t.Y == sh.Y), $"{x},{y}");
                }
            // Sekiz komşudan herhangi ikisindeki iki uzman kaldırır
            var side = WorkTiles(B, sh);
            Assert.GreaterOrEqual(side.Count, 2);
            var a = BySlot(B, 1); var b = BySlot(B, 2);
            Place(u, new Baskin.Pt(-5, -5));
            Place(a, side[0]); Place(b, side[1]);
            Assert.IsTrue(Baskin.DoAction(B, a.Id, Baskin.ActJoint, sh.X, sh.Y));
            Assert.IsTrue(Baskin.DoAction(B, b.Id, Baskin.ActJoint, sh.X, sh.Y));
            Assert.AreEqual("floor", Baskin.CellAt(B, sh.X, sh.Y).T);
        }

        [Test]
        public void Joint_Undo_HoldAndOpen()
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var a = BySlot(B, 0); var b = BySlot(B, 1);
            Place(a, B.Room.ShutterDoors[0]); Place(b, B.Room.ShutterDoors[1]);
            AssertUndoRestores(B, s => Baskin.DoAction(s, a.Id, Baskin.ActJoint, sh.X, sh.Y), "tutuş");
            Assert.IsTrue(Baskin.DoAction(B, a.Id, Baskin.ActJoint, sh.X, sh.Y));
            AssertUndoRestores(B, s => Baskin.DoAction(s, b.Id, Baskin.ActJoint, sh.X, sh.Y), "açılış");
            Assert.AreEqual(a.Id, B.HoldId, "geri alma tutuşu getirir");
            Assert.AreEqual("wall", Baskin.CellAt(B, sh.X, sh.Y).T);
        }

        [Test]
        public void Shutter_NotDynamiteTarget()
        {
            var B = VentRoom();
            var sh = B.Room.Shutter.Value;
            var m = BySlot(B, 0);
            m.Type = "maden"; m.Charges = 2;
            Place(m, B.Room.ShutterDoors[0]);
            Assert.IsFalse(Baskin.Targets(B, m).Any(t => t.X == sh.X && t.Y == sh.Y), "kepenk dinamitle açılmaz");
            Baskin.CellAt(B, sh.X, sh.Y).Shutter = false;
            Assert.IsTrue(Baskin.Targets(B, m).Any(t => t.X == sh.X && t.Y == sh.Y), "sıradan duvar hedef");
        }

        // ---------- Menfez ----------
        static Baskin.Unit Analyst(Baskin.BState B) => B.Units.First(u => u.Side == 'p' && u.Type == "ana");

        [Test]
        public void Vent_Teleports_KeepsAbility()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            Place(ana, v[0]);
            CollectionAssert.AreEqual(new[] { (v[1].X, v[1].Y) }, Baskin.ActionTargets(B, ana, Baskin.ActVent).Select(t => (t.X, t.Y)));
            var pv = Act(B, ana, Baskin.ActVent, v[1]);
            Assert.AreEqual((v[1].X, v[1].Y), (ana.X, ana.Y));
            Assert.IsTrue(ana.Moved, "yürüyüş biter");
            Assert.IsFalse(ana.Acted, "yetenek durur");
            Assert.IsTrue(Baskin.CanAct(B, ana));
            Assert.AreEqual(1, pv.Moves.Count);
            var fx = B.FxList.Single(f => f.K == "vent");
            Assert.AreEqual((v[0].X, v[0].Y, v[1].X - v[0].X, v[1].Y - v[0].Y), (fx.X, fx.Y, fx.Dx, fx.Dy));
            Assert.IsFalse(Baskin.CanAction(B, ana, Baskin.ActVent), "bir kez");
        }

        /// <summary>Kayıt 28: menfezden her uzman geçer (eskiden yalnız Analist); köpek geçmez.</summary>
        [Test]
        public void Vent_AnyoneButDog()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var tek = BySlot(B, 0);
            Assert.AreNotEqual("ana", tek.Type);
            var dog = AddDog(B, 0, v[0]);
            Assert.IsEmpty(Baskin.ActionTargets(B, dog, Baskin.ActVent), "köpek menfezden geçmez");
            B.Units.Remove(dog);
            Place(tek, v[0]);
            CollectionAssert.AreEqual(new[] { (v[1].X, v[1].Y) }, Baskin.ActionTargets(B, tek, Baskin.ActVent).Select(t => (t.X, t.Y)));
        }

        [Test]
        public void Vent_NeedsMoveLeft()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            var n = Baskin.Dirs.Select(d => new Baskin.Pt(v[0].X + d[0], v[0].Y + d[1]))
                .First(t => FreeAt(B, t.X, t.Y) && Baskin.CellAt(B, t.X, t.Y).Vent == 0 && !Baskin.IsGateTile(B, t.X, t.Y));
            Place(ana, n);
            ana.MoveRange = 1;
            Assert.IsEmpty(Baskin.ActionTargets(B, ana, Baskin.ActVent), "uca varmak bütün yürüyüşü harcar");
            ana.MoveRange = 2;
            CollectionAssert.AreEqual(new[] { (v[1].X, v[1].Y) }, Baskin.ActionTargets(B, ana, Baskin.ActVent).Select(t => (t.X, t.Y)));
            Assert.IsTrue(Baskin.DoAction(B, ana.Id, Baskin.ActVent, v[1].X, v[1].Y));
            Assert.AreEqual((v[0].X, v[0].Y), (B.FxList.Single(f => f.K == "vent").X, B.FxList.Single(f => f.K == "vent").Y), "yakın uç");
        }

        [Test]
        public void Vent_FarEndOccupied_BodyDoesNot()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            Place(ana, v[0]);
            var other = BySlot(B, 0);
            Place(other, v[1]);
            Assert.IsEmpty(Baskin.ActionTargets(B, ana, Baskin.ActVent), "öbür uçta ayakta birim");
            Down(B, other);
            Assert.IsNotEmpty(Baskin.ActionTargets(B, ana, Baskin.ActVent), "gövde kapatmaz");
        }

        [Test]
        public void Vent_DoMoveDoesNotTeleport_PicksCargo()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            var n = Baskin.Dirs.Select(d => new Baskin.Pt(v[0].X + d[0], v[0].Y + d[1])).First(t => FreeAt(B, t.X, t.Y) && Baskin.CellAt(B, t.X, t.Y).Vent == 0);
            Place(ana, n);
            Assert.IsTrue(Baskin.DoMove(B, ana.Id, v[0].X, v[0].Y));
            Assert.AreEqual((v[0].X, v[0].Y), (ana.X, ana.Y), "yürüyüş menfezde durur");
            Assert.IsTrue(Baskin.CanAction(B, ana, Baskin.ActVent), "22 Aralık 2026: menfez ucuna yürüyen aynı tur geçer");
            Assert.IsTrue(Baskin.Undo(B));
            ana = Analyst(B);
            Place(ana, v[0]);
            B.CargoX = v[1].X; B.CargoY = v[1].Y;
            Assert.IsTrue(Baskin.DoAction(B, ana.Id, Baskin.ActVent, v[1].X, v[1].Y));
            Assert.AreEqual(ana.Id, B.Carrier, "menfez çıkışı yükü alır");
        }

        /// <summary>
        /// 22 Aralık 2026: menfez ucuna kendi yürüyüşüyle basan (yürüyüşünü sonuna kadar harcasa da) yeteneğini kullanmadıkça aynı tur yalnız
        /// durduğu uçtan geçer; menfez olmayan kareye yürüyen, yeteneğini kullanan ve bir kez geçen geçemez.
        /// </summary>
        [Test]
        public void Vent_AfterWalkingOntoAnEnd_SameTurnOnly()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            var n = Baskin.Dirs.Select(d => new Baskin.Pt(v[0].X + d[0], v[0].Y + d[1]))
                .First(t => FreeAt(B, t.X, t.Y) && Baskin.CellAt(B, t.X, t.Y).Vent == 0 && !Baskin.IsGateTile(B, t.X, t.Y));
            Place(ana, n);
            ana.MoveRange = 1;
            Assert.IsEmpty(Baskin.ActionTargets(B, ana, Baskin.ActVent), "uzaktan: uca varmak bütün yürüyüşü harcar");
            Assert.IsTrue(Baskin.DoMove(B, ana.Id, v[0].X, v[0].Y));
            Assert.IsFalse(Baskin.CanMove(B, ana), "yürüyüş bitti");
            Assert.IsTrue(Baskin.CanAction(B, ana, Baskin.ActVent), "uçta duran geçer");
            CollectionAssert.AreEqual(new[] { (v[1].X, v[1].Y) }, Baskin.ActionTargets(B, ana, Baskin.ActVent).Select(t => (t.X, t.Y)));
            Assert.IsTrue(Baskin.DoAction(B, ana.Id, Baskin.ActVent, v[1].X, v[1].Y));
            Assert.AreEqual((v[1].X, v[1].Y), (ana.X, ana.Y));
            Assert.IsFalse(ana.Acted, "yetenek kalır");
            Assert.AreEqual((v[0].X, v[0].Y), (B.FxList.Single(f => f.K == "vent").X, B.FxList.Single(f => f.K == "vent").Y), "durduğu uç");
            Assert.IsFalse(Baskin.CanAction(B, ana, Baskin.ActVent), "bir kez: öbür uçtan geri dönmez");
            // Yeteneğini kullanan geçemez
            Assert.IsTrue(Baskin.Undo(B));
            ana = Analyst(B);
            Assert.IsTrue(Baskin.CanAction(B, ana, Baskin.ActVent));
            ana.Acted = true;
            Assert.IsFalse(Baskin.CanAction(B, ana, Baskin.ActVent), "yetenek kullanıldı");
            // Menfez olmayan kareye yürüyen geçemez (menfez yanında olsa da)
            Assert.IsTrue(Baskin.Undo(B));
            ana = Analyst(B);
            ana.MoveRange = 2;
            var away = Baskin.Reachable(B, ana).First(t => Baskin.CellAt(B, t.X, t.Y).Vent == 0 && (t.X != n.X || t.Y != n.Y));
            Assert.IsTrue(Baskin.DoMove(B, ana.Id, away.X, away.Y));
            Assert.IsFalse(Baskin.CanAction(B, ana, Baskin.ActVent), "menfez ucunda değil");
            Assert.IsFalse(ana.VentStep);
        }

        [Test]
        public void Vent_Undo()
        {
            var B = VentRoom();
            var v = B.Room.Vents;
            var ana = Analyst(B);
            Place(ana, v[0]);
            AssertUndoRestores(B, b => Baskin.DoAction(b, ana.Id, Baskin.ActVent, v[1].X, v[1].Y), "menfez");
        }

        /// <summary>Tohum 79'un 36 saldırı odası ve Mars'ın 3 odası (olaysız, makinesiz, raporsuz ilk ziyaret).</summary>
        static IEnumerable<Baskin.BState> AttackRooms()
        {
            var wings = Wings.Concat(Plan79.Region(GameData.MarsId).Select(r => (IReadOnlyList<FacilityRoom>)new List<FacilityRoom> { r }));
            foreach (var wing in wings)
            {
                var B = Open(Params(wing, 41, 1, false), new List<RoomReport>(), B0);
                Calm(B);
                yield return B;
            }
        }

        /// <summary>Kareleri boşaltır: üstlerinde duran öbür birimler tahta dışına alınır (test kurulumu).</summary>
        static void ClearTiles(Baskin.BState B, IEnumerable<Baskin.Pt> tiles, params Baskin.Unit[] keep)
        {
            foreach (var t in tiles)
            {
                var o = Baskin.UnitAt(B, t.X, t.Y);
                if (o != null && !keep.Contains(o)) Place(o, new Baskin.Pt(-5, -5));
            }
        }

        /// <summary>
        /// Ek5-S71 (b), Ek5-A1c: üretilen her saldırı odasında (Mars dahil) Analist'in MENFEZ'i (<see cref="Baskin.ActVent"/>) bir uçta
        /// dururken öbür ucu hedef bulur ve oraya geçer (sürüm 16'nın ilk hâlinde planda menfez yoktu, MENFEZ hiç hedef bulmuyordu).
        /// </summary>
        [Test]
        public void Vent_FindsItsTarget_InEveryGeneratedAttackRoom()
        {
            int rooms = 0;
            foreach (var B in AttackRooms())
            {
                var v = B.Room.Vents;
                Assert.AreEqual(2, v.Count, B.Room.Id);
                var ana = Analyst(B);
                ClearTiles(B, v, ana);
                for (int i = 0; i < 2; i++)
                {
                    var C = B.Clone();
                    var a = C.Units.First(u => u.Id == ana.Id);
                    Place(a, v[i]);
                    CollectionAssert.AreEqual(new[] { (v[1 - i].X, v[1 - i].Y) }, Baskin.ActionTargets(C, a, Baskin.ActVent).Select(t => (t.X, t.Y)), $"{B.Room.Id} uç {i}");
                    Assert.IsTrue(Baskin.DoAction(C, a.Id, Baskin.ActVent, v[1 - i].X, v[1 - i].Y), $"{B.Room.Id} uç {i}");
                    Assert.AreEqual((v[1 - i].X, v[1 - i].Y), (a.X, a.Y), B.Room.Id);
                }
                rooms++;
            }
            Assert.AreEqual(39, rooms);
        }

        /// <summary>
        /// Ek5-S71 (b), Ek5-A1c: üretilen her saldırı odasında (Mars dahil) ORTAK'ın kepenk yarısı (<see cref="Baskin.ActJoint"/>) kepengin
        /// iki yanında duran iki uzman için kepengi hedef bulur ve aynı turda kaldırır (sürüm 16'nın ilk hâlinde planda kepenk yoktu,
        /// ORTAK yalnız büyük sandığı açıyordu).
        /// </summary>
        [Test]
        public void Joint_FindsTheShutter_InEveryGeneratedAttackRoom()
        {
            int rooms = 0;
            foreach (var B in AttackRooms())
            {
                var sh = B.Room.Shutter.Value;
                var doors = B.Room.ShutterDoors;
                var a = BySlot(B, 0); var b = BySlot(B, 1);
                ClearTiles(B, doors, a, b);
                Place(a, doors[0]); Place(b, doors[1]);
                Assert.AreEqual("wall", Baskin.CellAt(B, sh.X, sh.Y).T, B.Room.Id);
                Assert.IsTrue(Baskin.ActionTargets(B, a, Baskin.ActJoint).Any(t => t.X == sh.X && t.Y == sh.Y), B.Room.Id + ": ilk uzman");
                Assert.IsTrue(Baskin.ActionTargets(B, b, Baskin.ActJoint).Any(t => t.X == sh.X && t.Y == sh.Y), B.Room.Id + ": ikinci uzman");
                Assert.IsTrue(Baskin.DoAction(B, a.Id, Baskin.ActJoint, sh.X, sh.Y), B.Room.Id);
                Assert.IsTrue(Baskin.DoAction(B, b.Id, Baskin.ActJoint, sh.X, sh.Y), B.Room.Id);
                Assert.AreEqual("floor", Baskin.CellAt(B, sh.X, sh.Y).T, B.Room.Id + ": kepenk kalktı");
                rooms++;
            }
            Assert.AreEqual(39, rooms);
        }

        // ---------- Önizleme refaktörü ----------
        static readonly MethodInfo ApplyAbilityM = typeof(Baskin).GetMethod("ApplyAbility", BindingFlags.NonPublic | BindingFlags.Static);
        static readonly MethodInfo CheckEscapeM = typeof(Baskin).GetMethod("CheckEscape", BindingFlags.NonPublic | BindingFlags.Static);

        /// <summary>Aşama 6 öncesi <see cref="Baskin.Preview"/>'in gövdesi (Diff'e taşınmadan önceki kod, satır satır); taşıyıcı
        /// sonradan eklenen alandır ve aynı kopyadan yazılır.</summary>
        static Baskin.PreviewResult OldPreview(Baskin.BState B, int uid, int x, int y)
        {
            var C = B.Clone();
            C.FxList.Clear();
            var u = C.Units.FirstOrDefault(v => v.Id == uid);
            ApplyAbilityM.Invoke(null, new object[] { C, u, x, y, null, 0 }); // kayıt 28: yetenek parametresi (null = ilk yetenek)
            CheckEscapeM.Invoke(null, new object[] { C });
            var moves = new List<(int, Baskin.Pt, Baskin.Pt)>();
            foreach (var cu in C.Units)
            {
                var ou = B.Units.FirstOrDefault(v => v.Id == cu.Id);
                if (ou != null && (ou.X != cu.X || ou.Y != cu.Y)) moves.Add((cu.Id, new Baskin.Pt(ou.X, ou.Y), new Baskin.Pt(cu.X, cu.Y)));
            }
            return new Baskin.PreviewResult { Fx = C.FxList, Moves = moves, Collateral = C.Collateral - B.Collateral, Won = C.Phase == "won", Escape = C.Escape && !B.Escape, Intents = Baskin.Intents(C), Hazards = Baskin.Hazards(C), Carrier = C.Carrier };
        }

        /// <summary>Preview → Diff ayrımı birebir: tesis odalarında (giriş ve şartlı ara oda, ikmal ve sunucu) her uzmanın
        /// her yetenek hedefi için önizleme, eski gövdenin sonucuyla tam dökümde aynı; asıl durum değişmez.</summary>
        [Test]
        public void Preview_Unchanged()
        {
            // Tek kip: yalnız tesis odaları. Ek5-A2: her bölgeden bir kanadın tek odası (saldırı odası), şartsız ve bölgenin şartıyla
            // (sürüm 15'te giriş odası şartsız, ara oda şartlıydı); ikmal ve sunucu karışık
            var boards = new List<Baskin.BState>();
            for (int w = 0; w < Wings.Count; w += 3)
            {
                boards.Add(Open(Params(Wings[w], 41 + w, 1, false), new List<RoomReport>(), Bal(false)));
                boards.Add(Open(Params(Wings[w], 41 + w, 1, true), new List<RoomReport>(), Bal()));
            }
            boards.Add(LootTarget());
            int tested = 0;
            foreach (var B in boards)
            {
                string dump = FullDump(B);
                foreach (var u in Baskin.Alive(B, 'p').Where(v => Baskin.CanAct(B, v)))
                    foreach (var t in Baskin.Targets(B, u))
                    {
                        var now = Baskin.Preview(B, u.Id, t.X, t.Y);
                        var old = OldPreview(B, u.Id, t.X, t.Y);
                        Assert.AreEqual(DumpAny(old), DumpAny(now), $"{B.Room?.Id ?? B.Layout} {u.Type} {t.X},{t.Y}");
                        tested++;
                    }
                Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirmez");
            }
            Assert.Greater(tested, 60);
        }
    }
}
