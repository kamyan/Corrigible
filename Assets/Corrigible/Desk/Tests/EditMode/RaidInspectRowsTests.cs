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
    /// İnceleme kartının kısa satırları (SonSalter_BaskinYenileme PROMPT §5; metinler <see cref="RaidInspectText"/>): makinenin niyeti ve kısa tanımı, yeni
    /// gelen, kesilen niyet, yürünebilen ve vurulacak kare, telsiz istasyonu, vuruş önizlemesi; kartta en çok iki satır, kalkan satırlar kartta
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

        /// <summary>Makine: ne yapacağı ve kime, yanında alacağı can; altında kısa tanımı. Kişi adıyla, adsız uzman türüyle. Sıra, uzun kural, zırh ve imza satırları kartta
        /// yok. Niyeti yokken yalnız kısa tanım.</summary>
        [Test]
        public void Machine_SaysWhomItStrikes()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 5); foe.Armor = 1; B.Params.Signature = "bakim"; Aim("shoot", 2);
            Both(4, 3, new[] { "Ateş → Teknisyen", "Bitişiğe vurur, hasarlı dolabı onarır" }, new[] { "Fire → Technician", "Hits next to it, repairs cabinets" });
            var card = Kit.Card(source, new Vector2Int(4, 3)); Assert.AreEqual((2, 2, -1, true), (card.Hp, card.Max, card.HpAfter, card.Armored), "zırhı kalkan söyler"); Assert.AreEqual("−1", card.Rows[0].Value); Assert.IsNull(card.Rows[1].Value);
            foreach (var gone in new[] { Baskin.UnitTypes["bakim"].Desc, Loc.T("Zırh"), Loc.T("Bölgenin imza makinesi"), "sıra" }) Assert.IsFalse(card.Rows.Any(r => r.Text.Contains(gone)), "kartta yok: " + gone);
            tech.PersonName = "Agnes"; Assert.AreEqual("Ateş → Agnes", Rows(4, 3)[0]);

            foe.Intent = null;
            CollectionAssert.AreEqual(new[] { "Bitişiğe vurur, hasarlı dolabı onarır" }, Rows(4, 3), "niyeti yokken kısa tanımı");
        }

        /// <summary>Niyetin yanındaki eksi can Core'un tur sonundan gelir: zırhın karşıladığı vuruşta ve vurmayan niyette yok, başka makinenin vuruşu karışmaz.
        /// Oynanan tahta değişmez.</summary>
        [Test]
        public void IntentDamage_ComesFromTheEndOfTheTurn()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 5); tech.Hp = tech.Max = 3; Aim("shoot", 2);
            RaidCardRow Row() => RaidInspectText.IntentRow(B, Baskin.Intents(B).Single(i => i.Unit == foe.Id), false);
            var before = B.Clone(); Assert.AreEqual(("Ateş → Teknisyen", "−1"), (Row().Text, Row().Value));
            Assert.AreEqual((before.Turn, before.Phase, before.FxList.Count, before.Log.Count, before.Rs), (B.Turn, B.Phase, B.FxList.Count, B.Log.Count, B.Rs)); Assert.AreEqual((4, 5, 3), (tech.X, tech.Y, tech.Hp));
            tech.Armor = 1; Assert.AreEqual(("Ateş → Teknisyen", (string)null), (Row().Text, Row().Value), "zırh karşılar");

            // Aynı kişiye sonra ateş eden ikinci makinenin hasarı bu satıra yazılmaz
            var other = B.Units.First(u => u.Side == 'e' && u != foe); Become(other, "dron", 1, 7, 5); other.Order = 2; other.Intent = new Baskin.Intent { Kind = "shoot", Dir = 3, Range = 8 };
            Assert.IsNull(Row().Value, "ikinci makinenin vuruşu"); tech.Armor = 0;
            Become(foe, "kilit", 2, 4, 3); Aim("lock", 2); Assert.AreEqual(("Kilit → Teknisyen", (string)null), (Row().Text, Row().Value), "kilit vurmaz");
        }

        /// <summary>Alev yolundaki her kareyi yakar ve hedefi en uzak karedir: yakın karedeki kişi varken kart boş karenin adını değil onu söyler, canı da onunki.</summary>
        [Test]
        public void Flame_NamesTheNearPerson_NotTheEmptyFarTile()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 4); tech.Hp = tech.Max = 3; Become(foe, "alev", 2, 4, 3); Aim("flame", 2);
            var aim = Baskin.Intents(B).Single(i => i.Unit == foe.Id); Assert.AreEqual((4, 5), (aim.TargetX, aim.TargetY), "kurulum: hedef boş uzak kare"); Assert.IsNull(Baskin.UnitAt(B, 4, 5));
            var card = Kit.Card(source, new Vector2Int(4, 3)); Assert.AreEqual(("Alev → Teknisyen", "−1"), (card.Rows[0].Text, card.Rows[0].Value));

            // Yolda kimse yokken hedef karenin adı, hasarsız
            Kit.Put(tech, 0, 6); var empty = Kit.Card(source, new Vector2Int(4, 3)).Rows[0]; Assert.AreEqual(("Alev → E3", (string)null), (empty.Text, empty.Value));
        }

        /// <summary>Uyanma karesinde duran zırhlı kişi: plaka atışı karşılar, aynı evrede uyanan makinenin 1 hasarı bu niyetin yanına yazılmaz.</summary>
        [Test]
        public void IntentDamage_PlateOnAWakeTile_WritesNothing()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 5); tech.Hp = tech.Max = 3; Become(foe, "dron", 2, 4, 3); Aim("shoot", 2); B.Spawns.Add(new Baskin.Pt(4, 5));
            RaidCardRow Row() => Kit.Card(source, new Vector2Int(4, 3)).Rows[0];
            tech.Armor = 1; var turn = B.Clone(); Assert.IsTrue(Baskin.EndTurn(turn)); Assert.AreEqual(2, turn.Units.First(u => u.Id == tech.Id).Hp, "kurulum: plaka atışa gider, uyanan makine can alır");
            Assert.AreEqual(("Ateş → Teknisyen", (string)null), (Row().Text, Row().Value), "plaka karşılar");
            tech.Armor = 0; Assert.AreEqual(("Ateş → Teknisyen", "−1"), (Row().Text, Row().Value), "yalnız atışın hasarı"); Assert.AreEqual(1, B.Spawns.Count, "oynanan tahta değişmez");
        }

        /// <summary>Bandı geçen yürüyüş bir makinenin hattında bitiyorsa adım satırının yanında kaybedilecek can durur; satırın yazısı değişmez, ikinci satır yerinde kalır.
        /// Zırhın karşıladığı vuruşta can yerine niyetin adı, güvenli karede ikisi de yok.</summary>
        [Test]
        public void BeltWalk_IntoAMachinesLine_ShowsTheLoss()
        {
            var tech = Person("tek"); Kit.Put(tech, 1, 6); tech.Hp = tech.Max = 3; tech.MoveRange = 3; Become(foe, "dron", 2, 4, 2); Aim("shoot", 3);
            B.Ev = new Baskin.EvState { Id = "yuruyenyol" }; for (int y = 3; y <= 5; y++) At(1, y).Belt = 1; // kuzeye akan bant: B3, B4, B5
            RaidCardRow[] Walk() => RaidInspectText.BeltWalkRows(B, tech, 1, 2, null).ToArray();
            var rows = Walk(); CollectionAssert.AreEqual(new[] { "2 adım: 1 + bant + 1", "bantta ok yönü bedava" }, rows.Select(r => r.Text)); Assert.AreEqual(("−1", (string)null), (rows[0].Value, rows[1].Value)); Assert.AreEqual((1, 6, 3), (tech.X, tech.Y, tech.Hp), "oynanan tahta değişmez");

            // Aynı satırlar kartta
            Kit.Republish(source); source.Select('T'); var card = Kit.Card(source, new Vector2Int(1, 2)); CollectionAssert.AreEqual(rows.Select(r => r.Text), card.Rows.Select(r => r.Text)); Assert.AreEqual("−1", card.Rows[0].Value);

            tech.Armor = 1; rows = Walk(); Assert.AreEqual(("2 adım: 1 + bant + 1 · ateş", (string)null), (rows[0].Text, rows[0].Value), "zırh karşılar"); tech.Armor = 0;
            foe.Intent = null; rows = Walk(); Assert.AreEqual(("2 adım: 1 + bant + 1", (string)null), (rows[0].Text, rows[0].Value), "güvenli");
        }

        /// <summary>Her niyet türünün adı ve hedefi; hedef karede kimse yokken karenin adı. Patlayan çevresine vurur. Yeni gelende başta "yeni geldi". Satır büyük harfle başlar.</summary>
        [TestCase("melee", "Vuruş → E3", "Strike → E3")]
        [TestCase("shoot", "Ateş → E3", "Fire → E3")]
        [TestCase("flame", "Alev → E3", "Flame → E3")]
        [TestCase("lob", "Havan → E3", "Mortar → E3")]
        [TestCase("blast", "Patlar · çevresine −1", "Blows · −1 around")]
        [TestCase("repair", "Onarım → E3", "Repair → E3")]
        [TestCase("shield", "Kalkan → E3", "Shield → E3")]
        [TestCase("lock", "Kilit → E3", "Lock → E3")]
        [TestCase("frost", "Kırağı → E3", "Frost → E3")]
        [TestCase("ram", "Koşu darbesi → E3", "Charge → E3")]
        [TestCase("pull", "Çekiş → E3", "Pull → E3")]
        [TestCase("thrust", "İtki → E3", "Thrust → E3")]
        public void IntentKinds_HaveTheirOwnRow(string kind, string tr, string en)
        {
            var aim = new Baskin.IntentView { Unit = foe.Id, Order = 3, Kind = kind, HasTarget = kind != "blast", TargetX = 4, TargetY = 5 };
            string Lower(string s, DeskLang on) => DeskText.Lower(s.Substring(0, 1), on) + s.Substring(1);
            Assert.AreEqual(tr, RaidInspectText.IntentRow(B, aim, false).Text); Assert.AreEqual("Yeni geldi · " + Lower(tr, DeskLang.Tr), RaidInspectText.IntentRow(B, aim, true).Text);
            Assert.IsNull(RaidInspectText.IntentRow(B, aim, false).Value, "boş kareye giden hasar yazmaz");
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual(en, RaidInspectText.IntentRow(B, aim, false).Text); Assert.AreEqual("Just arrived · " + Lower(en, DeskLang.En), RaidInspectText.IntentRow(B, aim, true).Text);
        }

        /// <summary>Hedefin adı karedekinden: makine türüyle, nesne adıyla.</summary>
        [Test]
        public void IntentTarget_IsNamedByWhatStandsThere()
        {
            var other = B.Units.First(u => u.Side == 'e' && u != foe); Become(other, "dron", 1, 5, 3); At(3, 3).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 3, Max = 3 };
            string To(string kind, int x, int y) => RaidInspectText.IntentRow(B, new Baskin.IntentView { Unit = foe.Id, Order = 1, Kind = kind, HasTarget = true, TargetX = x, TargetY = y }, false).Text;
            Assert.AreEqual("Kalkan → Güvenlik dronu", To("shield", 5, 3)); Assert.AreEqual("Vuruş → Telsiz istasyonu", To("melee", 3, 3)); Assert.AreEqual("Onarım → YZ düğüm dolabı", To("repair", 7, 0));
        }

        /// <summary>Kesilen ve boşa giden niyetler: sise kesilen kendi satırıyla; hattında kimse olmayan atış karenin adını söyler ve hasar yazmaz; hedefi olmayan yalnız adını;
        /// niyetsiz gelen yalnız "yeni geldi".</summary>
        [Test]
        public void CutAndEmptyIntents()
        {
            Baskin.IntentView Aimed(bool target, bool none) => new Baskin.IntentView { Unit = foe.Id, Order = 2, Kind = "shoot", HasTarget = target, TargetNone = none, TargetX = 4, TargetY = 7 };
            var empty = RaidInspectText.IntentRow(B, Aimed(true, true), false); Assert.AreEqual(("Ateş → E1", (string)null), (empty.Text, empty.Value));
            Assert.AreEqual("Ateş", RaidInspectText.IntentRow(B, Aimed(false, false), false).Text);
            var cut = Aimed(true, false); cut.Smoked = true; Assert.AreEqual("Niyet 2 sise kesildi", RaidInspectText.IntentRow(B, cut, true).Text); Assert.IsTrue(RaidInspectText.IntentRow(B, cut, true).Good); Assert.IsNull(RaidInspectText.IntentRow(B, cut, true).Value);
            var held = Aimed(true, true); held.Held = true; Assert.AreEqual("Niyet 2 hedefsiz", RaidInspectText.IntentRow(B, held, false).Text);
            held.Kind = "blast"; Assert.AreEqual("Niyet 2 hedefsiz", RaidInspectText.IntentRow(B, held, false).Text, "çevresi boşalan patlayan robot patlamaz");
            StringAssert.AreEqualIgnoringCase("yeni geldi", RaidInspectText.IntentRow(B, null, true).Text); Assert.IsNull(RaidInspectText.IntentRow(B, null, false));
        }

        /// <summary>Boş kare: başlık karenin adı, seçili kişinin yolu ve orada beklerse ne olacağı. Seçili kişi yokken, yürüyüşü bitmişken, yetenek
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

        /// <summary>Kart oyuncunun bilmediğini söylemez: kum fırtınasında uyanma yeri görünmez, orada beklemek hasar değil (<c>BState.Fog</c>). Fırtına yokken
        /// uyanma yeri tahtadadır ve kart hasarı yazar.</summary>
        [Test]
        public void Tile_HidesWhatTheStormHides()
        {
            var tech = Person("tek"); Kit.Put(tech, 1, 6); tech.Hp = tech.Max = 3; foe.Intent = null; Kit.Republish(source); source.Select('T'); B.Spawns.Add(new Baskin.Pt(1, 4));
            CollectionAssert.AreEqual(new[] { "2 kare · −1" }, Rows(1, 4), "görünen uyanma yeri");
            B.Fog = true; CollectionAssert.DoesNotContain(Rows(1, 4), "2 kare · −1"); CollectionAssert.Contains(Rows(1, 4), "2 kare · güvenli"); Assert.AreEqual(1, B.Spawns.Count, "oynanan tahta değişmez");
        }

        /// <summary>Telsiz istasyonu: yıkılmasının bedeli dengeden ve bölgenin özelliğinden, altında kaybetme kuralı; canı hep verilir (kare olarak çizilir).</summary>
        [Test]
        public void Station_PriceLossRuleAndHealth()
        {
            At(2, 2).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 3, Max = 3 }; At(3, 2).O = new Baskin.Obj { K = "cool", Hp = 1, Max = 1 }; Assert.AreEqual(1, new Balance().liberationTrustPerCivilian);
            var card = Kit.Card(source, new Vector2Int(2, 2)); Assert.AreEqual(("Telsiz istasyonu", RaidInspectTone.Station, 3, 3), (card.Title, card.Tone, card.Hp, card.Max));
            CollectionAssert.AreEqual(new[] { "yıkılırsa GÜVEN −1", "üçü de yıkılırsa baskın kaybedilir" }, card.Rows.Select(r => r.Text));
            At(2, 2).O.Hp = 1; card = Kit.Card(source, new Vector2Int(2, 2)); Assert.AreEqual((1, 3, -1), (card.Hp, card.Max, card.HpAfter), "hasarlı"); Assert.AreEqual("yıkılırsa GÜVEN −1", card.Rows[0].Text);
            B.Params.Traits.Add("kalabalik"); Assert.AreEqual("yıkılırsa GÜVEN −2", Kit.Card(source, new Vector2Int(2, 2)).Rows[0].Text, "Kalabalık bölge"); B.Params.Traits.Remove("kalabalik");
            card = Kit.Card(source, new Vector2Int(3, 2)); Assert.AreEqual((1, 1), (card.Hp, card.Max), "soğutma");
        }

        /// <summary>Vuruş önizlemesinin yeni canı Core'un önizlemesinden: vurulan birim, zırhı karşılayan birim, telsiz istasyonu, vurulmayan.</summary>
        [Test]
        public void Strike_FillsTheNewHealth()
        {
            var tech = Person("tek"); Kit.Put(tech, 4, 4); Become(foe, "bakim", 2, 4, 3); Aim("repair", 0); Kit.Republish(source); source.Select('T'); source.Arm(); Assert.IsTrue(source.Armed);
            var fx = Baskin.Preview(B, tech.Id, 4, 3).Fx.Where(f => f.K == "dmg" && f.Unit == foe.Id).Sum(f => f.N); Assert.Greater(fx, 0);
            var card = Kit.Card(source, new Vector2Int(4, 3)); Assert.AreEqual((2, 2, 2 - fx), (card.Hp, card.Max, card.HpAfter)); Assert.IsFalse(card.Rows.Any(r => r.Text == "Öngörülen hasar"), "hasarı can kareleri söyler");

            foe.Hp = foe.Max = 3; foe.Armor = 1; var plate = Baskin.Preview(B, tech.Id, 4, 3).Fx; card = Kit.Card(source, new Vector2Int(4, 3));
            Assert.AreEqual(3 - plate.Where(f => f.K == "dmg" && f.Unit == foe.Id).Sum(f => f.N), card.HpAfter, "zırhın karşıladığı Core'dan");

            At(5, 4).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 2, Max = 2 };
            if (Baskin.Targets(B, tech).Any(t => t.X == 5 && t.Y == 4)) { card = Kit.Card(source, new Vector2Int(5, 4)); Assert.Greater(card.Max, 0, "önizleme vuruyorsa can görünür"); Assert.Less(card.HpAfter, 2); Assert.GreaterOrEqual(card.HpAfter, 0); }
            else Assert.Fail("Teknisyen telsiz istasyonunu hedef alamıyor; senaryoyu değiştir");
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

        /// <summary>Kartta iki satır: önce karar anının satırları, yer kalırsa açıklamalar; fazlası sondan düşer.</summary>
        [Test]
        public void Fit_KeepsTwo_DecisionRowsFirst()
        {
            Assert.AreEqual(2, RaidInspectText.MaxLines);
            RaidCardRow[] Make(params string[] text) => text.Select(t => new RaidCardRow { Text = t }).ToArray();
            string Kept(RaidCardRow[] now, RaidCardRow[] facts) => string.Join(",", RaidInspectText.Fit(now, facts).Select(r => r.Text));
            Assert.AreEqual("a,b", Kept(Make("a", "b"), Make("c", "d"))); Assert.AreEqual("a,c", Kept(Make("a"), Make("c", "d"))); Assert.AreEqual("c,d", Kept(Make(), Make("c", "d", "e")));
            Assert.AreEqual("a,b", Kept(Make("a", "b", "x"), Make())); Assert.AreEqual("a", Kept(Make("a"), Make())); Assert.AreEqual("", Kept(Make(), Make()));
        }

        /// <summary>Karenin bu turki hâli (sis) makinenin niyetinden sonra gelir; kısa tanım yer kalmadığı için düşer.</summary>
        [Test]
        public void Machine_InSmoke_IntentStaysFirst()
        {
            Kit.Put(Person("tek"), 4, 5); Aim("shoot", 2); At(4, 3).Smoke = true;
            CollectionAssert.AreEqual(new[] { "Ateş → Teknisyen", "Sisli kare: nişanlı ateş kesilir · bu tur" }, Rows(4, 3));
        }

        /// <summary>Kartta en çok iki satır; karar anının satırları önce gelir, açıklama yalnız onlardan yer kalınca görünür. Dört bölgenin kanat odasında (makineler ayakta)
        /// her kare, her uzman seçiliyken, yetenek kuruluyken ve değilken. Düşen satırlar çıktıda. Kural karesinde kart kuralın kartı (başlık "KURAL · kare", can yok, bir ya da
        /// iki satır; satırları <see cref="RaidRuleCardText"/>'in, InspectRows'un değil); birimli kural karesinde kural bu tur işlemiyorsa birimin ya da makinenin
        /// kartı, o kart InspectRows'la sınanır.</summary>
        [Test]
        public void EveryTile_AtMostTwoRows_DecisionRowsFirst()
        {
            var full = typeof(RaidDataSource).GetMethod("InspectRows", BindingFlags.Instance | BindingFlags.NonPublic); Assert.IsNotNull(full);
            SortedDictionary<string, int> droppedNow = new SortedDictionary<string, int>(), droppedFacts = new SortedDictionary<string, int>(); int cards = 0, most = 0, ruleCards = 0, aims = 0;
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
                            cards++; most = Math.Max(most, card.Rows.Length); string at = region + " " + tile + " " + card.Title;
                            Assert.LessOrEqual(card.Rows.Length, RaidInspectText.MaxLines, at);
                            if (RuleKeys.Any(k => card.Title.StartsWith(RaidRuleCardText.Name(k) + " · ", StringComparison.Ordinal)) && card.Rule.HasValue)
                            {
                                Assert.AreEqual(0, card.Max, at + ": kural kartında can yok"); Assert.That(card.Rows.Length, Is.InRange(1, 2), at + ": kural kartı bir ya da iki satır");
                                ruleCards++; continue;
                            }
                            var order = all.Now.Concat(all.Facts).Select(r => r.Text).ToList();
                            CollectionAssert.AreEqual(order.Take(RaidInspectText.MaxLines), card.Rows.Select(r => r.Text), at);
                            // Önizleme yokken niyetli makinenin ilk satırı niyetidir
                            var u = Baskin.UnitAt(room, tile.x, tile.y); var intent = u != null && u.Side == 'e' ? Baskin.Intents(room).FirstOrDefault(v => v.Unit == u.Id) : null;
                            if (intent != null && !source.Armed) { aims++; Assert.AreEqual("ic_" + (intent.Smoked || intent.Cloud || intent.Flood || intent.Held ? "x" : "bolt") + "_s", card.Rows[0].Icon, at); StringAssert.Contains(RaidInspectText.IntentRow(room, intent, false).Text.Substring(1), card.Rows[0].Text, at); }
                            for (int k = RaidInspectText.MaxLines; k < order.Count; k++) { var dropped = k < all.Now.Count ? droppedNow : droppedFacts; dropped[order[k]] = dropped.TryGetValue(order[k], out int n) ? n + 1 : 1; }
                        }
                        if (armed && source.Armed) source.Arm();
                    }
                GC.KeepAlive(session); Assert.IsTrue(room.Units.Any(u => u.Side == 'e' && Baskin.OnBoard(u)), region + ": makine yok");
            }
            Assert.Greater(ruleCards, 0, "kural kartı görüldü"); Assert.Greater(aims, 0, "niyetli makine görüldü");
            var report = new StringBuilder(cards + " kart (" + ruleCards + " kural kartı), en çok " + most + " satır; düşen karar satırı " + droppedNow.Count + ", açıklama " + droppedFacts.Count);
            foreach (var d in droppedNow) report.Append("\nkarar " + d.Value + " × " + d.Key);
            foreach (var d in droppedFacts) report.Append("\n" + d.Value + " × " + d.Key);
            TestContext.WriteLine(report);
        }

        /// <summary>24 Aralık 2026: tahta önizlemede makine başına birleşir. Nişanı değişen makine (hedefi kaçan önündekine, önündekine giden makinenin
        /// hattına biri girdi) hamle sonrası niyetiyle, değişmeyen ve önizlemede olmayan (düşen) makine bugünküyle gösterilir.</summary>
        [Test]
        public void ShownIntents_MergesPerMachine()
        {
            Baskin.IntentView I(int unit, int tx, int ty, bool ahead = false, bool none = false) =>
                new Baskin.IntentView { Unit = unit, FromX = 0, FromY = unit, TargetX = tx, TargetY = ty, HasTarget = true, TargetNone = none, Ahead = ahead, Kind = "shoot" };
            var live = new List<Baskin.IntentView> { I(1, 7, 1, ahead: true), I(2, 2, 2), I(3, 3, 3), I(4, 4, 4) };
            var after = new List<Baskin.IntentView> { I(1, 5, 1), I(2, 7, 2, ahead: true, none: true), I(3, 3, 3) };
            var shown = RaidDataSource.ShownIntents(live, after);
            Assert.AreEqual(4, shown.Count);
            Assert.AreSame(after[0], shown[0], "önündekine giden makinenin hattına biri girdi: hamle sonrası ok");
            Assert.AreSame(after[1], shown[1], "hedefi kaçtı: boş hatta");
            Assert.AreSame(live[2], shown[2], "değişmedi");
            Assert.AreSame(live[3], shown[3], "önizlemede düştü: bugünkü ok kalır (iptal çarpısı)");
            Assert.AreSame(live, RaidDataSource.ShownIntents(live, null));
        }
    }
}
