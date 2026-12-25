using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.AdmissionPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.17 (S28, K8A-oku) gerçek DeskGame'de, Play'de: K8A'da aday kartına gerçek ışınla tık ekran kartını açar (kamera
    /// K8A'da kalır, komut yok); karartma dünyayı örter ama teleks şeridine (alt 59 px) değmez; dil değişince kart yeniden çizilir; Esc ve
    /// sağ tık kartı bırakır; KABUL düğmesine gerçek tık tek <c>candidate_choose</c> yazar, iz kartta görünür, kamera K8A'da kalır (kapı açılmaz);
    /// dolu sığınakta KABUL soluk, tık komut yazmaz, alt not Core'un gerekçesidir. Kurulum kayıt fikstürüyle
    /// (<see cref="AdmissionPlayKit.FixtureGame"/> + KAYITTAN DEVAM); <c>CandidatePlayTests</c>'in özel yardımcıları kopyalanmaz.
    /// </summary>
    public sealed class CandidateReadCardPlayTests
    {
        const string TurkishOnly = "çğıöşüÇĞİÖŞÜ";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return ShiftPlayKit.End();
        }

        static Simulation Sim => K.Sim;
        static SiginakAdmission Admission => K.Admission;
        static CandidateReadCardView Card => Admission != null ? Admission.ReadCard : null;
        static CandidateGroupView Group => K.Station != null ? K.Station.Candidates : null;

        static void Note(string line) => Debug.Log("[CandidateReadCardPlayTests] " + TestContext.CurrentContext.Test.Name + " · " + line);

        /// <summary>Kapıda grup olan kayıt fikstürü (olaylar kapalı, her kapanışta grup gelebilir); <paramref name="tweak"/> dengeyi değiştirir.</summary>
        static Simulation GroupFixture(Action<Balance> tweak = null)
        {
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, b =>
            {
                b.shelterEventsEnabled = false;
                b.admissionKnockMin = b.admissionKnockMax = 1;
                tweak?.Invoke(b);
            });
            for (int guard = 0; sim.Admission.Group.Count == 0 && guard < 8; guard++) K.FixtureClose(sim);
            Assert.Greater(sim.Admission.Group.Count, 0, "fikstür: kapıda aday grubu");
            return sim;
        }

        static IEnumerator Setup(Action<Balance> tweak = null)
        {
            yield return K.Begin();
            yield return K.ContinueFrom(GroupFixture(tweak));
            Assert.IsNotNull(Card, "SiginakAdmission.readCard (SiginakHud/Aday okuma kartı) bağlı");
            Assert.IsNotNull(Group, "AdmissionStation.candidates");
            yield return K.ToCounter();
            Assert.AreEqual(SiginakPose.Admission, K.Rig.Current, "K8A");
        }

        /// <summary>Kartın ekranda ilk çarpılan noktası (kutu ızgarası); yoksa false (örtülü).</summary>
        static bool TryHit(Collider c, out RaycastResult hit)
        {
            hit = default;
            var cam = BoardPlayKit.View;
            if (c == null || cam == null || !(c is BoxCollider box)) return false;
            var fractions = new[] { 0f, -0.2f, 0.2f, -0.4f, 0.4f };
            foreach (float fy in fractions) foreach (float fx in fractions) foreach (float fz in fractions)
            {
                var sp = cam.WorldToScreenPoint(box.transform.TransformPoint(box.center + Vector3.Scale(box.size, new Vector3(fx, fy, fz))));
                if (sp.z <= cam.nearClipPlane) continue;
                var h = BoardPlayKit.FirstHit(new Vector2(sp.x, sp.y));
                if (h.gameObject != null && (h.gameObject == c.gameObject || h.gameObject.transform.IsChildOf(c.transform))) { hit = h; return true; }
            }
            return false;
        }

        /// <summary><paramref name="index"/>. aday kartına gerçek ışınla tık (örtülüyse köprünün aynı yoluna düşer) ve açılış animasyonu.</summary>
        static IEnumerator OpenCard(int index)
        {
            var c = Group.CardPapers[index].GetComponentInChildren<Collider>(true);
            if (TryHit(c, out var hit)) K.ClickHit(hit);
            else
            {
                Note("kart " + (index + 1) + ": gerçek ışın yok (örtülü); ClickPaper yoluna düşüldü");
                Admission.ClickPaper(AdmissionPaper.Candidate, index);
            }
            yield return BoardPlayKit.WaitFor(() => Admission.ReadingCard && Card.Visible, 2, "ekran kartı açılmadı");
            yield return BoardPlayKit.WaitSeconds(0.3f);
        }

        /// <summary>Ekran kartı kapandı (sönme animasyonu bitti).</summary>
        static IEnumerator WaitClosed(string what)
        {
            yield return BoardPlayKit.WaitFor(() => !Admission.ReadingCard && !Card.Visible, 2, what + ": ekran kartı kapanmadı");
        }

        static void AssertEnglish(string what)
        {
            foreach (var t in Card.Texts.Where(x => x.gameObject.activeInHierarchy && !string.IsNullOrEmpty(x.text)))
            {
                string rest = t.text;
                foreach (var a in Sim.Admission.Group) rest = rest.Replace(a.Resident.Name, "").Replace(DeskText.Upper(a.Resident.Name), "");
                foreach (var p in Sim.Board.People) rest = rest.Replace(p.Name, "").Replace(DeskText.Upper(p.Name), "");
                Assert.AreEqual(-1, rest.IndexOfAny(TurkishOnly.ToCharArray()), what + ": EN'de Türkçe harf · " + t.name + " = " + t.text);
            }
        }

        // ================================================================== açılış, karartma, dil, bırakma

        /// <summary>
        /// Gerçek ışınla kart tıkı ekran kartını açar: kamera K8A'da, kart görünür ve okunan aday tıklanan kart; ekranın ortasında ilk sonuç
        /// karartma ya da kart (dünyaya tık gitmez), alt şeritte (y 30 px) karartma değil. Dil İngilizceye geçince kart yeniden çizilir
        /// (Türkçe harf yok). Esc ve sağ tık kartı bırakır. Komut ve RNG değişmez.
        /// </summary>
        [UnityTest]
        public IEnumerator RealRay_OpensScreenCard_DimCoversWorld_EscAndRightClickClose()
        {
            yield return Setup();
            var mark = ShiftPlayKit.Mark();
            yield return OpenCard(0);
            Assert.IsTrue(Admission.ReadingCard);
            Assert.AreEqual(Admission.Last.Group.Cards[0].Id, Admission.ReadingCandidateId, "tıklanan kart okunuyor");
            Assert.AreEqual(SiginakPose.Admission, K.Rig.Current, "kamera K8A'da kalır");
            Assert.IsTrue(Card.IsOpen && Card.Visible);
            Assert.IsFalse(Card.Overflowing, "kart sığar");
            Assert.AreEqual(Admission.Last.Group.Cards[0].Name, Card.NameText.text);

            var centre = BoardPlayKit.ScreenCentre;
            var first = BoardPlayKit.FirstHit(centre);
            Assert.IsNotNull(first.gameObject, "ortada bir sonuç var");
            Assert.IsTrue(first.gameObject.transform.IsChildOf(Card.transform), "ortada ilk sonuç ekran kartı ya da karartma (" + BoardPlayKit.DescribeHits(centre) + ")");
            var strip = new Vector2(Screen.width * 0.5f, 30f * Screen.height / 1080f);
            var low = BoardPlayKit.FirstHit(strip);
            Assert.IsTrue(low.gameObject == null || low.gameObject != Card.Dim.gameObject, "karartma teleks şeridine değmez (" + BoardPlayKit.DescribeHits(strip) + ")");

            DeskLoc.Instance.SetLanguage(DeskLang.En);
            yield return BoardPlayKit.Frames(2);
            Assert.IsTrue(Admission.ReadingCard, "dil değişimi kartı kapatmaz");
            Assert.IsFalse(Card.Overflowing, "EN'de sığar");
            AssertEnglish("EN");
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.Frames(2);

            yield return BoardPlayKit.PressKey(Key.Escape);
            yield return WaitClosed("Esc");
            Assert.AreEqual(SiginakPose.Admission, K.Rig.Current, "Esc yalnız kartı bırakır (K8A'da kalınır)");

            yield return OpenCard(1 < Group.CardCount ? 1 : 0);
            var hit = BoardPlayKit.FirstHit(centre);
            Assert.IsTrue(hit.gameObject != null && hit.gameObject.transform.IsChildOf(Card.transform), "sağ tık noktası kartta");
            var ped = BoardPlayKit.PointerAt(hit, PointerEventData.InputButton.Right);
            ExecuteEvents.ExecuteHierarchy(hit.gameObject, ped, ExecuteEvents.pointerClickHandler);
            yield return WaitClosed("sağ tık");
            Assert.AreEqual(SiginakPose.Admission, K.Rig.Current, "sağ tık yalnız kartı bırakır");
            ShiftPlayKit.AssertUnchanged(mark, "ekran kartı okumak");
        }

        // ================================================================== damga düğmeleri

        /// <summary>
        /// KABUL düğmesine gerçek tık: tek <c>candidate_choose</c> (a = okunan aday), KABUL izi kartta görünür, kart kapanır; kamera
        /// K8A'da kalır (kapı açılmaz), kişi panoda BOŞTA.
        /// </summary>
        [UnityTest]
        public IEnumerator AdmitButton_IsOneChooseCandidate_ImpressionThenAdmitSequence()
        {
            yield return Setup();
            yield return OpenCard(0);
            string id = Admission.ReadingCandidateId;
            var mark = ShiftPlayKit.Mark();
            Assert.IsNotNull(Card.AdmitButton, "KABUL düğmesi");
            BoardPlayKit.Click(Card.AdmitButton.gameObject);
            yield return BoardPlayKit.Frames(1);
            var cmds = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, cmds.Count, "tek komut: " + ShiftPlayKit.Describe(cmds));
            Assert.AreEqual("candidate_choose", cmds[0].kind);
            Assert.AreEqual(id, cmds[0].a, "okunan aday");
            Assert.IsFalse(Admission.ReadingCard, "kart kapandı (okuma bitti)");
            Assert.IsTrue(Card.ImpressionVisible, "KABUL izi kartta");
            yield return BoardPlayKit.WaitFor(() => !Admission.Busy, 8, "kabul dizisi bitmedi");
            yield return BoardPlayKit.WaitFor(() => !Card.Visible, 2, "ekran kartı sönmedi");
            Assert.AreEqual(SiginakPose.Admission, K.Rig.Current, "kabulden sonra kamera K8A'da kalır (kapı açılmaz)");
            var person = Sim.Board.Person(id);
            Assert.IsNotNull(person, "kişi panoda");
            Assert.AreEqual("rest", person.Job, "BOŞTA destesine");
            Assert.AreEqual(1, ShiftPlayKit.Since(mark.commands).Count, "dizi komut yazmaz");
        }

        /// <summary>Dolu sığınak: KABUL düğmesi soluk; tık komut yazmaz (ret sesi), kart açık kalır; alt not Core'un gerekçesi.</summary>
        [UnityTest]
        public IEnumerator FullShelter_AdmitFaded_NoCommand_FootIsCoreReason()
        {
            yield return Setup(b => b.boardResidentCapacity = b.boardStartResidents);
            Assert.IsTrue(Admission.Last.Group.Full, "kurulum: sığınak dolu");
            yield return OpenCard(0);
            Assert.IsNotNull(Card.AdmitGroup, "KABUL düğmesinin CanvasGroup'u");
            Assert.Less(Card.AdmitGroup.alpha, 0.6f, "KABUL soluk (" + Card.AdmitGroup.alpha.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            string reason = Admission.Last.Group.Cards[0].ChooseReason;
            Assert.IsNotNull(reason, "Core gerekçesi");
            Assert.AreEqual(reason, Card.Foot.text, "alt not Core'un gerekçesi");
            var mark = ShiftPlayKit.Mark();
            BoardPlayKit.Click(Card.AdmitButton.gameObject);
            yield return BoardPlayKit.Frames(2);
            ShiftPlayKit.AssertUnchanged(mark, "soluk KABUL");
            Assert.IsTrue(Admission.ReadingCard, "kart açık kalır");
            Admission.HandleBack();
            yield return WaitClosed("geri");
        }
    }
}
