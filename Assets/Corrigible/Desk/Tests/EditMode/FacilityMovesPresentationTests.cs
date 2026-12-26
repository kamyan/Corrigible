using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis hamleleri veri kaynağında, sahnesiz (aşama 7; belge §4, §11.5): E ile hamle kipi (döngü, kapatan komutlar), kart satırları
    /// ve E fişi, tahtaya tık yolu (UseAction), Core durumu, telsiz kaydının satırı, geri alma; iki kişilik iş, menfez, yerdeki yük,
    /// gövdeler ve uyarılar. Tahta ve HUD yok, oyun oynamıyor: hamleler eşzamanlı.
    /// <para>Ek 5 (Ek5-A7a): emrin tek odası saldırı odası (menfezli, kepenkli); GEÇ ve sıradaki pafta yok
    /// (Ek5-S7 c: kaçışta tesisin girişine basan çıkar). Ek 4'ün sade giriş odasının karelerini kullanan testler <see cref="Sade"/> ile
    /// başlar; kareler öneksiz (Ek5-S54).</para>
    /// </summary>
    public class FacilityMovesPresentationTests
    {
        GameObject root;
        LiveRaidDataSource source;
        Simulation sim;

        [SetUp]
        public void Open()
        {
            root = new GameObject("Tesis hamleleri sunumu");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            source.OpenFacilityForValidation(sim);
            Settle();
        }

        [TearDown] public void Close() => Object.DestroyImmediate(root);

        Baskin.BState B => source.State;
        Baskin.Unit T => Team(B, "tek");
        Baskin.Unit E => Team(B, "emp");
        Baskin.Unit A => Team(B, "ana");

        /// <summary>Makineler kalkar, tahta düz zemin, ekip köşede (kurulum).</summary>
        void Settle() { FacilityDeskKit.Calm(B); Floor(B); Park(B); }

        /// <summary>Ek5-A7a: sade tahta (Ek 4'ün giriş odası gibi): menfez ve kepenk kalkar, hedefler üst satırın sağ köşesine
        /// (<see cref="FacilityMovesTestKit.Plain"/>), ekip yeniden köşeye. Sıradaki pafta (NextRoom, GEÇ) kalktı.</summary>
        void Sade() { Plain(B); Park(B); }

        static string Cell(int x, int y) => FacilityRaidText.Cell(FacilityMaps.AttackIndex, x, y);

        void Select(Baskin.Unit u) { source.Select(Letter(u)); Assert.AreEqual(Letter(u), source.Selected, "seçilemedi: " + u.Type); }

        /// <summary>Hamlenin kart satırı dizini (ActionRows, ChooseAction ve ActionKey sırası). Kayıt 28: şarta bağlı satırlar yalnız
        /// kullanılabilir ya da kuruluyken görünür; dizin seçeneklerin değil görünen satırların sırası.</summary>
        int Index(string kind, int other = 0)
        {
            var shown = FacilityMoveText.Options(B, B.Units.First(u => Letter(u) == source.Selected))
                .Where(o => o.Usable || o.Kind == source.ActionKind && o.Other == source.ActionOther).ToList();
            var i = shown.FindIndex(o => o.Kind == kind && (other == 0 || o.Other == other));
            Assert.GreaterOrEqual(i, 0, "kartta satır yok: " + kind);
            return i;
        }

        void Choose(string kind, int other = 0)
        {
            source.ChooseAction(Index(kind, other));
            Assert.AreEqual(kind, source.ActionKind);
        }

        /// <summary>E döngüsüyle hamleyi kurar (kart satırına tık taşımayı ve bırakmayı hemen uygular; 25 Aralık 2026).</summary>
        void Cycle(string kind, int other = 0)
        {
            for (int i = 0; i < 12 && !(source.ActionArmed && source.ActionKind == kind && (other == 0 || source.ActionOther == other)); i++) source.ArmAction();
            Assert.AreEqual(kind, source.ActionKind);
        }

        void ClickRow(string kind, int other = 0) => source.ChooseAction(Index(kind, other));

        string LastLog => source.Current.Log.Last().Text;

        /// <summary>Hareket emrinde fare yürüyüş karesindeyken görünüm modeli seçili birimin yolunu taşır (Core'un MovePath'i; duvarın
        /// çevresinden dolanır); ulaşılamaz karede, yetenek kurulunca ve fare çekilince boş (geliştirici, 2026-11-24).</summary>
        [Test]
        public void Hover_WalkTile_PublishesThePath_AroundWalls()
        {
            Put(T, 1, 3); Put(E, 6, 6); Put(A, 6, 7);
            B.Cells[3, 2].T = "wall"; B.Cells[2, 2].T = "wall";   // kurulum: T'nin doğusunda iki karelik duvar
            Select(T);
            source.Hover(new Vector2Int(3, 3));
            var expected = Baskin.MovePath(B, T, 3, 3);
            Assert.IsNotNull(expected, "duvarın arkası ulaşılabilir");
            CollectionAssert.AreEqual(expected.Select(p => new Vector2Int(p.X, p.Y)).ToArray(), source.Current.MovePath);
            Assert.Greater(source.Current.MovePath.Length, 3, "düz değil: duvarı dolanır");
            foreach (var p in source.Current.MovePath) Assert.AreNotEqual("wall", B.Cells[p.y, p.x].T);

            source.Hover(new Vector2Int(7, 0));
            if (!source.Current.Moves.Contains(new Vector2Int(7, 0))) CollectionAssert.IsEmpty(source.Current.MovePath, "ulaşılamaz kare");
            source.Hover(new Vector2Int(1, 4));
            Assert.AreEqual(2, source.Current.MovePath.Length, "komşu kare: iki noktalı yol");
            source.Arm();
            CollectionAssert.IsEmpty(source.Current.MovePath, "yetenek kuruluyken yol yok");
            source.Arm();
            source.ClearHover();
            CollectionAssert.IsEmpty(source.Current.MovePath, "fare çekilince yol yok");
        }

        /// <summary>
        /// Kayıt 28: kitsiz kişide (yetenek satırı yok, bitişikte kasa yok) Q yalnız hamle kipini kapatır ve ekran tazelenir. Önceden kip kapanıp
        /// yayımlanmadan dönüyordu: kart ve tahta kurulu hamleyi göstermeyi sürdürüyor, hedef kareye tık kişiyi yürütüyordu.
        /// </summary>
        [Test]
        public void Q_KitlessPerson_ClosesMode_AndRepublishes()
        {
            Put(T, 3, 3); Put(E, 6, 6); Put(A, 6, 7);
            T.Abilities = new List<string>();
            Assert.IsFalse(Baskin.IsLoot(B) && Baskin.CrateNear(B, T), "kurulum: bitişikte kasa yok");
            Select(T);
            source.ArmAction();
            Assert.IsTrue(source.Current.ActionArmed, "hamle kipi kurulu");
            source.Arm();
            Assert.IsNull(source.ActionKind, "Q kipi kapatır");
            Assert.IsFalse(source.Current.ActionArmed, "kart kipin kapandığını gösterir");
            Assert.IsFalse(source.Current.AbilityArmed, "kurulacak yetenek yok");
            source.Arm();
            Assert.IsFalse(source.Current.AbilityArmed, "kipsiz Q da bir şey kurmaz");
        }

        [Test]
        public void E_CyclesUsable_ThenCloses_QEscSelectUndoClose()
        {
            Sade();
            Put(T, 3, 3); Put(E, 2, 3); MakeBody(E); Put(A, 3, 5);
            B.Carrier = T.Id;
            Select(T);
            // Kullanılabilir: pusu, taşıma (EMP), fırlatma (Analist hatta); koşu (makine yok) atlanır
            Assert.IsFalse(source.Current.ActionArmed);
            Assert.AreEqual(0, source.Current.ActionKey, "kip kapalıyken E fişi ilk kullanılabilir satırda");
            source.ArmAction();
            Assert.AreEqual(Baskin.ActAmbush, source.ActionKind);
            Assert.IsTrue(source.Current.ActionArmed);
            Assert.IsTrue(source.Current.ActionRows[source.Current.ActionKey].Armed);
            Assert.AreEqual(0, source.Current.Moves.Length, "kipte yürüyüş boyası yok");
            CollectionAssert.AreEquivalent(Baskin.ActionTargets(B, T, Baskin.ActAmbush).Select(p => new Vector2Int(p.X, p.Y)).ToArray(), source.Current.AbilityTargets);
            source.ArmAction();
            Assert.AreEqual(Baskin.ActCarry, source.ActionKind);
            Assert.AreEqual(E.Id, source.ActionOther);
            Assert.AreEqual(Index(Baskin.ActCarry, E.Id), source.Current.ActionKey);
            source.ArmAction();
            Assert.AreEqual(Baskin.ActThrow, source.ActionKind);
            source.ArmAction();
            Assert.IsFalse(source.Current.ActionArmed, "sonuncudan sonra kapanır");
            Assert.IsNull(source.ActionKind);

            // Q hamle kipini kapatır ve yeteneği kurar; E yeteneği kapatır
            source.ArmAction();
            source.Arm();
            Assert.IsFalse(source.Current.ActionArmed);
            Assert.IsTrue(source.Current.AbilityArmed);
            source.ArmAction();
            Assert.IsTrue(source.Current.ActionArmed);
            Assert.IsFalse(source.Current.AbilityArmed);
            // Esc
            source.Cancel();
            Assert.IsFalse(source.Current.ActionArmed);
            Assert.AreEqual(Letter(T), source.Selected, "Esc önce yalnız kipi kapatır");
            // Başka seçim
            source.ArmAction();
            Select(A);
            Assert.IsFalse(source.Current.ActionArmed);
            // Z (geri alınacak hamle varken)
            source.Move(new Vector2Int(4, 5));
            Select(T);
            source.ArmAction();
            Assert.IsTrue(source.Current.ActionArmed);
            source.Undo();
            Assert.IsFalse(source.Current.ActionArmed);
            // Kart satırına tık: kurar; aynı satıra yeniden tık kapatır. Kayıt 28: kullanılamayan koşu kartta satır değil (şarta bağlı
            // satır yalnız şart sağlanınca); satırların dışındaki dizin bir şey yapmaz
            Assert.IsFalse(FacilityMoveText.Options(B, T).First(o => o.Kind == Baskin.ActRush).Usable, "koşu kullanılamaz");
            Assert.IsFalse(source.Current.ActionRows.Any(r => r.Text == Loc.T("Koşu darbesi")), "koşu satırı kartta yok");
            source.ChooseAction(source.Current.ActionRows.Length);
            Assert.IsFalse(source.Current.ActionArmed, "satır dışı tık bir şey yapmaz");
            int thr = Index(Baskin.ActThrow);
            source.ChooseAction(thr);
            Assert.AreEqual(Baskin.ActThrow, source.ActionKind);
            Assert.AreEqual(thr, source.Current.ActionKey);
            source.ChooseAction(thr);
            Assert.IsFalse(source.Current.ActionArmed);
        }

        [Test]
        public void Ambush_Source_LineLogUndo()
        {
            Sade();
            Put(T, 3, 4);
            Select(T);
            source.ArmAction();
            Assert.AreEqual(Baskin.ActAmbush, source.ActionKind);
            CollectionAssert.AreEqual(new[] { Loc.T("Menziline girene kitin vurur"), Loc.T("Vurursa sonraki tur kit yok") }, source.Current.Effects);
            var card = Card(source, new Vector2Int(3, 4));
            Assert.AreEqual(Loc.F("Menziline giren makineye vurur: {0}", Loc.T("Sabotaj")), card.Rows[0].Text);
            source.UseAction(new Vector2Int(3, 4));
            Assert.IsTrue(T.Ambush);
            Assert.IsFalse(source.Current.ActionArmed);
            Assert.AreEqual(Loc.F("{0} pusu kurdu.", T.PersonName), LastLog);   // kayıt 28: telsiz satırı kişinin adıyla
            // Menzilin karesinin hover satırı; uzaktaki karede yok
            string near = Loc.F("Pusu · {0}: makine evresinde buraya gelene kiti vurur", FacilityMoveText.Who(T));
            Assert.IsTrue(Card(source, new Vector2Int(3, 3)).Rows.Any(r => r.Text == near));
            Assert.IsFalse(Card(source, new Vector2Int(3, 1)).Rows.Any(r => r.Text == near));
            Assert.IsTrue(source.Current.Team.First(t => t.Letter == Letter(T)).Ability, "pusu hak harcamaz");
            // Tahtasız işaretler (MarksFor): menzil boyası, kişinin karesinde PUSU notu
            var marks = source.MarksFor(source.Current);
            Assert.AreEqual(T.Id, marks.Selected);
            CollectionAssert.AreEquivalent(new[] { 3 * 8 + 3, 5 * 8 + 3, 4 * 8 + 2, 4 * 8 + 4 }, marks.Ambush);
            CollectionAssert.AreEquivalent(FacilityRaidText.BoardNotes(B).Append((4 * 8 + 3, Loc.T("PUSU"))), marks.Notes);
            source.Undo();
            Assert.IsFalse(T.Ambush);
            // Kart satırına tıklamak hemen kurar
            Select(T);
            source.ChooseAction(Index(Baskin.ActAmbush));
            Assert.IsTrue(T.Ambush);
            Assert.IsFalse(source.Current.ActionArmed);
        }

        /// <summary>Yürüyüşten önce itilen makinenin parçası itmenin bittiği karede durur (son yerine uçmaz); çarpan yerinde kalır.</summary>
        [Test]
        public void PushEnd_IsOneTileOn_UnlessItStruck()
        {
            Sade();
            var push = new Baskin.Fx { K = "push", X = 3, Y = 3, Dx = 1, Dy = 0, Unit = 9 };
            Assert.AreEqual((4, 3), RaidBoard3D.PushEnd(B, push, null));
            Assert.AreEqual((4, 3), RaidBoard3D.PushEnd(B, push, new Baskin.Fx { K = "dmg", X = 4, Y = 3, Unit = 9 }), "yeni karesindeki kablo");
            Assert.AreEqual((4, 3), RaidBoard3D.PushEnd(B, push, new Baskin.Fx { K = "dmg", X = 3, Y = 3, Unit = 8 }), "başkasının hasarı");
            Assert.AreEqual((3, 3), RaidBoard3D.PushEnd(B, push, new Baskin.Fx { K = "dmg", X = 3, Y = 3, Unit = 9 }), "birine çarptı");
            Baskin.CellAt(B, 4, 3).T = "wall";
            Assert.AreEqual((3, 3), RaidBoard3D.PushEnd(B, push, null), "duvar");
        }

        /// <summary>Önizleme vuracak kitlerin hepsini yazar; ateşlenemeyecek pusunun (arkadaşını taşıyan) işareti yoktur, bırakınca geri gelir.</summary>
        [Test]
        public void Ambush_NamesEveryKit_NoMarkWhileCarrying()
        {
            Sade();
            Put(T, 3, 4); Put(E, 2, 4); MakeBody(E);
            string type = T.Type; var kits = T.Abilities;
            T.Type = Baskin.FieldType; T.Abilities = new System.Collections.Generic.List<string> { "sabotaj", "duman", "emp" };
            Assert.AreEqual(Loc.F("Menziline giren makineye vurur: {0}", Loc.T("Sabotaj") + " / " + Loc.T("EMP atışı")),
                FacilityMoveView.Preview(B, T, Baskin.ActAmbush, 0, 3, 4, Baskin.PreviewAction(B, T.Id, Baskin.ActAmbush, 3, 4)).Rows[0].Text);
            T.Type = type; T.Abilities = kits;
            Select(T);
            source.ChooseAction(Index(Baskin.ActAmbush));
            bool Noted() => source.MarksFor(source.Current).Notes.Any(n => n.Item2 == Loc.T("PUSU"));
            Assert.IsTrue(Noted());
            T.Carry = E.Id;
            Assert.IsFalse(Noted());
            CollectionAssert.IsEmpty(source.MarksFor(source.Current).Ambush);
            T.Carry = 0;
            Assert.IsTrue(Noted());
        }

        [Test]
        public void Rush_Source_PushAndCollision()
        {
            Sade();
            Put(T, 3, 1);
            var m = Machine(B, 3, 5);
            Select(T);
            Choose(Baskin.ActRush);
            CollectionAssert.Contains(source.Current.AbilityTargets, new Vector2Int(3, 5));
            var card = Card(source, new Vector2Int(3, 5));
            Assert.AreEqual(Loc.F("Koşu: {0} kare", 3), card.Rows[0].Text);
            source.UseAction(new Vector2Int(3, 5));
            Assert.AreEqual((3, 4), (T.X, T.Y));
            Assert.Greater(m.Y, 5, "makine itildi");
            Assert.IsTrue(T.Moved && T.Acted);
            Assert.IsTrue(source.Current.Log.Any(l => l.Text == Loc.F("{0} koşu darbesi indirdi.", T.PersonName)), "kayıt 28: kişinin adıyla");
        }

        [Test]
        public void Carry_Source_SameTile_WalksDropsAndGateCarries()
        {
            Sade();
            Put(T, 3, 3); Put(E, 2, 3); MakeBody(E);
            Select(T);
            Assert.AreEqual(Loc.F("YERDE · {0}", Cell(2, 3)), source.Current.Team.First(t => t.Letter == Letter(E)).DownText);
            Cycle(Baskin.ActCarry, E.Id);
            CollectionAssert.AreEqual(new[] { Loc.T("Sırtlar, birlikte gider"), Loc.T("yalnız yürür") }, source.Current.Effects);
            source.UseAction(new Vector2Int(2, 3));
            Assert.AreEqual((3, 3), (T.X, T.Y), "taşıyan yerinde");
            Assert.AreEqual((3, 3), (E.X, E.Y), "gövde taşıyanın karesinde");
            Assert.AreEqual(E.Id, T.Carry);
            Assert.AreEqual(Loc.F("SIRTTA · {0}", FacilityMoveText.Who(T)), source.Current.Team.First(t => t.Letter == Letter(E)).DownText);
            Select(T);
            CollectionAssert.AreEqual(new[] { Loc.F("Yere bırak: {0}", FacilityMoveText.Who(E)) }, source.Current.ActionRows.Select(r => r.Text).ToArray(), "taşıyanın tek hamlesi");
            Assert.IsNotEmpty(source.Current.Moves, "aynı tur yürüyebilir");
            Assert.IsTrue(source.Current.Moves.All(m => System.Math.Abs(m.x - 3) + System.Math.Abs(m.y - 3) <= Baskin.CarryRange(B, T)), "yavaş yürür");
            Assert.IsTrue(T.Acted); Assert.IsFalse(source.MarksFor(source.Current).Spent.Contains(T.Id), "yürüyebilen taşıyan bitmiş görünmez");
            source.Move(new Vector2Int(4, 3));
            Assert.AreEqual((4, 3), (T.X, T.Y));
            Assert.AreEqual((4, 3), (E.X, E.Y), "gövde onunla gider");
            source.Undo();
            Assert.AreEqual((3, 3), (E.X, E.Y));
            Select(T);
            ClickRow(Baskin.ActDrop);
            Assert.AreEqual(0, T.Carry, "yere bırakıldı");
            Assert.AreEqual((3, 3), (E.X, E.Y), "gövde bırakılan karede");
            Assert.IsFalse(T.Moved, "bırakmak yürüyüş harcamaz");
            Assert.AreEqual(Loc.F("YERDE · {0}", Cell(3, 3)), source.Current.Team.First(t => t.Letter == Letter(E)).DownText);
            Assert.IsNotEmpty(source.Current.Moves, "bırakan aynı tur yürür");
            T.Acted = false;

            // Ek 5: kaçıştan önce kapı yok; kaçışta tesisin girişine taşıma. 22 Aralık 2026: ikisi kapıda durur, kartın Çık satırı (gövdeyle)
            // ikisini çıkarır (gövde Out), ekip kartı ÇIKARILDI (Ek 4'ün GÖVDE KAPIDA'sı ve sıradaki paftada yatan gövde kalktı)
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "kaçıştan önce kapı yok");
            FacilityDeskKit.StartEscape(B);
            var g = Baskin.GateTiles(B)[0];
            int dir = g.X >= 4 ? -1 : 1;
            Put(T, g.X + dir, g.Y); Put(E, g.X + 2 * dir, g.Y);
            FacilityMovesTestKit.Republish(source);
            Select(T);
            ClickRow(Baskin.ActCarry, E.Id);
            Assert.AreEqual(E.Id, T.Carry, "satıra tık hemen sırtlar");
            source.Move(new Vector2Int(g.X, g.Y));
            Assert.IsFalse(T.Out || E.Out, "ikisi kapıda durur");
            Assert.AreEqual((g.X, g.Y), (E.X, E.Y), "gövde taşıyanın karesinde");
            Assert.AreEqual(Loc.T("Çık"), source.Current.ExitRow?.Text, "kartta Çık satırı");
            Assert.AreEqual(Loc.T(B.Carrier == T.Id ? "yükle" : "gövdeyle"), source.Current.ExitRow.Value, "yük önce söylenir");
            source.EnterGate();
            Assert.IsTrue(T.Out && E.Out, "ikisi de tesisten çıktı");
            Assert.AreEqual(Loc.T("ÇIKARILDI"), source.Current.Team.First(t => t.Letter == Letter(E)).DownText);
            Assert.AreEqual('\0', source.Selected, "çıkan seçimden çıkar");
            Assert.AreEqual("player", B.Phase, "Analist tahtada: baskın sürer");
        }

        /// <summary>
        /// 22 Aralık 2026: kaçışta kapıya yürüyen kişi çıkmaz, kapıda durur; kartın en üstünde Çık satırı çıkar. Kapıda çıkmayan varken EMRİ İLET
        /// onay ister (durum satırı ve onay satırı kapıyı söyler); Çık kişiyi tesisten çıkarır, baskın sürer. Kapıda değilken satır yok.
        /// </summary>
        [Test]
        public void Exit_WalkToDoor_RowOnTheCard_EndTurnAsks()
        {
            FacilityDeskKit.StartEscape(B);
            // Boş bir kapı karesi ve onun kapı olmayan boş komşusu
            var spot = Baskin.GateTiles(B).Where(t => Baskin.UnitAt(B, t.X, t.Y) == null || Baskin.UnitAt(B, t.X, t.Y) == T)
                .SelectMany(t => Baskin.Dirs.Select(d => (G: t, N: new Baskin.Pt(t.X + d[0], t.Y + d[1]))))
                .First(p => p.N.X >= 0 && p.N.Y >= 0 && p.N.X < Baskin.N && p.N.Y < Baskin.N && Baskin.CellAt(B, p.N.X, p.N.Y).T == "floor"
                    && Baskin.CellAt(B, p.N.X, p.N.Y).O == null && !Baskin.IsGateTile(B, p.N.X, p.N.Y)
                    && (Baskin.UnitAt(B, p.N.X, p.N.Y) == null || Baskin.UnitAt(B, p.N.X, p.N.Y) == T));
            var g = spot.G;
            Put(T, spot.N.X, spot.N.Y);
            FacilityMovesTestKit.Republish(source);
            Select(T);
            Assert.IsNull(source.Current.ExitRow, "kapıda değil");
            source.Move(new Vector2Int(g.X, g.Y));
            Assert.AreEqual((g.X, g.Y), (T.X, T.Y));
            Assert.IsFalse(T.Out, "kapıya basan çıkmaz");
            var row = source.Current.ExitRow;
            Assert.IsNotNull(row, "kartta Çık satırı");
            Assert.AreEqual(Loc.T("Çık"), row.Text);
            Assert.IsFalse(row.Used);
            source.EndTurn();
            Assert.IsTrue(source.Current.EndConfirm, "kapıda çıkmayan sorulur");
            Assert.AreEqual(Loc.T("Kapıda çıkmayan kişi var. Emri yine de ilet ya da vazgeç."), source.Current.Status);
            Assert.IsTrue(source.Current.Unused.Single(x => x.Letter == Letter(T)).Gate);
            StringAssert.StartsWith(Loc.F("{0} · kapıda, çıkmadı", T.PersonName), RaidConfirmText.End(source.Current).First(l => l.Text.StartsWith(T.PersonName)).Text);
            source.Cancel();
            Assert.AreEqual("player", B.Phase);
            Select(T);
            source.EnterGate();
            Assert.IsTrue(T.Out, "Çık tesisten çıkarır");
            Assert.AreEqual("player", B.Phase, "ötekiler tahtada: baskın sürer");
        }

        [Test]
        public void Throw_Source_CarrierAndExitRow()
        {
            Put(T, 3, 3); Put(A, 3, 5);
            B.Carrier = T.Id;
            Select(T);
            Choose(Baskin.ActThrow);
            Assert.AreEqual(Loc.F("Yükü {0} taşır", FacilityMoveText.Who(A)), Card(source, new Vector2Int(3, 5)).Rows[0].Text);
            source.UseAction(new Vector2Int(3, 5));
            Assert.AreEqual(A.Id, B.Carrier);
            Assert.AreEqual(Loc.F("{0} yükü fırlattı; yükü artık {1} taşıyor.", T.PersonName, A.PersonName), LastLog);   // kayıt 28: kişilerin adıyla
            // Tesisin girişinde (kaçış) çıkış karesinin satırı malzemeyi taşıyanı adlandırır
            B.Escape = true;
            Assert.IsTrue(Baskin.IsFinalExit(B));
            var exit = B.Exits[0];
            var row = Card(source, new Vector2Int(exit.X, exit.Y)).Rows.First(r => r.Good && r.Icon == "ic_eye_s");
            Assert.AreEqual(Loc.F("Buradan çıkan uzman tahliye edilir; malzeme {0} ile çıkar", FacilityMoveText.Who(A)), row.Text);
        }

        [Test]
        public void Joint_Shutter_HoldThenOpen()
        {
            // Ek 5: kepenk saldırı odasında (GEÇ yok)
            var s = B.Room.Shutter.Value;
            var n1 = FreeNeighbor(B, s, false, B.Room.Vents.ToArray()); Put(T, n1.X, n1.Y);
            var n2 = FreeNeighbor(B, s, false, B.Room.Vents.Concat(new[] { n1 }).ToArray()); Put(E, n2.X, n2.Y);
            var wall = Card(source, new Vector2Int(s.X, s.Y));
            Assert.AreEqual(Loc.T("Ağır kepenk"), wall.Title);
            Assert.IsTrue(wall.Rows.Any(r => r.Text == Loc.T("İki kişi aynı tur bitişikten kaldırır")));
            Assert.IsFalse(wall.Rows.Any(r => r.Text == Loc.T("Madenci dinamitle yıkabilir") || r.Text == Loc.T("Geçilmez; atışı durdurur")), "dinamit kepengi hedef almaz");
            Select(T);
            Choose(Baskin.ActJoint);
            Assert.AreEqual(Loc.T("Kepengi kaldır"), source.Current.ActionRows[Index(Baskin.ActJoint)].Text);
            source.UseAction(new Vector2Int(s.X, s.Y));
            Assert.AreEqual(T.Id, B.HoldId);
            Assert.IsTrue(FacilityRaidText.BoardNotes(B).Contains((s.Y * 8 + s.X, Loc.T("TUTULUYOR"))));
            Assert.AreEqual(Loc.F("{0} kepengi tutuyor: ikinci uzman bu tur gelmeli.", T.PersonName), LastLog);   // kayıt 28: kişinin adıyla
            Assert.IsTrue(Card(source, new Vector2Int(s.X, s.Y)).Rows.Any(r => r.Text == Loc.F("Tutuluyor: {0} · ikinci uzman bu tur", FacilityMoveText.Who(T))));
            Select(E);
            Assert.AreEqual(Loc.F("yetenek yerine · {0} tutuyor", FacilityMoveText.Who(T)), source.Current.ActionRows[Index(Baskin.ActJoint)].Detail);
            Choose(Baskin.ActJoint);
            Assert.AreEqual(Loc.T("Kepenk kalkar; makineler de geçer"), Card(source, new Vector2Int(s.X, s.Y)).Rows[0].Text);
            source.UseAction(new Vector2Int(s.X, s.Y));
            Assert.AreEqual("floor", Baskin.CellAt(B, s.X, s.Y).T);
            Assert.AreEqual(Loc.T("Kepenk kalktı."), LastLog);
            var up = Card(source, new Vector2Int(s.X, s.Y));
            Assert.AreEqual(Loc.T("Kalkık kepenk"), up.Title);
            Assert.IsTrue(up.Rows.Any(r => r.Text == Loc.T("Açık kalır; makineler de geçer")));
        }

        [Test]
        public void Vent_Analyst_AbilityStays()
        {
            // Ek 5: menfezler saldırı odasında (GEÇ yok)
            var v0 = B.Room.Vents[0]; var v1 = B.Room.Vents[1];
            var near = FreeNeighbor(B, v0, true, v1);
            Put(A, near.X, near.Y);
            Select(A);
            Choose(Baskin.ActVent);
            CollectionAssert.Contains(source.Current.AbilityTargets, new Vector2Int(v1.X, v1.Y));
            source.UseAction(new Vector2Int(v1.X, v1.Y));
            Assert.AreEqual((v1.X, v1.Y), (A.X, A.Y));
            Assert.IsTrue(A.Moved);
            Assert.IsFalse(A.Acted);
            Assert.AreEqual(Loc.F("{0} menfezden geçti.", A.PersonName), LastLog);   // kayıt 28: kişinin adıyla
            Assert.IsTrue(source.Current.UnitCard.Ability, "yetenek kullanılabilir kalır");
            Assert.IsTrue(source.Current.ActionRows[Index(Baskin.ActAmbush)].Used == false, "pusu hâlâ kullanılabilir");
            // Kayıt 28: kullanılmış menfez kartta satır değil (şarta bağlı satır yalnız kullanılabilirken)
            Assert.IsFalse(FacilityMoveText.Options(B, A).First(o => o.Kind == Baskin.ActVent).Usable, "menfez kullanıldı");
            Assert.IsFalse(source.Current.ActionRows.Any(r => r.Text == Loc.T("Menfez")), "menfez satırı kartta yok");
        }

        /// <summary>22 Aralık 2026: menfez ucuna yürüyen kişinin kartında Menfez satırı çıkar (yürüyüşü bitse de); satır kurulur ve öbür uca geçirir.</summary>
        [Test]
        public void Vent_WalkOntoAnEnd_RowAppearsOnTheCard()
        {
            var v0 = B.Room.Vents[0]; var v1 = B.Room.Vents[1];
            var near = FreeNeighbor(B, v0, true, v1);
            Put(A, near.X, near.Y);
            Select(A);
            source.Move(new Vector2Int(v0.X, v0.Y));
            Assert.AreEqual((v0.X, v0.Y), (A.X, A.Y), "menfez ucuna yürüdü");
            Assert.IsTrue(A.Moved);
            Assert.IsTrue(source.Current.ActionRows.Any(r => r.Text == Loc.T("Menfez") && !r.Used), "kartta Menfez satırı");
            Choose(Baskin.ActVent);
            CollectionAssert.AreEqual(new[] { new Vector2Int(v1.X, v1.Y) }, source.Current.AbilityTargets);
            source.UseAction(new Vector2Int(v1.X, v1.Y));
            Assert.AreEqual((v1.X, v1.Y), (A.X, A.Y));
            Assert.IsFalse(A.Acted, "yetenek kalır");
            Assert.IsFalse(source.Current.ActionRows.Any(r => r.Text == Loc.T("Menfez")), "bir kez");
        }

        [Test]
        public void CargoFloor_StampGoalWalkPickup()
        {
            Sade();
            Put(T, 3, 3);
            B.CargoX = 2; B.CargoY = 3;
            FacilityMovesTestKit.Republish(source);
            Assert.IsTrue(source.Current.CargoOnFloor);
            Assert.AreEqual(Loc.F("Amaç: yükü yerden al ({0})", Cell(2, 3)), source.Current.Goal);
            Assert.IsTrue(Card(source, new Vector2Int(2, 3)).Rows.Any(r => r.Text == Loc.T("Yük yerde: kareye giren ilk ekip üyesi alır")));
            // Eski bir hamlenin efektleri listede kalsa da yük alımı Carrier farkından okunur
            B.FxList.Add(new Baskin.Fx { K = "cargo-pick", X = 0, Y = 0, Unit = A.Id });
            Select(T);
            source.Move(new Vector2Int(2, 3));
            Assert.AreEqual(T.Id, B.Carrier);
            Assert.IsFalse(source.Current.CargoOnFloor);
            Assert.AreEqual(Loc.F("{0} yükü yerden aldı.", T.PersonName), LastLog);   // kayıt 28: kişinin adıyla
        }

        [Test]
        public void Hover_BodyCrateShutterCargo()
        {
            Sade();
            Put(E, 2, 3); MakeBody(E);
            var lying = Card(source, new Vector2Int(2, 3));
            Assert.AreEqual(source.Current.Team.First(t => t.Letter == Letter(E)).Name, lying.Title);
            Assert.AreEqual(Loc.T("Yerde: taşınmazsa ölür"), lying.Rows[0].Text);
            Assert.AreEqual(Loc.T("Yanındaki ya da üstündeki kişi sırtlar"), lying.Rows[1].Text);
            Put(T, 2, 3);
            Assert.IsTrue(Card(source, new Vector2Int(2, 3)).Rows.Any(r => r.Text == Loc.F("Altında: {0} (yerde)", FacilityMoveText.Who(E))));
            // Ek 5 (Ek5-S7 c): kaçıştan önce kapı karesi yok; "Yerde kalan" satırı son çıkışın kartında (ExitHover_LeftBehind…)
            Assert.AreEqual(0, Baskin.GateTiles(B).Count);
        }

        [Test]
        public void Card_ReasonsAndKey()
        {
            Sade();   // Ek 5: saldırı odasının kepengi "Kepengi kaldır" satırını ekler; sade tahtada iki seçenek (pusu, koşu)
            Put(T, 3, 3);
            Select(T);
            var rows = source.Current.ActionRows;
            // Kayıt 28: şarta bağlı satır yalnız şart sağlanınca: makine yokken koşu kartta yok (seçeneği ve nedeni FacilityMoveText'te kalır)
            CollectionAssert.AreEqual(new[] { Loc.T("Pusu") }, rows.Select(r => r.Text).ToArray());
            Assert.IsFalse(rows[0].Used);
            Assert.AreEqual(Loc.T("adım harcamaz · tetiklenirse sonraki tur kit yok"), rows[0].Detail);
            var rush = FacilityMoveText.Options(B, T).First(o => o.Kind == Baskin.ActRush);
            Assert.IsFalse(rush.Usable);
            Assert.AreEqual(Loc.T("hatta makine yok"), rush.Shown);
            Assert.AreEqual("ic_bolt_s", rows[0].Icon);
            Assert.AreEqual(0, source.Current.ActionKey);
            // Kayıt 28: Hareket ve Zırh plakası satırları kalktı; yetenek satırı kitten (1. cep Levye: Sabotaj, ikmal görevinde de)
            Assert.IsFalse(source.Current.UnitRows.Any(r => r.Text == Loc.T("Hareket") || r.Text == Loc.T("Zırh plakası")), "Hareket ve plaka satırı yok");
            Assert.AreEqual(Loc.T("Sabotaj"), source.Current.UnitRows[0].Text);
            source.ArmAction();
            Assert.IsTrue(source.Current.ActionRows[0].Armed);
            Assert.IsTrue(source.Current.Team.First(t => t.Letter == Letter(T)).Armed, "ekip kartı kurulu");
        }

        [Test]
        public void Retreat_SaysTheLyingDie()
        {
            // Geri çekilme: tesiste ayrı gövde metni (görünümde)
            Assert.AreEqual(Loc.T("Ekip binadan çıkar; operasyon başarısız sayılır. Yerde yatanlar ölür."), RaidText.Get("raid.retreat.bodyFacility"));
        }

        /// <summary>Çıkışa yürüyebilen kişinin kartında yürüyüş satırından sonra içeride kalacakların sayısı durur; genel söz yalnız yer varken.</summary>
        [Test]
        public void ExitHover_Walker_SaysHowManyStay()
        {
            var exit = B.Exits[0]; B.Escape = true;
            var near = Baskin.Dirs.Select(d => new Baskin.Pt(exit.X + d[0], exit.Y + d[1])).First(p => p.X >= 0 && p.Y >= 0 && p.X < Baskin.N && p.Y < Baskin.N && Baskin.CellAt(B, p.X, p.Y).T == "floor" && Baskin.CellAt(B, p.X, p.Y).O == null && Baskin.UnitAt(B, p.X, p.Y) == null && B.Exits.All(q => q.X != p.X || q.Y != p.Y));
            Put(T, near.X, near.Y); Select(T);
            Assert.IsTrue(Baskin.Reachable(B, T).Any(p => p.X == exit.X && p.Y == exit.Y), "kurulum: çıkış erimde");
            var rows = Card(source, new Vector2Int(exit.X, exit.Y)).Rows;
            Assert.AreEqual(2, rows.Length); StringAssert.StartsWith("1 kare", rows[0].Text);
            Assert.AreEqual(Loc.F("Tahtada kalan: {0}", Baskin.Alive(B, 'p').Count(Baskin.IsSpecialist) - 1), rows[1].Text);
        }

        /// <summary>Ek5-S82 (b): son çıkışın üzerine gelme kartı "Yerde kalan: …" yazar; yalnız tahtada yatan düşen ya da yere düşmüş yük
        /// varken, tahliyenin genel sözünün yerine (kart iki satır), tek satırda (kişiler, sonra yük karesiyle). Kaçıştan önce ve eski tahtada yok; metin iki
        /// dilde. Ek5-A7a'ya dek ara kapıların kartındaydı; yükün ayrı satırı ("Yük yerde kalır · …") bu satıra katıldı (Ek5-B6b).</summary>
        [Test]
        public void ExitHover_LeftBehind_BodiesAndCargo_OnlyWhenLying()
        {
            Sade();
            Put(T, 3, 3); Put(A, 4, 3);
            var exit = B.Exits[0];
            string Left() => Card(source, new Vector2Int(exit.X, exit.Y)).Rows.Select(r => r.Text).SingleOrDefault(t => t.StartsWith("Yerde kalan"));
            Put(E, 5, 5); MakeBody(E);
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "kaçıştan önce kapı yok");
            Assert.IsNull(Left(), "kaçıştan önce satır yok");
            B.Escape = true;
            Assert.IsTrue(Baskin.IsFinalExit(B));
            string who = FacilityMoveText.Who(E);

            // Yalnız gövde
            Assert.AreEqual(Loc.F("Yerde kalan: {0}", who), Left());
            var rows = Card(source, new Vector2Int(exit.X, exit.Y)).Rows;
            bool Evac() => Card(source, new Vector2Int(exit.X, exit.Y)).Rows.Any(r => r.Text.StartsWith("Buradan çıkan uzman tahliye edilir"));
            Assert.IsFalse(Evac(), "uyarı tahliyenin genel sözünün yerine: " + string.Join(" | ", rows.Select(r => r.Text)));
            Assert.IsFalse(rows.Single(r => r.Text == Left()).Good, "uyarı satırı");
            // Gövde ve yük: tek satır
            B.CargoX = 2; B.CargoY = 3;
            Assert.AreEqual("Yerde kalan: " + who + " · yük (" + Cell(2, 3) + ")", Left());
            Assert.IsFalse(Card(source, new Vector2Int(exit.X, exit.Y)).Rows.Any(r => r.Text.StartsWith("Yük yerde kalır")), "yükün ayrı satırı yok");
            // Yalnız yük (gövde tesisten çıkarıldı)
            E.Out = true;
            Assert.AreEqual("Yerde kalan: yük (" + Cell(2, 3) + ")", Left());
            // Yük alındı: satır kalkar
            B.CargoX = B.CargoY = -1; B.Carrier = T.Id;
            Assert.IsNull(Left(), "yerde kimse ve yük yok");
            Assert.IsTrue(Evac(), "uyarı kalkınca tahliyenin sözü döner");
            // Ekiple giden gövde (son nefes) yerde kalan değildir
            E.Out = false; E.Breath = true;
            Assert.IsNull(Left(), "son nefes ekiple gider");
            E.Breath = false;

            B.Carrier = 0; B.CargoX = 2; B.CargoY = 3;
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual("Left on the floor: " + FacilityMoveText.Who(E) + " · cargo (" + Cell(2, 3) + ")", FacilityRaidText.LeftBehindRow(B).Text);
            }
            finally { DeskLoc.Instance.SetLanguage(lang); }
            Assert.IsNull(FacilityRaidText.LeftBehindRow(Baskin.Create(new RaidParams { Seed = 11 })), "eski tahtada satır yok");
        }

        /// <summary>
        /// Ek5-Y2 (Ek5-S76 a): ekipte Sedye varken yatan gövdenin sözleri doğru kuralı söyler (karenin kartı, KURALLAR), çıkış
        /// kartı onu "Yerde kalan" saymaz (yük kalır); baskın bitince kişi kartı ÇIKARILDI yazar. Aynı tahtada Sedye'siz sözler değişmez
        /// (öbür testler). Yeni sözlerin İngilizcesi var.
        /// </summary>
        [Test]
        public void Stretcher_BodyTexts_SayTheyGoOut_AndCardShowsExtracted()
        {
            Assert.IsFalse(source.Current.Stretcher, "kurulumda Sedye yok");
            sim = FacilityDeskKit.New();
            sim.Facility.Perks.Add(FacilityGear.Stretcher);
            FacilityDeskKit.StartFirst(sim);
            source.OpenFacilityForValidation(sim);
            Settle();
            Sade();
            Assert.IsTrue(B.Moves.Stretcher, "kurulum: Sedye");
            Put(T, 3, 3); Put(A, 4, 3); Put(E, 2, 3); MakeBody(E);
            B.Escape = true;
            FacilityMovesTestKit.Republish(source);
            Assert.IsTrue(source.Current.Stretcher);
            Assert.AreEqual("Yerde: biri ayakta çıkarsa sedyeyle çıkar", Card(source, new Vector2Int(2, 3)).Rows[0].Text);
            StringAssert.Contains("ekipten biri ayakta çıkarsa sedyeyle çıkarılır, yoksa ölür", RaidRulesText.Lines(source.Current).Last());
            Assert.IsNull(FacilityRaidText.LeftBehindRow(B), "yatan sedyeyle çıkar: yerde kalan yok");
            B.CargoX = 5; B.CargoY = 5;
            Assert.AreEqual("Yerde kalan: yük (" + Cell(5, 5) + ")", FacilityRaidText.LeftBehindRow(B).Text);
            B.CargoX = B.CargoY = -1;

            // Baskın sürerken yerde; bitince ve biri ayakta çıkmışken ÇIKARILDI, kimse çıkmadıysa yerde kaldı
            string CardOf() { FacilityMovesTestKit.Republish(source); return source.Current.Team.First(t => t.Letter == Letter(E)).DownText; }
            T.Out = true;
            Assert.AreEqual("YERDE · " + Cell(2, 3), CardOf());
            Assert.IsFalse(FacilityMoveText.OnStretcher(B, E));
            B.Phase = "won";
            Assert.IsTrue(FacilityMoveText.OnStretcher(B, E));
            T.Out = false;
            Assert.IsFalse(FacilityMoveText.OnStretcher(B, E), "kimse çıkmadı");
            B.Phase = "player";

            var lang = DeskLoc.Instance.Lang;
            var missing = new System.Collections.Generic.HashSet<string>();
            void OnMissing(string s) => missing.Add(s);
            Loc.Missing += OnMissing;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual("Down: goes out by stretcher if anyone gets out standing", FacilityMoveText.TileRows(B, 2, 3, sim.B)[0].Text);
                StringAssert.Contains("the stretcher takes them if anyone gets out", RaidRulesText.Lines(source.Current).Last());
            }
            finally { Loc.Missing -= OnMissing; DeskLoc.Instance.SetLanguage(lang); }
            CollectionAssert.IsEmpty(missing);
        }

        /// <summary>
        /// Ek5-Y2: gerçek bitiş. Kaçışta yatan EMP uzmanı varken öbürleri kapıdan çıkar; rapor dosyalanır. Sedye'yle kişi kartı ÇIKARILDI, sonuç
        /// kartı "2/3 · 1 çıkarıldı", Sedye'siz kart YERDE ve sonuç "2/3".
        /// </summary>
        [Test]
        public void Stretcher_RaidEnds_PersonCardAndResultCard_SayExtracted()
        {
            foreach (bool on in new[] { true, false })
            {
                sim = FacilityDeskKit.New();
                if (on) sim.Facility.Perks.Add(FacilityGear.Stretcher);
                FacilityDeskKit.StartFirst(sim);
                source.OpenFacilityForValidation(sim);
                Settle();
                Sade();
                Put(E, 4, 4); MakeBody(E);
                foreach (var t in Baskin.TargetsLeft(B)) Baskin.CellAt(B, t.X, t.Y).O = null;
                if (Baskin.IsLoot(B)) B.Carrier = T.Id;
                B.Escape = true;
                var gate = Baskin.GateTiles(B)[0];
                foreach (var type in new[] { "ana", "tek" })
                {
                    var u = Team(B, type);
                    Put(u, gate.X, gate.Y);
                    Select(u);
                    source.EnterGate();
                    if (!on && type == "tek")
                    {
                        // Sedyesiz son kişi yerde yatanı bırakıyor: bir kez sorulur (ilk saatler planı, aşama 2)
                        Assert.IsTrue(source.Current.LeaveConfirm, "yerde yatan var: sorulur");
                        source.EnterGate();
                    }
                    Assert.IsTrue(u.Out, type + " çıktı");
                }
                Assert.IsTrue(source.Current.Finished && source.Current.Success, "baskın kazanıldı");
                Assert.AreEqual(on ? "ÇIKARILDI" : "YERDE · " + Cell(4, 4), source.Current.Team.First(t => t.Letter == Letter(E)).DownText, "sedye " + on);
                var team = source.Current.ResultRows.Last();
                Assert.AreEqual("TAHLİYE", team.Label);
                StringAssert.StartsWith(on ? "2/3 · 1 çıkarıldı" : "2/3", team.Value);
                if (!on) StringAssert.DoesNotContain("çıkarıldı", team.Value);
            }
        }

        /// <summary>
        /// Ek5-Y7a (Ek5-S183 b): baskın bitince sedyenin çıkardığı gövde tahtadan kalkar (<see cref="RaidBoard3D.Marks.Gone"/>). İşaret Core'un
        /// oda raporuyla birebirdir: yalnız raporda Body 2 olup tahtada hâlâ yatan (çıkmamış, son nefes değil) gövde. Geri çekilme, kimsenin
        /// çıkmadığı son (herkes düştü), kenardan düşen (k) ve taraf değiştiren (x) bugünkü gibidir. Bitiş Core'dan verilir.
        /// </summary>
        [Test]
        public void Stretcher_RaidEnds_OnlyReportBodyTwo_LeavesTheBoard([Values(true, false)] bool on,
            [Values("kazanıldı", "kimse çıkmadı", "geri çekildi", "kenardan düştü", "taraf değiştirdi")] string end)
        {
            if (on) { sim = FacilityDeskKit.New(); sim.Facility.Perks.Add(FacilityGear.Stretcher); FacilityDeskKit.StartFirst(sim); source.OpenFacilityForValidation(sim); Settle(); }
            Sade();
            Assert.AreEqual(on, FacilityMoveText.Stretcher(B), "kurulum: Sedye");
            void Walks(string type) { var u = Team(B, type); var g = FacilityDeskKit.FreeGate(B, u).Value; Put(u, g.X, g.Y); Assert.IsTrue(Baskin.EnterGate(B, u.Id), type); }
            HashSet<int> Gone() { Republish(source); return source.MarksFor(source.Current).Gone; }

            Put(E, 4, 4); MakeBody(E);
            CollectionAssert.IsEmpty(Gone(), "kaçıştan önce");
            if (end == "geri çekildi") Assert.IsTrue(Baskin.Retreat(B));
            else
            {
                FacilityDeskKit.StartEscape(B);
                if (end == "kenardan düştü") { A.Dead = A.Overboard = true; A.Hp = 0; }
                if (end == "taraf değiştirdi") { var a = A; a.Side = 'e'; MakeBody(a); }
                if (end == "kazanıldı") Walks("ana");
                CollectionAssert.IsEmpty(Gone(), "baskın sürüyor: gövde yerde");
                if (end == "kimse çıkmadı") { MakeBody(A); MakeBody(T); Assert.IsTrue(Baskin.EndTurn(B)); }
                else Walks("tek");
            }
            Assert.AreNotEqual("player", B.Phase, "baskın bitti: " + end);

            var report = sim.RaidRoomReport(B);
            // Kayıt 28: kadro tek tür (saha), eski rol kimliği cep sırası; taraf değiştiren kişi (uzman sayılmaz) de cebinden bulunur
            int SlotOf(string type) => B.Units.First(u => u.Slot >= 0 && (u.Type == type || u.Type == Baskin.FieldType && u.Slot == System.Array.IndexOf(PlanningBoardData.FieldJobs, type))).Slot;
            string State(string type) => report.Team[SlotOf(type)].State;
            int Body(string type) => report.Team[SlotOf(type)].Body;
            Assert.AreEqual("d", State("emp"));
            switch (end)
            {
                case "kenardan düştü": Assert.AreEqual("k", State("ana"), "kurulum: kenardan düştü"); break;
                case "taraf değiştirdi": Assert.AreEqual("x", State("ana"), "kurulum: taraf değiştirdi, düştü"); break;
            }
            bool someoneOut = end != "geri çekildi" && end != "kimse çıkmadı";
            Assert.AreEqual(on && someoneOut ? 2 : 0, Body("emp"), "Core'un raporu");
            var want = B.Units.Where(u => u.Slot >= 0 && report.Team[u.Slot].Body == 2 && !u.Out && !u.Breath).Select(u => u.Id).ToArray();
            CollectionAssert.AreEquivalent(want, Gone(), end + ": kalkan gövdeler raporun Body 2'si");
            CollectionAssert.AreEquivalent(on && someoneOut ? new[] { E.Id } : new int[0], want);
        }

        /// <summary>Kalkmış makineyi kimliğiyle ayağa kaldırır ve (x, y)'ye koyar (niyetsiz; planı makine evresinde kurulur).</summary>
        static Baskin.Unit Revive(Baskin.BState b, int id, int x, int y)
        {
            var e = b.Units.First(v => v.Id == id);
            e.Dead = false; e.Out = false; e.Cab = false; e.Frozen = false; e.Hp = e.Max; e.Intent = null; e.X = x; e.Y = y;
            return e;
        }

        /// <summary>
        /// Son nefes (aşama 6 Core'u, Unit.Breath): Teknisyen ve Analist kapıda, tahtadaki son uzman makine evresinde düşer ve oda
        /// kendiliğinden geçilir. Gövde "YERDE" değil ekiple gösterilir: ekip kartı EKİPLE TAŞINIYOR, hover satırı ekiple gider, kapı kartı
        /// ve GEÇ fişi onu yerde kalan saymaz; tesisin girişinde (Core'un Body 2 kuralı) ÇIKARILDI. Makine evresi Core'dan verilir (EditMode
        /// veri kaynağı evreyi oynatmaz); kurulum Core'un kopyasında seçilir.
        /// <para>Ek 5 (Ek5-A7a, Ek5-S7 c; ad tarihî): oda geçişi yok; son nefes yalnız tesisin girişinde olur. Kaçışta Teknisyen ve Analist
        /// çıkar, tahtadaki son uzman makine evresinde düşer ve baskın kendiliğinden biter: gövde ekiple gider, ekip kartı ÇIKARILDI (EKİPLE
        /// TAŞINIYOR yalnız oda geçişindeydi), hover satırı ekiple gider.</para>
        /// </summary>
        [Test]
        public void LastBreath_AutoPass_TextsGoWithTeam()
        {
            Assert.IsTrue(B.Moves.LastBreath, "son nefes kuralı açık (varsayılan denge)");
            Sade();
            FacilityDeskKit.StartEscape(B);
            foreach (var u in new[] { T, A })
            {
                var g = FacilityDeskKit.FreeGate(B, u).Value;
                Put(u, g.X, g.Y);
                Assert.IsTrue(Baskin.EnterGate(B, u.Id), "tesisin girişi: " + u.Type);
                Assert.IsTrue(u.Out, "kapıda Çık ile çıkar");
            }
            var e = E;
            Put(e, 3, 3);
            e.Hp = 1; e.Armor = 0; e.Ice = 0;   // kurulum: ilk darbe düşürür
            int machine = 0, turns = 0; Baskin.Pt start = default;
            foreach (var id in B.Units.Where(u => u.Side == 'e').Select(u => u.Id).Take(6).ToList())
            {
                foreach (var d in Baskin.Dirs)
                {
                    int x = e.X + d[0], y = e.Y + d[1];
                    if (Baskin.CellAt(B, x, y).T != "floor" || Baskin.UnitAt(B, x, y) != null || Baskin.IsGateTile(B, x, y)) continue;
                    var copy = B.Clone();
                    Revive(copy, id, x, y);
                    int n = 0;
                    for (int k = 1; k <= 3 && n == 0; k++)
                    {
                        if (!Baskin.EndTurn(copy)) break;
                        if (copy.Phase != "player") n = k;
                    }
                    // Gövdenin karesinde makine durmasın (hover kartı gövdenin kartı olsun)
                    if (n == 0 || copy.Phase == "player" || !copy.Units.First(u => u.Id == e.Id).Breath || Baskin.UnitAt(copy, e.X, e.Y) != null) continue;
                    machine = id; start = new Baskin.Pt(x, y); turns = n;
                    break;
                }
                if (machine != 0) break;
            }
            Assert.AreNotEqual(0, machine, "son uzmanı düşürüp baskını kendiliğinden bitiren makine kurulumu bulunamadı");
            Revive(B, machine, start.X, start.Y);
            for (int k = 0; k < turns; k++) Assert.IsTrue(Baskin.EndTurn(B), "makine evresi " + (k + 1));
            Assert.AreNotEqual("player", B.Phase, "baskın kendiliğinden bitti");
            Assert.IsTrue(e.Breath && Baskin.LyingBody(e), "son nefes");
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} son nefeste düştü; ekip onu da götürdü.", e.PersonName)), "Core'un telsiz satırı (kayıt 28: kişinin adıyla)");

            FacilityMovesTestKit.Republish(source);
            var card = source.Current.Team.First(t => t.Letter == Letter(e));
            Assert.IsTrue(Baskin.IsFinalExit(B));
            Assert.AreEqual(Loc.T("ÇIKARILDI"), card.DownText, "tesisin girişinde son nefes tesisten çıkarılır (Core: Body 2)");
            var hover = Card(source, new Vector2Int(e.X, e.Y));
            Assert.AreEqual(card.Name, hover.Title, "gövdenin karesi kişinin kartı");
            Assert.AreEqual(Loc.T("Son nefeste düştü: ekip onu da götürür"), hover.Rows[0].Text);
            Assert.IsFalse(hover.Rows.Any(r => r.Text == Loc.T("Yerde: taşınmazsa ölür")));
            Assert.AreSame(e, FacilityMoveText.BodyAt(B, e.X, e.Y));
            Assert.IsFalse(FacilityMoveText.Lying(e));
            Assert.IsTrue(FacilityMoveText.GoesWithTeam(e));
            // Son nefes değilse bugünkü YERDE
            B.Escape = false; e.Breath = false;
            FacilityMovesTestKit.Republish(source);
            Assert.AreEqual(Loc.F("YERDE · {0}", Cell(e.X, e.Y)), source.Current.Team.First(t => t.Letter == Letter(e)).DownText);
        }
    }
}
