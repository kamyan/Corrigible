using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 12, parça P4b (aşama 12 tasarımı §11.2, §11.3, §11.6): Katar ve Yalpa veri kaynağında, sahnesiz. Ek 5 (Ek5-A7a): kanadın
    /// tek odası (saldırı odası) şartlı oda; sonraki vagon, PAFTA'lı kart, dönüş, GEÇ ve takip kalktı, AYIR kartta kalır ama tahtada
    /// hedefsizdir (Ek5-S5); aşağıdaki Ek 4 özeti tarihî. Katar: giriş vagonunda
    /// kenar yok, ara vagonda kenar sayısı Core'un <c>brink</c> sayısı; açık kenar hover'ı; EMP önizlemesinin düşme satırları (makine ve
    /// ekip), gerçek Q ve kareye kullanma, telsiz kaydı, geri alma; ekip kartında VAGONDAN DÜŞTÜ ve sonraki odada PAFTA'lı hâli; sonuç kartı
    /// eki; dönüşte AYIR (Q ve Teknisyen'in kartı çevirirdi; yolu Ek5-Y5a'da silindi), EMRİ İLET AYIR, takipçi etiketi
    /// ve hover'ı, durum satırı, rapor; takipli geçişte gözcü ve kapanış satırı. Yalpa: tur şeridi okları, önceki turun soluk okları ve
    /// "YALPA 2", yatış turunda kayma hatları (Core <c>Slides</c> ile aynı, çarpan Hit), "YALPA 1", hover satırları (kayan, çarpan,
    /// cıvatalı, sabit). Kurulum (ışınlama, makineler) test kurulumudur; komutlar veri kaynağının gerçek yolundan.
    /// </summary>
    public sealed class FacilityConditionPresentationTests
    {
        GameObject root;
        LiveRaidDataSource source;
        Simulation sim;
        DeskLang lang;

        void Open(string region, System.Action<Simulation> before = null)
        {
            lang = DeskLoc.Instance.Lang;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            root = new GameObject("Tesis şartları sunumu");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            sim = FacilityDeskKit.Reach(79, region);
            before?.Invoke(sim);
            FacilityDeskKit.StartFirst(sim);
            source.OpenFacilityForValidation(sim);
        }

        [TearDown]
        public void Close()
        {
            if (root != null) Object.DestroyImmediate(root);
            root = null;
            DeskLoc.Instance.SetLanguage(lang);
        }

        Baskin.BState B => source.State;
        Baskin.Unit T => Team(B, "tek");
        Baskin.Unit E => Team(B, "emp");
        Baskin.Unit A => Team(B, "ana");

        // Ek5-A7a: saldırı odasının hedefleri (kasa, dolap) alt satırın sağ köşesine taşınır (Plain), menfez ve kepenk kalkar: testin kareleri
        // Ek 4'ün ara vagonundaki gibi boş kalır
        void Settle() { FacilityDeskKit.Calm(B); Floor(B); Plain(B, Baskin.N - 1); Park(B); Republish(source); }

        static void Invoke(RaidDataSource s, string method) =>
            typeof(RaidDataSource).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S7 c): baskının sonu. Makineler kalkar, saldırı odasında kaçış başlar, ayaktakiler tesisin
        /// girişinden çıkar (kapıda Çık ile çıkar); oda raporu veri kaynağının yolundan dosyalanır (CheckRoomEnd). GEÇ ve sıradaki pafta yok
        /// (Ek 4'ün Next / ToReturnCar / GateWithFollower yardımcıları kalktı).</summary>
        void Finish()
        {
            int filed = sim.S.Raid.Reports.Count;
            FacilityDeskKit.Calm(B);
            if (!B.Escape) FacilityDeskKit.StartEscape(B);
            FacilityDeskKit.ToGateCore(B);
            Assert.AreNotEqual("player", B.Phase, "herkes çıktı");
            Invoke(source, "CheckRoomEnd");
            Assert.AreEqual(filed + 1, sim.S.Raid.Reports.Count, "oda raporu dosyalandı");
        }

        static bool HasRow(RaidInspectorModel card, string text, string detail = null) =>
            card.Rows.Any(r => r.Text == text && (detail == null || r.Detail == detail));

        [Test]
        public void Katar_Edges_FallPreview_Card_Undo_ResultSuffix()
        {
            // Ek 5: kanadın tek odası (saldırı odası) Katar vagonudur
            Open("na");
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.AreEqual("katar", B.Ev?.Id, "saldırı odası Katar");
            Settle();
            int core = Baskin.Hazards(B).Edges.Count(e => e.Kind == "brink");
            Assert.Greater(core, 0);
            Assert.AreEqual(core, source.MarksFor(source.Current).Hazards.Edges.Count(e => e.Kind == "brink"), "kenar sayısı Core'unki");

            // Hover: açık kenar karesi (makine yok olur, ekip üyesi 5 vardiya yatar)
            var m = Machine(B, 3, 0);
            int mid = m.Id;
            Put(E, 3, 3); Put(A, 5, 0); Put(T, 6, 5);
            Republish(source);
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(3, 0)), "Açık kenar: buradan itilen düşer", "yok olur"), "makinenin karesi");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(5, 0)), "Açık kenar: buradan itilen düşer", Loc.F("{0} vardiya yatar", 5)), "ekip üyesinin karesi");
            Assert.IsFalse(Card(source, new Vector2Int(3, 3)).Rows.Any(r => r.Text == "Açık kenar: buradan itilen düşer"), "iç kare kenar değil");

            // Q + hedef: önizleme düşmeyi yazar, kullanınca makine düşer (telsiz kaydı), Z geri getirir
            source.Select(Letter(E)); // kayıt 28: seçim tuşu cep sırası (2. cep, EMP kiti)
            source.Arm();
            Assert.IsTrue(source.Armed, "EMP kuruldu");
            var preview = Card(source, new Vector2Int(3, 1));
            Assert.IsTrue(preview.Rows.Any(r => r.Text == "Kenardan düşer · yok olur" && r.Good), "makine düşme satırı (iyi)");
            source.Use(new Vector2Int(3, 1));
            Assert.IsTrue(B.Units.First(u => u.Id == mid).Dead, "makine kenardan düştü");
            string edge = FacilityRaidText.Cell(FacilityMaps.AttackIndex, 3, 0);
            Assert.AreEqual(Loc.F("{0} kenardan düştü.", Baskin.UnitTypes[m.Type].Name), source.Current.Log.Last().Text, "telsiz kaydı");
            source.Undo();
            Assert.IsFalse(B.Units.First(u => u.Id == mid).Dead, "Z makineyi geri getirir");

            // Ekip üyesi: EMP kendi Analist'ini düşürür; kart VAGONDAN DÜŞTÜ
            var parked = B.Units.First(u => u.Id == mid); parked.X = 6; parked.Y = 6;
            Put(A, 3, 0);
            Republish(source);
            source.Select(Letter(E));
            source.Arm();
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(3, 1)), Loc.F("Vagondan düşer · {0} vardiya yatar", 5)), "ekip düşme satırı");
            source.Use(new Vector2Int(3, 1));
            Assert.IsTrue(A.Overboard && A.Dead, "Analist kenardan düştü");
            Assert.IsFalse(Baskin.IsBody(A), "gövde değil");
            var card = source.Current.Team.Single(t => t.Letter == Letter(A));
            Assert.IsTrue(card.Down);
            Assert.AreEqual("VAGONDAN DÜŞTÜ", card.DownText);
            Assert.AreEqual(Loc.F("{0} vagondan düştü.", A.PersonName), source.Current.Log.Last().Text, "kayıt 28: telsiz kişinin adını yazar");
            int aSlot = A.Slot;

            // Ek 5 (Ek5-A7a): sonraki oda yok (kartın PAFTA'lı hâli kalktı); baskının sonunda sonuç kartının eki
            Finish();
            Assert.IsTrue(source.Current.Finished, "baskın kapandı");
            var squad = source.Current.ResultRows.Last();
            StringAssert.EndsWith(Loc.F("· {0} vagondan düştü", 1), squad.Value, "ekip satırının eki");
            Assert.AreEqual("TAHLİYE", squad.Label, "kaçış başladı: " + squad.Value);
            Assert.IsTrue(source.Current.Log.Any(l => l.Text == Loc.F("Vagondan düştü: {0} · {1} · {2} vardiya", FacilityRaidText.PersonName(B.Params, aSlot), edge, 5)), "kapanış satırı");
        }

        static char Short(Baskin.UnitType t) => t.Short[0];

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S5): Katar'da durum satırı yok, kaçıştan önce de kaçışta da, iki dilde. Eski adı
        /// <c>Katar_Return_Detach_QAndCard_OnlyWhenDecouplable</c>: AYIR'ın tahta yolu Ek5-Y5a'da silindi; karttaki satırı
        /// <see cref="RaidPersonCardTests.PersonCard_DetachRow_OnlyTheTechnicianInKatar_TrEn"/> sınar.</summary>
        [Test]
        public void Katar_NoStatusLine_BeforeAndInEscape()
        {
            Open("na");
            Settle();
            Machine(B, 3, 6);
            Republish(source);
            source.Arm();
            Assert.IsNull(source.Current.Status, "durum satırı yok");

            // Kaçış (tesisin girişi)
            FacilityDeskKit.StartEscape(B);
            Republish(source);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            source.Arm();
            Assert.IsNull(source.Current.Status);
            source.Select('T');
            Assert.IsNull(source.Current.Status);

            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Republish(source);
            Assert.IsNull(source.Current.Status);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            Republish(source);
        }

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S5): takip yok. Kaçışta bağlantıya yakın makinenin takip etiketi ve hover'ı, kapanışta takip ve AYIR
        /// satırı yazılmaz (eski adı <c>Katar_Return_Pass_FollowerEntersNextCar_Spotter</c>).</summary>
        [Test]
        public void Katar_Escape_MachineNearDoor_NoFollowTagHoverOrLog()
        {
            Open("na");
            Settle();
            FacilityDeskKit.StartEscape(B);
            // Bağlantıya (giriş kapısı) bitişik makine; kapı odanın herhangi bir kenarında olabilir
            var w = B.Room.West[0];
            var n = FreeNeighbor(B, w, true, B.Room.West.ToArray());
            var m = Machine(B, n.X, n.Y);
            Republish(source);
            Assert.IsTrue(Baskin.IsFinalExit(B), "saldırı odasının kaçışı tesisin girişi");
            Assert.IsFalse(source.MarksFor(source.Current).Tags.ContainsKey(m.Id), "TAKİP EDER etiketi yok");
            Assert.IsFalse(Card(source, new Vector2Int(m.X, m.Y)).Rows.Any(r => r.Text.StartsWith("Bağlantıya")), "takipçi hover'ı yok");
            Finish();
            var log = source.Current.Log.Select(l => l.Text).ToList();
            Assert.IsFalse(log.Any(t => t.StartsWith("Takip:") || t.StartsWith("Gözcü · takip") || t.StartsWith("Vagon ayrıldı")), string.Join(" | ", log));
        }

        /// <summary>
        /// Ek5-G7 · HUD'un kural verisi (ui7.js:33 ve :65, sa8.js:85): tur şeridinin çubuk rengi odanın kuralının uiMark'ı (Yalpa A şeridi), her
        /// tur işleyen kural (Robot kol, rules.kaynak.everyTurn) bütün turları çubuklar; kuralın nesnesinin (robot kolun kaidesi) inceleme kartında
        /// sol şerit kuralın mark'ı, başlık uiText'i; kuralın dışındaki karede ikisi de yok.
        /// </summary>
        [Test]
        public void Hud_TurnColor_EveryTurn_InspectStrip_Ek5G7()
        {
            Open("oc", s => { s.Facility.Counter.Clear(); s.Facility.Counter.AddRange(new[] { 1, 0, 0, 0, 0, 0 }); });
            Assert.AreEqual("yalpa", B.Ev?.Id);
            Settle();
            var yalpa = RaidRuleStyles.Live.For("yalpa");
            Assert.AreEqual((Color32)yalpa.UiMark, (Color32)source.Current.TurnEventColor.Value, "Yalpa'nın çubuğu A şeridinin uiMark'ı");
            Assert.AreEqual("9B6BE6", ColorUtility.ToHtmlStringRGB(source.Current.TurnEventColor.Value));
            Assert.IsFalse(source.Current.RuleAlwaysOn, "Yalpa yalnız yatış turlarında");
            Close();

            Open("cn");
            Assert.AreEqual("robotkol", B.Ev?.Id);
            var kaynak = RaidRuleStyles.Live.For("kaynak");
            var vm = source.Current;
            Assert.IsTrue(vm.RuleAlwaysOn, "robot kol her tur (tasarımın A12'si)");
            Assert.AreEqual((Color32)kaynak.UiMark, (Color32)vm.TurnEventColor.Value, "kaynağın uiMark'ı (B şeridi)");
            Assert.AreEqual("D86BC2", ColorUtility.ToHtmlStringRGB(vm.TurnEventColor.Value));
            var arm = new Vector2Int(B.Ev.P.X, B.Ev.P.Y);
            Assert.AreEqual("kol", B.Cells[arm.y, arm.x].O?.K, "kolun kaidesi");
            var card = Card(source, arm);
            Assert.AreEqual((Color32)kaynak.Mark, (Color32)card.Rule.Value, "kartın sol şeridi kuralın mark'ı");
            Assert.AreEqual((Color32)kaynak.Ui, (Color32)card.RuleTitle.Value, "başlık kuralın uiText'i");
            Assert.AreEqual(card.Rule, source.Current.InspectStrip); Assert.AreEqual(card.RuleTitle, source.Current.InspectTitleColor);
            CollectionAssert.AreEqual(new[] { "CB57B5", "F4B6E4" }, new[] { card.Rule.Value, card.RuleTitle.Value }.Select(ColorUtility.ToHtmlStringRGB));
            // Kuralın dışındaki boş kare: şerit ve renkli başlık yok
            var hv = Baskin.Hazards(B);
            var plain = Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Vector2Int(i % Baskin.N, i / Baskin.N))
                .First(c => Baskin.CellAt(B, c.x, c.y).T == "floor" && Baskin.CellAt(B, c.x, c.y).O == null && Baskin.UnitAt(B, c.x, c.y) == null
                            && !hv.Marks.Any(m => m.X == c.x && m.Y == c.y) && !hv.Edges.Any(e => e.X == c.x && e.Y == c.y));
            var empty = Card(source, plain);
            Assert.IsNull(empty.Rule, "boş karede şerit yok"); Assert.IsNull(empty.RuleTitle);
            Assert.IsNull(source.Current.InspectStrip); Assert.IsNull(source.Current.InspectTitleColor);
        }

        /// <summary>
        /// Ek5-G7 düzeltmesi: kural karesinin inceleme kartı her kuralın dalında (RaidDataSource.RuleTileStyle): kuralın nesnesi (kereste, varil,
        /// robot kolun kaidesi), vinçteki konteyner, Core'un uyarısında kuralın türündeki işaret (kabin durağı, döküm, su, soğuk, bant, bulut) ve
        /// kenar (Katar'ın açık kenarı). Odalar Core'un kurduğu gibi; birimsiz ilk kural karesi. Sol şerit ve başlık tasarımın kartlarındaki
        /// renkte (sahne/A1–A12, E1 ve E3 ui7.js:65 ve :67): A şeridi #7A44C8 / #C9AAF2, B şeridi #CB57B5 / #F4B6E4, C şeridi #13909A / #9EDDE4.
        /// Yalpa'nın kenarları yalnız yatış turlarında (ilk turda kare yoksa atlanır).
        /// </summary>
        [Test]
        public void Inspect_RuleStrip_EveryRuleBranch_Ek5G7()
        {
            var lanes = new System.Collections.Generic.Dictionary<string, (string strip, string title)>
            {
                ["A"] = ("7A44C8", "C9AAF2"), ["B"] = ("CB57B5", "F4B6E4"), ["C"] = ("13909A", "9EDDE4"),
            };
            var regions = new (string region, string ev, string rule, string lane)[]
            {
                ("jk", "istif", "vinc", "A"), ("in", "kabin", "kabin", "A"), ("sea", "yuruyenyol", "bant", "A"), ("na", "katar", "katar", "A"),
                ("oc", "yalpa", "yalpa", "A"), ("sa", "kereste", "yangin", "B"), ("af", "oluk", "dokum", "B"), ("me", "varil", "varil", "B"),
                ("cn", "robotkol", "kaynak", "B"), ("eeu", "bolme", "su", "C"), ("ru", "koridor", "soguk", "C"), ("weu", "bulut", "bulut", "C"),
            };
            int checkedRules = 0;
            foreach (var (region, ev, ruleKey, lane) in regions)
            {
                Open(region);
                Assert.AreEqual(ev, B.Ev?.Id, region);
                var rule = RaidRuleStyles.Live.For(ruleKey);
                Assert.AreEqual(ruleKey, Corrigible.Game.Raid.RaidRuleStyle.RuleKeyForEvent(ev));
                var hv = Baskin.Hazards(B);
                bool Mine(int x, int y)
                {
                    var o = B.Cells[y, x].O;
                    if (o != null) return (o.K == "kereste" ? "yangin" : o.K == "varil" ? "varil" : o.K == "kol" ? "kaynak" : null) == ruleKey;
                    return ruleKey == "vinc" && Baskin.IsContainer(B, x, y)
                           || hv.Marks.Any(m => m.X == x && m.Y == y && Corrigible.Game.Raid.RaidRuleStyle.RuleKeyForKind(m.Kind) == ruleKey)
                           || hv.Edges.Any(e => e.X == x && e.Y == y && Corrigible.Game.Raid.RaidRuleStyle.RuleKeyForKind(e.Kind) == ruleKey);
                }
                var tiles = Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Vector2Int(i % Baskin.N, i / Baskin.N))
                    .Where(c => Baskin.UnitAt(B, c.x, c.y) == null && Mine(c.x, c.y)).ToList();
                if (ruleKey == "yalpa" && tiles.Count == 0) { Close(); continue; }
                Assert.IsNotEmpty(tiles, region + ": birimsiz kural karesi");
                var card = Card(source, tiles[0]);
                Assert.IsTrue(card.Rule.HasValue && card.RuleTitle.HasValue, region + " " + tiles[0] + ": kural kartı");
                CollectionAssert.AreEqual(new[] { lanes[lane].strip, lanes[lane].title }, new[] { card.Rule.Value, card.RuleTitle.Value }.Select(ColorUtility.ToHtmlStringRGB),
                    region + ": şeridin rengi (tasarımın " + lane + " şeridi)");
                Assert.AreEqual((Color32)rule.Mark, (Color32)card.Rule.Value); Assert.AreEqual((Color32)rule.Ui, (Color32)card.RuleTitle.Value);
                Assert.AreEqual(card.Rule, source.Current.InspectStrip, region); Assert.AreEqual(card.RuleTitle, source.Current.InspectTitleColor, region);
                checkedRules++;
                Close();
            }
            Assert.GreaterOrEqual(checkedRules, 11, "yalpa dışındaki on bir kural sınandı");
        }

        [Test]
        public void Yalpa_Strip_TiltNextAndLines_Hover()
        {
            // Ek 5: kanadın tek odası (saldırı odası) Yalpa odasıdır
            Open("oc", s => { s.Facility.Counter.Clear(); s.Facility.Counter.AddRange(new[] { 1, 0, 0, 0, 0, 0 }); });
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.AreEqual("yalpa", B.Ev?.Id);
            Settle();
            var vm = source.Current;
            Assert.AreEqual("←", vm.TurnEvents[2]);
            Assert.AreEqual("→", vm.TurnEvents[4]);
            // Tur sınırı yok: takvim bu turdan sonraki turlarla, çift turlarda sırayla batı ve doğu
            Assert.AreEqual(B.Turn + Baskin.TurnsAhead + 1, vm.TurnEvents.Length);
            CollectionAssert.AreEqual(new[] { "←", "→", "←", "→" }, vm.TurnEvents.Where(e => e != null));
            Assert.AreEqual("←", vm.TurnEvents[6]);

            // Tur 1: soluk oklar (tilt_next) ve "YALPA 2"; hat yok
            var hv = source.MarksFor(vm).Hazards;
            int col = Enumerable.Range(0, 8).Count(y => Baskin.CellAt(B, 0, y).T != "wall");
            Assert.AreEqual(col, hv.Edges.Count(e => e.Kind == "tilt_next" && e.X == 0 && e.X2 == -1), "batı kenarında soluk oklar");
            Assert.AreEqual("YALPA 2", hv.Marks.Single(h => h.Kind == "tilt_next").Label);
            Assert.IsFalse(hv.Lines.Any(l => l.Kind == "slide"), "önceki turda hat yok");

            // Tur 2 (yatış turu): kurulum
            Put(A, 0, 3);
            var e = Machine(B, 4, 3);
            var bolted = FacilityGearTestKit.AddMachine(B, "zdron", 5, 5);
            Put(T, 3, 6); MakeBody(T);
            Baskin.CellAt(B, 2, 2).O = new Baskin.Obj { K = "hurda", Hp = 2, Max = 2 };
            Baskin.CellAt(B, 6, 6).O = new Baskin.Obj { K = "tel", Hp = 1, Max = 1 };
            B.CargoX = 6; B.CargoY = 1;
            Put(E, 7, 0);
            B.Turn = 2;
            Assert.IsTrue(Baskin.Bolted(B, bolted), "imza makinesi cıvatalı (kademe 1)");
            Republish(source);
            hv = source.MarksFor(source.Current).Hazards;
            var lines = hv.Lines.Where(l => l.Kind == "slide").Select(l => (l.X, l.Y, l.X2, l.Y2, l.Hit)).ToList();
            CollectionAssert.AreEquivalent(Baskin.Slides(B).Select(l => (l.X, l.Y, l.X2, l.Y2, l.Hit)).ToList(), lines, "hatlar Core'un Slides'ı");
            Assert.Contains((0, 3, -1, 3, true), lines, "duvara (kenara) bitişik uzman çarpar");
            Assert.Contains((4, 3, 3, 3, false), lines, "açıktaki makine kayar");
            Assert.Contains((2, 2, 1, 2, false), lines, "hurda kayar");
            Assert.Contains((3, 6, 2, 6, false), lines, "gövde kayar");
            Assert.Contains((6, 1, 5, 1, false), lines, "yük kayar");
            Assert.IsFalse(lines.Any(l => l.Item1 == 5 && l.Item2 == 5), "cıvatalı hatsız");
            Assert.IsFalse(lines.Any(l => l.Item1 == 6 && l.Item2 == 6), "sabit nesne hatsız");
            Assert.AreEqual(col, hv.Edges.Count(x => x.Kind == "tilt"), "koyu oklar");
            Assert.AreEqual("YALPA 1", hv.Marks.Single(h => h.Kind == "tilt").Label);

            Assert.IsTrue(HasRow(Card(source, new Vector2Int(4, 3)), "Yatışta 1 kare kayar", "batı"), "kayan makine");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(0, 3)), "Yatışta çarpar", "−1"), "çarpan uzman");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(5, 5)), "Cıvatalı: yatışta kaymaz"), "cıvatalı");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(6, 6)), "Sabit: kaymaz"), "sabit nesne");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(2, 2)), "Yatışta 1 kare kayar", "batı"), "hurda");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(6, 1)), "Yatışta 1 kare kayar", "batı"), "yük");
            // Kart iki satır: gövdenin karesinde önce ölmemesi için ne yapılacağı; kayma satırı kartın verisinde üçüncüdür, tahtada hattı durur
            var body = FacilityConditionText.TiltRows(B, 3, 6).Single();
            Assert.AreEqual(("Yatışta 1 kare kayar", "batı"), (body.Text, body.Detail), "gövde (kendi hattıyla)");
            CollectionAssert.AreEqual(new[] { "Yerde: taşınmazsa ölür", "Yanındaki ya da üstündeki kişi sırtlar" }, Card(source, new Vector2Int(3, 6)).Rows.Select(r => r.Text), "gövdenin kartı");
        }

        /// <summary>Ek5-Y3 (Ek5-S177 b; A11): makinenin çekip sonra yatışın çarptıracağı birimin satırı kendi hattından (hat çekileceği kareden);
        /// o boş karede satır yok. Cıvatalının üstünde durduğu yükün hattı cıvatalıya yazılmaz. Elde olan hatlarla satır aynı.</summary>
        [Test]
        public void Yalpa_HoverRows_FollowTheUnitNotTheTile()
        {
            Open("oc", s => { s.Facility.Counter.Clear(); s.Facility.Counter.AddRange(new[] { 1, 0, 0, 0, 0, 0 }); });
            Settle();
            Put(A, 2, 3); Put(T, 0, 1); Put(E, 7, 0);
            var anchor = FacilityGearTestKit.AddMachine(B, "capa", 5, 3);
            anchor.Order = 1; anchor.Intent = new Baskin.Intent { Kind = "pull", Dir = 3 };
            var bolted = FacilityGearTestKit.AddMachine(B, "zdron", 5, 5);
            B.CargoX = 5; B.CargoY = 5;
            B.Turn = 4;
            Assert.IsTrue(Baskin.Bolted(B, bolted));
            Republish(source);
            var lines = source.MarksFor(source.Current).Hazards.Lines;
            var line = lines.Single(l => l.Unit == A.Id);
            Assert.AreEqual((4, 3, 5, 3, true), (line.X, line.Y, line.X2, line.Y2, line.Hit), "çekilir, çapaya çarpar");
            Assert.IsTrue(lines.Any(l => l.Unit == 0 && l.X == 5 && l.Y == 5), "kurulum: cıvatalının altındaki yük kayar");
            Assert.IsTrue(HasRow(Card(source, new Vector2Int(2, 3)), "Yatışta çarpar", "−1"), "çekilecek uzmanın kartında");
            Assert.IsFalse(HasRow(Card(source, new Vector2Int(4, 3)), "Yatışta çarpar"), "boş karede değil");
            Assert.IsFalse(HasRow(Card(source, new Vector2Int(5, 3)), "Yatışta çarpar") || HasRow(Card(source, new Vector2Int(5, 3)), "Yatışta 1 kare kayar"), "çapada değil");
            // Altında yük varken cıvata satırı kartın iki satırına sığmaz (niyetsizlik ve yük önce); verisi yalnız odur, yükün hattı karışmaz
            CollectionAssert.AreEqual(new[] { "Cıvatalı: yatışta kaymaz" }, FacilityConditionText.TiltRows(B, 5, 5).Select(r => r.Text), "yükün hattı cıvatalının değil");
            Assert.IsFalse(HasRow(Card(source, new Vector2Int(5, 5)), "Yatışta 1 kare kayar"), "kartında da yok");
            string Rows(System.Collections.Generic.IEnumerable<RaidCardRow> r) => string.Join("|", r.Select(x => x.Text + ":" + x.Detail));
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++)
                Assert.AreEqual(Rows(FacilityConditionText.TiltRows(B, x, y)), Rows(FacilityConditionText.TiltRows(B, x, y, lines)), x + "," + y + ": elde olan hatlarla");
        }

        /// <summary>
        /// Ek5-G8b (Ek5-S155 a): kural kartı kalıplarının Türkçe ekleri. Sayının belirtme eki okunuşun son ünlüsünden (1’i, 2’yi, 3’ü, 6’yı,
        /// 9’u, 10’u, 20’yi), adın yönelme eki okunuşun son ünlüsünden, ünlüyle biten adda y ile (Quinn’e, Can’a, Sara’ya, Ayşe’ye). Ek5-G8b
        /// düzeltmesi (Ek5-V379): yabancı adın eki okunuşa göre (Walter’a, Kate’e, Ivy’ye, Margot’ya, Luke’a, Frank’e); okunuş tablosunun adları
        /// Core'un ad havuzunda. İngilizcede ek yok (çeviri satırı "{0}").
        /// </summary>
        [Test]
        public void RuleCard_TurkishSuffixes()
        {
            var t = typeof(RaidRuleCardText);
            var acc = t.GetMethod("Accusative", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var dat = t.GetMethod("Dative", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(acc); Assert.IsNotNull(dat);
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                foreach (var (n, want) in new[] { (1, "1’i"), (2, "2’yi"), (3, "3’ü"), (4, "4’ü"), (5, "5’i"), (6, "6’yı"), (7, "7’yi"), (8, "8’i"), (9, "9’u"), (10, "10’u"), (20, "20’yi") })
                    Assert.AreEqual(want, acc.Invoke(null, new object[] { n }), n.ToString());
                foreach (var (name, want) in new[] { ("Quinn", "Quinn’e"), ("Agnes", "Agnes’e"), ("Walter", "Walter’a"), ("Can", "Can’a"), ("Sara", "Sara’ya"), ("Ayşe", "Ayşe’ye"), ("Oğuz", "Oğuz’a"),
                    ("Victor", "Victor’a"), ("Kate", "Kate’e"), ("Ivy", "Ivy’ye"), ("Margot", "Margot’ya"), ("Luke", "Luke’a"), ("Frank", "Frank’e"), ("Iris", "Iris’e"), ("Eli", "Eli’ye") })
                    Assert.AreEqual(want, dat.Invoke(null, new object[] { name }), name);
                var pool = new System.Collections.Generic.HashSet<string>(Corrigible.Core.CandidateData.Founders.Concat(Corrigible.Core.CandidateData.Names));
                CollectionAssert.IsEmpty(RaidRuleCardText.ReadingNames.Where(n => !pool.Contains(n)).ToList(), "okunuş tablosunun adları Core'un ad havuzunda");
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual("2", acc.Invoke(null, new object[] { 2 }), "EN: ek yok");
                Assert.AreEqual("Sara", dat.Invoke(null, new object[] { "Sara" }), "EN: ek yok");
                Assert.AreEqual("the robot's 1 hits Quinn for 2", Loc.F("robotun {0} {1} {2} vurur", acc.Invoke(null, new object[] { 1 }), dat.Invoke(null, new object[] { "Quinn" }), 2));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); }
        }
    }
}
