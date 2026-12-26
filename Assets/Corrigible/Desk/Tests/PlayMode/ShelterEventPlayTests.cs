using System;
using System.Collections;
using System.Collections.Generic;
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
    /// Sığınak olaylarının masadaki sunumu (KOS aşama 4; tasarım <c>Docs/KABUL-OLAYLAR-VE-SONLAR-TASARIMI.md</c> §7; tutanak kapıdan gelir,
    /// <c>Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md</c> §A.0: kapının yanındaki çift taraflı belge çekmecesine konur, kapı bir kez vurur;
    /// çekmece açılıp alınır, bırakılınca çekmeceye döner, karardan sonra çekmeceye konur ve şalterle gönderilir) gerçek DeskGame'de, Play'de. Düzen <see cref="AdmissionPlayKit"/> ile aynı: kayıtlar test klasöründe, durumlara kayıt
    /// fikstürüyle ulaşılır (<see cref="AdmissionPlayKit.FixtureGame"/> + KAYITTAN DEVAM; fikstür kendi dengesini taşır, olaylar orada
    /// açıktır, BalanceConfig'ten bağımsız), tıklar gerçek ışınla (<see cref="AdmissionPlayKit.ClickHit"/>), tuşlar sanal klavyeyle.
    /// <list type="bullet">
    /// <item><b>Konvoy fikstürü</b> (<see cref="ConvoyOnly"/>): öteki olağan olaylar susturulur (sınır 0), <c>convoyTrustAt</c> 0: konvoy
    /// ilk uygun kapanışta (aralık dolunca) belirlenimci açılır. <c>convoyAlarm</c> büyükse "kabul" kapalıdır.</item>
    /// <item><b>İz fikstürü</b> (<see cref="IzChain"/>): her aday sızmacı, gecikme 1; ilk grup geri çevrilir, ikincinin ilk adayı alınır,
    /// iz kâğıdı açılana dek kapanış (yalnız komut).</item>
    /// <item><b>14 tür</b> hata ayıklama kurulumuyla (<c>ShelterEvents.Pending</c>; komut değildir, kayda girmez, RNG çekmez).</item>
    /// </list>
    /// </summary>
    public sealed class ShelterEventPlayTests
    {
        const string TurkishOnly = "çğıöşüÇĞİÖŞÜ";
        static readonly string[] Personless = { "erzak_azaliyor", "karartma", "takas", "cagri", "konvoy" };

        readonly List<(string status, string message)> telex = new List<(string, string)>();
        readonly List<ShelterEventSound> sounds = new List<ShelterEventSound>();
        Action<string, string> onTelex;
        Action<ShelterEventSound> onSound;
        SiginakShelterEvent listened;
        /// <summary>Kapının ses olayları (vuruş: <see cref="AdmissionSound.Knock"/>); <see cref="Listen"/> kurar.</summary>
        AdmissionSoundLog doorSounds;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Unlisten();
            yield return ShiftPlayKit.End();
        }

        // ================================================================== ortak

        static Simulation Sim => K.Sim;
        static SiginakShelterEvent Flow => BoardPlayKit.Find<SiginakShelterEvent>();
        static ShelterEventPaperView View => Flow != null ? Flow.View : null;
        static ShelterEventPaperFace Face => View != null ? View.Face : null;

        static void Ok(ActResult r, string what) => Assert.IsTrue(r != null && r.Ok, what + ": " + r?.Msg);

        static void Note(string line) => Debug.Log("[ShelterEventPlayTests] " + TestContext.CurrentContext.Test.Name + " · " + line);

        void Listen()
        {
            Unlisten();
            listened = Flow;
            onTelex = (s, m) => telex.Add((s, m));
            onSound = s => sounds.Add(s);
            listened.TelexLine += onTelex;
            listened.Sounded += onSound;
            doorSounds = new AdmissionSoundLog(K.Admission);
        }

        void Unlisten()
        {
            if (listened != null)
            {
                if (onTelex != null) listened.TelexLine -= onTelex;
                if (onSound != null) listened.Sounded -= onSound;
            }
            doorSounds?.Dispose();
            doorSounds = null;
            listened = null;
            onTelex = null;
            onSound = null;
            telex.Clear();
            sounds.Clear();
        }

        /// <summary>
        /// Olay sunumu sahneye bağlı: denetleyici, kâğıt, tepsi çapası (kâğıdın kayıtlı yeri), çekmecenin çapası (gelen tutanak oraya iner;
        /// "SiginakRoom/Belge çekmecesi" tablasının altında, tepsinin altında değil), kapının (vuruş) bağı, masanın ve yüzeyin bağları.
        /// </summary>
        static void RequireWired()
        {
            var flow = Flow;
            Assert.IsNotNull(flow, "SiginakShelterEvent sahnede yok (SiginakRoom/Shelter event controller)");
            Assert.AreSame(flow, ShiftPlayKit.Get<SiginakShelterEvent>(BoardPlayKit.Desk, "shelterEvent"), "SiginakDesk.shelterEvent");
            Assert.AreSame(flow, ShiftPlayKit.Get<SiginakShelterEvent>(BoardPlayKit.Surface, "shelterEvent"), "LiberationDeskView.shelterEvent");
            Assert.AreSame(K.Admission, ShiftPlayKit.Get<SiginakAdmission>(flow, "admission"), "SiginakShelterEvent.admission (kapının vuruşu)");
            Assert.IsNotNull(View, "SiginakShelterEvent.view (Olay tutanağı)");
            Assert.IsNotNull(Face, "ShelterEventPaperView.face");
            Assert.IsNotNull(View.HitArea, "tutanağın çarpıştırıcısı");
            Assert.IsNotNull(View.RestAnchor, "tepsideki dinlenme çapası");
            Assert.IsTrue(View.RestAnchor.IsChildOf(ShiftPlayKit.Tray.transform), "kâğıdın kayıtlı yeri EVRAK tepsisi");
            var door = View.DoorAnchor;
            Assert.IsNotNull(door, "ShelterEventPaperView.doorAnchor (çekmecedeki çapa)");
            Assert.AreEqual("Olay tutanağı kapıda", door.name, "çekmece çapasının adı");
            Assert.IsNotNull(ShiftPlayKit.Drawer, "belge çekmecesi (PassDrawer)");
            Assert.IsTrue(door.IsChildOf(ShiftPlayKit.Drawer.Drawer.transform), "çapa çekmecenin kayan tablasının altında");
            Assert.AreEqual("Belge çekmecesi", ShiftPlayKit.Drawer.name);
            Assert.AreEqual("SiginakRoom", ShiftPlayKit.Drawer.transform.parent.name, "çekmece SiginakRoom'un altında");
            Assert.IsFalse(door.IsChildOf(ShiftPlayKit.Tray.transform), "çekmece çapası tepsinin altında değil");
            Assert.IsFalse(door.IsChildOf(View.transform), "çekmece çapası kâğıdın altında değil");
        }

        /// <summary>Kâğıt çekmecenin tablasının çocuğu (tepsinin üzerine gelme etiketi karışmasın).</summary>
        static bool UnderDoorBoard => View.DoorAnchor != null && View.transform.IsChildOf(ShiftPlayKit.Drawer.Drawer.transform);

        /// <summary>
        /// Tutanak çekmecede bekliyor: kâğıt çapada ve tablanın çocuğu, EVRAK'ın ışığı sönük ve etiketi tepsinin kendisi, kapı lambası
        /// yanık, kâğıdın kendi etiketi "KAPI · OLAY TUTANAĞI".
        /// </summary>
        static void AssertAtDoor(string what)
        {
            Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, what + ": tutanak çekmecede");
            Assert.IsTrue(View.AtDoor && Flow.AtDoor, what + ": AtDoor");
            Assert.IsFalse(View.InTray, what + ": tepside değil");
            Assert.Less(Vector3.Distance(View.transform.position, View.DoorAnchor.position), 0.002f, what + ": kâğıt panonun çapasında");
            Assert.IsTrue(UnderDoorBoard, what + ": kâğıt tablanın çocuğu (" + (View.transform.parent != null ? View.transform.parent.name : "-") + ")");
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, what + ": kapıdaki tutanak EVRAK'ın ışığını yakmaz");
            Assert.IsNull(ShiftPlayKit.TrayTarget.TitleOverride, what + ": EVRAK etiketi tepsinin kendi etiketi");
            Assert.IsTrue(K.Admission.DeliveryWaiting, what + ": kapıda belge bekliyor (SiginakDesk.PaperAtDoor)");
            Assert.IsTrue(K.Door.Knocking, what + ": kapı lambası yanık");
            Assert.That(ShiftPlayKit.Drawer.State, Is.EqualTo(DocDrawerState.DocWaiting).Or.EqualTo(DocDrawerState.Open), what + ": çekmecenin ışığı amber");
            Assert.AreEqual(Loc.T("KAPI · OLAY TUTANAĞI"), View.DoorTitle, what + ": panodaki kâğıdın etiket başlığı");
            Assert.AreEqual(Loc.T("KAPI · OLAY TUTANAĞI"), View.HoverTitle, what + ": panoda üzerine gelme başlığı");
            Assert.IsNotNull(Flow.Last, what + ": tutanağın verisi");
            Assert.AreEqual(Flow.Last.HoverLine, View.DoorLine, what + ": panodaki kâğıdın etiket satırı");
        }

        /// <summary>Kamera masaya (K1) döner (K8 ailesinden <c>SiginakAdmission.Leave</c>, başka pozdan <c>ResetView</c>).</summary>
        static IEnumerator BackToDesk()
        {
            var rig = BoardPlayKit.Rig;
            if (rig.Current != SiginakPose.Desk || rig.InTransition)
            {
                if (SiginakAdmission.InFamily(rig.Current)) K.Admission.Leave();
                else rig.ResetView();
                yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk, 4);
            }
            yield return BoardPlayKit.Frames(2);
        }

        /// <summary>Çekmecedeki tutanak ele alınır (K8 → K8D), Esc ile bırakılır: çekmeceye döner; kamera K8D'den K8'e döner.</summary>
        static IEnumerator TakeFromDoorThenBack(string what)
        {
            yield return ShiftPlayKit.TakeFromDoor(View, what);
            yield return BoardPlayKit.Frames(1);
            yield return BoardPlayKit.PressKey(Key.Escape);
            yield return WaitBack(what + " Esc");
            Assert.AreEqual(SiginakPose.Door, BoardPlayKit.Rig.Current, what + ": Esc: kamera K8D'den K8'e döner");
            Assert.IsTrue(UnderDoorBoard, what + ": bırakılan kâğıt yine tablanın çocuğu");
            Assert.IsTrue(Flow.AtDoor, what + ": tutanak çekmecede bekliyor");
        }

        static void Limit(Balance b, string kind, int max)
        {
            var names = new Dictionary<string, string>
            {
                { "buyuk_hirsizlik", "BigTheft" }, { "kacak", "Deserter" }, { "erzak_azaliyor", "LowRation" }, { "hirsizlik", "Theft" },
                { "agir_yarali", "Wounded" }, { "kavga", "Feud" }, { "anma", "Memorial" }, { "karartma", "Blackout" },
                { "takas", "Trade" }, { "cagri", "Call" }, { "konvoy", "Convoy" },
            };
            var field = typeof(Balance).GetField("event" + names[kind] + "Max");
            Assert.IsNotNull(field, "Balance.event" + names[kind] + "Max");
            field.SetValue(b, max);
        }

        /// <summary>Olaylar açık, olağan olayların hepsi susturulmuş; alarm artmaz, açlıktan ayrılma yok.</summary>
        static void Quiet(Balance b)
        {
            b.shelterEventsEnabled = true;
            b.liberationAlarmPerShift = 0;
            b.desertStreak = 0;
            foreach (string kind in ShelterEventData.Ordinary) Limit(b, kind, 0);
        }

        /// <summary>Yalnız konvoy; güven eşiği 0 (aralık dolunca açılır). <paramref name="alarm"/> büyükse "kabul" kapalı.</summary>
        static Action<Balance> ConvoyOnly(double alarm = 0) => b =>
        {
            Quiet(b);
            Limit(b, "konvoy", 9);
            b.convoyTrustAt = 0;
            b.convoyAlarm = alarm;
        };

        /// <summary>Konvoy aralığının dolmasına bir kapanış kalana dek fikstür (olay yok).</summary>
        static Simulation ConvoyEve(Action<Balance> tweak)
        {
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, tweak);
            for (int guard = 0; sim.S.Day + 1 < sim.ShelterEvents.NextEventShift && guard < 8; guard++) K.FixtureClose(sim);
            Assert.IsNull(sim.PendingShelterEvent, "fikstür: olay henüz açılmadı");
            return sim;
        }

        /// <summary>Konvoy açık fikstür: aralık dolana dek kapanış.</summary>
        static Simulation ConvoyOpen(Action<Balance> tweak)
        {
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, tweak);
            for (int guard = 0; sim.PendingShelterEvent == null && guard < 8; guard++) K.FixtureClose(sim);
            Assert.AreEqual("konvoy", sim.PendingShelterEvent?.Kind, "fikstür: konvoy açıldı (gün " + sim.S.Day + ")");
            return sim;
        }

        /// <summary>Kâğıt çekmeceye indi (<see cref="ShiftPlayKit.WaitDoor"/>) ve bir kare geçti (köprünün LateUpdate'i yazdı).</summary>
        static IEnumerator WaitDoor(string what)
        {
            yield return ShiftPlayKit.WaitDoor(View, what);
            yield return BoardPlayKit.Frames(1);
        }

        /// <summary>Elden bırakılan kâğıt çekmecenin tablasına döndü (EVRAK'a inmez).</summary>
        static IEnumerator WaitBack(string what)
        {
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Door && !View.Moving, 3,
                what + ": tutanak çekmeceye dönmedi (" + View.State + ")");
            yield return BoardPlayKit.Frames(1);
            Assert.IsFalse(View.InTray, what + ": EVRAK tepsisine inmedi");
        }

        static IEnumerator WaitHand(string what)
        {
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Hand && !View.Moving, 3,
                what + ": tutanak ele gelmedi (" + View.State + ")");
            yield return BoardPlayKit.Frames(1);
        }

        /// <summary>Kâğıdın mm noktasının (sol üst köken, y aşağı) dünya yeri (kökün yerel düzlemi; <c>PaperMm</c>'in tersi).</summary>
        static Vector3 PaperWorld(Vector2 mm) => PaperWorld(View, mm);

        /// <summary>
        /// Ek 4 · E4C C1 düzeltmesi: aynısı, kâğıt verilmiş (<see cref="View"/> her çağrıda sahneyi tarar,
        /// <c>FindFirstObjectByType</c>; <see cref="PaperWatch"/> kare başına hiç taramaz).
        /// </summary>
        static Vector3 PaperWorld(ShelterEventPaperView v, Vector2 mm) => v.transform.TransformPoint(new Vector3(
            (mm.x - ShelterEventPaperFace.WidthMm / 2f) / 1000f, (ShelterEventPaperFace.HeightMm / 2f - mm.y) / 1000f, 0f));

        /// <summary>Kâğıdın mm noktasına gerçek ışınla sol tık; ilk sonuç tutanağın çarpıştırıcısı olmalı.</summary>
        static IEnumerator ClickPaper(Vector2 mm, string what)
        {
            var screen = BoardPlayKit.ScreenPoint(PaperWorld(mm));
            var hit = BoardPlayKit.FirstHit(screen);
            Assert.AreSame(View.HitArea.gameObject, hit.gameObject, what + ": ilk ışın tutanağa düşmeli (" + BoardPlayKit.DescribeHits(screen) + ")");
            Assert.AreEqual(View.PaperMm(hit.worldPosition).x, mm.x, 2f, what + ": ışının kâğıttaki yeri");
            K.ClickHit(hit);
            yield return BoardPlayKit.Frames(1);
        }

        static IEnumerator ClickRow(int row) => ClickPaper(Face.RowRect(row).center, "satır " + (row + 1));
        static IEnumerator ClickConfirm() => ClickPaper(Face.ConfirmRect.center, "KARAR kutusu");

        static int RowIndex(string id)
        {
            int i = Flow.Last.Rows.FindIndex(r => r.Id == id);
            Assert.GreaterOrEqual(i, 0, "satır yok: " + id);
            return i;
        }

        /// <summary>
        /// Kararın izi basılır, kâğıt çekmecenin tablasına konur (masa kilidi kalkar, lamba yeşil, KAPI tuşu şalteri söyler); şaltere gerçek
        /// tık kolu çeker, çekmece kapanır ve kâğıt gider (<see cref="ShiftPlayKit.SendFromDrawer"/>). Komut yazılmaz.
        /// </summary>
        static IEnumerator WaitFiled()
        {
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Outbox && !Flow.Busy, 4,
                "karara bağlanan tutanak çekmeceye konmadı (" + View.State + ")");
            yield return BoardPlayKit.Frames(2);
            Assert.IsTrue(UnderDoorBoard, "karar çekmecenin tablasında");
            Assert.IsTrue(Flow.InOutbox, "şalteri bekliyor");
            Assert.IsFalse(Flow.AtDoor, "okunacak belge sayılmaz");
            Assert.IsTrue(K.Admission.DeliveryWaiting, "kapıda gönderilecek karar var (SiginakDesk.PaperAtDoor)");
            int commands = Sim.Record.commands.Count;
            yield return ShiftPlayKit.SendFromDrawer(View, "karar");
            Assert.AreEqual(commands, Sim.Record.commands.Count, "şalter komut yazmaz");
            yield return BoardPlayKit.Frames(2);
        }

        // ================================================================== P1 + P2 · gelir, kilitler, gerçek tıkla karar

        /// <summary>
        /// Konvoy gerçek kapanışta açılır: dosyalama bitince teleks "VARDİYA DEVREDİLDİ"den sonra OLAY satırını basar ("tutanak kapıya
        /// bırakıldı"), tutanak kapının yanındaki panoya düşer, kapı bir kez vurur (kamera dönmez); EVRAK'ın ışığı sönük, kapı lambası ve
        /// KAPI tuşu belgeyi gösterir. Şalter "olay bekliyor" ile kilitlenir ve kola basış fiş basmaz; EVRAK tıkı kapıdaki tutanağı getirmez.
        /// Panodaki tutanağa (K8'den) gerçek ışınla tık → ele gelir (masa ve kamera kısayolları kilitli); 2. satır ("reddet") gerçek tıkla
        /// işaretlenir (komutsuz), KARAR kutusu tek komut yazar (<c>event_decide:reddet</c>), teleks KARAR satırı, iz, kâğıt dosyalanır;
        /// kapı lambası söner, şalter yeniden basar.
        /// </summary>
        [UnityTest]
        public IEnumerator Arrival_LocksTheSwitch_ThenRealClicksDecide_AndUnlock()
        {
            yield return K.Begin();
            RequireWired();
            yield return K.ContinueFrom(ConvoyEve(ConvoyOnly()));
            RequireWired();
            Listen();
            Assert.AreEqual(ShelterEventPaperView.Where.Hidden, View.State, "olay yokken tutanak gizli");

            yield return ShiftPlayKit.PrintToTongue();
            yield return ShiftPlayKit.FileOnEvrak();
            Assert.AreEqual("konvoy", Sim.PendingShelterEvent?.Kind, "kapanış konvoyu açtı");
            yield return WaitDoor("geliş");
            CollectionAssert.Contains(sounds, ShelterEventSound.Drop, "düşüş sesi");
            bool group = Sim.Admission.Group.Count > 0;
            // Kapı bir kez vurur (aynı kapanışta grup geldiyse onun vuruşu da sayılır)
            if (group) Assert.GreaterOrEqual(doorSounds.Count(AdmissionSound.Knock), 1, "kapının vuruşu (" + doorSounds + ")");
            else Assert.AreEqual(1, doorSounds.Count(AdmissionSound.Knock), "kapı bir kez vurur (" + doorSounds + ")");
            Assert.AreNotEqual(SiginakPose.Door, BoardPlayKit.Rig.Current, "vuruş kamerayı kapıya döndürmez");

            // Teleks: devirden sonra OLAY duyurusu
            var lines = ShiftPlayKit.Telex.Lines;
            int handover = -1, announce = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].status == Loc.T("VARDİYA DEVREDİLDİ")) handover = i;
                if (lines[i].status == Loc.T("OLAY")) announce = i;
            }
            string expected = Loc.F("{0} · tutanak kapıya bırakıldı. Karar verilmeden vardiya kapanmaz.", ShelterEventData.Title("konvoy"));
            Assert.Greater(announce, handover, "OLAY satırı VARDİYA DEVREDİLDİ'den sonra (" + string.Join(" / ", lines.Select(l => l.status + " · " + l.message)) + ")");
            Assert.GreaterOrEqual(handover, 0, "VARDİYA DEVREDİLDİ satırı");
            Assert.AreEqual(expected, lines[announce].message);
            Assert.AreEqual(1, telex.Count(t => t.status == Loc.T("OLAY")), "duyuru bir kez");

            // Kapı panosundaki tutanak: EVRAK sönük, kâğıdın kendi etiketi, kapı lambası
            var d = Flow.Last;
            Assert.IsNotNull(d, "tutanağın verisi");
            Assert.AreEqual(ShelterEventData.Title("konvoy"), Face.Title.text, "başlık");
            Assert.AreEqual(Sim.ShelterEventOptions().Count, Face.RowCount, "satır sayısı");
            Assert.IsFalse(Face.Overflowing, "taşma yok");
            AssertAtDoor("geliş");
            Assert.AreEqual(Loc.T("Karar bekliyor: al, bir satır seç, damgala."), View.DoorLine, "panodaki kâğıdın satırı");
            Assert.IsFalse(ShiftPlayKit.Tray.TargetLight != null && ShiftPlayKit.Tray.TargetLight.enabled, "EVRAK'ın hedef ışığı kapalı");

            // KAPI tuşu ve kapının hedefi belgeyi gösterir (kapıda grup yokken; grup varsa aday yazıları kalır)
            var key = K.DoorKey;
            Assert.IsTrue(key.Attention, "kapıda belge varken KAPI tuşunun ışığı yanar");
            var doorTarget = ShiftPlayKit.Get<DeskTarget>(K.Admission.DoorController, "target");
            if (!group)
            {
                Assert.AreEqual(Loc.T("KAPI · BELGE VAR"), key.Target.HoverTitle, "KAPI tuşunun başlığı");
                Assert.AreEqual(Loc.T("Kapıya bir belge bırakıldı: kapının yanındaki çekmeceden al."), key.Target.Line, "KAPI tuşunun satırı");
                if (doorTarget != null)
                    Assert.AreEqual(Loc.T("Kapıya bir belge bırakıldı: yanındaki çekmeceden al."), doorTarget.Line, "kapı hedefinin satırı");
            }

            // EVRAK'a tık kapıdaki tutanağı getirmez (eski tepsi yolu açılır; burada yalnız köprünün yanıtı)
            Assert.IsFalse(Flow.TakeFromTray(), "EVRAK tıkı kapıdaki tutanağı getirmez");
            Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, "tutanak kapıda kaldı");

            // Şalter: olay bekliyor
            yield return BoardPlayKit.Frames(2);
            var sw = ShiftPlayKit.Switch;
            Assert.AreEqual(Loc.T("olay bekliyor"), sw.LockPlate, "plaka");
            Assert.AreEqual(Loc.F("{0} Tutanak kapının çekmecesinde.", Sim.ShelterEventPrintCheck()), sw.LockLine, "üzerine gelme satırı: Core gerekçesi ve tutanağın yeri");
            Assert.IsNotNull(sw.LockLine);
            Assert.AreEqual(ShiftPhase.Locked, sw.Phase, "şalter kilitli");
            var mark = ShiftPlayKit.Mark();
            ShiftPlayKit.ClickSwitch();
            yield return BoardPlayKit.Frames(3);
            ShiftPlayKit.ClickSwitch();
            yield return BoardPlayKit.Frames(3);
            Assert.IsFalse(Sim.Board.Printed, "açık olay varken fiş basılmaz");
            ShiftPlayKit.AssertUnchanged(mark, "kilitli şaltere basış");
            Assert.AreEqual(Sim.ShelterEventPrintCheck(), Sim.PrintShift().Msg, "Core da reddeder (aynı gerekçe)");
            ShiftPlayKit.AssertUnchanged(mark, "reddedilen basım");

            // Panodan ele al (K8)
            sounds.Clear();
            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.Frames(1);
            CollectionAssert.Contains(sounds, ShelterEventSound.ToHand);
            Assert.IsFalse(Flow.AtDoor, "elde tutanak kapıda sayılmaz");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "elde tutanak kapıda belge sayılmaz");
            Assert.IsTrue(BoardPlayKit.Surface.InputBlocked, "tutanak eldeyken masa kilitli");
            Assert.IsTrue(BoardPlayKit.Rig.InputSuspended, "tutanak eldeyken kamera kısayolları askıda");
            Assert.IsTrue(View.HitArea.enabled, "elde çarpıştırıcı açık");

            // 2. satırı (reddet) gerçek tıkla işaretle: komutsuz
            int reject = RowIndex("reddet");
            yield return ClickRow(reject);
            Assert.AreEqual("reddet", Flow.Ui.SelectedId, "satır işaretlendi");
            Assert.IsTrue(Flow.Last.ConfirmReady);
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, "elde ışık söner");
            // Ek 4 · E3 9d (K50, SORU K8R-14): KARAR kutusunda seçili satırın adı, altında ayrı siyah düğme "KARARI DAMGALA"
            Assert.AreEqual(Loc.F("{0} · {1}", reject + 1, ShelterEventData.OptionName("konvoy", "reddet")), Face.ConfirmText.text, "KARAR kutusundaki seçim");
            Assert.IsTrue(Face.ConfirmButton != null && Face.ConfirmButton.gameObject.activeInHierarchy, "KARARI DAMGALA düğmesi görünür");
            Assert.AreEqual(Loc.T("KARARI DAMGALA"), Face.ConfirmButton.text, "düğmenin yazısı (DeskLocText)");
            CollectionAssert.Contains(sounds, ShelterEventSound.Mark);
            ShiftPlayKit.AssertUnchanged(mark, "satır işareti");

            // KARAR kutusu: tek komut
            yield return ClickConfirm();
            var since = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, since.Count, "karar tek komut (" + ShiftPlayKit.Describe(since) + ")");
            Assert.AreEqual("event_decide", since[0].kind);
            Assert.AreEqual("reddet", since[0].a);
            Assert.IsNull(Sim.PendingShelterEvent, "olay kapandı");
            CollectionAssert.Contains(sounds, ShelterEventSound.Stamp, "iz sesi");
            Assert.IsTrue(Face.StampVisible, "KARARA BAĞLANDI izi");
            Assert.AreEqual(Loc.T("KARARA BAĞLANDI"), Face.StampLine1.text);
            Assert.IsTrue(telex.Any(t => t.status == Loc.T("KARAR") &&
                t.message == Loc.F("{0}: {1}", ShelterEventData.Title("konvoy"), ShelterEventData.OptionName("konvoy", "reddet"))), "teleks KARAR satırı");
            yield return WaitFiled();
            Assert.IsFalse(BoardPlayKit.Rig.InputSuspended, "kamera askısı kalktı");
            Assert.IsFalse(UnderDoorBoard, "gönderilen kâğıt gizlendi ve yeniden tepsinin çocuğu");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "kapıda belge kalmadı");
            if (!group) Assert.IsFalse(K.Door.Knocking, "karardan sonra kapı lambası söner");
            yield return BackToDesk();
            Assert.IsFalse(BoardPlayKit.Surface.InputBlocked, "karardan sonra masa açık");
            Assert.IsNull(ShiftPlayKit.TrayTarget.TitleOverride, "EVRAK etiketi eski hâline döndü");
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, "karardan sonra hedef ışığı söner");
            Assert.IsFalse(ShiftPlayKit.Tray.TargetLight != null && ShiftPlayKit.Tray.TargetLight.enabled, "hedef ışığı kapalı");

            // Şalter yeniden basar
            yield return BoardPlayKit.WaitFor(() => sw.Phase == ShiftPhase.Ready && !sw.Moving, 3, "şalter hazıra dönmedi (" + sw.Phase + " / " + sw.LockPlate + ")");
            Assert.IsNull(sw.LockPlate, "kilit kalktı");
            yield return ShiftPlayKit.PrintToTongue();
            Assert.IsTrue(Sim.Board.Printed, "karardan sonra fiş basılır");
        }

        // ================================================================== P3 · kapalı seçenek

        /// <summary>
        /// "kabul" kapalıyken (alarm eşiğe çok yakın): satıra gerçek tık ve 1 tuşu ret sesi verir, not satırına "KAPALI · gerekçe" yazar;
        /// seçimsiz KARAR ve Enter "Önce bir satır seç." ile reddedilir. Hiçbiri komut yazmaz, RNG çekmez.
        /// </summary>
        [UnityTest]
        public IEnumerator ClosedOption_DeniesWithReason_WithoutCommand()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen(ConvoyOnly(1000)));
            RequireWired();
            Listen();
            yield return WaitDoor("kayıttan devam");
            var closed = Sim.ShelterEventOptions().Single(o => o.Id == "kabul");
            Assert.IsFalse(closed.Open, "kabul kapalı (convoyAlarm büyük)");
            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.Frames(1);
            var mark = ShiftPlayKit.Mark();

            int row = RowIndex("kabul");
            Assert.IsFalse(Flow.Last.Rows[row].Enabled);
            Assert.AreEqual(Loc.T("KAPALI"), Face.RowStampText(row).text, "KAPALI izi");
            Assert.IsTrue(Face.RowStampText(row).gameObject.activeInHierarchy, "KAPALI izi görünür");
            sounds.Clear();
            yield return ClickRow(row);
            Assert.IsNull(Flow.Ui.SelectedId, "kapalı satır işaretlenmez");
            CollectionAssert.AreEqual(new[] { ShelterEventSound.Deny }, sounds, "ret sesi");
            Assert.AreEqual(Loc.F("KAPALI · {0}", closed.ClosedReason), Face.Note.text, "not satırında gerekçe");

            sounds.Clear();
            yield return BoardPlayKit.PressKey(Key.Digit1 + row);
            CollectionAssert.AreEqual(new[] { ShelterEventSound.Deny }, sounds, "tuşla da ret");

            sounds.Clear();
            yield return ClickConfirm();
            CollectionAssert.AreEqual(new[] { ShelterEventSound.Deny }, sounds, "seçimsiz KARAR ret");
            Assert.AreEqual(Loc.T("Önce bir satır seç."), Face.Note.text);
            yield return BoardPlayKit.PressKey(Key.Enter);
            Assert.AreEqual(ShelterEventPaperView.Where.Hand, View.State, "ret kâğıdı elde bırakır");
            Assert.AreEqual("konvoy", Sim.PendingShelterEvent?.Kind, "olay açık kaldı");
            Assert.AreEqual(Loc.F("önce bir satır seç ({0})", (RowIndex("reddet") + 1).ToString(CultureInfo.InvariantCulture)), Face.ConfirmText.text,
                "KARAR ipucu yalnız açık satırı sayar");

            // Çekmeceye geri koy, masaya dön, dili değiştir: çekmecedeki kâğıt yeni dilde, son ret (eski dilde) taşınmaz
            yield return BoardPlayKit.PressKey(Key.Escape);
            yield return WaitBack("Esc");
            Assert.AreEqual(SiginakPose.Door, BoardPlayKit.Rig.Current, "Esc: kamera K8D'den K8'e döner");
            yield return BackToDesk();
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            yield return BoardPlayKit.Frames(2);
            AssertEnglish("çekmecede EN");
            Assert.IsFalse(Face.Note.gameObject.activeInHierarchy && !string.IsNullOrEmpty(Face.Note.text), "geri konunca son ret silinir: " + Face.Note.text);
            yield return ShiftPlayKit.TakeFromDoor(View, "EN'de yeniden al");
            yield return BoardPlayKit.Frames(1);
            AssertEnglish("elde EN");
            Assert.IsFalse(Face.Note.gameObject.activeInHierarchy && !string.IsNullOrEmpty(Face.Note.text), "yeniden ele alınca eski ret yok: " + Face.Note.text);
            Assert.AreEqual(Loc.F("önce bir satır seç ({0})", (RowIndex("reddet") + 1).ToString(CultureInfo.InvariantCulture)), Face.ConfirmText.text);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.Frames(1);
            ShiftPlayKit.AssertUnchanged(mark, "kapalı seçenek, seçimsiz karar, dil ve çekmece");
        }

        /// <summary>Kâğıdın görünen yazılarında (kişi adları dışında) Türkçe harf yok.</summary>
        static void AssertEnglish(string what)
        {
            foreach (var t in Face.Texts.Where(x => x.gameObject.activeInHierarchy && !string.IsNullOrEmpty(x.text)))
            {
                string text = t.text;
                foreach (var p in Sim.Board.People) text = text.Replace(p.Name, "");
                Assert.IsFalse(text.Any(c => TurkishOnly.IndexOf(c) >= 0), what + ": Türkçe harf: " + t.name + " = " + t.text);
            }
        }

        // ================================================================== P4 · kayıttan devam, tuşla karar

        /// <summary>
        /// Açık olayla kayıttan devam: tutanak animasyonsuz çekmecede (vuruş yok), OLAY teleksi yeniden basılmaz, yükleme komut yazmaz,
        /// şalter kilitli. Tutanak okunup çekmeceye geri konunca, yeniden devamda çekmece kapalı ve tutanak içindedir. Çekmeceden alınan
        /// kâğıtta 1–3 tuşları işaretler, aynı tuşa ikinci basış işareti kaldırır, Enter karar verir (<c>event_decide:kabul</c>).
        /// </summary>
        [UnityTest]
        public IEnumerator Continue_RestoresPaperAtTheDoor_AndKeysDecide()
        {
            yield return K.Begin();
            var fixture = ConvoyOpen(ConvoyOnly());
            int saved = fixture.Record.commands.Count;
            yield return K.ContinueFrom(fixture);
            RequireWired();
            Listen();
            Assert.AreEqual(saved, Sim.Record.commands.Count, "yükleme komut yazmaz");
            Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, "tutanak çekmecede (animasyonsuz)");
            Assert.IsFalse(View.Moving, "düşüş yok");
            Assert.IsFalse(K.Door.KnockPlaying, "kayıttan devamda kapı vurmaz");
            yield return BoardPlayKit.Frames(3);
            Assert.IsEmpty(telex, "kayıttan devamda teleks yeniden basılmaz");
            CollectionAssert.DoesNotContain(sounds, ShelterEventSound.Drop, "düşüş sesi yok");
            Assert.AreEqual(0, doorSounds.Count(AdmissionSound.Knock), "kayıttan devamda vuruş sesi yok (" + doorSounds + ")");
            AssertAtDoor("kayıttan devam");
            Assert.AreEqual(Loc.T("olay bekliyor"), ShiftPlayKit.Switch.LockPlate);

            // Okunup çekmeceye geri konan tutanak yeniden devamda yine çekmecede (çekmece kapalı)
            yield return TakeFromDoorThenBack("devamdan önce");
            Assert.AreEqual(saved, Sim.Record.commands.Count, "ele alıp geri koymak komut yazmaz");
            yield return ShiftPlayKit.Continue();
            RequireWired();
            Listen();
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(saved, Sim.Record.commands.Count, "ikinci yükleme de komut yazmaz");
            Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, "tutanak devamda çekmecede");
            Assert.IsFalse(ShiftPlayKit.Drawer.IsOpen, "devamda çekmece kapalı");
            Assert.IsFalse(View.Moving, "ikinci devamda düşüş yok");
            Assert.IsFalse(K.Door.KnockPlaying, "ikinci devamda kapı vurmaz");
            yield return BoardPlayKit.Frames(1);
            AssertAtDoor("ikinci devam");

            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.Frames(1);
            var mark = ShiftPlayKit.Mark();
            int accept = RowIndex("kabul");
            yield return BoardPlayKit.PressKey(Key.Digit1 + accept);
            Assert.AreEqual("kabul", Flow.Ui.SelectedId, "tuş satırı işaretler");
            Assert.IsTrue(Face.RowCross(accept).gameObject.activeInHierarchy, "işaret kutusunda × (Ek 4 · E3 9d)");
            yield return BoardPlayKit.PressKey(Key.Digit1 + accept);
            Assert.IsNull(Flow.Ui.SelectedId, "ikinci basış işareti kaldırır");
            yield return BoardPlayKit.PressKey(Key.Digit1 + accept);
            ShiftPlayKit.AssertUnchanged(mark, "işaretleme");
            double supplies = Sim.Shelter.Supplies;
            yield return BoardPlayKit.PressKey(Key.Enter);
            var since = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, since.Count, ShiftPlayKit.Describe(since));
            Assert.AreEqual("event_decide", since[0].kind);
            Assert.AreEqual("kabul", since[0].a);
            Assert.Greater(Sim.Shelter.Supplies, supplies, "konvoy erzak getirdi");
            yield return WaitFiled();
            yield return BoardPlayKit.Frames(2);
            Assert.IsNull(ShiftPlayKit.Switch.LockPlate, "kilit kalktı");

            // İkiz: kayıt yeniden oynatılınca aynı oyun
            Assert.AreEqual(ShiftPlayKit.Fingerprint(Sim), ShiftPlayKit.Fingerprint(ShiftPlayKit.Twin()), "event_decide yeniden oynatılır");
        }

        // ================================================================== P7 · Esc ve sağ tık

        /// <summary>
        /// Baskın sahnesi yüklenince oda kapanır, dönüşte yeniden açılır (<c>SiginakRaidLink</c>; köprüler <c>OnEnable</c>'da). Aynı kaydın
        /// sunumu sürer: çekmecedeki tutanak çekmecede kalır, vuruş yok; okunup geri konan tutanak da çekmecededir ve çekmece açık kalır;
        /// ebeveyn değişimi hiyerarşi hatası vermez (oda açılırken değil, kâğıdın sonraki karesinde).
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator RoomReenabled_KeepsThePaperWhereItWas()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen(ConvoyOnly()));
            RequireWired();
            Listen();
            var room = Flow.transform.parent.gameObject;
            Assert.AreEqual("SiginakRoom", room.name, "olay denetleyicisi odanın çocuğu");
            var mark = ShiftPlayKit.Mark();

            AssertAtDoor("başta");
            int knocks = doorSounds.Count(AdmissionSound.Knock);
            room.SetActive(false);
            yield return BoardPlayKit.Frames(1);
            room.SetActive(true);
            yield return BoardPlayKit.Frames(3);
            AssertAtDoor("oda yeniden açıldı");
            Assert.AreEqual(knocks, doorSounds.Count(AdmissionSound.Knock), "yeniden açılış kapıyı vurdurmaz");

            yield return TakeFromDoorThenBack("çekmeceden al");
            yield return BackToDesk();
            Assert.IsTrue(ShiftPlayKit.Drawer.IsOpen, "çekmece açık kaldı");
            room.SetActive(false);
            yield return BoardPlayKit.Frames(1);
            room.SetActive(true);
            yield return BoardPlayKit.Frames(3);
            Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, "geri konan tutanak çekmecede kalır (" + View.State + ")");
            Assert.Less(Vector3.Distance(View.transform.position, View.DoorAnchor.position), 0.002f, "kâğıt çekmecenin çapasında");
            Assert.IsTrue(UnderDoorBoard, "kâğıt tablanın çocuğu");
            Assert.IsTrue(ShiftPlayKit.Drawer.IsOpen, "aynı kayıtta çekmece açık kalır");
            Assert.IsTrue(Flow.AtDoor && K.Admission.DeliveryWaiting, "kapıda belge var");
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, "EVRAK ışığı sönük");
            Assert.AreEqual(knocks, doorSounds.Count(AdmissionSound.Knock), "vuruş yok");
            ShiftPlayKit.AssertUnchanged(mark, "oda açılıp kapanması komut yazmaz");
            Unlisten();
        }

        /// <summary>
        /// Çekmeceden (K8) alınan tutanağı (K8D'de okunur) elde Esc çekmeceye geri koyar (komutsuz), kamera K8'e döner, askı kalkar, EVRAK'ın ışığı sönük
        /// kalır. Çekmece açık kalır: yeniden alınan tutanağı sürüklemesiz sağ tık ve kâğıdın boş yerine tık da çekmeceye koyar.
        /// </summary>
        [UnityTest]
        public IEnumerator EscAndRightClick_PutThePaperBack()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen(ConvoyOnly()));
            RequireWired();
            Listen();
            var mark = ShiftPlayKit.Mark();
            var pose = BoardPlayKit.Rig.Current;
            Assert.AreEqual(SiginakPose.Desk, pose, "kayıttan devamda kamera K1'de");

            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.Frames(1);
            yield return BoardPlayKit.PressKey(Key.Escape);
            yield return WaitBack("Esc");
            CollectionAssert.Contains(sounds, ShelterEventSound.ToTray);
            Assert.Less(Vector3.Distance(View.transform.position, View.DoorAnchor.position), 0.002f, "kâğıt çekmecenin çapasında");
            Assert.IsTrue(UnderDoorBoard, "geri konan kâğıt tablanın çocuğu");
            Assert.IsTrue(Flow.AtDoor, "tutanak yine çekmecede bekliyor");
            Assert.IsTrue(K.Admission.DeliveryWaiting, "kapıda belge var");
            Assert.AreEqual(SiginakPose.Door, BoardPlayKit.Rig.Current, "Esc: kamera K8D'den K8'e döner (kapının geri zincirine ulaşmaz)");
            Assert.IsFalse(BoardPlayKit.Rig.InputSuspended, "askı kalktı");
            Assert.IsFalse(SettingsCabinet.Instance != null && SettingsCabinet.Instance.IsOpen, "Esc ayarları açmaz");
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, "EVRAK'ın ışığı sönük");
            Assert.IsTrue(ShiftPlayKit.Drawer.IsOpen, "çekmece açık kaldı");

            yield return ShiftPlayKit.TakeFromDoor(View, "yeniden al");
            yield return BoardPlayKit.RightDrag(BoardPlayKit.ScreenCentre, Vector2.zero, 0);
            yield return WaitBack("sağ tık");
            Assert.AreEqual(SiginakPose.Door, BoardPlayKit.Rig.Current, "sağ tık: kamera K8D'den K8'e döner");

            yield return ShiftPlayKit.TakeFromDoor(View, "üçüncü kez al");
            yield return ClickPaper(new Vector2(12, 12), "kâğıdın boş köşesi");
            yield return WaitBack("boş yere tık");

            Assert.AreEqual("konvoy", Sim.PendingShelterEvent?.Kind);
            ShiftPlayKit.AssertUnchanged(mark, "çekmeceye dönüş");
            yield return BackToDesk();
            Assert.AreEqual(pose, BoardPlayKit.Rig.Current, "masaya dönüldü");
        }

        /// <summary>
        /// Rev6 3.18 (K8D): çekmeceden alınan tutanak okuma pozunda okunur: kamera çekmeceye bakan K8D'ye oturur, kâğıt ekranın solunda;
        /// gövde ve sütun değerleri ≥ 20 px, sütun başlıkları ≥ 14 px (1080p). Satıra gerçek ışınla tık işaretler; Esc kâğıdı çekmeceye
        /// koyar ve kamera K8'e döner (komut yok); karar verilince kâğıt tablaya konur, kamera K8D'de kolun yanında kalır. Ek 4 · E3 9 düzeltmesi
        /// (doğrulayıcı bulgu 1): ele gelirken, dönerken ve dosyalanırken kâğıt kare kare PostWorld'de, ışıklı Quad kapalı, örtünün
        /// kazancı çekmecedeki parlaklık ile 1 arasında ve sıçramadan; kâğıdın boş noktasının ekrandaki L*'ı eldekinin %60'ından aşağı
        /// inmez (önce ≈ 0,3 s L* ≈ 8'e kararıyordu) (<see cref="PaperWatch"/>). Ek 4 · E4 7b: uçlarda çapraz geçiş; ışıklı Quad yalnız
        /// örtücülük 1'in altındayken açık; iniş ucunda (çekmeceye dönüş, tablaya iniş) ardışık karelerin ΔE00'ı ≤ 5 (lamba durumu
        /// sabitken). Ele alış ucu ölçülmez (Ek4-S112, SORU-7-B). Ek 4 · E4C C1 (cevap 8 (a),
        /// Ek4-S115): iki yoklama noktası mürekkepsiz kâğıtta, sol sayfa payında, yerleri temadan; blok el ölçeğindeyken mürekkebe değerse
        /// test açık mesajla kırılır (mürekkep koruması; K8 çekmecesindeki uç çiftlerinde blok kenar çizgisini ve kâğıdın dışını da içerir,
        /// orada sav yok, Ek4-S134). Ek 4 · E4C C1b (Ek4-S136'nın cevabı, 8 Aralık 2026): renk 3 × 3 bloğun ortalaması değil, noktanın
        /// çevresindeki boş kâğıt yamasının ortancası (yalnız kâğıdın içinde kalan, mürekkep korumasının mürekkepsiz saydığı pikseller;
        /// kenar çizgisi ve kâğıt dışı girmez); görüntü <c>AsyncGPUReadback</c> ile okunur (gözcü GPU'yu beklemez, uç çiftlerinin kare
        /// süresini kendisi uzatmaz). Ölçüt ve eşik aynı.
        /// </summary>
        [UnityTest]
        public IEnumerator K8D_TakeFocusesDocRead_TextIs20px()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen(ConvoyOnly()));
            RequireWired();
            Listen();
            yield return WaitDoor("kayıttan devam");
            var rig = BoardPlayKit.Rig;
            Assert.IsTrue(rig.TryGetPose(SiginakPose.DocRead, out _), "sahnede K8D (DocRead) yuvası");
            var mark = ShiftPlayKit.Mark();
            var watch = new PaperWatch();
            try
            {
                yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
                yield return BoardPlayKit.WaitFor(() => !rig.InTransition, 2, "kamera K8D'ye oturmadı");
                yield return BoardPlayKit.Frames(2);
                Assert.AreEqual(SiginakPose.DocRead, rig.Current, "kâğıt elde: K8D");
                Assert.IsTrue(rig.InputSuspended, "kâğıt eldeyken kamera kısayolları askıda");
                var cam = BoardPlayKit.View;
                var centre = cam.WorldToScreenPoint(View.transform.position);
                Assert.Less(centre.x, cam.pixelWidth * 0.45f, "kâğıt ekranın solunda (" + centre.x + " / " + cam.pixelWidth + ")");
                float value = ShelterEventPaperFace.ValuePx - 0.5f;
                Assert.GreaterOrEqual(K.ScreenPx(Face.Body, cam), 19.5f, "gövde ≥ 20 px");
                Assert.GreaterOrEqual(K.ScreenPx(Face.RowCost(0), cam), value, "bedel ≥ 20 px");
                int withRisk = Flow.Last.Rows.FindIndex(r => !string.IsNullOrEmpty(r.Risk) && r.Enabled);
                if (withRisk >= 0) Assert.GreaterOrEqual(K.ScreenPx(Face.RowRisk(withRisk), cam), value, "risk ≥ 20 px");
                foreach (var t in new[] { Face.ColDecision, Face.ColCost, Face.ColRisk })
                    Assert.GreaterOrEqual(K.ScreenPx(t, cam), 13.5f, t.name + " ≥ 14 px");
                Note("K8D gövde " + K.ScreenPx(Face.Body, cam).ToString("0.0", CultureInfo.InvariantCulture) + " px, kâğıt merkezi x " + centre.x.ToString("0", CultureInfo.InvariantCulture));

                int row = RowIndex("reddet");
                yield return ClickRow(row);
                Assert.AreEqual("reddet", Flow.Ui.SelectedId, "gerçek tık satırı işaretler");
                yield return BoardPlayKit.PressKey(Key.Escape);
                yield return WaitBack("Esc");
                Assert.AreEqual(SiginakPose.Door, rig.Current, "Esc: kâğıt çekmeceye, kamera K8'e");
                Assert.IsFalse(rig.InputSuspended, "askı kalktı");
                ShiftPlayKit.AssertUnchanged(mark, "K8D okuması komut yazmaz");

                yield return ShiftPlayKit.TakeFromDoor(View, "yeniden al");
                yield return BoardPlayKit.WaitFor(() => !rig.InTransition, 2, "kamera K8D'ye oturmadı (ikinci)");
                Assert.AreEqual(SiginakPose.DocRead, rig.Current, "yeniden K8D");
                if (Flow.Ui.SelectedId != "reddet") yield return ClickRow(RowIndex("reddet"));
                yield return ClickConfirm();
                Assert.IsNull(Sim.PendingShelterEvent, "karar verildi");
                yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Outbox && !Flow.Busy, 4,
                    "karara bağlanan tutanak çekmeceye konmadı (" + View.State + ")");
                Assert.AreEqual(SiginakPose.DocRead, rig.Current, "karardan sonra kamera kolun yanında kalır");
                // Askıyı denetleyicinin Update'i (SyncSuspend) kaldırır: Busy'nin düştüğü karenin ardından bir kare
                yield return BoardPlayKit.Frames(1);
                Assert.IsFalse(rig.InputSuspended, "askı kalktı");
                // Ek 4 · E4 7b: tablaya oturduktan sonraki çapraz geçiş de kayda girer (bitene dek izlenir)
                yield return BoardPlayKit.WaitFor(() => !View.Settling, 2, "tabladaki çapraz geçiş bitmedi");
                Assert.IsFalse(View.PostWorld, "geçişten sonra ışıklı Quad");
                yield return BoardPlayKit.Frames(2);
                // Ek 4 · E4C C1b: izleme durur, bekleyen okumalar boşaltılır (gelmeyen ya da hatalı okuma AssertSmooth'ta kırar)
                yield return watch.Drain();
            }
            finally { watch.Dispose(); }
            watch.AssertSmooth();
            Unlisten();
        }

        /// <summary>
        /// Ek 4 · E3 9 düzeltmesi (doğrulayıcı bulgu 1): tutanağın kare kare kaydı (her karenin sonunda): durumu, PostWorld'ü, ışıklı
        /// Quad'ın açıklığı, PostWorld örtüsünün alfası, oda ışığı ve kâğıdın boş noktasının (<see cref="bottomMm"/>) ekrandaki L*'ı (kamera
        /// küçük bir dokuya yeniden çizilir; PostWorld katmanı dahil; <c>ShiftClosePlayTests</c>'in yöntemi). Doku ve kayıt
        /// <see cref="Dispose"/>'da bırakılır. Ek 4 · E4 7b: örtücülük (<see cref="ShelterEventPaperView.Cover"/>), çekmece lambasının görünen
        /// durumu ve kâğıdın L*a*b*'si (tablada beklerken de: uç karelerin iki yanı).
        /// <para>Ek 4 · E4C C1 (cevap 8 (a), Ek4-S115): iki yoklama noktası mürekkepsiz kâğıtta, sol sayfa payında, yerleri temadan
        /// (<see cref="bottomMm"/>, <see cref="topMm"/>); kayda giren her karede mürekkep koruması (<see cref="Measure"/>,
        /// <see cref="AssertInkFree"/>). Önce sabit (60; 95) ve (140; 24) mm: alt nokta seçili satır bandının ve damganın içindeydi, blok
        /// iniş karelerinde onlara değiyordu; sav kararsızdı (E4 12ab: tek başına altı koşuda 2 geçti).</para>
        /// <para>Ek 4 · E4C C1b (Ek4-S136'nın cevabı: "yama + async okuma"): C1'in 3 × 3 bloğu iki kipte kırılıyordu: geçiş kipi (testin kendi
        /// <c>ReadPixels</c>'i GPU'yu bekleyip tek bir kareyi 22–26 ms'ye uzatıyor, Outbox'un çapraz geçişi o karede 5,2–5,8) ve varış kipi
        /// (çekmecede kâğıt ≈ 61 × 20 px; son dosyalama karesinde bloğun kâğıt kenarına göre piksel evresi tek karelik kararma, 5,8–6,1).
        /// Şimdi: (1) görüntü <c>AsyncGPUReadback</c> ile okunur: istek kare N'de verilir, veri gelince kare N'nin kaydına yazılır (kare sırası,
        /// kare süresi ve kâğıdın izdüşümü isteğin karesinden); gelmeyen ya da hatalı okuma test açık mesajla kırar (<see cref="Drain"/>,
        /// <see cref="AssertSmooth"/>). (2) Renk noktanın çevresindeki boş kâğıt yamasının ortancası (<see cref="PatchOf"/>,
        /// <see cref="Median"/>): kâğıdın içinde kalan ve mürekkep korumasının mürekkepsiz saydığı pikseller; kenar çizgisi ve kâğıt dışı
        /// yamaya girmez; sınır her karede kâğıdın o karedeki izdüşümünden (yerel Jacobian). Yama boş kalırsa test kırılır (kare atlanmaz).</para>
        /// </summary>
        sealed class PaperWatch : IDisposable
        {
            /// <summary>
            /// Ek 4 · E4C C1: bir yoklama noktasının o karedeki mürekkep payı. <see cref="clear"/> ≥ 0: blok (yarı ayak izi
            /// <see cref="foot"/>) ve <see cref="InkMarginMm"/> en yakın mürekkebe (<see cref="ink"/>, kutusuna <see cref="dist"/> mm) değmez.
            /// <see cref="fine"/>: blok koruma kararı verecek kadar küçük (<see cref="PaperWatch.fineMm"/>). E4C C1 düzeltmesi: mürekkebin adı
            /// yalnız yazılırken okunur (kare başına dizgi ayırması yok); <see cref="fine"/> olmayan karede pay yalnız kenar çizgisine göre
            /// (<see cref="CollectInks"/>).
            /// </summary>
            struct Guard
            {
                public float clear, dist;
                public UnityEngine.UI.Graphic ink;
                public Vector2 foot;
                public bool fine;

                public string Describe() => "en yakın mürekkep " + InkName(ink) + (fine ? "" : " (iri blok: yalnız kenar çizgisi)") + " "
                    + dist.ToString("0.00", CultureInfo.InvariantCulture) + " mm, ayak izi "
                    + foot.x.ToString("0.00", CultureInfo.InvariantCulture) + " × " + foot.y.ToString("0.00", CultureInfo.InvariantCulture)
                    + " mm + " + InkMarginMm.ToString("0.0", CultureInfo.InvariantCulture) + " mm, pay " + clear.ToString("0.00", CultureInfo.InvariantCulture) + " mm";
            }

            struct Frame
            {
                public int frame;
                public ShelterEventPaperView.Where state;
                public bool postWorld, quad;
                public float shade, room, lstar, cover;
                /// <summary>Ele alışın ton geçişi sürüyordu (<see cref="ShelterEventPaperView.Toning"/>).</summary>
                public bool toning;
                public int lamp;
                /// <summary>Ek 4 · E4C C1: karenin süresi (ms; uç çiftlerinde geçişin kare başına adımı buna bağlı).</summary>
                public float dt;
                /// <summary>
                /// Ek 4 · E4C C1 düzeltmesi: gözcünün o karedeki kendi işi (ms; <see cref="inkWork"/> yalnız mürekkep koruması ve yamalar)
                /// ve karenin yönetilen bellek ayırması (bayt, bir önceki karenin sayacı; −1: sayaç yok). Kare süresinin ne kadarının testten
                /// geldiğini gösterir (günlük). E4C C1b: GPU beklemesi yok (çizim, mürekkep koruması, yamalar ve okuma isteği).
                /// </summary>
                public float work, inkWork;
                /// <summary>
                /// Ek 4 · E4C C1 düzeltmesi: gözcünün işinin çizim (<c>cam.Render</c> + <c>Blit</c>) payı (ms). E4C C1b: <see cref="request"/>
                /// <c>AsyncGPUReadback</c> isteğinin süresi (C1'in <c>ReadPixels</c>'i GPU'yu bekliyordu; artık okuma yok).
                /// </summary>
                public float render, request;
                public long alloc;
                /// <summary>Alt yoklama noktasının (<see cref="PaperWatch.bottomMm"/>) yamasının L*a*b*'si; <see cref="lstar"/> buradan.</summary>
                public Vector3 lab;
                /// <summary>Ek 4 · E4 7b: kâğıdın üst bandındaki boş nokta (<see cref="PaperWatch.topMm"/>; dinlenmede gölgede; ışıklı ↔ PostWorld tonu en uzak).</summary>
                public Vector3 top;
                /// <summary>Sağ sayfa payındaki nokta (<see cref="PaperWatch.rightMm"/>): çekmecenin ışığında kâğıdın açık yarısı.</summary>
                public Vector3 right;
                /// <summary>Ek 4 · E4C C1: iki noktanın mürekkep payı (alt, üst).</summary>
                public Guard gb, gt;
                /// <summary>
                /// Ek 4 · E4C C1b: iki yamanın piksel sayısı (alt, üst). −1: kare ölçülmedi ya da nokta görüntünün dışında (C1'deki gibi
                /// ölçülmez); 0: noktanın çevresinde kâğıdın içinde mürekkepsiz piksel yok (kayda giren karede test kırılır).
                /// </summary>
                public int nb, nt, nr;
                /// <summary>Ek 4 · E4C C1b: okuma istendi, veri henüz gelmedi (<see cref="PaperWatch.Drain"/>'den sonra kalırsa test kırılır).</summary>
                public bool pending;
                /// <summary>Ek 4 · E4C C1b: okuma hatayla döndü (test kırılır).</summary>
                public bool failed;
                /// <summary>Ek 4 · E4C C1b: verinin geldiği kare (gecikme günlüğü).</summary>
                public int arrived;
                /// <summary>Ek 4 · E4C C1b: alt yamanın penceresinin yarı boyu (kâğıdın y'si, mm) ve pikselin yarı ayak izi (mm, iri eksen; günlük).</summary>
                public float window, pixel;
            }

            /// <summary>
            /// Ek 4 · E4C C1: yoklama noktalarının dikey yeri (mm, kâğıdın üstünden). Alt nokta 70'te (kâğıdın ortası; 25 Aralık 2026'ya kadar 95: yeni
            /// çekmecede kâğıt 18° yatık, 90 mm'den aşağısını K8'den bakınca ön kapak örter; E3 9'dan beri
            /// <see cref="Frame.lstar"/> burada), üst nokta 40'ta (25 Aralık 2026'ya kadar
            /// 24: yeni çekmecede tam krem ve amber ışığın sınırında, kâğıt kımıldadıkça yama öbür yana kayıyordu). Yatay yer temadan (payın ortası).
            /// </summary>
            const float BottomY = 70f, TopY = 40f;

            /// <summary>Ek 4 · E4C C1: koruma payı (mm): bloğun ayak izinin üstüne (SDF yazının yumuşak kenarı, kenar örneklemesi).</summary>
            const float InkMarginMm = 0.5f;

            /// <summary>Ek 4 · E4C C1: payın kayan nokta toleransı (mm; alt noktanın bloğu <see cref="fineMm"/>'de kenara ve banda tam değer).</summary>
            const float ClearEpsMm = 1e-3f;

            /// <summary>
            /// Ek 4 · E4C C1: 3 × 3 bloğun noktadan her ekran ekseninde en çok uzandığı yer (px): blok RoundToInt − 1 … + 1 pikselden
            /// okunuyordu, yani 1,5 px + 1 px yuvarlama. E4C C1b: blok okunmuyor; mürekkep koruması savı (<see cref="AssertInkFree"/>)
            /// aynı çevreyle kalır: el ölçeğinde noktanın ± 2,5 px'lik çevresi (yamanın merkezi) mürekkebe değmez.
            /// </summary>
            const float BlockHalfPx = 2.5f;

            /// <summary>
            /// Ek 4 · E4C C1b: pikselin yarısı (px): yama penceresinin piksel ölçüsü (<see cref="PatchMinPx"/>) bundan.
            /// </summary>
            const float PixelHalfPx = 0.5f;

            /// <summary>
            /// Ek 4 · E4C C1b: bir yama pikselinin rengine kâğıttan giren yerin merkezden her ekran ekseninde varsayılan uzaklığı (px; sondadan
            /// seçilmiş pay). Ölçüm çizimi MSAA'sız: <see cref="hdr"/>'nin <c>antiAliasing</c>'i 1 ve URP 17 hedef dokulu kamerada örnek sayısını
            /// dokudan alır (<c>camera.targetTexture.antiAliasing</c>; PC_RPAsset'in 4×'ü burada geçmez); kameranın art işlem AA'sı kapalı,
            /// PostWorld katmanı art işlemden sonra. Sert kenarlı mürekkep (Image: kenar çizgisi, bant, çizgiler) pikseli yalnız merkezini
            /// örterse boyar; TMP yazısının SDF kenarı glifin çevresinde ≈ 1 px'lik bantta yumuşar. Mürekkep korumasında bu uzaklık kâğıda yerel
            /// Jacobian'la çevrilir, <see cref="InkMarginMm"/> eklenir (çekmecede ≈ 0,07 px). Pikselin tamamıyla (0,5 px) K8 çekmecesinde payın
            /// şeridinde bir piksel satırının geçerli aralığı (≈ 3,0 mm) satırdaki iki piksel merkezinin kâğıttaki aralığından (≈ 3,9 mm) dar
            /// kalıyor, satır boş kalabiliyordu (C1b sondası: üst yama en az 2 piksel); 0,375 px'le ≈ 4,4 mm, mürekkepsiz her satırda en az bir
            /// piksel.
            /// </summary>
            const float SampleHalfPx = 0.375f;

            /// <summary>
            /// Ek 4 · E4C C1b: yama penceresinin en küçük yarı boyu (piksel, pikselin iri ekseninde; pencerenin kâğıttaki y'si). Pencere sol
            /// sayfa payının şeridi: yarı genişliği temadan (<see cref="patchHalfMm"/>), yarı boyu temadan ya da izdüşümden (en az bu kadar
            /// piksel). El ölçeğinde kare (≈ 7,6 × 7,6 mm, ≈ 230 piksel); K8 çekmecesinde bir piksel ≈ 7–7,5 mm (y), pay bir pikselden dar: şerit
            /// ≈ ± 15 mm boyunca 3–4 satır, satır başına 1–2 piksel. Daha uzun değil (C1b sondası, 3 ve 5 piksel): üst noktada şerit çekmecenin
            /// gölgesinin kenarını (Outbox'ta y ≈ 33 mm) aşınca ortanca ışıklı kâğıda çıkıyor (gölge koşulu L* 75,6), alt noktada ele alışın
            /// ilk karelerinde çekmecenin örttüğü satır (y ≈ 109,5 mm, L* 5–12) çoğunluğa yaklaşıyor (5 pikselde ortanca 6,2: yol savı kırıldı).
            /// </summary>
            const int PatchMinPx = 2;

            /// <summary>Kâğıdın sayfa payı (yüzün <c>PadMm</c>'i: <c>shelterEvent.layout.padMm</c>, 10 mm; yüzle aynı yedek).</summary>
            static float PadMm => SiginakTheme.Active.NumberOf("shelterEvent.layout.padMm", 7f);

            /// <summary>Seçili satır bandının payın içine taşması (<c>shelterEvent.layout.row.bandOverhangMm</c>, 2,2 mm; yüzle aynı yedek).</summary>
            static float BandOverhangMm => SiginakTheme.Active.NumberOf("shelterEvent.layout.row.bandOverhangMm", 1.5f);

            /// <summary>Ek 4 · E4 7b: kâğıdın ışıklı Quad'la beklediği yerler (uç karelerin öbür yanı).</summary>
            static readonly ShelterEventPaperView.Where[] Rest =
                { ShelterEventPaperView.Where.Door, ShelterEventPaperView.Where.Outbox, ShelterEventPaperView.Where.Tray };

            static readonly ShelterEventPaperView.Where[] Transit =
                { ShelterEventPaperView.Where.ToHand, ShelterEventPaperView.Where.ToTray, ShelterEventPaperView.Where.Filing };
            static readonly ShelterEventPaperView.Where[] Held =
            {
                ShelterEventPaperView.Where.ToHand, ShelterEventPaperView.Where.Hand, ShelterEventPaperView.Where.Stamping,
                ShelterEventPaperView.Where.ToTray, ShelterEventPaperView.Where.Filing,
            };

            readonly List<Frame> frames = new List<Frame>();
            readonly RenderTexture hdr, ldr;
            readonly Renderer quad;
            /// <summary>
            /// Ek 4 · E4C C1 düzeltmesi: izlenen kâğıt (kurucuda bir kez). <see cref="View"/> her çağrıda sahneyi iki kez tarar
            /// (<c>Flow</c>: <c>FindFirstObjectByType</c>, etkin olmayanlar dahil); gözcü onu kare başına 9 kez çağırıyordu (E4'te 3; C1'in
            /// ayak izi hesabı 6 ekledi). Gözcünün işi kareyi uzatır, kare süresi de uç çiftlerinin ΔE00'ını büyütür (Ek4-S136).
            /// </summary>
            readonly ShelterEventPaperView view;
            readonly PassDrawer drawer;
            Coroutine run;
            /// <summary>
            /// Ek 4 · E4C C1: alt yoklama noktası (mm; sol üst köken, y aşağı): sol payın ortası, kenar çizgisinin içi ile seçili satır
            /// bandının başı (pay − <see cref="BandOverhangMm"/>) arasında: x = (kenar + pay − taşma) / 2 (bugün (0,25 + 10 − 2,2) / 2 ≈ 4,0 mm).
            /// </summary>
            readonly Vector2 bottomMm;
            /// <summary>
            /// Ek 4 · E4C C1: üst yoklama noktası (üst bant, y <see cref="TopY"/>): alt noktayla aynı x'te, sol payın ortası (≈ 4,0; 40;
            /// aşağıdaki ölçümler eski y 24 ve eski çekmecenin). Dinlenmede gölgede (lamba sönükken ışıklı kâğıt Outbox'ta L* ≈ 27). Planın iki adayı tutmadı (Ek4-S135, adim_C1.md): sağ payın
            /// ortası (≈ 236,0; 24) varış çiftinde (Filing → Outbox) ΔE00 5,9–13,7, sol payın aynı çiftte ≈ 1; ayırt eden bu ölçülen varış
            /// farkı. Kenardan taşma ayırt etmez: K8 çekmecesinde iki payın bloğu da kâğıdın kenar çizgisini ve dışını içerir (iri karelerde
            /// pay ≈ −11,3 / −11,7 mm). Başlık satırının mürekkepsiz aralığı (konvoyda ≈ 139,7; 24) varıştan önceki son dosyalama karesinde
            /// tek karelik kararma (L* 90,7 → 77,5, ΔE00 8,8: kâğıt küçülüp kayarken blok başlık çizgisine ve gövdeye değiyor).
            /// </summary>
            readonly Vector2 topMm;
            /// <summary>Sağ yoklama noktası: üst noktanın kâğıdın öbür yanındaki eşi (çekmecenin ışığı kâğıtta düz değildir:
            /// yalnız sol paya bakan ölçüm, kâğıdın çoğunu karartan tek tonu geçiriyordu).</summary>
            readonly Vector2 rightMm;
            /// <summary>
            /// Ek 4 · E4C C1: mürekkep korumasının karar verebildiği en büyük yarı ayak izi (mm): sayfa payının boş genişliğinin yarısı eksi
            /// koruma payı, (pay − taşma − kenar) / 2 − <see cref="InkMarginMm"/> (bugün ≈ 3,3 mm). Bu eşikte kenar çizgisi ve bant başı
            /// yapı gereği tam pay sınırında (ikisi de noktaya <see cref="fineMm"/> + <see cref="InkMarginMm"/> ≈ 3,8 mm): sav ancak el
            /// ölçeğinde paya başka bir mürekkep girerse kırılır. Bloğu bundan büyük karede kâğıdın hiçbir yeri mürekkepsiz değildir: K8
            /// çekmecesinde kâğıt 960 px'lik çizimde ≈ 61 × 20 px, blok ≈ ±15 × ±18 mm. Bütün uç çiftleri burada: iki noktanın bloğu kâğıdın
            /// kenar çizgisini ve kâğıdın dışını da içerir (pay ≈ −11,3 / −11,7 mm), mürekkep koruması bu karelerde hiç sav yapmaz, yalnız
            /// günlük (Ek4-S134).
            /// </summary>
            readonly float fineMm;
            /// <summary>Ek 4 · E4C C1: kâğıdın kenar çizgisi (PostWorld'de kapalı; mürekkep korumasında iki durumda da sayılır).</summary>
            readonly UnityEngine.UI.Image[] edgeBars;
            readonly List<UnityEngine.UI.Graphic> graphics = new List<UnityEngine.UI.Graphic>();
            readonly List<(UnityEngine.UI.Graphic ink, Rect box)> inks = new List<(UnityEngine.UI.Graphic ink, Rect box)>();
            /// <summary>Ek 4 · E4C C1 düzeltmesi: karenin yönetilen bellek ayırması (<see cref="Frame.alloc"/>) ve izlemenin başındaki GC sayısı (günlük).</summary>
            Unity.Profiling.ProfilerRecorder allocRec;
            readonly int gc0;

            /// <summary>
            /// Ek 4 · E4C C1b: yama penceresinin (sol sayfa payının şeridi) temadan gelen yarı genişliği ve en küçük yarı boyu (mm): payın
            /// boş genişliğinin yarısı, (pay − taşma − kenar) / 2 (bugün ≈ 3,8 mm; noktaya kenar çizgisi ve bant başı bu uzaklıkta).
            /// </summary>
            readonly float patchHalfMm;
            /// <summary>Ek 4 · E4C C1b: <see cref="ldr"/>'nin bayt düzeninde kırmızı ve mavinin yeri (RGBA ya da BGRA; yeşil 1).</summary>
            readonly int redAt, blueAt;
            /// <summary>Ek 4 · E4C C1b: 8 bit sRGB → doğrusal (C1'in <c>GammaToLinearSpace</c>'iyle aynı değerler).</summary>
            static readonly float[] Linear = Enumerable.Range(0, 256).Select(i => Mathf.GammaToLinearSpace(i / 255f)).ToArray();
            /// <summary>Ek 4 · E4C C1b: istenen, gelen ve hatayla dönen okumalar; gecikme (kare) günlükte.</summary>
            int requested, arrived, failed;
            readonly List<int> buffer = new List<int>();
            readonly List<Rect> local = new List<Rect>();

            /// <summary>Ek 4 · E4C C1b: bir noktanın o karedeki yaması (piksel: <c>y &lt;&lt; 16 | x</c>, <see cref="ldr"/>'nin altından).</summary>
            struct Patch
            {
                public bool onScreen;
                public int[] px;
                public float window, pixel;
                public int Count => onScreen ? px.Length : -1;
            }

            /// <summary>Ek 4 · E4C C1b: bekleyen okuma: kaydın sırası, okunan kutu ve iki yamanın pikselleri.</summary>
            sealed class Pending
            {
                public int index, x0, y0, w, h;
                public int[] bottom, top, right;
            }

            public PaperWatch()
            {
                var cam = BoardPlayKit.View;
                int w = 960, h = Mathf.Max(2, Mathf.RoundToInt(w / Mathf.Max(0.1f, cam.aspect)));   // Ek 4 · E4 7b: 960 (üst bandın noktası dinlenmede kısalmış kâğıtta)
                hdr = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
                ldr = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                ldr.Create();
                // Ek 4 · E4C C1b: okuma AsyncGPUReadback ile, dokunun kendi biçiminde (dönüşüm yok)
                Assert.IsTrue(SystemInfo.supportsAsyncGPUReadback, "AsyncGPUReadback destekleniyor");
                var format = ldr.graphicsFormat;
                if (format == UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB) { redAt = 0; blueAt = 2; }
                else if (format == UnityEngine.Experimental.Rendering.GraphicsFormat.B8G8R8A8_SRGB) { redAt = 2; blueAt = 0; }
                else Assert.Fail("ölçüm dokusunun biçimi beklenmiyor: " + format);
                view = View;
                Assert.IsNotNull(view, "tutanağın görünümü");
                quad = ShiftPlayKit.Get<Renderer>(view, "paper");
                Assert.IsNotNull(quad, "tutanağın Quad'ı");
                drawer = ShiftPlayKit.Drawer;
                var edge = ShiftPlayKit.Get<AdmissionFrame>(Face, "edge");
                Assert.IsTrue(edge != null && edge.Wired, "tutanağın kenar çizgisi (ShelterEventPaperFace.edge)");
                edgeBars = new[] { edge.top, edge.right, edge.bottom, edge.left };
                // Ek 4 · E4C C1: noktalar temadan (pay, bandın taşması) ve yüzün kendi kenarından (kenar çizgisinin kalınlığı)
                float edgeMm = Box(view, edge.left.rectTransform).xMax;
                float x = (edgeMm + PadMm - BandOverhangMm) / 2f;
                bottomMm = new Vector2(x, BottomY);
                topMm = new Vector2(x, TopY);
                rightMm = new Vector2(ShelterEventPaperFace.WidthMm - x, TopY);
                fineMm = (PadMm - BandOverhangMm - edgeMm) / 2f - InkMarginMm;
                Assert.Greater(fineMm, 0f, "sayfa payında boş yer (pay − taşma − kenar)");
                patchHalfMm = (PadMm - BandOverhangMm - edgeMm) / 2f;
                allocRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
                gc0 = GC.CollectionCount(0);
                run = BoardPlayKit.Rig.StartCoroutine(Loop());
            }

            static string MmText(Vector2 mm) => "(" + mm.x.ToString("0.00", CultureInfo.InvariantCulture) + "; " + mm.y.ToString("0.00", CultureInfo.InvariantCulture) + ")";

            static float Ms(long from, long to) => (to - from) * 1000f / System.Diagnostics.Stopwatch.Frequency;

            IEnumerator Loop()
            {
                var end = new WaitForEndOfFrame();
                while (true)
                {
                    yield return end;
                    var v = view;
                    if (v == null || v.Face == null) continue;
                    var shade = v.Face.PostWorldShade;
                    var f = new Frame
                    {
                        frame = Time.frameCount, state = v.State, postWorld = v.PostWorld, quad = quad.enabled,
                        shade = shade != null && shade.gameObject.activeInHierarchy ? shade.color.a : -1f, room = TelexStrip.RoomLight, lstar = -1f,
                        cover = v.Cover, toning = v.Toning, lamp = LampNow(), lab = new Vector3(-1f, 0f, 0f), top = new Vector3(-1f, 0f, 0f), right = new Vector3(-1f, 0f, 0f), dt = Time.unscaledDeltaTime * 1000f,
                        alloc = allocRec.Valid ? allocRec.LastValue : -1, nb = -1, nt = -1, nr = -1, arrived = -1,
                    };
                    int index = frames.Count;
                    frames.Add(f);
                    if (!Held.Contains(f.state) && !Rest.Contains(f.state)) continue;
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    var cam = BoardPlayKit.View;
                    Render(cam);
                    // Ek 4 · E4C C1: mürekkep koruması (o karenin yüzü ve izdüşümüyle). E4C C1b: yüzün bütün mürekkebi her ölçülen karede
                    // (yamalar çekmece ölçeğinde de bütün mürekkebe göre süzülür); noktanın çevresinin savı yalnız el ölçeğinde (AssertInkFree)
                    long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                    CollectInks(v);
                    Vector2 fb = Footprint(cam, bottomMm, BlockHalfPx), ft = Footprint(cam, topMm, BlockHalfPx);
                    var pb = PatchOf(cam, bottomMm);
                    var pt = PatchOf(cam, topMm);
                    var pr = PatchOf(cam, rightMm);
                    if (pb.onScreen) f.gb = Measure(bottomMm, fb);
                    if (pt.onScreen) f.gt = Measure(topMm, ft);
                    f.nb = pb.Count;
                    f.nt = pt.Count;
                    f.nr = pr.Count;
                    f.window = pb.window;
                    f.pixel = pb.pixel;
                    long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                    // Ek 4 · E4C C1b: okuma isteği bu karede, veri gelince bu karenin kaydına (sıra, kare süresi ve izdüşüm bu kareden)
                    f.pending = f.nb > 0 || f.nt > 0 || f.nr > 0;
                    frames[index] = f;
                    if (f.pending) Request(index, pb, pt, pr);
                    long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
                    // Okuma isteği veriyi beklemez; kayıt yeniden okunur (geri çağrı araya girdiyse yazdığı korunur)
                    var g = frames[index];
                    g.render = Ms(t0, t1);
                    g.inkWork = Ms(t1, t2);
                    g.request = Ms(t2, t3);
                    g.work = Ms(t0, t3);
                    frames[index] = g;
                }
            }

            /// <summary>
            /// Ek 4 · E4C C1b: izlemeyi durdurur ve bekleyen okumaları boşaltır (<c>AsyncGPUReadback.WaitAllRequests</c>, sonra geri
            /// çağrılar için en çok on kare). Gelmeyen ya da hatalı okuma kayıtta kalır, <see cref="AssertSmooth"/> açık mesajla kırar.
            /// </summary>
            public IEnumerator Drain()
            {
                Stop();
                UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                for (int k = 0; k < 10 && arrived + failed < requested; k++) yield return null;
            }

            void Stop()
            {
                if (run != null && BoardPlayKit.Rig != null) BoardPlayKit.Rig.StopCoroutine(run);
                run = null;
            }

            /// <summary>Ek 4 · E4C C1b: kamera küçük dokuya bir kez çizilir (PostWorld katmanı dahil; HDR → sRGB). Okuma yok.</summary>
            void Render(Camera cam)
            {
                var old = cam.targetTexture;
                var previous = RenderTexture.active;
                try
                {
                    cam.targetTexture = hdr;
                    cam.Render();
                    Graphics.Blit(hdr, ldr);
                }
                finally
                {
                    cam.targetTexture = old;
                    RenderTexture.active = previous;
                }
            }

            /// <summary>
            /// Ek 4 · E4C C1b: iki yamanın piksellerini kapsayan kutu için <c>AsyncGPUReadback</c> isteği (dokunun kendi biçiminde). Geri
            /// çağrı kaydın <paramref name="index"/>'ine yazar.
            /// </summary>
            void Request(int index, Patch pb, Patch pt, Patch pr)
            {
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
                foreach (var set in new[] { pb.px, pt.px, pr.px })
                    if (set != null)
                        foreach (int q in set)
                        {
                            int x = q & 0xFFFF, y = q >> 16;
                            if (x < x0) x0 = x;
                            if (x > x1) x1 = x;
                            if (y < y0) y0 = y;
                            if (y > y1) y1 = y;
                        }
                var p = new Pending { index = index, x0 = x0, y0 = y0, w = x1 - x0 + 1, h = y1 - y0 + 1, bottom = pb.px, top = pt.px, right = pr.px };
                requested++;
                UnityEngine.Rendering.AsyncGPUReadback.Request(ldr, 0, p.x0, p.w, p.y0, p.h, 0, 1, r => OnReadback(r, p));
            }

            void OnReadback(UnityEngine.Rendering.AsyncGPUReadbackRequest r, Pending p)
            {
                var f = frames[p.index];
                f.pending = false;
                f.arrived = Time.frameCount;
                if (r.hasError)
                {
                    f.failed = true;
                    failed++;
                    frames[p.index] = f;
                    return;
                }
                var data = r.GetData<byte>();
                f.lab = Median(data, p, p.bottom);
                f.top = Median(data, p, p.top);
                f.right = Median(data, p, p.right);
                f.lstar = f.lab.x;
                arrived++;
                frames[p.index] = f;
            }

            /// <summary>
            /// Ek 4 · E4C C1b: yamanın L*a*b* ortancası, her kanal ayrı (n çiftse üst ortanca, [n / 2]); boş yamada L* −1. Pikseller
            /// 8 bit sRGB'den doğrusala (C1'deki gibi), sonra D65 L*a*b*.
            /// </summary>
            Vector3 Median(Unity.Collections.NativeArray<byte> data, Pending p, int[] px)
            {
                if (px == null || px.Length == 0) return new Vector3(-1f, 0f, 0f);
                int n = px.Length;
                var L = new float[n];
                var A = new float[n];
                var B = new float[n];
                for (int k = 0; k < n; k++)
                {
                    int x = (px[k] & 0xFFFF) - p.x0, y = (px[k] >> 16) - p.y0;
                    int at = (y * p.w + x) * 4;
                    var lab = Lab(new Vector3(Linear[data[at + redAt]], Linear[data[at + 1]], Linear[data[at + blueAt]]));
                    L[k] = lab.x;
                    A[k] = lab.y;
                    B[k] = lab.z;
                }
                Array.Sort(L);
                Array.Sort(A);
                Array.Sort(B);
                return new Vector3(L[n / 2], A[n / 2], B[n / 2]);
            }

            /// <summary>
            /// Ek 4 · E4C C1b: noktanın o karedeki yaması: penceredeki (noktanın çevresinde sol sayfa payının şeridi: yarı genişlik
            /// <see cref="patchHalfMm"/>, yarı boy <see cref="Patch.window"/> mm) merkezi kâğıdın içinde kalan ve mürekkep korumasının
            /// mürekkepsiz saydığı pikseller: pikselin rengine giren yerin kâğıttaki yarı ayak izi (<see cref="SampleHalfPx"/>, yerel
            /// Jacobian) ve <see cref="InkMarginMm"/> yüzün hiçbir mürekkebine (kenar çizgisi dahil; <see cref="CollectInks"/>) değmez, piksel
            /// bütünüyle kâğıdın içinde. Pencerenin boyu temadan (<see cref="patchHalfMm"/>) ya da izdüşümden (en az <see cref="PatchMinPx"/>
            /// piksel, <see cref="PixelHalfPx"/>): K8 çekmecesinde de kâğıdın içinde mürekkepsiz piksel kalsın (C1b sondası: en az 3 piksel).
            /// Nokta görüntünün dışındaysa ölçülmez (C1'deki gibi); kâğıt kenarından görünüyorsa yama boş. Yama mürekkebi bilir, kâğıdın
            /// önündeki cismi bilmez (ele alışın ilk karelerinde çekmecenin örttüğü satır): azınlıkta kalır, ortanca onu dışarıda bırakır.
            /// </summary>
            Patch PatchOf(Camera cam, Vector2 p)
            {
                var patch = new Patch { px = Array.Empty<int>() };
                var o3 = cam.WorldToViewportPoint(PaperWorld(view, p));
                if (o3.z <= 0f || o3.x < 0.01f || o3.x > 0.99f || o3.y < 0.01f || o3.y > 0.99f) return patch;
                patch.onScreen = true;
                int width = ldr.width, height = ldr.height;
                Vector2 P(Vector2 q)
                {
                    var vp = cam.WorldToViewportPoint(PaperWorld(view, q));
                    return new Vector2(vp.x * width, vp.y * height);
                }
                Vector2 o = new Vector2(o3.x * width, o3.y * height), dx = P(p + new Vector2(1f, 0f)) - o, dy = P(p + new Vector2(0f, 1f)) - o;
                float det = dx.x * dy.y - dy.x * dx.y;
                if (Mathf.Abs(det) < 1e-6f) return patch;
                // Pikselin kâğıttaki yarı ayak izi (Footprint gibi): pencere pikselin yarısından, mürekkep koruması SampleHalfPx'ten
                float sx0 = (Mathf.Abs(dy.y) + Mathf.Abs(dy.x)) / Mathf.Abs(det), sy0 = (Mathf.Abs(dx.y) + Mathf.Abs(dx.x)) / Mathf.Abs(det);
                float half = PixelHalfPx * Mathf.Max(sx0, sy0);
                float hx = SampleHalfPx * sx0, hy = SampleHalfPx * sy0;
                // Pencere sol sayfa payının şeridi: genişliği temadan (payın boş genişliği), boyu temadan ya da izdüşümden (en az PatchMinPx piksel)
                float wx = patchHalfMm, wy = Mathf.Max(patchHalfMm, PatchMinPx * 2f * half);
                patch.window = wy;
                patch.pixel = half;
                // Pencerenin ekrandaki kutusu (dört köşe)
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        var c = o + dx * (sx * wx) + dy * (sy * wy);
                        minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x);
                        minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y);
                    }
                int i0 = Mathf.Max(0, Mathf.FloorToInt(minX)), i1 = Mathf.Min(width - 1, Mathf.CeilToInt(maxX));
                int j0 = Mathf.Max(0, Mathf.FloorToInt(minY)), j1 = Mathf.Min(height - 1, Mathf.CeilToInt(maxY));
                // Pencereye (pikselin ayak izi ve pay kadar genişletilmiş) değen mürekkep
                float rx = wx + hx + InkMarginMm, ry = wy + hy + InkMarginMm;
                var reach = Rect.MinMaxRect(p.x - rx, p.y - ry, p.x + rx, p.y + ry);
                local.Clear();
                foreach (var (_, box) in inks)
                    if (box.Overlaps(reach)) local.Add(box);
                float ax = hx + InkMarginMm, ay = hy + InkMarginMm;
                buffer.Clear();
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float ex = i + 0.5f - o.x, ey = j + 0.5f - o.y;
                        float u = p.x + (dy.y * ex - dy.x * ey) / det, w = p.y + (dx.x * ey - dx.y * ex) / det;
                        if (Mathf.Abs(u - p.x) > wx || Mathf.Abs(w - p.y) > wy) continue;
                        // Piksel bütünüyle kâğıtta (kâğıt dışı ve kenar çizgisi yamaya girmez)
                        if (u - hx < 0f || u + hx > ShelterEventPaperFace.WidthMm || w - hy < 0f || w + hy > ShelterEventPaperFace.HeightMm) continue;
                        bool clean = true;
                        foreach (var box in local)
                        {
                            float gx = Mathf.Max(0f, Mathf.Max(box.xMin - u, u - box.xMax)), gy = Mathf.Max(0f, Mathf.Max(box.yMin - w, w - box.yMax));
                            if (Mathf.Max(gx - ax, gy - ay) < -ClearEpsMm) { clean = false; break; }
                        }
                        if (clean) buffer.Add(j << 16 | i);
                    }
                patch.px = buffer.ToArray();
                return patch;
            }

            /// <summary>
            /// Ek 4 · E4C C1: yüzün o karedeki mürekkebi (mm kutuları; sol üst köken, y aşağı; <see cref="ShelterEventPaperView.PaperMm"/>):
            /// bütün etkin ve görünür Graphic'ler (TMP metinleri gliflerinin sınırıyla: yazı kutusu yerleşim kutusudur, başlık ve gövdede
            /// kâğıt boyu; TMP'nin yedek font alt ağları üst metnin glifleriyle sayılır; damga, satır izi, işaret kutuları, çizgiler, seçili
            /// satır bandı, kıskaç ve gölgesi, KARAR kutusu ve düğmesi) ve kenar çizgisi (<see cref="edgeBars"/>; PostWorld'de kapalı, iki
            /// durumda da sayılır). Kâğıdın kendisi (<c>postWorldPaper</c>, <c>drawerLight</c>, <c>postWorldShade</c>) dışarıda. Dönük öğelerde (damga, satır
            /// izi) köşelerin kutusu. E4C C1 düzeltmesinin iri karede yalnız kenar çizgisini toplayan kısa yolu E4C C1b'de kalktı: yamalar
            /// çekmece ölçeğinde de yüzün bütün mürekkebine göre süzülür (C1'in ölçümü: tam toplama en çok 0,9 ms).
            /// </summary>
            void CollectInks(ShelterEventPaperView v)
            {
                inks.Clear();
                var face = v.Face;
                face.GetComponentsInChildren(true, graphics);
                foreach (var g in graphics)
                {
                    if (g == null || g == face.PostWorldPaper || g == face.DrawerLight || g == face.PostWorldShade || g is TMPro.TMP_SubMeshUI) continue;
                    bool edge = Array.IndexOf(edgeBars, g) >= 0;
                    if (!edge && (!g.isActiveAndEnabled || g.color.a <= 0f)) continue;
                    Rect box;
                    if (g is TMPro.TMP_Text t)
                    {
                        if (string.IsNullOrWhiteSpace(t.text)) continue;
                        box = TextBox(v, t);
                    }
                    else box = Box(v, g.rectTransform);
                    inks.Add((g, box));
                }
            }

            /// <summary>Ek 4 · E4C C1 düzeltmesi: mürekkebin günlükteki adı (ebeveyn/ad; yalnız yazılırken okunur).</summary>
            static string InkName(UnityEngine.UI.Graphic g)
            {
                if (g == null) return "-";
                var parent = g.transform.parent;
                return (parent != null ? parent.name + "/" : "") + g.name;
            }

            static readonly Vector3[] Corners = new Vector3[4];

            /// <summary>RectTransform'un kâğıttaki kutusu (mm; dört köşenin sınırı).</summary>
            static Rect Box(ShelterEventPaperView v, RectTransform rt)
            {
                rt.GetWorldCorners(Corners);
                return Around(v, Corners);
            }

            /// <summary>TMP metninin gliflerinin kâğıttaki kutusu (mm; <c>textBounds</c>'un dört köşesi).</summary>
            static Rect TextBox(ShelterEventPaperView v, TMPro.TMP_Text t)
            {
                var b = t.textBounds;
                Corners[0] = t.transform.TransformPoint(new Vector3(b.min.x, b.min.y, 0f));
                Corners[1] = t.transform.TransformPoint(new Vector3(b.max.x, b.min.y, 0f));
                Corners[2] = t.transform.TransformPoint(new Vector3(b.max.x, b.max.y, 0f));
                Corners[3] = t.transform.TransformPoint(new Vector3(b.min.x, b.max.y, 0f));
                return Around(v, Corners);
            }

            static Rect Around(ShelterEventPaperView v, Vector3[] world)
            {
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                foreach (var p in world)
                {
                    var mm = v.PaperMm(p);
                    min = Vector2.Min(min, mm);
                    max = Vector2.Max(max, mm);
                }
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            /// <summary>
            /// Ek 4 · E4C C1: noktanın çevresindeki ekran karesinin kâğıttaki yarı ayak izi (mm; x, y). Kare her ekran ekseninde
            /// <paramref name="halfPx"/> uzanır (<see cref="BlockHalfPx"/>); kâğıdın o karedeki izdüşümünün noktadaki yerel türeviyle (960 px'lik
            /// çizimde px/mm, iki eksen; kısalmış ve dönük kâğıtta da) mm'ye çevrilir. Kâğıt kenarından görünüyorsa sonsuz.
            /// </summary>
            Vector2 Footprint(Camera cam, Vector2 mm, float halfPx)
            {
                Vector2 P(Vector2 q)
                {
                    var vp = cam.WorldToViewportPoint(PaperWorld(view, q));
                    return new Vector2(vp.x * ldr.width, vp.y * ldr.height);
                }
                Vector2 o = P(mm), dx = P(mm + new Vector2(1f, 0f)) - o, dy = P(mm + new Vector2(0f, 1f)) - o;
                // J = [dx dy] (px / mm); J⁻¹'in satırlarının mutlak toplamı: ekrandaki ± BlockHalfPx karesinin kâğıttaki yarı genişliği
                float det = Mathf.Abs(dx.x * dy.y - dy.x * dx.y);
                if (det < 1e-6f) return new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                return new Vector2(halfPx * (Mathf.Abs(dy.y) + Mathf.Abs(dy.x)) / det, halfPx * (Mathf.Abs(dx.y) + Mathf.Abs(dx.x)) / det);
            }

            /// <summary>
            /// Ek 4 · E4C C1 (mürekkep koruması): noktanın o karedeki en küçük payı. Kutular eksene hizalı: blok (yarı ayak izi +
            /// <see cref="InkMarginMm"/>) bir mürekkep kutusundan x'te ya da y'de ayrılıyorsa değmez; pay = iki eksenin ayrılığının büyüğü
            /// (ayrılık − yarı genişlik). Yüzün kutuları <see cref="CollectInks"/>'ten.
            /// </summary>
            Guard Measure(Vector2 p, Vector2 foot)
            {
                var g = new Guard { foot = foot, clear = float.PositiveInfinity, ink = null, dist = float.PositiveInfinity, fine = Fine(foot) };
                var half = g.foot + new Vector2(InkMarginMm, InkMarginMm);
                foreach (var (ink, box) in inks)
                {
                    float gx = Mathf.Max(0f, Mathf.Max(box.xMin - p.x, p.x - box.xMax)), gy = Mathf.Max(0f, Mathf.Max(box.yMin - p.y, p.y - box.yMax));
                    float c = Mathf.Max(gx - half.x, gy - half.y);
                    if (c < g.clear) { g.clear = c; g.ink = ink; g.dist = Mathf.Sqrt(gx * gx + gy * gy); }
                }
                return g;
            }

            /// <summary>Ek 4 · E4C C1: blok koruma kararı verecek kadar küçük (iki eksende yarı ayak izi ≤ <see cref="fineMm"/>).</summary>
            bool Fine(Vector2 foot) => foot.x <= fineMm && foot.y <= fineMm;

            /// <summary>
            /// Ek 4 · E4C C1: kayda giren karede iki noktanın bloğu da mürekkebe değmez (<see cref="Measure"/>); blok koruma kararı verecek
            /// kadar küçükken (<see cref="Guard.fine"/>; daha iri karelerin sayısı ve payı günlükte, <see cref="GuardSummary"/>).
            /// </summary>
            static void AssertInkFree(Frame f, string at)
            {
                if (f.lab.x >= 0f && f.gb.fine) Assert.GreaterOrEqual(f.gb.clear, -ClearEpsMm, at + ": alt yoklama noktasının bloğu mürekkebe değiyor (" + f.gb.Describe() + ")");
                if (f.top.x >= 0f && f.gt.fine) Assert.GreaterOrEqual(f.gt.clear, -ClearEpsMm, at + ": üst yoklama noktasının bloğu mürekkebe değiyor (" + f.gt.Describe() + ")");
            }

            /// <summary>Çekmecenin ışığının durumu (nabız kare başına en çok %2 değişir, ayrı sayılmaz; çekmecesiz −1).</summary>
            int LampNow() => drawer == null ? -1 : (int)drawer.State;

            /// <summary>Doğrusal sRGB → CIE L*a*b* (D65).</summary>
            static Vector3 Lab(Vector3 rgb)
            {
                float x = (0.4124f * rgb.x + 0.3576f * rgb.y + 0.1805f * rgb.z) / 0.95047f;
                float y = 0.2126f * rgb.x + 0.7152f * rgb.y + 0.0722f * rgb.z;
                float z = (0.0193f * rgb.x + 0.1192f * rgb.y + 0.9505f * rgb.z) / 1.08883f;
                float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
                float fx = F(x), fy = F(y), fz = F(z);
                return new Vector3(y > 0.008856f ? 116f * fy - 16f : 903.3f * y, 500f * (fx - fy), 200f * (fy - fz));
            }

            /// <summary>CIEDE2000 (kL = kC = kH = 1).</summary>
            static float DE00(Vector3 p, Vector3 q)
            {
                double L1 = p.x, a1 = p.y, b1 = p.z, L2 = q.x, a2 = q.y, b2 = q.z;
                double C1 = Math.Sqrt(a1 * a1 + b1 * b1), C2 = Math.Sqrt(a2 * a2 + b2 * b2), Cm = (C1 + C2) / 2;
                double G = 0.5 * (1 - Math.Sqrt(Math.Pow(Cm, 7) / (Math.Pow(Cm, 7) + Math.Pow(25, 7))));
                double a1p = (1 + G) * a1, a2p = (1 + G) * a2;
                double C1p = Math.Sqrt(a1p * a1p + b1 * b1), C2p = Math.Sqrt(a2p * a2p + b2 * b2);
                double H(double b, double a) { if (a == 0 && b == 0) return 0; double h = Math.Atan2(b, a) * 180 / Math.PI; return h < 0 ? h + 360 : h; }
                double h1p = H(b1, a1p), h2p = H(b2, a2p);
                double dLp = L2 - L1, dCp = C2p - C1p, dhp = 0;
                if (C1p * C2p != 0) { dhp = h2p - h1p; if (dhp > 180) dhp -= 360; else if (dhp < -180) dhp += 360; }
                double dHp = 2 * Math.Sqrt(C1p * C2p) * Math.Sin(dhp * Math.PI / 360);
                double Lmp = (L1 + L2) / 2, Cmp = (C1p + C2p) / 2, hmp = h1p + h2p;
                if (C1p * C2p != 0)
                {
                    if (Math.Abs(h1p - h2p) <= 180) hmp = (h1p + h2p) / 2;
                    else hmp = h1p + h2p < 360 ? (h1p + h2p + 360) / 2 : (h1p + h2p - 360) / 2;
                }
                double rad = Math.PI / 180;
                double T = 1 - 0.17 * Math.Cos((hmp - 30) * rad) + 0.24 * Math.Cos(2 * hmp * rad) + 0.32 * Math.Cos((3 * hmp + 6) * rad) - 0.20 * Math.Cos((4 * hmp - 63) * rad);
                double dTheta = 30 * Math.Exp(-Math.Pow((hmp - 275) / 25, 2));
                double Rc = 2 * Math.Sqrt(Math.Pow(Cmp, 7) / (Math.Pow(Cmp, 7) + Math.Pow(25, 7)));
                double Sl = 1 + 0.015 * Math.Pow(Lmp - 50, 2) / Math.Sqrt(20 + Math.Pow(Lmp - 50, 2)), Sc = 1 + 0.045 * Cmp, Sh = 1 + 0.015 * Cmp * T;
                double Rt = -Math.Sin(2 * dTheta * rad) * Rc;
                return (float)Math.Sqrt(Math.Pow(dLp / Sl, 2) + Math.Pow(dCp / Sc, 2) + Math.Pow(dHp / Sh, 2) + Rt * (dCp / Sc) * (dHp / Sh));
            }

            /// <summary>
            /// Ek 4 · E4 7b: uç çifti (ardışık iki kare: yol ile dinlenme yeri arasında ya da inişte tablaya oturduktan sonraki geçişte,
            /// örtücülük &gt; 0); lamba durumu ve oda ışığı sabitken, alt nokta iki karede de ölçülmüşken.
            /// </summary>
            static bool EndPair(Frame p, Frame f) => EndPairStates(p, f) && p.lab.x >= 0f && f.lab.x >= 0f;

            /// <summary>
            /// Ek 4 · E4C C1b: uç çiftinin durum koşulları (ölçüm olmadan): <see cref="Missing"/> verisi eksik uç karesini sessizce
            /// düşürmesin diye ayrı.
            /// </summary>
            static bool EndPairStates(Frame p, Frame f)
            {
                // Yol kareleri, inişten sonraki geçiş (dinlenme yerinde, örtücülük > 0) ve ele alışın ton geçişi
                bool pz = Transit.Contains(p.state) || Rest.Contains(p.state) && p.cover > 0f;
                bool fz = Transit.Contains(f.state) || Rest.Contains(f.state) && f.cover > 0f;
                if (!pz && !fz) return false;
                if (!(Rest.Contains(p.state) || Rest.Contains(f.state) || p.cover < 1f || f.cover < 1f || p.toning || f.toning)) return false;
                return p.lamp == f.lamp && p.room >= 0.99f && f.room >= 0.99f;
            }

            /// <summary>Ek 4 · E4C C1b: uç çiftinin kipi: ele alış (ilk kare ya da ton geçişi), varış (yol → dinlenme yeri) ya da çapraz geçiş.</summary>
            static string Mode(Frame p, Frame f) => p.toning || f.toning ? "ele alış" : p.state != f.state ? "varış" : "geçiş";

            /// <summary>
            /// Ek 4 · E4C C1b: kayda giren karede eksik veri (okuma gelmedi ya da hatalı; görüntüdeki noktanın yaması boş); yoksa null.
            /// Nokta görüntünün dışındaysa (−1) C1'deki gibi ölçülmez.
            /// </summary>
            static string Missing(Frame f)
            {
                if (f.failed) return "okuma hatayla döndü";
                if (f.pending) return "okuma gelmedi";
                if (f.nb == 0) return "alt yoklama noktasının çevresinde kâğıdın içinde mürekkepsiz piksel yok";
                if (f.nt == 0) return "üst yoklama noktasının çevresinde kâğıdın içinde mürekkepsiz piksel yok";
                if (f.nr == 0) return "sağ yoklama noktasının çevresinde kâğıdın içinde mürekkepsiz piksel yok";
                return null;
            }

            /// <summary>
            /// Ek 4 · E4C C1b: kayda giren karelerde bir noktanın yamasının en küçük piksel sayısı (kare, durum, pencere ve pikselin ayak
            /// izi) ve durum başına ortanca sayı (günlük).
            /// </summary>
            string PatchSummary(string what, Func<Frame, int> count, HashSet<int> used)
            {
                int min = int.MaxValue;
                string at = "-";
                var byState = new Dictionary<ShelterEventPaperView.Where, List<int>>();
                foreach (int i in used.OrderBy(i => i))
                {
                    var f = frames[i];
                    int n = count(f);
                    if (n < 0) continue;
                    if (!byState.TryGetValue(f.state, out var list)) byState[f.state] = list = new List<int>();
                    list.Add(n);
                    if (n < min) { min = n; at = "kare " + f.frame + " " + f.state + "; alt noktada pencere ± " + Fmt1(f.window) + " mm, piksel ± " + Fmt1(f.pixel) + " mm"; }
                }
                return what + " en az " + (min == int.MaxValue ? "-" : min.ToString(CultureInfo.InvariantCulture)) + " piksel (" + at + "); ortanca "
                    + string.Join(", ", byState.Select(kv => kv.Key + " " + kv.Value.OrderBy(n => n).ElementAt(kv.Value.Count / 2)));
            }

            static string Fmt1(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            static string Fmt2(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

            /// <summary>Ek 4 · E4C C1 düzeltmesi: bir dağılımın ortancası, 90. yüzdeliği ve en büyüğü (günlük).</summary>
            static string Spread(IEnumerable<float> values)
            {
                var s = values.OrderBy(x => x).ToList();
                if (s.Count == 0) return "-";
                return "ortanca " + Fmt1(s[s.Count / 2]) + ", %90 " + Fmt1(s[Mathf.Min(s.Count - 1, s.Count * 9 / 10)]) + ", en çok " + Fmt1(s[s.Count - 1]);
            }

            /// <summary>
            /// Ek 4 · E4C C1: kayda giren karelerde (elde ve yolda; uç çiftlerinin iki karesi, dinlenme yeri dahil) bir noktanın ayak izinin
            /// aralığı; korumanın karar verdiği karelerde en küçük payı ve en yakın mürekkebi; bloğu daha iri karelerin sayısı (günlük).
            /// </summary>
            string GuardSummary(string what, Func<Frame, Vector3> lab, Func<Frame, Guard> guard, HashSet<int> used)
            {
                float worst = float.PositiveInfinity, fxMin = float.PositiveInfinity, fxMax = 0f, fyMin = float.PositiveInfinity, fyMax = 0f;
                int fine = 0, coarse = 0;
                string at = "-";
                foreach (int i in used)
                {
                    var f = frames[i];
                    if (lab(f).x < 0f) continue;
                    var g = guard(f);
                    fxMin = Mathf.Min(fxMin, g.foot.x); fxMax = Mathf.Max(fxMax, g.foot.x);
                    fyMin = Mathf.Min(fyMin, g.foot.y); fyMax = Mathf.Max(fyMax, g.foot.y);
                    if (!g.fine) { coarse++; continue; }
                    fine++;
                    if (g.clear < worst) { worst = g.clear; at = "kare " + f.frame + " " + f.state + ": " + g.Describe(); }
                }
                return what + " ayak izi x " + Fmt2(fxMin) + "–" + Fmt2(fxMax) + " mm, y " + Fmt2(fyMin) + "–" + Fmt2(fyMax) + " mm; korunan " + fine
                    + " karede en küçük pay " + Fmt2(worst) + " mm (" + at + "); bloğu " + Fmt2(fineMm) + " mm'den iri " + coarse + " kare";
            }

            /// <summary>Ek 4 · E4C C1: dinlenmede (ışıklı Quad, örtücülük 0), çekmece lambası sönükken bir noktanın L*'ı (durum başına ortanca, en az–en çok).</summary>
            string RestDark(Func<Frame, Vector3> lab)
            {
                var parts = new List<string>();
                foreach (var where in Rest)
                {
                    var ls = frames.Where(f => f.state == where && f.quad && f.cover <= 0f && f.lamp == 0 && lab(f).x >= 0f).Select(f => lab(f).x).OrderBy(l => l).ToList();
                    if (ls.Count > 0) parts.Add(where + " " + Fmt1(ls[ls.Count / 2]) + " (" + Fmt1(ls[0]) + "–" + Fmt1(ls[ls.Count - 1]) + ", " + ls.Count + " kare)");
                }
                return parts.Count > 0 ? string.Join(", ", parts) : "yok";
            }

            /// <summary>
            /// Elde ve yoldaki her karede PostWorld açık, Quad kapalı. Yoldaki karelerde (ele gelirken, dönerken, dosyalanırken) örtünün
            /// açıklığı (1 − alfa, oda ışığı 1 iken) <see cref="ShelterEventPaperView.DrawerGain"/> ile 1 arasında ve iki yol karesi arasında
            /// ≤ 0,1 değişir; kâğıdın L*'ı eldeki ortancanın %60'ından aşağı inmez. Ek 4 · E4C C1: kayda giren her karede (elde, yolda ve uç
            /// çiftlerinin dinlenme yerindeki karelerinde) iki yoklama noktasının bloğu, koruma karar verecek kadar küçükken, mürekkebe
            /// değmez (<see cref="AssertInkFree"/>); kâğıt K8 çekmecesindeyken blok kâğıdın kenar çizgisini ve dışını da içerir, o kareler
            /// (bütün uç çiftleri) günlükte. E4C C1b: istenen her okuma geldi ve hatasız; kayda giren her karede (elde, yolda, uç
            /// çiftlerinin iki karesi) görüntüdeki iki noktanın yaması dolu (<see cref="Missing"/>); renk yamanın ortancası.
            /// </summary>
            public void AssertSmooth()
            {
                // Ek 4 · E4 7b: bütün kayıt önce günlüğe (sav kırılsa da kare dizisi okunur); E4C C1: iki noktanın payı (mm); E4C C1b: iki
                // yamanın piksel sayısı (n alt/üst)
                Note("kareler · " + string.Join(" | ", frames.Where(x => x.lab.x >= 0f).Select(x => x.frame + " " + x.state + " c" + x.cover.ToString("0.00", CultureInfo.InvariantCulture)
                    + (x.quad ? " Q" : "") + " l" + x.lamp + " r" + x.room.ToString("0.00", CultureInfo.InvariantCulture) + " Lab " + x.lab.x.ToString("0.0", CultureInfo.InvariantCulture)
                    + "/" + x.lab.y.ToString("0.0", CultureInfo.InvariantCulture) + "/" + x.lab.z.ToString("0.0", CultureInfo.InvariantCulture)
                    + " üst " + x.top.x.ToString("0.0", CultureInfo.InvariantCulture) + "/" + x.top.y.ToString("0.0", CultureInfo.InvariantCulture)
                    + "/" + x.top.z.ToString("0.0", CultureInfo.InvariantCulture) + " sağ " + x.right.x.ToString("0.0", CultureInfo.InvariantCulture) + "/" + x.right.y.ToString("0.0", CultureInfo.InvariantCulture)
                    + "/" + x.right.z.ToString("0.0", CultureInfo.InvariantCulture) + " pay " + Fmt1(x.gb.clear) + "/" + (x.top.x >= 0f ? Fmt1(x.gt.clear) : "-")
                    + " n" + x.nb + "/" + x.nt)));
                // Ek 4 · E4C C1: kayda giren kareler (mürekkep koruması bunlarda). E4C C1b: uç çiftleri ölçümden bağımsız durum koşullarıyla
                // (verisi eksik kare sessizce düşmesin)
                var used = new HashSet<int>();
                for (int i = 0; i < frames.Count; i++)
                {
                    if (Held.Contains(frames[i].state)) used.Add(i);
                    if (i > 0 && EndPairStates(frames[i - 1], frames[i])) { used.Add(i - 1); used.Add(i); }
                }
                var dts = frames.Where(f => f.lab.x >= 0f).Select(f => f.dt).OrderBy(d => d).ToList();
                // Ek 4 · E4C C1 düzeltmesi: kare süresinin dağılımı ve gözcünün kendi payı (uç çiftlerinin ΔE00'ı kare süresiyle büyür)
                var sampled = frames.Where(f => f.lab.x >= 0f).ToList();
                var allocs = sampled.Where(f => f.alloc >= 0).Select(f => f.alloc / 1024f).ToList();
                var lags = sampled.Where(f => f.arrived >= 0).Select(f => (float)(f.arrived - f.frame)).ToList();
                Note("yoklama noktaları alt " + MmText(bottomMm) + ", üst " + MmText(topMm) + " mm · " + GuardSummary("alt:", f => f.lab, f => f.gb, used)
                    + " · " + GuardSummary("üst:", f => f.top, f => f.gt, used) + " · dinlenmede sönük lamba üst L* " + RestDark(f => f.top) + ", alt L* " + RestDark(f => f.lab)
                    + " · kare süresi ortanca " + (dts.Count > 0 ? Fmt1(dts[dts.Count / 2]) + " ms (%90 " + Fmt1(dts[Mathf.Min(dts.Count - 1, dts.Count * 9 / 10)]) + ", en çok " + Fmt1(dts[dts.Count - 1]) + ")" : "-")
                    + " · gözcünün kare işi (GPU beklemesiz) " + Spread(sampled.Select(f => f.work))
                    + " ms (çizim " + Spread(sampled.Select(f => f.render)) + ", okuma isteği " + Spread(sampled.Select(f => f.request)) + "), mürekkep koruması ve yamalar "
                    + Spread(sampled.Select(f => f.inkWork)) + " ms · kare başına GC ayırması " + (allocs.Count > 0 ? Spread(allocs) + " kB" : "sayaç yok")
                    + " · GC (kuşak 0) izlemede " + (GC.CollectionCount(0) - gc0) + " kez");
                // Ek 4 · E4C C1b: okumalar ve yamalar (en küçük sayı: çekmece ölçeğinde de kâğıdın içinde mürekkepsiz piksel kalmalı)
                Note("okuma (AsyncGPUReadback, " + ldr.graphicsFormat + ") istenen " + requested + ", gelen " + arrived + ", hatalı " + failed
                    + ", gecikme " + (lags.Count > 0 ? Spread(lags) : "-") + " kare · yama: ortanca, her kanal ayrı · "
                    + PatchSummary("alt yama", f => f.nb, used) + " · " + PatchSummary("üst yama", f => f.nt, used)
                    + " · ölçülen karelerde boş yama " + frames.Count(f => f.nb == 0 || f.nt == 0) + " kare");
                Assert.AreEqual(0, failed, "AsyncGPUReadback okumalarından " + failed + " tanesi hatayla döndü");
                Assert.AreEqual(requested, arrived, "AsyncGPUReadback okumalarından " + (requested - arrived - failed) + " tanesi gelmedi");
                foreach (int i in used.OrderBy(i => i))
                {
                    string missing = Missing(frames[i]);
                    if (missing != null) Assert.Fail("kare " + frames[i].frame + " " + frames[i].state + ": " + missing + " (pencere ± " + Fmt1(frames[i].window)
                        + " mm, piksel ± " + Fmt1(frames[i].pixel) + " mm; kayda giren kare atlanmaz)");
                }
                var hand = frames.Where(f => f.state == ShelterEventPaperView.Where.Hand && f.lstar >= 0f).Select(f => f.lstar).OrderBy(l => l).ToList();
                Assert.Greater(hand.Count, 0, "elde kâğıdın ölçümü");
                // Ek 4 · E4C C1: kapı alt noktadan (sol payın ortası, mürekkepsiz kâğıt); formül aynı (0,6 × elde ortanca). C1 sondası: eski
                // (60; 95) ve yeni noktanın elde ortancası ikisi de 91,9 (temiz kâğıt); yolda alt noktanın en düşüğü ≈ 87 (kapı ≈ 55). E4C C1b:
                // yamanın ortancasıyla da elde 91,9; formül aynı
                float handL = hand[hand.Count / 2], gate = 0.6f * handL, drawer = ShelterEventPaperView.DrawerGain;
                int transit = 0;
                var lines = new List<string>();
                for (int i = 0; i < frames.Count; i++)
                {
                    var f = frames[i];
                    string at = "kare " + f.frame + " " + f.state;
                    if (!Held.Contains(f.state)) continue;
                    AssertInkFree(f, at);
                    Assert.IsTrue(f.postWorld, at + ": PostWorld");
                    // Ek 4 · E4 7b: uçlarda çapraz geçiş; ışıklı Quad yalnız örtücülük 1'in altındayken açık
                    Assert.AreEqual(f.cover < 1f, f.quad, at + ": ışıklı Quad yalnız örtücülük 1'in altındayken (" + f.cover.ToString("0.000", CultureInfo.InvariantCulture) + ")");
                    if (!Transit.Contains(f.state)) continue;
                    transit++;
                    lines.Add(f.frame + " " + f.state + " örtü " + f.shade.ToString("0.000", CultureInfo.InvariantCulture) + " L* " + f.lstar.ToString("0.0", CultureInfo.InvariantCulture));
                    if (f.room >= 0.99f)
                    {
                        Assert.GreaterOrEqual(f.shade, 0f, at + ": örtü açık");
                        Assert.That(1f - f.shade, Is.InRange(Mathf.Min(drawer, 1f) - 0.02f, 1.001f), at + ": örtünün açıklığı çekmecedeki ile eldeki arasında");
                        var p = i > 0 ? frames[i - 1] : f;
                        if (i > 0 && Transit.Contains(p.state) && p.room >= 0.99f && p.shade >= 0f)
                            Assert.LessOrEqual(Mathf.Abs(f.shade - p.shade), 0.1f, at + ": örtü tek karede sıçramaz");
                    }
                    if (f.lstar >= 0f) Assert.GreaterOrEqual(f.lstar, gate, at + ": kâğıt yolda kararmaz (eldeki L* " + handL.ToString("0.0", CultureInfo.InvariantCulture) + ")");
                }
                Assert.GreaterOrEqual(transit, 6, "yol kareleri kaydedildi (ele, geri, yeniden ele, dosyalama)");
                Note("yol kareleri " + transit + ", eldeki L* " + handL.ToString("0.0", CultureInfo.InvariantCulture) + " · " + string.Join(" | ", lines));

                // Ek 4 · E4 7b (E4-K7 ölçütü): iki uçta (yol ile dinlenme yeri arasındaki kareler; inişte tablaya oturduktan sonraki geçiş) ardışık
                // iki karenin ΔE00'ı ≤ 5; lamba durumu ve oda ışığı sabitken. Üç nokta: sol payın ortası, (≈ 4,0; 70) ve (≈ 4,0; 40), sağ payın
                // ortası (≈ 236,0; 40) (sol üst dinlenmede gölgede: lamba sönükken ışıklı kâğıt L* ≈ 27 (Outbox), PostWorld ≈ 91; eski (140; 24) 22,8 idi ve
                // doğrusal 0,15 s'lik geçiş orada 12,4 veriyordu). Bütün uç çiftleri kâğıt K8 çekmecesindeyken: orada 3 × 3 blok kâğıdın
                // ≈ ±15 × ±18 mm'sini, kenar çizgisini ve kâğıdın dışını da ortalar (mürekkep koruması sav yapmaz; Ek4-S134). Ölçüt kare
                // süresine bağlı: örtünün 0,3 s'lik karesel geçişinin dik yerinde (örtücülük ≈ 0,1–0,35) ΔE00 ≈ 0,22 × kare süresi (ms), yani
                // tek bir ≳ 22 ms'lik kare 5'i aşar; varış çiftinde (son dosyalama karesi → Outbox) bloğun kâğıt kenarına göre piksel evresi
                // tek karelik kararma verebilir (ikisi de Ek4-S136; çiftin dt'si ve gözcünün işi günlükte). Önce bütün çiftler günlüğe, sonra
                // sav (kırılan koşuda da en kötü çift okunur). E4C C1b (S136'nın cevabı): renk bloğun değil boş kâğıt yamasının ortancası
                // (kenar çizgisi ve kâğıt dışı yamaya girmez: varış kipinin piksel evresi), okuma GPU'yu beklemez (geçiş kipinin uzun karesini
                // test kendisi yapmaz). Uzun kareli çiftler savda kalır, sabit zaman adımı yok; ölçüt ve eşik aynı
                float worst = 0f, worstDt = 0f;
                string worstMode = "-";
                int ends = 0, guarded = 0, lifts = 0;
                var endLines = new List<string>();
                var endChecks = new List<(string at, float de)>();
                for (int i = 1; i < frames.Count; i++)
                {
                    var p = frames[i - 1]; var f = frames[i];
                    if (!EndPair(p, f)) continue;
                    string at = "kare " + f.frame + " " + p.state + " → " + f.state;
                    // Ek 4 · E4C C1: önce mürekkep koruması (dinlenme yerindeki kare dahil; sav yalnız blok el ölçeğindeyken, K8 çekmecesinde yok)
                    AssertInkFree(p, at + " (önceki kare " + p.frame + ")");
                    AssertInkFree(f, at);
                    // E4C C1 düzeltmesi: korumanın sav yaptığı uç kareleri (en az bir nokta el ölçeğinde; K8 çekmecesinde hiçbiri)
                    if (p.gb.fine || p.gt.fine) guarded++;
                    if (f.gb.fine || f.gt.fine) guarded++;
                    float de = DE00(p.lab, f.lab);
                    if (p.top.x >= 0f && f.top.x >= 0f) de = Mathf.Max(de, DE00(p.top, f.top));
                    if (p.right.x >= 0f && f.right.x >= 0f) de = Mathf.Max(de, DE00(p.right, f.right));
                    ends++;
                    if (Rest.Contains(p.state) && f.state == ShelterEventPaperView.Where.ToHand) lifts++;
                    if (de > worst) { worst = de; worstDt = f.dt; worstMode = Mode(p, f); }
                    // E4C C1 düzeltmesi: çiftin ikinci karesinin süresi (geçişin o karedeki adımı buna bağlı) ve içindeki gözcü işi (önceki
                    // karenin sonunda ölçülen; ikinci karenin süresine girer). E4C C1b: gözcünün işi GPU beklemesiz (çizim, okuma isteği)
                    // ve iki yamanın piksel sayısı (iki kare)
                    endLines.Add(f.frame + " " + p.state + "→" + f.state + " örtücülük " + p.cover.ToString("0.00", CultureInfo.InvariantCulture) + "→"
                        + f.cover.ToString("0.00", CultureInfo.InvariantCulture) + " ΔE00 " + de.ToString("0.0", CultureInfo.InvariantCulture) + " dt " + Fmt1(f.dt)
                        + " (gözcü " + Fmt1(p.work) + ": çizim " + Fmt1(p.render) + ", istek " + Fmt1(p.request) + "; yama " + p.nb + "/" + p.nt + " → " + f.nb + "/" + f.nt + ")");
                    endChecks.Add((at, de));
                }
                Note("uç kareleri " + ends + ", en büyük ΔE00 " + worst.ToString("0.0", CultureInfo.InvariantCulture) + " (" + worstMode + ", dt " + Fmt1(worstDt) + " ms); mürekkep korumasının sav yaptığı uç karesi "
                    + guarded + " / " + (2 * ends) + " · " + string.Join(" | ", endLines));
                foreach (var (at, de) in endChecks) Assert.LessOrEqual(de, 5f, at + ": uç karede ΔE00 ≤ 5");
                // İki uç da ölçülür: iniş (Esc'le çekmeceye dönüş, karardan sonra tablaya) ve ele alış (Ek4-S112: 25 Aralık 2026'dan beri tonu
                // çekmecedekinden açılır; ilk alış ve inişin geçişinde yeniden alış)
                Assert.GreaterOrEqual(lifts, 2, "ele alışın ilk kareleri ölçüldü");
                Assert.GreaterOrEqual(ends - lifts, 2, "iniş ucunun kareleri ölçüldü");
            }

            public void Dispose()
            {
                Stop();
                // Ek 4 · E4C C1b: test bitmeden uçuştaki okuma kalmaz (kırılan koşuda da)
                UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                allocRec.Dispose();
                hdr.Release();
                ldr.Release();
                UnityEngine.Object.Destroy(hdr);
                UnityEngine.Object.Destroy(ldr);
            }
        }

        // ================================================================== P5 · zincir: iz kâğıdı ve tecrit

        /// <summary>Her aday sızmacı, gecikme 1; ilk grup geri çevrilir, ikincinin ilk adayı alınır; iz kâğıdı açılana dek kapanış.</summary>
        static Simulation IzChain(out string personId)
        {
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, b =>
            {
                Quiet(b);
                b.candidateTier0Robot = b.candidateTier1Robot = b.candidateTier2Robot = 1;
                b.humanTraceChance = 0;
                b.humanSecondTraceChance = 0;
                b.traceDelayMin = b.traceDelayMax = 1;
                b.secondTraceGapMin = b.secondTraceGapMax = 1;
                b.candidateEmergencyBelow = 0;
            });
            for (int guard = 0; sim.Admission.Group.Count == 0 && guard < 10; guard++) K.FixtureClose(sim);
            Assert.Greater(sim.Admission.Group.Count, 0, "fikstür: ilk grup");
            Ok(sim.PassCandidates(), "ilk grup geri çevrildi");
            for (int guard = 0; sim.Admission.Group.Count == 0 && guard < 10; guard++) K.FixtureClose(sim);
            Assert.Greater(sim.Admission.Group.Count, 0, "fikstür: ikinci grup");
            personId = sim.Admission.Group[0].Resident.Id;
            Ok(sim.ChooseCandidate(personId), "ikinci grubun ilk adayı alındı");
            for (int guard = 0; sim.PendingShelterEvent == null && guard < 8; guard++) K.FixtureClose(sim);
            Assert.AreEqual("iz", sim.PendingShelterEvent?.Kind, "fikstür: iz kâğıdı açıldı (gün " + sim.S.Day + ")");
            Assert.AreEqual(personId, sim.PendingShelterEvent.PersonId);
            return sim;
        }

        /// <summary>
        /// Zincir: iz kâğıdı çekmecede (çekmeceden alınır); kişi satırı ve risk satırı ("tecrit her zaman bulgu vermez") görünür. Tecrit gerçek tıkla seçilir,
        /// KARAR → <c>event_decide:tecrit</c>; panodaki kartın şeridi "Tecritte · 3 v.", dosyanın etiketi "TECRİT · 3 V", destenin altında.
        /// </summary>
        [UnityTest]
        public IEnumerator IzPaper_Isolation_ShowsOnTheCard()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(IzChain(out string id));
            RequireWired();
            Listen();
            yield return WaitDoor("iz kâğıdı");
            var person = Sim.Board.Person(id);
            Assert.AreEqual(ShelterEventData.Title("iz"), Face.Title.text);
            Assert.AreEqual(Loc.F("KİŞİ · {0}", person.Name), Face.Person.text, "kişi satırı");
            int iso = RowIndex("tecrit");
            var option = Sim.ShelterEventOptions()[iso];
            Assert.IsTrue(option.Open, "tecrit açık (yer var)");
            if (!string.IsNullOrEmpty(option.Risk)) Assert.AreEqual(Loc.F("Risk: {0}", option.Risk), Face.RowRisk(iso).text, "risk satırı");

            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.Frames(1);
            var mark = ShiftPlayKit.Mark();
            yield return ClickRow(iso);
            yield return ClickConfirm();
            var since = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, since.Count, ShiftPlayKit.Describe(since));
            Assert.AreEqual("event_decide", since[0].kind);
            Assert.AreEqual("tecrit", since[0].a);
            Assert.IsTrue(person.Isolated, "kişi tecritte");
            yield return WaitFiled();
            yield return BackToDesk();

            int left = Sim.Admission.File(id).IsolatedUntil - Sim.S.Day;
            Assert.AreEqual(Sim.B.isolationShifts, left, "tecrit süresi");

            // Pano: komuttan sonra kendiliğinden tazelenmiş canlı görünüm (elle Refresh yok)
            yield return BoardPlayKit.EnterBoard();
            var board = BoardPlayKit.Board;
            var card = board.CardFor(id);
            Assert.IsNotNull(card, "kişinin kartı panoda");
            var face = card.Face as PersonCardFace;
            Assert.IsNotNull(face, "kişi kartı yüzü");
            // Ek5-F3: görev satırı fişte değil, üstüne gelme satırında; fişte TECRİT damgası
            StringAssert.StartsWith(Loc.F("Tecritte · {0} v.", left), card.Line, "üstüne gelme satırı");
            Assert.AreEqual(Loc.T("TECRİT"), face.Overlay.RestrictedWord.text, "fişin damgası");
            Assert.IsTrue(face.Overlay.RestrictStamp.activeInHierarchy, "damga görünür");
            CollectionAssert.Contains(board.Last.DeckOrder.Skip(board.Last.DeckOrder.Count - 2).ToList(), id, "tecritteki kişi destenin altında");
            BoardPlayKit.Click(card.gameObject);
            yield return BoardPlayKit.Frames(1);
            BoardPlayKit.Click(card.gameObject, 2);
            yield return BoardPlayKit.Frames(3);
            // Kayıt 28 (21 Aralık 2026): karta tık ya da çift tık kişi dosyasını açmaz; etiket için dosya seçili kişinin verisiyle kodla açılır
            Assert.IsFalse(board.Folder.IsOpen, "kayıt 28: kişi kartına çift tık dosyayı açmaz");
            Assert.IsNotNull(board.Last?.Folder, "seçili kişinin dosya verisi");
            board.Folder.Open(board.Last.Folder);
            yield return BoardPlayKit.WaitFor(() => board.Folder.IsOpen && !board.Folder.Moving, 3, "dosya açılmadı");
            yield return BoardPlayKit.Frames(1);
            var tag = ShiftPlayKit.Get<FileTagView>(board.Folder, "fileTag");
            Assert.IsNotNull(tag, "dosya etiketi görünümü");
            Assert.AreEqual(Loc.F("TECRİT · {0} V", left), tag.Text, "dosya sırtındaki etiket");
            // Aşama 7: eski sekmeler (İNCELE, ERİŞİM, TAHLİYE) dosyadan söküldü
            foreach (string gone in new[] { "Sekme · İNCELE", "Sekme · ERİŞİM", "Sekme · TAHLİYE", "Sekme hedefi · TAHLİYE" })
                Assert.IsFalse(board.Folder.GetComponentsInChildren<Transform>(true).Any(x => x.name == gone), gone + ": eski sekme sahnede");
            var shown = board.Folder.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(t => t.text).ToList();
            Assert.IsFalse(shown.Any(t => t == Loc.T("İNCELEME") || t == Loc.T("TAM ERİŞİM")), "eski kabul satırları yazılmaz: " +
                string.Join(" | ", shown.Where(t => t == Loc.T("İNCELEME") || t == Loc.T("TAM ERİŞİM"))));
        }

        // ================================================================== P8 · olay kendiliğinden kapanır

        /// <summary>Dolu sığınak (yer = kurucu sayısı), kapıda grup; olay yok (aralık uzak), kapı her kapanışta çalar.</summary>
        static Simulation GroupAtFullShelter(out string candidateId)
        {
            int founders = Simulation.NewGame(BoardPlayKit.DefaultSeed, K.BalanceCopy(Quiet)).Board.People.Count(p => p.Alive);
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, b =>
            {
                Quiet(b);
                b.eventGapMin = b.eventGapMax = 99;
                b.admissionKnockMin = b.admissionKnockMax = 1;
                b.candidateEmergencyBelow = 0;
                b.boardResidentCapacity = founders;
            });
            for (int guard = 0; sim.Admission.Group.Count == 0 && guard < 10; guard++) K.FixtureClose(sim);
            Assert.Greater(sim.Admission.Group.Count, 0, "fikstür: kapıda grup");
            Assert.GreaterOrEqual(sim.Board.People.Count(p => p.Alive), sim.B.boardResidentCapacity, "fikstür: sığınak dolu");
            Assert.IsNull(sim.PendingShelterEvent, "fikstür: olay yok");
            candidateId = sim.Admission.Group[0].Resident.Id;
            return sim;
        }

        /// <summary>
        /// Açık olayın (kapalı olmayan, hedefli: hırsızlık) hedefi, kapıdaki aday yerine yollanınca (<c>ChooseCandidate</c>, tek komut) Core
        /// olayı kendiliğinden kapatır: çekmecedeki tutanak gizlenir (yeniden tepsinin çocuğu), teleks "kapandı" satırını basar, kapıda
        /// belge kalmaz, EVRAK'ın ışığı ve etiketi sönük kalır, şalterin kilidi kalkar. Olayın kurulumu hata ayıklama kurulumudur (komut
        /// değil); kapanış gerçek komutla ve <c>Changed</c> yoluyla gelir.
        /// </summary>
        [UnityTest]
        public IEnumerator TargetReplacedAtTheDoor_ClosesTheEvent_HidesPaper_AndUnlocks()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(GroupAtFullShelter(out string candidate));
            RequireWired();
            Listen();
            var target = Sim.Board.People.Where(p => p.Alive).Last();
            Sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "hirsizlik", OpenedShift = Sim.S.Day, PersonId = target.Id, Amount = 3, Resource = "erzak" };
            doorSounds.Clear();
            ShiftPlayKit.RaiseChanged();
            yield return WaitDoor("hırsızlık");
            Assert.IsTrue(Sim.ShelterEventOptions().Any(o => o.Open), "olayın açık satırı var");
            yield return BoardPlayKit.Frames(2);
            var sw = ShiftPlayKit.Switch;
            Assert.AreEqual(Loc.T("olay bekliyor"), sw.LockPlate, "olay şalteri kilitler");
            AssertAtDoor("hırsızlık");
            Assert.GreaterOrEqual(doorSounds.Count(AdmissionSound.Knock), 1, "tutanak kapıya inince kapı vurur (" + doorSounds + ")");
            telex.Clear();

            var mark = ShiftPlayKit.Mark();
            Assert.IsNull(Sim.CandidateChoiceCheck(candidate, target.Id), "aday hedefin yerine alınabilir");
            Ok(ShiftPlayKit.Game.ExecuteBoardCommand(s => s.ChooseCandidate(candidate, target.Id)), "aday alındı, hedef yollandı");
            var since = ShiftPlayKit.Since(mark.commands);
            Assert.AreEqual(1, since.Count, ShiftPlayKit.Describe(since));
            Assert.AreEqual("candidate_choose", since[0].kind);
            yield return BoardPlayKit.Frames(2);
            Assert.IsNull(Sim.PendingShelterEvent, "Core olayı kendiliğinden kapattı");
            Assert.AreEqual(ShelterEventPaperView.Where.Hidden, View.State, "tutanak gizlendi");
            Assert.IsNull(Flow.Last, "gösterilecek tutanak yok");
            string closed = Loc.F("{0} tutanağı kapandı: {1} artık sığınakta değil.", ShelterEventData.Title("hirsizlik"), target.Name);
            Assert.IsTrue(telex.Any(t => t.status == Loc.T("OLAY") && t.message == closed),
                "teleks kapandı satırı (" + string.Join(" / ", telex.Select(t => t.status + " · " + t.message)) + ")");
            Assert.IsFalse(Flow.AtDoor, "kapıda tutanak kalmadı");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "kapıda belge kalmadı (lamba yalnız kapıdaki aday için yanar)");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Empty, ShiftPlayKit.Drawer.State, "çekmecenin ışığı söndü");
            Assert.IsFalse(UnderDoorBoard, "gizlenen kâğıt yeniden tepsinin çocuğu");
            Assert.IsFalse(ShiftPlayKit.Tray.AttentionLit, "EVRAK'ın ışığı sönük");
            Assert.IsNull(ShiftPlayKit.TrayTarget.TitleOverride, "EVRAK etiketi tepsinin kendi etiketi");
            yield return BoardPlayKit.WaitFor(() => sw.Phase == ShiftPhase.Ready && !sw.Moving, 3, "şalter hazıra dönmedi (" + sw.Phase + " / " + sw.LockPlate + ")");
            Assert.IsNull(sw.LockPlate, "kilit kalktı");
            Assert.IsFalse(BoardPlayKit.Surface.InputBlocked, "masa açık");
        }

        // ================================================================== P9 · grup ve olay aynı kapanışta

        /// <summary>
        /// Kapı her kapanışta çalar (fikstürde gelen gruplar geri çevrilir) ve konvoyun aralığı dolmak üzere: gerçek kapanışta grup da
        /// konvoy da gelir. Dosyalama bitince teleks sırası VARDİYA DEVREDİLDİ → OLAY → KAPI; tutanak çekmecede, grup kapıda (KAPI tuşu
        /// adayı söyler), şalter kilitli; tutanak K8'de çekmeceden alınır.
        /// </summary>
        [UnityTest]
        public IEnumerator GroupAndEvent_SameClosing_OrderAndBothShown()
        {
            yield return K.Begin();
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, b =>
            {
                ConvoyOnly()(b);
                b.admissionKnockMin = b.admissionKnockMax = 1;
                b.candidateEmergencyBelow = 0;
            });
            for (int guard = 0; sim.S.Day + 1 < sim.ShelterEvents.NextEventShift && guard < 8; guard++)
            {
                if (sim.Admission.Group.Count > 0) Ok(sim.PassCandidates(), "fikstür: grup geri");
                K.FixtureClose(sim);
            }
            if (sim.Admission.Group.Count > 0) Ok(sim.PassCandidates(), "fikstür: grup geri");
            Assert.IsNull(sim.PendingShelterEvent, "fikstür: olay henüz yok");
            yield return K.ContinueFrom(sim);
            RequireWired();
            Listen();

            yield return ShiftPlayKit.PrintToTongue();
            yield return ShiftPlayKit.FileOnEvrak();
            Assert.AreEqual("konvoy", Sim.PendingShelterEvent?.Kind, "kapanış konvoyu açtı");
            Assert.Greater(Sim.Admission.Group.Count, 0, "aynı kapanışta grup geldi");
            yield return WaitDoor("geliş");
            yield return BoardPlayKit.WaitSeconds(0.5f);
            AssertAtDoor("grup ve olay");
            Assert.AreEqual(Loc.T("KAPI · ADAY VAR"), K.DoorKey.Target.HoverTitle, "grup varken KAPI tuşu adayı söyler");

            var lines = ShiftPlayKit.Telex.Lines;
            int handover = -1, announce = -1, door = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].status == Loc.T("VARDİYA DEVREDİLDİ")) handover = i;
                if (lines[i].status == Loc.T("OLAY")) announce = i;
                if (lines[i].status == Loc.T("KAPI")) door = i;
            }
            string order = string.Join(" / ", lines.Select(l => l.status + " · " + l.message));
            Assert.GreaterOrEqual(handover, 0, "VARDİYA DEVREDİLDİ (" + order + ")");
            Assert.Greater(announce, handover, "OLAY devirden sonra (" + order + ")");
            Assert.Greater(door, announce, "KAPI olaydan sonra (" + order + ")");
            Assert.AreEqual(1, lines.Count(l => l.status == Loc.T("OLAY")), "OLAY bir kez");
            Assert.AreEqual(Loc.T("olay bekliyor"), ShiftPlayKit.Switch.LockPlate);
            Assert.IsFalse(BoardPlayKit.Surface.InputBlocked, "iki duyurudan sonra masa açık");
            yield return ShiftPlayKit.TakeFromDoor(View, "grup kapıdayken çekmeceden al");
            Assert.AreEqual(ShelterEventData.Title("konvoy"), Face.Title.text);
        }

        // ================================================================== P10 · çekmece, ışığı ve kol

        /// <summary>
        /// Çekmecenin kendisi, gerçek tıklarla: gelen tutanakla çekmece kapalı ve camı amber, kâğıt tıklanmaz. Kola tık açar (kol kalkar),
        /// ikinci tık kapar; öne tık da aynısını yapar, komut yok. Karar Enter'la verilir: kâğıt tablaya konur, kolun okları akar, KAPI tuşu
        /// kolu söyler; çekmecenin önüne tık da kol gibi kapatıp kararı gönderir (bir kez). Sonra ışık söner, kapıda belge kalmaz.
        /// </summary>
        [UnityTest]
        public IEnumerator Drawer_LeverFrontAndRealClicks()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen(ConvoyOnly()));
            RequireWired();
            Listen();
            yield return WaitDoor("kayıttan devam");
            var drawer = ShiftPlayKit.Drawer;
            var mark = ShiftPlayKit.Mark();
            Assert.IsFalse(drawer.IsOpen, "çekmece kapalı");
            Assert.AreEqual(DocDrawerState.DocWaiting, drawer.State);
            Assert.Greater(drawer.GlassLevel, 0, "kapalı çekmecede cam amber");
            Assert.IsFalse(View.HitArea.enabled, "kapalı çekmecedeki kâğıt tıklanmaz");
            Assert.AreEqual(Loc.T("ÇEKMECE · BELGE VAR"), drawer.DrawerTarget.HoverTitle, "çekmecenin etiketi");
            Assert.AreEqual(Loc.T("ÇEKMECE · BELGE VAR"), drawer.BoxTarget.HoverTitle, "kutunun etiketi aynı");

            yield return BoardPlayKit.Frames(1);
            K.Admission.Enter();
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Door, 4);
            yield return BoardPlayKit.Frames(2);
            void Click(DeskTarget target) => K.ClickHit(BoardPlayKit.FirstHit(BoardPlayKit.ScreenPoint(target.GetComponent<Collider>().bounds.center)));
            foreach (var target in new[] { drawer.SwitchTarget, drawer.DrawerTarget })
            {
                Assert.AreEqual(Loc.T("Kaldırınca çekmece açılır."), drawer.SwitchTarget.Line, "kolun satırı, kapalı");
                Click(target);
                yield return BoardPlayKit.WaitFor(() => drawer.FullyOpen, 3, target.name + ": çekmece açılmadı");
                yield return BoardPlayKit.Frames(1);
                Assert.AreEqual(DocDrawerState.Open, drawer.State);
                Assert.AreEqual(PassDrawer.LeverUpDeg, drawer.Lever.Value, 0.1f, "kol kalktı");
                Assert.IsTrue(View.HitArea.enabled, "açık çekmecedeki kâğıt tıklanır");
                Assert.AreEqual(Loc.T("Belgeye tıkla ya da çekmeceyi kapat."), drawer.DrawerTarget.Line);
                Assert.AreEqual(Loc.T("İndirince çekmece kapanır."), drawer.SwitchTarget.Line, "kolun satırı, açık");
                Click(target);
                yield return BoardPlayKit.WaitFor(() => drawer.FullyClosed, 3, target.name + ": çekmece kapanmadı");
                yield return BoardPlayKit.Frames(1);
                Assert.AreEqual(PassDrawer.LeverDownDeg, drawer.Lever.Value, 0.1f, "kol indi");
                Assert.AreEqual(ShelterEventPaperView.Where.Door, View.State, "okunmayan tutanak çekmecede kalır");
            }
            ShiftPlayKit.AssertUnchanged(mark, "çekmece ve kol tıkları");

            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.PressKey(Key.Digit1 + RowIndex("reddet"));
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Outbox && !Flow.Busy, 4, "karar çekmeceye konmadı (" + View.State + ")");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.DecisionReady, drawer.State);
            Assert.Greater(drawer.ArrowLevel, 0, "oklar yanar");
            Assert.AreEqual(Loc.T("ÇEKMECE · KARAR HAZIR"), drawer.DrawerTarget.HoverTitle);
            Assert.AreEqual(Loc.T("İndirince çekmece kapanır, belge duvarın öbür yanına geçer."), drawer.SwitchTarget.Line);
            Assert.AreEqual(Loc.T("Karar çekmecede. Kolu indir, dışarıya gitsin."), K.DoorKey.Target.Line, "KAPI tuşu kolu söyler");
            Assert.IsFalse(View.HitArea.enabled, "gönderilecek kâğıt tıklanmaz");
            int commands = Sim.Record.commands.Count, sent = 0;
            var bridge = BoardPlayKit.Find<SiginakPassDrawer>();
            void Count() => sent++;
            bridge.Sent += Count;
            Click(drawer.DrawerTarget);
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Sending, drawer.State, "öne tık da gönderir");
            bridge.ClickSwitch();
            bridge.ClickDrawer();
            Assert.IsFalse(drawer.IsOpen, "gönderilirken tık bir şey yapmaz");
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Hidden, 4, "kâğıt gitmedi (" + View.State + ")");
            yield return BoardPlayKit.Frames(2);
            bridge.Sent -= Count;
            Assert.AreEqual(1, sent, "belge bir kez gider");
            Assert.AreEqual(commands, Sim.Record.commands.Count, "kol komut yazmaz");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "kapıda belge kalmadı");
            Assert.AreEqual(DocDrawerState.Empty, drawer.State);
        }

        // ================================================================== P6 · 14 tür kâğıda çıkar

        /// <summary>
        /// Her tür (hata ayıklama kurulumu, komut değil) tutanağa çıkar ve çekmeceye iner: başlık, satır sayısı, taşma yok; EN'de adlar
        /// dışında Türkçe harf yok; iki tür çekmeceden alınıp okunur punto ölçülür, bırakılınca çekmeceye döner (sonraki tür çekmece
        /// kapanınca gelir). Kurulum kalkınca kâğıt gizlenir.
        /// Hiçbiri komut yazmaz, RNG çekmez.
        /// </summary>
        [UnityTest]
        public IEnumerator AllFourteenKinds_ReachThePaper_TrAndEn()
        {
            yield return K.Begin();
            // Olaylar açık, hiçbiri kendiliğinden açılmaz: aralık uzak
            yield return K.ContinueFrom(K.FixtureGame(BoardPlayKit.DefaultSeed, b => { Quiet(b); b.eventGapMin = b.eventGapMax = 99; }));
            RequireWired();
            var mark = ShiftPlayKit.Mark();
            var alive = Sim.Board.People.Where(p => p.Alive).ToArray();
            Assert.GreaterOrEqual(alive.Length, 2);
            foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(lang);
                yield return BoardPlayKit.Frames(1);
                foreach (string kind in ShelterEventData.Kinds)
                {
                    var e = new ShelterEventInstance { Kind = kind, OpenedShift = Sim.S.Day, Amount = 3, Resource = "erzak", Area = "uretim" };
                    if (!Personless.Contains(kind)) e.PersonId = alive[0].Id;
                    if (kind == "kavga") e.OtherId = alive[1].Id;
                    Sim.ShelterEvents.Pending = e;
                    Flow.RefreshNow();
                    yield return WaitDoor(lang + " " + kind);
                    Assert.IsTrue(UnderDoorBoard, lang + " " + kind + ": kâğıt çekmecede");
                    Assert.AreEqual(ShelterEventData.Title(kind), Face.Title.text, lang + " " + kind + ": başlık");
                    Assert.AreEqual(ShelterEventData.Options(kind).Length, Face.RowCount, lang + " " + kind + ": satır sayısı");
                    Assert.IsFalse(Face.Overflowing, lang + " " + kind + ": taşma (alt " + Face.ContentBottomMm.ToString("0.0", CultureInfo.InvariantCulture) + " mm)");
                    if (lang == DeskLang.En)
                        foreach (var t in Face.Texts.Where(x => x.gameObject.activeInHierarchy && !string.IsNullOrEmpty(x.text)))
                        {
                            string text = t.text;
                            foreach (var p in Sim.Board.People) text = text.Replace(p.Name, "");
                            Assert.IsFalse(text.Any(c => TurkishOnly.IndexOf(c) >= 0), kind + ": EN'de Türkçe harf: " + t.name + " = " + t.text);
                        }
                    // Okunurluk: çekmeceden (K8) alınan kâğıtta en küçük yazı 1080p'de ≥ 14 px; bırakılan kâğıt çekmeceye döner
                    if (kind == "iz" || kind == "takas")
                    {
                        yield return ShiftPlayKit.TakeFromDoor(View, lang + " " + kind);
                        yield return BoardPlayKit.Frames(1);
                        float min = Face.Texts.Where(x => x.gameObject.activeInHierarchy && !string.IsNullOrEmpty(x.text))
                            .Select(x => K.ScreenPx(x, BoardPlayKit.View)).Where(px => px > 0).DefaultIfEmpty(0).Min();
                        Note(lang + " " + kind + ": elde en küçük yazı " + min.ToString("0.0", CultureInfo.InvariantCulture) + " px");
                        Assert.GreaterOrEqual(min, 14f, lang + " " + kind + ": elde okunur punto");
                        Flow.PutBack();
                        yield return WaitBack(lang + " " + kind + " geri");
                        Assert.IsTrue(UnderDoorBoard, lang + " " + kind + ": bırakılan kâğıt tablanın çocuğu");
                    }
                }
            }
            Sim.ShelterEvents.Pending = null;
            Flow.RefreshNow();
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(ShelterEventPaperView.Where.Hidden, View.State, "kurulum kalkınca tutanak gizlenir");
            ShiftPlayKit.AssertUnchanged(mark, "hata ayıklama kurulumu ve sunum");
        }
    }
}
