using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-I4a · kural hasarı kutusunun yeri (<see cref="RaidRulePlacement"/>): tasarımın sekiz kutusu (A1, A3, A4 × 2, A8, A11 × 2, A12),
    /// yan, sıra, çarpma ve etiketten itilme sahnesiz; tahminin ve makine evresinin kutusu Baskin sahnesinde. Ek5-I4b · kural etiketinin karesi
    /// ve itilmesi, DÜŞER'in yeri. Boş sahne açıkken koşar
    /// (Baskin.unity eklemeli açılır, kaydedilmez).
    /// </summary>
    public sealed class RaidRulePlacementTests
    {
        static RaidRuleStyle Rule(string key) => RaidRuleStyles.Active.For(key);
        static readonly RaidLabelPlacement Tops = new RaidLabelPlacement();

        static Baskin.BState Empty()
        {
            var B = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
            foreach (var c in B.Cells) { c.T = "floor"; c.O = null; c.Melt = c.Flood = false; }
            B.Units.Clear();
            return B;
        }

        static Baskin.Unit Add(Baskin.BState B, string type, int x, int y)
        {
            var u = new Baskin.Unit { Id = 901 + B.Units.Count, Type = type, Side = Baskin.UnitTypes[type].Side, X = x, Y = y, Hp = 2, Max = 2 };
            B.Units.Add(u);
            return u;
        }

        static Baskin.HazardView View(string id, params Baskin.Unit[] struck)
        {
            var hv = new Baskin.HazardView { Event = id };
            foreach (var u in struck) hv.Warnings.Add(new Baskin.HazardWarn { Unit = u.Id, Damage = 1 });
            return hv;
        }

        static void Line(Baskin.HazardView hv, string kind, bool hit, int x, int y, int x2, int y2) =>
            hv.Lines.Add(new Baskin.HazardLine { X = x, Y = y, X2 = x2, Y2 = y2, Kind = kind, Hit = hit });

        static void Barrel(Baskin.HazardView hv, int x, int y) => hv.Marks.Add(new Baskin.HazardMark { X = x, Y = y, Kind = "barrel_hot" });

        static RaidRulePlacement.Place Box(Baskin.BState B, Baskin.HazardView hv, Baskin.Unit u) =>
            RaidRulePlacement.Box(B, hv, Rule(RaidRuleStyle.RuleKeyForEvent(hv.Event)), u.X, u.Y, u.Side == 'e' ? Tops.MachineTop(u.Type) : Tops.pawnHeight);

        /// <summary>Kutunun ortasının birimin karesine göre ekrandaki yeri (1080p px, y aşağı): izometrik kamera 45° / 45°,
        /// <c>camera.pixelsPerUnitAt1080</c>. Kutunun liftPx'i katılmaz (tasarımda da aynı).</summary>
        static Vector2 Screen(Vector3 lift, Vector2 offset)
        {
            float k = RaidTheme.Active.Number("camera.pixelsPerUnitAt1080") * Mathf.Cos(45 * Mathf.Deg2Rad), v = k * Mathf.Sin(45 * Mathf.Deg2Rad);
            return new Vector2((lift.x - lift.z) * k, (-lift.x - lift.z) * v - lift.y * k) + offset;
        }

        static void Near(Vector2 expected, Vector2 actual, float tolerance, string what)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, what + " x"); Assert.AreEqual(expected.y, actual.y, tolerance, what + " y");
        }

        /// <summary>Planın tablosu: tasarımın çapası (yükseklik; çarpmada okun ortası) ve d'si ile bizim kutumuzun farkı (sol, üst).</summary>
        [Test]
        public void EightDesignBoxes_AsThePlanTable()
        {
            void Row(string card, RaidRulePlacement.Place p, RaidRulePlacement.Row row, bool right, Vector3 at, float dx, float dy, float left, float top)
            {
                Assert.AreEqual((row, right), (p.Row, p.Right), card + " sıra ve yan");
                var delta = Screen(p.Lift, p.Offset) - Screen(at, new Vector2(dx, dy));
                Near(new Vector2(left, top), delta, 0.15f, card);
                Debug.Log("[Ek5-I4a] " + card + " fark sol " + delta.x.ToString("0.00") + " üst " + delta.y.ToString("0.00"));
            }
            Vector3 Up(float h) => Vector3.up * h;
            const RaidRulePlacement.Row body = RaidRulePlacement.Row.Body, top = RaidRulePlacement.Row.Top;

            var B = Empty(); var w = Add(B, "emp", 5, 5); var hv = View("istif", w); Line(hv, "shove", false, 5, 5, 6, 5);
            Row("A1 Walter F3", Box(B, hv, w), body, false, Up(.55f), -74, 4, 2, -2);

            B = Empty(); var r = Add(B, "bakim", 3, 3);
            Row("A3 robot D5", Box(B, View("oluk", r), r), body, false, Up(.6f), -70, 8, -2, -1.94f);

            B = Empty(); r = Add(B, "bakim", 4, 3); B.Ev = new Baskin.EvState { Id = "robotkol", P = new Baskin.Pt(3, 3) };
            Row("A12 robot E5", Box(B, View("robotkol", r), r), body, true, Up(.5f), 74, -4, -2, 1.94f);

            B = Empty(); r = Add(B, "bakim", 6, 3); var bomb = Add(B, "bomba", 6, 5); hv = View("varil", r, bomb); Barrel(hv, 6, 4);
            // Kutu künyeyle aynı çapada: robotun tepesi 1,3'ün üstüne çıkarsa kutu da o kadar yukarıda (81,25 px / birim)
            Row("A4 robot G5", Box(B, hv, r), top, true, Up(1.2f), 62, -6, 0, 1.88f - (Tops.robotHeight - 1.3f) * RaidTheme.Active.Number("camera.heightPxPerUnit"));
            Row("A4 bomba G3", Box(B, hv, bomb), top, true, Up(.9f), 62, -6, 0, -2.19f);

            // A11: doğuya yatış; F4 engelin (E3) tam üstünde, Walter orada
            B = Empty(); w = Add(B, "emp", 5, 4); r = Add(B, "bakim", 3, 5); hv = View("yalpa", w, r);
            Line(hv, "slide", true, 5, 4, 6, 4); Line(hv, "slide", true, 3, 5, 4, 5);
            Row("A11 Walter F4→G4", Box(B, hv, w), RaidRulePlacement.Row.HitAbove, true, new Vector3(.5f, .3f, 0), 44, -40, 2, 2);
            Row("A11 robot D3→E3", Box(B, hv, r), RaidRulePlacement.Row.HitBelow, true, new Vector3(.5f, .3f, 0), 48, 36, 0, 0);

            // A8: SOĞUK'un +1'i gövde sırasında kalır (Ek5-V411): ölçüt tutmaz, tasarım 1,0 yüksekliğinde
            B = Empty(); var a = Add(B, "ana", 3, 4);
            Row("A8 +1 D4", Box(B, View("koridor"), a), body, false, Up(1), -66, -2, -6, 40.56f);
        }

        /// <summary>Ek5-Y3 (A11): çapa robotunun çekip sonra çarptıracağı birimin hattı birimi taşır. Vuracağı kare hattın başı, kutusu orada duran
        /// bir birimin kutusuyla aynı (engelin üstünde, sağda); çekildiği yerdeki öbür birim onun hattını almaz; okun ucundaki çapanın kutusu
        /// okun geldiği yanın karşısında, sağda.</summary>
        [Test]
        public void PulledUnit_BoxByTheObstacle_AnchorBoxOnTheRight()
        {
            var B = Empty(); var a = Add(B, "ana", 2, 2); var anchor = Add(B, "capa", 5, 2); var hv = View("yalpa", a, anchor);
            Line(hv, "slide", true, 4, 2, 5, 2); hv.Lines[0].Unit = a.Id;
            Assert.AreEqual((4, 2), RaidRulePlacement.StrikeTile(hv, a)); Assert.AreEqual((5, 2), RaidRulePlacement.StrikeTile(hv, anchor), "çapa durduğu karede");
            var p = RaidRulePlacement.Box(B, hv, Rule("yalpa"), 4, 2, 1, a.Id);
            var C = Empty(); var still = Add(C, "ana", 4, 2); Add(C, "capa", 5, 2); var hs = View("yalpa", still); Line(hs, "slide", true, 4, 2, 5, 2);
            var q = Box(C, hs, still);
            Assert.AreEqual((RaidRulePlacement.Row.HitAbove, true), (p.Row, p.Right)); Assert.AreEqual((q.Row, q.Right, q.Lift, q.Offset), (p.Row, p.Right, p.Lift, p.Offset), "orada duran birim gibi");
            var b = Box(B, hv, anchor);
            Assert.AreEqual((RaidRulePlacement.Row.Body, true), (b.Row, b.Right), "çapa: ok soldan gelir, kutu sağda");
            var other = Add(B, "emp", 4, 2);
            Assert.AreEqual(RaidRulePlacement.Row.Body, Box(B, hv, other).Row, "karedeki öbür birim çekilenin hattını almaz");
        }

        /// <summary>Yalpa'nın çarpması dört yönde: kutu engelin karesine hep aynı uzaklıkta, engelin yanına göre aynalı; engelin ekranda tam
        /// üstündeki karede (kuzeydoğu) birim varsa altında. Doğuya yatışta çapa okun ortası (tasarımın iki noktası).</summary>
        [Test]
        public void Tilt_FourDirections_BoxStaysByTheObstacle()
        {
            var d = Rule("yalpa").Damage;
            foreach (var (dx, dy, right) in new[] { (1, 0, true), (0, 1, true), (-1, 0, false), (0, -1, false) })
                foreach (bool below in new[] { false, true })
                {
                    string what = dx + "," + dy + (below ? " altında" : " üstünde");
                    var B = Empty(); var u = Add(B, "emp", 4, 4); var hv = View("yalpa", u); Line(hv, "slide", true, 4, 4, 4 + dx, 4 + dy);
                    if (below) Add(B, "tek", 4 + dx + 1, 4 + dy - 1);
                    var p = Box(B, hv, u);
                    Assert.AreEqual((below ? RaidRulePlacement.Row.HitBelow : RaidRulePlacement.Row.HitAbove, right), (p.Row, p.Right), what);
                    var offset = below ? d.HitBelowOffset : d.HitOffset;
                    Assert.AreEqual(right ? offset.x : -offset.x, p.Offset.x, 1e-4f, what + " kayma x"); Assert.AreEqual(offset.y, p.Offset.y, 1e-4f, what + " kayma y");
                    if (dx - dy > 0) Assert.AreEqual(0, (p.Lift - new Vector3(dx * .5f, d.HitHeight, -dy * .5f)).magnitude, 1e-4f, what + ": çapa okun ortası");
                    // Engelin karesinden: doğuya yatışın yeri, sola yatışta aynası
                    var east = Screen(new Vector3(-.5f, d.HitHeight, 0), offset);
                    Near(new Vector2(right ? east.x : -east.x, east.y), Screen(p.Lift - new Vector3(dx, 0, -dy), p.Offset), 0.01f, what + ": engele göre");
                }
        }

        /// <summary>Yan: okun karşısı (çıkan önce, sonra giren), komşu nesneye göre, yoksa sol. Nesne birinin solundaysa hepsi sağa; nesne birimin
        /// sağ üstündeyse (doğu) o birimin kutusu solda kalır, sağdaki kutu gövdesini keserdi.</summary>
        [Test]
        public void Side_ArrowThenObjectThenLeft()
        {
            foreach (var (dx, dy, goesRight) in new[] { (1, 0, true), (0, 1, true), (-1, 0, false), (0, -1, false) })
            {
                var B = Empty(); var u = Add(B, "emp", 4, 4);
                var hv = View("istif", u); Line(hv, "shove", false, 4, 4, 4 + dx, 4 + dy);
                Assert.AreEqual(!goesRight, Box(B, hv, u).Right, "çıkan ok " + dx + "," + dy);
                hv = View("yalpa", u); Line(hv, "slide", true, 4 + dx, 4 + dy, 4, 4);
                Assert.AreEqual(!goesRight, Box(B, hv, u).Right, "gelen ok " + dx + "," + dy + " yönünden");
                Line(hv, "slide", false, 4, 4, 4 - dx, 4 - dy);
                Assert.AreEqual(goesRight, Box(B, hv, u).Right, "çıkan ok öncelikli " + dx + "," + dy);

                hv = View("varil", u); Barrel(hv, 4 + dx, 4 + dy);
                Assert.AreEqual(!goesRight, Box(B, hv, u).Right, "varil " + dx + "," + dy);
                B.Ev = new Baskin.EvState { Id = "robotkol", P = new Baskin.Pt(4 + dx, 4 + dy) };
                Assert.AreEqual(!goesRight, Box(B, View("robotkol", u), u).Right, "kol " + dx + "," + dy);
            }
            var E = Empty(); var alone = Add(E, "emp", 4, 4); var far = View("varil", alone); Barrel(far, 6, 6);
            Assert.IsFalse(Box(E, far, alone).Right, "komşuda nesne yok: sol");

            // Varil (4, 4); birimler: batıda (varil sağ üstte), doğuda (varil solda), güneyde (varil sol üstte), kuzeyde (varil sağ altta)
            Baskin.Unit West(Baskin.BState S) => Add(S, "tek", 3, 4);
            Baskin.Unit North(Baskin.BState S) => Add(S, "ana", 4, 3);
            bool[] Sides(params Func<Baskin.BState, Baskin.Unit>[] who)
            {
                var S = Empty(); var all = who.Select(f => f(S)).ToArray(); var hv = View("varil", all); Barrel(hv, 4, 4);
                return all.Select(u => Box(S, hv, u).Right).ToArray();
            }
            CollectionAssert.AreEqual(new[] { false, false }, Sides(West, North), "varil ikisinin de sağında: hepsi sola");
            CollectionAssert.AreEqual(new[] { true, true }, Sides(S => Add(S, "emp", 4, 5), North), "varil birinin solunda: hepsi sağa (A4)");
            CollectionAssert.AreEqual(new[] { true, true, false }, Sides(S => Add(S, "bakim", 5, 4), North, West), "varil batıdakinin sağ üstünde: o solda kalır");
            // Ek5-V438: kuzeydekinin sağ satır komşusu (doğudaki) da vurulan bir uzman: etiketi sağdaki kutuyu keserdi; sol da doluysa sağda kalır
            CollectionAssert.AreEqual(new[] { true, false, false }, Sides(S => Add(S, "emp", 5, 4), North, West), "doğuda uzman: kuzeydeki solda");
            CollectionAssert.AreEqual(new[] { true, true, false }, Sides(S => Add(S, "emp", 5, 4), North, S => Add(S, "tek", 3, 2)), "solunda da vurulan uzman: sağda kalır");
            var D = Empty(); var between = North(D); var east = Add(D, "emp", 5, 4); var both = View("varil", between, east); Barrel(both, 4, 4); Barrel(both, 4, 2);
            Assert.IsTrue(Box(D, both, between).Right, "sol üstünde de varil: kutu onun gövdesini keserdi, sağda kalır");

            // 25 Aralık 2026: sağ satır komşusu sıra numaralı makineyse de solda (figürün künyesi makinenin sıra kutusuyla aynı boyda)
            CollectionAssert.AreEqual(new[] { true, false }, Sides(S => { var m = Add(S, "bakim", 5, 4); m.Order = 1; return m; }, North), "doğuda sıra numaralı makine: kuzeydeki uzman solda");

            // Vurulmayan birim öbeğe girmez; iki varilin arasındaki birim iki öbeği birleştirir
            var N = Empty(); var north = North(N); var idle = Add(N, "emp", 4, 5); var one = View("varil", north); Barrel(one, 4, 4);
            Assert.IsFalse(Box(N, one, north).Right, "vurulmayan birim saymaz");
            var M = Empty(); var mid = Add(M, "emp", 4, 4); var end = Add(M, "tek", 4, 1); var south = Add(M, "ana", 4, 6);
            var two = View("varil", mid, end, south); Barrel(two, 4, 2 + 1); Barrel(two, 4, 5);
            Assert.IsTrue(Box(M, two, south).Right && Box(M, two, mid).Right, "iki varil: bağlı birimler aynı yanda");
            Assert.IsFalse(Box(M, two, end).Right, "bağsız birim solda");
        }

        /// <summary>Sıra: yalnız <c>rules.damage.topRules</c> (patlama) birimin tepesinden, ötekiler gövdeden; ölçüler tokenlardan.</summary>
        [Test]
        public void Row_AndMeasures_ComeFromTheTokens()
        {
            var t = RaidTheme.Active;
            foreach (string key in RaidRuleStyle.RuleKeys)
            {
                var B = Empty(); var u = Add(B, "bakim", 4, 4);
                var p = Box(B, View(RaidRuleStyle.EventForRuleKey(key), u), u);
                bool top = key == "varil";
                Assert.AreEqual(top ? RaidRulePlacement.Row.Top : RaidRulePlacement.Row.Body, p.Row, key);
                Assert.AreEqual(top ? Tops.robotHeight : t.Number("rules.damage.anchorHeight"), p.Lift.y, 1e-4f, key + " yükseklik");
                string leaf = top ? "rules.damage.topOffsetPx" : "rules.damage.offsetPx";
                Assert.AreEqual(new Vector2(-t.Number(leaf + "[0]"), t.Number(leaf + "[1]")), p.Offset, key + " kayma (solda terslenir)");
            }
            var d = Rule("varil").Damage;
            CollectionAssert.AreEqual(new[] { "varil" }, d.TopRules);
            Assert.AreEqual((new Vector2(72, 2), new Vector2(62, 4), new Vector2(46, -38), new Vector2(48, 36), .55f, .3f),
                (d.Offset, d.TopOffset, d.HitOffset, d.HitBelowOffset, d.AnchorHeight, d.HitHeight), "rules.damage");
        }

        /// <summary>Çakışma: yalnız kesişince, kendi yanına, etiketin kenarından gap ötesine; bitişik sıra kutusu da aşılır.</summary>
        [Test]
        public void Push_ToItsOwnSide_BeyondEveryLabel()
        {
            var box = new Rect(100, 50, 47, 32);
            Rect tag = new Rect(130, 60, 80, 32), order = new Rect(90, 60, 32, 32), away = new Rect(100, 90, 80, 32);
            Assert.AreEqual(0, RaidRulePlacement.Push(box, new Rect[0], true, 5));
            Assert.AreEqual(0, RaidRulePlacement.Push(box, new[] { away }, true, 5), "kesmiyor");
            Assert.AreEqual(210 + 5 - 100, RaidRulePlacement.Push(box, new[] { tag }, true, 5), 1e-4f, "sağa");
            Assert.AreEqual(130 - 5 - 147, RaidRulePlacement.Push(box, new[] { tag }, false, 5), 1e-4f, "sola");
            foreach (var labels in new[] { new[] { tag, order }, new[] { order, tag } })
            {
                Assert.AreEqual(90 - 5 - 147, RaidRulePlacement.Push(box, labels, false, 5), 1e-4f, "sola, sıra kutusu da");
                Assert.AreEqual(210 + 5 - 100, RaidRulePlacement.Push(box, labels, true, 5), 1e-4f, "sağa, etiket de");
            }
            Assert.AreEqual(210 - 100, RaidRulePlacement.Push(box, new[] { tag, order }, true, 0), 1e-4f, "aralık 0'da da biter");
        }

        /// <summary>Kural etiketi (Ek5-I4b): KAYNAK kolun karesinde, öteki işaretlerin etiketi kendi karesinde. Görünen etiketi keserse onun satırına,
        /// sağına; sağda ekran bitiyorsa soluna; bitişik sıra kutusunu da aşar; kesmezse kıpırdamaz.</summary>
        [Test]
        public void Tag_OnTheRulesObject_PushedIntoTheLabelsRow()
        {
            var B = Empty(); B.Ev = new Baskin.EvState { Id = "robotkol", P = new Baskin.Pt(3, 3) };
            var weld = new Baskin.HazardMark { X = 4, Y = 3, Kind = "weld" };
            Assert.AreEqual((3, 3), RaidRulePlacement.TagTile(B, View("robotkol"), weld), "KAYNAK kolun karesinde");
            Assert.AreEqual((4, 3), RaidRulePlacement.TagTile(B, View("varil"), new Baskin.HazardMark { X = 4, Y = 3, Kind = "barrel_hot" }), "VARİL kendi karesinde");

            var screen = new Rect(0, 0, 400, 400);
            Rect tag = new Rect(100, 50, 60, 32), label = new Rect(130, 60, 80, 32), order = new Rect(92, 60, 32, 32), away = new Rect(100, 90, 80, 32);
            Assert.AreEqual(Vector2.zero, RaidRulePlacement.TagPush(tag, new Rect[0], 5, screen));
            Assert.AreEqual(Vector2.zero, RaidRulePlacement.TagPush(tag, new[] { away }, 5, screen), "kesmiyor");
            foreach (var labels in new[] { new[] { label, order }, new[] { order, label } })
            {
                Assert.AreEqual(new Vector2(210 + 5 - 100, 10), RaidRulePlacement.TagPush(tag, labels, 5, screen), "etiketin satırında, sağında");
                Assert.AreEqual(new Vector2(92 - 5 - 160, 10), RaidRulePlacement.TagPush(tag, labels, 5, new Rect(0, 0, 260, 400)), "sağda yer yok: sıra kutusunun solunda");
            }
        }

        /// <summary>DÜŞER (Ek5-I4b; tasarımın A10'u [5,5 0,05 8,75], d [64, 26]): kenar karesinden 1,25 kare dışarıda; kayması okun ekrandaki
        /// yönünde, dört yönde aynı uzaklıkta. Ölçüler <c>rules.label.fall</c>'dan.</summary>
        [Test]
        public void Fall_BeyondTheArrowsEnd_InItsScreenDirection()
        {
            var f = Rule("katar").Label.Fall;
            Assert.AreEqual((1.25f, .05f, new Vector2(64, 26)), (f.Out, f.Height, f.Offset), "rules.label.fall");
            foreach (var (dx, dy, sx, sy) in new[] { (0, 1, 1, 1), (0, -1, -1, -1), (1, 0, 1, -1), (-1, 0, -1, 1) })
            {
                string what = dx + "," + dy;
                var (anchor, offset) = RaidRulePlacement.Fall(5, 7, dx, dy, f);
                Assert.AreEqual(0, (anchor - RaidBoard3D.W(5, 7) - new Vector3(dx * 1.25f, .05f, -dy * 1.25f)).magnitude, 1e-4f, what + " çapa");
                Assert.AreEqual(new Vector2(sx * 64, sy * 26), offset, what + " kayma");
                // Ekranda (y aşağı) okun ucundan da öteye: itişin iki ekseninde de ileri
                Vector2 tip = Screen(new Vector3(dx, 0, -dy), Vector2.zero), at = Screen(anchor - RaidBoard3D.W(5, 7), offset);
                Assert.Greater((at.x - tip.x) * sx, 0, what + " x"); Assert.Greater((at.y - tip.y) * sy, 0, what + " y");
            }
        }

        // ---------- Sahne ----------
        static void WithRoom(string region, Action<LiveRaidDataSource, RaidBoard3D> body)
        {
            var lang = DeskLoc.Instance.Lang;
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            RaidBoard3D board = null;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var plan = FacilityMaps.For(79);
                var room = plan.Region(region).First(r => r.Index == FacilityMaps.AttackIndex);
                var def = GameData.Region(region);
                live.OpenForValidation(RaidChain.Open(new Balance(), plan, new RaidParams
                {
                    Seed = 1000 + room.Wing, Region = region, RegionName = region, SectorId = room.SectorId, Compute = 4, RaidNumber = room.Wing, Tier = 2,
                    MissionKind = room.Mission, Traits = new List<string> { def.Trait }, Signature = def.Enemy, MapSeed = 79,
                    Rooms = plan.Wing(room.SectorId).Select(r => r.Id).ToList(), Event = FacilityMaps.EventFor(def, FacilityRules.All),
                }, new List<RoomReport>()));
                FacilityDeskKit.Calm(live.State);
                foreach (var u in live.State.Units) { u.Armor = 0; u.Hp = u.Max = 4; }
                body(live, board);
            }
            finally
            {
                if (board != null)
                {
                    board.DesignLayer?.Release();
                    var mesh = board.SteelBoard != null && board.SteelBoard.Body != null ? board.SteelBoard.Body.sharedMesh : null;
                    if (mesh != null && !AssetDatabase.Contains(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
                }
                DeskLoc.Instance.SetLanguage(lang);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Kutuları vurulan birimlerin odası: vinç, varil (dört yan), robot kol, batıya ve doğuya yatış.</summary>
        static void SetUp(Baskin.BState B, string scene)
        {
            var team = FacilityDeskKit.Standing(B);
            if (scene != "jk") { Floor(B); Plain(B, Baskin.N - 1); Park(B); }
            switch (scene)
            {
                case "jk":
                    B.Turn = 2;
                    var land = Baskin.Hazards(B).Marks.Single(m => m.Kind == "crane_land" || m.Kind == "crane_wait");
                    Put(team[0], land.X, land.Y);
                    break;
                case "me":
                    B.Ev.Fuses = new List<Baskin.Fuse> { new Baskin.Fuse { X = 3, Y = 3, Due = B.Turn } };
                    Baskin.CellAt(B, 3, 3).O = new Baskin.Obj { K = "varil", Hp = 1, Max = 1 };
                    Put(team[0], 2, 3); Put(team[1], 4, 3); Put(team[2], 3, 4); Machine(B, 3, 2);
                    team[1].Hp = 1;   // düşer: etiketi kalkar, kutusu yerinde kalır
                    break;
                case "cn":
                    B.Ev.P = new Baskin.Pt(3, 3); B.Ev.Mode = 1; B.Ev.Count = 0;
                    Baskin.CellAt(B, 3, 3).O = new Baskin.Obj { K = "kol", Hp = 1, Max = 1 };
                    Put(team[0], 4, 3);
                    break;
                case "oc batı": B.Turn = 2; Put(team[0], 0, 3); Put(team[1], 0, 2); Put(team[2], 0, 5); break;
                // Ek5-Y3 (A11): çapa robotu uzmanı çeker, yatışta uzman ona çarpar (ikisine de −1)
                case "oc çekiş":
                    B.Turn = 4; Put(team[0], 2, 3); Put(team[1], 0, 1); Put(team[2], 0, 6);
                    var anchor = Machine(B, 5, 3); anchor.Type = "capa"; anchor.Order = 1; anchor.Intent = new Baskin.Intent { Kind = "pull", Dir = 3 };
                    break;
                case "oc doğu": B.Turn = 4; Put(team[0], 4, 4); Baskin.CellAt(B, 5, 4).T = "wall"; Put(team[1], 7, 2); break;
            }
        }

        static void Follow(RaidBoard3D board) => typeof(RaidBoard3D).GetMethod("FollowUnits", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board, null);

        /// <summary>Tahminin kutusu ve makine evresinin darbesi aynı yerde, kutu açık kaldıkça birimine göre kıpırdamaz (<c>FollowUnits</c>
        /// yüksekliğini değiştirmez), şeridin renginde. Efektler Core'un kendi evresinden. Vincin darbesi "ev"den önce gelir (A1).</summary>
        [TestCase("jk", 1)]
        [TestCase("me", 4)]
        [TestCase("cn", 1)]
        [TestCase("oc batı", 3)]
        [TestCase("oc doğu", 2)]
        [TestCase("oc çekiş", 2)]
        public void Forecast_AndMachinePhase_SamePlace(string scene, int hits)
        {
            WithRoom(scene.Split(' ')[0], (live, board) =>
            {
                var B = live.State;
                SetUp(B, scene);
                if (scene != "oc çekiş") foreach (var u in B.Units.Where(Baskin.OnBoard)) u.Intent = null;
                Republish(live);
                var hazards = Baskin.Hazards(B);
                var told = board.RuleDamageBoxes.ToDictionary(b => b.unit, b => b.label.ScreenBounds);
                var tiles = told.Keys.ToDictionary(id => id, id => { var (x, y) = RaidRulePlacement.StrikeTile(hazards, B.Units.First(v => v.Id == id)); return new Baskin.Pt(x, y); });
                Assert.AreEqual(hits, told.Count, scene + ": tahminin kutuları · " + string.Join(" ", Baskin.Hazards(B).Warnings.Select(w => w.Unit + ":" + w.Damage)));
                Assert.IsTrue(Baskin.EndTurn(B));
                var open = (Dictionary<int, RaidWorldLabel>)typeof(RaidBoard3D).GetField("damageBoxes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                var seen = new Dictionary<int, int>();
                // Oyundaki gibi: darbe vurulanın etiketini açar (RaidDataSource'un odağı)
                board.SetLabelFocus(new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Machines });
                Action<Baskin.Fx, int, int> focus = (fx, at, n) => board.SetLabelFocus(board.LabelFocus.After(fx));
                board.EffectPlaying += focus;
                // Çekişin ışını (attack) düzenleme modunda çizilemez (çizim ağı yalnız oyunda kurulur); çekişin kendisi ve yatış oynar
                var routine = board.Animate(B, B.FxList.Where(f => scene != "oc çekiş" || f.K != "attack").ToList(), true);
                void Compare()
                {
                    foreach (var (unit, label) in open.Select(p => (p.Key, p.Value)).Where(p => p.Value != null && told.ContainsKey(p.Key)).ToList())
                    {
                        bool opened = !seen.TryGetValue(unit, out int known);
                        if (!opened && known != label.GetInstanceID()) continue;
                        seen[unit] = label.GetInstanceID();
                        Assert.IsTrue(label.Box.ShowsRuleDamage, scene + " #" + unit + ": şeridin renginde");
                        // Açıldığı an tahminin yerinde; sonra birimiyle gider (vinç vurduğunu iter: kutu parçasının gittiği kadar gider)
                        if (opened) Near(told[unit].min, label.ScreenBounds.min, 0.05f, scene + " #" + unit + " evrede");
                        Follow(board);
                        Vector3 from = RaidBoard3D.W(tiles[unit].X, tiles[unit].Y), to = board.UnitPiece(unit).transform.position; to.y = from.y;
                        Vector2 gone = board.Camera.WorldToScreenPoint(to) - board.Camera.WorldToScreenPoint(from);
                        // Çekişte sürücü parçanın yürüyüşünü yarıda bırakır (kare zamanı yok): kutu parçasının farkı kadar kayar
                        if (scene != "jk" && scene != "oc çekiş") Assert.AreEqual(0, gone.magnitude, 0.01f, scene + " #" + unit + ": birim yerinde");
                        Near(told[unit].min + gone, label.ScreenBounds.min, 0.05f, scene + " #" + unit + " sonra");
                    }
                }
                for (int guard = 0; routine.MoveNext(); guard++)
                {
                    Assert.Less(guard, 500, "canlandırma bitmedi");
                    Compare();
                    if (routine.Current is IEnumerator inner) for (int i = 0; i < 3 && inner.MoveNext(); i++) { }
                }
                Compare();
                board.EffectPlaying -= focus;
                CollectionAssert.AreEquivalent(told.Keys, seen.Keys, scene + ": her tahminin darbesi oynadı · " + string.Join(" ", B.FxList.Select(f => f.K + ":" + f.Obj + "#" + f.Unit)));
            });
        }

        /// <summary>Evrede yeri tahminden farklı olan birim (öngörü gerçekten ayrılırsa; sunumun sağlamlığı): başka karede çarparsa kutu aynı kuralla o karenin engelinde;
        /// yatışla kayıp vardığı kabloda vurulursa tahminin yanında ve sırasında, yeni karesinde. Efektler elle kurulur.</summary>
        [TestCase(0, 3, 0, 5, 0, RaidRulePlacement.Row.HitAbove)]
        [TestCase(4, 4, 3, 4, 1, RaidRulePlacement.Row.Body)]
        public void Blow_OnAMovedUnit_SameRuleFromItsNewTile(int x, int y, int nx, int ny, int slid, RaidRulePlacement.Row row)
        {
            WithRoom("oc", (live, board) =>
            {
                var B = live.State;
                Floor(B); Plain(B, Baskin.N - 1); Park(B);
                var team = FacilityDeskKit.Standing(B);
                B.Turn = 2; Put(team[0], x, y); Put(team[1], 6, 1); Put(team[2], 6, 2);
                if (slid == 1) Baskin.CellAt(B, nx, ny).T = "cable";
                Republish(live);
                var told = board.RuleDamageBoxes.Single(b => b.unit == team[0].Id).label.ScreenBounds;
                var place = RaidRulePlacement.Box(B, Baskin.Hazards(B), Rule("yalpa"), x, y, 1);
                Assert.AreEqual((row, slid == 1), (place.Row, place.Right), "tahmin: okun karşısı ya da engelin üstü");
                Put(team[0], nx, ny);
                var routine = board.Animate(B, new List<Baskin.Fx>
                {
                    new Baskin.Fx { K = "ev", Obj = "yalpa", X = -1, Y = -1, Dx = -1 },
                    new Baskin.Fx { K = "slide", Unit = team[0].Id, X = slid == 1 ? x : nx, Y = slid == 1 ? y : ny, Dx = -1, N = slid },
                    new Baskin.Fx { K = "dmg", Unit = team[0].Id, X = nx, Y = ny, N = 1 },
                }, true);
                var open = (Dictionary<int, RaidWorldLabel>)typeof(RaidBoard3D).GetField("damageBoxes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                for (int guard = 0; !open.ContainsKey(team[0].Id); guard++)
                {
                    Assert.Less(guard, 500, "darbe oynamadı"); Assert.IsTrue(routine.MoveNext(), "darbe oynamadı");
                    if (routine.Current is IEnumerator inner) for (int i = 0; i < 3 && inner.MoveNext(); i++) { }
                }
                var box = open[team[0].Id];
                Assert.IsTrue(box.Box.ShowsRuleDamage, "şeridin renginde");
                Vector2 gone = board.Camera.WorldToScreenPoint(RaidBoard3D.W(nx, ny)) - board.Camera.WorldToScreenPoint(RaidBoard3D.W(x, y));
                Near(told.min + gone, box.ScreenBounds.min, 0.05f, "yeni karesinde aynı yer");
            });
        }

        /// <summary>KAYNAK (Ek5-I4b; A12): kolun üstünde durur, imleç kolun ya da vuracağı karedeyken aynı yerde açılır, başka karede açılmaz; kol
        /// dört yöne bakarken ve vurulan uzman ya da makineyken hasar kutusunu ve görünen künyeleri kesmez.</summary>
        [Test]
        public void WeldTag_OnTheArm_OpensOnBothTiles_ClearOfTheBox([Values(0, 1, 2, 3)] int mode, [Values('p', 'e')] char who)
        {
            WithRoom("cn", (live, board) =>
            {
                var B = live.State;
                SetUp(B, "cn");
                B.Ev.Mode = mode;
                var weld = Baskin.Hazards(B).Marks.Single(m => m.Kind == "weld");
                Assert.AreNotEqual((3, 3), (weld.X, weld.Y), "kurulum: kolun önündeki kare");
                var team = FacilityDeskKit.Standing(B);
                Put(team[0], 7, 7);
                var struck = who == 'p' ? team[0] : Machine(B, weld.X, weld.Y);
                Put(struck, weld.X, weld.Y);
                if (who == 'e') { struck.Order = 1; struck.Intent = new Baskin.Intent { Kind = "melee", Dir = 0, Range = 1 }; }
                Republish(live);
                var box = board.RuleDamageBoxes.Single(b => b.unit == struck.Id).label;
                List<RaidWorldLabel> Tags((int, int)? over)
                {
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = over });
                    return board.VisibleLabels.Where(l => l.name == "Hazard tag").Select(l => l.label).ToList();
                }
                Assert.IsEmpty(Tags(null), "boş odak");
                Assert.IsEmpty(Tags((6, 6)), "başka kare");
                var places = new List<Rect>();
                foreach (var over in new[] { (3, 3), (weld.X, weld.Y) })
                {
                    string what = "kol " + mode + " " + who + " imleç " + over;
                    var tag = Tags(over).Single();
                    Assert.AreEqual(Loc.T("KAYNAK"), tag.Box.CaptionText, what);
                    Assert.AreEqual((RaidBoard3D.W(3, 3).x, RaidBoard3D.W(3, 3).z), (tag.Anchor.x, tag.Anchor.z), what + ": kolun karesinde");
                    Assert.IsFalse(tag.ScreenBounds.Overlaps(box.ScreenBounds), what + ": hasar kutusu " + tag.ScreenBounds + " " + box.ScreenBounds);
                    foreach (var l in board.VisibleLabels.Where(l => l.unit != 0)) Assert.IsFalse(tag.ScreenBounds.Overlaps(l.label.ScreenBounds), what + ": " + l.name);
                    places.Add(tag.ScreenBounds);
                }
                Debug.Log("[Ek5-I4b] kol " + mode + " " + who + " kayma " + (places[1].min - places[0].min));
            });
        }

        /// <summary>Vincin iniş yerindeki birim (Ek5-I4b; A1): VİNÇ etiketi birimin künyesini kesmez, aynı satırda sağında (aralık 5 px); odak
        /// yenilenince kaymaz, birim çekilince çapasındaki yerine döner.</summary>
        [Test]
        public void Tag_OnAUnitsTile_StandsBesideItsLabel()
        {
            WithRoom("jk", (live, board) =>
            {
                var B = live.State;
                SetUp(B, "jk");
                Republish(live);
                var unit = FacilityDeskKit.Standing(B)[0];
                var over = new RaidLabelFocus { HoverTile = (unit.X, unit.Y) };
                board.SetLabelFocus(over);
                RaidWorldLabel Tag() => board.VisibleLabels.Single(l => l.name == "Hazard tag").label;
                var tag = Tag(); float px = tag.Box.GetComponentInParent<Canvas>().scaleFactor;
                var own = board.VisibleLabels.Where(l => l.unit == unit.Id).Select(l => l.label.ScreenBounds).ToList();
                Assert.Greater(own.Count, 0, "künye açık");
                Rect at = tag.ScreenBounds;
                Assert.AreEqual(5 * px, at.xMin - own.Max(l => l.xMax), 0.05f, "sağında, aralık"); Assert.AreEqual(own[0].center.y, at.center.y, 0.05f, "aynı satırda");
                board.SetLabelFocus(default); board.SetLabelFocus(over);
                Near(at.min, Tag().ScreenBounds.min, 0.01f, "yeniden");
                var home = (unit.X, unit.Y); Put(unit, 7, 7); Republish(live); board.SetLabelFocus(new RaidLabelFocus { HoverTile = home });
                var lift = Rule("vinc").Label.Offset;
                Assert.AreEqual(new Vector2(lift.x, -lift.y), Tag().Box.ScreenOffset, "künye yok: çapasında");
            });
        }

        /// <summary>Dört yanından vurulan varilin gövdesi hiçbir kutunun altında kalmaz, kutu biriminin etiketini kesmez: ekibin etiketi darbeyle
        /// açılır, yeri baştan ayrılı (üstüne gelince kıpırdamaz); makinenin etiketi yalnız üstüne gelince açılır, kutu o zaman aynı sırada kendi
        /// yanına itilir (sıra kutusunun da ötesine), odak gidince yerine döner. Aralık 5 px (<c>labels.ek5.order.labelGapPx</c>).
        /// <paramref name="east"/>: varilin doğusunda uzman var (kuzeydeki makinenin kutusu solda, V438) ya da yok (sağda, A4).</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Boxes_ClearOfTheBarrelAndOfTheUnitsLabel(bool east)
        {
            WithRoom("me", (live, board) =>
            {
                var B = live.State;
                SetUp(B, "me");
                if (!east) { var t = FacilityDeskKit.Standing(B); Put(t[1], 7, 7); }
                var north = Baskin.UnitAt(B, 3, 2);
                north.Order = 1; north.Intent = new Baskin.Intent { Kind = "melee", Dir = 3, Range = 1 };
                Republish(live);
                board.SetLabelFocus(default);
                var barrel = board.ObjectPiece(3, 3);
                var points = barrel.GetComponentsInChildren<MeshFilter>(false).Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() is { enabled: true })
                    .SelectMany(f => f.sharedMesh.vertices.Select(v => (Vector2)board.Camera.WorldToScreenPoint(f.transform.TransformPoint(v)))).ToList();
                var body = Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
                var places = board.RuleDamageBoxes.ToDictionary(b => b.unit, b => (b.label, rect: b.label.ScreenBounds));
                Assert.AreEqual(east ? 4 : 3, places.Count);
                float px = places.Values.First().label.Box.GetComponentInParent<Canvas>().scaleFactor;
                int pushed = 0;
                foreach (var (unit, p) in places)
                {
                    var u = B.Units.First(v => v.Id == unit);
                    string what = u.Type + " " + u.X + "," + u.Y;
                    Assert.IsFalse(p.rect.Overlaps(body), what + ": varilin gövdesi " + body + " kutu " + p.rect);
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = (u.X, u.Y) });
                    var labels = board.VisibleLabels.Where(l => l.unit == unit).Select(l => l.label.ScreenBounds).ToList();
                    Assert.Greater(labels.Count, 0, what + " etiketi açık");
                    var now = p.label.ScreenBounds;
                    Assert.IsFalse(labels.Any(l => l.Overlaps(now)), what + ": etiketini kesmez");
                    Assert.AreEqual(p.rect.y, now.y, 0.01f, what + ": aynı sırada");
                    // Batıdaki (varil sağ üstünde, V435) ve kuzeydeki (sağ satır komşusu vurulan uzman, V438) solda
                    bool right = u.X != 2 && !(east && u.Y == 2);
                    Assert.AreEqual(5 * px, right ? now.xMin - labels.Max(l => l.xMax) : labels.Min(l => l.xMin) - now.xMax, 0.05f, what + ": aralık, kendi yanında");
                    if (u.Side == 'p') Assert.AreEqual(p.rect.x, now.x, 0.01f, what + ": ekibin etiketinin yeri ayrılı, kutu kıpırdamaz");
                    else { Assert.IsTrue(right ? now.x > p.rect.x : now.x < p.rect.x, what + ": itildi"); pushed++; }
                    board.SetLabelFocus(default);
                    Assert.AreEqual(p.rect.x, p.label.ScreenBounds.x, 0.01f, what + ": odak gidince yerinde");
                }
                Assert.AreEqual(1, pushed, "yalnız makinenin kutusu itilir");
                board.SetLabelFocus(new RaidLabelFocus { HoverTile = (3, 2) });
                Assert.AreEqual(2, board.VisibleLabels.Count(l => l.unit == north.Id), "etiketi ve sıra kutusu açık");
            });
        }

        /// <summary>Aynı varilin vurduğu, ekranda aynı satırda yan yana iki birim (kuzeydeki ve doğudaki): hiçbir kutu hiçbir görünen etiketin
        /// (sıra kutusu dahil) altında kalmaz. Seçim, imleç ve Alt'ın bütün birleşimlerinde ve iki etiketi birlikte açan darbede. who: kuzey,
        /// doğu, (varsa) güney; p ekip, e makine, z plakalı ekip (Ek5-I4b: plakası darbeyi karşılar, kutusu yok, etiketi darbeyle yine açılır).
        /// Güneydeki varilin sağında: kutuları sağ yana çeker.</summary>
        [TestCase("pp")]
        [TestCase("pe")]
        [TestCase("ep")]
        [TestCase("ee")]
        [TestCase("pzp")]
        [TestCase("ezp")]
        public void SameBarrel_NeighboursInOneScreenRow_NoBoxUnderALabel(string who)
        {
            WithRoom("me", (live, board) =>
            {
                var B = live.State;
                SetUp(B, "me");
                var team = FacilityDeskKit.Standing(B);
                Park(B);
                var machines = B.Units.Where(u => u.Side == 'e').Take(2).ToList();
                foreach (var m in machines) m.Dead = true;
                var pair = who.Select((c, i) => c != 'e' ? team[i] : machines[i]).ToArray();
                Put(pair[0], 3, 2); Put(pair[1], 4, 3); if (pair.Length > 2) Put(pair[2], 3, 4);
                foreach (var u in pair)
                {
                    u.Hp = u.Max = 4; u.Dead = u.Out = u.Cab = u.Frozen = false; u.Armor = who[Array.IndexOf(pair, u)] == 'z' ? 1 : 0;
                    if (u.Side == 'e') { u.Type = "bakim"; u.Order = u.X; u.Intent = new Baskin.Intent { Kind = "melee", Dir = u.X == 3 ? 3 : 0, Range = 1 }; }
                }
                Republish(live);
                CollectionAssert.AreEquivalent(pair.Select(u => u.Id), Baskin.Hazards(B).Warnings.Select(w => w.Unit), "hepsi uyarılı");
                CollectionAssert.AreEquivalent(pair.Where((u, i) => who[i] != 'z').Select(u => u.Id), board.RuleDamageBoxes.Select(b => b.unit), "tahminin kutuları (plakalının kutusu yok)");
                float px = board.RuleDamageBoxes.First().label.Box.GetComponentInParent<Canvas>().scaleFactor;
                var cuts = new List<string>(); int seen = 0;
                void Check(string state, RaidLabelFocus focus)
                {
                    board.SetLabelFocus(focus);
                    foreach (var (unit, box) in board.RuleDamageBoxes)
                        foreach (var l in board.VisibleLabels.Where(l => l.unit != 0))
                        {
                            seen++;
                            Rect a = box.ScreenBounds, b = l.label.ScreenBounds;
                            // Kutular yan yana değebilir: çeyrek pikselin altı görünmez (sıra kutusu etiketle birlikte ortalı, komşu kutuya dayanır)
                            float w = (Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) / px, h = (Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin)) / px;
                            if (w > .25f && h > .25f) cuts.Add(state + ": #" + unit + "'in kutusu, #" + l.unit + " " + l.name + " " +
                                w.ToString("0.00") + " × " + h.ToString("0.00") + " px");
                        }
                }
                foreach (int selected in pair.Where(u => u.Side == 'p').Select(u => u.Id).Prepend(0))
                    foreach (var over in pair.Prepend(null))
                        foreach (bool alt in new[] { false, true })
                            Check("seçili #" + selected + " imleç " + (over == null ? "yok" : over.X + "," + over.Y) + (alt ? " Alt" : ""),
                                new RaidLabelFocus { SelectedUnit = selected, HoverTile = over == null ? ((int, int)?)null : (over.X, over.Y), ShowAllOrders = alt });
                foreach (var over in pair.Prepend(null))
                    Check("evre, imleç " + (over == null ? "yok" : over.X + "," + over.Y), new RaidLabelFocus
                    {
                        Phase = RaidLabelFocus.Stage.Machines, RecentHits = pair.Select(u => u.Id).ToArray(), HoverTile = over == null ? ((int, int)?)null : (over.X, over.Y),
                    });
                Assert.Greater(seen, 0, "etiket açıldı");
                Assert.IsEmpty(cuts, who + " · " + string.Join("\n", cuts));
            });
        }
    }
}
