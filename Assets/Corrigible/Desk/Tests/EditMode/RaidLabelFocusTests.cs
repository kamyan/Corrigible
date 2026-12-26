using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;
using OrderBox = Corrigible.Game.Raid.RaidLabelFocus.OrderBox;
using Stage = Corrigible.Game.Raid.RaidLabelFocus.Stage;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-D1a: tahta etiketlerinin görünürlük kuralı (PROMPT_rev6_ek5.md §3.6 tablosu, satır satır) ve verinin akışı; sahne açılmaz.
    /// Kural <see cref="RaidLabelFocus"/>'un saf işlevlerinde: her satır ayrı test, ardından tasarımın baskın kartları (states7.js R01–R10)
    /// kartın imleci, seçimi ve evresiyle. Akış: <see cref="RaidDataSource"/> seçimi, imleci ve evreyi odağa yazar, HUD'un Alt / SIRA tutuşu
    /// komut ve kayıt üretmeden geçer. Alt'ın tuş yolu ve makine evresi Play'de (<c>RaidLabelFocusPlayTests</c>).
    /// <para>Ek5-B0'ın ikinci açığı: çelik etiketlerin, niyet katmanının ve çapaların sahnedeki değerleri raid_tokens'la aynı mı (bugüne dek
    /// yalnız betikle bakıldı). Prefab <c>AssetDatabase</c>'den, Baskin'in değerleri dosyanın metninden okunur. Token'ı olmayan alan da kırar.</para>
    /// </summary>
    public sealed class RaidLabelFocusTests
    {
        const int Pawn = 1, Mate = 2, Robot = 11, Drone = 12, Mortar = 13;
        static RaidLabelFocus Player => new RaidLabelFocus { Phase = Stage.Player };

        // ---------------------------------------------------------------- tablonun satırları

        [Test]
        public void PawnLabel_OnlyWhenHoveredOrHit_NotWhenSelected()
        {
            var f = Player;
            Assert.IsFalse(f.PawnLabel(Pawn, 4, 1), "boşta kapalı");
            f.ShowAllOrders = true;
            Assert.IsFalse(f.PawnLabel(Pawn, 4, 1), "Alt piyon etiketi açmaz");
            f = Player; f.SelectedUnit = Pawn;
            Assert.IsFalse(f.PawnLabel(Pawn, 4, 1), "seçim açmaz: canı kişi kartında");
            f.HoverTile = (4, 1);
            Assert.IsTrue(f.PawnLabel(Pawn, 4, 1), "seçiliyken üstüne gelinmiş");
            Assert.IsFalse(f.PawnLabel(Mate, 4, 0), "öteki piyon kapalı");
            f = Player; f.HoverTile = (4, 1);
            Assert.IsTrue(f.PawnLabel(Pawn, 4, 1), "üstüne gelinmiş");
            Assert.IsFalse(f.PawnLabel(Mate, 1, 4), "x ile y karışmaz");
            f = Player; f.RecentHits = new[] { Mate };
            Assert.IsTrue(f.PawnLabel(Mate, 4, 0), "vuruldu");
            Assert.IsFalse(f.PawnLabel(Pawn, 4, 1), "vurulmayan kapalı");
            Assert.IsFalse(Player.PawnLabel(0, 0, 0), "seçim yokken (0) kimliksiz birim açılmaz");
        }

        [Test]
        public void MachineLabel_OnlyWhenHoveredOrOnItsTurn()
        {
            var f = Player;
            Assert.IsFalse(f.MachineLabel(Robot, 5, 4), "boşta kapalı");
            f.HoverTile = (5, 4);
            Assert.IsTrue(f.MachineLabel(Robot, 5, 4), "üstüne gelinmiş");
            Assert.IsFalse(f.MachineLabel(Drone, 2, 5), "öteki makine kapalı");
            f = Player; f.ActiveMachine = Robot;
            Assert.IsFalse(f.MachineLabel(Robot, 5, 4), "oyuncunun evresinde sıra yok");
            f.Phase = Stage.Machines;
            Assert.IsTrue(f.MachineLabel(Robot, 5, 4), "makine evresinde sırası geldi");
            Assert.IsFalse(f.MachineLabel(Drone, 2, 5), "sırası gelmeyen kapalı");
            f = Player; f.RecentHits = new[] { Robot };
            Assert.IsFalse(f.MachineLabel(Robot, 5, 4), "vurulma yalnız piyon etiketini açar");
        }

        [Test]
        public void OrderBox_AttachedToTheLabel_BareForAllWhileAltIsHeld()
        {
            var f = Player;
            Assert.AreEqual(OrderBox.None, f.MachineOrder(Robot, 5, 4), "boşta kapalı");
            f.HoverTile = (5, 4);
            Assert.AreEqual(OrderBox.Attached, f.MachineOrder(Robot, 5, 4), "etiketle birlikte bitişik");
            Assert.AreEqual(OrderBox.None, f.MachineOrder(Drone, 2, 5), "öteki makine kapalı");
            f.ShowAllOrders = true;
            Assert.AreEqual(OrderBox.Attached, f.MachineOrder(Robot, 5, 4), "etiketi açık olan bitişik kalır, ikinci kutu yok");
            Assert.AreEqual(OrderBox.Bare, f.MachineOrder(Drone, 2, 5), "Alt: etiketsiz kutu");
            Assert.IsFalse(f.MachineLabel(Drone, 2, 5), "Alt etiketi açmaz");
            f.HoverTile = null; f.Phase = Stage.Machines; f.ActiveMachine = Drone;
            Assert.AreEqual(OrderBox.Attached, f.MachineOrder(Drone, 2, 5), "sırası gelen bitişik");
            Assert.AreEqual(OrderBox.Bare, f.MachineOrder(Robot, 5, 4), "Alt makine evresinde de geçerli");
        }

        [Test]
        public void PlaceLabel_OnlyWhenHovered()
        {
            var f = Player;
            f.ShowAllOrders = true; f.SelectedUnit = Pawn;
            Assert.IsFalse(f.PlaceLabel(6, 1), "Alt ve seçim bina etiketi açmaz");
            f.HoverTile = (6, 1);
            Assert.IsTrue(f.PlaceLabel(6, 1), "üstüne gelinmiş");
            Assert.IsFalse(f.PlaceLabel(1, 2), "öteki bina kapalı");
            f.Phase = Stage.Machines; f.HoverTile = null;
            Assert.IsFalse(f.PlaceLabel(6, 1));
        }

        [Test]
        public void ThreatMarks_Always_WalkMarks_OnlyWhilePersonIsSelected()
        {
            foreach (var phase in new[] { Stage.Player, Stage.Machines })
                foreach (bool alt in new[] { false, true })
                {
                    var f = new RaidLabelFocus { Phase = phase, ShowAllOrders = alt };
                    Assert.IsTrue(f.IntentArrows, phase + ": niyet okları her zaman");
                    Assert.IsTrue(f.GroundTiles, phase + ": hedef ve kapı kareleri her zaman");
                    Assert.IsFalse(f.WalkMarks, phase + ": seçim yok, yürüyüş alanı yok");
                }
            var s = Player; s.SelectedUnit = Pawn;
            Assert.IsTrue(s.WalkMarks, "kişi seçili");
            s.Phase = Stage.Machines;
            Assert.IsFalse(s.WalkMarks, "makine evresinde yürüyüş yok");
        }

        /// <summary>Rehber sekmesi (Ek5-D6; tabloda yok, R01): rehber bir kareyi gösterdikçe açık; seçim, imleç ve Alt değiştirmez.</summary>
        [Test]
        public void GuideTab_StaysWhateverIsSelectedOrHovered()
        {
            foreach (var phase in new[] { Stage.Player, Stage.Machines })
                foreach (var tile in new (int, int)?[] { null, (5, 4) })
                    foreach (bool alt in new[] { false, true })
                        Assert.IsTrue(new RaidLabelFocus { Phase = phase, HoverTile = tile, ShowAllOrders = alt, SelectedUnit = alt ? Pawn : 0 }.GuideTab, phase + " " + tile + " " + alt);
        }

        [Test]
        public void ResultCard_HidesEveryLabel()
        {
            var f = new RaidLabelFocus { Phase = Stage.Over, SelectedUnit = Pawn, HoverTile = (4, 1), ShowAllOrders = true, ActiveMachine = Robot, RecentHits = new[] { Pawn } };
            Assert.IsFalse(f.PawnLabel(Pawn, 4, 1));
            Assert.IsFalse(f.MachineLabel(Robot, 4, 1));
            Assert.AreEqual(OrderBox.None, f.MachineOrder(Robot, 4, 1));
            Assert.IsFalse(f.PlaceLabel(4, 1));
            Assert.IsFalse(f.GuideTab);
            Assert.IsFalse(f.WalkMarks);
            Assert.IsFalse(f.IntentArrows, "bugünkü davranış: sonuç kartında oklar etiketlerle gizli (LabelsHidden)");
        }

        // ---------------------------------------------------------------- tasarımın kartları (states7.js :58–117)

        /// <summary>Kartın imleci, seçimi ve evresi (Rev3CaptureSet.Scenario ile aynı) → açık piyon etiketleri, açık makine etiketleri (sıra
        /// numarası), etiketsiz sıra kutuları, bina etiketi. Beklenen: states7.js'in <c>show</c>'ları, <c>order</c>'ı ve <c>hoverObj</c>'u.
        /// Piyon etiketleri SonSalter_BaskinYenileme'den: seçilinin etiketi yok (hedef/ekran_1, 2 ve 4), R02, R03, R06, R07 ve R08'de kapalı.
        /// R07: tasarım imleci E6'da (yol) gösterirken robotun etiketini de açar; tek imleçle ikisi birlikte olamaz, kural E6'dayken
        /// robotu kapalı tutar (Ek5-D7'ye not).</summary>
        static IEnumerable<TestCaseData> DesignCards()
        {
            yield return Card("R01", hover: (5, 4), machines: "1");
            yield return Card("R02", selected: 'T', hover: (5, 3), walk: true);
            yield return Card("R03", selected: 'E', hover: (5, 4), machines: "1", walk: true);
            yield return Card("R04", phase: Stage.Machines, active: 2, hit: 'E', pawns: "E", machines: "2");
            yield return Card("R05", hover: (6, 1), alt: true, bare: "1 2 3", place: true);
            yield return Card("R06", selected: 'E', walk: true);
            yield return Card("R07", selected: 'E', hover: (4, 2), walk: true);
            yield return Card("R08", selected: 'A', walk: true);
            yield return Card("R09", phase: Stage.Over);
            yield return Card("R10", hover: (7, 4), machines: "2");
        }

        static TestCaseData Card(string card, char selected = '\0', (int, int)? hover = null, Stage phase = Stage.Player, bool alt = false, int active = 0,
            char hit = '\0', string pawns = "", string machines = "", string bare = "", bool place = false, bool walk = false) =>
            new TestCaseData(card, selected, hover, phase, alt, active, hit, pawns, machines, bare, place, walk).SetName("DesignCard_" + card);

        [TestCaseSource(nameof(DesignCards))]
        public void DesignCard(string card, char selected, (int, int)? hover, Stage phase, bool alt, int active, char hit, string pawns, string machines,
            string bare, bool place, bool walk)
        {
            var s = Rev6Ek4RaidScenes.SpecOf(card);
            int PawnId(char letter) => 1 + s.Team.FindIndex(m => m.Letter == letter);
            int MachineId(int order) => 101 + s.Machines.FindIndex(m => m.Order == order);
            var f = new RaidLabelFocus
            {
                Phase = phase, HoverTile = hover, ShowAllOrders = alt,
                SelectedUnit = selected == '\0' ? 0 : PawnId(selected), ActiveMachine = active == 0 ? 0 : MachineId(active),
                RecentHits = hit == '\0' ? null : new[] { PawnId(hit) },
            };
            string Join(IEnumerable<string> a) => string.Join(" ", a);
            Assert.AreEqual(pawns, Join(s.Team.Where(m => f.PawnLabel(PawnId(m.Letter), m.U, m.V)).Select(m => m.Letter.ToString())), "piyon etiketleri");
            var ordered = s.Machines.OrderBy(m => m.Order).ToList();
            Assert.AreEqual(machines, Join(ordered.Where(m => f.MachineLabel(MachineId(m.Order), m.U, m.V)).Select(m => m.Order.ToString())), "makine etiketleri");
            Assert.AreEqual(machines, Join(ordered.Where(m => f.MachineOrder(MachineId(m.Order), m.U, m.V) == OrderBox.Attached).Select(m => m.Order.ToString())),
                "etikete bitişik sıra kutuları");
            Assert.AreEqual(bare, Join(ordered.Where(m => f.MachineOrder(MachineId(m.Order), m.U, m.V) == OrderBox.Bare).Select(m => m.Order.ToString())),
                "etiketsiz sıra kutuları");
            var open = s.Items.Where(i => f.PlaceLabel(i.U, i.V)).ToList();
            Assert.AreEqual(place ? 1 : 0, open.Count, "bina etiketleri");
            if (place) Assert.AreEqual("civil", open[0].Design, "İSTASYON (tasarımda sivil sunucu)");
            Assert.AreEqual(walk, f.WalkMarks, "yürüyüş alanı ve seçim halkası");
        }

        // ---------------------------------------------------------------- canlandırmanın ilerletmesi

        static Baskin.Fx Fx(string k, int unit) => new Baskin.Fx { K = k, Unit = unit, N = 1 };

        [Test]
        public void After_FollowsTheMachinePhase_HitLastsOneMove()
        {
            var f = new RaidLabelFocus { Phase = Stage.Machines };
            f = f.After(Fx("attack", Drone));
            Assert.AreEqual(Drone, f.ActiveMachine);
            var before = f = f.After(Fx("dmg", Pawn));
            CollectionAssert.AreEqual(new[] { Pawn }, f.RecentHits);
            f = f.After(Fx("plate", Mate)).After(Fx("dmg", Pawn));
            CollectionAssert.AreEqual(new[] { Pawn, Mate }, f.RecentHits, "plakanın karşıladığı darbe de vuruş; aynı birim bir kez");
            CollectionAssert.AreEqual(new[] { Pawn }, before.RecentHits, "önceki odağın dizisi değişmedi");
            Assert.IsTrue(f.PawnLabel(Pawn, 0, 0) && f.MachineLabel(Drone, 0, 0), "R04: sıradaki makine ve vurulan birlikte");
            f = f.After(Fx("dmg", 0));
            Assert.AreEqual(2, f.RecentHits.Length, "nesneye gelen darbe (Unit 0) birim değil");
            f = f.After(Fx("attack", Mortar));
            Assert.AreEqual(Mortar, f.ActiveMachine);
            Assert.IsNull(f.RecentHits, "sıradaki makinenin hamlesi vuruş etiketlerini kapatır (Ek5-V24)");
            Assert.AreEqual(Robot, f.After(Fx("flooded", Robot)).ActiveMachine, "suda sönen niyetin de sırası gelir");
            Assert.AreEqual(0, f.MoveOver().ActiveMachine);
            Assert.AreEqual(f, f.After(null), "boş efekt");
            Assert.AreEqual(f, f.After(Fx("push", Robot)), "ilgisiz efekt");
        }

        [Test]
        public void After_InThePlayersMove_MarksHitsOnly()
        {
            var f = Player.After(Fx("attack", Pawn)).After(Fx("dmg", Mate));
            Assert.AreEqual(0, f.ActiveMachine, "oyuncunun evresinde etkin makine yok");
            CollectionAssert.AreEqual(new[] { Mate }, f.RecentHits);
            Assert.IsNull(f.MoveOver().RecentHits);
        }

        [TestCase("die")] [TestCase("fall")] [TestCase("scrap")] [TestCase("dog-down")] [TestCase("device-break")] [TestCase("evac")]
        public void After_UnitLeavingTheBoard_LeavesTheFocus(string k)
        {
            var f = new RaidLabelFocus { Phase = Stage.Machines, ActiveMachine = Robot, RecentHits = new[] { Robot, Pawn } };
            var g = f.After(Fx(k, Robot));
            Assert.AreEqual(0, g.ActiveMachine, "infilak eden robotun etiketi düşüşle birlikte kalkar");
            CollectionAssert.AreEqual(new[] { Pawn }, g.RecentHits);
            Assert.IsNull(g.After(Fx(k, Pawn)).RecentHits);
            Assert.AreEqual(2, f.RecentHits.Length, "önceki odağın dizisi değişmedi");
        }

        [Test]
        public void Equality_ComparesTheContent()
        {
            var a = new RaidLabelFocus { SelectedUnit = 1, HoverTile = (2, 3), RecentHits = new[] { 4 }, Phase = Stage.Machines };
            var b = new RaidLabelFocus { SelectedUnit = 1, HoverTile = (2, 3), RecentHits = new[] { 4 }, Phase = Stage.Machines };
            Assert.IsTrue(a.Equals(b) && a.GetHashCode() == b.GetHashCode());
            b.RecentHits = new[] { 5 }; Assert.IsFalse(a.Equals(b), "vurulan");
            b = a; b.HoverTile = (3, 2); Assert.IsFalse(a.Equals(b), "kare");
            b = a; b.HoverTile = null; Assert.IsFalse(a.Equals(b), "kare yok");
            b = a; b.ShowAllOrders = true; Assert.IsFalse(a.Equals(b), "Alt");
            b = a; b.SelectedUnit = 2; Assert.IsFalse(a.Equals(b), "seçim");
            b = a; b.ActiveMachine = 2; Assert.IsFalse(a.Equals(b), "etkin makine");
            b = a; b.Phase = Stage.Player; Assert.IsFalse(a.Equals(b), "evre");
            b = new RaidLabelFocus(); Assert.IsTrue(b.Equals(new RaidLabelFocus { RecentHits = new int[0] }), "boş dizi yok sayılır");
        }

        // ---------------------------------------------------------------- Alt ve SIRA (Ek5-S25, Ek5-V20)

        [Test]
        public void ShowsOrders_RuleOfTheHold()
        {
            var vm = new RaidViewModel();
            Assert.IsFalse(RaidHudView.ShowsOrders(false, false, false, false, vm), "hiçbiri basılı değil");
            Assert.IsTrue(RaidHudView.ShowsOrders(true, false, false, false, vm), "Alt");
            Assert.IsTrue(RaidHudView.ShowsOrders(false, false, false, true, vm), "SIRA");
            Assert.IsFalse(RaidHudView.ShowsOrders(true, true, false, false, vm), "Alt + Tab pencere değiştirir");
            Assert.IsFalse(RaidHudView.ShowsOrders(true, false, true, false, vm), "metin alanında Alt yazıya aittir");
            Assert.IsTrue(RaidHudView.ShowsOrders(true, true, true, true, vm), "SIRA basılıyken tuşların engeli işlemez");
            Assert.IsFalse(RaidHudView.ShowsOrders(true, false, false, true, null), "baskın yok");
            foreach (var (name, state, open) in new (string, RaidViewModel, bool)[]
            {
                ("duraklatma", new RaidViewModel { Paused = true }, false),
                ("geri çekilme onayı", new RaidViewModel { RetreatArmed = true }, false),
                ("sonuç kartı", new RaidViewModel { Finished = true }, false),
                ("telsiz kaydı", new RaidViewModel { OpenPanel = "log" }, true),
                ("kurallar kartı", new RaidViewModel { OpenPanel = "rules" }, true),
                ("EMRİ İLET onayı", new RaidViewModel { EndConfirm = true }, true),
                ("makine evresi", new RaidViewModel { Phase = "enemy", Locked = true }, true),
            })
            {
                Assert.AreEqual(open, RaidHudView.ShowsOrders(true, false, false, false, state), name + " · Alt");
                Assert.AreEqual(open, RaidHudView.ShowsOrders(false, false, false, true, state), name + " · SIRA");
            }
        }

        // ---------------------------------------------------------------- veri kaynağı (sahnesiz)

        GameObject root;
        LiveRaidDataSource source;
        RaidHudView hud;

        static object Call(object o, string name, params object[] args)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
                if (t.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is MethodInfo m) return m.Invoke(o, args);
            throw new MissingMethodException(o.GetType().Name, name);
        }

        /// <summary>HUD'u ve veri kaynağını tahtasız kurar (düzenleme modunda OnEnable çalışmaz: bağ elle kurulur).</summary>
        void OpenSource()
        {
            root = new GameObject("Etiket odağı");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            hud = root.AddComponent<RaidHudView>();
            typeof(RaidHudView).GetField("source", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hud, source);
            var so = new SerializedObject(source);
            so.FindProperty("theme").objectReferenceValue = SadeTheme.Active;
            so.FindProperty("hud").objectReferenceValue = hud;
            so.ApplyModifiedPropertiesWithoutUndo();
            source.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11, Compute = 3 }));
            hud.OrdersHeldChanged += held => Call(source, "ShowOrders", held);
        }

        [TearDown]
        public void CloseSource() { if (root != null) Object.DestroyImmediate(root); root = null; }

        [Test]
        public void DataSource_WritesSelectionHoverAndPhase()
        {
            OpenSource();
            Assert.AreEqual(Player, source.LabelFocus, "açılışta boş odak");
            var tek = source.State.Units.First(u => u.Type == "tek");
            source.Select('T');
            Assert.AreEqual(tek.Id, source.LabelFocus.SelectedUnit);
            source.Hover(new Vector2Int(6, 1));
            Assert.AreEqual((6, 1), source.LabelFocus.HoverTile);
            Assert.IsTrue(source.LabelFocus.PlaceLabel(6, 1), "x yatay, y düşey");
            source.Hover(new Vector2Int(-1, 3));
            Assert.IsNull(source.LabelFocus.HoverTile, "tahtanın dışı");
            source.Hover(new Vector2Int(2, 2)); source.ClearHover();
            Assert.IsNull(source.LabelFocus.HoverTile);
            source.ClearSelection();
            Assert.AreEqual(0, source.LabelFocus.SelectedUnit);
            source.Select('T');
            source.EndTurn(); if (source.Current.EndConfirm) source.EndTurn();
            Assert.AreEqual("enemy", source.Current.Phase);
            Assert.AreEqual(Stage.Machines, source.LabelFocus.Phase);
            Assert.AreEqual(0, source.LabelFocus.SelectedUnit, "makine evresinde seçim yok");
            source.State.Phase = "lost"; source.ClearHover();
            Assert.AreEqual(Stage.Over, source.LabelFocus.Phase, "sonuç kartı");
        }

        /// <summary>Tahtayı tıklamaya kapatan pencere (duraklatma, geri çekilme onayı): açılınca imlecin karesi odaktan çıkar, açıkken yazılmaz,
        /// kapanınca eski kare geri gelmez; imlecin altındaki kareyi tahta yeniden bildirir (<c>RaidLabelFocusPlayTests</c>).</summary>
        [TestCase(false, TestName = "DimmingWindow_DropsTheHover_Pause")]
        [TestCase(true, TestName = "DimmingWindow_DropsTheHover_Retreat")]
        public void DimmingWindow_DropsTheHover(bool retreat)
        {
            OpenSource();
            source.Hover(new Vector2Int(5, 4));
            Assert.AreEqual((5, 4), source.LabelFocus.HoverTile);
            if (retreat) source.Retreat(); else source.Cancel();
            Assert.IsTrue(retreat ? source.Current.RetreatArmed : source.Current.Paused, "pencere açıldı");
            Assert.IsNull(source.LabelFocus.HoverTile, "pencere açılınca");
            source.Hover(new Vector2Int(2, 2));
            Assert.IsNull(source.LabelFocus.HoverTile, "pencere açıkken");
            source.Cancel();
            Assert.IsFalse(source.Current.RetreatArmed || source.Current.Paused, "pencere kapandı");
            Assert.IsNull(source.LabelFocus.HoverTile, "eski kare geri gelmez");
            source.Hover(new Vector2Int(2, 2));
            Assert.AreEqual((2, 2), source.LabelFocus.HoverTile, "tahtanın bildirdiği kare");
        }

        [Test]
        public void HoldingOrders_FlowsToTheFocus_WithoutTouchingTheGame()
        {
            OpenSource();
            string before = JObject.FromObject(source.State.Clone()).ToString();
            int published = 0; source.Changed += _ => published++;
            hud.HoldOrders(true);
            Assert.IsTrue(hud.OrdersHeld && source.LabelFocus.ShowAllOrders, "basılı: bütün sıra kutuları");
            source.Select('T');
            Assert.IsTrue(source.LabelFocus.ShowAllOrders, "seçim tutuşu bozmaz");
            source.ClearSelection(); published = 0;
            hud.HoldOrders(false);
            Assert.IsFalse(hud.OrdersHeld || source.LabelFocus.ShowAllOrders, "bırakınca kapanır (tıklama kalıcı açmaz)");
            Assert.AreEqual(0, published, "görünüm yeniden yayımlanmaz");
            Assert.AreEqual(0, source.State.Hist.Count, "geri alma yığını boş: hamle yok");
            Assert.AreEqual(before, JObject.FromObject(source.State.Clone()).ToString(), "tahta değişmedi");
            // Duraklatma tutuşu kapatır, devam edince tuş hâlâ basılıysa yeniden açılır
            hud.HoldOrders(true); source.Current.Paused = true; Call(hud, "Orders");
            Assert.IsFalse(source.LabelFocus.ShowAllOrders, "duraklatma");
            source.Current.Paused = false; Call(hud, "Orders");
            Assert.IsTrue(source.LabelFocus.ShowAllOrders, "devam");
        }

        [Test]
        public void OrdersButton_HoldsOnlyWhilePressed()
        {
            OpenSource();
            var button = new GameObject("SIRA").AddComponent<UiHoverTarget>();
            button.transform.SetParent(root.transform, false);
            var so = new SerializedObject(hud);
            so.FindProperty("ordersButton").objectReferenceValue = button;
            so.ApplyModifiedPropertiesWithoutUndo();
            var events = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            button.OnPointerEnter(events); Call(hud, "Orders");
            Assert.IsFalse(source.LabelFocus.ShowAllOrders, "üstüne gelmek açmaz");
            button.OnPointerDown(events); Call(hud, "Orders");
            Assert.IsTrue(source.LabelFocus.ShowAllOrders, "basılı");
            button.OnPointerUp(events); Call(hud, "Orders");
            Assert.IsFalse(source.LabelFocus.ShowAllOrders, "bırakıldı");
            button.OnPointerDown(events); Call(hud, "Orders");
            button.OnPointerExit(events); Call(hud, "Orders");
            Assert.IsFalse(source.LabelFocus.ShowAllOrders, "imleç düğmeden kaydı");
        }

        // ---------------------------------------------------------------- token eşliği (Ek5-B0)

        const string LabelPrefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidScreenLabel.prefab";
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";

        static JToken Token(string path) =>
            JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath)).SelectToken(path) ?? throw new AssertionException("token yok: " + path);

        /// <summary>Token'ın sayısı: "yol" sayı, "yol#i" dizinin i'nci öğesi ([kalınlık, renk] çiftinde #0 kalınlık).</summary>
        static float Num(string path)
        {
            int at = path.IndexOf('#');
            return at < 0 ? (float)Token(path) : (float)Token(path.Substring(0, at))[int.Parse(path.Substring(at + 1))];
        }

        /// <summary>Token'ın rengi: "#RRGGBB", {hex, alpha} ya da [kalınlık, renk] çifti; "yol|alfa yolu" alfası ayrı token'da.</summary>
        static Color Ink(string path)
        {
            var parts = path.Split('|');
            var t = Token(parts[0]);
            if (t is JArray pair) t = pair[1];
            Assert.IsTrue(ColorUtility.TryParseHtmlString((string)(t is JObject o ? o["hex"] : t), out var c), path);
            if (t is JObject withAlpha && withAlpha["alpha"] != null) c.a = (float)withAlpha["alpha"];
            if (parts.Length > 1) c.a = Num(parts[1]);
            return c;
        }

        static float[] Expected(string kind, string path) => kind switch
        {
            "n" => new[] { Num(path) },
            "c" => new[] { Ink(path).r, Ink(path).g, Ink(path).b, Ink(path).a },
            _ => Token(path).Select(v => (float)v).ToArray(),
        };

        /// <summary>YAML bloğunun sayısal alanları ("ad: 1.5", "ad: {x: …, y: …}", "ad: {r: …}"); iç düğümler "dış.iç". Nesne bağları atlanır.</summary>
        static Dictionary<string, float[]> Block(string file, string name)
        {
            var lines = File.ReadAllLines(file);
            int at = Array.IndexOf(lines, "  " + name + ":");
            Assert.GreaterOrEqual(at, 0, file + ": " + name + " yok");
            Assert.Less(Array.IndexOf(lines, "  " + name + ":", at + 1), 0, file + ": " + name + " tek olmalı");
            var fields = new Dictionary<string, float[]>();
            string outer = null;
            for (int i = at + 1; i < lines.Length && lines[i].StartsWith("    "); i++)
            {
                bool inner = lines[i].StartsWith("      ");
                var m = Regex.Match(lines[i], @"^\s+(\w+):\s*(.*)$");
                string key = inner ? outer + "." + m.Groups[1].Value : m.Groups[1].Value, value = m.Groups[2].Value;
                if (value.Length == 0) { outer = key; continue; }
                if (value.Contains("fileID")) continue;
                fields[key] = Regex.Matches(value, @"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?").Cast<Match>().Select(x => float.Parse(x.Value, CultureInfo.InvariantCulture)).ToArray();
            }
            return fields;
        }

        static void Same(string what, Dictionary<string, float[]> actual, string root, (string field, string kind, string token)[] map, params string[] untokened)
        {
            var wrong = new List<string>();
            foreach (var (field, kind, token) in map)
            {
                if (!actual.TryGetValue(field, out var a)) { wrong.Add(field + ": alan yok"); continue; }
                string path = string.Join("|", token.Split('|').Select(p => root + p));
                var e = Expected(kind, path);
                if (a.Length != e.Length || a.Where((v, i) => Mathf.Abs(v - e[i]) > 2e-3f).Any())
                    wrong.Add(field + " = " + string.Join(", ", a) + " ≠ " + path + " " + string.Join(", ", e));
            }
            wrong.AddRange(actual.Keys.Except(map.Select(m => m.field)).Except(untokened).Select(f => f + ": token'ı yok"));
            Assert.IsEmpty(wrong, what + "\n" + string.Join("\n", wrong));
        }

        [Test]
        public void LabelPrefab_SteelMatchesTheTokens()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(LabelPrefab);
            Assert.IsTrue(prefab.Steel, "çelik görünüş açık ve dokuları tam");
            Assert.AreSame(DeskTheme.Active.plexMonoBold, prefab.Style.boldFont, "rakam ve damga: unit.boldFont"); Assert.IsNotNull(prefab.Style.boldLightText, "damganın açık yazısının malzemesi");
            Same("RaidScreenLabel.prefab steel ↔ labels.ek5", Block(LabelPrefab, "steel"), "labels.ek5.", new[]
            {
                ("fillColor", "c", "tag.fill"), ("edgeColor", "c", "tag.edge"), ("selectedColor", "c", "tag.edgeSel"), ("shadowColor", "c", "tag.shadow"),
                ("ink", "c", "tag.ink"), ("ink2", "c", "tag.ink2"), ("mute", "c", "tag.mute"), ("ok", "c", "tag.ok"), ("ai", "c", "tag.ai"), ("obj", "c", "tag.obj"),
                ("civ", "c", "tag.civ"), ("copyInk", "c", "place.kinds.copy"), ("copyEdge", "c", "place.copyEdge"), ("orderInk", "c", "order.ink"), ("orderGlowColor", "c", "order.glow"), ("damageGlowColor", "c", "damage.glow"),
                ("guideColor", "c", "guide.fill"), ("guideInk", "c", "guide.ink"),
                ("shadowLinearK", "n", "tag.shadowLinearK"), ("glowLinearK", "n", "order.glowLinearK"), ("damageGlowLinearK", "n", "damage.glowLinearK"), ("doneLinearK", "n", "order.doneLinearK"),
                ("unitFill", "c", "unit.fill|unit.fillAlpha"), ("teamColor", "c", "unit.team"), ("machineColor", "c", "unit.machine"), ("unitEmpty", "c", "unit.empty"), ("unitShield", "c", "unit.shield"),
                ("unitHeight", "n", "unit.heightPx"), ("unitPip", "n", "unit.pipPx"), ("unitPipGap", "n", "unit.pipGapPx"), ("unitPipStroke", "n", "unit.pipStrokePx"), ("unitPad", "n", "unit.padPx"),
                ("unitTail", "n", "unit.tailPx"), ("unitLine", "n", "unit.linePx"), ("unitArmor", "v", "unit.armorPx"), ("unitArmorWidth", "n", "unit.armorWidthPx"), ("unitLoadPixels", "n", "unit.loadPx"), ("unitLoadWidth", "n", "unit.loadWidthPx"),
                ("height", "n", "tag.heightPx"), ("edgeMargin", "n", "edgeMarginPx"), ("shadowMargin", "n", "tag.shadowMarginPx"), ("shadowOffsetY", "n", "tag.shadowOffsetYPx"),
                ("leadPixels", "n", "tag.leadPx"), ("leadBaseline", "n", "tag.leadBaselinePx"), ("leadCenter", "n", "tag.leadCenterPx"), ("leadWidth", "n", "tag.leadWidthPx"), ("iconCenter", "n", "tag.iconCenterPx"),
                ("iconPixels", "n", "tag.iconPx"), ("padLeft", "n", "tag.padLeftPx"), ("inset", "n", "tag.insetPx"),
                ("tail", "n", "tag.tailPx"), ("pip", "n", "tag.pipPx"), ("pipGap", "n", "tag.pipGapPx"), ("pipAfter", "n", "tag.pipAfterPx"),
                ("armorWidth", "n", "tag.armorWidthPx"), ("armor", "v", "tag.armorPx"), ("armorDrop", "n", "tag.armorDropPx"),
                ("loadWidth", "n", "tag.loadWidthPx"), ("loadCenter", "n", "tag.loadCenterPx"), ("loadPixels", "n", "tag.loadPx"), ("nameGap", "n", "tag.nameGapPx"),
                ("placePixels", "n", "place.fontPx"), ("letterSpacing", "n", "place.letterSpacingPx"), ("placePad", "n", "place.padPx"),
                ("placeIcon", "n", "place.iconWidthPx"), ("placeIconCenter", "n", "place.iconCenterPx"), ("placePip", "n", "place.pipPx"), ("placePipStep", "n", "place.pipStepPx"),
                ("placePipLead", "n", "place.pipLeadPx"), ("placeBaseline", "n", "place.baselinePx"),
                ("orderBox", "n", "order.boxPx"), ("orderPixels", "n", "order.fontPx"), ("orderBaseline", "n", "order.baselinePx"), ("orderShadowMargin", "n", "order.shadowMarginPx"),
                ("orderGlowMargin", "n", "order.glowMarginPx"), ("strike", "v", "order.strikeXPx"), ("strikeY", "n", "order.strikeYPx"), ("strikeWidth", "n", "order.strikeWidthPx"),
                ("doneBoxAlpha", "n", "order.doneBoxAlpha"), ("doneTextAlpha", "n", "order.doneTextAlpha"), ("orderLift", "n", "order.liftPx"), ("orderSide", "n", "order.sidePx"),
                ("labelGap", "n", "order.labelGapPx"), ("damageBox", "v", "damage.boxPx"), ("damageOffset", "v", "damage.offsetPx"), ("damagePixels", "n", "damage.fontPx"),
                ("damageBaseline", "n", "damage.baselinePx"), ("damageGlowMargin", "n", "damage.glowMarginPx"),
                ("damageFill", "c", "damage.fill"), ("damageInk", "c", "damage.ink"), ("damageFrame", "c", "damage.frame"), ("damageFramePixels", "n", "damage.framePx"), ("damageSeconds", "n", "damage.seconds"),
                ("damagePopSeconds", "n", "damage.popSeconds"), ("damageSettleSeconds", "n", "damage.settleSeconds"), ("damageFadeSeconds", "n", "damage.fadeSeconds"), ("damageStart", "n", "damage.start"), ("damagePeak", "n", "damage.peak"),
                ("damageRise", "n", "damage.risePx"),
                ("guideHeight", "n", "guide.heightPx"), ("guidePad", "n", "guide.padPx"), ("guidePixels", "n", "guide.fontPx"), ("guideSpacing", "n", "guide.letterSpacingPx"),
                ("guideBaseline", "n", "guide.baselinePx"), ("guideOffset", "v", "guide.offsetPx"),
            }, "steel");
        }

        [Test]
        public void IntentLayer_LookMatchesTheTokens() =>
            Same("Baskin RaidIntentLayer.look ↔ intents.ek5", Block(RaidScene, "look"), "intents.ek5.", new[]
            {
                ("attack.color", "c", "attack.color"), ("attack.edge", "c", "attack.edge"), ("attack.halfPixels", "v", "attack.halfPx"), ("attack.headPixels", "n", "attack.headPx"), ("attack.headHalf", "n", "attack.headHalfPx"), ("attack.headEdge", "n", "attack.headEdgePx"),
                ("attack.trimStart", "n", "attack.trimStartPx"), ("attack.trimEnd", "n", "attack.trimEndPx"), ("attack.minLength", "n", "attack.minPx"), ("attack.flatScale", "v", "attack.flatScale"), ("attack.pointHeight", "n", "attack.pointHeight"),
                ("push.color", "c", "push.color"), ("push.edge", "c", "push.edge"), ("push.halfPixels", "v", "push.halfPx"), ("push.headPixels", "n", "push.headPx"), ("push.headHalf", "n", "push.headHalfPx"), ("push.headEdge", "n", "push.headEdgePx"),
                ("push.trimStart", "n", "push.trimStartPx"), ("push.trimEnd", "n", "push.trimEndPx"), ("push.minLength", "n", "push.minPx"), ("push.flatScale", "v", "push.flatScale"), ("push.pointHeight", "n", "push.pointHeight"),
                ("shield.underPixels", "n", "shield.under#0"), ("shield.under", "c", "shield.under|shield.underAlpha"), ("shield.linePixels", "n", "shield.line#0"), ("shield.line", "c", "shield.line"),
                ("shield.headPixels", "n", "shield.headPx"), ("shield.headLead", "n", "shield.headLeadPx"),
                ("copy.step", "n", "copy.dotStepPx"), ("copy.outer", "n", "copy.dotOuterPx"), ("copy.inner", "n", "copy.dotInnerPx"), ("copy.under", "c", "copy.under"), ("copy.color", "c", "copy.color"),
                ("copy.headPixels", "v", "copy.headPx"), ("copy.headLead", "v", "copy.headLeadPx"),
                ("headAngle", "n", "headAngleRad"), ("trimStart", "n", "trimStartPx"), ("trimEnd", "n", "trimEndPx"), ("startHeight", "n", "startHeight"), ("endHeight", "n", "endHeight"), ("pointHeight", "n", "pointHeight"),
                ("curvePixels", "n", "curvePx"), ("segments", "n", "segments"), ("curveDrone", "n", "curve.drone"), ("curveMortar", "n", "curve.mortar"), ("curveOther", "n", "curve.other"),
                ("fadedAlpha", "n", "fadedAlpha"), ("fadedLinearK", "n", "fadedLinearK"), ("fadedUnderLinearK", "n", "fadedUnderLinearK"), ("fadedUnitHeadLinearK", "n", "fadedUnitHeadLinearK"), ("beamGlowLinearK", "n", "beamGlowLinearK"), ("beamPixels", "n", "beam#0"), ("beam", "c", "beam|beamAlpha"), ("beamGlow", "c", "beamGlow"), ("beamGlowPixels", "n", "beamGlowBlurPx"),
                ("cancel", "c", "cancel"), ("cancelPixels", "n", "cancel#0"), ("cancelHalf", "n", "cancelHalfPx"), ("cancelDash", "n", "cancelDashPx#0"), ("cancelGap", "n", "cancelDashPx#1"), ("feather", "n", "featherPx"),
            });

        /// <summary>Her çapa token'ının sahnede alanı, her alanın token'ı var (…Px kayma, …Height yükseklik; eşleme token'ların adından).</summary>
        [Test]
        public void LabelPlacement_MatchesTheTokens()
        {
            var map = ((JObject)Token("labels.ek5.anchors")).Properties().Select(p => p.Name).Where(n => !n.StartsWith("_"))
                .Select(n => n.EndsWith("Px") ? (n.Substring(0, n.Length - 2), "v", n) : (n, "n", n)).ToArray();
            Assert.Greater(map.Length, 11, "çapa token'ları");
            Same("Baskin RaidBoard3D.labelPlacement ↔ labels.ek5.anchors", Block(RaidScene, "labelPlacement"), "labels.ek5.anchors.", map);
        }

        /// <summary>Ek5-D2b: her makine türünün tepesi tasarımın TOP'undan (sa8.js; sayılar elle), tür simgesi sa8.js'in MICO'sundan. Yeni modeli (SonSalter_BaskinYenileme)
        /// tasarımın tepesine 3 px'ten yakın kalan bakım robotu, havan, çoğaltıcı ve montajcıda tepe modelden: gerçek boy + (3 + 22 − 7) / 81,25
        /// (<c>RaidLabelVisibilityTests.LabelAnchors_ClearTheRealModels</c>).</summary>
        [Test]
        public void EveryMachineType_HasTheDesignsTopAndIcon()
        {
            var top = new RaidLabelPlacement();
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            var expected = new Dictionary<string, (float top, string icon)>
            {
                ["bakim"] = (1.34f, "wrench"), ["dron"] = (1.18f, "drone"), ["zdron"] = (1.2f, "armor"), ["kalkan"] = (1.2f, "shield"), ["kirag"] = (1.18f, "frost"), ["itki"] = (1.18f, "drone"),
                ["havan"] = (1.09f, "mortar"), ["alev"] = (1.05f, "flame"), ["bomba"] = (1.05f, "bomb"), ["cogalt"] = (1.26f, "copy"), ["kilit"] = (1.05f, "lock"), ["muhur"] = (1.05f, "seal"),
                ["tampon"] = (1.05f, "buffer"), ["montaj"] = (1.17f, "gear"), ["capa"] = (1.05f, "anchor"),
            };
            CollectionAssert.AreEquivalent(Baskin.UnitTypes.Where(p => p.Value.Side == 'e').Select(p => p.Key), expected.Keys, "her makine türü");
            foreach (var (type, want) in expected.Select(p => (p.Key, p.Value)))
            {
                Assert.AreEqual(want.top, top.MachineTop(type), 1e-4f, type + " tepesi");
                Assert.AreEqual((string)Token("labels.ek5.unity.glyphs." + want.icon), AssetDatabase.GetAssetPath(lib.Glyph(type)), type + " simgesi");
            }
        }
    }
}
