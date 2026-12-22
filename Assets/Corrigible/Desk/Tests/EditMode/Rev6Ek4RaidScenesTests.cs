using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E5 adım B1, Ek 5 · Ek5-A8a (raporlar/plan/E5_Ek5_plan.md §2 "Ek5-A8"): baskın kartlarının senaryo yükleyicisi
    /// (<see cref="Rev6Ek4RaidScenes"/>) Baskin sahnesinde, GameController'sız (<c>FacilityRaidSceneTests</c>'in WithLive yolu: oturum fikstür
    /// simülasyonuyla, <c>OpenFacilityForValidation</c>). Her kartta yükleyicinin denetimi sapmasız (tasarımın kare listeleri = tahta), tek oda
    /// (kanadın saldırı odası) ve sunum yayımlanır; saldırı kartlarında Ek 5'in odası kare kare (yedi blok, dört köprü, kanal E3–F3, soğutma,
    /// üç telsiz istasyonu, iki kopya, kasa D2, vana H1, kapı D8/E8; ekip ve makineler). Kartın özel durumu ayrıca: köpek ve yürüyüş yolu (R02), EMP (R03),
    /// tur 3 ve G7'nin istasyonu (R05), açık ve boş kasa, ÇIKIŞ ve dört UYANDI (R06), kaçış ve yük (R07), kapıdaki ikili, Quinn ve
    /// onay (R08), kapıdaki ekibin çıkışı ve sonuç kartı (R09), savunma, istasyon ve GELDİ (R10). Düzenleme modunda eşzamanlı. Boş sahne açıkken koşar.
    /// </summary>
    public class Rev6Ek4RaidScenesTests
    {
        static void WithLive(System.Action<LiveRaidDataSource> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                body(live);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static IEnumerable<string> Cards => Rev6Ek4RaidScenes.CardIds;

        /// <summary>Tahtanın uyanma kaydı (UYANDI / GELDİ etiketleri; RaidBoard3D'nin özel alanı).</summary>
        static Dictionary<int, int> Woke(LiveRaidDataSource live) =>
            (Dictionary<int, int>)typeof(Corrigible.Game.Raid.RaidBoard3D).GetField("woke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(live.Board);

        static Baskin.Unit Mate(Baskin.BState B, char letter) => B.Units.Single(u => Baskin.IsSpecialist(u) && Rev6Ek4RaidScenes.Is(u, letter));

        /// <summary>Kayıt 28: tasarım harfinin (T, E, A) seçim anahtarı (cep sırası '1'–'3', <see cref="Baskin.UnitKey"/>).</summary>
        static char Key(Baskin.BState B, char letter) => Baskin.UnitKey(B, Mate(B, letter));

        [TestCaseSource(nameof(Cards))]
        public void Card_LaysTheDesignBoard(string card)
        {
            var s = Rev6Ek4RaidScenes.SpecOf(card);
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, card);
                Debug.Log(r.Summary + "\n" + r.Text);
                Assert.IsEmpty(r.Hard, r.Text);
                var B = live.State;
                Assert.IsNotNull(B.Room, "tesis odası");
                Assert.IsTrue(Baskin.IsAttackRoom(B), "tek oda: kanadın saldırı odası");
                Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
                Assert.AreEqual(s.Region, B.Params.Region, "bölge");
                Assert.IsNotNull(live.Current, "sunum yayımlandı");
                Assert.IsFalse(live.Current.Finished, "kart açılışta sonuç kartında değil");
                int labelled = s.Machines.Count(m => m.Label != null);
                Assert.AreEqual(labelled, Woke(live).Count, "UYANDI / GELDİ etiketleri");
                // Tasarımın R kareleri bölge kuralını (VERITY'nin söndürme bulutu) çizmez: fikstürde olay kapalı, işaret yok (Ek4-V174)
                Assert.IsNull(B.Ev, "bölge olayı kapalı");
                Assert.IsEmpty(Baskin.Hazards(B).Marks, "olay işareti yok");
                if (!s.Defense) AssertTheEk5Room(live, s);
                AssertTeamAndMachines(B, s);
                switch (card)
                {
                    case "R04":
                        // Ek5-D7a: kartın anı (Moment, Play'de) dronun atışını Walter'ın karesine ve 1 hasara çevirir; öbür efektler aynı
                        var shooter = B.Units.Single(u => u.Side == 'e' && u.Order == s.Machines.Single(m => m.Active).Order);
                        var walter = Baskin.UnitAt(B, s.Hit.Value.U, s.Hit.Value.V);
                        Assert.AreEqual((Mate(B, 'E'), 3), (walter, walter.Hp), "vurulan Walter, darbeden sonra 3 can");
                        walter.Hp++;
                        var before = B.Clone(); var machines = RaidFieldLogText.Open(B, Baskin.Intents(B));
                        Assert.IsTrue(Baskin.EndTurn(B));
                        Rev6Ek4RaidScenes.StageHit(B, shooter, walter);
                        int at = B.FxList.FindIndex(f => f.K == "dmg" && f.Unit == walter.Id);
                        Assert.AreEqual((1, 3), (B.FxList.Count(f => f.K == "dmg" && f.Unit == walter.Id), walter.Hp));
                        Assert.AreEqual(("attack", shooter.Id, 4, 3), (B.FxList[at - 1].K, B.FxList[at - 1].Unit, B.FxList[at - 1].X, B.FxList[at - 1].Y), "darbeden önce dronun atışı, E5'e");
                        // Ek5-E9: o anda saha günlüğü (states7.js R04 log). Tasarımın havanı bizde bölgenin imza makinesi: satırda onun adı (Rev6-S37)
                        for (int i = 0; i <= at; i++) RaidFieldLogText.Play(machines, B.FxList, i, before, (x, y) => FacilityRaidText.Cell(B.Room.Index, x, y));
                        CollectionAssert.AreEqual(new[] { "2 · DRON → Walter −1", "1 · ROBOT · iptal", "3 · ZIRHLI DRON · sırada" }, RaidFieldLogText.Phase(machines).Lines.Select(l => l.Text));
                        break;
                    case "R02":
                        Assert.IsTrue(live.Current.Team.Any(t => t.Dog), "köpeğin kartı");
                        // Kayıt 28: seçim anahtarı cep sırası (Baskin.UnitKey); tasarımın T'si 1. cep
                        live.Select(Key(B, 'T'));
                        live.Hover(new Vector2Int(5, 3));
                        Assert.AreEqual(Key(B, 'T'), live.Selected);
                        Assert.AreEqual(new Vector2Int(5, 3), live.Current.MovePath.LastOrDefault(), "F5'e yürüyüş yolu (E7 → E6 → E5 → F5)");
                        break;
                    case "R03":
                        live.Select(Key(B, 'E'));
                        live.Arm();
                        Assert.IsTrue(live.Current.AbilityArmed, "EMP kurulu");
                        // Ek5-D7a: kartın anı; robotun okunda çarpı, hedefinde targetX, öbür niyetler sürer. Sunum: Core'un niyeti durur
                        live.Hover(new Vector2Int(5, 4));
                        Run(Rev6Ek4RaidScenes.Moment(live, card));
                        foreach (var i in Baskin.Intents(B).Where(i => !i.Held)) // hedefi olmayan makinenin oku yok (kayıt 27)
                            Assert.AreEqual((i.Order == 1, false), (Arrow(live, i.Unit).Cancel, Arrow(live, i.Unit).Faded), "№" + i.Order + " iptal");
                        IEnumerable<(int, int)> Marked(RaidDesignMarkLayer.Kind kind) => live.Board.DesignLayer.Shown.Where(m => m.kind == kind).Select(m => (m.x, m.y));
                        CollectionAssert.AreEqual(new[] { (5, 3) }, Marked(RaidDesignMarkLayer.Kind.TargetX), "targetX F5: boş E4'e vurulmaz (kayıt 27), robot yanındaki Agnes'e döner");
                        // Ek5-D7b: parantezler de fikstürden (states7.js bracketHot F4, brackets G6); Core'un EMP hedefleri (düz hat, 2–5 kare) karede yok
                        CollectionAssert.AreEqual(new[] { (5, 4) }, Marked(RaidDesignMarkLayer.Kind.BracketHot), "sıcak parantez F4");
                        CollectionAssert.AreEqual(new[] { (6, 2) }, Marked(RaidDesignMarkLayer.Kind.Brackets), "köşe parantezi G6");
                        // Sonraki yayın oyunun kendi hedeflerine döner
                        live.Hover(new Vector2Int(4, 0));
                        CollectionAssert.AreEquivalent(Baskin.Targets(B, Mate(B, 'E')).Select(t => (t.X, t.Y)),
                            Marked(RaidDesignMarkLayer.Kind.Brackets).Concat(Marked(RaidDesignMarkLayer.Kind.BracketHot)), "oyunun EMP hedefleri");
                        break;
                    case "R05":
                        // Ek 5: oda geçişi yok (Ek 4'ün R05 kayması kalktı); tur 3, Alt ve G7'nin telsiz istasyonu kare adımında (Ek5-A8b)
                        Assert.IsFalse(live.Current.Locked, "HUD açık");
                        Assert.AreEqual(3, B.Turn, "tur 3");
                        Assert.AreEqual(Baskin.StationKind, Baskin.CellAt(B, 6, 1).O?.K, "G7'de telsiz istasyonu");
                        live.Hover(new Vector2Int(6, 1));
                        break;
                    case "R06":
                        Assert.IsTrue(B.Escape, "kaçış");
                        Assert.IsEmpty(Baskin.TargetsLeft(B), "kasa açık ve boş");
                        Assert.AreEqual(Mate(B, 'E').Id, B.Carrier, "yük Walter'da");
                        Assert.IsTrue(live.Current.Escaping);
                        Assert.AreEqual(4, Woke(live).Count, "4 MAKİNE UYANDI");
                        StringAssert.StartsWith(live.Board.Kit.exitDoor.name, live.Board.EntryDoor.name, "kapı ÇIKIŞ");
                        break;
                    case "R07":
                        Assert.IsTrue(B.Escape, "kaçış");
                        Assert.IsEmpty(Baskin.TargetsLeft(B), "kasa açık");
                        Assert.AreEqual(Mate(B, 'E').Id, B.Carrier, "yük Walter'da");
                        Assert.IsTrue(live.Current.Escaping);
                        break;
                    case "R08":
                    {
                        Assert.IsTrue(Baskin.IsFinalExit(B), "kaçış: tesisin çıkışı");
                        Assert.AreEqual(8, B.Turn, "tasarımın turu");
                        // Walter (yük) E8'de, Agnes D8'de kapı karesinde, çıkmamış (S7 c'de oyunda oluşmayan an, Ek5-V42); Quinn B5'te, bu tur kapıya varamaz
                        var reach = Baskin.DoorReach(B).ToDictionary(t => t.Unit, t => t.State);
                        Assert.AreEqual(Baskin.DoorReachState.AtDoor, reach[Mate(B, 'E').Id], "Walter kapıda");
                        Assert.AreEqual(Baskin.DoorReachState.AtDoor, reach[Mate(B, 'T').Id], "Agnes kapıda");
                        Assert.AreEqual(Baskin.DoorReachState.Cannot, reach[Mate(B, 'A').Id], "Quinn kapıya uzak");
                        // Tasarımın AB.A({ mv: 'used' })'u: Quinn'in hareketi kullanıldı, seçilince yürüyüş alanı çizilmez (hl'de walk yok)
                        Assert.IsFalse(Baskin.CanMove(B, Mate(B, 'A')), "Quinn'in hareketi kullanıldı");
                        live.Select(Key(B, 'A'));
                        Assert.AreEqual(Key(B, 'A'), live.Selected, "Quinn seçili");
                        Assert.IsEmpty(live.Current.Moves, "Quinn'in yürüyüş alanı yok");
                        live.EndTurn();
                        Assert.IsTrue(live.Current.EndConfirm, "hakkı duran uzmanların onayı");
                        Assert.IsNotEmpty(live.Current.Unused, "onayın satırları");
                        Assert.IsFalse(live.Current.Unused.Single(u => u.Letter == Key(B, 'A')).Move, "Quinn'in hareketi kullanıldı");
                        live.Cancel();
                        break;
                    }
                    case "R09":
                    {
                        Assert.IsTrue(Baskin.IsFinalExit(B), "kaçış: tesisin çıkışı");
                        // Kapıdaki ekip (Agnes D8, Walter E8 yüklü, Quinn D7) Ek5-S7 (c) ile çıkar: kapıdaki EnterGate, Quinn kapıya basar
                        var exit = Rev6Ek4RaidScenes.ExitAtTheDoor(live, 5f);
                        for (int guard = 0; guard < 64 && exit.MoveNext(); guard++) { }
                        Assert.IsTrue(B.Units.Where(Baskin.IsSpecialist).All(u => u.Out && !u.Dead), "ekip kapıdan çıktı");
                        Assert.AreEqual("won", B.Phase, "baskın kazanıldı");
                        Assert.IsTrue(live.Current.Finished, "sonuç kartı");
                        Assert.IsTrue(live.Current.Success, "sektör geri alındı");
                        break;
                    }
                    case "R10":
                        Assert.IsTrue(Baskin.IsDefense(B), "savunma");
                        Assert.AreEqual(2, FacilityDefenseRaidText.IncomingTiles(B).Count, "GELİYOR · +1 TUR");
                        // Tasarımın 3/4 canlı rölesi oyunda 1 can yitirmiş telsiz istasyonudur
                        Assert.AreEqual(1, Baskin.Stations(B).Count(st => st.O.Max - st.O.Hp == 1), "hasarlı istasyon");
                        Assert.AreEqual(2, B.Spawns.Count, "GELDİ makinelerinin halkaları");
                        Assert.IsTrue(live.Current.Defense);
                        break;
                }
            });
        }

        static string Sq(int x, int y) => Rev6Ek4RaidScenes.Sq(x, y);
        static RaidIntentLayer.Arrow Arrow(LiveRaidDataSource live, int unit) => live.Board.IntentLayer[live.Board.IntentOverlay[unit]];
        static void Run(System.Collections.IEnumerator steps) { for (int guard = 0; steps.MoveNext(); guard++) Assert.Less(guard, 64, "bitmedi"); }

        static HashSet<(int, int)> CellsWhere(Baskin.BState B, System.Func<Baskin.Cell, bool> has)
        {
            var set = new HashSet<(int, int)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (has(B.Cells[y, x])) set.Add((x, y));
            return set;
        }

        static string Names(IEnumerable<(int x, int y)> cells) => string.Join(" ", cells.OrderBy(p => p.y).ThenBy(p => p.x).Select(p => Sq(p.x, p.y)));

        /// <summary>
        /// Ek 5'in odası (states7.js :11–21 <c>ROOM</c>, PROMPT §3.1), tasarımdan bağımsız sabit listeyle: yedi veri bloğu A2 B2 G3 G2 C5 D5 C6,
        /// dört köprü (A2–B2, C5–D5, C5–C6, G3–G2; tahtada ve sunumda), kanal E3–F3, soğutma F6, üç telsiz istasyonu B1 B6 G7, iki kopya A4 H5, kasa D2 (açık
        /// kasada boş), ana vana H1, tek kapı D8/E8; menfez ve iç kepenk yok (Ek5-S71 b), ileri geçit yok.
        /// </summary>
        static void AssertTheEk5Room(LiveRaidDataSource live, Rev6Ek4RaidScenes.Spec s)
        {
            var B = live.State;
            var walls = new HashSet<(int, int)> { (0, 6), (1, 6), (6, 5), (6, 6), (2, 3), (3, 3), (2, 2) };
            var gotWalls = CellsWhere(B, c => c.T == "wall");
            Assert.IsTrue(gotWalls.SetEquals(walls), "yedi veri bloğu: " + Names(gotWalls));
            int pairs = walls.Count(p => walls.Contains((p.Item1 + 1, p.Item2))) + walls.Count(p => walls.Contains((p.Item1, p.Item2 + 1)));
            Assert.AreEqual(4, pairs, "dört köprü (bitişik blok çifti)");
            int bridges = live.Board.GetComponentsInChildren<RaidTileSkin>(true)
                .Sum(t => new[] { RaidTileMask.E, RaidTileMask.N }.Count(bit => t.Bridge(bit) != null && t.Bridge(bit).gameObject.activeSelf));
            Assert.AreEqual(4, bridges, "sunumda dört köprü");
            var cables = CellsWhere(B, c => c.T == "cable");
            Assert.IsTrue(cables.SetEquals(new[] { (4, 5), (5, 5) }), "kanal E3–F3: " + Names(cables));
            Assert.IsEmpty(CellsWhere(B, c => c.Vent != 0), "menfez yok (Ek5-S71 b)");
            Assert.IsEmpty(CellsWhere(B, c => c.Shutter), "iç kepenk yok (Ek5-S71 b)");
            HashSet<(int, int)> Of(string k) => CellsWhere(B, c => c.O?.K == k);
            Assert.IsTrue(Of("cool").SetEquals(new[] { (5, 2) }), "soğutma F6: " + Names(Of("cool")));
            Assert.IsTrue(Of(Baskin.StationKind).SetEquals(new[] { (1, 7), (1, 2), (6, 1) }), "üç telsiz istasyonu B1 B6 G7: " + Names(Of(Baskin.StationKind)));
            Assert.IsTrue(Of("spawner").SetEquals(new[] { (0, 4), (7, 3) }), "iki kopya A4 H5: " + Names(Of("spawner")));
            Assert.IsTrue(Of("vana").SetEquals(new[] { (7, 7) }), "ana vana H1 (Ek5-S9 a): " + Names(Of("vana")));
            var vault = CellsWhere(B, c => c.O != null && Baskin.IsTarget(c.O.K));
            if (s.CrateOpen) Assert.IsEmpty(vault, "kasa D2 açık ve boş");
            else Assert.IsTrue(vault.SetEquals(new[] { (3, 6) }), "kasa D2: " + Names(vault));
            int objects = CellsWhere(B, c => c.O != null).Count;
            Assert.AreEqual(s.CrateOpen ? 7 : 8, objects, "nesne sayısı (soğutma, üç istasyon, iki kopya, vana" + (s.CrateOpen ? ")" : ", kasa)"));
            var door = B.Room.West.Select(p => (p.X, p.Y)).ToList();
            Assert.IsTrue(new HashSet<(int, int)>(door).SetEquals(new[] { (3, 0), (4, 0) }), "tek kapı D8/E8: " + Names(door));
            Assert.IsTrue(new HashSet<(int, int)>(B.Exits.Select(p => (p.X, p.Y))).SetEquals(door), "kapı tahtanın girişi");
            if (B.Escape) Assert.IsTrue(new HashSet<(int, int)>(Baskin.GateTiles(B).Select(p => (p.X, p.Y))).SetEquals(door), "kaçışta kapı çıkış");
            else Assert.IsEmpty(Baskin.GateTiles(B), "kaçıştan önce kapıya basmak çıkarmaz (Ek5-S7 c)");
        }

        /// <summary>Ekip ve makineler kare kare (kartın tasarım durumu): uzmanın karesi, canı, "oynadı"sı (Ek5-V16) ve yükü; makinenin karesi,
        /// türü (Rev6-S37), canı ve bayrak sırası; tahtada fazla makine yok.</summary>
        static void AssertTeamAndMachines(Baskin.BState B, Rev6Ek4RaidScenes.Spec s)
        {
            foreach (var m in s.Team)
            {
                var u = Mate(B, m.Letter);
                Assert.IsTrue(Baskin.OnBoard(u), m.Letter + " tahtada");
                Assert.AreEqual((m.U, m.V), (u.X, u.Y), m.Letter + " karesi " + Sq(m.U, m.V) + ", tahtada " + Sq(u.X, u.Y));
                Assert.AreEqual(m.Max - m.Hp, u.Max - u.Hp, m.Letter + " canı");
                if (m.Played) Assert.IsTrue(u.Moved && u.Acted, m.Letter + " oynadı");
                else Assert.AreEqual((m.Moved, m.Acted), (u.Moved, u.Acted), m.Letter + " hareket ve yetenek");
                if (m.Load) Assert.AreEqual(u.Id, B.Carrier, m.Letter + " yükte");
            }
            var machines = B.Units.Where(u => u.Side == 'e' && Baskin.OnBoard(u)).ToList();
            Assert.AreEqual(s.Machines.Count, machines.Count, "makine sayısı");
            foreach (var m in s.Machines)
            {
                var u = machines.SingleOrDefault(x => x.X == m.U && x.Y == m.V);
                Assert.IsNotNull(u, m.Design + " " + Sq(m.U, m.V));
                Assert.AreEqual(Rev6Ek4RaidScenes.TypeOf(m.Design, B), u.Type, m.Design + " " + Sq(m.U, m.V) + " türü");
                Assert.AreEqual(m.Max - m.Hp, u.Max - u.Hp, m.Design + " " + Sq(m.U, m.V) + " canı");
                Assert.AreEqual(m.Order, u.Order, m.Design + " " + Sq(m.U, m.V) + " sırası");
                Assert.AreEqual(m.ToU >= 0, u.Intent != null, m.Design + " " + Sq(m.U, m.V) + " niyeti");
            }
        }

        /// <summary>
        /// Ek 5'in odasında pano ve anten yok (donanım ana vana H1, Ek5-S9 a). Ortadaki uzun parça testi o türleri yine ölçsün diye vana
        /// bellekte o türe çevrilir ve tahta yeniden kurulur (<c>ResetBoard</c>; sahne kaydedilmez).
        /// </summary>
        static void SwapDevice(LiveRaidDataSource live, string kind)
        {
            var B = live.State;
            var o = Enumerable.Range(0, Baskin.N * Baskin.N).Select(k => Baskin.CellAt(B, k % Baskin.N, k / Baskin.N).O).Single(x => x?.K == "vana");
            o.K = kind;
            typeof(RaidDataSource).GetMethod("ResetBoard", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Baskin.BState) }, null)
                .Invoke(live, new object[] { B });
        }

        static readonly Color GreenLamp = new Color(0.2745098f, 1f, 0.5490196f), AmberLamp = new Color(1f, 0.7019608f, 0.2784314f);

        /// <summary>Kapının lamba rengi (tasarımın #46FF8C / #FFB347; glTF taban rengi) malzemelerinden biri mi.</summary>
        static bool HasLamp(GameObject door, Color c) => door.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
            .Any(m => m != null && m.HasProperty("_BaseColor") && Mathf.Abs(m.GetColor("_BaseColor").r - c.r) < 2e-3f
                      && Mathf.Abs(m.GetColor("_BaseColor").g - c.g) < 2e-3f && Mathf.Abs(m.GetColor("_BaseColor").b - c.b) < 2e-3f);

        static Bounds RenderBounds(GameObject go) =>
            go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });

        /// <summary>
        /// Ek 4 · E5 B4 (Ek4-V190, V191, V200), Ek 5 · Ek5-A8a: odanın tek kapısı kuzeyde D8/E8 (Ek5-V12). Kaçıştan önce (R01) kitin GİRİŞ
        /// kapısı (sarı lamba), kaçışta (R07, R08, R09) kitin ÇIKIŞ kapısı (kapi_cikis, yeşil lamba); ölçek 1 (giriş odası yok), kenardan 0,42
        /// dışarıda (Ek5-C4, states7.js z −0,42), yaw 0, kenara paralel (kuzey kapısı x boyunca), ön yüzü ızgaranın kenarından 0,23 dışarıda.
        /// İleri geçit yok. Savunma (R10): kapı modeli yok.
        /// </summary>
        [TestCase("R01")]
        [TestCase("R07")]
        [TestCase("R08")]
        [TestCase("R09")]
        [TestCase("R10")]
        public void Doors_FollowTheRoomEscapeAndDefense(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var B = live.State;
                var board = live.Board;
                var kit = board.Kit;
                if (card == "R10")
                {
                    Assert.IsTrue(Baskin.IsDefense(B));
                    Assert.IsNull(board.EntryDoor, "savunmada kapı modeli yok (tasarımın R10'u)");
                    return;
                }
                Assert.AreEqual("weu", kit.id, "VERITY kiti");
                Assert.IsTrue(kit.designDoorPose, "GLB kapılarının yeri");
                Assert.AreEqual(RoomType.Target, B.Room.Type, "saldırı odası");
                bool exit = card != "R01";
                Assert.AreEqual(exit, B.Escape, "kaçış");
                var door = board.EntryDoor;
                Assert.IsNotNull(door, "odanın kapısı");
                var prefab = exit ? kit.exitDoor : kit.entryDoor;
                StringAssert.StartsWith(prefab.name, door.name, exit ? "ÇIKIŞ kapısı" : "GİRİŞ kapısı");
                Assert.AreEqual(exit, HasLamp(door, GreenLamp), "yeşil lamba yalnız ÇIKIŞ'ta");
                Assert.AreEqual(!exit, HasLamp(door, AmberLamp), "sarı lamba GİRİŞ'te");
                var pose = RaidBoard3D.DoorPose(B.Exits, kit).Value;
                Assert.Less(Vector3.Distance(pose.at, door.transform.position), 1e-4f, "kapının yeri");
                Assert.AreEqual(0f, Mathf.DeltaAngle(pose.yaw, door.transform.eulerAngles.y), 1e-3f, "kapının yaw'ı (kuzey kenarı 0)");
                Assert.Less(Vector3.Distance(prefab.transform.localScale, door.transform.localScale), 1e-4f, "ölçek 1");
                var dir = RaidBoard3D.GateDirection(B.Exits);
                Assert.AreEqual(Vector3.forward, dir, "kapı kuzey kenarında (D8/E8)");
                var edge = RaidBoard3D.W(3.5f, 3.5f) + new Vector3(dir.x, 0, dir.z) * 4f;
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, door.transform.eulerAngles.y), 1e-3f, "kuzey kapısı yaw 0");
                Assert.AreEqual(0.42f, Vector3.Dot(door.transform.position - edge, dir), 1e-4f, "kenardan 0,42 dışarıda (states7.js DOOR z −0,42)");
                var b = RenderBounds(door);
                Assert.AreEqual(0.23f, b.min.z - edge.z, 0.005f, "ön yüz kenardan 0,23 dışarıda");
                Assert.Greater(b.size.x, b.size.z, "kuzey kapısı kenar boyunca (x)");
            });
        }

        /// <summary>
        /// Ek 4 · E5 B4 düzeltmesi: kaçış odanın ortasında başlayınca (oyunda hedef kırılınca, kasa açılınca) giriş kapısı ÇIKIŞ'a döner,
        /// kaçış kalkarsa GİRİŞ'e; tahta yeniden kurulmaz (Sync durumu yalnız okur). Durum burada test için çevrilir.
        /// </summary>
        [Test]
        public void ExitDoor_SwapsWhenEscapeStartsMidRoom()
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, "R07");
                var B = live.State;
                var board = live.Board;
                var kit = board.Kit;
                Assert.IsTrue(B.Escape);
                StringAssert.StartsWith(kit.exitDoor.name, board.EntryDoor.name);
                B.Escape = false;
                board.Sync(B, new RaidBoard3D.Marks());
                StringAssert.StartsWith(kit.entryDoor.name, board.EntryDoor.name, "kaçıştan önce GİRİŞ");
                Assert.IsTrue(HasLamp(board.EntryDoor, AmberLamp));
                var before = board.EntryDoor;
                board.Sync(B, new RaidBoard3D.Marks());
                Assert.AreSame(before, board.EntryDoor, "değişiklik yoksa kapı yeniden kurulmaz");
                B.Escape = true;
                board.Sync(B, new RaidBoard3D.Marks());
                StringAssert.StartsWith(kit.exitDoor.name, board.EntryDoor.name, "kaçış başlayınca ÇIKIŞ");
                Assert.IsTrue(HasLamp(board.EntryDoor, GreenLamp));
                Assert.AreEqual(1, board.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith(kit.exitDoor.name) || t.name.StartsWith(kit.entryDoor.name + "(")),
                    "tek giriş kapısı");
            });
        }

        // ---------------------------------------------------------------- yönler (Ek5-C4)

        static float Yaw(Component c) => c.transform.eulerAngles.y;

        static void AssertYaw(float expected, float actual, string what) =>
            Assert.AreEqual(0f, Mathf.DeltaAngle(expected, actual), 0.05f, $"{what}: beklenen {Mathf.DeltaAngle(0, expected):F2}, ölçülen {Mathf.DeltaAngle(0, actual):F2}");

        /// <summary>Makinenin modelinin önü (GLB'de three +z; GLB_kok 180 ile Unity −z) dünyada.</summary>
        static Vector3 ModelFront(RaidPiece p)
        {
            Assert.AreEqual(1, p.Body.childCount, p.name + ": tek gövde");
            var root = p.Body.GetChild(0);
            Assert.AreEqual(0f, Mathf.DeltaAngle(180f, root.localEulerAngles.y), 0.01f, p.name + ": GLB_kok 180");
            return root.forward;
        }

        /// <summary>
        /// Ek 5 · Ek5-C4: her makine niyetinin hedefine bakar (kökten, −atan2; states7.js <c>face()</c>), niyeti yönsüz (patlama) ya da yok ise
        /// durum dosyasının yönüne (R04'ün iptal edilen robotu E4'e, R06 / R08 / R10'un yürüyeni yürüyeceği kareye; R09'un niyetsizi 135).
        /// Gövdenin kendi yaw'ı 0: modelin önü hedefin yönünde. Saldırı ve savunma odaları (Ek5-S8 a).
        /// </summary>
        [TestCaseSource(nameof(Cards))]
        public void Machine_FacesFirstIntent_Default135(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var B = live.State;
                var intents = Baskin.Intents(B).ToDictionary(i => i.Unit);
                var log = new System.Text.StringBuilder();
                int directed = 0, machines = 0;
                foreach (var m in Rev6Ek4RaidScenes.SpecOf(card).Machines)
                {
                    var u = B.Units.Single(x => x.Side == 'e' && Baskin.OnBoard(x) && x.X == m.U && x.Y == m.V);
                    var p = live.Board.UnitPiece(u.Id);
                    string what = $"{card} {u.Type} {Sq(u.X, u.Y)}";
                    AssertYaw(0, p.Body.localEulerAngles.y, what + " gövdesinin kendi yaw'ı");
                    float expected = m.Yaw;
                    if (intents.TryGetValue(u.Id, out var intent) && intent.Kind != "blast")
                    {
                        var d = Baskin.Dirs[intent.Dir];
                        expected = -Mathf.Atan2(d[0], d[1]) * Mathf.Rad2Deg;
                        directed++;
                    }
                    AssertYaw(expected, Yaw(p), what);
                    var front = ModelFront(p);
                    var wanted = Quaternion.Euler(0, expected, 0) * Vector3.back;
                    Assert.Greater(Vector3.Dot(front, wanted), 0.999f, what + ": modelin önü");
                    if (intent != null && intent.HasTarget && (intent.TargetX != u.X || intent.TargetY != u.Y))
                        Assert.Greater(Vector3.Dot(front, (RaidBoard3D.W(intent.TargetX, intent.TargetY) - RaidBoard3D.W(u.X, u.Y)).normalized), 0.999f, what + ": önü hedef karede");
                    log.AppendLine($"{what} → {(intent == null ? "niyetsiz" : intent.Kind + " " + Sq(intent.TargetX, intent.TargetY))}: {Mathf.DeltaAngle(0, Yaw(p)):F1} (tasarım {Mathf.DeltaAngle(0, m.Yaw):F1})");
                    machines++;
                }
                Debug.Log(card + " makine yönleri:\n" + log);
                Assert.Greater(machines, 0);
                if (card != "R09") Assert.Greater(directed, 0, "yönlü niyeti olan makine");
                else AssertYaw(135, Yaw(live.Board.UnitPiece(B.Units.Single(x => x.Side == 'e' && Baskin.OnBoard(x)).Id)), "R09 niyetsiz robot");
            });
        }

        /// <summary>Ek5-C4: makinenin yönü her eşitlemede niyetinden (niyetsizse 135). Kartın verdiği yön (R04'ün iptal edilen robotu) yalnız
        /// kartın turunda ve yönlü niyet yokken geçer, yeni kurulumda silinir. Ele geçirilen makine ekibin tarafına (315), bırakılınca yine
        /// kurala.</summary>
        [Test]
        public void Machine_FollowsItsIntentOnEverySync_CardYawOnlyWithoutOne()
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, "R01");
                var B = live.State;
                var board = live.Board;
                var u = B.Units.Single(x => x.Side == 'e' && x.X == 5 && x.Y == 4);
                var intent = u.Intent;
                var klass = u.Class;
                AssertYaw(90, Yaw(board.UnitPiece(u.Id)), "robot F4 → E4 (batı)");
                u.Intent = null;
                FacilityMovesTestKit.Republish(live);
                AssertYaw(90, Yaw(board.UnitPiece(u.Id)), "kartta iptal edilen niyet: durum dosyasının yönü");
                B.Turn++;
                FacilityMovesTestKit.Republish(live);
                AssertYaw(RaidBoard3D.DefaultMachineYaw, Yaw(board.UnitPiece(u.Id)), "yeni turda niyetsiz: 135");
                for (int dir = 0; dir < 4; dir++)
                {
                    u.Intent = new Baskin.Intent { Kind = intent.Kind, Dir = dir };
                    FacilityMovesTestKit.Republish(live);
                    AssertYaw(new[] { 180f, -90f, 0f, 90f }[dir], Yaw(board.UnitPiece(u.Id)), "yön " + dir + " (kuzey, doğu, güney, batı)");
                }
                board.Build(B);
                B.Turn--; u.Intent = null;
                FacilityMovesTestKit.Republish(live);
                AssertYaw(135, Yaw(board.UnitPiece(u.Id)), "yeni kurulumda kartın yönü silinir");
                u.Side = 'p'; u.Slot = 0; u.Class = Baskin.ClassCaptive;
                Assert.IsTrue(Baskin.IsCaptive(u), "tutsak");
                FacilityMovesTestKit.Republish(live);
                AssertYaw(RaidBoard3D.CaptiveYaw, Yaw(board.UnitPiece(u.Id)), "tutsak ekibin tarafında");
                AssertYaw(315, RaidBoard3D.CaptiveYaw, "tutsak: dinlenme yönünün tersi");
                u.Side = 'e'; u.Slot = -1; u.Class = klass; u.Intent = null; B.Turn++;
                FacilityMovesTestKit.Republish(live);
                AssertYaw(135, Yaw(board.UnitPiece(u.Id)), "bırakılınca niyetsiz: 135");
            });
        }

        /// <summary>Ek5-C4: yön kuralı tek yerde (<c>RaidBoard3D.IntentYaw</c>): hedef kareye −atan2, hedefsiz ya da kendi karesine düşen (su
        /// basmış kare) niyette yönü, patlamada ve niyetsizde yok; çapraz hedef tasarımın <c>face()</c>'iyle aynı açı.</summary>
        [Test]
        public void IntentYaw_IsTheDesignsFaceRule()
        {
            Baskin.IntentView V(int dir, int tx, int ty, bool target = true, string kind = "shoot") =>
                new Baskin.IntentView { Kind = kind, Dir = dir, FromX = 4, FromY = 4, HasTarget = target, TargetX = tx, TargetY = ty };
            AssertYaw(180, RaidBoard3D.IntentYaw(V(0, 4, 1)).Value, "kuzey");
            AssertYaw(-90, RaidBoard3D.IntentYaw(V(1, 7, 4)).Value, "doğu");
            AssertYaw(0, RaidBoard3D.IntentYaw(V(2, 4, 5)).Value, "güney");
            AssertYaw(90, RaidBoard3D.IntentYaw(V(3, 3, 4)).Value, "batı");
            AssertYaw(90, RaidBoard3D.IntentYaw(V(3, 0, 0, false)).Value, "hedefsiz: niyetin yönü");
            AssertYaw(-90, RaidBoard3D.IntentYaw(V(1, 4, 4)).Value, "kendi karesi (su): niyetin yönü");
            Assert.IsNull(RaidBoard3D.IntentYaw(V(0, 4, 4, true, "blast")), "patlama yönsüz");
            Assert.IsNull(RaidBoard3D.IntentYaw(null), "niyetsiz");
            AssertYaw(135, RaidBoard3D.DefaultMachineYaw, "three −135°");
            // states7.js: DRONE C3 → D4 (Δ 1; −1) three 135° → Unity −135; MORTAR G6 → E7 (Δ −2; −1) three −116,57° → 116,57
            AssertYaw(-135, RaidBoard3D.FacingYaw(1, -1), "çapraz");
            AssertYaw(116.565f, RaidBoard3D.FacingYaw(-2, -1), "havan");
            // Taraf değiştiren uzman piyon kalır: kök 45, gövdenin −45'iyle toplam 0 (harfi okunur, niyetine dönmez)
            var turncoat = new Baskin.Unit { Type = "emp", Side = 'e', Slot = 1 };
            Assert.IsTrue(Baskin.IsTurncoat(turncoat));
            AssertYaw(45, RaidBoard3D.UnitYaw(turncoat, V(1, 7, 4)), "taraf değiştiren uzman");
            AssertYaw(-90, RaidBoard3D.UnitYaw(new Baskin.Unit { Type = "dron", Side = 'e', Slot = -1 }, V(1, 7, 4)), "makine");
        }

        /// <summary>
        /// Ek5-C4 (PROMPT §7.0): kartın nesneleri durum dosyasının yönünde (Unity Y = −r × 180/π; prefab'ın gövdesiyle birlikte toplam): kopya
        /// dolabı A4 0°, H5 90°; kasa −90°, vana 180°, öbürleri 0°. Piyon ve köpeğin toplam yaw'ı 0 (Ek5-V18).
        /// </summary>
        [TestCaseSource(nameof(Cards))]
        public void Objects_FaceAsTheStateFileSays(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var s = Rev6Ek4RaidScenes.SpecOf(card);
                int seen = 0;
                foreach (var it in s.Items)
                {
                    var p = live.Board.ObjectPiece(it.U, it.V);
                    if (p == null) { Assert.IsTrue(it.Design == "crate" && s.CrateOpen, card + " " + it.Design + " parçası"); continue; }
                    AssertYaw(it.Yaw, Yaw(p.Body), $"{card} {it.Design} {Sq(it.U, it.V)}");
                    seen++;
                }
                Assert.Greater(seen, 2);
                foreach (var u in live.State.Units.Where(u => u.Side == 'p' && Baskin.OnBoard(u)))
                    AssertYaw(0, Yaw(live.Board.UnitPiece(u.Id).Body), $"{card} {u.Type} toplam yaw");
                if (s.Defense) return;
                AssertYaw(0, Yaw(live.Board.ObjectPiece(0, 4).Body), "kopya dolabı A4 (batı)");
                AssertYaw(90, Yaw(live.Board.ObjectPiece(7, 3).Body), "kopya dolabı H5 (doğu)");
            });
        }

        /// <summary>
        /// Ek5-C4 (Ek5-S19): üreticinin odalarında kopya dolabı yalnız doğu kenarında (x = 7) 90°, öteki kenarlarda ve içeride 0°; saldırı ve
        /// savunma odasında aynı kural. Uçuş canlandırmasının gizlediği parça yerine dönerken de yönünü korur.
        /// </summary>
        [TestCase("R01")]
        [TestCase("R10")]
        public void CopyCabinet_TurnsToTheRoomOnlyOnTheEastEdge(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var B = live.State;
                var board = live.Board;
                var free = (from y in Enumerable.Range(0, Baskin.N)
                            from x in Enumerable.Range(0, Baskin.N)
                            where Baskin.CellAt(B, x, y).T == "floor" && Baskin.CellAt(B, x, y).O == null && Baskin.UnitAt(B, x, y) == null
                            select (x, y)).ToList();
                var spots = new[] { free.First(p => p.x == 7), free.First(p => p.x == 0), free.First(p => p.y == 7 && p.x > 0 && p.x < 7), free.First(p => p.y == 0 && p.x > 0 && p.x < 7), free.First(p => p.x == 3 && p.y > 0 && p.y < 7) };
                foreach (var (x, y) in spots) Baskin.CellAt(B, x, y).O = new Baskin.Obj { K = "spawner", Hp = 3, Max = 3 };
                board.Build(B);
                board.Sync(B, new RaidBoard3D.Marks());
                foreach (var (x, y) in spots)
                {
                    var p = board.ObjectPiece(x, y);
                    AssertYaw(x == 7 ? 90 : 0, Yaw(p.Body), $"{card} {Sq(x, y)}");
                    p.gameObject.SetActive(false); p.transform.rotation = Quaternion.Euler(40, 10, 0);
                }
                board.Sync(B, new RaidBoard3D.Marks());
                foreach (var (x, y) in spots) AssertYaw(x == 7 ? 90 : 0, Yaw(board.ObjectPiece(x, y).Body), $"{card} {Sq(x, y)} yerine dönünce");
                for (int x = 0; x < Baskin.N; x++)
                {
                    AssertYaw(x == 7 ? 90 : 0, RaidBoard3D.ObjectYaw("spawner", x), "kural x " + x);
                    AssertYaw(0, RaidBoard3D.ObjectYaw("cool", x), "öteki nesne dönmez");
                }
            });
        }

        static readonly MethodInfo PickMethod = typeof(RaidBoard3D).GetMethod("Pick", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Tahtanın fare seçimi (<c>RaidBoard3D.Pick</c>): ışının seçtiği kare ya da parçanın karesi.</summary>
        static (int x, int y)? Pick(RaidBoard3D board, Ray ray) => ((int x, int y)?)PickMethod.Invoke(board, new object[] { ray });

        /// <summary>(nx, ny) karesinin 11 × 11 zemin noktasına kartın kamerasından atılan ışınlardan (px, py)'yi seçenlerin payı.</summary>
        static float BehindShare(RaidBoard3D board, Camera cam, int px, int py, int nx, int ny)
        {
            var fwd = cam.transform.forward;
            int hit = 0, all = 0;
            for (int j = 0; j <= 10; j++)
                for (int i = 0; i <= 10; i++)
                {
                    var p = RaidBoard3D.W(nx + (i / 10f - 0.5f) * 0.9f, ny + (j / 10f - 0.5f) * 0.9f);
                    var ray = cam.orthographic ? new Ray(p - fwd * 60f, fwd) : new Ray(cam.transform.position, p - cam.transform.position);
                    all++;
                    if (Pick(board, ray) is (int rx, int ry) && rx == px && ry == py) hit++;
                }
            return hit / (float)all;
        }

        /// <summary>
        /// Ek 4 · E5 B4 düzeltmesi (Ek4-V198): uzun parçanın arkasındaki boş kare fareyle seçilir. Kartın tahtasında her parçanın arkadaki
        /// (kameradan uzak) boş komşu karelerine 11 × 11 ışın atılır (kartın kamerası, <c>Pick</c>): parçanın karesini döndüren ışın oranı
        /// çaprazda ≤ 0,45, yanda ≤ 0,30. B4'ün GLB kutusuna büyütülmüş çarpıştırıcılarında bu oran çaprazda %100'e, yanda %47'ye çıkıyordu;
        /// B4 öncesi kutular %38 / %24'tü. Düzeltmeler 2 (Ek4-V204): R01 ve R10'dan on karta genişledi (V204'ün kutularında en çok çaprazda
        /// %40, yanda %28).
        /// </summary>
        [TestCaseSource(nameof(Cards))]
        public void TallPieces_LeaveTheSquareBehindThemClickable(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var B = live.State;
                var board = live.Board;
                var cam = board.Camera;
                Physics.SyncTransforms();
                var pick = typeof(RaidBoard3D).GetMethod("Pick", BindingFlags.Instance | BindingFlags.NonPublic);
                var fwd = cam.transform.forward;
                var flat = new Vector3(fwd.x, 0, fwd.z).normalized;
                bool Occupied(int x, int y) => Baskin.CellAt(B, x, y).T != "floor" || Baskin.CellAt(B, x, y).O != null
                                               || B.Units.Any(u => Baskin.OnBoard(u) && !u.Dead && u.X == x && u.Y == y);
                var pieces = new List<(int x, int y, string what)>();
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                        if (Baskin.CellAt(B, x, y).O != null) pieces.Add((x, y, Baskin.CellAt(B, x, y).O.K));
                foreach (var u in B.Units.Where(u => Baskin.OnBoard(u) && !u.Dead)) pieces.Add((u.X, u.Y, u.Type));
                var log = new System.Text.StringBuilder();
                int checkedCells = 0;
                foreach (var (px, py, what) in pieces)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = px + dx, ny = py + dy;
                            if (dx == 0 && dy == 0 || nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N || Occupied(nx, ny)) continue;
                            var off = RaidBoard3D.W(nx, ny) - RaidBoard3D.W(px, py);
                            if (Vector3.Dot(off, flat) <= 0.1f) continue;   // önündeki kare örtülmez
                            int hit = 0, all = 0;
                            for (int j = 0; j <= 10; j++)
                                for (int i = 0; i <= 10; i++)
                                {
                                    var p = RaidBoard3D.W(nx + (i / 10f - 0.5f) * 0.9f, ny + (j / 10f - 0.5f) * 0.9f);
                                    var ray = cam.orthographic ? new Ray(p - fwd * 60f, fwd) : new Ray(cam.transform.position, p - cam.transform.position);
                                    var r = ((int x, int y)?)pick.Invoke(board, new object[] { ray });
                                    all++;
                                    if (r is (int rx, int ry) && rx == px && ry == py) hit++;
                                }
                            float share = hit / (float)all;
                            bool diagonal = dx != 0 && dy != 0;
                            log.AppendLine($"{what} ({px},{py}) → ({nx},{ny}) {(diagonal ? "çapraz" : "yan")} {share:P0}");
                            checkedCells++;
                            Assert.LessOrEqual(share, diagonal ? 0.45f : 0.30f, $"{card}: {what} ({px},{py}) arkasındaki ({nx},{ny}) karesinin {share:P0}'ini örtüyor\n{log}");
                        }
                Debug.Log(card + " örtme:\n" + log);
                Assert.Greater(checkedCells, 4, "arkada boş kare var");
            });
        }

        /// <summary>
        /// Ek 4 · E5 B4 düzeltmeleri 2 (Ek4-V204): kartlarda kenarda duran uzun parçalar odanın ortasına da düşebilir (FacilityMaps donanımı
        /// çekirdeğin yerine koyar; telsiz istasyonları, dronlar, soğutma her yerde). Parça bellekte, kendisi ve arkadaki üç komşusu boş bir kareye
        /// taşınır (kök ve X/Y; sahne kaydedilmez); arkadaki karelerin örtülmesi TallPieces'in sınırında: çaprazda ≤ 0,45, yanda ≤ 0,30.
        /// GLB'nin tam kutusu ortada panoda çaprazı %48, vanada %74, antende %92 örtüyordu. Ek 5 (Ek5-A8a): odada pano ve anten yok, o iki
        /// durumda H1'in vanası bellekte o türe çevrilir (<see cref="SwapDevice"/>).
        /// </summary>
        [TestCase("R01", "pano")]
        [TestCase("R06", "vana")]
        [TestCase("R08", "anten")]
        [TestCase("R10", "kereste")]
        [TestCase("R10", "dron")]
        [TestCase("R06", "zdron")]
        [TestCase("R01", "cool")]
        [TestCase("R01", "civ")]
        public void TallPieces_AwayFromTheEdge_LeaveTheSquareBehindClickable(string card, string kind)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                if (kind == "pano" || kind == "anten") SwapDevice(live, kind);
                var B = live.State;
                var board = live.Board;
                var cam = board.Camera;
                var fwd = cam.transform.forward;
                var flat = new Vector3(fwd.x, 0, fwd.z).normalized;
                bool Occupied(int x, int y) => x < 0 || y < 0 || x >= Baskin.N || y >= Baskin.N || Baskin.CellAt(B, x, y).T != "floor"
                                               || Baskin.CellAt(B, x, y).O != null || B.Units.Any(u => Baskin.OnBoard(u) && !u.Dead && u.X == x && u.Y == y);
                var behind = new List<(int dx, int dy)>();
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && Vector3.Dot(RaidBoard3D.W(dx, dy) - RaidBoard3D.W(0, 0), flat) > 0.1f) behind.Add((dx, dy));
                Assert.AreEqual(3, behind.Count, "kameradan uzak üç komşu");
                var piece = board.GetComponentsInChildren<RaidPiece>(false).FirstOrDefault(p => p.Kind == kind);
                Assert.IsNotNull(piece, card + " tahtasında " + kind);
                var spots = new List<(int x, int y)>();
                for (int y = 1; y < Baskin.N - 1; y++)
                    for (int x = 1; x < Baskin.N - 1; x++)
                        if (!Occupied(x, y) && behind.All(d => !Occupied(x + d.dx, y + d.dy))) spots.Add((x, y));
                Assert.IsNotEmpty(spots, "arkası boş iç kare");
                var (sx, sy) = spots[0];
                var lift = piece.transform.position - RaidBoard3D.W(piece.X, piece.Y);
                piece.transform.position = RaidBoard3D.W(sx, sy) + lift;
                piece.X = sx; piece.Y = sy;
                Physics.SyncTransforms();
                var log = new System.Text.StringBuilder();
                foreach (var (dx, dy) in behind)
                {
                    float share = BehindShare(board, cam, sx, sy, sx + dx, sy + dy);
                    bool diagonal = dx != 0 && dy != 0;
                    log.AppendLine($"{kind} ({sx},{sy}) → ({sx + dx},{sy + dy}) {(diagonal ? "çapraz" : "yan")} {share:P0}");
                    Assert.LessOrEqual(share, diagonal ? 0.45f : 0.30f, $"{card}: ortadaki {kind} arkasındaki ({sx + dx},{sy + dy}) karesinin {share:P0}'ini örtüyor\n{log}");
                }
                Debug.Log(card + " ortada örtme:\n" + log);
            });
        }

        /// <summary>
        /// Ek 4 · E5 B4 düzeltmeleri 2 (Ek4-V204): parçanın görünen gövdesine tıklayan oyuncu parçanın karesini seçer (inceleme kartı, saldırı).
        /// Kartın kamerasından her parçanın ekran kutusuna 40 × 40 ışın atılır; ilk çarptığı görünen ağ o parçanınsa (geçici MeshCollider'larla,
        /// yalnız bellekte; parçaların kutuları bu sırada kapalı) ışın <c>Pick</c>'e verilir: parçanın karesini döndüren pay ≥ 0,75 (görünen ışını
        /// 60'tan az olan parça sayılmaz). V198'in kutularında pano %38, vana %27, anten %54, dron %62, soğutma %59, sivil %72'ydi; V204'ün
        /// kutularında en düşük %78 (R06 / R07'nin kopya dolabı (7,4), önündeki zırhlı dronun kutusu yüzünden) ve dron %79 (dron ile arkasındaki
        /// dolap arasındaki takas: dronun kutusu genişledikçe pervanelerin arasından görünen dolabın tıklaması drona geçer).
        /// </summary>
        [TestCaseSource(nameof(Cards))]
        public void Pieces_VisibleBodyPicksItsOwnSquare(string card)
        {
            WithLive(live =>
            {
                Rev6Ek4RaidScenes.Apply(live, card);
                var board = live.Board;
                var cam = board.Camera;
                var pieces = board.GetComponentsInChildren<RaidPiece>(false);
                var temp = new List<MeshCollider>();
                var owner = new Dictionary<Collider, RaidPiece>();
                var boxes = new List<Collider>();
                var rays = new Dictionary<RaidPiece, List<Ray>>();
                try
                {
                    foreach (var p in pieces)
                        foreach (var f in p.GetComponentsInChildren<MeshFilter>(false))
                        {
                            var r = f.GetComponent<Renderer>();
                            if (r == null || !r.enabled || f.sharedMesh == null) continue;
                            var mc = f.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = f.sharedMesh;
                            temp.Add(mc);
                            owner[mc] = p;
                        }
                    foreach (var p in pieces)
                        foreach (var c in p.GetComponentsInChildren<Collider>(false))
                            if (!(c is MeshCollider) && c.enabled) { c.enabled = false; boxes.Add(c); }
                    Physics.SyncTransforms();
                    var buffer = new RaycastHit[64];
                    foreach (var p in pieces)
                    {
                        var rs = p.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled).ToArray();
                        if (rs.Length == 0) continue;
                        var b = rs[0].bounds;
                        foreach (var r in rs) b.Encapsulate(r.bounds);
                        float x0 = 9, y0 = 9, x1 = -9, y1 = -9;
                        for (int i = 0; i < 8; i++)
                        {
                            var v = cam.WorldToViewportPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                            x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
                        }
                        var list = new List<Ray>();
                        for (int j = 0; j < 40; j++)
                            for (int i = 0; i < 40; i++)
                            {
                                var ray = cam.ViewportPointToRay(new Vector3(x0 + (x1 - x0) * (i + 0.5f) / 40f, y0 + (y1 - y0) * (j + 0.5f) / 40f, 0));
                                int n = Physics.RaycastNonAlloc(ray, buffer, 200f);
                                float best = float.MaxValue;
                                Collider nearest = null;
                                for (int k = 0; k < n; k++)
                                    if (buffer[k].distance < best) { best = buffer[k].distance; nearest = buffer[k].collider; }
                                if (nearest != null && owner.TryGetValue(nearest, out var seen) && seen == p) list.Add(ray);
                            }
                        rays[p] = list;
                    }
                }
                finally
                {
                    foreach (var mc in temp) Object.DestroyImmediate(mc);
                    foreach (var c in boxes) c.enabled = true;
                    Physics.SyncTransforms();
                }
                var log = new System.Text.StringBuilder();
                var low = new List<string>();
                int measured = 0;
                foreach (var pair in rays)
                {
                    var p = pair.Key;
                    int total = pair.Value.Count;
                    if (total < 60) continue;
                    int own = pair.Value.Count(ray => Pick(board, ray) is (int rx, int ry) && rx == p.X && ry == p.Y);
                    float share = own / (float)total;
                    log.AppendLine($"{p.Kind} ({p.X},{p.Y}) {share:P0} / {total}");
                    measured++;
                    if (share < 0.75f) low.Add($"{p.Kind} ({p.X},{p.Y}) {share:P0}");
                }
                Debug.Log(card + " görünen gövde:\n" + log);
                Assert.Greater(measured, 4, "ölçülen parça");
                Assert.IsEmpty(low, $"{card}: görünen gövdesinin %75'inden azı kendi karesini seçiyor\n{log}");
            });
        }

        /// <summary>Yükleyici yalnız fikstür simülasyonuna yazar: aynı kartın iki fikstürü aynı kaydı verir (komut sayısı ve sıradaki oda);
        /// sıradaki oda kanadın tek odası, saldırı odasının gidişi (Ek 5; savunmada da, Ek5-S8 a).</summary>
        [Test]
        public void Fixture_IsDeterministic()
        {
            foreach (var card in new[] { "R05", "R09", "R10" })
            {
                var a = Rev6Ek4RaidScenes.Fixture(card);
                var b = Rev6Ek4RaidScenes.Fixture(card);
                Assert.AreEqual(a.Record.commands.Count, b.Record.commands.Count, card);
                Assert.AreEqual(a.RaidRoom?.Room, b.RaidRoom?.Room, card);
                Assert.AreEqual(FacilityMaps.AttackIndex, a.RaidRoom?.Room, card + ": tek oda");
            }
        }

        // ---------------------------------------------------------------- yer kartları (Ek5-G8a)

        static IEnumerable<string> Places => Rev6Ek4RaidScenes.PlaceIds;

        /// <summary>
        /// Ek5-G8a: yer kartının fikstürü kartın bölgesine yalnız komutlarla varır (bölgeler tamamlanır, sınırdan seçilir); aynı kartın iki
        /// fikstürü aynı kaydı verir (komutlar tek tek: gün, tür, a, b; kaydın tamamı) ve aynı son durumu (dünya ve tesis); sıradaki oda kanadın
        /// tek odası (saldırı odasının gidişi).
        /// </summary>
        [Test]
        public void PlaceFixture_ReachesTheRegionByCommands()
        {
            foreach (var card in Places)
            {
                var s = Rev6Ek4RaidScenes.SpecOf(card);
                var a = Rev6Ek4RaidScenes.Fixture(card);
                Assert.AreEqual(s.Region, a.S.Liberation.CurrentRegion, card + " bölge");
                Assert.AreEqual(FacilityMaps.AttackIndex, a.RaidRoom?.Room, card + ": tek oda");
                if (card != "A5" && card != "A9") continue;
                var b = Rev6Ek4RaidScenes.Fixture(card);
                // Ek5-G8a düzeltmesi: sayı değil komutların kendisi, kaydın tamamı ve son durum
                CollectionAssert.AreEqual(a.Record.commands.Select(Command).ToList(), b.Record.commands.Select(Command).ToList(), card + " komutlar");
                Assert.AreEqual(JsonUtility.ToJson(a.Record), JsonUtility.ToJson(b.Record), card + " kayıt");
                Assert.AreEqual(JsonUtility.ToJson(a.S), JsonUtility.ToJson(b.S), card + " son durum (dünya)");
                Assert.AreEqual(JsonUtility.ToJson(a.Facility), JsonUtility.ToJson(b.Facility), card + " son durum (tesis)");
            }
        }

        static string Command(SavedCommand c) => c.day + " " + c.kind + " " + c.a + " " + c.b;

        /// <summary>
        /// Ek5-G8a: yer kartı (astates8.js) yükleyicinin denetiminde sapmasız; şart evresi kartın olayı, Core'un işaretleri kartın beklediği
        /// karelerde. Makineler ve piyonlar karelerinde; makinenin kök yaw'ı durumun açık <c>r</c>'si (−r × 180/π, niyeti olsa da; C4 devri),
        /// yoksa Core'un yönlü niyeti, o da yoksa kartın yönü (yürüyen: yürüyeceği kareye) ±1°; gövdenin kendi yaw'ı 0. Nesnelerin toplam yaw'ı
        /// durumun r'si ±1°; kül (A2 G4) iz, yığın yok. Duvar giydirmesi kartınki: duvar2 ayrık blok (mask 0), düz duvarın köprüsü yalnız tasarımın
        /// açık köprüsünde. Kartın seçili uzmanı seçili.
        /// </summary>
        [TestCaseSource(nameof(Places))]
        public void Place_LaysTheDesignBoardAndItsRule(string card)
        {
            var s = Rev6Ek4RaidScenes.SpecOf(card);
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, card);
                Debug.Log(r.Summary + "\n" + r.Text);
                Assert.IsEmpty(r.Hard, r.Text);
                var B = live.State;
                var board = live.Board;
                Assert.AreEqual(s.Region, B.Params.Region, "bölge (kit)");
                Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
                Assert.IsNotNull(B.Ev, "şart evresi");
                Assert.AreEqual(s.Event, B.Ev.Id, "şart evresi");
                var marks = Baskin.Hazards(B).Marks;
                foreach (var (kind, u, v) in s.Marks)
                    Assert.IsTrue(marks.Any(m => m.Kind == kind && m.X == u && m.Y == v), $"{card} işaret {kind} {Sq(u, v)}");

                var intents = Baskin.Intents(B).ToDictionary(i => i.Unit);
                foreach (var m in s.Machines)
                {
                    var u = B.Units.Single(x => x.Side == 'e' && Baskin.OnBoard(x) && x.X == m.U && x.Y == m.V);
                    var p = board.UnitPiece(u.Id);
                    string what = $"{card} {m.Design} {Sq(m.U, m.V)}";
                    Assert.Less(Vector3.Distance(Flat(p.transform.position), Flat(RaidBoard3D.W(m.U, m.V))), 0.01f, what + " karesinde");
                    AssertYaw(0, p.Body.localEulerAngles.y, what + " gövdesinin kendi yaw'ı");
                    float expected = m.Yaw;
                    if (!m.Forced && intents.TryGetValue(u.Id, out var intent) && intent.Kind != "blast")
                    {
                        var d = Baskin.Dirs[intent.Dir];
                        expected = -Mathf.Atan2(d[0], d[1]) * Mathf.Rad2Deg;
                    }
                    Assert.AreEqual(0f, Mathf.DeltaAngle(expected, Yaw(p)), 1f, $"{what}: beklenen {Mathf.DeltaAngle(0, expected):F2}, ölçülen {Mathf.DeltaAngle(0, Yaw(p)):F2}");
                    if (m.R.HasValue) Assert.AreEqual(0f, Mathf.DeltaAngle(-m.R.Value * Mathf.Rad2Deg, Yaw(p)), 1f, what + ": −r × 180/π");
                }
                foreach (var t in s.Team)
                {
                    var u = Mate(B, t.Letter);
                    Assert.AreEqual((t.U, t.V), (u.X, u.Y), card + " " + t.Letter);
                    Assert.Less(Vector3.Distance(Flat(board.UnitPiece(u.Id).transform.position), Flat(RaidBoard3D.W(t.U, t.V))), 0.01f, card + " " + t.Letter + " piyonu karesinde");
                }
                foreach (var it in s.Items)
                {
                    var p = board.ObjectPiece(it.U, it.V);
                    // Ek5-G8b: açık ve boş kasa (A10B, E3; kaçış) Core'da yok, sunumun açık kasası (R06 gibi)
                    if (it.Design == "crate" && s.CrateOpen) continue;
                    if (it.Design == "ash")
                    {
                        Assert.IsNull(p, card + " yanmış yığın kalktı " + Sq(it.U, it.V));
                        Assert.IsTrue(board.AshAt(it.U, it.V), card + " kül izi " + Sq(it.U, it.V));
                        continue;
                    }
                    Assert.IsNotNull(p, card + " " + it.Design + " " + Sq(it.U, it.V));
                    Assert.AreEqual(0f, Mathf.DeltaAngle(it.Yaw, Yaw(p.Body)), 1f, $"{card} {it.Design} {Sq(it.U, it.V)} toplam yaw");
                }

                // Ek5-G8b: duvar3 (EDDY H3, G6) de ayrık blok; karonun yerinde kartın modeli (CardModels_Wall3…)
                var wall2 = new HashSet<(int, int)>(s.Wall2.Concat(s.Wall3));
                foreach (var (u, v) in s.Walls)
                {
                    var skin = board.TileSkin(u, v);
                    Assert.IsNotNull(skin, card + " karo " + Sq(u, v));
                    bool isolated = wall2.Contains((u, v));
                    Assert.AreEqual(isolated, skin.AppliedIsolated, card + " " + Sq(u, v) + (isolated ? " duvar2 ayrık blok" : " duvar"));
                    int mask = 0;
                    foreach (var (dx, dy, bit) in RaidTileMask.Sides)
                        if (s.Bridges.Any(b => b.A == (u, v) && b.B == (u + dx, v + dy) || b.B == (u, v) && b.A == (u + dx, v + dy))) mask |= bit;
                    Assert.AreEqual(isolated ? 0 : mask, skin.AppliedMask, card + " " + Sq(u, v) + " köprü maskesi (yalnız tasarımın açık köprüsü)");
                }
                // Kayıt 28: kartın harfi (T, E, A) cep sırasıdır; UnitCard.Letter seçim anahtarı (Baskin.UnitKey, '1'–'3')
                if (s.Selected != '\0') Assert.AreEqual(Key(B, s.Selected), live.Current.UnitCard?.Letter, card + " seçili uzman");
            });
        }

        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0, p.z);

        /// <summary>
        /// Ek5-H2: yer kartlarında A11 devri.
        /// (1) Ek5-S40 a: Yalpa'nın yatış turunda (A11, tur 4, doğuya) kamera rules.yalpa.rollDeg kadar yuvarlanır (Unity Euler z +2,5: görüntü saat
        /// yönünde), tahtanın merkezi ekranda yerinde; öbür kartlarda düz.
        /// (2) Ek5-S167 a: saldırıda uyanma kareleri tasarımın düz kırmızı halkası (Rings), nişangâh yok.
        /// (3) Ek5-S163 a: kopya ve kurma niyetinin hedefinde tasarımın hayaleti: kesik halka (Ghost) ve dronun saydam modeli (ghostModel, gölgesiz,
        /// yaw −ghostYawRad).
        /// (4) Ek5-S162 a: EDDY'nin kopya dolabı kitin kabini (Kit_sea.spawnerModel).
        /// (5) 22 Aralık 2026: boş uyanma karesinde doğacak robotun (dron) kırmızı saydam hayaleti de durur (halka yuvanın arkasında kalıyordu);
        /// nesneli ya da biri duran uyanma karesinde hayalet yok (orada robot uyanmaz).
        /// </summary>
        [TestCase("A11")]
        [TestCase("A12")]
        [TestCase("E2")]
        [TestCase("A4")]
        public void Place_Ek5H2_RollRingsGhostCabinet(string card)
        {
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, card).Hard);
                var B = live.State;
                var board = live.Board;
                var framing = Object.FindObjectsByType<SadeRaidCameraFraming>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(f => f.gameObject.scene == board.gameObject.scene);
                float roll = Baskin.TiltAt(B, B.Turn) ? Baskin.TiltDir(B.Turn) * framing.Theme.Number("rules.yalpa.rollDeg") : 0;
                if (card == "A11") Assert.AreEqual(2.5f, roll, 1e-5f, "A11: doğuya yatış, +2,5°");
                else Assert.AreEqual(0f, roll, card + ": düz");
                Assert.AreEqual(roll, framing.RollDeg, 1e-5f, "kadrajın yuvarlanması");
                var cam = framing.Camera;
                var target = new RenderTexture(1920, 1080, 16);
                var keep = cam.targetTexture;
                cam.targetTexture = target;
                try
                {
                    framing.Refresh();
                    Assert.AreEqual(0f, Mathf.DeltaAngle(roll, cam.transform.eulerAngles.z), 1e-3f, "Euler z");
                    // Tahtanın merkezi (dünyanın sıfırı; kadrajın boardCenter'ı) 1080p'de (960; 532), yuvarlansa da
                    var c = cam.WorldToScreenPoint(Vector3.zero);
                    var east = cam.WorldToScreenPoint(new Vector3(4, 0, -4));
                    TestContext.WriteLine(card + " merkez " + c + " doğu köşesi " + east);
                    Assert.AreEqual(960f, c.x, 0.5f, "merkez x"); Assert.AreEqual(532f, 1080 - c.y, 0.5f, "merkez y");
                    if (roll > 0) Assert.Greater(1080 - east.y, 532f + 20f, "doğu köşesi aşağı (saat yönünde)");
                    else Assert.AreEqual(532f, 1080 - east.y, 0.5f, "düz: doğu köşesi merkezin hizasında");
                }
                finally { cam.targetTexture = keep; Object.DestroyImmediate(target); }

                var layer = board.DesignLayer;
                var spawns = B.Spawns.Select(p => p.Y * 8 + p.X).ToList();
                CollectionAssert.AreEquivalent(spawns, layer.Shown.Where(m => m.kind == RaidDesignMarkLayer.Kind.Rings).Select(m => m.y * 8 + m.x), "uyanma kareleri halka");
                var spawnMarks = (GameObject[])typeof(RaidBoard3D).GetField("spawnMarks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                Assert.IsFalse(spawnMarks.Any(g => g != null && g.activeSelf), "nişangâh yok");
                if (card == "E2") Assert.AreEqual(3, spawns.Count, "E2: G2, B2, B4");
                var empty = spawns.Where(k => Baskin.CellAt(B, k % 8, k / 8).O == null && Baskin.UnitAt(B, k % 8, k / 8) == null).ToList();
                // Nesneli karede uyanma olmaz (EndTurnCore), üstünde biri duran karede uyanma engellenir: hayalet yalnız boş karede
                if (card == "E2") Assert.IsNotEmpty(empty, card + ": boş uyanma karesi");
                var wakes = board.WakeGhosts.ToList();
                CollectionAssert.AreEquivalent(empty, wakes.Select(g => g.key), "uyanma hayaleti boş uyanma karelerinde");
                foreach (var g in wakes)
                {
                    var rs = g.model.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
                    Assert.IsNotEmpty(rs);
                    var mat = rs[0].sharedMaterial;
                    Assert.IsTrue(rs.All(r => r.sharedMaterials.All(m => m == mat)), "bütün ağlar tek malzemeyle");
                    Assert.AreEqual(board.DesignMarks.ghostModel.shader, mat.shader, "kopya hayaletinin gölgelendiricisi");
                    var col = mat.GetColor("_BaseColor");
                    Assert.Greater(col.r, col.g + 0.3f, "kırmızı");
                    Assert.AreEqual(RaidBoard3D.WakeGhostAlpha, col.a, 1e-4f, "saydam");
                    Assert.IsTrue(rs.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off), "gölgesiz");
                    Assert.Less(Vector3.Distance(Flat(g.model.transform.position), Flat(RaidBoard3D.W(g.key % 8, g.key / 8))), 0.01f, "karesinde");
                    // Gövdesine tıklayan uyanma karesini seçer (arkasındaki kareyi değil): kutular açık, parçanın karesi hayaletin karesi
                    Assert.IsTrue(g.model.GetComponentsInChildren<Collider>().Any(x => x.enabled), "tıklanır");
                    var gp = g.model.GetComponent<RaidPiece>();
                    Assert.AreEqual((g.key % 8, g.key / 8), (gp.X, gp.Y), "kendi karesi");
                    var top = RaidBoard3D.W(g.key % 8, g.key / 8) + Vector3.up * (gp.VisualHeight * 0.6f);
                    var ray = board.Camera.ScreenPointToRay(board.Camera.WorldToScreenPoint(top));
                    var picked = ((int x, int y)?)PickMethod.Invoke(board, new object[] { ray });
                    Assert.AreEqual((g.key % 8, g.key / 8), picked, "gövdeye tık uyanma karesini seçer");
                }

                var copies = Baskin.Intents(B).Where(i => (i.Kind == "clone" || i.Kind == "build") && i.HasTarget && !i.TargetNone).Select(i => i.TargetY * 8 + i.TargetX).Except(spawns).ToList();
                CollectionAssert.AreEquivalent(copies, layer.Shown.Where(m => m.kind == RaidDesignMarkLayer.Kind.Ghost).Select(m => m.y * 8 + m.x), "hayaletin halkası");
                var ghosts = board.CloneGhosts.ToList();
                CollectionAssert.AreEquivalent(copies, ghosts.Select(g => g.key), "hayaletin modeli");
                if (card == "E2" || card == "A12") Assert.AreEqual(1, ghosts.Count, card + ": tek hayalet (D7 / G4)");
                foreach (var g in ghosts)
                {
                    Assert.AreEqual("dron", g.type, "Core dron uyandırır");
                    var rs = g.model.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
                    Assert.IsNotEmpty(rs);
                    Assert.IsTrue(rs.All(r => r.sharedMaterials.All(m => m == board.DesignMarks.ghostModel)), "bütün ağlar hayaletin malzemesiyle");
                    Assert.IsTrue(rs.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off && !r.receiveShadows), "gölgesiz");
                    Assert.AreEqual(0f, Mathf.DeltaAngle(-board.DesignMarks.ghostYawRad * Mathf.Rad2Deg, g.model.transform.eulerAngles.y), 0.01f, "tasarımın yönü");
                    Assert.Less(Vector3.Distance(Flat(g.model.transform.position), Flat(RaidBoard3D.W(g.key % 8, g.key / 8))), 0.01f, "karesinde");
                    Assert.IsFalse(g.model.GetComponentsInChildren<Collider>().Any(x => x.enabled), "tıklanmaz");
                }

                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                        if (Baskin.CellAt(B, x, y).O?.K == "spawner")
                            Assert.AreEqual(B.Params.Region == "sea", board.ObjectPiece(x, y).transform.Find("Visual/GLB_kok/kopya_kabini") != null, card + " kopya dolabı " + Sq(x, y) + ": EDDY'de kabin");
            });
        }

        /// <summary>Ek5-G8a: kartın duvar giydirmesi yalnız kartın turunda; tur geçince karolar kitin kuralına (<see cref="RaidTileMask.For(Baskin.BState, int, int)"/>) döner.</summary>
        [Test]
        public void CardTiles_OnlyOnTheCardsTurn()
        {
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A8").Hard);
                var B = live.State;
                var board = live.Board;
                Assert.IsTrue(board.TileSkin(1, 3).AppliedIsolated, "B5 duvar2 (kartın turunda)");
                B.Turn++;
                board.Sync(B, live.MarksFor(live.Current));
                foreach (var (u, v) in Rev6Ek4RaidScenes.SpecOf("A8").Walls)
                {
                    var rule = RaidTileMask.For(B, u, v);
                    var skin = board.TileSkin(u, v);
                    Assert.AreEqual(rule.Isolated, skin.AppliedIsolated, Sq(u, v) + " ayrık: kural");
                    Assert.AreEqual(rule.Mask, skin.AppliedMask, Sq(u, v) + " maske: kural");
                }
            });
        }

        /// <summary>
        /// Ek5-G8a (Ek5-E5b, Ek5-V192): A7'de Walter suda ve kilitli, seçili: kartında KİLİTLİ damgası, yetenek satırları kapalı (kayıt 28: Hareket ve plaka satırı yok).
        /// Kilit Core'un (<c>Unit.Locked</c>); kartın turunda yalnız sunum okur.
        /// </summary>
        [Test]
        public void A7_WalterLockedInWater_StampAndEveryRowOff()
        {
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A7").Hard);
                var B = live.State;
                var walter = Mate(B, 'E');
                Assert.IsTrue(walter.Locked, "kilitli");
                Assert.IsTrue(Baskin.CellAt(B, walter.X, walter.Y).Flood, "suda (D5)");
                Assert.IsFalse(Baskin.CanMove(B, walter), "yürüyemez");
                Assert.IsFalse(Baskin.CanAct(B, walter), "suda eylem yok");
                var vm = live.Current;
                // Kayıt 28: kartın harfi seçim anahtarı (cep sırası, Baskin.UnitKey); kartta yalnız kitlerin yetenek satırları (Hareket ve plaka satırı yok)
                Assert.AreEqual(Baskin.UnitKey(B, walter), vm.UnitCard?.Letter, "Walter seçili");
                Assert.AreEqual(Loc.T("KİLİTLİ"), vm.UnitCard.Stamp, "damga");
                Assert.GreaterOrEqual(vm.UnitRows.Length, 1, "satırlar: en az EMP kitinin yeteneği");
                Assert.IsTrue(vm.UnitRows.All(row => row.Used), "bütün satırlar kapalı: " + string.Join(", ", vm.UnitRows.Select(row => row.Text + " " + row.Used)));
            });
        }

        /// <summary>
        /// Ek5-G8a: kartın kural nesneleri durum dosyasının yönünde: A5'in durakları A (B8) 0°, B (H3) 90° (r −π/2), kabin A'da; A9'un memeleri
        /// D5 (A) ve F2 (B) 0°; A1'in konteyneri C3'ten kalkmış, F3'ün üstünde asılı.
        /// </summary>
        [Test]
        public void RuleObjects_FaceTheStateFile()
        {
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A5").Hard);
                var lifts = live.Board.RuleModels.Lifts;
                Assert.AreEqual(2, lifts.Count, "iki durak");
                var a = lifts.Single(l => l.Sign == 0); var b = lifts.Single(l => l.Sign == 1);
                Assert.Less(Vector3.Distance(Flat(a.transform.position), Flat(RaidBoard3D.W(1, 0))), 0.01f, "A durağı B8");
                Assert.Less(Vector3.Distance(Flat(b.transform.position), Flat(RaidBoard3D.W(7, 5))), 0.01f, "B durağı H3");
                AssertYaw(0, a.transform.eulerAngles.y, "A durağı");
                AssertYaw(90, b.transform.eulerAngles.y, "B durağı (r −π/2)");
                Assert.IsTrue(a.HasCabin && !b.HasCabin, "kabin A'da");
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A9").Hard);
                var nozzles = live.Board.RuleModels.Nozzles;
                Assert.AreEqual(2, nozzles.Count, "iki meme");
                foreach (var n in nozzles) AssertYaw(0, n.transform.eulerAngles.y, "meme " + n.Sign);
                Assert.IsTrue(live.Board.RuleModels.Cloud != null && live.Board.RuleModels.Cloud.activeInHierarchy, "A bulutu dolu");
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A1").Hard);
                var rm = live.Board.RuleModels;
                Assert.IsNotNull(rm.Hanging, "asılı konteyner");
                Assert.AreEqual(5 * Baskin.N + 5, rm.HangingOver, "F3'ün üstünde");
                Assert.AreEqual(5 * Baskin.N + 2, rm.HangingFrom, "C3'ten kalktı");
            });
        }

        // ---------------------------------------------------------------- Ek5-G8b

        /// <summary>
        /// Ek5-G8b (Ek5-V377): EDDY'nin duvar3'ü (E1–E3: H3, G6) kitte yok; kartın turunda karonun yerinde <c>Rev3Raid/Wall3_sea</c> modeli
        /// (karenin ortasında, yaw 0; adı "Kart modeli x,y"), karonun gövdesi ve köprüleri gizli. Tur geçince model kalkar, karo kitin kuralına döner.
        /// </summary>
        [Test]
        public void CardModels_Wall3_ReplacesTheTileOnTheCardsTurn()
        {
            var s = Rev6Ek4RaidScenes.SpecOf("E1");
            CollectionAssert.AreEquivalent(new[] { (7, 5), (6, 2) }, s.Wall3, "duvar3 H3, G6");
            var models = Rev6Ek4RaidScenes.CardModels(s);
            Assert.AreEqual(2, models.Count);
            foreach (var kv in models) { Assert.AreEqual(Rev6Ek4RaidScenes.Wall3SeaPath, UnityEditor.AssetDatabase.GetAssetPath(kv.Value.Prefab)); Assert.AreEqual(0f, kv.Value.Yaw); }
            Assert.AreEqual(0, Rev6Ek4RaidScenes.CardModels(Rev6Ek4RaidScenes.SpecOf("A1")).Count, "duvar3'süz kartta model yok");
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "E1").Hard);
                var board = live.Board;
                foreach (var (u, v) in s.Wall3)
                {
                    var m = board.CardModel(u, v);
                    Assert.IsNotNull(m, "model " + Sq(u, v));
                    Assert.Less(Vector3.Distance(Flat(m.transform.position), Flat(RaidBoard3D.W(u, v))), 0.01f, Sq(u, v) + " karenin ortasında");
                    AssertYaw(0, m.transform.eulerAngles.y, Sq(u, v) + " yaw");
                    var skin = board.TileSkin(u, v);
                    Assert.IsFalse(skin.Body.gameObject.activeSelf, Sq(u, v) + " karonun gövdesi gizli");
                }
                var B = live.State;
                B.Turn++;
                board.Sync(B, live.MarksFor(live.Current));
                foreach (var (u, v) in s.Wall3)
                {
                    Assert.IsNull(board.CardModel(u, v), Sq(u, v) + ": tur geçince model kalkar");
                    Assert.IsTrue(board.TileSkin(u, v).Body.gameObject.activeSelf, Sq(u, v) + ": karo geri");
                }
            });
        }

        /// <summary>
        /// Ek5-G8b (Ek5-S154, S155 a): yükleyici tasarımın inceleme karesinin üstüne gelir. Kural karesinde birim ya da makine dururken kural bu tur
        /// orada işliyorsa (Ek5-S154 d) kart kuralın kartı (A3: D5'te robot, A7: D5'te Walter): başlık "KURAL · kare", CAN yok, iki satır, şerit
        /// ve başlık kuralın renginde. Kural karesi olmayan makine karesinde makinenin kartı (A9 G7, CAN'lı).
        /// </summary>
        [TestCase("A3", "DÖKÜM OLUĞU · D5", "tur sonunda içindeki −1", "geçilir, üstünde durulmaz")]
        [TestCase("A7", "SU · D5", "suda: eylem yok, yalnız yürür", "kilitli: bu tur yürüyemez de")]
        [TestCase("A12", "ROBOT KOL · D5", "tur sonunda E5’e vurur: −1", "sonra güneye döner")]
        public void Inspect_RuleTileWithUnit_ShowsTheRuleCard(string card, string title, string line1, string line2)
        {
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, card);
                Assert.IsEmpty(r.Hard, r.Text);
                var s = Rev6Ek4RaidScenes.SpecOf(card);
                var (u, v) = s.Inspect.Value;
                if (card != "A12") Assert.IsNotNull(Baskin.UnitAt(live.State, u, v), "karede birim");
                var vm = live.Current;
                var c = vm.HoverCard;
                Assert.IsNotNull(c, "kart açık");
                Assert.AreEqual(title, c.Title);
                Assert.AreEqual(0, c.Max, "CAN satırı yok");
                CollectionAssert.AreEqual(new[] { line1, line2 }, c.Rows.Select(x => x.Text).ToArray());
                Assert.IsTrue(c.Rule.HasValue && c.RuleTitle.HasValue, "şerit ve başlık rengi");
                Assert.AreEqual(c.Rule, vm.InspectStrip, "şerit");
                Assert.AreEqual(c.RuleTitle, vm.InspectTitleColor, "başlık rengi");
                Assert.IsTrue(r.Ok.Any(x => x.StartsWith("inceleme " + Sq(u, v), System.StringComparison.Ordinal)), "denetimde tutan: " + r.Text);
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A9").Hard);
                var c = live.Current.HoverCard;
                Assert.IsNotNull(c);
                Assert.Greater(c.Max, 0, "makine kartı CAN'lı (kural karesi değil)");
                Assert.IsFalse(c.Rule.HasValue, "şerit yok");
            });
        }

        /// <summary>
        /// Ek5-H1b (Ek5-S156 a): yükleyicinin E1 (Agnes E7 → F2) ve E3 (Quinn yükle C3 → D8) kartında seçili kişinin yolu bandı geçer: varış karesinin
        /// kartı bandın kartı. Başlık kare (tesisin girişinde "D8 · ÇIKIŞ"), CAN yok, adım satırı tasarımın kalıbı "3 adım: 1 + bant + 2", şerit
        /// kuralın mark'ı (#7A44C8), başlık uiText'i (#C9AAF2). E3'ün ikinci satırı Core'un bitiş kuralından (Ek5-S7 c; Agnes ve Walter tahtada:
        /// Ek5-S168). Yolun bantta bedava üç adımı tek ince parça (pathFree; kendi ağı ve malzemesi).
        /// </summary>
        [TestCase("E1", "F2", "bantta ok yönü bedava", Rev6Ek4RaidScenes.WalkCard)]
        [TestCase("E3", "D8 · ÇIKIŞ", "yük kapıda: tahtada kalan 2", Rev6Ek4RaidScenes.ExitLine)]
        public void Inspect_BeltWalk_ShowsTheBeltCardAndThinPath(string card, string title, string line2, string gap)
        {
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, card);
                Assert.IsEmpty(r.Hard, r.Text);
                var vm = live.Current;
                var c = vm.HoverCard;
                Assert.IsNotNull(c, "kart açık");
                Assert.AreEqual(title, c.Title);
                Assert.AreEqual(0, c.Max, "CAN satırı yok");
                CollectionAssert.AreEqual(new[] { "3 adım: 1 + bant + 2", line2 }, c.Rows.Select(x => x.Text).ToArray());
                var style = RaidRuleStyles.Live.For("bant");
                Assert.AreEqual(style.Mark, c.Rule, "şerit kuralın mark'ı");
                Assert.AreEqual(style.Ui, c.RuleTitle, "başlık kuralın uiText'i");
                Assert.AreEqual(c.Rule, vm.InspectStrip, "şerit");
                Assert.AreEqual(c.RuleTitle, vm.InspectTitleColor, "başlık rengi");
                CollectionAssert.AreEqual(new[] { false, true, true, true, false, false }, RaidInspectText.FreeSteps(live.State, vm.MovePath), "1 + bant + 2");
                var layer = live.Board.DesignLayer;
                Assert.IsNotNull(layer.PathMesh, "sayılan parçalar");
                Assert.IsNotNull(layer.PathFreeMesh, "bedava parça");
                // Ek5-H1b düzeltmesi (Ek5-V388): tasarımın E1 ve E3'ünde önizleme yazısı yok (E3'te ÇIKAR yok; çıkışı kart söyler)
                Assert.IsEmpty(ActivePreviewTexts(live.Board), "önizleme yazısı yok");
                var (iu, iv) = Rev6Ek4RaidScenes.SpecOf(card).Inspect.Value;
                string where = "inceleme " + Sq(iu, iv);
                if (gap == Rev6Ek4RaidScenes.WalkCard) Assert.IsTrue(r.Ok.Any(x => x.StartsWith(where, System.StringComparison.Ordinal)), "denetimde tutan: " + r.Text);
                else Assert.IsTrue(r.Data.Any(x => x.StartsWith(where, System.StringComparison.Ordinal) && x.EndsWith("[" + gap + "]", System.StringComparison.Ordinal)), "denetimde " + gap + ": " + r.Text);
            });
        }

        /// <summary>Tahtanın açık önizleme yazıları (ÇIKAR, −N, DÜŞER; <c>RaidBoard3D.paperLabels</c>).</summary>
        static List<RaidWorldLabel> ActivePreviewTexts(RaidBoard3D board) =>
            ((List<RaidWorldLabel>)typeof(RaidBoard3D).GetField("paperLabels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board))
                .Where(p => p != null && p.gameObject.activeSelf).ToList();

        /// <summary>
        /// Ek5-H1b düzeltmesi (doğrulayıcının 1. ve 2. bulgusu; Ek5-V387, Ek5-V388): yükleyicinin E3'ünde Quinn yükle C3 → D8 bandı geçer. Çıkışta
        /// bandın kartı bugünkü çıkış kartının uyarılarını da taşır: yatan düşen ve yerdeki yük "Yerde kalan: …" (Ek5-S82 b), yükü taşıyan köpek
        /// tahtadayken son uzman çıkarsa yük kaybı; en çok dört satır. Tahtada ÇIKAR yazısı yok (tasarımın E3'ü). Bandı geçmeyen çıkış yürüyüşünde
        /// (Agnes B7 → D8) bugünkü gibi ÇIKAR ve bugünkü çıkış kartı.
        /// </summary>
        [Test]
        public void Inspect_BeltExit_KeepsWhoStaysBehind_NoExitTag()
        {
            void Rehover(LiveRaidDataSource live, int u, int v)
            {
                live.ClearHover(); live.Hover(new Vector2Int(u, v));
                typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(live, true);
                typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null).Invoke(live, new object[] { true });
            }
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, "E3");
                Assert.IsEmpty(r.Hard, r.Text);
                var B = live.State;
                var (u, v) = Rev6Ek4RaidScenes.SpecOf("E3").Inspect.Value;
                Baskin.Unit Who(char letter) => B.Units.First(x => Baskin.IsSpecialist(x) && Rev6Ek4RaidScenes.Is(x, letter));
                Baskin.Unit agnes = Who('T'), walter = Who('E'), quinn = Who('A');
                string[] BeltRows()
                {
                    Rehover(live, u, v);
                    var c = live.Current.HoverCard;
                    Assert.IsNotNull(c, "kart açık");
                    Assert.AreEqual("D8 · ÇIKIŞ", c.Title, "bandın kartı");
                    Assert.IsTrue(c.Rule.HasValue, "bandın şeridi");
                    Assert.LessOrEqual(c.Rows.Length, RaidInspectText.MaxLines);
                    Assert.IsEmpty(ActivePreviewTexts(live.Board), "bandı geçen çıkışta ÇIKAR yazısı yok");
                    return c.Rows.Select(x => x.Text).ToArray();
                }

                // Bandı geçmeyen çıkış yürüyüşü: Agnes B7 → D8, KAPIYA ve bugünkü çıkış kartı (kayıt 28: seçim anahtarı cep sırası)
                live.Select(Baskin.UnitKey(B, agnes));
                Rehover(live, u, v);
                Assert.IsFalse(RaidInspectText.FreeSteps(B, live.Current.MovePath)?.Any(f => f) == true, "kurulum: Agnes'in yolu bandı geçmiyor");
                var tags = ActivePreviewTexts(live.Board);
                Assert.AreEqual(1, tags.Count, "KAPIYA");
                // 22 Aralık 2026: kapıya basan çıkmaz (Çık satırı): yazı ÇIKAR değil KAPIYA
                if (tags[0].Box != null) Assert.AreEqual(Loc.T("KAPIYA"), tags[0].Box.CaptionText);
                Assert.AreEqual(Loc.T("Çıkış"), live.Current.HoverCard.Title, "bugünkü çıkış kartı");
                Assert.IsFalse(live.Current.HoverCard.Rule.HasValue, "şeritsiz");

                live.Select(Baskin.UnitKey(B, quinn));
                Assert.AreEqual(quinn.Id, B.Carrier, "kurulum: yük Quinn'de");
                // Walter F7'de yatıyor: yükü taşıyan çıkarken Agnes kalır
                walter.Dead = true; walter.Hp = 0;
                var left = FacilityRaidText.LeftBehindRow(B);
                Assert.IsNotNull(left, "kurulum: yerde kalan yok");
                CollectionAssert.AreEqual(new[] { "3 adım: 1 + bant + 2", "yük kapıda: tahtada kalan 1", left.Text }, BeltRows());

                // Yük yerde (B7), Agnes çıkmış: Quinn son uzman; satır yükü de sayar
                agnes.Out = true; B.Carrier = 0; B.CargoX = agnes.X; B.CargoY = agnes.Y;
                left = FacilityRaidText.LeftBehindRow(B);
                StringAssert.Contains(FacilityMoveText.Who(walter), left.Text);
                CollectionAssert.AreEqual(new[] { "3 adım: 1 + bant + 2", "son uzman: çıkınca baskın biter", left.Text }, BeltRows());

                // Yük köpekte, köpek tahtada: son uzman çıkarsa yük kaybedilir
                int hp = Baskin.UnitTypes["kopek"].Hp;
                var dog = new Baskin.Unit { Id = B.NextId++, Type = "kopek", Side = 'p', Class = Baskin.ClassDog, Owner = 0, X = agnes.X, Y = agnes.Y, Hp = hp, Max = hp };
                B.Units.Add(dog); B.CargoX = B.CargoY = -1; B.Carrier = dog.Id;
                left = FacilityRaidText.LeftBehindRow(B);
                CollectionAssert.AreEqual(new[] { "3 adım: 1 + bant + 2", "son uzman: çıkınca baskın biter", left.Text, "Köpek yükle kalırsa yük kaybedilir" }, BeltRows());
            });
        }

        /// <summary>
        /// Ek5-H1a (Ek5-S154 d, Ek5-V386): birimin ya da makinenin durduğu kural karesinde kural bu tur orada işlemiyorsa kart birimin ya da
        /// makinenin kartı. E2: bant karesindeki (D6) ÇOĞALTICI'nın makine kartı (tasarımın E2'si: CAN'lı, şerit yok, başlık YZ'nin renginde);
        /// denetimde E2'nin satırı bant makinesinin eski sınıfı (Ek5-S160) değil. A10: Tampon F1'de (açık kenar); yetenek kurulu değilken
        /// Tampon'un kartı, Agnes'in sabotajı kurulunca (düşme önizlemesi, karar anı) kuralın kartı "AÇIK KENAR · F1".
        /// </summary>
        [Test]
        public void Inspect_RuleTileWithUnit_RuleIdle_ShowsTheUnitCard()
        {
            void Rehover(LiveRaidDataSource live, int u, int v)
            {
                live.ClearHover(); live.Hover(new Vector2Int(u, v));
                typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(live, true);
                typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null).Invoke(live, new object[] { true });
            }
            bool RuleTile(Baskin.BState B, int u, int v, string key)
            {
                var hv = Baskin.Hazards(B);
                return hv.Marks.Any(m => m.X == u && m.Y == v && RaidRuleStyle.RuleKeyForKind(m.Kind) == key)
                       || hv.Edges.Any(e => e.X == u && e.Y == v && RaidRuleStyle.RuleKeyForKind(e.Kind) == key);
            }
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, "E2");
                Assert.IsEmpty(r.Hard, r.Text);
                var s = Rev6Ek4RaidScenes.SpecOf("E2");
                var (u, v) = s.Inspect.Value;
                var m = Baskin.UnitAt(live.State, u, v);
                Assert.IsNotNull(m, "D6'da çoğaltıcı");
                Assert.AreEqual('e', m.Side, "makine");
                Assert.IsTrue(RuleTile(live.State, u, v, "bant"), "D6 bandın karesi");
                var c = live.Current.HoverCard;
                Assert.IsNotNull(c, "kart açık");
                Assert.AreEqual(s.InspectTitle, c.Title, "makinenin kartı");
                Assert.Greater(c.Max, 0, "makine kartı CAN'lı");
                Assert.IsFalse(c.Rule.HasValue || c.RuleTitle.HasValue, "şerit yok");
                Assert.IsNull(live.Current.InspectStrip, "şerit yok");
                Assert.AreEqual(RaidInspectTone.Ai, c.Tone, "başlık YZ'nin renginde");
                Assert.IsFalse(r.Data.Any(d => d.Contains("Ek5-S160")), r.Text);
            });
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, "A10");
                Assert.IsEmpty(r.Hard, r.Text);
                var (u, v) = Rev6Ek4RaidScenes.SpecOf("A10").Inspect.Value;
                var m = Baskin.UnitAt(live.State, u, v);
                Assert.IsNotNull(m, "F1'de Tampon");
                Assert.IsTrue(RuleTile(live.State, u, v, "katar"), "F1 açık kenar");
                var c = live.Current.HoverCard;
                Assert.Greater(c.Max, 0, "kural işlemiyor: makinenin kartı");
                Assert.IsFalse(c.Rule.HasValue, "şerit yok");
                live.Arm();
                Assert.IsTrue(live.Armed, "sabotaj kurulu");
                Rehover(live, u, v);
                c = live.Current.HoverCard;
                Assert.AreEqual("AÇIK KENAR · F1", c.Title, "düşme önizlemesi: kuralın kartı");
                Assert.AreEqual(0, c.Max);
                CollectionAssert.AreEqual(new[] { "Tampon güneye itilir, vagondan düşer", "kural taraf seçmez: ekip de düşer" }, c.Rows.Select(x => x.Text).ToArray());
                Assert.IsTrue(c.Rule.HasValue, "şerit");
            });
        }

        /// <summary>
        /// Ek5-G8b: aynı açılışta art arda kurulan kartlar önceki kartın ekran etiketlerini taşımaz. Düzenleme modunda etiketin OnDestroy'u
        /// çalışmaz (Play'de ekran kutusunu o siler); tahta Build'de sahipsiz kutuları kaldırır (<c>SweepScreenLabels</c>). A9'dan (dört makine,
        /// bulut) sonra A1 kurulunca tuvaldeki her kutunun bir etiketi var ve kutu sayısı A1'in taze açılışındakiyle aynı.
        /// </summary>
        [Test]
        public void Chained_SecondCard_KeepsNoLabelsOfTheFirst()
        {
            int fresh = 0;
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A1").Hard);
                fresh = Boxes(live).Count;
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A9").Hard);
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A1").Hard);
                var boxes = Boxes(live);
                var owned = new HashSet<RaidScreenLabel>(live.Board.gameObject.scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<RaidWorldLabel>(true)).Where(l => l.Box != null).Select(l => l.Box));
                CollectionAssert.IsEmpty(boxes.Where(b => !owned.Contains(b)).Select(b => b.name).ToList(), "sahipsiz kutu yok");
                Assert.AreEqual(fresh, boxes.Count, "kutu sayısı taze açılıştaki gibi");
            });
        }

        /// <summary>
        /// Ek5-G8b (Ek5-S155 a, SOĞUK KORİDOR :134): A8'de Core'un robotu F4'e nişanlı (Ek4-V160), Quinn'in karesine (D4) nişan yok: kartın
        /// ikinci satırı lejant, denetimde veri farkı [Ek4-V160]. Robotun niyeti tasarımınki gibi batıya atış olunca (hedefi Core'un
        /// IntentTarget'ı: ilk birim Quinn) ikinci satır kalıp: "robotun 1’i Quinn’e 2 vurur" (atış 1 + koridor 1).
        /// </summary>
        [Test]
        public void Inspect_ColdAisle_SecondRowIsTheAimedHit()
        {
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, "A8");
                Assert.IsEmpty(r.Hard, r.Text);
                StringAssert.Contains("[" + Rev6Ek4RaidScenes.IntentRule + "]", string.Join("\n", r.Data.Where(d => d.StartsWith("inceleme D4", System.StringComparison.Ordinal))), r.Text);
                var c = live.Current.HoverCard;
                Assert.AreEqual("SOĞUK KORİDOR · D4", c.Title);
                Assert.AreEqual("koridorda darbe +1", c.Rows[0].Text);
                Assert.AreEqual(FacilityConditionText.PlanColdAisle, c.Rows[1].Text, "nişan yok: lejant");
                var B = live.State;
                var bot = B.Units.Single(u => u.Side == 'e' && Baskin.OnBoard(u) && u.X == 6 && u.Y == 4);
                bot.Intent = new Baskin.Intent { Kind = "shoot", Dir = 3 };
                live.ClearHover(); live.Hover(new Vector2Int(3, 4));
                typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(live, true);
                typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null).Invoke(live, new object[] { true });
                c = live.Current.HoverCard;
                CollectionAssert.AreEqual(new[] { "koridorda darbe +1", "robotun 1’i Quinn’e 2 vurur" }, c.Rows.Select(x => x.Text).ToArray());
            });
        }

        /// <summary>
        /// Ek5-G8b düzeltmesi (Ek5-V378): kural kartının hasar sayısı karedeki birimin Core uyarısından (zırh, buz ve olay hasarı tavanı dahil), sabitten
        /// değil. A1: Walter'ın zırh plakası vincin darbesini karşılar; ikinci satır Core'un uyarısı, denetimde veri farkı [Ek5-V371]; plaka
        /// kalkınca tasarımın satırı "altındaki −1, doğuya itilir". A3: oluktaki robot zırhlıysa birinci satır Core'un uyarısı. A12: vurulan karedeki
        /// robot zırhlıysa satırda sayı yok.
        /// </summary>
        [Test]
        public void Inspect_RuleCard_DamageComesFromCoresWarning()
        {
            string[] Rows(LiveRaidDataSource live) => live.Current.HoverCard.Rows.Select(x => x.Text).ToArray();
            void Rehover(LiveRaidDataSource live, int u, int v)
            {
                live.ClearHover(); live.Hover(new Vector2Int(u, v));
                typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(live, true);
                typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null).Invoke(live, new object[] { true });
            }
            string WarnOf(Baskin.BState B, Baskin.Unit u) => Baskin.Hazards(B).Warnings.First(w => w.Unit == u.Id).Text;
            WithLive(live =>
            {
                var r = Rev6Ek4RaidScenes.Apply(live, "A1");
                Assert.IsEmpty(r.Hard, r.Text);
                var B = live.State;
                var walter = Baskin.UnitAt(B, 5, 5);
                Assert.IsNotNull(walter, "F3'te Walter");
                Assert.AreEqual(0, Baskin.Hazards(B).Warnings.First(w => w.Unit == walter.Id).Damage, "Core: zırh karşılar");
                CollectionAssert.AreEqual(new[] { "konteyner bu tur sonunda iner", WarnOf(B, walter) }, Rows(live));
                Assert.IsTrue(r.Data.Any(d => d.StartsWith("inceleme F3", System.StringComparison.Ordinal) && d.EndsWith("[" + Rev6Ek4RaidScenes.EventGap + "]", System.StringComparison.Ordinal)), r.Text);
                walter.Armor = 0; walter.Ice = 0;
                Rehover(live, 5, 5);
                CollectionAssert.AreEqual(new[] { "konteyner bu tur sonunda iner", "altındaki −1, doğuya itilir" }, Rows(live), "plakasız: tasarımın satırı");
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A3").Hard);
                var B = live.State;
                var bot = Baskin.UnitAt(B, 3, 3);
                Assert.IsNotNull(bot, "D5'te robot");
                bot.Armor = 1;
                Rehover(live, 3, 3);
                CollectionAssert.AreEqual(new[] { WarnOf(B, bot), "geçilir, üstünde durulmaz" }, Rows(live), "zırhlı: Core'un uyarısı");
            });
            WithLive(live =>
            {
                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "A12").Hard);
                var B = live.State;
                var bot = Baskin.UnitAt(B, 4, 3);
                Assert.IsNotNull(bot, "E5'te robot");
                bot.Armor = 1;
                Rehover(live, 3, 3);
                CollectionAssert.AreEqual(new[] { "tur sonunda E5’e vurur", "sonra güneye döner" }, Rows(live), "darbe karşılanır: sayı yok");
            });
        }

        static List<RaidScreenLabel> Boxes(LiveRaidDataSource live) =>
            live.Board.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidScreenLabel>(true)).ToList();
    }
}
