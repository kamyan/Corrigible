using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskına giriş geçişi (Docs/UI_Rev6/SonSalter_BaskinGecisi): zaman çizelgesinin sonu baskın kamerasının karesi, HAT AÇILIYOR'un kutuları yüklemeyi
    /// geçmez, telsiz raporunun cümleleri gerçek tahtadan (Türkçe ve İngilizce), tahtanın çizimi, giriş durumu, sahne bağlantıları ve gölgelendirici.
    /// </summary>
    public class CrtRevealTests
    {
        GameObject root;
        LiveRaidDataSource source;
        DeskLang lang;

        [SetUp]
        public void Remember()
        {
            lang = DeskLoc.Instance.Lang;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
        }

        [TearDown]
        public void Close()
        {
            if (root != null) Object.DestroyImmediate(root);
            root = null;
            RaidIntro.End();
            DeskLoc.Instance.SetLanguage(lang);
        }

        Baskin.BState Open(Simulation sim)
        {
            root = new GameObject("Giriş geçişi");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            source.OpenFacilityForValidation(sim);
            Assert.IsNotNull(source.State, "tahta");
            return source.State;
        }

        Baskin.BState OpenAttack()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var B = Open(sim);
            Assert.IsFalse(Baskin.IsDefense(B));
            return B;
        }

        Baskin.BState OpenDefense()
        {
            var sim = FacilitySiegeDeskKit.NewSieged().sim;
            FacilitySiegeDeskKit.Defend(sim);
            var B = Open(sim);
            Assert.IsTrue(Baskin.IsDefense(B), "savunma");
            return B;
        }

        /// <summary>Raporun ilk sayfası: açılış ve makine satırları (sayfa 0 ve 1).</summary>
        static string[] FirstPage(Baskin.BState B)
        {
            var lines = CrtRevealBuilder.Report(B, null, null, out int[] pages);
            return lines.Where((l, i) => pages[i] <= 1).ToArray();
        }

        /// <summary>Tahtanın makinelerini verilenlerle değiştirir (rapor yalnız türü, sayıyı ve yeri okur).</summary>
        static void SetMachines(Baskin.BState B, params (string Type, int X, int Y)[] machines)
        {
            var proto = B.Units.FirstOrDefault(u => u.Side == 'e') ?? B.Units.First().Clone();
            B.Units.RemoveAll(u => u.Side == 'e');
            int id = B.Units.Count == 0 ? 1 : B.Units.Max(u => u.Id) + 1;
            foreach (var m in machines)
            {
                var u = proto.Clone();
                u.Id = id++;
                u.Side = 'e';
                u.Type = m.Type;
                u.X = m.X;
                u.Y = m.Y;
                u.Dead = u.Out = u.Cab = false;
                u.Slot = -1;
                u.Intent = null;
                B.Units.Add(u);
            }
        }

        // ---------- zaman çizelgesi ----------

        [Test]
        public void Timeline_EndIsTheRaidCameraFrame()
        {
            const float End = CrtRevealTimeline.End;
            Assert.AreEqual(1f, CrtRevealTimeline.Scale(End), 1e-5f, "Scale(End) = 1");
            Assert.AreEqual(0f, CrtRevealTimeline.Slide(End), 1e-5f, "Slide(End) = 0");
            Assert.AreEqual(1.16f, CrtRevealTimeline.Colour(End), 1e-5f, "Colour(End) = 1,16");
            Assert.AreEqual(1f, CrtRevealTimeline.Flat(End), 1e-5f);
            Assert.AreEqual(0f, CrtRevealTimeline.Flash(End));
            Assert.Less(Vector2.Distance(new Vector2(960, 540), CrtRevealTimeline.Center(End)), 1e-3f);
            var p = new Vector2(1500, 200);
            Assert.Less(Vector2.Distance(p, CrtRevealTimeline.Place(p, End)), 1e-3f, "sonda çizim yerinden oynamaz");
            // Raporda tahta sağda, 0,744 ölçekte
            Assert.AreEqual(1f, CrtRevealTimeline.Slide(2f), 1e-5f);
            Assert.AreEqual(0.744f, CrtRevealTimeline.Scale(2f), 1e-4f);
            Assert.AreEqual(0f, CrtRevealTimeline.Slide(0f));
            Assert.AreEqual(1f, CrtRevealTimeline.GridSettle(0.8f), 1e-5f, "ızgara 0,8 sn'de canlı kameraya oturur");
        }

        [Test]
        public void Timeline_Report_Scan_Boxes_Veil()
        {
            float start = CrtRevealTimeline.FirstLine;
            Assert.AreEqual(0, CrtRevealTimeline.Typed(start, 10, start - 0.01f));
            Assert.AreEqual(1, CrtRevealTimeline.Typed(start, 10, start));
            Assert.AreEqual(1 + 28, CrtRevealTimeline.Typed(start, 99, start + 1.01f), "saniyede 28 harf");
            Assert.AreEqual(10, CrtRevealTimeline.Typed(start, 10, start + 5f));
            Assert.AreEqual(0f, CrtRevealTimeline.Voice(start, 10, start - 0.1f));
            Assert.Greater(CrtRevealTimeline.Voice(start, 10, start + 0.1f), 0.9f, "satır okunurken ses");
            Assert.AreEqual(0f, CrtRevealTimeline.Voice(start, 10, start + 10 / 28f + 0.3f), "satır bitince ses söner");
            Assert.AreEqual(-1000f, CrtRevealTimeline.ScanY(CrtRevealTimeline.ReportEnd - 0.01f), "taramadan önce çizgi yok");
            Assert.AreEqual(0, CrtRevealTimeline.Boxes(CrtRevealTimeline.ReportEnd - 0.01f));
            Assert.AreEqual(23, CrtRevealTimeline.Boxes(4.958f));
            Assert.Less(CrtRevealTimeline.Veil(0f), 0f, "perde açılışta kapalı");
            Assert.Greater(CrtRevealTimeline.Veil(0.27f), 1f, "0,27 sn'de eski katman örtülü");
            Assert.AreEqual(0.361f, (CrtRevealTimeline.End - CrtRevealTimeline.GrowStart) / CrtRevealTimeline.SkipSpeed, 0.001f, "atlanınca tahta 0,36 sn'de oturur");
        }

        /// <summary>Linear renk uzayında saydam çizimin rengi düzeltilir: siyah zeminde ekran değeri gri × alfa (hedef karelerin harmanlaması).</summary>
        [Test]
        public void Shade_MatchesDisplaySpaceBlending()
        {
            Assume.That(QualitySettings.activeColorSpace == ColorSpace.Linear, "proje Linear");
            foreach (float grey in new[] { 122f, 209f, 249f })
            foreach (float alpha in new[] { 0.004f, 0.1f, 0.5f, 0.9f })
            {
                // uGUI köşe rengini doğrusala çevirir, sRGB dokuya doğrusal harmanlar
                float linear = Mathf.GammaToLinearSpace(CrtBoardDrawing.Shade(grey, alpha) / 255f) * alpha;
                Assert.AreEqual(grey / 255f * alpha, Mathf.LinearToGammaSpace(linear), 1e-3f, grey + " × " + alpha);
            }
            Assert.AreEqual(249f, CrtBoardDrawing.Shade(249, 1));
            Assert.AreEqual(249f, CrtBoardDrawing.Shade(249, 0));
        }

        [Test]
        public void HatAciliyor_BoxesNeverPassTheLoad()
        {
            Assert.AreEqual(0, CrtTransition.LoadedBoxes(0, 10));
            Assert.AreEqual(5, CrtTransition.LoadedBoxes(0.46f, 10));
            Assert.AreEqual(9, CrtTransition.LoadedBoxes(0.89f, 10));
            Assert.AreEqual(10, CrtTransition.LoadedBoxes(0.9f, 10), "etkinleşmeyi bekleyen yükleme 0,9'da durur: hepsi dolu");
            Assert.AreEqual(10, CrtTransition.LoadedBoxes(1, 10));
        }

        [Test]
        public void RaidIntro_HoldsInputAndHud_UntilEnded()
        {
            int ended = 0;
            void Count() => ended++;
            RaidIntro.Ended += Count;
            try
            {
                Assert.IsFalse(RaidIntro.Playing);
                Assert.AreEqual(1f, RaidIntro.HudAlpha, "geçişsiz açılışta HUD ilk kareden görünür");
                RaidIntro.Begin();
                Assert.IsTrue(RaidIntro.Playing);
                Assert.AreEqual(0f, RaidIntro.HudAlpha);
                RaidIntro.SetHud(0.5f);
                Assert.AreEqual(0.5f, RaidIntro.HudAlpha);
                RaidIntro.End();
                RaidIntro.End();
                Assert.IsFalse(RaidIntro.Playing);
                Assert.AreEqual(1f, RaidIntro.HudAlpha);
                Assert.AreEqual(1, ended);
            }
            finally { RaidIntro.Ended -= Count; }
        }

        // ---------- telsiz raporu ----------

        /// <summary>
        /// Geliştirici: her satır yazılıp bittikten sonra beklenir (23 Aralık 2026 akşamı 1,5 sn, 24 Aralık'tan beri 1 sn), son satırın beklemesinden sonra kesme. Rapor
        /// uzadığı kadar çizelge <see cref="CrtRevealTimeline.Hold"/>'da bekler; kesmeye hazırlık ve sonrası fragmandaki sürelerle oynar.
        /// </summary>
        [Test]
        public void Schedule_EachLineWaitsAfterItIsTyped_TheRestKeepsItsTiming()
        {
            var at = new CrtRevealSchedule(new[] { 10, 19, 17, 17 });
            Assert.AreEqual(4, at.Count);
            Assert.AreEqual(CrtRevealTimeline.FirstLine, at.LineStart(0), 1e-5f, "ilk satır fragmandaki anda");
            for (int i = 0; i < at.Count; i++)
            {
                Assert.AreEqual(at.LineStart(i) + (new[] { 10, 19, 17, 17 }[i] - 1) / 28f, at.LineEnd(i), 1e-4f, "saniyede 28 harf; son harfin göründüğü an");
                Assert.AreEqual(new[] { 10, 19, 17, 17 }[i] - 1, at.Typed(i, new[] { 10, 19, 17, 17 }[i], at.LineEnd(i) - 0.002f), "son harf satırın sonunda gelir");
                Assert.AreEqual(new[] { 10, 19, 17, 17 }[i], at.Typed(i, new[] { 10, 19, 17, 17 }[i], at.LineEnd(i)), "satır sonunda bütün harfler");
                Assert.AreEqual(0, at.Typed(i, 19, at.LineStart(i) - 0.01f), "satır zamanından önce yazılmaz");
                Assert.AreEqual(0f, at.Voice(i, new[] { 10, 19, 17, 17 }[i], at.LineEnd(i) + 0.4f), "beklemede ses yok");
                float next = i + 1 < at.Count ? at.LineStart(i + 1) : at.ReportEnd;
                Assert.AreEqual(CrtRevealTimeline.LinePause, next - at.LineEnd(i), 1e-4f, "satırdan sonra yarım saniye");
            }
            Assert.AreEqual(at.ReportEnd - CrtRevealTimeline.ReportEnd, at.Stretch, 1e-4f);
            Assert.Greater(at.Stretch, 0f);
            // Kesmeden sonrası aynı sürelerle
            Assert.AreEqual(CrtRevealTimeline.GrowStart - CrtRevealTimeline.ReportEnd, at.GrowStart - at.ReportEnd, 1e-4f);
            Assert.AreEqual(CrtRevealTimeline.End - CrtRevealTimeline.ReportEnd, at.End - at.ReportEnd, 1e-4f);
            Assert.AreEqual(CrtRevealTimeline.HudEnd - CrtRevealTimeline.End, at.HudEnd - at.End, 1e-4f);
            // Çizelge saati: bekleme anına dek aynı, beklemede durur, sonra kayık; ters çevirme tutarlı ve geri gitmez
            Assert.AreEqual(1.2f, at.Canon(1.2f), 1e-6f);
            Assert.AreEqual(CrtRevealTimeline.Hold, at.Canon(CrtRevealTimeline.Hold + at.Stretch * 0.5f), 1e-6f, "rapor uzarken çizelge bekler");
            Assert.AreEqual(CrtRevealTimeline.End, at.Canon(at.End), 1e-4f);
            float last = -1;
            for (float t = 0; t < at.HudEnd + 0.5f; t += 0.01f)
            {
                float c = at.Canon(t);
                Assert.GreaterOrEqual(c, last - 1e-6f, "geri gitmez: " + t);
                last = c;
            }
            foreach (float c in new[] { 0.3f, 2.2f, 2.9f, CrtRevealTimeline.ReportEnd, 4.2f, CrtRevealTimeline.End }) Assert.AreEqual(c, at.Canon(at.Real(c)), 1e-4f, "ters: " + c);
            // Bekleme anına dek çizelgede yalnız fragmanın açılışı var: duvarlar, kapı ve eksenler bitmiş (istasyonlar ve hedef satırlarıyla,
            // gerçek saatle belirir), kesmeye hazırlık başlamamış
            Assert.AreEqual(1f, CrtRevealTimeline.GridSettle(CrtRevealTimeline.Hold), 1e-5f);
            Assert.AreEqual(1f, CrtRevealTimeline.Column(CrtRevealTimeline.Hold), 1e-3f, "sol sütun açık");
            Assert.AreEqual(-1000f, CrtRevealTimeline.ScanY(CrtRevealTimeline.Hold));
            Assert.IsFalse(CrtRevealTimeline.Glitch(CrtRevealTimeline.Hold));
            Assert.Less(CrtRevealTimeline.Hold, 2.89f, "kesmeye hazırlığın ilk sesinden önce");
            Assert.GreaterOrEqual(CrtRevealTimeline.Hold, 1.083f + 2 * (Baskin.N - 1) * 0.075f, "duvarlar, kapı ve eksenler çizilmiş (en derin duvar)");
            Assert.AreEqual(.5f, CrtRevealTimeline.LinePause, "geliştirici (25 Aralık 2026): satırlar arası 0,5 sn");
            Assert.AreEqual(4, at.Slots, "sayfasız çizelgede her satır kalır");
            for (int i = 0; i < at.Count; i++)
            {
                Assert.AreEqual(i, at.Slot(i));
                Assert.IsTrue(float.IsPositiveInfinity(at.ClearAt(i)), "sayfasız satır silinmez");
                Assert.AreEqual(1f, at.Fade(i, at.ReportEnd));
            }
            Assert.AreEqual(0, at.Clears.Count);
            Assert.AreEqual(-1, at.CursorLine(at.LineStart(0) - 0.01f, out _), "ilk satırdan önce imleç yok");
            Assert.AreEqual(3, at.CursorLine(at.ReportEnd - 0.01f, out bool end), "son satırın beklemesinde imleç onun sonunda");
            Assert.IsFalse(end);
            // Satırsız çizelge fragmanınki
            var none = new CrtRevealSchedule(new int[0]);
            Assert.AreEqual(0f, none.Stretch);
            Assert.AreEqual(CrtRevealTimeline.End, none.End, 1e-6f);
            Assert.AreEqual(2, CrtRevealSchedule.For(new[] { "Abc", "Defgh" }).Count);
            var named = CrtRevealSchedule.For(new[] { "Kapıdayız.", "İki güvenlik dronu." });
            Assert.AreEqual(named.LineStart(0) + 9 / 28f, named.LineEnd(0), 1e-4f, "harf sayısı dizginin uzunluğu");
        }

        /// <summary>
        /// Geliştirici (24 Aralık 2026): robotlar gösterilince robot satırları silinir, istasyon satırları başlar; onlar silinince hedefin
        /// satırı. Açılış üstte kalır; yeni sayfa önceki sayfanın beklemesinin sonunda, kısa bir boşluktan sonra başlar.
        /// </summary>
        [Test]
        public void Schedule_Pages_ClearTheRobotLines_TheOpeningStays()
        {
            int[] lengths = { 10, 19, 17, 17, 16, 16, 13 }, pages = { 0, 1, 1, 2, 2, 2, 3 };
            var at = new CrtRevealSchedule(lengths, pages);
            Assert.AreEqual(4, at.Slots, "açılış ve en kalabalık sayfanın üç satırı");
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 1, 2, 3, 1 }, Enumerable.Range(0, at.Count).Select(at.Slot).ToArray(), "sayfanın satırları açılışın altından");
            CollectionAssert.AreEqual(pages, Enumerable.Range(0, at.Count).Select(at.Page).ToArray());
            float robots = at.LineEnd(2) + CrtRevealTimeline.LinePause, stations = at.LineEnd(5) + CrtRevealTimeline.LinePause;
            Assert.IsTrue(float.IsPositiveInfinity(at.ClearAt(0)), "açılış silinmez");
            Assert.AreEqual(robots, at.ClearAt(1), 1e-4f, "robot satırları son robot satırının beklemesinden sonra silinir");
            Assert.AreEqual(robots, at.ClearAt(2), 1e-4f);
            Assert.AreEqual(robots + CrtRevealTimeline.PageGap, at.LineStart(3), 1e-4f, "istasyon satırları kısa bir boşluktan sonra");
            for (int i = 3; i <= 5; i++) Assert.AreEqual(stations, at.ClearAt(i), 1e-4f, "istasyon satırları birlikte silinir");
            Assert.AreEqual(stations + CrtRevealTimeline.PageGap, at.LineStart(6), 1e-4f, "hedefin satırı");
            Assert.IsTrue(float.IsPositiveInfinity(at.ClearAt(6)), "son sayfa kesmeyle kapanır");
            CollectionAssert.AreEqual(new[] { robots, stations }, at.Clears.ToArray());
            Assert.AreEqual(CrtRevealTimeline.LinePause, at.LineStart(2) - at.LineEnd(1), 1e-4f, "sayfa içinde yarım saniye");
            Assert.AreEqual(CrtRevealTimeline.LinePause, at.LineStart(4) - at.LineEnd(3), 1e-4f);
            Assert.AreEqual(at.LineEnd(6) + CrtRevealTimeline.LinePause, at.ReportEnd, 1e-4f, "kesme son satırın beklemesinden sonra");
            Assert.IsTrue(at.Shown(1, robots - 0.01f) && !at.Shown(1, robots) && !at.Shown(1, at.LineStart(3)), "robot satırı silindi");
            Assert.IsTrue(at.Shown(0, robots) && at.Shown(0, at.LineStart(6)), "açılış kalır");
            Assert.IsFalse(at.Shown(3, robots + 0.1f), "boşlukta yeni satır yok");
            Assert.AreEqual(1f, at.Fade(1, robots - CrtRevealTimeline.ClearFade - 0.001f), 1e-5f);
            Assert.Less(at.Fade(1, robots - 0.005f), 0.1f, "silinmeden önce söner");
            Assert.AreEqual(1f, at.Fade(0, robots), "açılış sönmez");
            // İmleç: satır sönerken yok, sayfa arasında yeni sayfanın ilk satırının başında; robotlar başladıktan sonra açılışa dönmez
            bool start;
            Assert.AreEqual(2, at.CursorLine(robots - CrtRevealTimeline.ClearFade - 0.01f, out start), "beklemede son robot satırının sonunda");
            Assert.IsFalse(start);
            Assert.AreEqual(-1, at.CursorLine(robots - 0.05f, out _), "satır sönerken imleç yok");
            Assert.AreEqual(3, at.CursorLine(robots + 0.1f, out start), "boşlukta istasyon satırının başında");
            Assert.IsTrue(start);
            Assert.AreEqual(3, at.CursorLine(at.LineStart(3) + 0.01f, out start));
            Assert.IsFalse(start);
            Assert.AreEqual(6, at.CursorLine(stations + 0.1f, out start), "boşlukta hedef satırının başında");
            Assert.IsTrue(start);
            for (float t = at.LineStart(1); t < at.ReportEnd; t += 0.01f)
                Assert.AreNotEqual(0, at.CursorLine(t, out _), "imleç açılışa geri çıkmaz: " + t);
            // Sayfa geri gelse de silinmiş satır yeniden açılmaz
            var odd = new CrtRevealSchedule(new[] { 5, 5, 5, 5, 5 }, new[] { 0, 1, 2, 1, 2 });
            Assert.AreEqual(odd.Clears[0], odd.ClearAt(1), 1e-5f, "ilk silinme yerinde kalır");
            Assert.AreEqual(3, odd.Clears.Count);
            // Makinelerin belirmesi (satır sonundan en çok 0,12 + 0,2 + 0,167 sn) sayfa silinmeden biter
            Assert.Less(CrtRevealTimeline.TokenLag + CrtRevealTimeline.TokenSpan + 0.167f, CrtRevealTimeline.LinePause, "robotlar silinmeden önce belirmiş");
            // Sesler: her satırın başında, sayfa silinirken kısık bir Click
            var cues = SiginakCrt.Cues(at);
            foreach (float c in at.Clears)
                Assert.IsTrue(cues.Any(q => q.Cue == Corrigible.Game.Audio.Cue.Click && Mathf.Abs(q.At - (c - CrtRevealTimeline.ClearFade)) < 1e-4f), "silinme sesi");
            Assert.AreEqual(at.Count, cues.Count(q => q.Cue == Corrigible.Game.Audio.Cue.TeamRadio || q.Cue == Corrigible.Game.Audio.Cue.RadioReport || q.Cue == Corrigible.Game.Audio.Cue.RadioSend));
            var named = CrtRevealSchedule.For(new[] { "Kapıdayız.", "Bir güvenlik dronu.", "Birinci istasyon." }, new[] { 0, 1, 2 });
            Assert.AreEqual(2, named.Slots);
            Assert.AreEqual(1, named.Slot(2));
        }

        /// <summary>Üç satıra dek tasarımdaki yerler; dördüncü satır 640'ta, ses dalgası onun 141 px altına iner (geliştirici: sığmazsa aşağı al).</summary>
        [Test]
        public void Layout_WaveMovesBelowTheFourthLine()
        {
            CollectionAssert.AreEqual(new[] { 409f, 486f, 563f }, Enumerable.Range(0, 3).Select(i => CrtRadioPanel.LineYOf(i, 3)).ToArray(), "gecis.json › yazilar.satir.y");
            Assert.AreEqual(CrtRadioPanel.WaveY, CrtRadioPanel.WaveYFor(3), "üç satırda dalga tasarımdaki yerinde (704)");
            Assert.AreEqual(CrtRadioPanel.WaveY, CrtRadioPanel.WaveYFor(2));
            Assert.AreEqual(640f, CrtRadioPanel.LineYOf(3, 4), 1e-4f);
            Assert.AreEqual(781f, CrtRadioPanel.WaveYFor(4), 1e-4f, "dört satırda dalga son satırın 141 px altında");
            for (int n = 2; n <= 6; n++)
            {
                float lastLine = CrtRadioPanel.LineYOf(n - 1, n), wave = CrtRadioPanel.WaveYFor(n);
                Assert.LessOrEqual(lastLine, CrtRadioPanel.LastLineMaxY + 1e-3f, n + " satır");
                Assert.Greater(wave - CrtRadioPanel.WaveHeight, lastLine + 40, n + " satır: dalganın tepesi son satırın altında");
                Assert.Less(wave + CrtRadioPanel.WaveHeight, 900, n + " satır: dalga künyeye inmez");
                float step = CrtRadioPanel.LineYOf(1, n) - CrtRadioPanel.LineYOf(0, n);
                Assert.AreEqual(n <= 4 ? 77f : (640f - 409f) / (n - 1), step, 1e-3f, n + " satır aralığı (dörde dek 77 px)");
            }
        }

        /// <summary>Her satırın başında Click ve telsiz: ilk satır ekip, son satır gönderme, aradakiler rapor; sonrakiler çizelgeden kayık.</summary>
        [Test]
        public void Cues_FollowTheLines()
        {
            var at = new CrtRevealSchedule(new[] { 10, 19, 17, 17 });
            var cues = SiginakCrt.Cues(at);
            Assert.AreEqual(cues.OrderBy(c => c.At).Select(c => c.At).ToArray(), cues.Select(c => c.At).ToArray(), "sıralı");
            var voices = cues.Where(c => c.Cue == Corrigible.Game.Audio.Cue.TeamRadio || c.Cue == Corrigible.Game.Audio.Cue.RadioReport || c.Cue == Corrigible.Game.Audio.Cue.RadioSend).ToList();
            CollectionAssert.AreEqual(new[] { Corrigible.Game.Audio.Cue.TeamRadio, Corrigible.Game.Audio.Cue.RadioReport, Corrigible.Game.Audio.Cue.RadioReport, Corrigible.Game.Audio.Cue.RadioSend },
                voices.Select(c => c.Cue).ToArray());
            for (int i = 0; i < at.Count; i++)
            {
                Assert.AreEqual(at.LineStart(i) - 0.06f, voices[i].At, 1e-4f, "satırın sesi");
                Assert.IsTrue(cues.Any(c => c.Cue == Corrigible.Game.Audio.Cue.Click && Mathf.Abs(c.At - (at.LineStart(i) - 0.1f)) < 1e-4f), "satırın Click'i");
            }
            Assert.AreEqual(5.57f + at.Stretch, cues.Single(c => c.Cue == Corrigible.Game.Audio.Cue.PinDrop).At, 1e-4f, "renk gelirken PinDrop");
            Assert.Greater(cues.Single(c => c.Cue == Corrigible.Game.Audio.Cue.SelectorClunk).At, at.LineEnd(at.Count - 1), "kesmeye hazırlık son satırdan sonra");
            Assert.Less(cues.Single(c => c.Cue == Corrigible.Game.Audio.Cue.SelectorClunk).At, at.ReportEnd);
        }

        [Test]
        public void Report_Attack_TwoTypes_SecondTypeIsTheThirdLine()
        {
            var B = OpenAttack();
            SetMachines(B, ("bakim", 4, 6), ("dron", 5, 2), ("dron", 2, 2));
            var appear = new List<(Baskin.Unit Unit, int Line)>();
            var lines = CrtRevealBuilder.Report(B, appear);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "İki güvenlik dronu.", "Bir bakım robotu." }, lines.Take(3).ToArray(), "türler tahtadaki sırayla (satır satır)");
            Assert.AreEqual(new[] { 1, 1, 2 }, appear.Select(a => a.Line).ToArray());
            Assert.AreEqual(new[] { 2, 5, 4 }, appear.Select(a => a.Unit.X).ToArray(), "makineler adı okununca, soldan sağa");
        }

        /// <summary>Geliştirici (23 Aralık 2026 akşamı): "N makine daha" yok, her makine türü ayrı satırda; türler tahtadaki ilk görünüşlerine göre.</summary>
        [Test]
        public void Report_EveryType_HasItsOwnLine_InBoardOrder()
        {
            var B = OpenAttack();
            SetMachines(B, ("bakim", 0, 1), ("dron", 3, 2), ("havan", 1, 3), ("dron", 6, 4), ("alev", 2, 5));
            var appear = new List<(Baskin.Unit Unit, int Line)>();
            CrtRevealBuilder.Report(B, appear);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Bir bakım robotu.", "İki güvenlik dronu.", "Bir havan robotu.", "Bir alev robotu." }, FirstPage(B));
            Assert.AreEqual(new[] { 1, 2, 2, 3, 4 }, appear.Select(a => a.Line).ToArray(), "her türün makineleri kendi satırında");
            Assert.AreEqual(new[] { "bakim", "dron", "dron", "havan", "alev" }, appear.Select(a => a.Unit.Type).ToArray());
            SetMachines(B, ("havan", 0, 6), ("bakim", 0, 1), ("dron", 0, 3));
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Bir bakım robotu.", "Bir güvenlik dronu.", "Bir havan robotu." }, FirstPage(B));
            SetMachines(B, ("dron", 0, 1));
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Bir güvenlik dronu." }, FirstPage(B), "tek tür: \"İstasyonlar açık.\" yok, istasyonlar kendi sayfasında");
            SetMachines(B, ("dron", 0, 1), ("bakim", 2, 2), ("havan", 3, 3), ("dron", 5, 5), ("dron", 6, 6), ("bakim", 1, 7), ("havan", 4, 7));
            var lines = FirstPage(B);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Üç güvenlik dronu.", "İki bakım robotu.", "İki havan robotu." }, lines, "yedi makine, üç tür: dört satır");
            Assert.IsFalse(lines.Any(l => l.Contains("daha")), "\"makine daha\" yok");
        }

        [Test]
        public void Report_NoMachines()
        {
            var B = OpenAttack();
            SetMachines(B);
            Assert.AreEqual(3, Baskin.Stations(B).Count, "odada üç istasyon");
            var lines = CrtRevealBuilder.Report(B, null, null, out int[] pages);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Makine yok.", "Birinci istasyon.", "İkinci istasyon.", "Üçüncü istasyon.", "Kasa içeride." }, lines);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 2, 2, 3 }, pages);
        }

        /// <summary>
        /// Geliştirici (24 Aralık 2026): robotlardan sonra istasyonların yeri (her istasyon ayrı satırda, tahtadaki sırayla), sonra görevin
        /// hedefi: ikmalde kasa, sunucu görevinde sunucu, son bölgede çekirdek. Açılış her sayfada üstte.
        /// </summary>
        [Test]
        public void Report_Pages_RobotsThenStationsThenTheTarget()
        {
            var B = OpenAttack();
            Assert.IsTrue(Baskin.IsLoot(B), "ilk sektör ikmal");
            SetMachines(B, ("bakim", 4, 6), ("dron", 5, 2), ("dron", 2, 2));
            var appear = new List<(Baskin.Unit Unit, int Line)>();
            var spots = new List<CrtRevealBuilder.Spot>();
            var lines = CrtRevealBuilder.Report(B, appear, spots, out int[] pages);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "İki güvenlik dronu.", "Bir bakım robotu.", "Birinci istasyon.", "İkinci istasyon.", "Üçüncü istasyon.", "Kasa içeride." }, lines);
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2, 2, 2, 3 }, pages);
            var stations = Baskin.Stations(B);
            var targets = CrtRevealBuilder.Targets(B);
            Assert.AreEqual(1, targets.Count, "tek kasa");
            Assert.IsTrue(Baskin.IsTarget(Baskin.CellAt(B, targets[0].X, targets[0].Y).O.K));
            Assert.AreEqual(stations.Count + targets.Count, spots.Count);
            for (int i = 0; i < stations.Count; i++)
                Assert.AreEqual((stations[i].X, stations[i].Y, 3 + i), (spots[i].X, spots[i].Y, spots[i].Line), "istasyon kendi satırında, tahtadaki sırayla");
            Assert.AreEqual((targets[0].X, targets[0].Y, 6), (spots[3].X, spots[3].Y, spots[3].Line), "hedef son satırda");
            Assert.IsTrue(appear.All(a => a.Line == 1 || a.Line == 2), "makineler ilk sayfada");

            // Sunucu görevi: hedef sunucu; son bölgenin odasında çekirdek
            B.Params.MissionKind = "server";
            Assert.AreEqual("Sunucu içeride.", CrtRevealBuilder.Report(B).Last());
            var serverAppear = new List<(Baskin.Unit Unit, int Line)>();
            var serverSpots = new List<CrtRevealBuilder.Spot>();
            var serverLines = CrtRevealBuilder.Report(B, serverAppear, serverSpots, out int[] serverPages);
            var serverAt = CrtRevealSchedule.For(serverLines, serverPages);
            var server = new CrtBoardData();
            CrtRevealBuilder.FillBoard(server, B, serverAppear, true, serverAt, serverSpots);
            var serverItem = server.Items.Single(i => i.X == targets[0].X && i.Y == targets[0].Y);
            Assert.AreEqual(CrtBoardData.Shape.Block, serverItem.Shape, "sunucu kutu");
            Assert.AreEqual(serverAt.LineEnd(6) + CrtRevealTimeline.TokenLag, serverItem.At, 1e-4f, "sunucu kendi satırı yazılınca");
            var cell = Baskin.CellAt(B, targets[0].X, targets[0].Y);
            string kind = cell.O.K;
            cell.O.K = "core";
            Assert.AreEqual("Çekirdek içeride.", CrtRevealBuilder.Report(B).Last());
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual("The core is inside.", CrtRevealBuilder.Report(B).Last());
            cell.O.K = kind;
            Assert.AreEqual("The server is inside.", CrtRevealBuilder.Report(B).Last());
            B.Params.MissionKind = "loot";
            Assert.AreEqual("The crate is inside.", CrtRevealBuilder.Report(B).Last());
            CollectionAssert.AreEqual(new[] { "Station one.", "Station two.", "Station three.", "Station four.", "Station five.", "Station six.", "Station 7." },
                Enumerable.Range(1, 7).Select(CrtRevealBuilder.StationLine).ToArray());
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            CollectionAssert.AreEqual(new[] { "Birinci istasyon.", "İkinci istasyon.", "Üçüncü istasyon.", "Dördüncü istasyon.", "Beşinci istasyon.", "Altıncı istasyon.", "7. istasyon." },
                Enumerable.Range(1, 7).Select(CrtRevealBuilder.StationLine).ToArray());

            // Hedefsiz tahta (kasa açılmış): hedef sayfası yok
            cell.O = null;
            lines = CrtRevealBuilder.Report(B, null, null, out pages);
            Assert.AreEqual("Üçüncü istasyon.", lines.Last());
            Assert.AreEqual(2, pages.Max());
        }

        [Test]
        public void Report_Defense_FirstTurnWithoutMachines_NamesTheWave()
        {
            var B = OpenDefense();
            SetMachines(B);
            var wave = FacilityDefenseRaidText.NextWave(B);
            var lines = CrtRevealBuilder.Report(B, null, null, out int[] pages);
            Assert.AreEqual("Mevzideyiz.", lines[0]);
            Assert.AreEqual("Makine yok.", lines[1]);
            if (wave != null) Assert.AreEqual("Dalga " + wave.Arrive + ". turda.", lines[2]);
            int first = wave != null ? 3 : 2;
            var stations = Baskin.Stations(B);
            Assert.Greater(stations.Count, 0);
            CollectionAssert.AreEqual(Enumerable.Range(1, stations.Count).Select(CrtRevealBuilder.StationLine).ToArray(), lines.Skip(first).ToArray(),
                "savunmada istasyonlardan sonra hedef sayfası yok");
            Assert.AreEqual(0, CrtRevealBuilder.Targets(B).Count, "savunmada görev hedefi yok");
            Assert.AreEqual(2, pages.Max());
        }

        [Test]
        public void Report_English_UsesTheGameNamesAndPlurals()
        {
            var B = OpenAttack();
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            SetMachines(B, ("dron", 1, 1), ("dron", 2, 1), ("bakim", 3, 5));
            CollectionAssert.AreEqual(new[] { "At the gate.", "Two security drones.", "One maintenance robot." }, FirstPage(B));
            SetMachines(B, ("dron", 1, 1), ("bakim", 2, 2), ("havan", 3, 3));
            var three = FirstPage(B);
            CollectionAssert.AreEqual(new[] { "At the gate.", "One security drone.", "One maintenance robot.", "One mortar bot." }, three);
            Assert.IsFalse(three.Any(l => l.Contains("more")), "\"Two more.\" yok");
            SetMachines(B);
            CollectionAssert.AreEqual(new[] { "At the gate.", "No machines.", "Station one.", "Station two.", "Station three.", "The crate is inside." }, CrtRevealBuilder.Report(B));
        }

        [Test]
        public void Numbers_AreWordsUpToEight()
        {
            CollectionAssert.AreEqual(new[] { "Bir", "İki", "Üç", "Dört", "Beş", "Altı", "Yedi", "Sekiz", "9" }, Enumerable.Range(1, 9).Select(CrtRevealBuilder.Number).ToArray());
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            CollectionAssert.AreEqual(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "9" }, Enumerable.Range(1, 9).Select(CrtRevealBuilder.Number).ToArray());
        }

        /// <summary>Her makine türünün tekil ve çoğul cümlesi var ve çevrili; tahtadaki harf raporda geçen adın ilk harfi.</summary>
        [Test]
        public void EveryMachineType_HasBothSentences_AndItsLetter()
        {
            var machines = Baskin.UnitTypes.Values.Where(t => t.Side == 'e').Select(t => t.Id).ToList();
            CollectionAssert.IsSubsetOf(machines, CrtRevealBuilder.ReportedTypes.ToList(), "yeni makine türüne rapor cümlesi ekle");
            var turkish = new System.Text.RegularExpressions.Regex("[ğüşıöçĞÜŞİÖÇ]");
            foreach (var type in machines)
            {
                string one = CrtRevealBuilder.Sentence(type, 1), many = CrtRevealBuilder.Sentence(type, 3);
                StringAssert.StartsWith("Bir ", one, type);
                StringAssert.StartsWith("Üç ", many, type);
                StringAssert.Contains(DeskText.Lower(Baskin.UnitTypes[type].Name, DeskLang.Tr), one, "oyundaki ad: " + type);
            }
            Assert.AreEqual("G", CrtRevealBuilder.MachineLetter("dron"));
            Assert.AreEqual("B", CrtRevealBuilder.MachineLetter("bakim"));
            Assert.AreEqual("İ", CrtRevealBuilder.MachineLetter("itki"));
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            foreach (var type in machines)
            {
                string one = CrtRevealBuilder.Sentence(type, 1), many = CrtRevealBuilder.Sentence(type, 2);
                StringAssert.StartsWith("One ", one, type);
                StringAssert.StartsWith("Two ", many, type);
                Assert.IsFalse(turkish.IsMatch(one + many), "İngilizce: " + one + " / " + many);
                StringAssert.Contains(Baskin.UnitTypes[type].Name.ToLowerInvariant(), one.ToLowerInvariant(), "oyundaki ad: " + type);
            }
            Assert.AreEqual("S", CrtRevealBuilder.MachineLetter("dron"));
            Assert.AreEqual("M", CrtRevealBuilder.MachineLetter("bakim"));
        }

        // ---------- tahtanın çizimi ----------

        [Test]
        public void Board_ItemsTokensAndTimes_FollowTheReport()
        {
            var B = OpenAttack();
            SetMachines(B, ("dron", 1, 1), ("dron", 2, 1), ("dron", 3, 1), ("dron", 4, 1), ("dron", 5, 1), ("bakim", 6, 6));
            var appear = new List<(Baskin.Unit Unit, int Line)>();
            var spots = new List<CrtRevealBuilder.Spot>();
            var lines = CrtRevealBuilder.Report(B, appear, spots, out int[] pages);
            CollectionAssert.AreEqual(new[] { "Kapıdayız.", "Beş güvenlik dronu.", "Bir bakım robotu." }, lines.Take(3).ToArray());
            var at = CrtRevealSchedule.For(lines, pages);
            var data = new CrtBoardData();
            CrtRevealBuilder.FillBoard(data, B, appear, true, at, spots);

            int walls = 0;
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).T == "wall") walls++;
            Assert.AreEqual(walls, data.Items.Count(i => i.Shape == CrtBoardData.Shape.Wall));
            Assert.AreEqual(Baskin.Stations(B).Count, data.Items.Count(i => i.Shape == CrtBoardData.Shape.Station));

            var team = data.Tokens.Where(t => !t.Machine).ToList();
            Assert.AreEqual(Baskin.Alive(B, 'p').Count, team.Count);
            for (int i = 0; i < team.Count; i++) Assert.AreEqual(at.LineEnd(0) + 0.167f * i, team[i].At, 1e-4f, "ekip ilk satır yazılınca, sırayla");

            var machines = data.Tokens.Where(t => t.Machine).ToList();
            Assert.AreEqual(6, machines.Count);
            float start = at.LineEnd(1) + CrtRevealTimeline.TokenLag, step = CrtRevealTimeline.TokenSpan / 4;
            for (int i = 0; i < 5; i++) Assert.AreEqual(start + step * i, machines[i].At, 1e-4f, "satır yazılınca; üçten çok makine 0,55 sn içinde");
            Assert.AreEqual(at.LineEnd(2) + CrtRevealTimeline.TokenLag, machines[5].At, 1e-4f, "3. satırın makinesi o satır yazılınca");
            for (int i = 0; i < 5; i++) Assert.Less(machines[i].At + 0.167f, at.LineStart(2), "2. satırın makineleri 3. satırdan önce belirmiş");
            Assert.Less(machines[5].At + 0.167f, at.ClearAt(2), "son robot satırının makinesi robot satırları silinmeden önce");
            Assert.IsTrue(machines.All(m => m.Letter == "G" || m.Letter == "B"));
            Assert.AreEqual(CrtRevealTimeline.TokenStep, CrtRevealBuilder.TokenStep(3), 1e-5f);

            // İstasyonlar ve hedef kendi satırları yazılınca, dikkat halkasıyla; duvarlar ve öteki nesneler duvarlarla birlikte (At 0)
            Assert.IsTrue(data.Items.Where(i => i.Shape == CrtBoardData.Shape.Wall).All(i => i.At == 0), "duvarlar çizelgeyle yükselir");
            var stations = data.Items.Where(i => i.Shape == CrtBoardData.Shape.Station).ToList();
            for (int i = 0; i < stations.Count; i++)
            {
                int line = 3 + i;
                Assert.AreEqual(CrtRevealBuilder.StationLine(i + 1), lines[line]);
                Assert.AreEqual(at.LineEnd(line) + CrtRevealTimeline.TokenLag, stations[i].At, 1e-4f, (i + 1) + ". istasyon kendi satırı yazılınca");
                Assert.Less(stations[i].At + CrtBoardData.AppearTime, at.LineStart(line + 1), "sonraki satırdan önce belirmiş");
            }
            var target = data.Items.Single(i => i.At > 0 && i.Shape != CrtBoardData.Shape.Station);
            Assert.AreEqual(CrtBoardData.Shape.Crate, target.Shape, "ikmalde kasa");
            Assert.IsTrue(Baskin.IsTarget(Baskin.CellAt(B, target.X, target.Y).O.K));
            Assert.AreEqual(at.LineEnd(lines.Length - 1) + CrtRevealTimeline.TokenLag, target.At, 1e-4f, "hedef son satırı yazılınca");
            Assert.Less(target.At + CrtBoardData.AppearTime, at.ReportEnd, "kesmeden önce yükselmiş");
            Assert.Greater(target.At, at.ClearAt(3), "istasyon satırları silindikten sonra");
            Assert.IsTrue(data.Items.Where(i => i.Shape == CrtBoardData.Shape.Block).All(i => i.At == 0));

            // Satırsız (eski çağrı): istasyonlar fragmandaki anda, hedef duvarlarla
            CrtRevealBuilder.FillBoard(data, B, appear, true, at);
            Assert.IsTrue(data.Items.All(i => i.At == 0), "satırı olmayan eşya çizelgeyle");

            CrtRevealBuilder.FillBoard(data, B, appear, false, at);
            Assert.IsNull(data.Gate, "kapı modeli yoksa (savunma) kapı çizilmez");

        }

        /// <summary>On iki bölgenin ilk tesis odası: rapor sayfalı (makineler, üç istasyon, kasa), tahtada duvar/istasyon/kasa ve kapı, belirteçler
        /// tahtanın içinde, makine harfi var; her şey kendi satırı yazılınca, sonraki satırdan önce.</summary>
        [Test]
        public void EveryRegion_BuildsTheReportAndTheBoard()
        {
            int intents = 0, stationAims = 0;
            foreach (var region in GameData.Regions.Select(r => r.Id))
            {
                var sim = FacilityDeskKit.Reach(79, region);
                FacilityDeskKit.StartFirst(sim);
                var B = Open(sim);
                Object.DestroyImmediate(root);
                root = null;
                var appear = new List<(Baskin.Unit Unit, int Line)>();
                var spots = new List<CrtRevealBuilder.Spot>();
                var lines = CrtRevealBuilder.Report(B, appear, spots, out int[] pages);
                int types = CrtRevealBuilder.Machines(B).Select(u => u.Type).Distinct().Count();
                int stationCount = Baskin.Stations(B).Count;
                Assert.AreEqual(3, stationCount, region + ": üç istasyon");
                Assert.AreEqual(1 + Mathf.Max(1, types) + stationCount + 1, lines.Length, region + ": açılış, her tür, her istasyon ve kasa bir satır");
                Assert.AreEqual("Kasa içeride.", lines.Last(), region + ": ilk sektör ikmal");
                Assert.LessOrEqual(Mathf.Max(1, types), 3, region + ": saldırıda en çok üç tür");
                Assert.IsTrue(lines.All(l => !string.IsNullOrEmpty(l)), region + ": " + string.Join(" | ", lines));
                var at = CrtRevealSchedule.For(lines, pages);
                Assert.AreEqual(4, at.Slots, region + ": ekranda en çok dört satır (açılış ve üç istasyon)");
                // Geçişin verisi aynı sayfalarla kurulur: robot ve istasyon sayfaları silinir
                var built = CrtRevealBuilder.Build(sim, B, null, null);
                CollectionAssert.AreEqual(pages, built.Pages, region + ": sayfalar");
                CollectionAssert.AreEqual(at.Clears.ToArray(), built.Schedule.Clears.ToArray(), region + ": silinmeler");
                Assert.AreEqual(2, built.Schedule.Clears.Count, region + ": iki sayfa silinir");
                var data = new CrtBoardData();
                CrtRevealBuilder.FillBoard(data, B, appear, true, at, spots);
                Assert.Greater(data.Items.Count, 0, region + ": eşya");
                Assert.AreEqual(Baskin.Stations(B).Count, data.Items.Count(i => i.Shape == CrtBoardData.Shape.Station), region + ": istasyon");
                Assert.IsNotNull(data.Gate, region + ": kapı");
                Assert.AreEqual(Baskin.Alive(B, 'p').Count, data.Tokens.Count(t => !t.Machine), region + ": ekip");
                Assert.AreEqual(CrtRevealBuilder.Machines(B).Count, data.Tokens.Count(t => t.Machine), region + ": makine");
                foreach (var t in data.Tokens)
                {
                    Assert.IsTrue(t.X >= 0 && t.X < Baskin.N && t.Y >= 0 && t.Y < Baskin.N, region + ": belirteç tahtada");
                    Assert.IsTrue(t.At > 0 && t.At < at.ReportEnd, region + ": rapor sürerken belirir");
                    if (t.Machine) Assert.IsFalse(string.IsNullOrEmpty(t.Letter), region + ": makine harfi");
                }
                // Her makine kendi satırı yazılınca, bir sonraki satırdan (son satırda kesmeden) önce; niyeti onunla gelir
                foreach (var a in appear)
                {
                    var token = data.Tokens.Single(t => t.Machine && t.X == a.Unit.X && t.Y == a.Unit.Y);
                    float next = a.Line + 1 < at.Count ? at.LineStart(a.Line + 1) : at.ReportEnd;
                    Assert.GreaterOrEqual(token.At, at.LineEnd(a.Line), region + ": satırı yazılınca");
                    Assert.Less(token.At + 0.167f, next, region + ": sonraki satırdan önce");
                }
                // İstasyonlar ve kasa kendi satırı yazılınca, sonraki satırdan (son satırda kesmeden) önce
                foreach (var s in spots)
                {
                    var item = data.Items.Single(i => i.X == s.X && i.Y == s.Y && i.Shape != CrtBoardData.Shape.Wall);
                    float next = s.Line + 1 < at.Count ? at.LineStart(s.Line + 1) : at.ReportEnd;
                    Assert.AreEqual(at.LineEnd(s.Line) + CrtRevealTimeline.TokenLag, item.At, 1e-4f, region + ": yer satırı yazılınca");
                    Assert.Less(item.At + CrtBoardData.AppearTime, next, region + ": sonraki satırdan önce çizilmiş");
                }
                var expected = Baskin.Intents(B).Where(i => i.HasTarget && !i.TargetNone && appear.Any(a => a.Unit.Id == i.Unit)).ToList();
                Assert.AreEqual(expected.Count, data.Intents.Count, region + ": niyet");
                intents += data.Intents.Count;
                foreach (var i in data.Intents)
                {
                    var machine = data.Tokens.Single(t => t.Machine && t.X == i.FromX && t.Y == i.FromY);
                    var station = data.Items.FirstOrDefault(s => s.Shape == CrtBoardData.Shape.Station && s.X == i.ToX && s.Y == i.ToY && s.At > 0);
                    Assert.AreEqual(Mathf.Max(machine.At, station.At), i.At, 1e-5f, region + ": niyet makinesiyle, nişan aldığı istasyon sonra gelirse onunla");
                    if (station.At > machine.At) stationAims++;
                    Assert.Less(i.At + CrtRevealTimeline.AimLag + CrtRevealTimeline.AimTime, at.ReportEnd, region + ": niyet kesmeden önce uzamış");
                }
            }
            Assert.Greater(intents, 0, "en az bir bölgede niyet çizgisi denetlendi");
            Assert.Greater(stationAims, 0, "istasyona nişan alan en az bir makinenin çizgisi istasyonla geldi");
        }

        [Test]
        public void Gate_FeetSitOutsideTheEndTiles()
        {
            var gate = CrtRevealBuilder.Gate(new List<Baskin.Pt> { new Baskin.Pt(0, 4), new Baskin.Pt(0, 3) });
            Assert.IsNotNull(gate);
            Assert.Less(Vector2.Distance(new Vector2(-0.44f, 2.6f), gate.Value.A), 1e-4f);
            Assert.Less(Vector2.Distance(new Vector2(-0.44f, 4.4f), gate.Value.B), 1e-4f);
            var north = CrtRevealBuilder.Gate(new List<Baskin.Pt> { new Baskin.Pt(3, 0), new Baskin.Pt(4, 0) }).Value;
            Assert.Less(Vector2.Distance(new Vector2(2.6f, -0.44f), north.A), 1e-4f);
            Assert.Less(Vector2.Distance(new Vector2(4.4f, -0.44f), north.B), 1e-4f);
            Assert.IsNull(CrtRevealBuilder.Gate(new List<Baskin.Pt>()));
        }

        [Test]
        public void OldGrid_ScalesWithTallScreens()
        {
            var d = new CrtBoardData();
            d.ScaleOld(4f / 3f);
            Assert.Less(Vector2.Distance(new Vector2(94.3f, 54.1f) * 4f / 3f, d.OldHalfTile), 1e-3f);
            Assert.Less(Vector2.Distance(new Vector2(960, 540 - 12 * 4f / 3f), d.OldCenter), 1e-3f);
            Assert.AreEqual(81.25f * 4f / 3f, d.OldRise, 1e-3f);
            Assert.AreEqual(new Vector2(1280, 540), CrtRevealMaterial.HalfScreen(2560, 1080), "21:9: geniş, yükseklik 1080");
            Assert.AreEqual(new Vector2(960, 600), CrtRevealMaterial.HalfScreen(1920, 1200), "16:10: yüksek");
            Assert.AreEqual(new Vector2(960, 540), CrtRevealMaterial.HalfScreen(3840, 2160), "4K: 1920 × 1080");
        }

        [Test]
        public void TransitionTexts_HaveTheRevealHeadings()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var t = CrtViewBuilder.Transition(sim);
            Assert.AreEqual(Loc.F("{0}   /   {1}", DeskText.Upper(LiberationMapBuilder.TeamName(sim.S.Teams.FirstOrDefault())), "GELEN"), t.RevealIncoming);
            Assert.AreEqual("SIĞINAK 07   /   YEREL", t.RevealLocal);
            Assert.AreEqual("TAKTİK", t.RevealTitleTop);
            Assert.AreEqual("SİMÜLASYON", t.RevealTitleBottom);
            Assert.AreEqual("Telsiz raporlarından kuruldu.", t.RevealSub);
            StringAssert.EndsWith("   /   V.001", t.RevealCode, "bölge ve vardiya, bölünün iki yanında üçer boşluk");
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            t = CrtViewBuilder.Transition(sim);
            Assert.AreEqual("SHELTER 07   /   LOCAL", t.RevealLocal);
            StringAssert.EndsWith("   /   INCOMING", t.RevealIncoming);
            StringAssert.EndsWith("   /   S.001", t.RevealCode);
        }

        // ---------- sahneler ve gölgelendirici ----------

        [Test]
        public void Shader_CompilesAndTheMaterialIsAnAsset()
        {
            var shader = Shader.Find("Corrigible/UI/CrtReveal");
            Assert.IsNotNull(shader, "Corrigible/UI/CrtReveal");
            Assert.IsTrue(shader.isSupported, "desteklenir");
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "derleme hatası yok");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/CrtReveal.mat");
            Assert.IsNotNull(mat);
            Assert.AreSame(shader, mat.shader);
        }

        [Test]
        public void DeskGameScene_RevealLayerIsWired_BesideTheOldLayer()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var crt = roots.SelectMany(g => g.GetComponentsInChildren<SiginakCrt>(true)).Single();
                var reveal = roots.SelectMany(g => g.GetComponentsInChildren<SiginakCrtReveal>(true)).Single();
                Assert.AreSame(reveal, crt.RevealLayer, "kanca katmanı sürer");
                Assert.IsNull(reveal.transform.parent, "odanın kökünün dışında (baskında oda gizlenir)");
                Assert.IsFalse(reveal.gameObject.activeSelf, "kapalı başlar");
                var so = new SerializedObject(reveal);
                var it = so.GetIterator();
                it.NextVisible(true);
                while (it.NextVisible(false))
                    if (it.propertyType == SerializedPropertyType.ObjectReference) Assert.IsNotNull(it.objectReferenceValue, it.name);
                Assert.AreEqual(3, reveal.Lines.Length);
                Assert.IsTrue(reveal.Lines.All(l => l != null));
                // gecis.json › yazilar: başlık, alt yazı ve tahtanın harfleri Plex Mono Bold; satırlar Courier Prime Bold; büyük başlık BSS ExtraBold
                string Font(string field) => ((TMPro.TMP_Text)so.FindProperty(field).objectReferenceValue).font.name;
                foreach (var f in new[] { "header", "sub", "labelTemplate" }) Assert.AreEqual("PlexMono-Bold SDF", Font(f), f);
                foreach (var f in new[] { "titleTop", "titleBottom" }) Assert.AreEqual("BSS-ExtraBold SDF", Font(f), f);
                Assert.IsTrue(reveal.Lines.All(l => l.font.name == "CP-Bold SDF"), "satırlar");

                // En uzun rapor cümlesi (her tür, iki dil, bir–sekiz ve rakam) en küçük puntoda (44): Türkçe 640 px'e sığar. İngilizcede oyundaki ad
                // uzun ("Three maintenance robots." 660 px; paket hem oyundaki adı hem en az 44 px'i şart koşar): yazı yine tahtanın sol eksen
                // yazılarından (çizimde x ≈ 800, satır x = 115'ten başlar) önce biter
                var line = reveal.Lines[1];
                float size = line.fontSize;
                try
                {
                    line.fontSize = 44;
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                    {
                        DeskLoc.Instance.SetLanguage(lang);
                        float widest = 0;
                        string longest = "";
                        foreach (var type in CrtRevealBuilder.ReportedTypes)
                        for (int n = 1; n <= 12; n++)
                        {
                            string s = CrtRevealBuilder.Sentence(type, n);
                            float w = line.GetPreferredValues(s).x;
                            if (w > widest) { widest = w; longest = s; }
                        }
                        Assert.LessOrEqual(widest, lang == DeskLang.Tr ? 640f : 680f, lang + " en uzun cümle: " + longest);
                    }
                }
                finally { line.fontSize = size; }

                var old = (CrtTransition)new SerializedObject(crt).FindProperty("overlay").objectReferenceValue;
                Assert.AreSame(old, so.FindProperty("oldLayer").objectReferenceValue, "künyeler eski katmanın üstüne oturur");
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, reveal.ScreenCanvas.renderMode);
                Assert.AreEqual(61, reveal.ScreenCanvas.sortingOrder);
                Assert.Greater(reveal.ScreenCanvas.sortingOrder, old.GetComponent<Canvas>().sortingOrder, "eskisinin üstünde");
                Assert.IsTrue(reveal.ScreenImage.raycastTarget, "atlatan tık baskına ulaşmaz");
                Assert.IsNotNull(reveal.ScreenCanvas.GetComponent<GraphicRaycaster>());
                Assert.AreEqual("Corrigible/UI/CrtReveal", reveal.ScreenImage.material.shader.name);
                Assert.IsFalse(AssetDatabase.GetAssetPath(reveal.Material).Length == 0, "malzeme varlık (Shader.Find yok)");

                var draw = reveal.DrawingCanvas;
                Assert.AreSame(reveal.transform, draw.transform.parent);
                Assert.IsNull(reveal.GetComponent<Canvas>(), "çizim tuvali kendi kökü (üstünde tuval yok)");
                // Kamerasız tuvalin renderMode'u etkin kipi (Overlay) verir: kayıtlı kip okunur; kamera geçişte atanır
                Assert.AreEqual((int)RenderMode.ScreenSpaceCamera, new SerializedObject(draw).FindProperty("m_RenderMode").intValue, "Screen Space – Camera");
                Assert.IsNull(draw.worldCamera);
                Assert.IsFalse(draw.gameObject.activeSelf, "kamerasız tuval Overlay gibi çizilir: kapalı kalır");
                Assert.IsNull(draw.GetComponent<GraphicRaycaster>());
                var scaler = draw.GetComponent<CanvasScaler>();
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);
                Assert.AreEqual(new Vector2(1920, 1080), scaler.referenceResolution);
                foreach (var g in draw.GetComponentsInChildren<Transform>(true)) Assert.AreEqual(SiginakCrtReveal.UiLayer, g.gameObject.layer, g.name);
                Assert.AreEqual(1, roots.SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Count(), "çizim kamerası geçişte kurulur");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void RaidScene_RootCanvasesFadeInAfterTheIntro()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var intro = roots.SelectMany(g => g.GetComponentsInChildren<RaidIntroCanvases>(true)).Single();
                var names = intro.Groups.Select(g => g.gameObject.name).OrderBy(n => n).ToArray();
                CollectionAssert.AreEqual(new[] { "RaidHUDCanvas", "RaidIntentCanvas", "RaidPanelCanvas", "WorldLabels" }, names);
                foreach (var g in intro.Groups)
                {
                    Assert.IsNull(g.transform.parent, g.name + " kök");
                    Assert.AreEqual(RenderMode.ScreenSpaceOverlay, g.GetComponent<Canvas>().renderMode, g.name);
                    Assert.AreEqual(1f, g.alpha, g.name + ": geçişsiz açılışta görünür");
                    Assert.IsTrue(g.blocksRaycasts && g.interactable, g.name);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void WarmUp_WaitsUnderTheStillOldLayer()
        {
            // Donma düzeltmesi: dokuya iki kare çizilmeden ve kareler düzene girmeden geçiş başlamaz; atlanınca en az süre beklenmez
            Assert.IsFalse(SiginakCrt.WarmDone(1, SiginakCrt.SmoothFrames, SiginakCrt.WarmMinS, false), "dokuya tek kare");
            Assert.IsFalse(SiginakCrt.WarmDone(2, SiginakCrt.SmoothFrames - 1, SiginakCrt.WarmMinS, false), "son kareler uzun");
            Assert.IsFalse(SiginakCrt.WarmDone(2, SiginakCrt.SmoothFrames, SiginakCrt.WarmMinS - 0.01f, false), "durgun an en az süre");
            Assert.IsTrue(SiginakCrt.WarmDone(2, SiginakCrt.SmoothFrames, SiginakCrt.WarmMinS, false));
            Assert.IsTrue(SiginakCrt.WarmDone(2, SiginakCrt.SmoothFrames, 0.05f, true), "atlanınca en az süre beklenmez");
            Assert.IsFalse(SiginakCrt.WarmDone(2, 0, 0.05f, true), "atlansa da uzun kareler durgun ekranda kalır");
            Assert.IsTrue(SiginakCrt.WarmDone(0, 0, SiginakCrt.WarmMaxS, false), "en çok süre");
            // Geliştirici kamera ekrana geldikten sonra 2–3 sn uzatmaya izin verdi: durgun an kısa, en kötüsü sınırda
            Assert.LessOrEqual(CrtTransition.SettleS + SiginakCrt.WarmMinS, 1f);
            Assert.Less(CrtTransition.SettleSkipS, CrtTransition.SettleS);
            // Devir: kamera ekrana dönünce donmuş katman en az 12 kare ve kareler düzene girene dek kalır, en çok 0,35 sn
            Assert.IsFalse(SiginakCrt.HandoffDone(SiginakCrt.HandoffMinFrames, SiginakCrt.HandoffSmoothFrames - 1, 0.1f));
            Assert.IsFalse(SiginakCrt.HandoffDone(SiginakCrt.HandoffMinFrames - 1, SiginakCrt.HandoffSmoothFrames, 0.1f), "en az kare");
            Assert.IsTrue(SiginakCrt.HandoffDone(SiginakCrt.HandoffMinFrames, SiginakCrt.HandoffSmoothFrames, 0.06f));
            Assert.IsTrue(SiginakCrt.HandoffDone(1, 0, SiginakCrt.HandoffHoldMaxS));
            // Geliştiricinin izni kamera ekrana geldikten sonra 2–3 sn: bütün beklemeler en kötü hâlde 3 sn'yi geçmez
            Assert.LessOrEqual(CrtTransition.OpenHoldMaxS + CrtTransition.SettleS + SiginakCrt.WarmMaxS + SiginakCrt.HandoffHoldMaxS, 3f + 1e-4f);
        }

        [Test]
        public void DeskScene_PreloadsTheRaidPieceLibrary()
        {
            // Kütüphane (bütün bölge kitleri) bellekte değilken baskın sahnesinin ilk yüklemesi ~35.000 nesne okur, HAT AÇILIYOR donar
            const string libraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(libraryPath);
            Assert.IsNotNull(library);
            CollectionAssert.Contains(AssetDatabase.GetDependencies("Assets/Corrigible/Scenes/Baskin.unity", false), libraryPath, "baskın sahnesi kütüphaneyi tutar");
            Assert.Greater(library.kits.Length, 1, "kütüphane bölge kitlerini tutar");
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var preload = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidAssetPreload>(true)).Single();
                Assert.AreSame(library, preload.Library);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
