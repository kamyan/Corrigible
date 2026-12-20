using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Kit = Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E6b · inceleme kartının kısa satırları (PROMPT_rev6_ek5.md §3.8; metinler Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md §1, §4, §5):
    /// makine, yeni gelen, vurmayan niyet, yürünebilen ve vurulacak kare, sivil sunucu, vuruş önizlemesi; kartta en çok dört satır, kalkan satırlar kartta
    /// yok. Beklenen metinler iki dilde elle yazılıdır. Düz zeminli örnek tahta: üç uzman sol altta, hedef dolabı sağ üstte, bir makine. Sahnesiz.
    /// </summary>
    public sealed class RaidInspectRowsTests
    {
        GameObject owner; LiveRaidDataSource source; DeskLang lang;
        Baskin.BState B; Baskin.Unit foe;
        /// <summary>Ek5-G8b: kural stillerinin anahtarları (<see cref="RaidRuleCardText"/>'in adları; kural kartını tanımak için).</summary>
        static readonly string[] RuleKeys = { "vinc", "kabin", "bant", "yalpa", "katar", "yangin", "dokum", "varil", "kaynak", "firtina", "su", "soguk", "bulut" };

        [SetUp]
        public void Setup()
        {
            lang = DeskLoc.Instance.Lang; DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            owner = new GameObject("Kart verisi"); owner.SetActive(false); source = owner.AddComponent<LiveRaidDataSource>();
            var so = new SerializedObject(source); so.FindProperty("theme").objectReferenceValue = SadeTheme.Active; so.ApplyModifiedPropertiesWithoutUndo();
            Open();
        }

        [TearDown]
        public void Cleanup() { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(owner); }

        /// <summary>Düz tahta: uzmanlar A1, B1, C1'de; dolap H8'de; tek makine (bakım robotu, 2 can, niyetsiz) E5'te (kare adının rakamı alttan: y 7 = 1). Uyanma ve olay yok.</summary>
        void Open()
        {
            B = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
            foreach (var c in B.Cells) { c.T = "floor"; c.O = null; c.Smoke = false; c.Phase = 0; }
            B.Spawns.Clear(); B.Rubble.Clear(); B.Ev = null; At(7, 0).O = new Baskin.Obj { K = "node", Hp = 3, Max = 3 };
            int i = 0; foreach (var u in B.Units.Where(u => u.Side == 'p')) Kit.Put(u, i++, 7);
            var foes = B.Units.Where(u => u.Side == 'e').ToList(); foreach (var e in foes) { e.Dead = true; e.Intent = null; }
            foe = foes[0]; Become(foe, "bakim", 2, 4, 3); foe.Armor = 0;
            source.OpenForValidation(B);
            foreach (var u in B.Units.Where(u => u.Side == 'p')) { u.Armor = 0; u.Moved = u.Acted = false; }
        }

        Baskin.Cell At(int x, int y) => Baskin.CellAt(B, x, y);
        Baskin.Unit Person(string type) => B.Units.First(u => u.Side == 'p' && u.Type == type);

        static void Become(Baskin.Unit u, string type, int hp, int x, int y) { u.Type = type; u.Dead = false; u.Max = hp; u.Hp = hp; u.X = x; u.Y = y; u.Order = 1; u.Idle = false; }

        /// <summary>Makinenin niyeti: yön 0 kuzey, 1 doğu, 2 güney, 3 batı.</summary>
        void Aim(string kind, int dir, int range = 8) { foe.Intent = new Baskin.Intent { Kind = kind, Dir = dir, Range = range }; }

        string[] Rows(int x, int y) => Texts(Kit.Card(source, new Vector2Int(x, y)));
        static string[] Texts(RaidInspectorModel card) => card.Rows.Select(r => string.IsNullOrEmpty(r.Detail) ? r.Text : r.Text + " · " + r.Detail).ToArray();

        /// <summary>
        /// Ek5-H1b (Ek5-S156 a): bandı geçen yolun adım satırı tasarımın kalıbıyla (astates8.js E1, E3), iki dilde: sayılan adımlar bedava parçalarla
        /// (ardışık bedava adımlar tek "bant") bölünür, ilk sayı toplam bedel; bedava adımsız yolda satır yok. Örnek tahtada yürüyen yol yok: adımlar
        /// sayılan (<see cref="RaidInspectText.FreeSteps"/> null).
        /// </summary>
        [Test]
        public void BeltSteps_DesignPattern_TwoLanguages()
        {
            var e1 = new[] { false, true, true, true, false, false };
            Assert.AreEqual("3 adım: 1 + bant + 2", RaidInspectText.BeltSteps(e1));
            Assert.AreEqual("1 adım: bant + 1", RaidInspectText.BeltSteps(new[] { true, true, false }));
            Assert.AreEqual("2 adım: 1 + bant + 1 + bant", RaidInspectText.BeltSteps(new[] { false, true, false, true }));
            Assert.AreEqual("0 adım: bant", RaidInspectText.BeltSteps(new[] { true, true }));
            Assert.IsNull(RaidInspectText.BeltSteps(new[] { false, false }));
            Assert.IsNull(RaidInspectText.BeltSteps(null));
            Assert.IsNull(RaidInspectText.FreeSteps(B, new[] { new Vector2Int(0, 7), new Vector2Int(0, 6) }), "yürüyen yolsuz tahta");
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            try
            {
                Assert.AreEqual("3 steps: 1 + belt + 2", RaidInspectText.BeltSteps(e1));
                Assert.AreEqual("1 step: belt + 1", RaidInspectText.BeltSteps(new[] { true, true, false }));
            }
            finally { DeskLoc.Instance.SetLanguage(DeskLang.Tr); }
        }

        /// <summary>Aynı kartın satırları iki dilde: önce Türkçe, sonra İngilizce.</summary>
        void Both(int x, int y, string[] tr, string[] en)
        {
            CollectionAssert.AreEqual(tr, Rows(x, y)); DeskLoc.Instance.SetLanguage(DeskLang.En);
            try { CollectionAssert.AreEqual(en, Rows(x, y)); } finally { DeskLoc.Instance.SetLanguage(DeskLang.Tr); }
        }

        /// <summary>Vuran makine (R01, R10): nereye vurduğu ve sırası; kural, zırh ve imza satırları kartta yok. Niyeti yokken makinenin kuralı yazılır (Ek5-S117 a).</summary>
        [Test]
        public void Machine_SaysWhereItStrikesAndWhen()
        {
            Kit.Put(Person("tek"), 4, 5); foe.Armor = 1; B.Params.Signature = "bakim"; Aim("shoot", 2);
            Both(4, 3, new[] { "E3’e vurur · sıra 1" }, new[] { "hits E3 · order 1" });
            var card = Kit.Card(source, new Vector2Int(4, 3)); Assert.AreEqual((2, 2, -1, true), (card.Hp, card.Max, card.HpAfter, card.Armored), "zırhı kalkan söyler"); Assert.IsTrue(card.Rows[0].Icon == "ic_bolt_s");
            foreach (var gone in new[] { Baskin.UnitTypes["bakim"].Desc, Loc.T("Zırh"), Loc.T("Bölgenin imza makinesi") }) Assert.IsFalse(card.Rows.Any(r => r.Text.Contains(gone)), "kartta yok: " + gone);

            foe.Intent = null;
            CollectionAssert.AreEqual(new[] { Baskin.UnitTypes["bakim"].Desc }, Rows(4, 3), "niyeti yokken kuralı");
        }

        /// <summary>Her niyet türünün satırı: vuranda sıra var, vurmayanda (onarım, kalkan, kilit, kırağı, itme, çekme) ad ve hedef kare; patlayan çevresine vurur.</summary>
        [TestCase("melee", "E5’e vurur · sıra 3", "hits E5 · order 3")]
        [TestCase("flame", "E5’e vurur · sıra 3", "hits E5 · order 3")]
        [TestCase("lob", "E5’e vurur · sıra 3", "hits E5 · order 3")]
        [TestCase("blast", "patlar · çevresine −1 · sıra 3", "blows · −1 around · order 3")]
        [TestCase("repair", "onarım → E5", "repair → E5")]
        [TestCase("shield", "kalkan → E5", "shield → E5")]
        [TestCase("lock", "kilit → E5", "lock → E5")]
        [TestCase("frost", "kırağı → E5", "frost → E5")]
        [TestCase("ram", "koşu darbesi → E5", "charge → E5")]
        [TestCase("pull", "çekiş → E5", "pull → E5")]
        [TestCase("thrust", "itki → E5", "thrust → E5")]
        public void IntentKinds_HaveTheirOwnRow(string kind, string tr, string en)
        {
            var aim = new Baskin.IntentView { Unit = foe.Id, Order = 3, Kind = kind, HasTarget = kind != "blast", TargetX = 4, TargetY = 3 };
            Assert.AreEqual(tr, RaidInspectText.IntentRow(B, aim, false).Text); Assert.AreEqual("yeni geldi · " + tr.Replace(" · sıra 3", ""), RaidInspectText.IntentRow(B, aim, true).Text);
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual(en, RaidInspectText.IntentRow(B, aim, false).Text); Assert.AreEqual("just arrived · " + en.Replace(" · order 3", ""), RaidInspectText.IntentRow(B, aim, true).Text);
        }

        /// <summary>Kesilen ve boşa giden niyetler: sise kesilen kendi satırıyla; hattında kimse olmayan atış vurmaz; hedefi olmayan yalnız sırasını söyler;
        /// niyetsiz gelen yalnız "yeni geldi".</summary>
        [Test]
        public void CutAndEmptyIntents()
        {
            Baskin.IntentView Aimed(bool target, bool none) => new Baskin.IntentView { Unit = foe.Id, Order = 2, Kind = "shoot", HasTarget = target, TargetNone = none, TargetX = 4, TargetY = 7 };
            Assert.AreEqual("ateş → E1", RaidInspectText.IntentRow(B, Aimed(true, true), false).Text);
            Assert.AreEqual("ateş · sıra 2", RaidInspectText.IntentRow(B, Aimed(false, false), false).Text);
            var cut = Aimed(true, false); cut.Smoked = true; Assert.AreEqual("Niyet 2 sise kesildi", RaidInspectText.IntentRow(B, cut, true).Text); Assert.IsTrue(RaidInspectText.IntentRow(B, cut, true).Good);
            Assert.AreEqual("yeni geldi", RaidInspectText.IntentRow(B, null, true).Text); Assert.IsNull(RaidInspectText.IntentRow(B, null, false));
        }

        /// <summary>Boş kare (R02): başlık karenin adı, seçili kişinin yolu ve orada beklerse ne olacağı. Seçili kişi yokken, yürüyüşü bitmişken, yetenek
        /// kuruluyken ve erişilmeyen karede satır yok; adı olan kare adıyla kalır.</summary>
        [Test]
        public void Tile_StepsAndSafety()
        {
            var tech = Person("tek"); Kit.Put(tech, 1, 6); Kit.Republish(source);
            source.ClearSelection(); Assert.AreEqual("B4", Kit.Card(source, new Vector2Int(1, 4)).Title); CollectionAssert.IsEmpty(Rows(1, 4), "seçili kişi yok");
            source.Select('T');
            Both(1, 4, new[] { "2 kare · güvenli" }, new[] { "2 tiles · safe" });
            Both(1, 5, new[] { "1 kare · güvenli" }, new[] { "1 tile · safe" });
            var card = Kit.Card(source, new Vector2Int(1, 4)); Assert.AreEqual(("B4", 0), (card.Title, card.Max)); Assert.IsTrue(card.Rows[0].Good);
            CollectionAssert.IsEmpty(Rows(7, 4), "erişilmeyen kare");
            At(1, 5).T = "cable"; card = Kit.Card(source, new Vector2Int(1, 5)); Assert.AreEqual("Elektrikli kanal", card.Title, "adı olan kare adıyla"); Assert.AreEqual("1 kare · güvenli", card.Rows[0].Text); At(1, 5).T = "floor";

            source.Arm(); Assert.IsTrue(source.Armed); CollectionAssert.IsEmpty(Rows(1, 4), "yetenek kuruluyken"); source.Arm();
            Assert.AreEqual(1, Rows(1, 4).Length); tech.Moved = true; CollectionAssert.IsEmpty(Rows(1, 4), "yürüyüşü bitmiş");
        }

        /// <summary>Vurulacak kare: Core'un tur sonu hasarı ("3 kare · −1"); hasarsız dokunuş adıyla ("kilit", zırhın karşıladığı vuruş). Oynanan tahta değişmez.</summary>
        [Test]
        public void Tile_StruckAtTheEndOfTheTurn()
        {
            var tech = Person("tek"); Kit.Put(tech, 1, 6); tech.Hp = tech.Max = 3; Become(foe, "dron", 1, 4, 4); Aim("shoot", 3); Kit.Republish(source); source.Select('T');
            Baskin.BState before = B.Clone();
            Both(1, 4, new[] { "2 kare · −1" }, new[] { "2 tiles · −1" }); CollectionAssert.AreEqual(new[] { "1 kare · güvenli" }, Rows(1, 5), "hattın dışı");
            Assert.AreEqual((before.Turn, before.Phase, before.FxList.Count, before.Log.Count), (B.Turn, B.Phase, B.FxList.Count, B.Log.Count)); Assert.AreEqual(before.Rs, B.Rs, "zar"); Assert.AreEqual((1, 6, 3), (tech.X, tech.Y, tech.Hp));

            tech.Armor = 1; CollectionAssert.AreEqual(new[] { "2 kare · ateş" }, Rows(1, 4), "zırh karşılar: hasar yok, kare güvenli de değil"); tech.Armor = 0;
            Become(foe, "kilit", 2, 4, 4); Aim("lock", 3); CollectionAssert.AreEqual(new[] { "2 kare · kilit" }, Rows(1, 4));
        }

        /// <summary>Kaçışın son turu: çıkış olmayan karede bekleyen uzman geride kalır ve ölür (Core tur sonunda hasar yazmadan düşürür). Kart "güvenli" demez,
        /// adımın altına onay panelinin satırını yazar; bir önceki turda aynı kare güvenlidir. Kanat odası, makine yok.</summary>
        [Test]
        public void Tile_LastTurnOfTheEscape_WaitingIsDeath()
        {
            var (_, session, room) = Kit.AttackRoom(); FacilityDeskKit.StartEscape(room); room.Turn = room.MaxTurns - 1;
            source.OpenForValidation(room); var tech = Kit.Team(room, "tek"); source.Select(Kit.Letter(tech));
            bool IsExit(Vector2Int t) => room.Exits.Any(p => p.X == t.x && p.Y == t.y);
            var walks = Baskin.Reachable(room, tech).Select(p => new Vector2Int(p.X, p.Y)).Where(t => Rows(t.x, t.y).Any(r => r.EndsWith(" · güvenli"))).ToList();
            Assert.GreaterOrEqual(walks.Count, 5, "kurulum: bir önceki turda güvenli kareler"); Assert.IsFalse(walks.Any(IsExit), "çıkışta çıkış satırları");

            room.Turn = room.MaxTurns; Kit.Republish(source);
            foreach (var t in walks)
            {
                string steps = RaidCellText.Tiles(Baskin.MovePath(room, tech, t.x, t.y).Count - 1); var card = Kit.Card(source, t);
                CollectionAssert.AreEqual(new[] { steps, tech.PersonName + " geride kalırsa kalıcı olarak ölür." }, Texts(card).Take(2), t.ToString()); Assert.IsFalse(card.Rows.Take(2).Any(r => r.Good), t + ": iyi haber değil");
                Assert.IsFalse(Texts(card).Any(r => r.Contains("güvenli")), t.ToString());
            }
            DeskLoc.Instance.SetLanguage(DeskLang.En); Assert.AreEqual(tech.PersonName + " dies for good if left behind.", Rows(walks[0].x, walks[0].y)[1]); DeskLoc.Instance.SetLanguage(DeskLang.Tr);

            var copy = room.Clone(); Assert.IsTrue(Baskin.DoMove(copy, tech.Id, walks[0].x, walks[0].y)); Baskin.EndTurn(copy); var end = copy.Units.First(v => v.Id == tech.Id);
            Assert.AreEqual((true, true, false), (end.Left, end.Dead, copy.FxList.Any(f => f.K == "dmg" && f.Unit == tech.Id)), "kartın söylediği Core'un sonucudur"); GC.KeepAlive(session);
        }

        /// <summary>Kart oyuncunun bilmediğini söylemez: kum fırtınasında uyanma yeri görünmez, orada beklemek hasar değil (<c>BState.Fog</c>). Fırtına yokken
        /// uyanma yeri tahtadadır ve kart hasarı yazar.</summary>
        [Test]
        public void Tile_HidesWhatTheStormHides()
        {
            var tech = Person("tek"); Kit.Put(tech, 1, 6); tech.Hp = tech.Max = 3; foe.Intent = null; Kit.Republish(source); source.Select('T'); B.Spawns.Add(new Baskin.Pt(1, 4));
            CollectionAssert.AreEqual(new[] { "2 kare · −1" }, Rows(1, 4), "görünen uyanma yeri");
            B.Fog = true; CollectionAssert.DoesNotContain(Rows(1, 4), "2 kare · −1"); CollectionAssert.Contains(Rows(1, 4), "2 kare · güvenli"); Assert.AreEqual(1, B.Spawns.Count, "oynanan tahta değişmez");
        }

        /// <summary>Sivil sunucu (R05): kırılmasının bedeli dengeden; CAN yalnız hasarlıyken. Öbür nesnelerin canı hep yazılır.</summary>
        [Test]
        public void Civilian_PriceAndHealth()
        {
            At(2, 2).O = new Baskin.Obj { K = "civ", Hp = 2, Max = 2 }; At(3, 2).O = new Baskin.Obj { K = "cool", Hp = 1, Max = 1 };
            Both(2, 2, new[] { "kırılırsa GÜVEN −1" }, new[] { "if broken: TRUST −1" }); Assert.AreEqual(1, new Balance().liberationTrustPerCivilian);
            var card = Kit.Card(source, new Vector2Int(2, 2)); Assert.AreEqual(("Sivil sunucu", RaidInspectTone.Civil, 0), (card.Title, card.Tone, card.Max));
            At(2, 2).O.Hp = 1; card = Kit.Card(source, new Vector2Int(2, 2)); Assert.AreEqual((1, 2, -1), (card.Hp, card.Max, card.HpAfter), "hasarlı"); Assert.AreEqual("kırılırsa GÜVEN −1", card.Rows[0].Text);
            card = Kit.Card(source, new Vector2Int(3, 2)); Assert.AreEqual((1, 1), (card.Hp, card.Max), "soğutma");
        }

        /// <summary>Vuruş önizlemesinin yeni canı Core'un önizlemesinden: vurulan birim, zırhı karşılayan birim, sivil sunucu, vurulmayan.</summary>
        [Test]
        public void Strike_FillsTheNewHealth()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 4); Become(foe, "bakim", 2, 4, 3); Aim("repair", 0); Kit.Republish(source); source.Select('T'); source.Arm(); Assert.IsTrue(source.Armed);
            var fx = Baskin.Preview(B, tech.Id, 4, 3).Fx.Where(f => f.K == "dmg" && f.Unit == foe.Id).Sum(f => f.N); Assert.Greater(fx, 0);
            var card = Kit.Card(source, new Vector2Int(4, 3)); Assert.AreEqual((2, 2, 2 - fx), (card.Hp, card.Max, card.HpAfter)); Assert.IsFalse(card.Rows.Any(r => r.Text == "Öngörülen hasar"), "hasarı CAN satırı söyler");

            foe.Hp = foe.Max = 3; foe.Armor = 1; var plate = Baskin.Preview(B, tech.Id, 4, 3).Fx; card = Kit.Card(source, new Vector2Int(4, 3));
            Assert.AreEqual(3 - plate.Where(f => f.K == "dmg" && f.Unit == foe.Id).Sum(f => f.N), card.HpAfter, "zırhın karşıladığı Core'dan");

            At(5, 4).O = new Baskin.Obj { K = "civ", Hp = 2, Max = 2 };
            if (Baskin.Targets(B, tech).Any(t => t.X == 5 && t.Y == 4)) { card = Kit.Card(source, new Vector2Int(5, 4)); Assert.Greater(card.Max, 0, "önizleme vuruyorsa CAN görünür"); Assert.Less(card.HpAfter, 2); Assert.GreaterOrEqual(card.HpAfter, 0); }
            else Assert.Fail("Teknisyen sivil sunucuyu hedef alamıyor; senaryoyu değiştir");
            source.Arm(); Assert.AreEqual(-1, Kit.Card(source, new Vector2Int(4, 3)).HpAfter, "önizleme yokken");
        }

        /// <summary>Önizleme efektlerinden can: plaka ve buz canı korur, kenardan düşenin canı kalmaz, başka birimin hasarı karışmaz.</summary>
        [Test]
        public void HpAfter_ReadsCoresEffects()
        {
            int After(params Baskin.Fx[] fx) => RaidInspectText.HpAfter(new Baskin.PreviewResult { Fx = fx.ToList() }, foe, null, foe.X, foe.Y);
            Assert.AreEqual(1, After(new Baskin.Fx { K = "dmg", Unit = foe.Id, N = 1 })); Assert.AreEqual(0, After(new Baskin.Fx { K = "dmg", Unit = foe.Id, N = 5 }));
            Assert.AreEqual(2, After(new Baskin.Fx { K = "plate", Unit = foe.Id })); Assert.AreEqual(2, After(new Baskin.Fx { K = "ice", Unit = foe.Id })); Assert.AreEqual(0, After(new Baskin.Fx { K = "fall", Unit = foe.Id }));
            Assert.AreEqual(-1, After(new Baskin.Fx { K = "dmg", Unit = foe.Id + 1, N = 1 })); Assert.AreEqual(-1, After());
            var node = new Baskin.Obj { K = "node", Hp = 3, Max = 3 };
            Assert.AreEqual(3, RaidInspectText.HpAfter(new Baskin.PreviewResult { Fx = new List<Baskin.Fx> { new Baskin.Fx { K = "armor", X = 7, Y = 0 } } }, null, node, 7, 0), "hedef dolabın kalkanı");
        }

        /// <summary>Son çıkışta yerde kalanlar kartta (Ek5-S82 b): yolun sonundaki kapı karesi, düşen uzman tahtada yatarken. Kanat odası.</summary>
        [Test]
        public void Exit_KeepsWhoStaysBehind()
        {
            var (_, session, room) = Kit.AttackRoom(); Kit.Park(room); Kit.MakeBody(Kit.Team(room, "emp")); room.Escape = true;
            var left = FacilityRaidText.LeftBehindRow(room); Assert.IsNotNull(left, "kurulum: yerde kalan yok"); StringAssert.StartsWith("Yerde kalan:", left.Text);
            source.OpenForValidation(room); var exit = room.Exits.First(p => Baskin.UnitAt(room, p.X, p.Y) == null);
            Assert.IsTrue(Baskin.IsFinalExit(room)); Assert.AreEqual("Çıkış", Kit.Card(source, new Vector2Int(exit.X, exit.Y)).Title); CollectionAssert.Contains(Rows(exit.X, exit.Y), left.Text); GC.KeepAlive(session);
        }

        /// <summary>Sığmayan satır sondan düşer: önce karar anının satırları, kalan yere açıklamalar; CAN bir satır yer.</summary>
        [Test]
        public void Fit_DropsFromTheEnd_HealthTakesOne()
        {
            RaidCardRow[] Make(params string[] text) => text.Select(t => new RaidCardRow { Text = t }).ToArray();
            string Kept(bool health, RaidCardRow[] now, RaidCardRow[] facts) => string.Join(",", RaidInspectText.Fit(now, facts, health).Select(r => r.Text));
            Assert.AreEqual("a,b,c", Kept(true, Make("a", "b"), Make("c", "d", "e"))); Assert.AreEqual("a,b,c,d", Kept(false, Make("a", "b"), Make("c", "d", "e"))); Assert.AreEqual("a,b,c", Kept(true, Make("a", "b", "c", "x"), Make("d"))); Assert.AreEqual("", Kept(true, Make(), Make()));
        }

        /// <summary>Karenin bu turki hâli (sis) makinenin niyetinden sonra gelir.</summary>
        [Test]
        public void Machine_InSmoke_IntentStaysFirst()
        {
            Kit.Put(Person("tek"), 4, 5); Aim("shoot", 2); At(4, 3).Smoke = true;
            var rows = Rows(4, 3); Assert.AreEqual("E3’e vurur · sıra 1", rows[0]); Assert.AreEqual("Sisli kare: nişanlı ateş kesilir · bu tur", rows[1]); Assert.AreEqual(2, rows.Length);
        }

        /// <summary>Kartta CAN ile en çok dört satır; karar anının satırları hiç düşmez (dördü geçmedikçe) ve önce gelir. Dört bölgenin kanat odasında (makineler ayakta) her kare,
        /// her uzman seçiliyken, yetenek kuruluyken ve değilken. Düşen satırlar çıktıda. Ek5-G8b (Ek5-S154, S155 a): kural karesinde kart kuralın
        /// kartı (başlık "KURAL · kare", CAN yok, bir ya da iki satır; satırları <see cref="RaidRuleCardText"/>'in, InspectRows'un değil). Ek5-H1a
        /// (Ek5-S154 d): birimli kural karesinde kural bu tur işlemiyorsa birimin ya da makinenin kartı; o kart InspectRows'la sınanır.</summary>
        [Test]
        public void EveryTile_AtMostFourEntries_DecisionRowsFirst()
        {
            var full = typeof(RaidDataSource).GetMethod("InspectRows", BindingFlags.Instance | BindingFlags.NonPublic); Assert.IsNotNull(full);
            var dropped = new SortedDictionary<string, int>(); int cards = 0, most = 0, ruleCards = 0;
            foreach (var region in new[] { null, "eeu", "jk", "cn" })
            {
                var sim = region == null ? FacilityDeskKit.New() : FacilityDeskKit.Reach(79, region); FacilityDeskKit.StartFirst(sim);
                var session = new FacilityRaidSession(sim, null); var room = session.Open(); source.OpenForValidation(room);
                foreach (var person in room.Units.Where(u => u.Side == 'p' && Baskin.IsSpecialist(u)).ToList())
                    foreach (bool armed in new[] { false, true })
                    {
                        source.ClearSelection(); source.Select(Kit.Letter(person)); if (armed) source.Arm();
                        for (int i = 0; i < 64; i++)
                        {
                            var tile = new Vector2Int(i % 8, i / 8); var card = Kit.Card(source, tile); var all = ((RaidInspectorModel Card, List<RaidCardRow> Now, List<RaidCardRow> Facts))full.Invoke(source, new object[] { tile });
                            int entries = card.Rows.Length + (card.Max > 0 ? 1 : 0); cards++; most = Math.Max(most, entries); string at = region + " " + tile + " " + card.Title;
                            Assert.LessOrEqual(entries, RaidInspectText.MaxLines, at);
                            if (RuleKeys.Any(k => card.Title.StartsWith(RaidRuleCardText.Name(k) + " · ", StringComparison.Ordinal)) && card.Rule.HasValue)
                            {
                                Assert.AreEqual(0, card.Max, at + ": kural kartında CAN yok"); Assert.That(card.Rows.Length, Is.InRange(1, 2), at + ": kural kartı bir ya da iki satır");
                                ruleCards++; continue;
                            }
                            int room4 = RaidInspectText.MaxLines - (card.Max > 0 ? 1 : 0); var order = all.Now.Concat(all.Facts).Select(r => r.Text).ToList();
                            CollectionAssert.AreEqual(order.Take(room4), card.Rows.Select(r => r.Text), at); Assert.LessOrEqual(all.Now.Count, room4, at + ": karar anının satırı düştü: " + string.Join(" | ", order));
                            foreach (var text in order.Skip(room4)) dropped[text] = dropped.TryGetValue(text, out int n) ? n + 1 : 1;
                        }
                        if (armed && source.Armed) source.Arm();
                    }
                GC.KeepAlive(session); Assert.IsTrue(room.Units.Any(u => u.Side == 'e' && Baskin.OnBoard(u)), region + ": makine yok");
            }
            Assert.Greater(ruleCards, 0, "kural kartı görüldü");
            var report = new StringBuilder(cards + " kart (" + ruleCards + " kural kartı), en çok " + most + " satır; düşen " + dropped.Count); foreach (var d in dropped) report.Append("\n" + d.Value + " × " + d.Key); TestContext.WriteLine(report);
        }
    }
}
