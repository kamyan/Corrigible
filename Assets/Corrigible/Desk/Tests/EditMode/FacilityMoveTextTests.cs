using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis hamlelerinin saf metinleri ve seçenekleri (aşama 7; Docs/TESIS-BASKINLARI-TASARIMI.md §4, §11.5): kartın hamle satırları
    /// (anlamlılık, sıra, kullanılabilirlik Core'un kararı, nedenler), etkiler, önizleme verisi, telsiz kaydının satırları, tahtanın kâğıt
    /// notları, gözcü ve kapanış satırları, amaç. TR ve EN. Sahnesiz.
    /// <para>Ek 5 (Ek5-A7a): kanadın tek odası saldırı odasıdır (<see cref="FacilityMovesTestKit.AttackRoom"/>); Ek 4'ün giriş odası
    /// (menfezsiz, kepenksiz) yerine sade oda kurulur (<see cref="FacilityMovesTestKit.Plain"/>), ara odanın kepenk ve menfezi saldırı
    /// odasındadır. Kare adları öneksiz.</para>
    /// </summary>
    public class FacilityMoveTextTests
    {
        static readonly Regex TurkishLetters = new Regex("[ğüşıöçĞÜŞİÖÇ]");
        DeskLang lang;

        [SetUp] public void Remember() => lang = DeskLoc.Instance.Lang;
        [TearDown] public void Restore() => DeskLoc.Instance.SetLanguage(lang);

        static string Cell(Baskin.BState B, int x, int y) => FacilityRaidText.Cell(B.Room.Index, x, y);

        /// <summary>Altı hamlenin hepsinin anlamlı olduğu kurulum (saldırı odası): Analist taşıyıcı, yanında yatan EMP uzmanı, kepenk ve menfez.</summary>
        static Baskin.BState AllSix(out Baskin.Unit analyst)
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Park(B);
            analyst = Team(B, "ana");
            var emp = Team(B, "emp");
            var vent = B.Room.Vents[0];
            var near = FreeNeighbor(B, vent, true, B.Room.Vents[1]);
            Put(analyst, near.X, near.Y);
            var side = FreeNeighbor(B, near, true, vent, B.Room.Vents[1]);
            Put(emp, side.X, side.Y);
            MakeBody(emp);
            B.Carrier = analyst.Id;
            return B;
        }

        [Test]
        public void Names_AllKinds_TrAndEn()
        {
            var B = AllSix(out var a);
            Assert.IsTrue(B.Room.Shutter.HasValue, "saldırı odasında kepenk yok");
            CollectionAssert.AreEqual(Baskin.ActionKinds.Where(k => k != Baskin.ActDrop), FacilityMoveText.Options(B, a).Select(o => o.Kind).Distinct().ToArray(), "taşımayanda yere bırakma dışındaki altı hamle anlamlı");
            var missing = new HashSet<string>();
            void OnMissing(string s) => missing.Add(s);
            Loc.Missing += OnMissing;
            try
            {
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    foreach (var kind in Baskin.ActionKinds)
                    {
                        var texts = new List<string> { FacilityMoveText.Name(B, a, kind), FacilityMoveText.Detail(B, a, kind), FacilityMoveText.Reason(B, a, kind) };
                        texts.AddRange(FacilityMoveText.Effects(B, a, kind).Texts);
                        foreach (var t in texts)
                        {
                            Assert.IsFalse(string.IsNullOrEmpty(t), l + " " + kind);
                            if (l == DeskLang.En) Assert.IsFalse(TurkishLetters.IsMatch(t), kind + ": " + t);
                        }
                    }
                    // Seçenekler (kişi adı Türkçe olabilir: yalnız boş değil)
                    foreach (var o in FacilityMoveText.Options(B, a)) Assert.IsFalse(string.IsNullOrEmpty(o.Shown), l + " " + o.Kind);
                }
            }
            finally { Loc.Missing -= OnMissing; }
            CollectionAssert.IsEmpty(missing, "çevirisi olmayan: " + string.Join(" | ", missing));
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            Assert.AreEqual(Loc.T("Pusu"), FacilityMoveText.Name(B, a, Baskin.ActAmbush));
            Assert.AreEqual(Loc.T("Kepengi kaldır"), FacilityMoveText.Name(B, a, Baskin.ActJoint));
            Assert.AreEqual(Loc.T("adım harcamaz · tetiklenirse sonraki tur kit yok"), FacilityMoveText.Detail(B, a, Baskin.ActAmbush));
        }

        [Test]
        public void Options_OrderRelevanceAndUsable()
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            var t = Team(B, "tek"); var e = Team(B, "emp"); var a = Team(B, "ana");
            Put(t, 3, 3);
            // Sade oda: menfez ve kepenk yok; yük kimsede değil, yatan yok: yalnız pusu ve koşu
            CollectionAssert.AreEqual(new[] { Baskin.ActAmbush, Baskin.ActRush }, FacilityMoveText.Options(B, t).Select(o => o.Kind).ToArray());
            CollectionAssert.AreEqual(new[] { Baskin.ActAmbush, Baskin.ActRush }, FacilityMoveText.Options(B, a).Select(o => o.Kind).ToArray(), "menfezsiz odada menfez yok");
            // Taşıyıcıda fırlatma; yatan varken taşıma (sıra ActionKinds)
            B.Carrier = t.Id;
            Put(e, 6, 6); MakeBody(e);
            var kinds = FacilityMoveText.Options(B, t).Select(o => o.Kind).ToArray();
            CollectionAssert.AreEqual(new[] { Baskin.ActAmbush, Baskin.ActRush, Baskin.ActCarry, Baskin.ActThrow }, kinds);
            Assert.IsFalse(FacilityMoveText.Options(B, a).Any(o => o.Kind == Baskin.ActThrow), "fırlatma yalnız taşıyıcıda");
            // Saldırı odası (sade değil): kepenk (iki kişilik iş) ve menfez (kayıt 28: menfez herkese açık, yalnız Analist'e değil)
            var (_, _, B2) = AttackRoom();
            Floor(B2);
            var a2 = Team(B2, "ana"); var t2 = Team(B2, "tek");
            CollectionAssert.Contains(FacilityMoveText.Options(B2, a2).Select(o => o.Kind).ToArray(), Baskin.ActVent);
            CollectionAssert.Contains(FacilityMoveText.Options(B2, t2).Select(o => o.Kind).ToArray(), Baskin.ActVent);
            CollectionAssert.Contains(FacilityMoveText.Options(B2, t2).Select(o => o.Kind).ToArray(), Baskin.ActJoint);
            // Kullanılabilirlik (kararı Core verir): beklenenler kurulumdan elle. Sade oda, makine yok: pusu açık, koşu hedefsiz; yanında
            // yatan gövde sırtlanır; Analist düz hatta 2 kare ötede: fırlatma açık. Analist'in yanında gövde yok: tek, kullanılamaz satır
            Put(a, 3, 5); Put(e, 4, 3);
            string Row(MoveOption o) => o.Kind + ":" + o.Other + ":" + o.Usable;
            CollectionAssert.AreEqual(new[] { Baskin.ActAmbush + ":0:True", Baskin.ActRush + ":0:False", Baskin.ActCarry + ":" + e.Id + ":True", Baskin.ActThrow + ":0:True" },
                FacilityMoveText.Options(B, t).Select(Row).ToArray(), "Teknisyen");
            CollectionAssert.AreEqual(new[] { Baskin.ActAmbush + ":0:True", Baskin.ActRush + ":0:False", Baskin.ActCarry + ":0:False" },
                FacilityMoveText.Options(B, a).Select(Row).ToArray(), "Analist");
            // Yetenek kullanıldı: yeteneğin yerine olan fırlatma kapanır, pusu (bedava) kalır
            t.Acted = true;
            var spent = FacilityMoveText.Options(B, t);
            Assert.IsTrue(spent.First(o => o.Kind == Baskin.ActAmbush).Usable);
            Assert.IsFalse(spent.First(o => o.Kind == Baskin.ActThrow).Usable);
            Assert.AreEqual(Loc.T("yetenek kullanıldı"), spent.First(o => o.Kind == Baskin.ActThrow).Shown);
            t.Acted = false;
        }

        [Test]
        public void Options_CarryPerBody_BearerOnlyDrops()
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            var t = Team(B, "tek"); var e = Team(B, "emp"); var a = Team(B, "ana");
            Put(t, 3, 3); Put(e, 2, 3); Put(a, 4, 3);
            MakeBody(e); MakeBody(a);
            var lifts = FacilityMoveText.Options(B, t).Where(o => o.Kind == Baskin.ActCarry).ToList();
            CollectionAssert.AreEqual(Baskin.CarryBodies(B, t), lifts.Select(o => o.Other).ToList());
            Assert.AreEqual(2, lifts.Count);
            Assert.AreEqual(Loc.F("Taşı: {0}", FacilityMoveText.Who(e)), lifts[0].Name);
            Assert.AreEqual(Loc.F("Taşı: {0}", FacilityMoveText.Who(a)), lifts[1].Name);
            Assert.IsTrue(lifts.All(o => o.Usable));
            // Sırtlayanın tek hamlesi yere bırakma; başka eylemi yok
            Assert.IsTrue(Baskin.DoAction(B, t.Id, Baskin.ActCarry, e.X, e.Y, e.Id));
            var drop = FacilityMoveText.Options(B, t).Single();
            Assert.AreEqual(Baskin.ActDrop, drop.Kind);
            Assert.IsTrue(drop.Usable, "yetenek harcanmışken de bırakır");
            Assert.AreEqual(Loc.F("Yere bırak: {0}", FacilityMoveText.Who(e)), drop.Name);
            Assert.AreEqual(Loc.T("adım harcamaz · gövde bu karede kalır"), drop.Shown);
            Assert.AreEqual(Baskin.CarryRange(B, t), FacilityMoveText.RangeNow(B, t), "kartın Hareket sayısı taşırken yavaş");
            Assert.IsFalse(FacilityMoveText.Options(B, a).Any(o => o.Other == e.Id), "taşınan gövde başkasına seçenek değil");
        }

        [Test]
        public void Reasons_FollowCoreState()
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            var t = Team(B, "tek"); var e = Team(B, "emp"); var a = Team(B, "ana");
            Put(t, 3, 3);
            MoveOption Opt(Baskin.Unit u, string kind) => FacilityMoveText.Options(B, u).First(o => o.Kind == kind);
            // Makine yok: koşunun hedefi yok
            Assert.IsFalse(Opt(t, Baskin.ActRush).Usable);
            Assert.AreEqual(Loc.T("hatta makine yok"), Opt(t, Baskin.ActRush).Shown);
            Assert.IsTrue(Opt(t, Baskin.ActAmbush).Usable);
            Assert.AreEqual(Loc.T("adım harcamaz · tetiklenirse sonraki tur kit yok"), Opt(t, Baskin.ActAmbush).Shown);
            // Yürüdü: koşu yürüyüş ister; pusu (bedava) kalır
            t.Moved = true;
            Assert.AreEqual(Loc.T("yürüdü · yürüyüş ister"), Opt(t, Baskin.ActRush).Shown);
            Assert.IsTrue(Opt(t, Baskin.ActAmbush).Usable);
            t.Locked = true;
            Assert.AreEqual(Loc.T("kilitli"), Opt(t, Baskin.ActRush).Shown);
            t.Locked = false; t.Frozen = true;
            Assert.AreEqual(Loc.T("donmuş"), Opt(t, Baskin.ActRush).Shown);
            t.Frozen = false; t.Acted = true;
            Assert.AreEqual(Loc.T("yetenek kullanıldı"), Opt(t, Baskin.ActRush).Shown);
            t.Fired = true;
            Assert.AreEqual(Loc.T("kit pusuda kullanıldı"), Opt(t, Baskin.ActRush).Shown, "geçen makine evresinde tetiklendi");
            t.Fired = false; t.Ambush = true;
            Assert.AreEqual(Loc.T("pusu kurulu"), Opt(t, Baskin.ActAmbush).Shown);
            t.Ambush = false;
            t.Moved = t.Acted = false;
            // Gövde bitişik değil: tek, kullanılamaz taşıma satırı
            Put(e, 6, 6); MakeBody(e);
            var carry = FacilityMoveText.Options(B, t).Single(o => o.Kind == Baskin.ActCarry);
            Assert.IsFalse(carry.Usable);
            Assert.AreEqual(Loc.T("Taşı"), carry.Name);
            Assert.AreEqual(Loc.T("yanında yatan yok"), carry.Shown);
            // Taşıyan her zaman yavaşlar (25 Aralık 2026): satır taşırkenki gerçek yürüyüşü yazar
            Put(e, 2, 3);
            int walk = t.MoveRange;
            Assert.Greater(B.Moves.DragCost, 0, "taşımanın yavaşlatması");
            foreach (var (move, range) in new[] { 3, 4, 6 }.Select(m => (m, System.Math.Max(1, m - B.Moves.DragCost))))
            {
                t.MoveRange = move;
                var option = FacilityMoveText.Options(B, t).Single(o => o.Kind == Baskin.ActCarry);
                Assert.IsTrue(option.Usable, "yürüyüş " + move);
                Assert.AreEqual(Loc.F("yetenek yerine · yürüyüş {0} kareye iner", range), option.Shown);
            }
            t.MoveRange = walk;
            // Alıcı yok
            B.Carrier = t.Id;
            Assert.AreEqual(Loc.F("{0} kare içinde alıcı yok", B.Moves.ThrowRange), Opt(t, Baskin.ActThrow).Shown);
            // Menfez uzak (saldırı odası; yürüyüşü 1: yalnız menfezin üstünde durulursa)
            var (_, _, B2) = AttackRoom();
            Floor(B2); Park(B2);
            var a2 = Team(B2, "ana");
            a2.MoveRange = 1;
            var sh = B2.Room.Shutter.Value;
            var far = Enumerable.Range(0, 64).Select(i => new Baskin.Pt(i % 8, i / 8)).First(p => B2.Room.Vents.All(v => System.Math.Abs(v.X - p.X) + System.Math.Abs(v.Y - p.Y) > 2)
                && System.Math.Max(System.Math.Abs(sh.X - p.X), System.Math.Abs(sh.Y - p.Y)) > 1 && Baskin.CellAt(B2, p.X, p.Y).T == "floor" && Baskin.UnitAt(B2, p.X, p.Y) == null);
            Put(a2, far.X, far.Y);
            var vent = FacilityMoveText.Options(B2, a2).Single(o => o.Kind == Baskin.ActVent);
            Assert.IsFalse(vent.Usable);
            Assert.AreEqual(Loc.T("menfeze ulaşılamaz"), vent.Shown);
            Assert.AreEqual(Loc.T("bitişikte iş yok"), FacilityMoveText.Options(B2, a2).Single(o => o.Kind == Baskin.ActJoint).Shown);
        }

        [Test]
        public void Effects_EachKind()
        {
            var B = AllSix(out var a);
            var expect = new Dictionary<string, (string[], string[])>
            {
                [Baskin.ActAmbush] = (new[] { Loc.T("Menziline girene kitin vurur"), Loc.T("Vurursa sonraki tur kit yok") }, new[] { "bad", "plain" }),
                [Baskin.ActRush] = (new[] { Loc.F("Makineyi {0} kare iter", B.Moves.RushPush), Loc.T("çarparsa −1") }, new[] { "bad", "plain" }),
                [Baskin.ActCarry] = (new[] { Loc.T("Sırtlar, birlikte gider"), Loc.T("yalnız yürür") }, new[] { "good", "plain" }),
                [Baskin.ActDrop] = (new[] { Loc.T("Gövde yerde kalır"), Loc.T("adım harcamaz") }, new[] { "good", "plain" }),
                [Baskin.ActThrow] = (new[] { Loc.T("Yük ekip üyesine geçer"), Loc.F("düz hat {0} kare", B.Moves.ThrowRange) }, new[] { "good", "plain" }),
                [Baskin.ActJoint] = (new[] { Loc.T("Kepenk kalkar"), Loc.T("iki uzman aynı tur") }, new[] { "good", "plain" }),
                [Baskin.ActVent] = (new[] { Loc.T("Öbür uçtan çıkar"), Loc.T("yetenek kalır") }, new[] { "good", "plain" }),
            };
            foreach (var kv in expect)
            {
                var fx = FacilityMoveText.Effects(B, a, kv.Key);
                CollectionAssert.AreEqual(kv.Value.Item1, fx.Texts, kv.Key);
                CollectionAssert.AreEqual(kv.Value.Item2, fx.Tones, kv.Key);
            }
        }

        [Test]
        public void PreviewRows_EachKind()
        {
            var (sim, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            var t = Team(B, "tek"); var e = Team(B, "emp"); var a = Team(B, "ana");
            MovePreview Prev(Baskin.BState st, Baskin.Unit u, string kind, int x, int y, int other = 0)
            {
                var p = Baskin.PreviewAction(st, u.Id, kind, x, y, other);
                Assert.IsNotNull(p, kind + " önizlemesi");
                return FacilityMoveView.Preview(st, u, kind, other, x, y, p);
            }
            // Pusu: kitin menzili (Levye: dört komşu) boyanır, PUSU etiketi kişinin karesinde
            Put(t, 3, 4);
            var amb = Prev(B, t, Baskin.ActAmbush, 3, 4);
            CollectionAssert.AreEquivalent(new[] { 3 * 8 + 3, 5 * 8 + 3, 4 * 8 + 2, 4 * 8 + 4 }, amb.Area);
            Assert.IsEmpty(amb.Strokes);
            Assert.AreEqual(Loc.F("Menziline giren makineye vurur: {0}", Loc.T("Sabotaj")), amb.Rows[0].Text);
            Assert.AreEqual(Loc.T("PUSU"), amb.Labels.Single().Text);
            Assert.AreEqual((3, 4), (amb.Labels[0].X, amb.Labels[0].Y));
            // Koşu: koşucu makinenin önüne, hayaleti orada
            Put(t, 3, 1);
            var m = Machine(B, 3, 5);
            var rush = Prev(B, t, Baskin.ActRush, 3, 5);
            Assert.AreEqual(Loc.F("Koşu: {0} kare", 3), rush.Rows[0].Text);
            Assert.AreEqual(t.Id, rush.Ghosts.Single().Unit);
            Assert.AreEqual((3, 4), (rush.Ghosts[0].X, rush.Ghosts[0].Y));
            m.Dead = true;
            // Taşıma: gövdeden taşıyana kavis, gövdenin karesinde SIRTLAR; yere bırakma: taşıyanın karesinde BIRAKIR
            Put(t, 3, 3); Put(e, 2, 3); MakeBody(e);
            var lift = Prev(B, t, Baskin.ActCarry, 2, 3, e.Id);
            Assert.AreEqual(2, lift.Strokes.Single().Points.Length);
            Assert.IsTrue(lift.Strokes[0].Dashed);
            Assert.AreEqual(3 * 8 + 2, lift.Focus, "gövdenin karesi");
            Assert.AreEqual(Loc.T("SIRTLAR"), lift.Labels.Single().Text);
            Assert.AreEqual(Loc.F("{0} sırtlanır, birlikte gider", FacilityMoveText.Who(e)), lift.Rows[0].Text);
            Assert.AreEqual(Loc.F("Taşırken yalnız yürür: {0} kare", Baskin.CarryRange(B, t)), lift.Rows[1].Text);
            Assert.IsTrue(Baskin.DoAction(B, t.Id, Baskin.ActCarry, 2, 3, e.Id));
            var drop = Prev(B, t, Baskin.ActDrop, 3, 3);
            Assert.AreEqual(Loc.T("BIRAKIR"), drop.Labels.Single().Text);
            Assert.AreEqual(Loc.F("Bırakılır: {0}", Cell(B, 3, 3)), drop.Rows[0].Text);
            Assert.IsTrue(Baskin.DoAction(B, t.Id, Baskin.ActDrop, 3, 3));
            t.Acted = false;
            // Fırlatma: kavisli kesik çizgi, alıcının adı
            e.Dead = false; e.Hp = e.Max; Park(B);
            Put(t, 3, 3); Put(a, 3, 5);
            B.Carrier = t.Id;
            var thr = Prev(B, t, Baskin.ActThrow, 3, 5);
            Assert.AreEqual(.5f, thr.Strokes.Single().Arc, 1e-4);
            Assert.IsTrue(thr.Strokes[0].Dashed);
            Assert.AreEqual(Loc.F("Yükü {0} taşır", FacilityMoveText.Who(a)), thr.Rows[0].Text);
            Assert.AreEqual(Loc.T("ALICI"), thr.Labels.Single().Text);

            // Saldırı odası (sade değil): kepenk (tutar, sonra açılır) ve menfez (yürüyüş + kesik kavis)
            var (sim2, _, B2) = AttackRoom();
            Floor(B2); Park(B2);
            var t2 = Team(B2, "tek"); var e2 = Team(B2, "emp"); var a2 = Team(B2, "ana");
            var s = B2.Room.Shutter.Value;
            var n1 = FreeNeighbor(B2, s, false, B2.Room.Vents.ToArray()); Put(t2, n1.X, n1.Y);
            var n2 = FreeNeighbor(B2, s, false, B2.Room.Vents.Concat(new[] { n1 }).ToArray()); Put(e2, n2.X, n2.Y);
            var hold = FacilityMoveView.Preview(B2, t2, Baskin.ActJoint, 0, s.X, s.Y, Baskin.PreviewAction(B2, t2.Id, Baskin.ActJoint, s.X, s.Y));
            Assert.AreEqual(Loc.T("Tutar: ikinci uzman bu tur gelmeli"), hold.Rows[0].Text);
            Assert.AreEqual(Loc.T("TUTAR"), hold.Labels.Single().Text);
            Assert.AreEqual(s.Y * 8 + s.X, hold.Focus);
            Assert.IsTrue(Baskin.DoAction(B2, t2.Id, Baskin.ActJoint, s.X, s.Y));
            var open = FacilityMoveView.Preview(B2, e2, Baskin.ActJoint, 0, s.X, s.Y, Baskin.PreviewAction(B2, e2.Id, Baskin.ActJoint, s.X, s.Y));
            Assert.AreEqual(Loc.T("Kepenk kalkar; makineler de geçer"), open.Rows[0].Text);
            Assert.AreEqual(Loc.T("AÇILIR"), open.Labels.Single().Text);
            Baskin.Undo(B2);
            a2 = Team(B2, "ana");   // geri alma birim listesini yeniler
            var v0 = B2.Room.Vents[0]; var v1 = B2.Room.Vents[1];
            var near = FreeNeighbor(B2, v0, true, v1);
            Put(a2, near.X, near.Y);
            var vent = FacilityMoveView.Preview(B2, a2, Baskin.ActVent, 0, v1.X, v1.Y, Baskin.PreviewAction(B2, a2.Id, Baskin.ActVent, v1.X, v1.Y));
            Assert.AreEqual(2, vent.Strokes.Count, "yakın uca yürüyüş ve menfez kavisi");
            Assert.IsFalse(vent.Strokes[0].Dashed);
            Assert.IsTrue(vent.Strokes[1].Dashed);
            Assert.AreEqual(.6f, vent.Strokes[1].Arc, 1e-4);
            Assert.AreEqual((v1.X, v1.Y), (vent.Ghosts.Single().X, vent.Ghosts.Single().Y));
            Assert.AreEqual(Loc.F("Öbür uçtan çıkar: {0}", Cell(B2, v1.X, v1.Y)), vent.Rows[0].Text);
            Assert.AreEqual(Loc.T("Yetenek kullanılabilir kalır"), vent.Rows[1].Text);
        }

        /// <summary>Hamleler telsiz kaydında Core'un satırıyla durur (Ek5-E11: telsiz fişi kalktı).</summary>
        [Test]
        public void Records_PlayerMoves()
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            // Kayıt 28: telsiz satırı kişinin adını yazar (rolün adını değil)
            string Name(string type) => Team(B, type).PersonName; string Last() => B.Log.Last().Text;
            var t = Team(B, "tek"); var a = Team(B, "ana");
            Put(t, 3, 4);
            Assert.IsTrue(Baskin.DoAction(B, t.Id, Baskin.ActAmbush, 3, 4));
            Assert.AreEqual(Loc.F("{0} pusu kurdu.", Name("tek")), Last());
            Baskin.Undo(B);
            t = Team(B, "tek"); a = Team(B, "ana");   // geri alma birim listesini yeniler
            Put(a, 3, 6); B.Carrier = t.Id;
            Assert.IsTrue(Baskin.DoAction(B, t.Id, Baskin.ActThrow, 3, 6));
            Assert.AreEqual(Loc.F("{0} yükü fırlattı; yükü artık {1} taşıyor.", Name("tek"), Name("ana")), Last());
            // Yürürken yerdeki yükün alımı
            Baskin.Undo(B);
            t = Team(B, "tek"); B.Carrier = 0; B.CargoX = 3; B.CargoY = 3;
            Assert.IsTrue(Baskin.DoMove(B, t.Id, 3, 3));
            Assert.AreEqual(t.Id, B.Carrier);
            Assert.AreEqual(Loc.F("{0} yükü yerden aldı.", Name("tek")), Last());
        }

        [Test]
        public void BoardNotes_HoldCargo()
        {
            var (_, _, B2) = AttackRoom();
            var s = B2.Room.Shutter.Value;
            int sk = s.Y * 8 + s.X;
            Assert.IsTrue(FacilityRaidText.BoardNotes(B2).Contains((sk, Loc.T("KEPENK"))));
            B2.HoldId = Team(B2, "tek").Id; B2.HoldX = s.X; B2.HoldY = s.Y;
            var notes = FacilityRaidText.BoardNotes(B2);
            Assert.IsTrue(notes.Contains((sk, Loc.T("TUTULUYOR"))));
            Assert.IsFalse(notes.Contains((sk, Loc.T("KEPENK"))));
            B2.CargoX = 1; B2.CargoY = 2;
            Assert.IsTrue(FacilityRaidText.BoardNotes(B2).Contains((2 * 8 + 1, Loc.T("YÜK"))));
        }

        [Test]
        public void Spotter_Closed_NewLines_OldLinesUnchanged()
        {
            var (_, _, B3) = AttackRoom();
            var e = Team(B3, "emp");
            MakeBody(e);
            CollectionAssert.Contains(FacilityRaidText.Spotter(B3).Select(l => l.Text).ToList(), Loc.F("Gözcü · yerde: {0} · {1}", FacilityMoveText.Who(e), Cell(B3, e.X, e.Y)));

            // Kapanış: bugünkü satırlar ve sırası aynı; yeniler sonra. Ek 5 (Ek5-A7a): tek oda (saldırı odası, dizin 3): ayraçta pafta
            // yok, kare adı öneksiz; iki kişi de bu odada düştü (Ek 4'te Analist önceki odada düşmüştü)
            var p = new RaidParams();
            var r = FacilityDeskKit.Rep(FacilityMaps.AttackIndex);
            r.Turns = 4;
            r.Team[1].State = "d"; r.Team[1].Fell = FacilityMaps.AttackIndex; r.Team[1].X = 2; r.Team[1].Y = 5;
            r.Team[2].State = "d"; r.Team[2].Fell = FacilityMaps.AttackIndex; r.Team[2].X = 0; r.Team[2].Y = 7; r.Team[2].Body = 2;
            r.Opened.Add(3 * 8 + 4);
            var lines = FacilityRaidText.Closed(p, r).Select(l => l.Text).ToList();
            Assert.AreEqual("— Oda kapandı · 4 tur —", lines[0]);
            Assert.AreEqual(Baskin.UnitTypes["emp"].Name + " düştü · C3", lines[1]);
            Assert.AreEqual(Baskin.UnitTypes["ana"].Name + " düştü · A1", lines[2]);
            Assert.AreEqual(Loc.F("{0} tesisten çıkarıldı", Baskin.UnitTypes["ana"].Name), lines[3]);
            Assert.AreEqual(Loc.F("Kepenk kalktı · {0}", FacilityRaidText.Cell(FacilityMaps.AttackIndex, 4, 3)), lines[4]);
            Assert.AreEqual(5, lines.Count);
            // Önceki raporda zaten düşen/çıkarılan yeniden yazılmaz
            Assert.AreEqual(2, FacilityRaidText.Closed(p, r, r).Count);
        }

        [Test]
        public void Goal_CargoOnFloor()
        {
            // Ek 5 (Ek5-A7a): saldırı odasında kaçıştan önce amaç satırı yok (geçit yok; hedef çipi söyler)
            var (_, _, B) = AttackRoom();
            Assert.IsNull(FacilityRaidText.Goal(B));
            B.CargoX = 2; B.CargoY = 3;
            Assert.AreEqual(Loc.F("Amaç: yükü yerden al ({0})", Cell(B, 2, 3)), FacilityRaidText.Goal(B));
            // Tesisin girişinde de (bugün orada amaç satırı yok)
            B.Escape = true;
            Assert.IsTrue(Baskin.IsFinalExit(B));
            Assert.AreEqual(Loc.F("Amaç: yükü yerden al ({0})", Cell(B, 2, 3)), FacilityRaidText.Goal(B));
            B.CargoX = B.CargoY = -1;
            Assert.IsNull(FacilityRaidText.Goal(B));
        }
    }
}
