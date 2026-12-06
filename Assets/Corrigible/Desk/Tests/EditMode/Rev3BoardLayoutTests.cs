using System.Linq;
using Corrigible.Desk;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 kartlı panonun saf geometrisi (Aşama 3 · E4, E6, E7; sahne açılmaz): pano mm ↔ model çapaları, BOŞTA destesinin
    /// aralığı ve zaman çizelgesi (yarıda tersine dönüşün sürekliliği dahil), kişinin arkasındaki eşya yığını, yüz düzlemindeki
    /// bölge isabeti (<see cref="BoardLayout.ZoneAt"/>) ve sürükleme denetçisinin saf kuralları. Sayılar tema
    /// (<c>SiginakTheme</c>) üzerinden okunur; beklenenler model çapalarıdır (C §2.3, E §6).
    /// </summary>
    public class Rev3BoardLayoutTests
    {
        const float AnchorTol = 0.0005f;   // 0,5 mm (model yereli metre)
        const float MmTol = 0.01f;

        static void AssertAnchor(Vector2 mm, float x, float y, string what)
        {
            var p = BoardLayout.MmToLocal(mm, BoardLayout.FaceZ);
            Assert.That(p.x, Is.EqualTo(x).Within(AnchorTol), what + " x");
            Assert.That(p.y, Is.EqualTo(y).Within(AnchorTol), what + " y");
        }

        // ---------------------------------------------------------------- E4

        [Test]
        public void BoardLayout_MmMapsToModelAnchors()
        {
            // Ek 4 · E3 11a: iç alanın kökeni (−0,545; 1,609); üst sıra tasarımın yerinde (k4.md §4.2–§4.5)
            AssertAnchor(BoardLayout.CardCentre("tek"), -0.471f, 1.411f, "Slot_tek");
            AssertAnchor(BoardLayout.CardCentre("emp"), -0.286f, 1.411f, "Slot_emp");
            AssertAnchor(BoardLayout.CardCentre("ana"), -0.099f, 1.411f, "Slot_ana");
            AssertAnchor(BoardLayout.CardCentre("craft"), -0.471f, 1.216f, "Slot_uret");
            AssertAnchor(BoardLayout.CardCentre("cook"), -0.286f, 1.216f, "Slot_mutf");
            // Rev6 A3 · K4 (S25): EĞİTİM cebi kalktı; KARAKTER GELİŞTİRME yuvaları DEPO'nun altında. Ek 4 · E3 11.10 (k4b): kart merkezleri (273,6 / 598,6; 778,6)
            AssertAnchor(BoardLayout.CardCentre(Corrigible.Core.PlanningBoardData.DevelopMove), -0.2714f, 0.8304f, "Slot_gelis_har");
            AssertAnchor(BoardLayout.CardCentre(Corrigible.Core.PlanningBoardData.DevelopHp), 0.0536f, 0.8304f, "Slot_gelis_can");
            Assert.AreEqual(Vector2.zero, BoardLayout.CardCentre("train"), "EĞİTİM cebi yok");
            // Tesis aşama 5: GÖZETİM BOŞTA'nın sağında. Ek 4 · E3 11.6 (Q11): yüzü açık deste BOŞTA panelinde (731; 197), GÖZETİM açık da kapalı da
            AssertAnchor(BoardLayout.CardCentre("watch"), 0.347f, 1.413f, "Slot_gozet");
            AssertAnchor(BoardLayout.Deck(false), 0.186f, 1.412f, "Bosta_Deck");
            Assert.That(BoardLayout.MmToLocal(BoardLayout.Deck(true), 0).x, Is.EqualTo(0.186f).Within(AnchorTol), "GÖZETİM açıkken deste x");
            Assert.That(BoardLayout.MmToLocal(new Vector2(BoardLayout.HandLeftX, 0), 0).x, Is.EqualTo(-0.331f).Within(AnchorTol), "Bosta_HandLeft x");
            // Ek 4 · E3 11.9: hammadde kartları (263 / 368 / 473 / 578; 571), kit yığınları 721'den sıkışık
            AssertAnchor(BoardLayout.Material(0), -0.282f, 1.038f, "Mat_metal");
            AssertAnchor(BoardLayout.Material(2), -0.072f, 1.038f, "Mat_kumas");
            Assert.That(BoardLayout.MmToLocal(BoardLayout.Kit(0), 0).x, Is.EqualTo(0.176f).Within(AnchorTol), "Kit_0 x");
            // Ek 4 · E3 11.7–11.8: formdaki tarif şeridi (625; 360,5); kapalı dosya modelinin yüzü kâğıdın ortasında (1183; 306,5)
            AssertAnchor(BoardLayout.Recipe, 0.080f, 1.2485f, "Order_Recipe");
            AssertAnchor(BoardLayout.FolderFace.center, 0.638f, 1.3025f, "Folder (dosya yüzünün merkezi = kâğıdın ortası)");
        }

        [Test]
        public void BoardLayout_MmAndLocal_RoundTrip()
        {
            var samples = new[] { Vector2.zero, new Vector2(1160, 600), new Vector2(68, 128), new Vector2(1098.5f, 501.25f) };
            foreach (var mm in samples)
            {
                var back = BoardLayout.LocalToMm(BoardLayout.MmToLocal(mm, -0.02f));
                Assert.That(back.x, Is.EqualTo(mm.x).Within(0.01f), "x " + mm);
                Assert.That(back.y, Is.EqualTo(mm.y).Within(0.01f), "y " + mm);
            }
            // Kartlar yüzün önünde (daha eksi z); seviye büyüdükçe öne
            Assert.Less(BoardLayout.CardZ(0), BoardLayout.FaceZ);
            Assert.Less(BoardLayout.CardZ(BoardLayout.PocketLevel), BoardLayout.CardZ(0));
        }

        // ---------------------------------------------------------------- E6

        [Test]
        public void Deck_SpacingAndSchedule()
        {
            // Ek 4 · E3 11.6 (cevap Q11): yüzü açık deste BOŞTA panelinde (731 mm), GÖZETİM açık da kapalı da aynı yer; el 214'e dek sola açılır
            // (517 mm; formül aynı, 10 kişide 57,4 mm: E3'ten önceki 57,6 mm'ye yakın)
            foreach (bool w in new[] { false, true })
            {
                for (int n = 2; n <= 7; n++) Assert.That(BoardLayout.HandStep(n, w), Is.EqualTo(82f).Within(MmTol), "aralık n = " + n);
                Assert.That(BoardLayout.HandStep(8, w), Is.EqualTo(517f / 7f).Within(MmTol), "aralık n = 8");
                Assert.That(BoardLayout.HandStep(9, w), Is.EqualTo(64.625f).Within(MmTol), "aralık n = 9");
                Assert.That(BoardLayout.HandStep(10, w), Is.EqualTo(517f / 9f).Within(MmTol), "aralık n = 10");
                Assert.That(BoardLayout.HandStep(10, w), Is.EqualTo(57.44f).Within(0.01f));
                Assert.That(BoardLayout.HandOpen(2, 3, w).x, Is.EqualTo(567f).Within(MmTol), "n = 3");
                Assert.That(BoardLayout.HandOpen(7, 8, w).x, Is.EqualTo(214f).Within(MmTol), "n = 8");
                Assert.That(BoardLayout.HandOpen(9, 10, w).x, Is.EqualTo(214f).Within(MmTol), "n = 10");
                Assert.LessOrEqual(BoardLayout.DeckClosed(9, w).x + BoardLayout.PersonSizeMm.x / 2, BoardLayout.BostaZone(w).xMax, "kapalı deste BOŞTA'nın içinde");
            }
            // Kapalı destenin en alttaki kartı (j = 9, 1 mm sağ-aşağı adım) BOŞTA'da kalır, GÖZETİM'e taşmaz
            Assert.LessOrEqual(BoardLayout.DeckClosed(9, true).x + BoardLayout.PersonSizeMm.x / 2, BoardLayout.Bosta.xMax, "kapalı deste BOŞTA'nın içinde");
            Assert.Less(BoardLayout.Bosta.xMax, BoardLayout.Pocket("watch").xMin, "BOŞTA ile GÖZETİM arasında boşluk");

            foreach (bool watch in new[] { false, true })
            {
                for (int n = 1; n <= 10; n++)
                {
                    Assert.GreaterOrEqual(BoardLayout.HandOpen(n - 1, n, watch).x, BoardLayout.HandLeftX - MmTol, "en soldaki kart, n = " + n);
                    Assert.AreEqual(BoardLayout.Deck(watch), BoardLayout.HandOpen(0, n, watch), "üst kart tepside kalır, n = " + n);
                    Assert.AreEqual(BoardLayout.Deck(watch), BoardLayout.DeckClosed(0, watch), "kapalı destenin üstü");
                }
                Assert.Less(80f - BoardLayout.HandStep(10, watch), 25f, "n = 10'da örtüşme adları kapatmaz");
                for (int j = 1; j < 5; j++)
                    Assert.AreEqual(BoardLayout.Deck(watch) + new Vector2(j, j), BoardLayout.DeckClosed(j, watch), "kapalı j = " + j);
            }

            // Kapalı deste: her alttaki 1 mm sağ-aşağı; üst kart en önde (açık elde de)
            for (int j = 1; j < 5; j++)
            {
                Assert.Greater(BoardLayout.CardZ(BoardLayout.DeckClosedLevel(j, 5)), BoardLayout.CardZ(BoardLayout.DeckClosedLevel(j - 1, 5)), "kapalı sıra j = " + j);
                Assert.Greater(BoardLayout.CardZ(BoardLayout.HandLevel(j, 5)), BoardLayout.CardZ(BoardLayout.HandLevel(j - 1, 5)), "açık sıra j = " + j);
            }

            // Zaman çizelgesi: açılış üstten (j·0,07), toplama alttan; kart başına 0,32 s
            const int count = 5;
            for (int j = 0; j < count; j++)
            {
                Assert.That(DeckMotion.OpenDelay(j, count), Is.EqualTo(0.07f * j).Within(1e-4f), "açılış başı j = " + j);
                Assert.That(BoardLayout.DeckEnd(j) - BoardLayout.DeckStart(j), Is.EqualTo(0.32f).Within(1e-4f), "kart süresi j = " + j);
                Assert.That(DeckMotion.CollectDelay(j, count), Is.EqualTo(0.07f * (count - 1 - j)).Within(1e-4f), "toplama başı j = " + j);
            }
            Assert.That(DeckMotion.CollectDelay(count - 1, count), Is.EqualTo(0f).Within(1e-6f), "en alttaki önce toplanır");
            Assert.That(DeckMotion.WaveSeconds(10), Is.EqualTo(0.95f).Within(1e-4f), "n = 10 toplam");
            Assert.That(DeckMotion.WaveSeconds(1), Is.EqualTo(0.32f).Within(1e-4f));

            // Model yereli pozlar: açık elde j. kart HandOpen'da, kapalıda DeckClosed'da
            Assert.That(BoardLayout.LocalToMm(DeckMotion.OpenLocal(3, count, false)).x, Is.EqualTo(731f - 3 * 82f).Within(MmTol));
            Assert.That(BoardLayout.LocalToMm(DeckMotion.ClosedLocal(3, count, false)).x, Is.EqualTo(734f).Within(MmTol));
            Assert.That(BoardLayout.LocalToMm(DeckMotion.OpenLocal(3, count, true)).x, Is.EqualTo(731f - 3 * 82f).Within(MmTol));
            Assert.That(BoardLayout.LocalToMm(DeckMotion.ClosedLocal(3, count, true)).x, Is.EqualTo(734f).Within(MmTol));
        }

        [Test]
        public void Deck_ReversalMidway_IsContinuousAndNoFaster()
        {
            const int n = 5;
            float per = BoardLayout.DeckPerCardS;
            for (int j = 1; j < n; j++)
            {
                var closed = DeckMotion.ClosedLocal(j, n, false);
                var open = DeckMotion.OpenLocal(j, n, false);
                float delay = DeckMotion.OpenDelay(j, n);
                float full = (open - closed).magnitude;
                float peakOpen = PeakSpeed(closed, open, delay, per, delay, delay + per);

                for (float tr = 0.05f; tr < delay + per; tr += 0.05f)
                {
                    var at = DeckMotion.Sample(closed, open, delay, per, tr);
                    float seconds = DeckMotion.ReverseSeconds((at - closed).magnitude, full);
                    Assert.GreaterOrEqual(seconds, DeckMotion.MinReverseS - 1e-6f, "en kısa dönüş");
                    Assert.LessOrEqual(seconds, per + 1e-6f, "dönüş bir karttan uzun sürmez");

                    // Süreklilik: dönüş o anki yerden başlar
                    var start = DeckMotion.Sample(at, closed, tr, seconds, tr);
                    Assert.Less((start - at).magnitude, 1e-6f, "sıçrama yok, j = " + j + ", t = " + tr);
                    var end = DeckMotion.Sample(at, closed, tr, seconds, tr + seconds);
                    Assert.Less((end - closed).magnitude, 1e-6f, "dönüş kapalı yerde biter");

                    // Tepe hızı ilk hareketinkini aşmaz (kalan yolun payıyla kısalan süre)
                    float peakBack = PeakSpeed(at, closed, tr, seconds, tr, tr + seconds);
                    Assert.LessOrEqual(peakBack, peakOpen * 1.01f + 1e-6f, "dönüş hızı, j = " + j + ", t = " + tr);
                }
            }
        }

        static float PeakSpeed(Vector3 from, Vector3 to, float delay, float seconds, float t0, float t1)
        {
            const float dt = 0.001f;
            float peak = 0f;
            var prev = DeckMotion.Sample(from, to, delay, seconds, t0);
            for (float t = t0 + dt; t <= t1 + 1e-6f; t += dt)
            {
                var p = DeckMotion.Sample(from, to, delay, seconds, t);
                peak = Mathf.Max(peak, (p - prev).magnitude / dt);
                prev = p;
            }
            return peak;
        }

        // ---------------------------------------------------------------- E7

        [Test]
        public void ItemStack_OrderAndOffsets()
        {
            // Ek 4 · E3 11.5 (K4-S3): kişi kartı 84 × 128, eşya cepte 72 × 26,5 mm çip; çipler kartın sağında, adım 32,5 mm (ilki kart merkezinin
            // 49 mm üstünde); depodaki eşya kartı 80 × 50
            Assert.AreEqual(new Vector2(84, 128), BoardLayout.PersonSizeMm, "kişi kartı");
            Assert.AreEqual(new Vector2(80, 50), BoardLayout.ItemSizeMm, "eşya kartı (depo)");
            Assert.AreEqual(new Vector2(72, 26.5f), BoardLayout.ItemChipSizeMm, "eşya çipi (cep)");
            float personRight = 42f, chipHalf = 36f;
            for (int k = 0; k < 3; k++)
            {
                var off = BoardLayout.ItemOffsetMm(k);
                Assert.That(off.x, Is.EqualTo(86f).Within(MmTol), "çip kartın sağında, k = " + k);
                Assert.Greater(off.x - chipHalf, personRight, "çip kartla kesişmez, k = " + k);
                Assert.That(off.y, Is.EqualTo(-49f + 32.5f * k).Within(MmTol), "çip merkezi, k = " + k);
                if (k > 0) Assert.Greater(off.y - BoardLayout.ItemOffsetMm(k - 1).y, BoardLayout.ItemChipSizeMm.y, "satırlar kesişmez, k = " + k);

                // Model yerelinde: her satır 32,5 mm aşağı
                float dy = BoardLayout.MmToLocal(off, 0).y - BoardLayout.MmToLocal(Vector2.zero, 0).y;
                Assert.That(dy, Is.EqualTo(0.049f - 0.0325f * k).Within(1e-5f), "yerel y, k = " + k);

                // Kişinin arkasında, sıradaki daha arkada
                float z = BoardLayout.CardZ(BoardLayout.ItemLevel(k));
                Assert.Greater(z, BoardLayout.CardZ(BoardLayout.PocketLevel), "eşya kişinin arkasında, k = " + k);
                if (k > 0) Assert.Greater(z, BoardLayout.CardZ(BoardLayout.ItemLevel(k - 1)), "sonraki bant daha arkada, k = " + k);
                Assert.Less(z, BoardLayout.FaceZ, "eşya pano yüzünün önünde, k = " + k);
            }
            Assert.AreEqual(BoardLayout.ItemLevel(2), BoardLayout.ItemLevel(3), "en çok üç bant (kit, zırh, yardımcı)");
            Assert.AreEqual(BoardLayout.ItemLevel(0), BoardLayout.ItemLevel(-1));
        }

        // ---------------------------------------------------------------- bölge isabeti (yüz düzlemi)

        [Test]
        public void ZoneAt_CentreInsideAndOutside()
        {
            foreach (var job in BoardLayout.Jobs)
                ExpectRect(BoardLayout.Pocket(job), BoardCardKind.Person, BoardTarget.Pocket(job), "cep " + job);
            // Rev6 A3 · K4: eski EĞİTİM alanı artık İŞ EMRİ; kişi bırakma hedefi değil (E3 11a: MUTFAK'ın sağında, ceplerin dışında bir nokta).
            // Gelişim yuvası eşya almaz.
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(700, 380), BoardCardKind.Person), "eski EĞİTİM alanı");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Pocket(Corrigible.Core.PlanningBoardData.DevelopMove).center, BoardCardKind.Item), "gelişim yuvası eşya almaz");
            ExpectRect(BoardLayout.Bosta, BoardCardKind.Person, BoardTarget.Bosta(), "BOŞTA");
            ExpectRect(BoardLayout.Order, BoardCardKind.Material, BoardTarget.Order(), "İŞ EMRİ");

            var depot = BoardLayout.Depot;
            foreach (var kind in new[] { BoardCardKind.Item, BoardCardKind.Chip })
            {
                Assert.AreEqual(BoardTarget.Store(), BoardLayout.ZoneAt(depot.center, kind), "DEPO merkezi " + kind);
                Assert.AreEqual(BoardTarget.Store(), BoardLayout.ZoneAt(new Vector2(depot.center.x, depot.yMin + 1), kind), "DEPO üst kenarın 1 mm içi " + kind);
                Assert.AreEqual(BoardTarget.Store(), BoardLayout.ZoneAt(new Vector2(depot.center.x, depot.yMax - 1), kind), "DEPO alt kenarın 1 mm içi " + kind);
                Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(depot.center.x, depot.yMin - 1), kind), "DEPO üst kenarın 1 mm dışı " + kind);
                Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(depot.center.x, depot.yMax + 1), kind), "pano dışı " + kind);
            }
        }

        static void ExpectRect(Rect r, BoardCardKind kind, BoardTarget expected, string what)
        {
            Assert.Greater(r.width, 0f, what + " genişlik");
            var c = r.center;
            Assert.AreEqual(expected, BoardLayout.ZoneAt(c, kind), what + " merkez");
            Assert.AreEqual(expected, BoardLayout.ZoneAt(new Vector2(r.xMin + 1, c.y), kind), what + " sol kenarın 1 mm içi");
            Assert.AreEqual(expected, BoardLayout.ZoneAt(new Vector2(r.xMax - 1, c.y), kind), what + " sağ kenarın 1 mm içi");
            Assert.AreEqual(expected, BoardLayout.ZoneAt(new Vector2(c.x, r.yMin + 1), kind), what + " üst kenarın 1 mm içi");
            Assert.AreEqual(expected, BoardLayout.ZoneAt(new Vector2(c.x, r.yMax - 1), kind), what + " alt kenarın 1 mm içi");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(r.xMin - 1, c.y), kind), what + " sol kenarın 1 mm dışı");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(r.xMax + 1, c.y), kind), what + " sağ kenarın 1 mm dışı");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(c.x, r.yMin - 1), kind), what + " üst kenarın 1 mm dışı");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(c.x, r.yMax + 1), kind), what + " alt kenarın 1 mm dışı");
        }

        /// <summary>
        /// Tesis aşama 5: GÖZETİM kapalıyken (bayrak) cep yoktur, yeri BOŞTA'dır: bırakma alanı BOŞTA'dan GÖZETİM'in sağ kenarına dek, çerçevesi
        /// de; kapalı cebin dikdörtgeni yok. Ek 4 · E3 11.6: açıkken BOŞTA 586–826, GÖZETİM 844–1014, aradaki 18 mm hedefsiz.
        /// </summary>
        [Test]
        public void ZoneAt_WatchClosed_IsBosta_AsBefore()
        {
            var watch = BoardLayout.Pocket("watch");
            Assert.AreEqual(new Rect(844, 98, 170, 167), watch);
            Assert.AreEqual(new Rect(586, 98, 240, 167), BoardLayout.Bosta);
            Assert.AreEqual(new Rect(586, 98, 428, 167), BoardLayout.BostaZone(false), "kapalıyken BOŞTA GÖZETİM'in yerini de alır");
            Assert.AreEqual(BoardLayout.Bosta, BoardLayout.BostaZone(true));
            foreach (var p in new[] { watch.center, new Vector2(watch.xMin + 1, watch.center.y), new Vector2(watch.xMax - 1, watch.center.y),
                         new Vector2(835, 180) })
            {
                Assert.AreEqual(BoardTarget.Bosta(), BoardLayout.ZoneAt(p, BoardCardKind.Person, false), "kapalı: " + p);
                Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(p, BoardCardKind.Item, false), "eşya: " + p);
            }
            Assert.AreEqual(BoardTarget.Pocket("watch"), BoardLayout.ZoneAt(watch.center, BoardCardKind.Person, true));
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(new Vector2(835, 180), BoardCardKind.Person, true), "açıkken aradaki boşluk");
            Assert.IsFalse(BoardLayout.PocketOpen("watch", false));
            Assert.IsTrue(BoardLayout.PocketOpen("watch", true));
            foreach (var job in BoardLayout.Jobs.Where(j => j != "watch")) Assert.IsTrue(BoardLayout.PocketOpen(job, false), job);
            Assert.IsFalse(BoardLayout.PocketOpen("train", true), "EĞİTİM kaldırıldı");
            Assert.IsFalse(BoardDragController.TargetRectMm(BoardTarget.Pocket("watch"), false, out _), "kapalı cebin çerçevesi yok");
            Assert.IsTrue(BoardDragController.TargetRectMm(BoardTarget.Bosta(), false, out var bosta));
            Assert.AreEqual(BoardLayout.BostaZone(false), bosta, "kapalıyken BOŞTA çerçevesi eski boyda");
            Assert.IsTrue(BoardDragController.TargetRectMm(BoardTarget.Pocket("watch"), true, out var open));
            Assert.AreEqual(watch, open);
        }

        [Test]
        public void ZoneAt_WrongKind_IsNone()
        {
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Order.center, BoardCardKind.Person), "kişi iş emrine bırakılmaz");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Depot.center, BoardCardKind.Person), "kişi depoya bırakılmaz");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Pocket("tek").center, BoardCardKind.Material), "hammadde cebe bırakılmaz");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Pocket("tek").center, BoardCardKind.Item), "eşya boş cebe değil, kişi kartına (çarpıştırıcı)");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Bosta.center, BoardCardKind.Item), "eşya BOŞTA'ya bırakılmaz");
            Assert.AreEqual(BoardTarget.None, BoardLayout.ZoneAt(BoardLayout.Order.center, BoardCardKind.Chip), "fişin iş emri içindeki yeri denetçide");
        }

        // ---------------------------------------------------------------- tarif kartı (Aşama 5 · [B])

        [Test]
        public void ZoneAt_Recipe_IsOrderInside_BookEverywhereElse()
        {
            var order = BoardLayout.Order;
            var c = order.center;
            Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(c, BoardCardKind.Recipe), "İŞ EMRİ merkezi");
            Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(new Vector2(order.xMin + 1, c.y), BoardCardKind.Recipe), "sol kenarın 1 mm içi");
            Assert.AreEqual(BoardTarget.Order(), BoardLayout.ZoneAt(new Vector2(c.x, order.yMax - 1), BoardCardKind.Recipe), "alt kenarın 1 mm içi");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(new Vector2(order.xMin - 1, c.y), BoardCardKind.Recipe), "sol kenarın 1 mm dışı");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(new Vector2(c.x, order.yMax + 1), BoardCardKind.Recipe), "alt kenarın 1 mm dışı");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(BoardLayout.Pocket("tek").center, BoardCardKind.Recipe), "cep: deftere dön");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(BoardLayout.Depot.center, BoardCardKind.Recipe), "depo: deftere dön");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(BoardLayout.Book, BoardCardKind.Recipe), "defterin kendisi");
            Assert.AreEqual(BoardTarget.Book(), BoardLayout.ZoneAt(new Vector2(-50, -50), BoardCardKind.Recipe), "pano dışı");
            Assert.IsTrue(order.Contains(BoardLayout.Recipe), "TARİF kutusu iş emrinin içinde");
        }

        [Test]
        public void RecipeOnOrder_KeepsTheWholeCardOnTheOrder()
        {
            var order = BoardLayout.Order;
            Assert.That(BoardLayout.RecipeSizeMm.x, Is.EqualTo(112f).Within(MmTol), "defter kopyası 112 × 80");
            Assert.That(BoardLayout.RecipeSizeMm.y, Is.EqualTo(80f).Within(MmTol));
            // Ek 4 · E3 11.8 (K4-S7): formdaki kart şerittir (284 × 49). 11b düzeltmesi: serbest alan formun TARİF satırı (k4b); şerit,
            // eğikliğiyle (board.k4.order.strip.angleDeg) birlikte, yuvaları, çıktıyı, EKSİK'i ve TARİF yazısını örtmez
            var size = BoardLayout.RecipeStripSizeMm;
            Assert.That(size.x, Is.EqualTo(284f).Within(MmTol));
            Assert.That(size.y, Is.EqualTo(49f).Within(MmTol));
            var r = BoardLayout.RecipeOnOrder;
            Assert.IsTrue(r.Contains(BoardLayout.Recipe), "TARİF kutusunun yeri serbest alanın içinde");
            Assert.That(r.xMin, Is.EqualTo(BoardLayout.Recipe.x).Within(MmTol), "şerit tasarımın yerinden sola geçmez (TARİF yazısı açık)");
            Assert.Greater(r.width, 100f, "satırda yatay serbestlik var (sabit yere yapışmaz)");
            Assert.Greater(r.height, 0f, "satırda dikey pay var");
            float a = Mathf.Abs(SiginakTheme.Active.Number("board.k4.order.strip.angleDeg")) * Mathf.Deg2Rad;
            var ext = new Vector2(size.x / 2 * Mathf.Cos(a) + size.y / 2 * Mathf.Sin(a), size.x / 2 * Mathf.Sin(a) + size.y / 2 * Mathf.Cos(a));
            Rect StripAt(Vector2 c) => new Rect(c - ext, ext * 2);
            float ruleBottom = SiginakTheme.Active.Number("board.k4.order.ruleThick[1]") + SiginakTheme.Active.Number("board.k4.order.ruleThick[3]");
            foreach (var c in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax) })
            {
                var s = StripAt(c);
                Assert.GreaterOrEqual(s.xMin, order.xMin - MmTol, "şerit formda: " + s);
                Assert.LessOrEqual(s.xMax, order.xMax + MmTol, "şerit formda: " + s);
                Assert.GreaterOrEqual(s.yMin, ruleBottom - MmTol, "şerit kalın çizginin altında: " + s);
                for (int used = 1; used <= BoardLayout.OrderSlotCount; used++)
                {
                    for (int i = 0; i < used; i++) Assert.IsFalse(s.Overlaps(BoardLayout.OrderSlot(i, used)), "şerit " + used + " girdili düzende " + i + ". yuvayı örtmez: " + s);
                    Assert.IsFalse(s.Overlaps(BoardLayout.OrderOutputFor(used)), "şerit çıktıyı örtmez: " + s);
                }
                Assert.LessOrEqual(s.xMax, BoardLayout.OrderMissing.xMin + MmTol, "şerit EKSİK damgasının solunda: " + s);
            }

            var inside = BoardLayout.Recipe + new Vector2(42.5f, 4.25f);
            Assert.IsTrue(r.Contains(inside));
            Assert.AreEqual(inside, BoardLayout.ClampRecipe(inside), "satırdaki nokta olduğu gibi (serbest konum)");
            var corner = BoardLayout.ClampRecipe(new Vector2(order.xMax + 30, order.yMax + 30));
            Assert.That(corner.x, Is.EqualTo(r.xMax).Within(1e-4f));
            Assert.That(corner.y, Is.EqualTo(r.yMax).Within(1e-4f));
            // Formun ortasına (yuvaların üstüne) bırakılan şerit TARİF satırına çıkar, x'i korunur
            var mid = BoardLayout.OrderSlot(1, 3).center;
            var up = BoardLayout.ClampRecipe(mid);
            Assert.That(up.x, Is.EqualTo(Mathf.Clamp(mid.x, r.xMin, r.xMax)).Within(1e-4f), "x serbest");
            Assert.That(up.y, Is.EqualTo(r.yMax).Within(1e-4f), "y TARİF satırında");
            Assert.That(BoardLayout.ClampRecipe(new Vector2(-100, -100)), Is.EqualTo(new Vector2(r.xMin, r.yMin)));
            // Formdaki kart fişlerle aynı düzlemde, pano yüzünün önünde
            Assert.Less(BoardLayout.CardZ(BoardLayout.RecipeLevel), BoardLayout.FaceZ);
        }

        // ---------------------------------------------------------------- sürükleme denetçisinin saf kuralları

        [Test]
        public void DragController_PureRules()
        {
            var order = BoardDragController.KeyboardTargets;
            Assert.AreEqual(12, order.Length, "Tab sırası (tesis aşama 5: gözetim eklendi; 2026-11-24: eğitim kalktı; Rev6 A3 · K4: iki gelişim yuvası)");
            string[] jobs = { "tek", "emp", "ana", "craft", "cook", "watch" };
            for (int i = 0; i < jobs.Length; i++) Assert.AreEqual(BoardTarget.Pocket(jobs[i]), order[i], "Tab " + i);
            Assert.AreEqual(BoardTarget.Bosta(), order[6]);
            Assert.AreEqual(BoardTarget.Order(), order[7]);
            Assert.AreEqual(BoardTarget.Store(), order[8]);
            Assert.AreEqual(BoardTarget.Pocket(Corrigible.Core.PlanningBoardData.DevelopMove), order[9], "depodan sonra HAREKET +1");
            Assert.AreEqual(BoardTarget.Pocket(Corrigible.Core.PlanningBoardData.DevelopHp), order[10], "sonra CAN +1");
            Assert.AreEqual(BoardTarget.Hurda(), order[11]);
            // Kapalı GÖZETİM Tab sırasında atlanır; öteki hedefler her zaman açık
            Assert.IsFalse(BoardDragController.TargetOpen(BoardTarget.Pocket("watch"), false));
            Assert.IsTrue(BoardDragController.TargetOpen(BoardTarget.Pocket("watch"), true));
            foreach (var t in order.Where(t => !t.Equals(BoardTarget.Pocket("watch"))))
                Assert.IsTrue(BoardDragController.TargetOpen(t, false), t.ToString());

            // Tasarımda saat yönü artı (kişi +3°, desteden alınan −3°, eşya −4°); Unity'de (kamera −z'den bakar) işaret ters
            Assert.That(BoardDragController.HeldTiltFor(BoardCardKind.Person, false), Is.EqualTo(-3f).Within(1e-4f), "kişi");
            Assert.That(BoardDragController.HeldTiltFor(BoardCardKind.Person, true), Is.EqualTo(3f).Within(1e-4f), "desteden alınan");
            Assert.That(BoardDragController.HeldTiltFor(BoardCardKind.Item, false), Is.EqualTo(4f).Within(1e-4f), "eşya");
            Assert.That(BoardDragController.HeldTiltFor(BoardCardKind.Recipe, false), Is.EqualTo(-6f).Within(1e-4f), "tarif: görselde saat yönünde 6° (R18b)");
            Assert.IsFalse(BoardDragController.UsesColliderTargets(BoardCardKind.Recipe), "tarif kartının hedefi yalnız yüz düzleminden");

            // Fiş yeri: iç taraf ızgaraya oturtulmaz, kenar içeri itilir
            var inputs = BoardLayout.Inputs;
            var inside = inputs.center + new Vector2(3.3f, -2.7f);
            Assert.AreEqual(inside, BoardDragController.ClampToInputs(inside), "iç nokta olduğu gibi");
            var outside = BoardDragController.ClampToInputs(new Vector2(inputs.xMax + 40, inputs.yMin - 40));
            Assert.That(outside.x, Is.EqualTo(inputs.xMax).Within(1e-4f));
            Assert.That(outside.y, Is.EqualTo(inputs.yMin).Within(1e-4f));

            Assert.IsTrue(BoardDragController.TargetRectMm(BoardTarget.Store(), out var store));
            Assert.AreEqual(BoardLayout.Depot, store, "DEPO çerçevesi = depo bandı");
            Assert.IsFalse(BoardDragController.TargetRectMm(BoardTarget.Pocket("train"), out _), "EĞİTİM cebinin çerçevesi yok");
            Assert.IsTrue(BoardDragController.TargetRectMm(BoardTarget.Pocket(Corrigible.Core.PlanningBoardData.DevelopHp), out var develop));
            Assert.AreEqual(BoardLayout.Pocket(Corrigible.Core.PlanningBoardData.DevelopHp), develop, "gelişim yuvasının çerçevesi kâğıt panel");
            Assert.IsFalse(BoardDragController.TargetRectMm(BoardTarget.Hurda(), out _), "hurda çerçevesi pano yüzünde değil (ön yüz 75 mm önde)");
        }
    }
}
