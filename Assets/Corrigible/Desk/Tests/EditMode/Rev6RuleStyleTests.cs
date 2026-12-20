using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 1 · şart renkleri yalnız <c>rules.*</c>'tan (PROMPT.md §7 Aşama 1; geliştirici kararı D6). Core olayı → kural eşlemesi,
    /// işaret türü → kural ve hâl, stilin RaidTheme'den kurulması (<see cref="RaidRuleStyles"/>), öneri anahtarları
    /// (<c>rules.options.family</c> "families" | "move"; <c>rules.state.event.flicker</c> "ink" | "red") ve tahtanın şart işaretlerinde
    /// eski sabit renklere (<see cref="RaidPieceLibrary"/> hazard* yedekleri) düşmemesi. Tema içe aktarılmış olmalı (raid_tokens.json 1.4,
    /// “Corrigible/Sade UI/Tokenları içe aktar”). Sahne açmaz.
    /// </summary>
    public sealed class Rev6RuleStyleTests
    {
        /// <summary>Şerit ataması (PROMPT.md Aşama 5 “Renk ailesi”; ek3_tokens.json rules.&lt;kural&gt;.family).</summary>
        static readonly (string rule, string family)[] Lanes =
        {
            ("vinc", "move"), ("kabin", "move"), ("bant", "move"), ("yalpa", "move"), ("katar", "move"),
            ("yangin", "heat"), ("dokum", "heat"), ("varil", "heat"), ("kaynak", "heat"), ("firtina", "heat"),
            ("su", "env"), ("soguk", "env"), ("bulut", "env"),
        };

        static RaidTheme Theme()
        {
            var t = RaidTheme.Active;
            Assert.IsNotNull(t, "Resources/RaidTheme yok");
            Assert.IsTrue(t.TryGet("rules.family.move.ink", out _), "RaidTheme'de rules.family yok: raid_tokens.json 1.4 içe aktarılmalı");
            return t;
        }

        /// <summary>Temanın okuyucuları; iki öneri anahtarı isteğe bağlı olarak ezilir.</summary>
        static RaidRuleStyles Styles(string family = null, string flicker = null)
        {
            var t = Theme();
            return new RaidRuleStyles(
                k => t.TryGet(k, out var c) ? c : (Color?)null,
                k => t.TryNumber(k, out var v) ? v : (float?)null,
                k => k == "rules.options.family" && family != null ? family
                    : k == "rules.state.event.flicker" && flicker != null ? flicker
                    : t.TryText(k, out var s) ? s : null);
        }

        static Color Family(string family, string role)
        {
            Assert.IsTrue(Theme().TryGet("rules.family." + family + "." + role, out var c), "rules.family." + family + "." + role);
            return c;
        }

        static void AssertColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 0.002f, what + " r");
            Assert.AreEqual(expected.g, actual.g, 0.002f, what + " g");
            Assert.AreEqual(expected.b, actual.b, 0.002f, what + " b");
            Assert.AreEqual(expected.a, actual.a, 0.002f, what + " a");
        }

        static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;

        [Test]
        public void EventMap_MatchesCore()
        {
            Assert.AreEqual(13, RaidRuleStyle.RuleKeys.Length);
            Assert.AreEqual(13, RaidRuleStyle.EventIds.Length);
            CollectionAssert.AreEquivalent(RaidRuleStyle.RuleKeys, RaidRuleStyle.EventIds.Select(RaidRuleStyle.RuleKeyForEvent).ToArray(),
                "her kural tek bir Core olayından");
            foreach (var id in RaidRuleStyle.EventIds)
                Assert.IsTrue(Baskin.RegionEvents.ContainsKey(id), "Core olayı yok: " + id);
            foreach (var key in RaidRuleStyle.RuleKeys)
                Assert.AreEqual(key, RaidRuleStyle.RuleKeyForEvent(RaidRuleStyle.EventForRuleKey(key)), key);
            // Örnek tahtanın eski olayları kural değil; eski "kaynak" (kaynak robotu) rules.kaynak'a (robot kol) eşlenmez
            foreach (var old in new[] { "raf", "gaz", "tavan", "asansor", "kriyo", "turnike", "kaynak", "faz", "suzgec", "tup", "yag" })
                Assert.IsNull(RaidRuleStyle.RuleKeyForEvent(old), old);
            Assert.AreEqual("kaynak", RaidRuleStyle.RuleKeyForEvent("robotkol"));
            Assert.IsNull(RaidRuleStyle.RuleKeyForEvent(null));
        }

        /// <summary>Türün hâli (PROMPT_rev6_ek5.md §7.3 tür tablosu ve dizin.json; Ek5-G1). null: işareti yok, nesnesi anlatır.</summary>
        static readonly (string kind, string state)[] KindStates =
        {
            ("container", null), ("crane_spot", "land"), ("crane_land", "event"), ("crane_wait", "next"), ("shove", "event"),
            ("stop", "preview"), ("stop_cab", "event"), ("ghost", "next"),
            ("belt_n", "belt"), ("belt_e", "belt"), ("belt_s", "belt"), ("belt_w", "belt"),
            ("tilt", "event"), ("tilt_next", "next"), ("slide", "event"),
            ("brink", "edge"),
            ("lumber", "thin"), ("lumber_lit", "event"),
            ("melt", "solid"),
            ("barrel_hot", "event"), ("barrel_blast", "event"),
            ("weld", "event"), ("weld_next", "next"),
            ("shelter", "land"),
            ("flood", "flat"), ("cold", "flat"),
            ("cloud", "flat"), ("cloud_next", "next"), ("nozzle", null),
        };

        [Test]
        public void Kinds_HaveRuleAndState_FrostExcluded()
        {
            CollectionAssert.AreEquivalent(RaidRuleStyle.RuleKinds, KindStates.Select(k => k.kind), "tür tablosu bütün kural türlerini kapsar");
            foreach (var (kind, state) in KindStates)
            {
                Assert.IsNotNull(RaidRuleStyle.RuleKeyForKind(kind), kind);
                Assert.AreEqual(state, RaidRuleStyle.StateForKind(kind), kind);
                if (state != null) CollectionAssert.Contains(RaidRuleStyles.StateNames, state, kind);
            }
            // Her kuralın en az bir işaret türü var
            foreach (var key in RaidRuleStyle.RuleKeys)
                Assert.IsTrue(RaidRuleStyle.RuleKinds.Any(k => RaidRuleStyle.RuleKeyForKind(k) == key), "işaret türü yok: " + key);
            // Kırağı'nın buzu imzanındır (BOREALIS'te koridorla aynı odada), örnek tahtanın türleri de kural değil
            foreach (var kind in new[] { "frost", "freeze", "freeze_next", "gas", "gas_lit", "rail", "hol", "oil", "drain", "tube_hot", "live" })
            {
                Assert.IsNull(RaidRuleStyle.RuleKeyForKind(kind), kind);
                Assert.IsNull(RaidRuleStyle.StateForKind(kind), kind);
            }
        }

        /// <summary>
        /// Core'un on iki tesiste ve Mars'ta ürettiği her işaret, kenar ve hat türü tabloda ve kendi kuralında (buz imzanın); görülen türlerin
        /// birleşimi tablonun kendisi. Yalnız belli bir anda çıkan türler için tahta <see cref="RareMoments"/> ile kurulur.
        /// </summary>
        [Test]
        public void Kinds_ProducedByCore_AreMappedToTheirRule()
        {
            var plan = FacilityMaps.For(79);
            var all = new HashSet<string>();
            foreach (var region in GameData.Regions.Select(r => r.Id).Append(GameData.MarsId))
            {
                var rooms = region == GameData.MarsId ? plan.Region(region) : plan.Rooms.Where(r => r.Region == region);
                var room = rooms.First(r => r.Index == FacilityMaps.AttackIndex);
                var def = GameData.Region(region);
                var B = RaidChain.Open(new Balance(), plan, new RaidParams
                {
                    Seed = 1000, Region = region, RegionName = region, SectorId = room.SectorId, Compute = 4, RaidNumber = 1, Tier = 2,
                    MissionKind = room.Mission, Event = room.Event, Traits = new List<string> { def.Trait }, Signature = def.Enemy,
                    MapSeed = 79, Rooms = new List<string> { room.Id },
                }, new List<RoomReport>());
                Assert.IsNotNull(B.Ev, region + ": odanın olayı kurulmadı");
                var rule = RaidRuleStyle.RuleKeyForEvent(B.Ev.Id);
                Assert.IsNotNull(rule, region + " " + B.Ev.Id);
                var seen = new HashSet<string>();
                void Look()
                {
                    var hazards = Baskin.Hazards(B);
                    seen.UnionWith(hazards.Marks.Select(m => m.Kind).Concat(hazards.Edges.Select(e => e.Kind)).Concat(hazards.Lines.Select(l => l.Kind)));
                }
                for (int turn = 1; turn <= 4; turn++)
                {
                    B.Turn = turn;
                    if (B.Ev.Fuses.Count > 0) B.Ev.Fuses[0].Due = turn + 1; // varil ve kereste: işaret fitil yanınca
                    Look();
                }
                B.Turn = 2; // vinç taşır, kabin kalkar
                foreach (var _ in RareMoments(B)) Look();
                seen.Remove("frost");
                Assert.IsNotEmpty(seen, region + ": kuralın işareti yok");
                foreach (var kind in seen)
                {
                    CollectionAssert.Contains(RaidRuleStyle.RuleKinds, kind, region);
                    Assert.AreEqual(rule, RaidRuleStyle.RuleKeyForKind(kind), region + " " + kind);
                }
                all.UnionWith(seen);
            }
            CollectionAssert.AreEquivalent(RaidRuleStyle.RuleKinds, all, "tablodaki her türü Core üretir (fazla tür yok)");
        }

        /// <summary>Açılışta görünmeyen işaretlerin anları; her adım tahtayı bir ana getirir (2. tur).</summary>
        static IEnumerable<string> RareMoments(Baskin.BState B)
        {
            var ev = B.Ev;
            var unit = B.Units.First(Baskin.OnBoard);
            switch (ev.Id)
            {
                case "istif": // iniş yerinde biri: itme oku; iniş yerinde nesne: vinç bekler
                    unit.X = ev.Q.X; unit.Y = ev.Q.Y;
                    yield return "itme";
                    Baskin.CellAt(B, ev.Q.X, ev.Q.Y).O = new Baskin.Obj { K = "hurda", Hp = 1, Max = 1 };
                    yield return "bekler";
                    break;
                case "kabin": // kabinde yolcu: varış durağında gölgesi
                    unit.X = ev.P.X; unit.Y = ev.P.Y;
                    yield return "yolcu";
                    break;
                case "bulut": // bulut dolu
                    foreach (var p in ev.Area) Baskin.CellAt(B, p.X, p.Y).Cloud = true;
                    yield return "dolu";
                    break;
                case "yuruyenyol": // dört akış yönü (açılan odanın bantları kuzey ve güney)
                    var belt = B.Cells.Cast<Baskin.Cell>().First(c => c.Belt != 0);
                    for (int dir = 1; dir <= 4; dir++) { belt.Belt = dir; yield return "yön " + dir; }
                    break;
            }
        }

        [Test]
        public void Style_ResolvesForEveryRule_FromRulesTokens()
        {
            var styles = Styles();
            Assert.IsTrue(styles.FamiliesOn, "öneri varsayılan açık (rules.options.family = families)");
            foreach (var (rule, family) in Lanes)
            {
                var s = styles.For(rule);
                Assert.IsNotNull(s, rule);
                Assert.AreEqual(rule, s.Key);
                Assert.AreEqual(family, s.Family, rule + " şeridi");
                foreach (var role in RaidRuleStyles.ColorRoles)
                    Assert.IsTrue(Theme().TryGet("rules.family." + family + "." + role, out _), "rules.family." + family + "." + role);
                AssertColor(Family(family, "ink"), s.Ink, rule + " ink");
                AssertColor(Family(family, "mark"), s.Mark, rule + " mark");
                AssertColor(Family(family, "fill"), s.Fill, rule + " fill");
                AssertColor(Family(family, "chip"), s.Chip, rule + " chip");
                AssertColor(Family(family, "chipStroke"), s.ChipStroke, rule + " chipStroke");
                AssertColor(Family(family, "chipText"), s.ChipText, rule + " chipText");
                AssertColor(Family(family, "ui"), s.Ui, rule + " ui");
                AssertColor(Family(family, "uiMark"), s.UiMark, rule + " uiMark");
                AssertColor(Family(family, "uiBg"), s.UiBg, rule + " uiBg");
                AssertColor(Family(family, "text"), s.DamageText, rule + " hasar yazısı");
                AssertColor(Family(family, "sh"), s.Glow, rule + " hasar parıltısı");
                Assert.AreEqual(0.6f, s.Glow.a, 1e-4, rule + " parıltı alfası");
                Assert.IsFalse(string.IsNullOrEmpty(s.Pattern), rule + " deseni (Aşama 5 için taşınır)");
                Assert.AreEqual(Theme().Text("rules." + rule + ".pattern"), s.Pattern, rule + " pattern");
                Assert.AreEqual(Theme().Text("rules." + rule + ".glyph") ?? "", s.Glyph, rule + " glyph");
                // Hâllerin dolgu saydamlığı rules.state.*'tan
                foreach (var st in RaidRuleStyles.StateNames)
                {
                    Assert.IsTrue(Theme().TryNumber("rules.state." + st + ".fill", out var fill), "rules.state." + st + ".fill");
                    Assert.AreEqual(fill, s.State(st).Fill, 1e-4, rule + " " + st + ".fill");
                }
                Assert.AreEqual(0, s.FillAt(null).a, rule + ": hâlsiz tür dolgu almaz");
                Assert.AreEqual(s.State("perm").Fill, s.State("yok").Fill, rule + ": bilinmeyen hâl kalıcıya düşer");
            }
            var preview = styles.For("kabin").State("preview");
            Assert.AreEqual("dash", preview.Frame);
            Assert.AreEqual(30f / 256, preview.DashOn, 1e-3); Assert.AreEqual(18f / 256, preview.DashOff, 1e-3);
            AssertBeltAndPreview(styles);
            Assert.IsNull(styles.For("yok"));
            Assert.IsNull(styles.For(null));
            // Döküm titremez (rules.dokum.flicker = false); kaynak gelecek hâli soluk
            Assert.IsFalse(styles.For("dokum").Flicker);
            Assert.IsFalse(styles.For("dokum").State("solid").Flicker);
            Assert.AreEqual("faded", styles.For("kaynak").Next);
            // Fırtınanın süzülmesi hareket ailesinde
            var storm = styles.For("firtina");
            Assert.IsNotNull(storm.Float, "rules.firtina.float");
            Assert.AreEqual("move", storm.Float.Family);
            AssertColor(Family("move", "ink"), storm.Float.Ink, "süzülme ink");
        }

        /// <summary>Önizlemenin çizgi rolü, bandın okları ve şeritleri, durmuş bandın rengi (aboard8.js ruleTex; 256 px = kare): dokuyu çizen tahta bunları
        /// temadan değil stilden okur.</summary>
        static void AssertBeltAndPreview(RaidRuleStyles styles)
        {
            foreach (var (rule, family) in Lanes)
            {
                var s = styles.For(rule);
                foreach (var st in RaidRuleStyles.StateNames)
                {
                    AssertColor(Family(family, st == "preview" ? "mark" : "ink"), s.LineAt(st), rule + " " + st + " çizgi");
                    Assert.AreEqual(st is "belt" or "beltStop", s.State(st).Chevron != null, rule + " " + st + " oku");
                    Assert.AreEqual(st == "belt", s.State(st).Stripe != null, rule + " " + st + " yan şeridi");
                }
            }
            var bant = styles.For("bant");
            foreach (var st in new[] { "belt", "beltStop" })
            {
                var c = bant.State(st).Chevron;
                CollectionAssert.AreEqual(new[] { 0.3f, 0.7f }, c.At, st + " okların yeri");
                Assert.AreEqual(0.12f, c.HalfWidth, 1e-4, st); Assert.AreEqual(0.25f, c.HalfHeight, 1e-4, st); Assert.AreEqual(0.11f, c.Thickness, 1e-4, st);
                Assert.AreEqual(st == "belt" ? 6f / 256 : 0, c.Outline, 1e-3, st + " konturu");
            }
            var fill = Family("move", "fill");
            AssertColor(new Color(fill.r, fill.g, fill.b, 0.96f), bant.ChevronAt("belt"), "bandın oku");
            Assert.AreEqual("9AA1A552", ColorUtility.ToHtmlStringRGBA(bant.ChevronAt("beltStop")), "durmuş bandın oku şeritten değil");
            Assert.AreEqual(0, bant.ChevronAt("event").a, "oku olmayan hâl");
            var stripe = bant.State("belt").Stripe;
            Assert.AreEqual(0.92f, stripe.Alpha, 1e-4); Assert.AreEqual(16f / 256, stripe.Inset, 1e-3); Assert.AreEqual(8f / 256, stripe.End, 1e-3); Assert.AreEqual(6f / 256, stripe.Height, 1e-3);
        }

        [Test]
        public void FamilyOptionMove_AllRulesAndMarksPurple()
        {
            var styles = Styles(family: "move");
            Assert.IsFalse(styles.FamiliesOn);
            var ink = Family("move", "ink"); var fill = Family("move", "fill"); var chip = Family("move", "chip");
            foreach (var key in RaidRuleStyle.RuleKeys)
            {
                var s = styles.For(key);
                Assert.IsNotNull(s, key);
                Assert.AreEqual("move", s.Family, key);
                AssertColor(ink, s.Ink, key + " ink");
                AssertColor(fill, s.Fill, key + " fill");
                AssertColor(chip, s.Chip, key + " chip");
            }
            foreach (var kind in RaidRuleStyle.RuleKinds)
            {
                var ev = RaidRuleStyle.EventForRuleKey(RaidRuleStyle.RuleKeyForKind(kind));
                var s = RaidBoard3D.RuleStyleFor(styles, ev, kind);
                Assert.IsNotNull(s, kind);
                AssertColor(ink, s.Ink, kind + " mor");
            }
            // Açıkken ısı ve ortam şeritleri mordan ayrı
            var lanes = Styles(family: "families");
            Assert.IsFalse(Same(ink, lanes.For("dokum").Ink), "döküm ısı şeridinde");
            Assert.IsFalse(Same(ink, lanes.For("su").Ink), "su ortam şeridinde");
            AssertColor(ink, lanes.For("vinc").Ink, "vinç hareket şeridinde");
        }

        [Test]
        public void RuleMarks_NeverHardcodedColour_WhenThemePresent()
        {
            var styles = Styles();
            var lib = ScriptableObject.CreateInstance<RaidPieceLibrary>();
            try
            {
                var legacy = new[]
                {
                    lib.hazardCloud, lib.hazardCloudEdge, lib.hazardFlame, lib.hazardWeld, lib.hazardLift, lib.hazardHall, lib.hazardBrink,
                    lib.hazardTilt, lib.hazardMelt, lib.hazardFlood, lib.hazardCold, lib.hazardCrane, lib.hazardStorm, lib.threat,
                };
                foreach (var kind in RaidRuleStyle.RuleKinds)
                {
                    var rule = RaidRuleStyle.RuleKeyForKind(kind);
                    var ev = RaidRuleStyle.EventForRuleKey(rule);
                    var s = RaidBoard3D.RuleStyleFor(styles, ev, kind);
                    Assert.IsNotNull(s, kind + " (" + ev + ") stilsiz: eski renge düşerdi");
                    var family = Lanes.Single(l => l.rule == rule).family;
                    AssertColor(Family(family, "ink"), s.Ink, kind + " ink");
                    foreach (var c in legacy) Assert.IsFalse(Same(c, s.Ink), kind + " ink eski sabit renk");
                    var state = RaidRuleStyle.StateForKind(kind);
                    var f = s.FillAt(state);
                    AssertColor(Family(family, "fill"), new Color(f.r, f.g, f.b, Family(family, "fill").a), kind + " dolgu rengi");
                    Assert.AreEqual(state == null ? 0 : Theme().Number("rules.state." + state + ".fill"), f.a, 1e-4, kind + " dolgu saydamlığı");
                }
            }
            finally { Object.DestroyImmediate(lib); }
        }

        [Test]
        public void LegacyEventsFrostAndMissingTheme_KeepOldColours()
        {
            var styles = Styles();
            Assert.IsNull(RaidBoard3D.RuleStyleFor(styles, "koridor", "frost"), "Kırağı'nın buzu kendi rengini korur");
            Assert.IsNotNull(RaidBoard3D.RuleStyleFor(styles, "koridor", "cold"));
            Assert.IsNull(RaidBoard3D.RuleStyleFor(styles, "kaynak", "weld"), "örnek tahtanın kaynak robotu");
            Assert.IsNotNull(RaidBoard3D.RuleStyleFor(styles, "robotkol", "weld"), "robot kol");
            Assert.IsNull(RaidBoard3D.RuleStyleFor(styles, "asansor", "stop"), "örnek tahtanın yük asansörü");
            Assert.IsNotNull(RaidBoard3D.RuleStyleFor(styles, "kabin", "stop"));
            Assert.IsNull(RaidBoard3D.RuleStyleFor(styles, null, "cloud"), "olaysız tahta");
            Assert.IsNull(RaidBoard3D.RuleStyleFor(null, "istif", "crane_land"), "stil kaynağı yok (editör önizlemesi)");
            // İçe aktarılmamış tema: aile rengi yok → stil yok → eski renkler
            var empty = new RaidRuleStyles(_ => null, _ => null, _ => null);
            foreach (var key in RaidRuleStyle.RuleKeys) Assert.IsNull(empty.For(key), key);
        }

        [Test]
        public void EventFlicker_InkByDefault_RedWhenOff()
        {
            var red = new Color(1, 0, 0, 1);
            var on = Styles().For("vinc");
            Assert.IsTrue(on.EventFlickerInk, "rules.state.event.flicker = ink (öneri açık)");
            AssertColor(on.Ink, on.EventPulse(red), "VİNÇ 1 şerit mürekkebiyle titrer");
            var off = Styles(flicker: "red").For("vinc");
            Assert.IsFalse(off.EventFlickerInk);
            AssertColor(red, off.EventPulse(red), "kapalıyken kırmızı");
        }

        static void AssertPath(RaidRuleStyle.PathStyle p, string what, float under, float underAlpha, float line, Vector2 head, Vector2 lead, Vector2 dash, int back)
        {
            Assert.IsNotNull(p, what);
            Assert.AreEqual(under, p.UnderPixels, 1e-4f, what + " altlık");
            AssertColor(new Color(1, 1, 1, underAlpha), p.Under, what + " altlığın rengi");
            Assert.AreEqual(line, p.LinePixels, 1e-4f, what + " çizgi");
            Assert.AreEqual(head, p.HeadPixels, what + " uç");
            Assert.AreEqual(lead, p.HeadLead, what + " ucun öne taşması");
            Assert.AreEqual(dash, new Vector2(p.DashOn, p.DashOff), what + " kesik");
            Assert.AreEqual(back, p.HeadBack, what + " ucun yönü (geri nokta)");
        }

        /// <summary>
        /// Ek5-G6 · ekran katmanının ölçüleri her kuralın stilinde (rules.arrow, arc, turn, edgeArrow, damage, label). Beklenenler tasarımdan elle:
        /// sa8.js rArrow (beyaz 14 α .95, şerit 8, uçlar 33 / 25 öne 13 / 10, kırpma 20 / 16), arc (11 α .9, 6, kesik 16 / 10, uçlar 28 / 21 öne
        /// 10 / 7, yön pts[n−3]'ten), astates8.js A10B kesiği [14, 9], A12 yayı (R 1,3, t 0,2, 30 adım, 12 α .95, 6,5, uçlar 28 / 21 öne 9 / 7),
        /// A11 köşeli oku (0,72 dışarıda, 1 birim, hw 9, hh 15, th 9, beyaz 6), rdmg (32, metin + 22, Plex 21, kenar 2,4) ve kural etiketi
        /// (kenar 2,2, gölge α .45); parıltının üssü Ek5-G1'in aralıklarından (açık 1,8, koyu 0,35).
        /// </summary>
        [Test]
        public void ScreenNodes_EveryLane_DesignValues()
        {
            var styles = Styles();
            foreach (var (rule, _) in Lanes)
            {
                var s = styles.For(rule);
                Assert.IsNotNull(s, rule);
                foreach (var (part, value) in new (string, object)[] { ("arrow", s.Arrow), ("arc", s.Arc), ("turn", s.Turn), ("edgeArrow", s.EdgeArrow), ("damage", s.Damage), ("label", s.Label) })
                    Assert.IsNotNull(value, rule + ": rules." + part);
            }
            var v = styles.For("vinc");
            AssertPath(v.Arrow, "ok", 14, 0.95f, 8, new Vector2(33, 25), new Vector2(13, 10), new Vector2(14, 9), 1);
            Assert.AreEqual(new Vector2(20, 16), new Vector2(v.Arrow.TrimStart, v.Arrow.TrimEnd), "okun kırpması");
            Assert.AreEqual(0.03f, v.Arrow.Height, 1e-4f);
            AssertPath(v.Arc, "kavis", 11, 0.9f, 6, new Vector2(28, 21), new Vector2(10, 7), new Vector2(16, 10), 2);
            Assert.AreEqual(40, v.Arc.Segments);
            AssertPath(v.Turn, "dönüş yayı", 12, 0.95f, 6.5f, new Vector2(28, 21), new Vector2(9, 7), Vector2.zero, 2);
            Assert.AreEqual(1.3f, v.Turn.Radius, 1e-4f); Assert.AreEqual(0.2f, v.Turn.Inset, 1e-4f); Assert.AreEqual(30, v.Turn.Segments); Assert.AreEqual(0.03f, v.Turn.Height, 1e-4f);
            var e = v.EdgeArrow;
            Assert.AreEqual(new[] { 0.72f, 1, 0, 9, 15, 9, 6 }, new[] { e.Offset, e.Length, e.Height, e.HalfWidth, e.HalfHeight, e.Thickness, e.OutlinePixels });
            AssertColor(Color.white, e.Outline, "köşeli okun çevresi");
            var d = v.Damage;
            Assert.AreEqual(new[] { 32f, 22, 2.4f, 1, 21, 12 }, new[] { d.Height, d.Pad, d.EdgePixels, d.EdgeInset, d.FontPixels, d.GlowBlur });
            Assert.AreEqual(1.8f, d.GlowLinearKLight, 1e-4f, "açık zeminde üs"); Assert.AreEqual(1f, d.GlowLinearKMid, 1e-4f, "orta zeminde üs (Ek5-G7)");
            Assert.AreEqual(0.35f, d.GlowLinearKDark, 1e-4f, "çok koyu zeminde üs");
            // Aralıklar: açık plaka #D2D0CD 1,15–2,20 ve çok koyu #1F2326 0,25–0,45 (adim_Ek5-G1.md §4); orta (L* ≈ 50–70) G6'nın kutularında en iyi 1,0–1,45
            // (adim_Ek5-G6.md §10.6, Ek5-S152 (a)); sıra açık > orta > koyu
            Assert.Greater(d.GlowLinearKLight, 1.15f); Assert.Less(d.GlowLinearKLight, 2.2f); Assert.Greater(d.GlowLinearKDark, 0.25f); Assert.Less(d.GlowLinearKDark, 0.45f);
            Assert.GreaterOrEqual(d.GlowLinearKMid, 0.8f); Assert.LessOrEqual(d.GlowLinearKMid, 1.45f);
            Assert.AreEqual(1.8f, d.GlowLinearK(RaidRuleStyle.DamageGround.Light)); Assert.AreEqual(1f, d.GlowLinearK(RaidRuleStyle.DamageGround.Mid)); Assert.AreEqual(0.35f, d.GlowLinearK(RaidRuleStyle.DamageGround.Dark));
            // Ek5-G7 düzeltmesi: ana dolgusu L* < 30 olan nesne (Rev9 kapısı: kereste yığınının kabuğu 16,5) çok koyu sınıfta
            CollectionAssert.AreEqual(new[] { "kereste" }, d.DarkObjects, "rules.damage.darkObjects");
            Assert.AreEqual(new[] { 2.2f, 1, 0.45f }, new[] { v.Label.EdgePixels, v.Label.EdgeInset, v.Label.ShadowAlpha });
            // Ek5-G6 düzeltmesi: kural etiketinin çapadan kayması (tasarımın d'si; A4 −22, A5 −18, A12 −16; Ek5-V358)
            Assert.AreEqual(new Vector2(0, -20), v.Label.Offset, "kural etiketi çapanın 20 px üstünde");
        }

        /// <summary>
        /// Ek5-G7 düzeltmesi (Ek5-S152 (a) sınıfları L* ile): kural hasarı kutusunun karesinin zemin sınıfı. Boş açık zemin açık; duvar, birim,
        /// döküm, su ve L* ≥ 30 nesne (varil) orta; tahtanın dışı, kanal ve rules.damage.darkObjects'teki nesne (kereste yığını, L* 16,5) çok koyu.
        /// </summary>
        [Test]
        public void DamageGround_ByCell_DarkObjectsAreDark()
        {
            var d = Styles().For("yangin").Damage;
            Assert.IsNotNull(d);
            var B = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
            foreach (var c in B.Cells) { c.T = "floor"; c.O = null; c.Melt = c.Flood = false; }
            B.Units.Clear();
            B.Cells[1, 1].O = new Baskin.Obj { K = "kereste", Hp = 1, Max = 1 };
            B.Cells[1, 2].O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
            B.Cells[1, 3].T = "wall"; B.Cells[1, 4].T = "cable"; B.Cells[1, 5].Melt = true; B.Cells[1, 6].Flood = true;
            B.Units.Add(new Baskin.Unit { Id = 901, Type = "bakim", Side = 'e', X = 0, Y = 2, Hp = 2, Max = 2 });
            RaidRuleStyle.DamageGround G(int x, int y, bool inside = true) => RaidBoard3D.DamageGroundOf(B, x, y, inside, d);
            Assert.AreEqual(RaidRuleStyle.DamageGround.Light, G(0, 0), "boş açık zemin");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Dark, G(1, 1), "kereste yığını (L* 16,5)");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, G(2, 1), "varil (L* ≈ 65)");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, G(3, 1), "duvar");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Dark, G(4, 1), "kanal");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, G(5, 1), "döküm");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, G(6, 1), "su");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, G(0, 2), "birim");
            Assert.AreEqual(RaidRuleStyle.DamageGround.Dark, G(-1, 0, false), "tahtanın dışı");
            // Liste boşsa kereste de orta (token yoksa eski kural)
            var none = new RaidRuleStyle.DamageStyle();
            Assert.AreEqual(RaidRuleStyle.DamageGround.Mid, RaidBoard3D.DamageGroundOf(B, 1, 1, true, none));
        }

        /// <summary>Ek5-G6: kodda yedek ölçü yok. Gerekli bir yaprak eksikse o düğüm kapanır (eski 3B çizime düşer), ötekiler durur; kesik ve
        /// ucun geri noktası isteğe bağlıdır (kesiksiz, son parça).</summary>
        [Test]
        public void ScreenNodes_MissingLeaf_ClosesOnlyThatNode()
        {
            var t = Theme();
            var cut = new HashSet<string> { "rules.turn.segments", "rules.damage.glowLinearK.dark", "rules.arrow.dashPx[0]", "rules.arrow.dashPx[1]", "rules.arc.headBack" };
            var s = new RaidRuleStyles(
                k => t.TryGet(k, out var c) ? c : (Color?)null,
                k => !cut.Contains(k) && t.TryNumber(k, out var v) ? v : (float?)null,
                k => t.TryText(k, out var x) ? x : null).For("kaynak");
            Assert.IsNull(s.Turn, "dönüş yayı kapandı");
            Assert.IsNull(s.Damage, "hasar kutusu kapandı");
            Assert.IsNotNull(s.Arrow); Assert.IsNotNull(s.Arc); Assert.IsNotNull(s.EdgeArrow); Assert.IsNotNull(s.Label);
            Assert.AreEqual(0, s.Arrow.DashOn, "kesik yoksa düz"); Assert.AreEqual(1, s.Arc.HeadBack, "geri nokta yoksa son parça");
        }

        /// <summary>Tahtanın şart çizimi (DrawRuleHazard) eski sabit renk okumaz; köprü oyun metni anahtarı okumaz (D3).</summary>
        [Test]
        public void Source_RulePathHasNoHardcodedColours_NoGameTextKeys()
        {
            var board = File.ReadAllText("Assets/Corrigible/Game/Raid/RaidBoard3D.cs");
            int start = board.IndexOf("bool DrawRuleHazard(", StringComparison.Ordinal);
            int end = board.IndexOf("void DrawHazard(", start, StringComparison.Ordinal);
            Assert.Greater(start, 0); Assert.Greater(end, start);
            var rulePath = board.Substring(start, end - start);
            StringAssert.DoesNotContain("lib.hazard", rulePath, "şart çizimi yalnız stilin renklerini kullanır");
            StringAssert.DoesNotContain("new Color", rulePath);
            var bridge = File.ReadAllText("Assets/Corrigible/Desk/Scripts/Bridge/RaidRuleStyles.cs");
            foreach (var leaf in new[] { ".label\"", ".card\"", ".wait\"", ".countdown\"", ".tags", ".unitTag\"", ".after\"", "float.dmg", "float.extra" })
                StringAssert.DoesNotContain(leaf, bridge, "oyun metni tokendan okunmaz: " + leaf);
        }
    }
}
