using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · K4 (3.24 + S73) kartlı panonun saf geometrisi ve görünüm bileşenleri (sahne açılmaz): büyüyen iç alan (1430 × 820),
    /// KARAKTER GELİŞTİRME yuvaları, iş emrinin dört girdi yuvası, 84 × 128 kişi kartının eşya şeritleri, beş kit yığını, temanın
    /// <c>restore:false</c> kaldırma işareti; <see cref="WorkOrderView"/> fiş yuvaları ve vurgu, <see cref="DevelopmentSlotView"/> sayacı.
    /// </summary>
    public sealed class Rev6K4BoardTests
    {
        readonly List<Object> made = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        static Rect Inner => new Rect(0, 0, BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm);

        /// <summary>Görünümlerin okuduğu tema rengi (BoardViewUtil.Col gibi: SiginakTheme, sonra SadeTheme, yoksa yedek).</summary>
        static Color Col(string key, Color fallback)
        {
            if (SiginakTheme.Active != null && SiginakTheme.Active.TryGet(key, out var c)) return c;
            if (SadeTheme.Active != null && SadeTheme.Active.TryGet(key, out var s)) return s;
            return fallback;
        }

        static bool Inside(Rect outer, Rect inner, float tol = 0.01f) =>
            inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;

        // ================================================================ yerleşim

        /// <summary>
        /// Ek 4 · E3 11a (k4.md §4.0–§4.5; cevap Q1 C, Q11): üst sıra tasarımın yerinde. Uzman ve üretim cepleri (bant + panel), BOŞTA ve
        /// GÖZETİM, başlık şeridinin dört dikdörtgeni iç alanda (1360 × 870) ve birbirleriyle kesişmez; kart merkezleri tasarımın; kart cebinde;
        /// yüzü açık deste BOŞTA panelinde, GÖZETİM açık da kapalı da aynı yerde; başlık şeridi ceplerin üstünde.
        /// </summary>
        [Test]
        public void Layout_TopRow_K4Design()
        {
            Assert.AreEqual(1360f, BoardLayout.InnerWidthMm, "E3 11.1: iç alan genişliği");
            Assert.AreEqual(870f, BoardLayout.InnerHeightMm, "E3 11.1: iç alan yüksekliği");
            Assert.AreEqual(-0.545f, BoardLayout.InnerLeft, 1e-6f);
            Assert.AreEqual(1.609f, BoardLayout.InnerTop, 1e-6f);
            var named = new List<(string name, Rect rect)>
            {
                ("MASAYA DÖN", BoardLayout.Back), ("başlık", BoardLayout.Title), ("sürüm şeridi", BoardLayout.Slate), ("PLAN AÇIK", BoardLayout.Flap),
                ("BOŞTA", BoardLayout.Bosta), ("GÖZETİM", BoardLayout.Pocket("watch")),
            };
            foreach (var job in new[] { "tek", "emp", "ana", "craft", "cook" }) named.Add(("cep " + job, BoardLayout.Pocket(job)));
            foreach (var (name, rect) in named) Assert.IsTrue(Inside(Inner, rect), name + " iç alanda: " + rect);
            for (int i = 0; i < named.Count; i++)
                for (int j = i + 1; j < named.Count; j++)
                    Assert.IsFalse(named[i].rect.Overlaps(named[j].rect), named[i].name + " ile " + named[j].name + " kesişmez");
            // Ek 5 · F2 (PROMPT §2.2): cepler 214 × 194 ve 214 × 128 px; bantlar ceplerin üst kenarında, ayrı kâğıt
            Assert.AreEqual(new Rect(26.5f, 114.4f, 189, 171.3f), BoardLayout.Pocket("tek"));
            Assert.AreEqual(new Rect(224.3f, 114.4f, 189, 171.3f), BoardLayout.Pocket("emp"));
            Assert.AreEqual(new Rect(422.1f, 114.4f, 189, 171.3f), BoardLayout.Pocket("ana"));
            Assert.AreEqual(new Rect(26.5f, 342.3f, 189, 113), BoardLayout.Pocket("craft"));
            Assert.AreEqual(new Rect(224.3f, 342.3f, 189, 113), BoardLayout.Pocket("cook"));
            Assert.AreEqual(new Rect(625.2f, 114.4f, 189, 171.3f), BoardLayout.Bosta);
            Assert.AreEqual(new Rect(823.1f, 114.4f, 189, 171.3f), BoardLayout.Pocket("watch"));
            // Ek 5 · F3: kişi fişleri (176,6 × 102,4 mm) ceplerinin içinde, tasarımın yerinde
            var centres = new (string job, Vector2 c)[] { ("tek", new Vector2(121, 174.5f)), ("emp", new Vector2(318.8f, 174.5f)), ("ana", new Vector2(516.6f, 174.5f)),
                ("craft", new Vector2(121, 398.8f)), ("cook", new Vector2(318.8f, 398.8f)), ("watch", new Vector2(917.6f, 174.5f)) };
            foreach (var (job, c) in centres)
            {
                Assert.AreEqual(c, BoardLayout.CardCentre(job), job + " kart merkezi");
                var card = new Rect(c - BoardLayout.PersonSizeMm / 2, BoardLayout.PersonSizeMm);
                var pocket = BoardLayout.Pocket(job);
                Assert.IsTrue(Inside(pocket, card), job + ": kart cebinde " + card);
            }
            // Kapalı deste (Ek 5 · F5) BOŞTA cebinde; GÖZETİM kapalıyken de aynı yer; açık elin sol sütunu TEKNİSYEN'in üstünde
            Assert.AreEqual(new Vector2(718, 172.7f), BoardLayout.Deck(true), "PROMPT §2.2: 903 / 168, 200 × 116 px");
            Assert.AreEqual(BoardLayout.Deck(true), BoardLayout.Deck(false));
            Assert.AreEqual(121f, BoardLayout.HandLeftX);
            var deckCard = new Rect(BoardLayout.Deck(true) - BoardLayout.PersonSizeMm / 2, BoardLayout.PersonSizeMm);
            Assert.IsTrue(Inside(BoardLayout.Bosta, deckCard), "deste kartı BOŞTA'da: " + deckCard);
            float headerBottom = new[] { BoardLayout.Back, BoardLayout.Title, BoardLayout.Slate, BoardLayout.Flap }.Max(r => r.yMax);
            Assert.Less(headerBottom, BoardLayout.Pocket("tek").yMin, "başlık şeridi ceplerin üstünde");
            Assert.AreEqual(new Rect(26, 25, 178, 50), BoardLayout.Back);
            Assert.AreEqual(new Rect(1107, 28, 223, 45), BoardLayout.Flap);
        }

        /// <summary>
        /// Rev6 A3 · K4: gelişim yuvaları ve öbür bölmeler iç alanda, kesişmesiz. Ek 4 · E3 11b (11.7–11.10): İŞ EMRİ, KİŞİ DOSYASI, DEPO ve KARAKTER
        /// GELİŞTİRME tasarımın yerinde. Ek5-F9: bant 966 × 30 px, iki kâğıt 475 × 196 px; CAN +1 kâğıdı KAYIPLAR'ın eski yerine uzanır.
        /// Üst sıranın savları Layout_TopRow_K4Design'da.
        /// </summary>
        [Test]
        public void Layout_DevelopPockets_InsideBoard_NoOverlap()
        {
            Assert.AreEqual(1360f, BoardLayout.InnerWidthMm, "E3 11.1: iç alan genişliği");
            Assert.AreEqual(870f, BoardLayout.InnerHeightMm, "E3 11.1: iç alan yüksekliği");
            Assert.AreEqual(8, BoardLayout.Slots.Length, "altı görev cebi + iki gelişim yuvası");
            CollectionAssert.AreEqual(new[] { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp }, BoardLayout.Jobs.Skip(6).ToArray(), "gelişim yuvaları sonda");
            CollectionAssert.DoesNotContain(BoardLayout.Jobs, "train", "EĞİTİM cebi kalktı");

            var named = new List<(string name, Rect rect)>();
            foreach (var job in BoardLayout.Jobs) named.Add(("cep " + job, BoardLayout.Pocket(job)));
            named.Add(("BOŞTA", BoardLayout.Bosta));
            named.Add(("İŞ EMRİ", BoardLayout.Order));
            named.Add(("KİŞİ DOSYASI", BoardLayout.Folder));
            named.Add(("DEPO", BoardLayout.Depot));
            named.Add(("gelişim bandı", BoardLayout.DevelopBand));
            named.Add(("PLAN AÇIK", BoardLayout.Flap));
            // Ek 4 · E3 11b: tasarımın yerleri (k4.md §4.0)
            Assert.AreEqual(new Rect(1029.7f, 96.7f, 309.1f, 358.5f), BoardLayout.Folder, "KİŞİ DOSYASI (Ek 5 · F7: 1356, 140, 350 × 406 px)");
            Assert.AreEqual(new Rect(425.7f, 319.3f, 589.9f, 136), BoardLayout.Order, "İŞ EMRİ (Ek 5 · F6: form kâğıdı 672, 392, 668 × 154 px)");
            NearPx(new Rect(430, 752, 966, 30), BoardLayout.DevelopBand, "gelişim bandı (Ek5-F9)");
            foreach (var (name, rect) in named)
            {
                Assert.Greater(rect.width, 0f, name);
                Assert.IsTrue(Inside(Inner, rect), name + " iç alanda: " + rect);
            }
            for (int i = 0; i < named.Count; i++)
                for (int j = i + 1; j < named.Count; j++)
                {
                    // PLAN AÇIK başlık şeridinde, dosyanın üstünde (dosya y 44'ten başlar)
                    Assert.IsFalse(named[i].rect.Overlaps(named[j].rect), named[i].name + " ile " + named[j].name + " kesişmez: " + named[i].rect + " / " + named[j].rect);
                }
            foreach (var job in new[] { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp })
            {
                Assert.GreaterOrEqual(BoardLayout.Pocket(job).yMin, BoardLayout.Depot.yMax, job + " DEPO'nun altında");
                Assert.GreaterOrEqual(BoardLayout.Pocket(job).yMin, BoardLayout.DevelopBand.yMax, job + " bandın altında");
                Assert.IsTrue(BoardLayout.IsDevelopJob(job));
                Assert.IsTrue(BoardLayout.PocketOpen(job, false), job + " her zaman açık");
                // Fiş (200 × 116 px) kâğıdın solundaki yuvayı tam kaplar
                var card = new Rect(BoardLayout.CardCentre(job) - BoardLayout.PersonSizeMm / 2, BoardLayout.PersonSizeMm);
                Assert.IsTrue(Inside(BoardLayout.Pocket(job), card), job + ": fiş kâğıtta " + card);
                float x = job == PlanningBoardData.DevelopMove ? 430 : 921;
                NearPx(new Rect(x, 792, 475, 196), BoardLayout.Pocket(job), job + " kâğıdı");
                NearPx(new Rect(x + 18, 854, 200, 116), card, job + " fişi");
            }
            Assert.AreEqual(503f, BoardLayout.Depot.yMin, 0.01f, "Ek5-F8: DEPO bantların üstünden (px y 600)");
            Assert.AreEqual(627f, BoardLayout.Depot.yMax, 0.01f, "DEPO rafın dirseklerine dek (px y 740); gelişim bandı DEPO sayılmaz");
            Assert.IsTrue(Inside(BoardLayout.Depot, BoardLayout.MaterialBand) && Inside(BoardLayout.Depot, BoardLayout.KitBand), "DEPO bantları DEPO'da");
            Assert.IsFalse(BoardLayout.MaterialBand.Overlaps(BoardLayout.KitBand), "iki DEPO bandı kesişmez");

            // Ek 4 · E3 11c (k4.md §4.11): HURDA cephane kutusu panonun önünde, K4 izdüşümü çerçeveden sağa ve aşağı taşar (tasarım: kutu
            // 1460–1772 × 745–1038 px, çerçevenin dış kenarı 1746 × 1061 px)
            var hurda = BoardLayout.Hurda;
            Assert.AreEqual(new Rect(1122, 631, 276, 259), hurda, "HURDA'nın K4 izdüşümü (dirsek dahil; k4.md §4.11)");
            Assert.Greater(hurda.xMax, BoardLayout.InnerWidthMm, "HURDA iç alanın sağından taşar (tasarım)");
            Assert.GreaterOrEqual(hurda.yMin, BoardLayout.Depot.yMax, "HURDA DEPO'nun altında");
            Assert.GreaterOrEqual(hurda.xMin, BoardLayout.Pocket(PlanningBoardData.DevelopHp).xMax, "HURDA CAN +1 kâğıdının sağında");
            foreach (var (other, o) in named) Assert.IsFalse(hurda.Overlaps(o), "HURDA ile " + other + " kesişmez: " + hurda + " / " + o);
        }

        /// <summary>
        /// Ek5-F8 (kaynak/three/k4v8.js): hammadde kartları (434 + 120 i, 638, 112 × 76) px, kit kartları (938 + 150 i, 638, 140 × 76) px, üçe kadar
        /// tür. Daha çok türde (en çok on iki: beş kit, yedi ekipman) kartlar aynı alanda ızgara: örtüşmez, KİTLER bandının eninde ve rafın (716)
        /// üstünde kalır. Kit_0..4 çapaları beş kitin hepsi doluyken.
        /// </summary>
        [Test]
        public void DepotStacks_DesignRow_ThenGridWithoutOverlap()
        {
            Rect Px(Rect mm) => new Rect(BoardLayout.MmToPx(mm.min), mm.size * BoardLayout.PxPerMm);
            void Near(Rect want, Rect got, string what)
            {
                foreach (var (a, b) in new[] { (want.x, got.x), (want.y, got.y), (want.width, got.width), (want.height, got.height) })
                    Assert.AreEqual(a, b, 0.5f, what + ": " + want + " / " + got);
            }
            var materials = new List<Rect>();
            for (int i = 0; i < 4; i++)
            {
                var m = new Rect(BoardLayout.Material(i) - BoardLayout.MaterialSizeMm / 2, BoardLayout.MaterialSizeMm);
                Near(new Rect(434 + 120 * i, 638, 112, 76), Px(m), "hammadde " + i);
                materials.Add(m);
            }
            int rowMax = 3, most = BoardLayout.KitKinds.Length + BoardLayout.GearKinds.Length;
            for (int n = 1; n <= most; n++)
            {
                Assert.AreEqual(n <= rowMax, BoardLayout.DepotRows(n) == 1, n + " tür: tasarımın sırası");
                var cards = new List<Rect>();
                for (int c = 0; c < n; c++)
                {
                    var r = BoardLayout.DepotStack(c, n);
                    string what = n + " türün " + c + ". kartı";
                    if (n <= rowMax) Near(new Rect(938 + 150 * c, 638, 140, 76), Px(r), what);
                    Assert.GreaterOrEqual(r.yMin, BoardLayout.KitBand.yMax, what + " bandın altında");
                    Assert.LessOrEqual(Px(r).yMax, 716f, what + " rafın üstünde");
                    Assert.GreaterOrEqual(r.xMin, BoardLayout.KitBand.xMin, what + " bandın solunu aşmaz");
                    Assert.LessOrEqual(r.xMax, BoardLayout.KitBand.xMax, what + " bandın sağını aşmaz");
                    Assert.IsTrue(BoardLayout.Depot.Contains(r.min) && BoardLayout.Depot.Contains(r.max), what + " DEPO'nun bırakma alanında");
                    Assert.IsFalse(r.Overlaps(BoardLayout.Hurda), what + " HURDA'ya taşmaz");
                    foreach (var o in cards.Concat(materials)) Assert.IsFalse(r.Overlaps(o), what + " başka kartla örtüşmez: " + r + " / " + o);
                    Assert.AreEqual(r.center, BoardLayout.DepotStackCard(c, n, 0), "üst kart yığının yerinde");
                    cards.Add(r);
                }
            }
            for (int i = 0; i < BoardLayout.KitKinds.Length; i++)
                Assert.AreEqual(BoardLayout.DepotStack(i, BoardLayout.KitKinds.Length).center, BoardLayout.Kit(i), "Kit_" + i + " beş yığın doluyken");
        }

        /// <summary>
        /// Ek5-F6 (kaynak/three/k4v8.js): form (672, 392, 668 × 154) px; yuvalar (696 + 114 i, 458, 104 × 70), dört girdide 78 px; ok; tarif kartı
        /// (1096, 458, 220 × 70). Yuvalar, kart ve damga kesişmez; fiş yuvasını tam örter, hammadde hedefi iş emridir.
        /// </summary>
        [Test]
        public void Layout_OrderSlots_FourInsideInputsAndSheet()
        {
            Assert.AreEqual(4, BoardLayout.OrderSlotCount);
            NearPx(new Rect(672, 392, 668, 154), BoardLayout.Sheet, "form");
            Assert.IsTrue(Inside(BoardLayout.Order, BoardLayout.Sheet), "kâğıt iş emrinde");
            var card = new Rect(BoardLayout.Recipe - BoardLayout.RecipeStripSizeMm / 2, BoardLayout.RecipeStripSizeMm);
            NearPx(new Rect(1096, 458, 220, 70), card, "tarif kartı");
            NearPx(new Rect(1244 - 62, 421 - 17, 124, 34), BoardLayout.OrderMissing, "damga");
            Assert.IsFalse(BoardLayout.OrderMissing.Overlaps(card), "damga kartın üstünde");
            Assert.AreEqual(1.0f, (BoardLayout.FaceZ - BoardLayout.CardZ(BoardLayout.ChipLevel)) * 1000, 1e-3f, "yuva kâğıdı formun üstünde 1,0 mm");
            Assert.AreEqual(BoardLayout.ChipLevel, BoardLayout.RecipeLevel);
            for (int used = 1; used <= BoardLayout.OrderSlotCount; used++)
                for (int i = 0; i < used; i++)
                {
                    var slot = BoardLayout.OrderSlot(i, used);
                    Assert.IsTrue(Inside(BoardLayout.Inputs, slot), used + "/" + i + ": yuva girdi alanında " + slot);
                    Assert.IsTrue(Inside(BoardLayout.Sheet, slot), used + "/" + i + ": yuva kâğıtta");
                    Assert.IsFalse(slot.Overlaps(card), used + "/" + i + ": yuva tarif kartıyla kesişmez");
                    if (i > 0) Assert.GreaterOrEqual(slot.xMin - BoardLayout.OrderSlot(i - 1, used).xMax, 5f, "yuvaların arası");
                    Assert.AreEqual(slot.center, BoardLayout.ChipSeat(i, used), "fiş yuvanın ortasına oturur");
                    Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(slot.center, BoardCardKind.Material), "yuva hammadde bırakma hedefinde");
                }
            for (int i = 0; i < 3; i++) NearPx(new Rect(696 + 114 * i, 458, 104, 70), BoardLayout.OrderSlot(i, 3), "yuva " + i);
            Assert.AreEqual(78f, BoardLayout.OrderSlot(0, 4).width * BoardLayout.PxPerMm, 0.1f, "dört girdide 78 px (Ek5-V33)");
            Assert.AreEqual(BoardLayout.OrderSlot(2, 3).xMax, BoardLayout.OrderSlot(3, 4).xMax, 0.1f, "dördüncü yuva üçüncünün sağ kenarında biter");
            Assert.AreEqual(BoardLayout.OrderSlot(0, 3).size, BoardLayout.ChipSizeMm, "fiş yuva kadar");
            Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(BoardLayout.Sheet.min + Vector2.one * 5, BoardCardKind.Recipe), "tarif formun her yerine bırakılır");
            Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(BoardLayout.Sheet.max - Vector2.one * 5, BoardCardKind.Recipe));
        }

        static void NearPx(Rect px, Rect mm, string what)
        {
            var got = new Rect(BoardLayout.MmToPx(mm.min), mm.size * BoardLayout.PxPerMm);
            Assert.Less(Mathf.Max(Vector2.Distance(px.min, got.min), Vector2.Distance(px.max, got.max)), 0.2f, what + ": " + got);
        }

        static KitRow[] Stack(string job, int rows, int wraps = 0)
        {
            var into = new KitRow[KitPaperLayout.MaxRows];
            KitPaperLayout.Stack(job, rows, wraps, into);
            return into.Take(rows).ToArray();
        }

        /// <summary>Kâğıdın fişin üst kenarından üstü ve altı (px).</summary>
        static Vector2 Span(KitRow r) => new Vector2(58 + r.CentrePx - r.HeightPx / 2, 58 + r.CentrePx + r.HeightPx / 2);

        /// <summary>
        /// Ek 5 · F4 (PROMPT §2.2, Ek5-S3): uzman cebinde kit ve zırh kâğıdı y 292 ve 321'de (px; fişten 122 ve 151), 200 × 26; token
        /// <c>board.layoutMm.itemColumn</c> aynı yeri mm'de söyler (y 231,0 ve 256,6; adım 25,6). Yardımcı doluyken üç kâğıt 22 px, y 290 / 313 /
        /// 336. Satır uzman cebinde yuvaya göre sabit, başka yerde sıkışık. Üçünün derinliği aynı.
        /// </summary>
        [Test]
        public void ItemOffset_KitPapersUnderTheSlip_Y231_Step25_6()
        {
            Assert.AreEqual(new Vector2(176.6f, 102.4f), BoardLayout.PersonSizeMm);
            Assert.AreEqual(new Vector2(176.6f, 23f), BoardLayout.ItemChipSizeMm);
            foreach (var job in new[] { "tek", "emp", "ana" })
            {
                var c = BoardLayout.CardCentre(job);
                Assert.AreEqual(new[] { 231f, 256.6f }, new[] { 0, 1 }.Select(n => Mathf.Round((c + BoardLayout.ItemOffsetMm(n)).y * 10 - BoardLayout.ItemChipSizeMm.y * 5) / 10).ToArray(), job + ": kâğıtların üst kenarı mm");
                float top = BoardLayout.MmToPx(c).y - 58;
                foreach (var (rows, tops, h) in new[] { (2, new[] { 292f, 321f }, 26f), (3, new[] { 290f, 313f, 336f }, 22f) })
                {
                    var stack = Stack(job, rows);
                    for (int i = 0; i < rows; i++)
                    {
                        Assert.AreEqual(tops[i], top + Span(stack[i]).x, 0.15f, job + ": " + rows + " satırda " + i + ". kâğıdın üstü px");
                        Assert.AreEqual(h, stack[i].HeightPx, 1e-3f);
                        Assert.AreEqual(0f, stack[i].FrontMm, 1e-5f, "aralıklı kâğıtlar aynı derinlikte");
                    }
                    Assert.Less(top + Span(stack[rows - 1]).y, 360f, job + ": BASKIN KADROSU bandının üstünde");
                }
                Assert.AreEqual(2, KitPaperLayout.RowCount(job, 0, false), job + ": eşyasız cepte de iki yuva");
                Assert.AreEqual(3, KitPaperLayout.RowCount(job, 1, true), job + ": yalnız yardımcı: üç satır");
                Assert.AreEqual(0, BoardLayout.ItemRow(job, ItemSlotKind.Kit, 2), job + ": kit 0. satır");
                Assert.AreEqual(1, BoardLayout.ItemRow(job, ItemSlotKind.Armor, 0), job + ": zırh 1. satır (kit yokken de)");
                Assert.AreEqual(2, BoardLayout.ItemRow(job, ItemSlotKind.Aid, 0), job + ": yardımcı 2. satır");
            }
            foreach (var job in new[] { "craft", "cook" }) Assert.AreEqual(0, BoardLayout.ItemRow(job, ItemSlotKind.Aid, 0), job + ": sıkıştırılmış (yardımcı tek başına 0. satır)");
            Assert.AreEqual(1, BoardLayout.ItemRow(null, ItemSlotKind.Aid, 1), "destede sıkıştırılmış sıra");
            Assert.AreEqual(2, BoardLayout.ItemRow("rest", ItemSlotKind.Kit, 5), "sıra 2'de kırpılır");
            Assert.AreEqual(new Vector2(176.6f, 102.4f), BoardDragController.CardSizeMm(BoardCardKind.Person), "sürükleme kişi kartı boyunu BoardLayout'tan alır");
            Assert.AreEqual(new Vector2(123.6f, 67.1f), BoardDragController.CardSizeMm(BoardCardKind.Item), "depodaki eşya kartı (Ek5-F8: 140 × 76 px)");
        }

        /// <summary>
        /// Ek5-S127 (a): uzman cebi dışında kâğıtlar yerin sınırında sıkışır. ÜRETİM ve MUTFAK'ta son kâğıt HAMMADDE bandının (600 px) üstünde biter;
        /// GÖZETİM'de F5'in üç kutusunun altında başlar, İŞ EMRİ formunun üstünde biter; gelişimde panonun iç kenarını aşmaz; BOŞTA'nın açık elinde cebin altında (354 px) biter (Ek5-F5). Adın harfleri hiçbir
        /// dizide örtülmez: alttaki kâğıdın yazısız payı (harf üstü tabandan 10 px) kadar biner.
        /// </summary>
        [Test]
        public void KitStack_SqueezesInsideItsPlace_AndNeverHidesAName()
        {
            foreach (var job in new[] { "tek", "craft", "cook", BoardLayout.WatchJob, "gelisim_har", null })
            for (int rows = 1; rows <= 3; rows++)
            {
                string what = (job ?? "BOŞTA") + " · " + rows;
                var stack = Stack(job, rows);
                float slipTop = BoardLayout.MmToPx(job == null ? BoardLayout.Deck(true) : BoardLayout.CardCentre(job)).y - 58;
                float limit = job == "craft" || job == "cook" ? 600 : job == BoardLayout.WatchJob ? 390.1f : job == "gelisim_har" ? 30.449f + BoardLayout.InnerHeightMm * BoardLayout.PxPerMm : job == null ? 354.2f : 360;
                Assert.Less(slipTop + Span(stack[rows - 1]).y, limit, what + ": son kâğıdın altı");
                if (job == BoardLayout.WatchJob) Assert.GreaterOrEqual(slipTop + Span(stack[0]).x, 327.9f, what + ": kutuların altında");
                if (job == "gelisim_har") Assert.GreaterOrEqual(Span(stack[0]).x, PersonCardLayout.StatValueY + 2, what + ": fişin değerlerini örtmez");
                else Assert.GreaterOrEqual(Span(stack[0]).x, 117.9f, what + ": fişe değmez");
                for (int i = 1; i < rows; i++)
                {
                    float hidden = Span(stack[i - 1]).y - Span(stack[i]).x;
                    Assert.LessOrEqual(hidden, KitPaperLayout.BaselinePx(stack[i].HeightPx, false) - 10, what + ": " + i + ". kâğıdın adı açıkta");
                    if (hidden > -0.5f) Assert.Less(stack[i].FrontMm, stack[i - 1].FrontMm - 0.1f, what + ": değen kâğıtlar ayrı derinlikte");
                }
            }
        }

        /// <summary>PROMPT §2.5: sığmayan ad iki satıra sarar, kâğıt 26 → 44 px. Cepte iki kâğıt birden uzarsa dizi sıkışır, cepten taşmaz (cebin altı
        /// 354 px); iki satıra yer kalmayan dizide adlar tek satıra iner. Üç kâğıdın sonuncusu cebi aşar, bandın üstünde kalır (Ek5-S3).</summary>
        [Test]
        public void KitStack_WrappedNames_StayInThePocket()
        {
            const float Mm = 0.12f;   // token yerleri 0,1 mm'ye yuvarlı (0,113 px)
            float slipTop = BoardLayout.MmToPx(BoardLayout.CardCentre("tek")).y - 58, floor = BoardLayout.MmToPx(BoardLayout.Pocket("tek").max).y;
            Assert.AreEqual(354f, floor, Mm, "cebin alt kenarı px");
            foreach (int wraps in new[] { 0, 1, 2, 3 })
            {
                var stack = Stack("tek", 2, wraps);
                for (int i = 0; i < 2; i++)
                    Assert.IsTrue((wraps & (1 << i)) != 0 ? KitPaperLayout.FitsTwoLines(stack[i].HeightPx) : stack[i].HeightPx < 26.01f, "sarma " + wraps + ", satır " + i + ": " + stack[i].HeightPx);
                Assert.LessOrEqual(slipTop + Span(stack[1]).y, floor + Mm, "sarma " + wraps + ": cepten taşmaz");
                Assert.LessOrEqual(Span(stack[0]).y, Span(stack[1]).x + 0.01f, "sarma " + wraps + ": kâğıtlar kesişmez");
            }
            for (int wraps = 0; wraps < 8; wraps++) Assert.LessOrEqual(slipTop + Span(Stack("tek", 3, wraps)[2]).y, 358f + Mm, "üç kâğıt, sarma " + wraps + ": bandın (360) üstünde");
            Assert.AreEqual(44f, Stack("cook", 1, 1)[0].HeightPx, 1e-3f, "tek sarmış ad tam boyunda");
            CollectionAssert.AreEqual(Stack("gelisim_har", 2).Select(r => r.CentrePx), Stack("gelisim_har", 2, 3).Select(r => r.CentrePx), "yer yoksa tek satırlık dizi");
        }

        /// <summary>Kâğıdın eğimi k4v8.js'teki gibi: ilk satır −0,003, ikinci +0,004 rad (saat yönü artı); ikinci ve dördüncü cepte işareti döner.</summary>
        [Test]
        public void KitAngle_FollowsTheSlot()
        {
            foreach (var (job, sign) in new[] { ("tek", 1), ("emp", -1), ("ana", 1) })
                for (int row = 0; row < 2; row++)
                    Assert.AreEqual(sign * (row == 0 ? -0.003f : 0.004f) * Mathf.Rad2Deg, -KitPaperLayout.Angle(job, row), 2e-3f, job + " · " + row);
            foreach (var job in BoardLayout.Jobs.Append(null))
                for (int row = 0; row < 3; row++) Assert.That(Mathf.Abs(KitPaperLayout.Angle(job, row)), Is.InRange(0.1f, 0.25f), job + " · " + row);
        }

        [Test]
        public void ZoneAt_DevelopPocket_ReturnsPocketForPerson()
        {
            foreach (var job in new[] { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp })
            {
                var centre = BoardLayout.CardCentre(job);
                Assert.AreEqual(BoardTarget.Pocket(job), BoardLayout.ZoneAt(centre, BoardCardKind.Person), job + ": kişi");
                Assert.AreEqual(BoardTarget.Pocket(job), BoardLayout.ZoneAt(BoardLayout.Pocket(job).center, BoardCardKind.Person), job + ": panelin ortası");
                Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(centre, BoardCardKind.Item), job + ": eşya");
                Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(centre, BoardCardKind.Material), job + ": hammadde");
                Assert.IsTrue(BoardDragController.TargetRectMm(BoardTarget.Pocket(job), false, out var rect), job + ": çerçeve");
                Assert.AreEqual(BoardLayout.Pocket(job), rect);
                Assert.IsTrue(BoardDragController.TargetOpen(BoardTarget.Pocket(job), false), job + ": Tab sırasında hep açık");
            }
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.DevelopBand.center, BoardCardKind.Person), "bant hedef değil");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.DevelopBand.center, BoardCardKind.Item), "bant DEPO değil");
        }

        [Test]
        public void KitKinds_AreFive_SnapshotKitsMatch()
        {
            CollectionAssert.AreEqual(new[] { "kit_tek", "kit_emp", "kit_ana", "armor", "emp_cell" }, BoardLayout.KitKinds, "kayıt 24: bakım kiti kalktı");
            Assert.AreEqual(BoardLayout.KitKinds.Length, new BoardSnapshot().Kits.Length, "anlık görüntüde beş yığın");
            for (int i = 0; i < BoardLayout.KitKinds.Length; i++)
                Assert.IsTrue(BoardLayout.Depot.Contains(BoardLayout.Kit(i)), "Kit_" + i + " DEPO'da");
            for (int i = 0; i < BoardLayout.KitKinds.Length; i++)
                Assert.Less(BoardLayout.DepotStack(i, BoardLayout.KitKinds.Length).xMax, BoardLayout.Hurda.xMin, "Kit_" + i + " hurdanın solunda");
        }

        /// <summary>
        /// Temanın kaldırma işareti: <c>{"removed": true}</c> düğüm en yeni <c>_was_1_N</c>'den geri konur; <c>{"restore": false}</c>
        /// taşıyan geri konmaz (Rev6 A3 · K4: sahnesi silinen EĞİTİM düğümleri) ve temaya girmez.
        /// </summary>
        [Test]
        public void RestoreRemoved_RespectsRestoreFalse()
        {
            var root = JObject.Parse(@"{
                ""_was_1_3"": { ""a.b"": 3, ""a.c"": 4 },
                ""_was_1_4"": { ""a.b"": 5, ""a.c"": 7, ""a.d"": ""eski"" },
                ""a"": {
                    ""b"": { ""_"": ""kaldırıldı"", ""removed"": true, ""restore"": false },
                    ""c"": { ""_"": ""kaldırıldı"", ""removed"": true },
                    ""d"": { ""removed"": true, ""restore"": true }
                }
            }");
            SiginakThemeSetup.RestoreRemoved(root);
            Assert.IsTrue(SiginakThemeSetup.IsRemoved(root["a"]["b"]), "restore:false geri konmaz");
            Assert.IsFalse(SiginakThemeSetup.Restorable(root["a"]["b"]));
            Assert.AreEqual(7, (int)root["a"]["c"], "kaldırılan düğüm en yeni _was'tan geri konur");
            Assert.AreEqual("eski", (string)root["a"]["d"], "restore:true geri konur");
            Assert.IsTrue(SiginakThemeSetup.Restorable(JObject.Parse(@"{ ""removed"": true }")));
            Assert.IsTrue(SiginakThemeSetup.Restorable(new JValue(3)), "işaret olmayan düğüm");
        }

        // ================================================================ WorkOrderView: yuvalar

        static void Set(Object owner, string field, Object value)
        {
            var so = new SerializedObject(owner);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object owner, string field, IList<Object> values)
        {
            var so = new SerializedObject(owner);
            var p = so.FindProperty(field);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        GameObject Track(GameObject go)
        {
            made.Add(go);
            return go;
        }

        T Ui<T>(Transform parent, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        TMP_Text Text(Transform parent, string name)
        {
            var t = Ui<TextMeshProUGUI>(parent, name);
            var font = DeskTheme.Active != null ? DeskTheme.Active.Font(DeskFont.CpBold) : null;
            if (font != null) t.font = font;
            t.fontSize = 10;
            t.rectTransform.sizeDelta = new Vector2(80, 14);
            return t;
        }

        static OrderSlotData Slot(string kind, string label, OrderSlotState state, string chip = null) =>
            new OrderSlotData { Kind = kind, KindLabel = label, State = state, ChipId = chip };

        [Test]
        public void WorkOrderView_SeatsChipsAndHighlightsFirstEmptySlot()
        {
            var root = Track(new GameObject("İş emri"));
            var view = root.AddComponent<WorkOrderView>();
            var slots = new OrderSlotView[4];
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Yuva " + i);
                go.transform.SetParent(root.transform, false);
                slots[i] = go.AddComponent<OrderSlotView>();
                Set(slots[i], "nameText", Text(go.transform, "Ad"));
            }
            SetArray(view, "slots", slots.Cast<Object>().ToList());

            var d = new OrderData { State = OrderState.Missing, Stamp = "EKSİK" };
            d.Slots.Add(Slot("metal", "METAL", OrderSlotState.Filled, "chip:metal:0"));
            d.Slots.Add(Slot("metal", "METAL", OrderSlotState.Empty));
            d.Slots.Add(Slot("kumas", "KUMAŞ", OrderSlotState.Missing));
            view.SetSheet(d);
            view.SetSeats(d);
            OrderSlotView.Look[] Looks() => slots.Select(x => x.Shown).ToArray();

            Assert.IsTrue(view.TrySeat("chip:metal:0", out int seat));
            Assert.AreEqual(0, seat, "ayrılan metal fişi ilk yuvada");
            Assert.IsFalse(view.TrySeat("chip:metal:1", out _), "yuvasız fiş");
            CollectionAssert.AreEqual(new[] { OrderSlotView.Look.Seated, OrderSlotView.Look.Empty, OrderSlotView.Look.Missing, OrderSlotView.Look.Hidden }, Looks());
            CollectionAssert.AreEqual(new[] { "", "METAL", "KUMAŞ" }, slots.Take(3).Select(x => x.NameText.text), "ad fişin kâğıdında");
            Assert.AreEqual(Col("board.k4v8.colors.ink", Color.magenta), slots[1].NameText.color, "boş yuvanın adı mürekkep");
            Assert.AreEqual(Col("board.k4v8.colors.missing", Color.magenta), slots[2].NameText.color, "eksik yuvanın adı turuncu");

            view.HighlightKind("metal");
            Assert.AreEqual("metal", view.HighlightedKind);
            Assert.AreEqual(OrderSlotView.Look.Target, slots[1].Shown, "sürüklenen türün ilk boş yuvası yeşil");
            Assert.AreEqual(OrderSlotView.Look.Missing, slots[2].Shown, "eksik yuva vurgulanmaz");
            view.HighlightKind("kumas");
            Assert.AreEqual(OrderSlotView.Look.Empty, slots[1].Shown, "başka tür: metal yuvası söner");
            Assert.AreEqual(OrderSlotView.Look.Missing, slots[2].Shown, "kumaşın boş yuvası yok");
            view.HighlightKind(null);
            Assert.IsNull(view.HighlightedKind);
            Assert.AreEqual(OrderSlotView.Look.Empty, slots[1].Shown);

            // Başlamış emir: ödendi, fiş yok; dört girdide dar yuva; emir yok: üç yazısız yuva
            var started = new OrderData { State = OrderState.Started };
            for (int i = 0; i < 4; i++) started.Slots.Add(new OrderSlotData { Kind = "metal", KindLabel = "METAL", State = OrderSlotState.Filled, Paid = true });
            view.SetSheet(started);
            view.SetSeats(started);
            Assert.IsFalse(view.TrySeat("chip:metal:0", out _), "başlamış emirde fiş yok");
            Assert.AreEqual(4, view.SlotLayout);
            Assert.IsTrue(Looks().All(x => x == OrderSlotView.Look.Paid), "ödenen yuvalar dolu kâğıt");
            Assert.AreEqual(BoardLayout.OrderSlot(3, 4).center.x, BoardLayout.LocalToMm(slots[3].transform.localPosition).x, 0.01f);
            view.SetSheet(new OrderData { State = OrderState.Empty });
            CollectionAssert.AreEqual(new[] { OrderSlotView.Look.Empty, OrderSlotView.Look.Empty, OrderSlotView.Look.Empty, OrderSlotView.Look.Hidden }, Looks());
            Assert.IsTrue(slots.All(x => x.NameText.text == ""), "boş form yazısız");
        }

        /// <summary>Formdaki adlar ortak puntoda: üç girdide tasarımın 18 px'i, dört girdide sığmayan ad hepsini küçültür (Ek5-S129).</summary>
        [Test]
        public void OrderSlotPaper_NameEm_SharedAndFits()
        {
            var font = DeskTheme.Active.Font(DeskFont.CpBold);
            string[] tr = { "METAL", "DEVRE", "KUMAŞ", "KİMYASAL" }, en = { "METAL", "CIRCUIT", "CLOTH", "CHEMICAL" };
            foreach (var names in new[] { tr, en })
            {
                Assert.AreEqual(18f, OrderSlotPaper.NameEm(names, 3, font), 1e-4f, "üç girdide tasarımın puntosu");
                float em = OrderSlotPaper.NameEm(names, 4, font);
                Assert.Less(em, 18f);
                Assert.GreaterOrEqual(em, 14f, "okunur punto");
            }
        }

        // ================================================================ DevelopmentSlotView

        /// <summary>Boş yuvada başlık, "kişi sürükle", kesik kutu ve yukarıdaki kutular; dolu yuvada değerler, ok, not ve aşağıdaki kutular. Sonraki
        /// değer ve ok, önceki değerin bittiği yerden başlar (iki basamaklı CAN'da sağa kayar). Kutu sayısı Balance'ın kapanışı kadar, en çok üç.</summary>
        [Test]
        public void DevelopmentSlotView_Bind_EmptyAndCounting()
        {
            var go = Track(new GameObject("Yuva · can"));
            var view = go.AddComponent<DevelopmentSlotView>();
            T Add<T>(string name) where T : Component { var o = new GameObject(name); o.transform.SetParent(go.transform, false); return o.AddComponent<T>(); }
            var map = new Dictionary<string, TMP_Text>();
            foreach (string t in new[] { "title", "valueFrom", "valueTo", "note", "emptyHint" })
            {
                map[t] = Add<TextMeshPro>(t);
                map[t].font = DeskTheme.Active.Font(DeskFont.CpBold);
                Set(view, t, map[t]);
            }
            var arrow = Add<MeshFilter>("Ok");
            var place = Add<MeshFilter>("Boş yer");
            var boxes = Enumerable.Range(0, 3).Select(i => Add<MeshFilter>("Kutu " + i)).ToArray();
            Mesh open = new Mesh(), full = new Mesh();
            Set(view, "arrow", arrow.transform);
            Set(view, "emptyPlace", place.gameObject);
            SetArray(view, "boxes", boxes);
            Set(view, "boxEmpty", open);
            Set(view, "boxFull", full);
            Vector2 At(Component c) => new Vector2(c.transform.localPosition.x, -c.transform.localPosition.y) / PersonCardLayout.Metre;
            void Near(Vector2 want, Component c, string what) => Assert.Less(Vector2.Distance(want, At(c)), 0.1f, what + ": " + want + " / " + At(c));

            view.Bind(new DevelopmentData { Job = PlanningBoardData.DevelopHp, Title = "CAN +1", EmptyHint = "kişi sürükle", Need = 3 });
            Assert.AreEqual("CAN +1", map["title"].text);
            Assert.AreEqual("kişi sürükle", map["emptyHint"].text);
            Assert.IsTrue(place.gameObject.activeSelf, "boş yuvada kesik kutu");
            Assert.IsFalse(arrow.gameObject.activeSelf, "boş yuvada ok yok");
            Assert.AreEqual("", map["valueFrom"].text + map["valueTo"].text + map["note"].text, "boş yuvada değer ve not yok");
            Assert.AreEqual(0, view.FilledBoxes);
            for (int i = 0; i < 3; i++) Near(new Vector2(244 + 30 * i, 92), boxes[i], "boş yuvanın kutusu " + i);

            var filled = new DevelopmentData { Job = PlanningBoardData.DevelopHp, Title = "CAN +1", PersonId = "sakin-3", ValueFrom = "CAN 9", ValueTo = "10", Note = "bu vardiya çalışmaz", Done = 2, Need = 3 };
            view.Bind(filled);
            Assert.IsFalse(place.gameObject.activeSelf, "dolu yuvada kesik kutu gizli (fiş oturur)");
            Assert.AreEqual("", map["emptyHint"].text);
            Assert.AreEqual("CAN 9|10|bu vardiya çalışmaz", map["valueFrom"].text + "|" + map["valueTo"].text + "|" + map["note"].text);
            Assert.AreEqual(2, view.FilledBoxes, "iki kapanış geçti");
            CollectionAssert.AreEqual(new[] { full, full, open }, boxes.Select(b => b.sharedMesh).ToArray(), "soldan dolar");
            for (int i = 0; i < 3; i++) Near(new Vector2(244 + 30 * i, 110), boxes[i], "dolu yuvanın kutusu " + i);
            // Courier Prime eş enli: harf 14,39 px; "CAN 9" 5 harf, sonra iki boşluk, ok ve bir boşluk
            Near(new Vector2(244 + 72 + 34, 92), arrow, "ok");
            Near(new Vector2(244 + 72 + 67.2f, 92), map["valueTo"], "sonraki değer");
            filled.ValueFrom = "CAN 10";
            view.Bind(filled);
            Near(new Vector2(244 + 86.3f + 67.2f, 92), map["valueTo"], "iki basamaklı değerde sağa kayar");

            filled.Need = 5;
            filled.Done = 4;
            view.Bind(filled);
            Assert.AreEqual(3, view.FilledBoxes, "üçten çok kapanışta yalnız üç kutu");
            filled.Need = 2;
            view.Bind(filled);
            Assert.IsFalse(boxes[2].gameObject.activeSelf, "Need 2: üçüncü kutu kapalı");
            Assert.AreEqual(2, view.FilledBoxes, "Done Need'e kırpılır");

            view.Bind(null);
            Assert.AreEqual("", map["title"].text);
            Assert.IsTrue(boxes.All(b => !b.gameObject.activeSelf), "veri yokken sayaç kapalı");
            Object.DestroyImmediate(open);
            Object.DestroyImmediate(full);
        }

        [Test]
        public void DevelopmentBandView_RendersBothSlots()
        {
            var root = Track(new GameObject("Gelişim"));
            var band = root.AddComponent<DevelopmentBandView>();
            var a = Track(new GameObject("a", typeof(RectTransform))).AddComponent<DevelopmentSlotView>();
            var b = Track(new GameObject("b", typeof(RectTransform))).AddComponent<DevelopmentSlotView>();
            var at = Text(a.transform, "t");
            var bt = Text(b.transform, "t");
            Set(a, "title", at);
            Set(b, "title", bt);
            SetArray(band, "slots", new Object[] { a, b });
            var s = new BoardSnapshot();
            s.Development[0] = new DevelopmentData { Title = "HAREKET +1" };
            s.Development[1] = new DevelopmentData { Title = "CAN +1" };
            band.Render(s);
            Assert.AreEqual("HAREKET +1", at.text);
            Assert.AreEqual("CAN +1", bt.text);
            band.Render(null);
            Assert.AreEqual("", at.text, "anlık görüntü yokken boş");
        }
    }
}
